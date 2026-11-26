using System.Numerics;

namespace Dino2.Core.GasDynamics;

/// <summary>Plane-wave, compact-end reference and passive small-signal aperture model for 15D.</summary>
public static class AcousticModels
{
    /// <summary>Dimensionless radiation impedance z=Z/Z0 for a rigid circular pipe in the ka&lt;0.3 limit.</summary>
    public static Complex LowFrequencyRadiationImpedance(double ka, bool flanged)
    {
        if (!(ka >= 0 && ka <= .3) || !double.IsFinite(ka))
            throw new ArgumentOutOfRangeException(nameof(ka), "La aproximación de baja frecuencia requiere 0≤ka≤0.3.");
        double resistance = (flanged ? .5 : .25) * ka * ka;
        double reactance = (flanged ? .8216 : .6133) * ka;
        return new(resistance, reactance);
    }

    public static Complex PressureReflectionCoefficient(Complex normalizedImpedance)
    {
        Complex denominator = normalizedImpedance + Complex.One;
        if (denominator.Magnitude <= 1e-15) throw new ArgumentException("Impedancia singular en el plano de referencia.");
        return (normalizedImpedance - Complex.One) / denominator;
    }

    /// <summary>Normalized outgoing power fraction for a passive single-mode termination.</summary>
    public static double PowerTransmission(Complex normalizedImpedance)
    {
        if (normalizedImpedance.Real < -1e-12)
            throw new ArgumentOutOfRangeException(nameof(normalizedImpedance), "La carga activa no es una terminación pasiva.");
        Complex reflection = PressureReflectionCoefficient(normalizedImpedance);
        return 1 - reflection.Magnitude * reflection.Magnitude;
    }

    /// <summary>Impedance R+iωM under the exp(iωt) convention; R is incremental beyond the calibrated DC law.</summary>
    public static Complex PassiveApertureImpedance(double angularFrequencyRadPerS,
        double inertanceKgPerM4, double resistancePaSPerM3)
    {
        if (!(angularFrequencyRadPerS >= 0) || !(inertanceKgPerM4 > 0) || !(resistancePaSPerM3 >= 0) ||
            !double.IsFinite(angularFrequencyRadPerS + inertanceKgPerM4 + resistancePaSPerM3))
            throw new ArgumentOutOfRangeException(nameof(angularFrequencyRadPerS));
        return new(resistancePaSPerM3, angularFrequencyRadPerS * inertanceKgPerM4);
    }

    public static PassiveApertureState AdvancePassiveAperture(double pressureDifferencePa,
        double inertanceKgPerM4, double resistancePaSPerM3, PassiveApertureState initial, double dtSeconds)
    {
        if (!(inertanceKgPerM4 > 0) || !(resistancePaSPerM3 >= 0) || !(dtSeconds >= 0) ||
            !double.IsFinite(pressureDifferencePa + inertanceKgPerM4 + resistancePaSPerM3 +
                initial.VolumeFlowM3PerS + dtSeconds)) throw new ArgumentOutOfRangeException(nameof(dtSeconds));
        double q;
        if (resistancePaSPerM3 == 0)
            q = initial.VolumeFlowM3PerS + pressureDifferencePa * dtSeconds / inertanceKgPerM4;
        else
        {
            double decay = Math.Exp(-resistancePaSPerM3 * dtSeconds / inertanceKgPerM4);
            q = initial.VolumeFlowM3PerS * decay + pressureDifferencePa / resistancePaSPerM3 * (1 - decay);
        }
        return new(q, .5 * inertanceKgPerM4 * q * q);
    }
}

public readonly record struct PassiveApertureState(double VolumeFlowM3PerS, double StoredEnergyJ);

public readonly record struct WallThermalState(double TemperatureK);
public readonly record struct WallThermalStep(WallThermalState State, double GasToWallJ, double EnvironmentToWallJ,
    double StorageChangeJ)
{
    public double EnergyResidualJ => GasToWallJ + EnvironmentToWallJ - StorageChangeJ;
}

/// <summary>Exact constant-boundary solution of a lumped gas–wall–environment thermal node.</summary>
public static class WallThermalModel
{
    public static WallThermalStep Advance(double gasTemperatureK, double environmentTemperatureK,
        double gasConductanceWK, double environmentConductanceWK, double heatCapacityJK,
        WallThermalState initial, double dtSeconds)
    {
        if (!(gasTemperatureK > 0 && environmentTemperatureK > 0 && initial.TemperatureK > 0) ||
            !(gasConductanceWK >= 0 && environmentConductanceWK >= 0 && gasConductanceWK + environmentConductanceWK > 0) ||
            !(heatCapacityJK > 0 && dtSeconds >= 0) ||
            !double.IsFinite(gasTemperatureK + environmentTemperatureK + gasConductanceWK +
                environmentConductanceWK + heatCapacityJK + initial.TemperatureK + dtSeconds))
            throw new ArgumentOutOfRangeException(nameof(dtSeconds));
        double conductance = gasConductanceWK + environmentConductanceWK;
        double equilibrium = (gasConductanceWK * gasTemperatureK + environmentConductanceWK * environmentTemperatureK) /
            conductance;
        double rate = conductance / heatCapacityJK;
        double decay = Math.Exp(-rate * dtSeconds);
        double finalTemperature = equilibrium + (initial.TemperatureK - equilibrium) * decay;
        double integratedDifference = (initial.TemperatureK - equilibrium) * (1 - decay) / rate;
        double gasHeat = gasConductanceWK * ((gasTemperatureK - equilibrium) * dtSeconds - integratedDifference);
        double environmentHeat = environmentConductanceWK * ((environmentTemperatureK - equilibrium) * dtSeconds - integratedDifference);
        double storage = heatCapacityJK * (finalTemperature - initial.TemperatureK);
        return new(new(finalTemperature), gasHeat, environmentHeat, storage);
    }
}
