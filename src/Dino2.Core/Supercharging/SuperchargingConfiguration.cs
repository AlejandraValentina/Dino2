namespace Dino2.Core.Supercharging;

/// <summary>
/// Shaft drive source of a compressor component. Crankshaft is the mechanically driven
/// supercharger of Dino2 1.5. TurboShaft is reserved for the 1.6 turbine coupling: the
/// same compression component accepts an externally imposed shaft speed, so 1.6 reuses
/// this contract without touching the compressor models or maps.
/// </summary>
public enum CompressorDriveSource { Crankshaft, TurboShaft }

public enum GasLinkComponentKind { CompressorRoots, CompressorScrew, CompressorCentrifugal, Intercooler, BypassRecirculation }

/// <summary>
/// Physical component carried by one gas-network link (flat record for JSON persistence:
/// kind-specific fields are validated per kind; unused fields stay at their defaults).
/// The link endpoints remain ordinary network nodes (boundary/mixed volumes); the
/// component law replaces the Riemann flux of that link with a conservative signed flux
/// plus explicit work/heat source terms booked to per-cycle ledgers.
/// </summary>
public sealed record GasLinkComponent(GasLinkComponentKind Kind)
{
    public CompressorDriveSource DriveSource { get; init; } = CompressorDriveSource.Crankshaft;
    public double DriveRatio { get; init; } = 1;
    public double MechanicalEfficiency { get; init; } = .95;
    public string? Provenance { get; init; }
    // Positive-displacement compressors
    public double DisplacementM3PerRev { get; init; }
    public double EffectiveLeakageAreaM2 { get; init; }
    public double BuiltInVolumeRatio { get; init; }
    // Centrifugal compressor
    public CompressorMap? Map { get; init; }
    public double MaximumShaftSpeedRpm { get; init; }
    // Intercooler
    public IntercoolerModelKind IntercoolerKind { get; init; }
    public double Effectiveness { get; init; }
    public double NTU { get; init; }
    public double CoolantCapacityRateWPerK { get; init; }
    public double CoolantTemperatureK { get; init; }
    public double FaceAreaM2 { get; init; }
    public double PressureLossCoefficient { get; init; }
    // Bypass valve
    public BypassOpeningMode OpeningMode { get; init; }
    public double GeometricAreaM2 { get; init; }
    public double DischargeCoefficient { get; init; } = .7;
    public double FixedFraction { get; init; }
    public IReadOnlyList<BypassSchedulePoint>? Schedule { get; init; }
    public double TargetPressurePa { get; init; }
    public double PressureGainPerPa { get; init; }
    public double BaseFraction { get; init; }

    public RootsCompressorParameters RootsParameters => new(DisplacementM3PerRev, EffectiveLeakageAreaM2, MechanicalEfficiency);
    public ScrewCompressorParameters ScrewParameters => new(DisplacementM3PerRev, BuiltInVolumeRatio, EffectiveLeakageAreaM2, MechanicalEfficiency);
    public IntercoolerParameters IntercoolerParameters => new(IntercoolerKind, Effectiveness, NTU,
        CoolantCapacityRateWPerK, CoolantTemperatureK, FaceAreaM2, PressureLossCoefficient);
    public BypassParameters BypassParameters => new(OpeningMode, GeometricAreaM2, DischargeCoefficient,
        FixedFraction, Schedule, TargetPressurePa, PressureGainPerPa, BaseFraction);

    public void Validate()
    {
        if (DriveSource == CompressorDriveSource.TurboShaft)
            throw new NotSupportedException("El accionamiento por turbina (eje turbo) corresponde a Dino2 1.6 y no está implementado en 1.5.");
        switch (Kind)
        {
            case GasLinkComponentKind.CompressorRoots:
                RootsParameters.Validate();
                ValidateDrive();
                break;
            case GasLinkComponentKind.CompressorScrew:
                ScrewParameters.Validate();
                ValidateDrive();
                break;
            case GasLinkComponentKind.CompressorCentrifugal:
                if (Map is null) throw new ArgumentException("El compresor centrífugo requiere un mapa validado (CSV/JSON o sintético identificado).");
                Map.Validate();
                if (!(MaximumShaftSpeedRpm >= 0 && double.IsFinite(MaximumShaftSpeedRpm)))
                    throw new ArgumentException("Límite de régimen del eje centrífugo inválido.");
                ValidateDrive();
                break;
            case GasLinkComponentKind.Intercooler:
                IntercoolerParameters.Validate();
                if (!(PressureLossCoefficient > 0))
                    throw new ArgumentException("El intercooler en red requiere coeficiente de pérdida de presión positivo: define su ley de caudal.");
                break;
            case GasLinkComponentKind.BypassRecirculation:
                BypassParameters.Validate();
                break;
            default: throw new ArgumentOutOfRangeException(nameof(Kind));
        }
    }

    private void ValidateDrive()
    {
        if (!(DriveRatio > 0 && DriveRatio <= 30))
            throw new ArgumentException("Relación de transmisión del compresor fuera de (0, 30].");
        if (!(MechanicalEfficiency > .5 && MechanicalEfficiency <= 1))
            throw new ArgumentException("Rendimiento mecánico fuera de (0.5, 1].");
    }
}

/// <summary>One component evaluation at a network stage state (signed mass flow, explicit work/heat).</summary>
public sealed record GasComponentEvaluation(double MassFlowKgPerS, double WorkIntoGasW, double HeatIntoGasW,
    CompressorDomainStatus DomainStatus, CompressorEvaluation? Compressor, IntercoolerEvaluation? Intercooler,
    BypassEvaluation? Bypass);

