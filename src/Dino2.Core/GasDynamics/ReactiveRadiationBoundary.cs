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
        double basePressure, double baseTemperature, double baseDensity, double baseSoundSpeed, bool flanged, RadiationCoefficients? coefficients = null)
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
        double radius = Math.Sqrt(area / Math.PI);
        load = coefficients is null ? new(radius, baseDensity, baseSoundSpeed, flanged) :
            new(radius, baseDensity, baseSoundSpeed, coefficients.EndCorrection, coefficients.ResistanceCoefficient);
        resistanceEffective = load.Resistance * load.CharacteristicImpedance /
            (load.Resistance + load.CharacteristicImpedance);
    }

    internal double StoredEnergy(double state) => .5 * load.Inertance * state * state;
    internal double TimeConstant => load.Inertance / resistanceEffective;
    internal double EquilibriumMemory(GasState interior) =>
        (interior.Pressure - basePressure) / load.CharacteristicImpedance - area * interior.Velocity;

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
        double incident = .5 * (pressurePerturbation + z0 * area * outwardVelocity);
        if (Math.Abs(incident) > .01 * basePressure)
            throw new ModelDomainException($"Onda incidente fuera del límite acústico del 1 %: a+ / pbase={incident / basePressure:R}.");
        double targetFlow = 2 * incident / z0;
        double stateRate = resistanceEffective / load.Inertance * (targetFlow - inertialVolumeFlow);
        double boundaryPerturbation = load.Inertance * stateRate;
        double reflected = boundaryPerturbation - incident;
        double totalPressure = basePressure + boundaryPerturbation;
        double totalOutwardVelocity = (incident - reflected) / (z0 * area);
        if (!(totalPressure > 0) || Math.Abs(boundaryPerturbation) > .01 * basePressure)
            throw new ModelDomainException($"La carga radiativa produjo Δpb/pbase={boundaryPerturbation / basePressure:R}, fuera del límite lineal del 1 %.");
        if (Math.Abs(totalOutwardVelocity) > .01 * baseSoundSpeed)
            throw new ModelDomainException($"La velocidad en la cara acústica produjo ub/cbase={totalOutwardVelocity / baseSoundSpeed:R}, fuera del límite lineal del 1 %.");

        // The load already supplies the incoming characteristic. A second Riemann solve
        // would change both the imposed pressure and the flow used by the acoustic ledger.
        bool leaving = totalOutwardVelocity >= 0;
        double velocity = -totalOutwardVelocity;
        double donorPressure = leaving ? interior.Pressure : basePressure;
        double donorDensity = leaving ? interior.Density : baseDensity;
        double donorSoundSpeed = leaving ? interior.SoundSpeed : baseSoundSpeed;
        double faceDensity = donorDensity + (totalPressure - donorPressure) / (donorSoundSpeed * donorSoundSpeed);
        double massFlux = faceDensity * velocity;
        for (int i = 0; i < gas.SpeciesCount; i++)
            flux[i] = massFlux * (leaving ? edge[i] / interior.Density : baseFractions[i]);
        flux[gas.Tag] = leaving ? massFlux * edge[gas.Tag] / interior.Density : 0;
        flux[gas.Momentum] = totalPressure + massFlux * velocity;
        double radiation = boundaryPerturbation * boundaryPerturbation / load.Resistance;
        double acousticPower = boundaryPerturbation * area * totalOutwardVelocity;
        // Positive Euler flux points into the engine; outgoing acoustic power is negative there.
        // Remove the first-order isentropic pressure contribution from the donor enthalpy
        // before adding the pressure work prescribed by the load.
        double advectedEnthalpy = leaving
            ? (interior.Energy + interior.Pressure) / interior.Density -
                .5 * interior.Velocity * interior.Velocity - pressurePerturbation / interior.Density
            : baseEnthalpy;
        flux[gas.Energy] = massFlux * (advectedEnthalpy + .5 * velocity * velocity) - acousticPower / area;
        return new(incident, totalPressure, totalOutwardVelocity, stateRate, radiation,
            StoredEnergy(inertialVolumeFlow), acousticPower);
    }
}
