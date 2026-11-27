namespace Dino2.Core.GasDynamics;

public readonly record struct AcousticDuctStep(double ReturnedPressurePa, double InjectedEnergyJ,
    double ReturnedEnergyJ, double RadiatedEnergyJ, double LineStorageChangeJ, double LoadStorageChangeJ)
{
    public double EnergyResidualJ =>
        InjectedEnergyJ - ReturnedEnergyJ - RadiatedEnergyJ - LineStorageChangeJ - LoadStorageChangeJ;
}

/// <summary>
/// Linear plane waves in a straight uniform duct at rest, with an anechoic source
/// plane and a passive radiating termination. The time step is one cell transit.
/// </summary>
public sealed class LinearRadiatingDuct
{
    private readonly double[] incident;
    private readonly (double Pressure, double Energy)[] reflected;
    private readonly LowFrequencyRadiationLoad load;
    private readonly double bulkModulus;
    private RadiationState radiation;
    private int cell;

    public double StepSeconds { get; }

    public LinearRadiatingDuct(double lengthM, int cells, double radiusM,
        double densityKgPerM3, double soundSpeedMPerS, bool flanged)
    {
        if (!(lengthM > 0 && double.IsFinite(lengthM)) || cells < 1)
            throw new ArgumentOutOfRangeException(nameof(lengthM));
        load = new(radiusM, densityKgPerM3, soundSpeedMPerS, flanged);
        incident = new double[cells];
        reflected = new (double, double)[cells];
        StepSeconds = lengthM / (cells * soundSpeedMPerS);
        bulkModulus = densityKgPerM3 * soundSpeedMPerS * soundSpeedMPerS;
    }

    /// <summary>
    /// Advances exact characteristic transport for a piecewise constant source.
    /// Reflected pressure is averaged over the interval; its energy is integrated
    /// separately so averaging does not introduce a spurious wall loss.
    /// </summary>
    public AcousticDuctStep Advance(double incidentPressurePa)
    {
        if (!(Math.Abs(incidentPressurePa) <= .01 * bulkModulus))
            throw new ArgumentOutOfRangeException(nameof(incidentPressurePa), "La línea requiere perturbaciones acústicas pequeñas.");
        var returned = reflected[cell];
        var end = load.Advance(incident[cell], radiation, StepSeconds);
        radiation = end.State;
        incident[cell] = incidentPressurePa;
        reflected[cell] = (end.MeanReflectedPressurePa, end.ReflectedEnergyJ);
        cell = (cell + 1) % incident.Length;

        double injected = incidentPressurePa * incidentPressurePa * StepSeconds / load.CharacteristicImpedance;
        double stored = injected - end.IncidentEnergyJ + end.ReflectedEnergyJ - returned.Energy;
        return new(returned.Pressure, injected, returned.Energy, end.RadiatedEnergyJ, stored, end.StorageChangeJ);
    }
}
