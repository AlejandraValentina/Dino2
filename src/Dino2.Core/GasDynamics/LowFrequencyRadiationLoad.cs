using System.Numerics;

namespace Dino2.Core.GasDynamics;

public sealed record RadiationCoefficients(double EndCorrection, double ResistanceCoefficient)
{
    public void Validate()
    {
        if (!(EndCorrection > 0) || !(ResistanceCoefficient > 0) ||
            !double.IsFinite(EndCorrection + ResistanceCoefficient))
            throw new ArgumentException("Radiation coefficients must be finite and positive.");
    }
}

public readonly record struct RadiationState(double InertialVolumeFlowM3PerS);
public readonly record struct RadiationStep(RadiationState State, double MeanReflectedPressurePa,
    double IncidentEnergyJ, double ReflectedEnergyJ, double StorageChangeJ, double RadiatedEnergyJ)
{
    public double EnergyResidualJ => IncidentEnergyJ - ReflectedEnergyJ - StorageChangeJ - RadiatedEnergyJ;
}

/// <summary>
/// One-pole passive realization for a circular pipe end, with no mean flow.
/// Z(s)=Ls/(1+sL/R) matches the low-ka resistance and end correction.
/// The reference plane is the geometric end of the pipe.
/// </summary>
public sealed class LowFrequencyRadiationLoad
{
    public double CharacteristicImpedance { get; }
    public double Resistance { get; }
    public double Inertance { get; }

    public LowFrequencyRadiationLoad(double radiusM, double densityKgPerM3, double soundSpeedMPerS, bool flanged)
        : this(radiusM, densityKgPerM3, soundSpeedMPerS, flanged ? .8216 : .6133, flanged ? .5 : .25) { }

    public LowFrequencyRadiationLoad(double radiusM, double densityKgPerM3, double soundSpeedMPerS,
        double endCorrection, double resistanceCoefficient)
    {
        if (!(radiusM > 0 && densityKgPerM3 > 0 && soundSpeedMPerS > 0 && endCorrection > 0 && resistanceCoefficient > 0) ||
            !double.IsFinite(radiusM + densityKgPerM3 + soundSpeedMPerS + endCorrection + resistanceCoefficient))
            throw new ArgumentOutOfRangeException(nameof(radiusM), "The radiation geometry and passive load coefficients must be finite and positive.");
        CharacteristicImpedance = densityKgPerM3 * soundSpeedMPerS / (Math.PI * radiusM * radiusM);
        Inertance = CharacteristicImpedance * endCorrection * radiusM / soundSpeedMPerS;
        Resistance = CharacteristicImpedance * endCorrection * endCorrection / resistanceCoefficient;
    }

    // exp(i omega t) convention at the same geometric plane as the transient load.
    internal Complex ImpedanceAtAngularFrequency(double angularFrequencyRadPerS)
    {
        Complex inertive = new(0, angularFrequencyRadPerS * Inertance);
        return inertive / (Complex.One + inertive / Resistance);
    }

    /// <summary>Exact evolution under a constant outgoing incident plane-wave pressure.</summary>
    public RadiationStep Advance(double incidentPressurePa, RadiationState initial, double seconds)
    {
        if (!(seconds > 0) || !double.IsFinite(incidentPressurePa + initial.InertialVolumeFlowM3PerS + seconds))
            throw new ArgumentOutOfRangeException(nameof(seconds));

        double z0 = CharacteristicImpedance;
        double r = Resistance;
        double effectiveResistance = r * z0 / (r + z0);
        double rate = effectiveResistance / Inertance;
        double target = 2 * incidentPressurePa / z0;
        double departure = initial.InertialVolumeFlowM3PerS - target;
        double end = target + departure * Math.Exp(-rate * seconds);
        double linear = IntegralDecay(rate, seconds), quadratic = IntegralDecay(2 * rate, seconds);
        double pressureAmplitude = -effectiveResistance * departure;
        double incoming = incidentPressurePa * incidentPressurePa * seconds / z0;
        double reflected = (incidentPressurePa * incidentPressurePa * seconds -
            2 * incidentPressurePa * pressureAmplitude * linear + pressureAmplitude * pressureAmplitude * quadratic) / z0;
        double stored = .5 * Inertance * (end - initial.InertialVolumeFlowM3PerS) *
            (end + initial.InertialVolumeFlowM3PerS);
        double radiated = pressureAmplitude * pressureAmplitude * quadratic / r;
        return new(new(end), pressureAmplitude * linear / seconds - incidentPressurePa,
            incoming, reflected, stored, radiated);
    }

    private static double IntegralDecay(double rate, double seconds) => -double.ExpM1(-rate * seconds) / rate;
}
