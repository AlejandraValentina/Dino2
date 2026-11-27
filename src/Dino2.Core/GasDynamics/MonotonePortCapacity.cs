using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.GasDynamics;

internal static partial class PortBoundary
{
    // On this rarefaction branch d(ρv)/dp = (v-a)/a² and dh0/dp = (1-v/a)/ρ.
    // The back-pressure throat is unchoked over the whole pressure interval.
    // Thus its capacity grows with p, whereas the face mass flux decreases.
    private static bool InMonotoneReverseDomain(GasEquation gas, GasState reservoir, GasState pipe)
    {
        if (gas.SpeciesCount != 1 || !(pipe.Velocity <= 0 && pipe.Velocity > -pipe.SoundSpeed) ||
            reservoir.Velocity != 0) return false;
        double wall = gas.WallPressure(pipe, true);
        if (!(reservoir.Pressure < wall && wall <= pipe.Pressure)) return false;
        const double gamma = 1.4, r = 287, cp = gamma * r / (gamma - 1);
        double exponent = (gamma - 1) / gamma;
        double tBack = pipe.Temperature * Math.Pow(reservoir.Pressure / pipe.Pressure, exponent);
        double tWall = pipe.Temperature * Math.Pow(wall / pipe.Pressure, exponent);
        return tBack > PortThermodynamics.MinimumTemperature && tWall < PortThermodynamics.MaximumTemperature &&
            2 * cp * (tWall - tBack) < (1 - 1e-10) * gamma * r * tBack;
    }

    private static double MonotoneReverseMappedFlux(GasEquation gas, double totalArea, double maximumOpenArea,
        double referenceArea, double opening, DischargeMap? forwardMap, DischargeMap? reverseMap,
        bool reservoirToPipeIsForward, ReadOnlySpan<double> chamber, GasState reservoir, ReadOnlySpan<double> edge,
        GasState pipe, Span<double> flux, out PortTrace? trace)
    {
        var map = SelectMap(forwardMap, reverseMap, !reservoirToPipeIsForward);
        var upstream = Stagnation(pipe);
        double ratio = reservoir.Pressure / upstream.Pressure;
        double cd = EvaluateMap(map, opening, ratio);
        double target = Math.Abs(ReactiveCylinder.Nozzle(referenceArea * cd, upstream.Pressure,
            upstream.Temperature, upstream.GasConstant, upstream.Gamma, reservoir.Pressure, reservoir.Temperature,
            upstream.GasConstant, upstream.Gamma));
        if (target == 0) return Flux(gas, totalArea, 0, chamber, reservoir, edge, pipe, flux, out trace);

        double area = maximumOpenArea;
        double pressure = Flux(gas, totalArea, area, chamber, reservoir, edge, pipe, flux, out trace);
        double residual = CapacityResidual(trace, target);
        bool limited = residual < -1e-10;
        int iterations = 0;
        if (residual > 1e-10)
        {
            double lo = 0, hi = area;
            for (iterations = 1; iterations <= 56; iterations++)
            {
                area = lo + (hi - lo) * .5;
                pressure = Flux(gas, totalArea, area, chamber, reservoir, edge, pipe, flux, out trace);
                residual = CapacityResidual(trace, target);
                if (Math.Abs(residual) <= 1e-10) break;
                if (residual < 0) lo = area;
                else hi = area;
            }
        }
        if (trace is not { } face || (!limited && Math.Abs(residual) > Math.Max(1e-9, 1e-7 * target)))
            throw new NumericalStateException("No convergió el mapa en la rama subsónica monótona.");
        trace = face with
        {
            MapCd = cd, MapMassResidualKgPerS = residual, MapEffectiveAreaM2 = area, MapIterations = iterations,
            MapCapacityLimited = limited, MapUniquenessCertified = true
        };
        return pressure;

        static double CapacityResidual(PortTrace? candidate, double target)
        {
            if (candidate is not { FlowFromReservoir: false } face)
                throw new NumericalStateException("La rama monótona requiere descarga subsónica hacia el volumen.");
            return Math.Abs(face.ThroatMassKgPerS) - target;
        }
    }
}
