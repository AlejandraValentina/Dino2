namespace Dino2.Core.Supercharging;

/// <summary>Frozen-composition inlet state handed to every compressor model (SI).</summary>
public readonly record struct CompressorInlet(double PressurePa, double TemperatureK, double DensityKgM3,
    double Gamma, double GasConstantJPerKgK)
{
    public double HeatCapacityJPerKgK => Gamma * GasConstantJPerKgK / (Gamma - 1);
    public double PressureRatioTo(double dischargePressurePa) => dischargePressurePa / PressurePa;

    internal void Validate()
    {
        if (!(PressurePa > 0 && double.IsFinite(PressurePa)) || !(TemperatureK >= 200 && TemperatureK <= 1500) ||
            !(DensityKgM3 > 0 && double.IsFinite(DensityKgM3)) || !(Gamma > 1.05 && Gamma < 1.9) ||
            !(GasConstantJPerKgK > 0 && double.IsFinite(GasConstantJPerKgK)))
            throw new ArgumentException("Estado de entrada del compresor fuera del dominio termodinámico declarado.");
    }
}

public enum CompressorDomainStatus { Inside, Surge, Choke, Overspeed, OutsideMap, ReverseFlow }

/// <summary>Steady evaluation of one compression component at one instant.</summary>
public sealed record CompressorEvaluation(double MassFlowKgPerS, double PressureRatio,
    double DischargeTemperatureK, double SpecificWorkJPerKg, double GasPowerW, double ShaftPowerW,
    double MechanicalLossW, double? IsentropicEfficiency, double? VolumetricEfficiency,
    double CorrectedMassFlowKgPerS, double CorrectedSpeedRpm, CompressorDomainStatus DomainStatus,
    string? Detail);

internal static class NozzleFlow
{
    /// <summary>
    /// Compressible nozzle mass flow through effective area Cd·A [m²] from the upstream
    /// stagnation state (pUp,TUp) to pDown [Pa]; signed by the caller order. Saint-Venant
    /// function with the critical pressure ratio of a perfect gas (gamma from the donor).
    /// </summary>
    internal static double MassFlow(double effectiveAreaM2, double pUpPa, double tUpK, double gamma, double r, double pDownPa)
    {
        if (!(effectiveAreaM2 >= 0) || !double.IsFinite(effectiveAreaM2)) return 0;
        if (effectiveAreaM2 == 0 || pUpPa <= 0) return 0;
        double ratio = Math.Clamp(pDownPa / pUpPa, 0, 1);
        double critical = Math.Pow(2 / (gamma + 1), gamma / (gamma - 1));
        double psi = ratio <= critical
            ? Math.Sqrt(gamma * Math.Pow(2 / (gamma + 1), (gamma + 1) / (gamma - 1)))
            : Math.Sqrt(2 * gamma / (gamma - 1) * (Math.Pow(ratio, 2 / gamma) - Math.Pow(ratio, (gamma + 1) / gamma)));
        return effectiveAreaM2 * pUpPa / Math.Sqrt(tUpK) * Math.Sqrt(gamma / r) * psi;
    }
}

public sealed record RootsCompressorParameters(double DisplacementM3PerRev, double EffectiveLeakageAreaM2,
    double MechanicalEfficiency)
{
    public void Validate()
    {
        if (!(DisplacementM3PerRev > 0 && DisplacementM3PerRev <= .05) ||
            !(EffectiveLeakageAreaM2 >= 0 && EffectiveLeakageAreaM2 <= .01) ||
            !(MechanicalEfficiency > .5 && MechanicalEfficiency <= 1))
            throw new ArgumentException("Parámetros Roots: desplazamiento (0, 0.05] m³/rev, fuga [0, 0.01] m², rendimiento mecánico (0.5, 1].");
    }
}

public sealed record ScrewCompressorParameters(double DisplacementM3PerRev, double BuiltInVolumeRatio,
    double EffectiveLeakageAreaM2, double MechanicalEfficiency)
{
    public void Validate()
    {
        if (!(DisplacementM3PerRev > 0 && DisplacementM3PerRev <= .05) ||
            !(BuiltInVolumeRatio >= 1.2 && BuiltInVolumeRatio <= 8) ||
            !(EffectiveLeakageAreaM2 >= 0 && EffectiveLeakageAreaM2 <= .01) ||
            !(MechanicalEfficiency > .5 && MechanicalEfficiency <= 1))
            throw new ArgumentException("Parámetros de tornillo: desplazamiento (0, 0.05] m³/rev, Vi [1.2, 8], fuga [0, 0.01] m², rendimiento mecánico (0.5, 1].");
    }
}

