namespace Dino2.Core.GasDynamics;

using Dino2.Core.FourStroke;

internal readonly record struct ReactiveRadiationFace(double IncidentPressurePa, double BoundaryPressurePa,
    double OutwardVelocityMPerS, double StateRateM3PerS2, double RadiatedPowerW, double StoredEnergyJ,
    double AcousticPowerOutW);

/// <summary>Linear, causal radiation load at a fixed geometric plane, coupled through the duct face flux.</summary>
internal sealed class ReactiveRadiationBoundary
{
    private readonly LowFrequencyRadiationLoad load;
    private readonly GasEquation gas;
    private readonly double basePressure, baseTemperature, baseDensity, baseSoundSpeed, area, resistanceEffective;
    private readonly double baseEnthalpy;
    private readonly double[] baseFractions;

    internal ReactiveRadiationBoundary(GasEquation gas, double area, ReadOnlySpan<double> baseFractions,
        double basePressure, double baseTemperature, double baseDensity, double baseSoundSpeed, bool flanged)
    {
        this.gas = gas;
        this.area = area;
        this.baseFractions = baseFractions.ToArray();
        this.basePressure = basePressure;
        this.baseTemperature = baseTemperature;
        this.baseDensity = baseDensity;
        this.baseSoundSpeed = baseSoundSpeed;
        Span<double> baseState = stackalloc double[gas.Size];
        var thermodynamicBase = gas.Encode(baseState, baseFractions, basePressure, baseTemperature, 0, 0);
        baseEnthalpy = (thermodynamicBase.Energy + thermodynamicBase.Pressure) / thermodynamicBase.Density;
        load = new(Math.Sqrt(area / Math.PI), baseDensity, baseSoundSpeed, flanged);
        resistanceEffective = load.Resistance * load.CharacteristicImpedance /
            (load.Resistance + load.CharacteristicImpedance);
    }

    internal double StoredEnergy(double state) => .5 * load.Inertance * state * state;

    internal ReactiveRadiationFace Flux(ReadOnlySpan<double> edge, GasState interior, Span<double> flux,
        double inertialVolumeFlow)
    {
        double z0 = load.CharacteristicImpedance;
        double pressurePerturbation = interior.Pressure - basePressure;
        double outwardVelocity = -interior.Velocity;
        if (Math.Abs(pressurePerturbation) > .01 * basePressure ||
            Math.Abs(outwardVelocity) > .01 * baseSoundSpeed ||
            Math.Abs(interior.Temperature / baseTemperature - 1) > .01 ||
            Math.Abs(interior.Density / baseDensity - 1) > .02)
            throw new ModelDomainException($"Carga acústica de escape fuera de su base congelada: Δp/p={pressurePerturbation / basePressure:R}, u/c={outwardVelocity / baseSoundSpeed:R}, T/Tb={interior.Temperature / baseTemperature:R}, ρ/ρb={interior.Density / baseDensity:R}; límites 1 %, 1 %, 1 %, 2 %.");
        for (int i = 0; i < baseFractions.Length; i++)
        {
            double actual = edge[i] / interior.Density;
            if (Math.Abs(actual - baseFractions[i]) > 1e-6)
                throw new ModelDomainException($"Carga acústica congelada fuera de dominio: la fracción de especie {i} cambió más de 1e-6.");
        }
        double incident = .5 * (pressurePerturbation + z0 * outwardVelocity);
        if (Math.Abs(incident) > .01 * basePressure)
            throw new ModelDomainException($"Onda incidente fuera del límite acústico del 1 %: a+ / pbase={incident / basePressure:R}.");
        double targetFlow = 2 * incident / z0;
        double stateRate = resistanceEffective / load.Inertance * (targetFlow - inertialVolumeFlow);
        double boundaryPerturbation = load.Inertance * stateRate;
        double reflected = boundaryPerturbation - incident;
        double totalPressure = basePressure + boundaryPerturbation;
        double totalOutwardVelocity = (incident - reflected) / z0;
        if (!(totalPressure > 0) || Math.Abs(boundaryPerturbation) > .01 * basePressure)
            throw new ModelDomainException($"La carga radiativa produjo Δpb/pbase={boundaryPerturbation / basePressure:R}, fuera del límite lineal del 1 %.");

        Span<double> ghost = stackalloc double[gas.Size];
        gas.EncodeFace(ghost, baseFractions, totalPressure, baseTemperature, -totalOutwardVelocity, 0);
        gas.Flux(ghost, gas.Decode(ghost), edge, interior, flux);
        double massFlux = 0;
        for (int i = 0; i < gas.SpeciesCount; i++) massFlux += flux[i];
        double radiation = boundaryPerturbation * boundaryPerturbation / load.Resistance;
        double acousticPower = (incident * incident - reflected * reflected) / z0;
        // Positive Euler flux points into the engine; outgoing acoustic power is negative there.
        // Keep mean enthalpy transport and the linear acoustic port power in one conservative face flux.
        flux[gas.Energy] = massFlux * baseEnthalpy - acousticPower / area;
        return new(incident, totalPressure, totalOutwardVelocity, stateRate, radiation,
            StoredEnergy(inertialVolumeFlow), acousticPower);
    }
}