/// <summary>Dispatches one link component at one stage state. Pure and stateless, as the integrator requires.</summary>
public static class GasLinkComponentEvaluator
{
    public static GasComponentEvaluation Evaluate(GasLinkComponent component, CompressorInlet upstream,
        CompressorInlet downstream, double engineSpeedRpm)
    {
        component.Validate();
        if (!(engineSpeedRpm >= 0 && double.IsFinite(engineSpeedRpm)))
            throw new ArgumentException("Régimen del motor inválido para el componente de sobrealimentación.");
        double shaftRpm = component.DriveRatio * engineSpeedRpm;
        switch (component.Kind)
        {
            case GasLinkComponentKind.CompressorRoots:
            {
                var evaluation = RootsCompressorModel.Evaluate(component.RootsParameters, upstream, shaftRpm, downstream.PressurePa);
                return new(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null);
            }
            case GasLinkComponentKind.CompressorScrew:
            {
                var evaluation = ScrewCompressorModel.Evaluate(component.ScrewParameters, upstream, shaftRpm, downstream.PressurePa);
                return new(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null);
            }
            case GasLinkComponentKind.CompressorCentrifugal:
            {
                var model = new CentrifugalCompressorModel(component.Map!,
                    component.MechanicalEfficiency, component.MaximumShaftSpeedRpm > 0 ? component.MaximumShaftSpeedRpm : null);
                var evaluation = model.Evaluate(upstream, shaftRpm, downstream.PressurePa);
                return new(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null);
            }
            case GasLinkComponentKind.Intercooler:
            {
                // The declared pressure-drop correlation is the flow law of the link:
                // mdot = A·sqrt(2·rho_donor·|dp|/K), signed by the pressure difference.
                var parameters = component.IntercoolerParameters;
                double dp = upstream.PressurePa - downstream.PressurePa;
                var donor = dp >= 0 ? upstream : downstream;
                double velocity = parameters.PressureLossCoefficient > 0
                    ? Math.Sqrt(2 * Math.Abs(dp) / (parameters.PressureLossCoefficient * donor.DensityKgM3))
                    : 0;
                double mdot = Math.Sign(dp) * donor.DensityKgM3 * velocity * parameters.FaceAreaM2;
                var evaluation = IntercoolerModel.Evaluate(parameters, donor, Math.Abs(mdot));
                // Heat is extracted from the donor stream; booked as heat into the gas (negative when cooling).
                double heatIntoGas = -evaluation.HeatExtractedW * Math.Sign(mdot == 0 ? 1 : mdot);
                return new(mdot, 0, heatIntoGas, CompressorDomainStatus.Inside, null, evaluation, null);
            }
            case GasLinkComponentKind.BypassRecirculation:
            {
                var evaluation = BypassValveModel.Evaluate(component.BypassParameters, upstream, downstream, engineSpeedRpm);
                return new(evaluation.MassFlowKgPerS, 0, 0, CompressorDomainStatus.Inside, null, null, evaluation);
            }
            default: throw new ArgumentOutOfRangeException(nameof(component));
        }
    }
}

/// <summary>Per-cycle integrated diagnostics of one network component link (from its ledger).</summary>
public sealed record CompressorLinkSummary(string LinkId, GasLinkComponentKind Kind,
    double MassPerCycleKg, double AverageMassFlowKgPerS, double WorkIntoGasJPerCycle,
    double ShaftWorkJPerCycle, double HeatIntoGasJPerCycle, CompressorDomainStatus DomainStatus,
    string? Detail);

/// <summary>Supercharging state of one converged operating point.</summary>
public sealed record SuperchargingPointSummary(double CompressorWorkJPerCycle, double CompressorPowerW,
    double ShaftPowerW, IReadOnlyList<CompressorLinkSummary> Links, CompressorDomainStatus WorstDomainStatus,
    bool PrescribedMode)
{
    public static SuperchargingPointSummary Prescribed() => new(0, 0, 0, [],
        CompressorDomainStatus.Inside, true);
    public static SuperchargingPointSummary None => new(0, 0, 0, [], CompressorDomainStatus.Inside, false);
}

/// <summary>
/// Prescribed intake pressure mode (reference/sensitivity boundary condition, §5):
/// absolute intake pressure and temperature imposed at the engine inlet boundary.
/// This mode books NO compressor work: net power therefore excludes the cost of
/// generating the pressure and must be labelled as such (the applications do).
/// </summary>
public sealed record PrescribedBoost(double PressurePa, double TemperatureK, double AmbientPressurePa = 101325,
    double PlenumVolumeM3 = 0, double IntakePressureLossFraction = 0)
{
    public double GaugePressurePa => PressurePa - AmbientPressurePa;
    public double PressureRatio => AmbientPressurePa > 0 ? PressurePa / AmbientPressurePa : 0;

    public void Validate()
    {
        if (!(PressurePa >= 20000 && PressurePa <= 300000) || !(TemperatureK >= 250 && TemperatureK <= 600) ||
            !(AmbientPressurePa > 0 && AmbientPressurePa <= 300000) ||
            !(PlenumVolumeM3 >= 0 && PlenumVolumeM3 <= 1) ||
            !(IntakePressureLossFraction >= 0 && IntakePressureLossFraction < .9))
            throw new ArgumentException("Admisión prescrita: presión absoluta 20–300 kPa, temperatura 250–600 K, ambiente válido y pérdida de admisión en [0, 0.9).");
    }
}