/// <summary>
/// Generic Roots model (Cole et al. / Brynych et al. lumped form): no internal compression.
/// The trapped pocket at suction pressure is exposed to discharge pressure (backflow
/// equalisation) and then expelled. Leakage is an equivalent nozzle from discharge to suction.
/// With volumetric efficiency eta_v and pressure ratio theta = p2/p1:
///   specific work per delivered kg  w = R·T1·(theta − 1)/eta_v
///   T2/T1 = 1 + ((gamma−1)/gamma)·(theta − 1)/eta_v
///   eta_is = [gamma/(gamma−1)]·eta_v·(theta^((gamma−1)/gamma) − 1)/(theta − 1)
/// Gas power delivered to the stream equals m_th·R·T1·(theta−1) identically, because
/// m_dot = eta_v·m_th; shaft power additionally carries the mechanical loss.
/// Domain: pressure ratios up to about 2.5–3 for automotive Roots units; beyond that the
/// lumped leakage/backflow description is flagged, not extrapolated silently.
/// </summary>
public static class RootsCompressorModel
{
    public static CompressorEvaluation Evaluate(RootsCompressorParameters parameters, CompressorInlet inlet,
        double shaftSpeedRpm, double dischargePressurePa)
    {
        parameters.Validate();
        inlet.Validate();
        if (!(shaftSpeedRpm >= 0 && double.IsFinite(shaftSpeedRpm)) || !(dischargePressurePa > 0))
            throw new ArgumentException("Régimen del eje o presión de descarga inválidos.");
        double theta = inlet.PressureRatioTo(dischargePressurePa);
        double gamma = inlet.Gamma, r = inlet.GasConstantJPerKgK, t1 = inlet.TemperatureK;
        double qTh = parameters.DisplacementM3PerRev * shaftSpeedRpm / 60;
        double mTh = inlet.DensityKgM3 * qTh;
        // One correction pass for the leakage donor temperature (discharge estimate).
        double etaV = 1;
        double mLeak = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            double t2Est = etaV > .05 ? t1 * (1 + (gamma - 1) / gamma * (theta - 1) / etaV) : t1;
            if (theta > 1)
                mLeak = NozzleFlow.MassFlow(parameters.EffectiveLeakageAreaM2, dischargePressurePa, t2Est, gamma, r,
                    inlet.PressurePa);
            else if (theta < 1)
                mLeak = -NozzleFlow.MassFlow(parameters.EffectiveLeakageAreaM2, inlet.PressurePa, t1, gamma, r,
                    dischargePressurePa);
            else mLeak = 0;
            etaV = mTh > 0 ? (mTh - mLeak) / mTh : 0;
        }
        double mdot = mTh - mLeak;
        bool reverse = mdot <= 0 || theta < 1;
        double gasPower = mdot > 0 && theta > 1 ? mTh * r * t1 * (theta - 1) : 0;
        double specificWork = mdot > 0 ? gasPower / mdot : 0;
        double t2 = t1 + (inlet.HeatCapacityJPerKgK > 0 ? specificWork / inlet.HeatCapacityJPerKgK : 0);
        double shaftPower = parameters.MechanicalEfficiency > 0 ? gasPower / parameters.MechanicalEfficiency : 0;
        double? etaIs = theta > 1.000001 && mdot > 0
            ? gamma / (gamma - 1) * Math.Max(etaV, 0) * (Math.Pow(theta, (gamma - 1) / gamma) - 1) / (theta - 1)
            : null;
        var status = reverse ? CompressorDomainStatus.ReverseFlow
            : theta > 3 ? CompressorDomainStatus.OutsideMap : CompressorDomainStatus.Inside;
        return new(mdot, theta, t2, specificWork, gasPower, shaftPower, shaftPower - gasPower, etaIs,
            mTh > 0 ? etaV : null, mdot, shaftSpeedRpm, status,
            status == CompressorDomainStatus.OutsideMap
                ? "Relación de presiones Roots fuera del dominio lumped habitual (θ>3): sin extrapolación del modelo."
                : status == CompressorDomainStatus.ReverseFlow
                    ? "Caudal neto nulo o inverso: la fuga/reflujo supera el desplazamiento a este régimen."
                    : null);
    }
}

