using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.GasDynamics;

internal static partial class PortBoundary
{
    /// <summary>ports-v4 interface at the left face with a Blair A2.3 Cda area map (mirrored convention).</summary>
    internal static double BlairCdaFluxAtLeft(GasEquation gas, double totalArea, double maximumOpenArea,
        double geometricThroatM2, double? reverseScalarCd, BlairCdaMap? forwardMap, BlairCdaMap? reverseMap,
        bool reservoirToPipeIsForward, ReadOnlySpan<double> chamber, GasState reservoir, ReadOnlySpan<double> edge,
        GasState pipe, Span<double> flux, out PortTrace? trace)
    {
        Span<double> mirroredEdge = stackalloc double[gas.Size];
        Span<double> mirroredFlux = stackalloc double[gas.Size];
        edge.CopyTo(mirroredEdge);
        mirroredEdge[gas.Momentum] = -mirroredEdge[gas.Momentum];
        double pressure = BlairCdaFlux(gas, totalArea, maximumOpenArea, geometricThroatM2, reverseScalarCd,
            forwardMap, reverseMap, reservoirToPipeIsForward, chamber, reservoir,
            mirroredEdge, pipe with { Velocity = -pipe.Velocity }, mirroredFlux, out trace);
        for (int i = 0; i < gas.Size; i++) flux[i] = i == gas.Momentum ? mirroredFlux[i] : -mirroredFlux[i];
        return pressure;
    }

    /// <summary>
    /// Prescribes the effective throat area Aeff = Cda(k,P)·At (Blair A2.3 area semantics) inside the
    /// certified ports-v4 flux. P is Blair's cylinder-to-pipe pressure ratio evaluated at the accepted
    /// mixed-plane state, so the area is iterated to consistency with the wave solution. A missing
    /// directional map falls back to the historical scalar Cd of the port and is flagged in the trace
    /// as an out-of-domain sample; it is never presented as a measurement.
    /// </summary>
    internal static double BlairCdaFlux(GasEquation gas, double totalArea, double maximumOpenArea,
        double geometricThroatM2, double? reverseScalarCd, BlairCdaMap? forwardMap, BlairCdaMap? reverseMap,
        bool reservoirToPipeIsForward, ReadOnlySpan<double> chamber, GasState reservoir, ReadOnlySpan<double> edge,
        GasState pipe, Span<double> flux, out PortTrace? trace)
    {
        trace = null;
        if (!(maximumOpenArea >= 0 && maximumOpenArea <= totalArea && totalArea > 0 &&
              geometricThroatM2 >= 0 && double.IsFinite(maximumOpenArea + geometricThroatM2 + totalArea)))
            throw new ArgumentOutOfRangeException(nameof(maximumOpenArea));
        if (forwardMap is not null && !forwardMap.DirectionIs("forward"))
            throw new ModelDomainException("El mapa Cda directo debe declarar sentido forward.");
        if (reverseMap is not null && !reverseMap.DirectionIs("reverse"))
            throw new ModelDomainException("El mapa Cda inverso debe declarar sentido reverse.");
        if (geometricThroatM2 <= 0 || maximumOpenArea <= 0)
            return Flux(gas, totalArea, 0, chamber, reservoir, edge, pipe, flux, out trace);
        if (reservoir.Pressure == pipe.Pressure && reservoir.Velocity == 0 && pipe.Velocity == 0)
            return WallFlux(gas, totalArea, pipe.Pressure, flux);

        double wallPressure = Flux(gas, totalArea, 0, chamber, reservoir, edge, pipe, flux, out _);
        if (wallPressure == reservoir.Pressure) return wallPressure;
        bool feeding = reservoir.Pressure > wallPressure;
        bool forward = feeding == reservoirToPipeIsForward;
        double areaRatioK = geometricThroatM2 / totalArea;
        double pipeStagnationPressure = Stagnation(pipe).Pressure;
        double BlairPressure(double mixedPressure) => feeding
            ? reservoir.Pressure / mixedPressure
            : reservoir.Pressure / pipeStagnationPressure;

        var map = forward ? forwardMap : reverseMap;
        if (map is null)
        {
            if (reverseScalarCd is not double scalarCd)
                throw new ModelDomainException("El mapa Cda de Blair no cubre la dirección del flujo actual y no hay Cd escalar histórico.");
            double scalarArea = Math.Min(maximumOpenArea, scalarCd * geometricThroatM2);
            double scalarPressure = Flux(gas, totalArea, scalarArea, chamber, reservoir, edge, pipe, flux, out trace);
            if (trace is { } fallback)
                trace = fallback with
                {
                    MapCd = scalarCd,
                    MapEffectiveAreaM2 = scalarArea,
                    MapOutOfDomainSamples = 1,
                    MapUniquenessCertified = false
                };
            return scalarPressure;
        }

        BlairCdaResult Evaluate(double pressureRatioP)
        {
            try { return map.Evaluate(areaRatioK, pressureRatioP); }
            catch (ArgumentOutOfRangeException ex)
            {
                throw new ModelDomainException($"Consulta Cda fuera del dominio medido: {ex.Message}");
            }
        }

        double initialPressure = feeding ? BlairPressure(wallPressure) : BlairPressure(reservoir.Pressure);
        var initial = Evaluate(initialPressure);
        double area = Math.Min(maximumOpenArea, initial.Cda * geometricThroatM2);
        bool outsideMeasured = initial.OutsideMeasuredDomain;
        double cda = initial.Cda;
        bool converged = false;
        PortTrace? solution = null;
        for (int iteration = 0; iteration < 32; iteration++)
        {
            double pressure = Flux(gas, totalArea, area, chamber, reservoir, edge, pipe, flux, out solution);
            if (solution is not { } accepted) return pressure;
            if (accepted.FlowFromReservoir != feeding)
                throw new ModelDomainException("La solución Cda debe conservar el sentido de la onda de pared.");
            var evaluated = Evaluate(BlairPressure(accepted.MixedPressurePa));
            cda = evaluated.Cda;
            outsideMeasured |= evaluated.OutsideMeasuredDomain;
            if (solution is { } state) trace = state;
            double target = Math.Min(maximumOpenArea, cda * geometricThroatM2);
            if (Math.Abs(target - area) <= 1e-10 * Math.Max(geometricThroatM2, 1e-30))
            {
                area = target;
                converged = true;
                break;
            }
            area = .5 * (area + target);
        }
        if (!converged)
            throw new NumericalStateException("No convergió la iteración de área Cda–ports-v4.");
        double finalPressure = Flux(gas, totalArea, area, chamber, reservoir, edge, pipe, flux, out trace);
        if (trace is not { } final)
            throw new NumericalStateException("El mapa Cda produjo caudal nulo en una abertura positiva.");
        trace = final with
        {
            MapCd = cda,
            MapMassResidualKgPerS = 0,
            MapEffectiveAreaM2 = area,
            MapOutOfDomainSamples = outsideMeasured ? 1 : 0,
            MapCapacityLimited = cda * geometricThroatM2 > maximumOpenArea,
            MapUniquenessCertified = true
        };
        return finalPressure;
    }
}
