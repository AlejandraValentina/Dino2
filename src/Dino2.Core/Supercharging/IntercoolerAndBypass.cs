namespace Dino2.Core.Supercharging;

public enum IntercoolerModelKind { Effectiveness, EffectivenessNTU }

public sealed record IntercoolerParameters(IntercoolerModelKind Kind, double Effectiveness,
    double NTU, double CoolantCapacityRateWPerK, double CoolantTemperatureK, double FaceAreaM2,
    double PressureLossCoefficient)
{
    public void Validate()
    {
        if (Kind == IntercoolerModelKind.Effectiveness &&
            !(Effectiveness >= 0 && Effectiveness <= 1))
            throw new ArgumentException("Efectividad del intercooler fuera de [0, 1].");
        if (Kind == IntercoolerModelKind.EffectivenessNTU &&
            !(NTU > 0 && NTU <= 20 && CoolantCapacityRateWPerK > 0))
            throw new ArgumentException("Modelo NTU: NTU en (0, 20] y capacidad térmica del refrigerante positiva [W/K].");
        if (!(CoolantTemperatureK >= 200 && CoolantTemperatureK <= 1500) || !(FaceAreaM2 > 0) ||
            !(PressureLossCoefficient >= 0 && PressureLossCoefficient <= 50))
            throw new ArgumentException("Intercooler: temperatura de refrigerante, área frontal y coeficiente de pérdida inválidos.");
    }
}

public sealed record IntercoolerEvaluation(double OutletTemperatureK, double PressureDropPa,
    double HeatExtractedW, double EffectivenessUsed, double MassFlowKgPerS);

/// <summary>
/// Intercooler as a zero-state heat exchanger on the charge stream. Mass and species pass
/// unchanged; the energy removed is reported as an explicit heat term so the network ledger
/// closes. Basic level: prescribed effectiveness
///   eps = (T1 − T2)/(T1 − Tcool)  with eps in [0,1] (outlet never below coolant temperature).
/// Advanced level: effectiveness–NTU for crossflow with both fluids unmixed,
///   eps = 1 − exp((NTU^0.22/Cr)·(exp(−Cr·NTU^0.78) − 1)),  Cr = Cmin/Cmax,
/// with the charge stream capacity rate mdot·cp and the declared coolant capacity rate.
/// Pressure drop: dp = K·½·rho1·u1² at the declared frontal area (K from user data/literature).
/// Wall thermal mass (experimental level) is intentionally not integrated in 1.5.
/// </summary>
public static class IntercoolerModel
{
    public static IntercoolerEvaluation Evaluate(IntercoolerParameters parameters, CompressorInlet inlet,
        double massFlowKgPerS)
    {
        parameters.Validate();
        inlet.Validate();
        if (!(massFlowKgPerS >= 0 && double.IsFinite(massFlowKgPerS)))
            throw new ArgumentException("Caudal másico del intercooler inválido.");
        double cp = inlet.HeatCapacityJPerKgK;
        double t1 = inlet.TemperatureK, tCool = parameters.CoolantTemperatureK;
        double effectiveness;
        if (parameters.Kind == IntercoolerModelKind.Effectiveness)
            effectiveness = parameters.Effectiveness;
        else
        {
            double cCharge = massFlowKgPerS * cp;
            double cMin = Math.Min(cCharge, parameters.CoolantCapacityRateWPerK);
            double cMax = Math.Max(cCharge, parameters.CoolantCapacityRateWPerK);
            double cr = cMax > 0 ? cMin / cMax : 0;
            double ntu = parameters.NTU;
            effectiveness = cr < 1e-9
                ? 1 - Math.Exp(-ntu)
                : 1 - Math.Exp(Math.Pow(ntu, .22) / cr * (Math.Exp(-cr * Math.Pow(ntu, .78)) - 1));
            effectiveness = Math.Clamp(effectiveness, 0, 1);
            // Effectiveness is defined on Cmin; convert to the stream temperature ratio.
            double qMax = cMin * (t1 - tCool);
            double q = effectiveness * qMax;
            double t2 = massFlowKgPerS > 0 ? t1 - q / (massFlowKgPerS * cp) : t1;
            double u1 = massFlowKgPerS > 0 ? massFlowKgPerS / (inlet.DensityKgM3 * parameters.FaceAreaM2) : 0;
            double dp = parameters.PressureLossCoefficient * .5 * inlet.DensityKgM3 * u1 * u1;
            return new(t2, dp, q, effectiveness, massFlowKgPerS);
        }
        double t2Basic = t1 - effectiveness * (t1 - tCool);
        if (t2Basic < tCool) t2Basic = tCool;
        double qBasic = massFlowKgPerS * cp * (t1 - t2Basic);
        double u = massFlowKgPerS > 0 ? massFlowKgPerS / (inlet.DensityKgM3 * parameters.FaceAreaM2) : 0;
        double dpBasic = parameters.PressureLossCoefficient * .5 * inlet.DensityKgM3 * u * u;
        return new(t2Basic, dpBasic, qBasic, effectiveness, massFlowKgPerS);
    }
}