/// <summary>
/// Generic dry-screw model with fixed built-in volume ratio Vi (ASHRAE/Stosic p–V idealisation).
/// Pocket compression is isentropic from suction to the built-in pressure ratio
/// Pi = Vi^gamma; constant-volume equalisation with the discharge line follows (backflow
/// when Pi &lt; PR, blowdown when Pi &gt; PR), then expulsion at discharge pressure.
/// Indicator work per unit suction volume:
///   W/V1 = p1·[ (Vi^(gamma−1) − 1)/(gamma−1) + PR/Vi − 1 ]
/// which reduces exactly to the isentropic specific work cp·T1·(PR^((gamma−1)/gamma)−1)
/// when Pi = PR. Leakage uses the same equivalent-nozzle lump as the Roots model but is a
/// separate parameter; all indicator work is booked into the delivered stream enthalpy and
/// the mechanical loss is reported separately so the shaft/gas split closes.
/// </summary>
public static class ScrewCompressorModel
{
    public static CompressorEvaluation Evaluate(ScrewCompressorParameters parameters, CompressorInlet inlet,
        double shaftSpeedRpm, double dischargePressurePa)
    {
        parameters.Validate();
        inlet.Validate();
        if (!(shaftSpeedRpm >= 0 && double.IsFinite(shaftSpeedRpm)) || !(dischargePressurePa > 0))
            throw new ArgumentException("Régimen del eje o presión de descarga inválidos.");
        double theta = inlet.PressureRatioTo(dischargePressurePa);
        double gamma = inlet.Gamma, r = inlet.GasConstantJPerKgK, t1 = inlet.TemperatureK;
        double vi = parameters.BuiltInVolumeRatio;
        double qTh = parameters.DisplacementM3PerRev * shaftSpeedRpm / 60;
        double mTh = inlet.DensityKgM3 * qTh;
        double mLeak = 0;
        if (theta > 1)
        {
            double t2Est = t1 * Math.Pow(Math.Max(theta, 1.000001), (gamma - 1) / gamma);
            mLeak = NozzleFlow.MassFlow(parameters.EffectiveLeakageAreaM2, dischargePressurePa, t2Est, gamma, r,
                inlet.PressurePa);
        }
        else if (theta < 1)
            mLeak = -NozzleFlow.MassFlow(parameters.EffectiveLeakageAreaM2, inlet.PressurePa, t1, gamma, r,
                dischargePressurePa);
        double mdot = mTh - mLeak;
        bool reverse = mdot <= 0 || theta < 1;
        double workPerSuctionVolume = theta > 1
            ? inlet.PressurePa * ((Math.Pow(vi, gamma - 1) - 1) / (gamma - 1) + theta / vi - 1)
            : 0;
        double indicatedPower = workPerSuctionVolume * qTh;
        double gasPower = mdot > 0 ? indicatedPower : 0;
        double specificWork = mdot > 0 ? gasPower / mdot : 0;
        double t2 = t1 + specificWork / inlet.HeatCapacityJPerKgK;
        double shaftPower = gasPower / parameters.MechanicalEfficiency;
        double? etaIs = theta > 1.000001 && specificWork > 0
            ? inlet.HeatCapacityJPerKgK * t1 * (Math.Pow(theta, (gamma - 1) / gamma) - 1) / specificWork
            : null;
        double builtIn = Math.Pow(vi, gamma);
        string? mismatch = theta <= 1.000001 || reverse ? null
            : builtIn < theta * .98 ? $"Subcompresión interna (Πi={builtIn:G3} < PR={theta:G3}): reflujo al abrir la descarga."
            : builtIn > theta * 1.02 ? $"Sobrecompresión interna (Πi={builtIn:G3} > PR={theta:G3}): soplado al abrir la descarga."
            : null;
        return new(mdot, theta, t2, specificWork, gasPower, shaftPower, shaftPower - gasPower, etaIs,
            mTh > 0 ? mdot / mTh : null, mdot, shaftSpeedRpm,
            reverse ? CompressorDomainStatus.ReverseFlow : CompressorDomainStatus.Inside, mismatch);
    }
}
