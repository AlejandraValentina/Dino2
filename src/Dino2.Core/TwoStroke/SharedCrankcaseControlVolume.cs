using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Thermodynamic state of one real, well-mixed shared crankcase.</summary>
public sealed record SharedCrankcaseSnapshot(double VolumeM3, double MassKg, double TemperatureK,
    double PressurePa, double InternalEnergyJ, double FreshTracerKg, IReadOnlyList<double> SpeciesKg);

/// <summary>Conservative 0D thermodynamic kernel for the shared 2T crankcase.</summary>
/// <remarks>
/// This class owns exactly one species/energy/tracer inventory. All connected
/// cylinder faces must add signed fluxes to the same rates returned here. It is
/// also used as a standalone sealed-volume oracle. The coupled multi-cylinder
/// Heun solver stores the equivalent packed state in its joint vector and applies
/// these same signed-flow and pressure-work equations across all member faces.
/// </remarks>
public sealed class SharedCrankcaseControlVolume
{
    private readonly double[] speciesKg;
    private readonly double internalEnergyJ;
    private readonly double freshTracerKg;

    private SharedCrankcaseControlVolume(double[] speciesKg, double internalEnergyJ, double freshTracerKg)
    {
        this.speciesKg = speciesKg;
        this.internalEnergyJ = internalEnergyJ;
        this.freshTracerKg = freshTracerKg;
    }

    /// <summary>Create one inventory from a uniform ideal-gas initial condition.</summary>
    public static SharedCrankcaseControlVolume Initialize(ReadOnlySpan<double> massFractions,
        double pressurePa, double temperatureK, double volumeM3, double freshTracerFraction)
    {
        if (massFractions.Length != SpeciesThermodynamics.ExtendedCount ||
            !double.IsFinite(pressurePa + temperatureK + volumeM3 + freshTracerFraction) ||
            pressurePa <= 0 || temperatureK is < 200 or > 6000 || volumeM3 <= 0 ||
            freshTracerFraction is < 0 or > 1)
            throw new ArgumentException("Condición inicial inválida para el cárter compartido.");
        double sum = 0, gasConstant = 0;
        for (int i = 0; i < massFractions.Length; i++)
        {
            if (!double.IsFinite(massFractions[i]) || massFractions[i] < 0)
                throw new ArgumentException("Fracción de especie inválida en el cárter compartido.");
            sum += massFractions[i];
            gasConstant += massFractions[i] * 8.31446261815324 / SpeciesThermodynamics.MolecularWeight(i);
        }
        if (Math.Abs(sum - 1) > 1e-10 || gasConstant <= 0)
            throw new ArgumentException("Las fracciones de especies del cárter compartido deben sumar uno.");
        double mass = pressurePa * volumeM3 / (gasConstant * temperatureK);
        var species = massFractions.ToArray();
        for (int i = 0; i < species.Length; i++) species[i] *= mass;
        return new(species, SpeciesThermodynamics.Energy(species, temperatureK), mass * freshTracerFraction);
    }

    /// <summary>Thermodynamic state at the instantaneous common volume.</summary>
    public SharedCrankcaseSnapshot At(double volumeM3, double? internalEnergyOverrideJ = null)
    {
        if (!double.IsFinite(volumeM3) || volumeM3 <= 0)
            throw new ArgumentOutOfRangeException(nameof(volumeM3), "El volumen compartido debe ser finito y positivo.");
        double mass = SpeciesThermodynamics.TotalMass(speciesKg);
        double energy = internalEnergyOverrideJ ?? internalEnergyJ;
        double temperature = SpeciesThermodynamics.Temperature(speciesKg, energy);
        double pressure = mass * SpeciesThermodynamics.GasConstant(speciesKg) * temperature / volumeM3;
        return new(volumeM3, mass, temperature, pressure, energy, freshTracerKg,
            Array.AsReadOnly(speciesKg.ToArray()));
    }

    /// <summary>
    /// Evaluate one common-volume derivative from all connected faces. Species,
    /// enthalpy, and tracer flow are signed positive into the crankcase; pressure
    /// work is applied once using the total dV/dt of every connected piston.
    /// </summary>
    public SharedCrankcaseRate Rate(double volumeM3, double volumeDerivativeM3PerS,
        ReadOnlySpan<double> signedSpeciesFlowKgPerS, double signedEnthalpyFlowW,
        double signedFreshTracerFlowKgPerS, double? internalEnergyOverrideJ = null)
    {
        if (signedSpeciesFlowKgPerS.Length != speciesKg.Length ||
            !double.IsFinite(volumeDerivativeM3PerS + signedEnthalpyFlowW + signedFreshTracerFlowKgPerS))
            throw new ArgumentException("Flujo común de especie, entalpía o trazador incompatible.");
        foreach (double flow in signedSpeciesFlowKgPerS)
            if (!double.IsFinite(flow)) throw new ArgumentException("Flujo de especie no finito.");
        double pressure = At(volumeM3, internalEnergyOverrideJ).PressurePa;
        return new(signedSpeciesFlowKgPerS.ToArray(),
            signedEnthalpyFlowW - pressure * volumeDerivativeM3PerS,
            signedFreshTracerFlowKgPerS);
    }
}

/// <summary>Signed conservative derivatives for the common species, energy, and tracer inventory.</summary>
public sealed record SharedCrankcaseRate(IReadOnlyList<double> SpeciesKgPerS,
    double InternalEnergyW, double FreshTracerKgPerS);