public enum BypassOpeningMode { Fixed, SpeedSchedule, PressureProportional }

public sealed record BypassSchedulePoint(double EngineSpeedRpm, double OpeningFraction);

public sealed record BypassParameters(BypassOpeningMode OpeningMode, double GeometricAreaM2,
    double DischargeCoefficient, double FixedFraction, IReadOnlyList<BypassSchedulePoint>? Schedule,
    double TargetPressurePa, double PressureGainPerPa, double BaseFraction)
{
    public void Validate()
    {
        if (!(GeometricAreaM2 > 0 && GeometricAreaM2 <= 1) || !(DischargeCoefficient > 0 && DischargeCoefficient <= 1) ||
            !(BaseFraction >= 0 && BaseFraction <= 1))
            throw new ArgumentException("Bypass: área geométrica (0, 1] m², Cd en (0, 1] y fracción base en [0, 1].");
        switch (OpeningMode)
        {
            case BypassOpeningMode.Fixed:
                if (!(FixedFraction >= 0 && FixedFraction <= 1)) throw new ArgumentException("Bypass fija: fracción en [0, 1].");
                break;
            case BypassOpeningMode.SpeedSchedule:
                if (Schedule is null || Schedule.Count < 2 ||
                    Schedule.Any(p => !(p.OpeningFraction >= 0 && p.OpeningFraction <= 1)) ||
                    Schedule.Zip(Schedule.Skip(1)).Any(p => p.Second.EngineSpeedRpm <= p.First.EngineSpeedRpm))
                    throw new ArgumentException("Bypass por régimen: tabla con ≥2 puntos, fracciones en [0,1] y régimen creciente.");
                break;
            case BypassOpeningMode.PressureProportional:
                if (!(TargetPressurePa > 0 && PressureGainPerPa >= 0))
                    throw new ArgumentException("Bypass por presión: presión objetivo positiva y ganancia no negativa.");
                break;
            default: throw new ArgumentOutOfRangeException(nameof(OpeningMode));
        }
    }

    /// <summary>Opening fraction is a pure function of the current stage state (engine speed, downstream pressure).</summary>
    public double OpeningFractionAt(double engineSpeedRpm, double downstreamPressurePa)
    {
        Validate();
        return OpeningMode switch
        {
            BypassOpeningMode.Fixed => FixedFraction,
            BypassOpeningMode.SpeedSchedule => ScheduleFraction(engineSpeedRpm),
            BypassOpeningMode.PressureProportional =>
                Math.Clamp(BaseFraction + PressureGainPerPa * (downstreamPressurePa - TargetPressurePa), 0, 1),
            _ => 0
        };
    }

    private double ScheduleFraction(double rpm)
    {
        var points = Schedule!;
        if (rpm <= points[0].EngineSpeedRpm) return points[0].OpeningFraction;
        if (rpm >= points[^1].EngineSpeedRpm) return points[^1].OpeningFraction;
        for (int i = 0; i < points.Count - 1; i++)
            if (rpm >= points[i].EngineSpeedRpm && rpm <= points[i + 1].EngineSpeedRpm)
            {
                double f = (rpm - points[i].EngineSpeedRpm) / (points[i + 1].EngineSpeedRpm - points[i].EngineSpeedRpm);
                return points[i].OpeningFraction + f * (points[i + 1].OpeningFraction - points[i].OpeningFraction);
            }
        return points[^1].OpeningFraction;
    }
}

public sealed record BypassEvaluation(double MassFlowKgPerS, double OpeningFraction);

/// <summary>
/// Bypass/recirculation valve as a compressible orifice between two volumes. Flow is signed
/// (reverse flow is carried with the downstream donor state) and uses the same Saint-Venant
/// nozzle function as the compressor leakage paths. The opening acts on the physical area;
/// pressure never jumps to a setpoint — the volume dynamics decide the pressure. The
/// pressure-proportional mode senses the upstream (high-side/discharge) pressure, as a
/// relief/recirculation valve does; the sensed pressure is the second OpeningFractionAt input.
/// </summary>
public static class BypassValveModel
{
    public static BypassEvaluation Evaluate(BypassParameters parameters, CompressorInlet upstream,
        CompressorInlet downstream, double engineSpeedRpm)
    {
        parameters.Validate();
        upstream.Validate();
        downstream.Validate();
        double fraction = parameters.OpeningFractionAt(engineSpeedRpm, upstream.PressurePa);
        double area = parameters.GeometricAreaM2 * parameters.DischargeCoefficient * fraction;
        double mdot = upstream.PressurePa >= downstream.PressurePa
            ? NozzleFlow.MassFlow(area, upstream.PressurePa, upstream.TemperatureK, upstream.Gamma,
                upstream.GasConstantJPerKgK, downstream.PressurePa)
            : -NozzleFlow.MassFlow(area, downstream.PressurePa, downstream.TemperatureK, downstream.Gamma,
                downstream.GasConstantJPerKgK, upstream.PressurePa);
        return new(mdot, fraction);
    }
}
