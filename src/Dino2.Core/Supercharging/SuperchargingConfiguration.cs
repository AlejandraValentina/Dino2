namespace Dino2.Core.Supercharging;

/// <summary>
/// Shaft drive source of a compressor component. The compressor solver stays independent
/// of its source: callers supply either crankshaft or common turbo-shaft speed.
/// </summary>
public enum CompressorDriveSource { Crankshaft, TurboShaft }

public enum GasLinkComponentKind { CompressorRoots, CompressorScrew, CompressorCentrifugal, Intercooler, BypassRecirculation, Turbine, Wastegate }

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
    public string? TurboShaftId { get; init; }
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
    public TurbineMap? TurbineMap { get; init; }
    public double TurbineEffectiveAreaM2 { get; init; }
    public double TurbineDischargeCoefficient { get; init; } = .8;
    public double TurbineTotalToTotalEfficiency { get; init; } = .7;
    public double TurbineMechanicalEfficiency { get; init; } = .95;
    public double TurbineMaximumExpansionRatio { get; init; } = 8;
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
        if (!Enum.IsDefined(DriveSource)) throw new ArgumentOutOfRangeException(nameof(DriveSource));
        if ((Kind is GasLinkComponentKind.Intercooler or GasLinkComponentKind.BypassRecirculation or GasLinkComponentKind.Turbine or GasLinkComponentKind.Wastegate) &&
            DriveSource != CompressorDriveSource.Crankshaft)
            throw new ArgumentException("La fuente de régimen solo aplica a compresores.");
        bool isCompressor = Kind is GasLinkComponentKind.CompressorRoots or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal;
        if (isCompressor && DriveSource == CompressorDriveSource.Crankshaft && TurboShaftId is not null)
            throw new ArgumentException("TurboShaftId solo se declara para compresores accionados por turbo.");
        if (isCompressor && DriveSource == CompressorDriveSource.TurboShaft && string.IsNullOrWhiteSpace(TurboShaftId))
            throw new ArgumentException("El compresor accionado por turbo requiere un identificador de eje.");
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
            case GasLinkComponentKind.Wastegate:
                BypassParameters.Validate();
                break;
            case GasLinkComponentKind.Turbine:
                if (string.IsNullOrWhiteSpace(TurboShaftId) ||
                    !(TurbineEffectiveAreaM2 > 0 && double.IsFinite(TurbineEffectiveAreaM2)) ||
                    !(TurbineDischargeCoefficient > 0 && TurbineDischargeCoefficient <= 1) ||
                    !(TurbineTotalToTotalEfficiency > 0 && TurbineTotalToTotalEfficiency <= 1) ||
                    !(TurbineMechanicalEfficiency > .5 && TurbineMechanicalEfficiency <= 1) ||
                    !(TurbineMaximumExpansionRatio > 1 && double.IsFinite(TurbineMaximumExpansionRatio)))
                    throw new ArgumentException("Parámetros de turbina fuera del dominio declarado.");
                TurbineMap?.Validate();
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
    BypassEvaluation? Bypass)
{
    public double CompressorShaftPowerW { get; init; }
    public double TurbineGasPowerW { get; init; }
    public double TurbineShaftPowerW { get; init; }
    public double MechanicalLossPowerW { get; init; }
    public TurbineMapEvaluation? TurbineMapPoint { get; init; }
    public TurbineEvaluation? Turbine { get; init; }
    public string? Detail => Compressor?.Detail ?? TurbineMapPoint?.Detail;
}

/// <summary>Dispatches one link component at one stage state. Pure and stateless, as the integrator requires.</summary>
public static class GasLinkComponentEvaluator
{
    public static GasComponentEvaluation Evaluate(GasLinkComponent component, CompressorInlet upstream,
        CompressorInlet downstream, double engineSpeedRpm, double? turboShaftSpeedRpm = null)
    {
        component.Validate();
        if (!(engineSpeedRpm >= 0 && double.IsFinite(engineSpeedRpm)))
            throw new ArgumentException("Régimen del motor inválido para el componente de sobrealimentación.");
        double shaftRpm = component.DriveSource switch
        {
            CompressorDriveSource.Crankshaft => component.DriveRatio * engineSpeedRpm,
            CompressorDriveSource.TurboShaft when turboShaftSpeedRpm is { } turboRpm && turboRpm >= 0 && double.IsFinite(turboRpm)
                => component.DriveRatio * turboRpm,
            CompressorDriveSource.TurboShaft => throw new InvalidOperationException(
                "La evaluación de este compresor requiere el régimen actual del eje turbo."),
            _ => throw new ArgumentOutOfRangeException(nameof(component.DriveSource))
        };
        switch (component.Kind)
        {
            case GasLinkComponentKind.CompressorRoots:
            {
                var evaluation = RootsCompressorModel.Evaluate(component.RootsParameters, upstream, shaftRpm, downstream.PressurePa);
                return new GasComponentEvaluation(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null)
                    { CompressorShaftPowerW = evaluation.ShaftPowerW, MechanicalLossPowerW = evaluation.MechanicalLossW };
            }
            case GasLinkComponentKind.CompressorScrew:
            {
                var evaluation = ScrewCompressorModel.Evaluate(component.ScrewParameters, upstream, shaftRpm, downstream.PressurePa);
                return new GasComponentEvaluation(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null)
                    { CompressorShaftPowerW = evaluation.ShaftPowerW, MechanicalLossPowerW = evaluation.MechanicalLossW };
            }
            case GasLinkComponentKind.CompressorCentrifugal:
            {
                var model = new CentrifugalCompressorModel(component.Map!,
                    component.MechanicalEfficiency, component.MaximumShaftSpeedRpm > 0 ? component.MaximumShaftSpeedRpm : null);
                var evaluation = model.Evaluate(upstream, shaftRpm, downstream.PressurePa);
                return new GasComponentEvaluation(evaluation.MassFlowKgPerS, evaluation.GasPowerW, 0, evaluation.DomainStatus, evaluation, null, null)
                    { CompressorShaftPowerW = evaluation.ShaftPowerW, MechanicalLossPowerW = evaluation.MechanicalLossW };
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
            case GasLinkComponentKind.Wastegate:
            {
                var evaluation = BypassValveModel.Evaluate(component.BypassParameters, upstream, downstream, engineSpeedRpm);
                return new(evaluation.MassFlowKgPerS, 0, 0, CompressorDomainStatus.Inside, null, null, evaluation);
            }
            case GasLinkComponentKind.Turbine:
            {
                var turbineInlet = new TurbineInlet(upstream.PressurePa, upstream.TemperatureK,
                    upstream.Gamma, upstream.GasConstantJPerKgK);
                if (downstream.PressurePa >= upstream.PressurePa)
                {
                    double reverse = NozzleFlow.MassFlow(component.TurbineEffectiveAreaM2 * component.TurbineDischargeCoefficient,
                        downstream.PressurePa, downstream.TemperatureK, downstream.Gamma,
                        downstream.GasConstantJPerKgK, upstream.PressurePa);
                    return new(-reverse, 0, 0, CompressorDomainStatus.ReverseFlow, null, null, null);
                }
                double flow;
                double efficiency = component.TurbineTotalToTotalEfficiency;
                TurbineMapEvaluation? mapResult = null;
                if (component.TurbineMap is { } map)
                {
                    if (turboShaftSpeedRpm is not { } mapSpeed)
                        throw new InvalidOperationException("La evaluación del mapa de turbina requiere el régimen del eje turbo.");
                    mapResult = map.Evaluate(turbineInlet, mapSpeed, downstream.PressurePa);
                    if (mapResult.DomainStatus != TurbineMapDomainStatus.Inside ||
                        mapResult.MassFlowKgPerS is not { } mappedFlow || mapResult.IsentropicEfficiency is not { } mappedEfficiency)
                        return new(0, 0, 0, CompressorDomainStatus.OutsideMap, null, null, null)
                            { TurbineMapPoint = mapResult };
                    flow = mappedFlow;
                    efficiency = mappedEfficiency;
                }
                else
                {
                    flow = NozzleFlow.MassFlow(component.TurbineEffectiveAreaM2 * component.TurbineDischargeCoefficient,
                        upstream.PressurePa, upstream.TemperatureK, upstream.Gamma,
                        upstream.GasConstantJPerKgK, downstream.PressurePa);
                }
                var turbine = new GenericTurbineModel(efficiency, component.TurbineMechanicalEfficiency,
                    MaximumExpansionRatio: component.TurbineMaximumExpansionRatio);
                var result = turbine.Evaluate(turbineInlet, downstream.PressurePa, flow);
                var status = result.DomainStatus == TurbineDomainStatus.Inside
                    ? CompressorDomainStatus.Inside : CompressorDomainStatus.OutsideMap;
                return new GasComponentEvaluation(flow, -result.GasPowerW, 0, status, null, null, null)
                {
                    TurbineGasPowerW = result.GasPowerW,
                    TurbineShaftPowerW = result.ShaftPowerW,
                    MechanicalLossPowerW = result.MechanicalLossW,
                    TurbineMapPoint = mapResult,
                    Turbine = result
                };
            }
            default: throw new ArgumentOutOfRangeException(nameof(component));
        }
    }
}

/// <summary>Per-cycle integrated diagnostics of one network component link (from its ledger).</summary>
public sealed record CompressorLinkSummary(string LinkId, GasLinkComponentKind Kind,
    double MassPerCycleKg, double AverageMassFlowKgPerS, double WorkIntoGasJPerCycle,
    double ShaftWorkJPerCycle, double HeatIntoGasJPerCycle, CompressorDomainStatus DomainStatus,
    string? Detail)
{
    public double TurbineShaftWorkJPerCycle { get; init; }
    public double MechanicalLossJPerCycle { get; init; }
    public CompressorDriveSource DriveSource { get; init; }
    public string? TurboShaftId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GasComponentOperatingSample? EndOfCycle { get; init; }
}

/// <summary>Instantaneous component state at the end of the reported cycle.</summary>
public sealed record GasComponentOperatingSample(double InletPressurePa, double OutletPressurePa,
    double InletTemperatureK, double OutletTemperatureK, double MassFlowKgPerS,
    CompressorDomainStatus DomainStatus, double? CorrectedSpeedRpm, double? CorrectedMassFlowKgPerS,
    double? PressureRatio, double? IsentropicEfficiency, double? OpeningFraction);

public sealed record TurboShaftOperatingSummary(string Id, double SpeedRpm,
    double StoredEnergyJ, double EnergyChangeJ, double CycleMeanNetPowerW)
{
    public double BearingLossJPerCycle { get; init; }
}

/// <summary>Supercharging state of one converged operating point.</summary>
public sealed record SuperchargingPointSummary(double CompressorWorkJPerCycle, double CompressorPowerW,
    double ShaftPowerW, IReadOnlyList<CompressorLinkSummary> Links, CompressorDomainStatus WorstDomainStatus,
    bool PrescribedMode)
{
    public double CrankshaftCompressorWorkJPerCycle { get; init; }
    public double TurboCompressorWorkJPerCycle { get; init; }
    public double TurbineShaftWorkJPerCycle { get; init; }
    public double MechanicalLossJPerCycle { get; init; }
    public IReadOnlyList<TurboShaftOperatingSummary> TurboShafts { get; init; } = [];
    public static SuperchargingPointSummary Prescribed() => new(0, 0, 0, [],
        CompressorDomainStatus.Inside, true);
    public static SuperchargingPointSummary None => new(0, 0, 0, [], CompressorDomainStatus.Inside, false);
}

/// <summary>
/// Mechanically driven supercharging chain for solvers without a physical intake
/// network (2T single/multi): one compressor plus an optional intercooler, coupled at
/// cycle-mean level (see MeanCoupledCompressor). The 4T generalized path uses network
/// links instead; both share the same pure component models and maps.
/// </summary>
public sealed record EngineSupercharging(GasLinkComponent Compressor, GasLinkComponent? Intercooler = null)
{
    public void Validate()
    {
        Compressor.Validate();
        if (Compressor.Kind is not (GasLinkComponentKind.CompressorRoots
            or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal))
            throw new ArgumentException("La cadena 2T requiere un compresor Roots, de tornillo o centrífugo.");
        if (Intercooler is not null)
        {
            Intercooler.Validate();
            if (Intercooler.Kind != GasLinkComponentKind.Intercooler)
                throw new ArgumentException("El segundo componente de la cadena 2T debe ser un intercooler.");
        }
    }
}

/// <summary>Mean-coupled supercharging summary attached to a converged 2T operating point.</summary>
public sealed record EngineSuperchargingSummary(GasLinkComponentKind CompressorKind,
    double OutletPressurePa, double OutletTemperatureK, double MeanMassFlowKgPerS,
    double ShaftPowerW, double GasPowerW, double HeatExtractedW, CompressorDomainStatus DomainStatus,
    int Iterations, bool CouplingConverged);

/// <summary>Operating point of the mean-coupled chain at a prescribed mean mass flow.</summary>
public sealed record MeanCoupledPoint(double OutletPressurePa, double OutletTemperatureK,
    CompressorEvaluation Compressor, IntercoolerEvaluation? Intercooler, CompressorDomainStatus DomainStatus);

/// <summary>
/// Cycle-mean coupling used by the 2T solvers (whose intake is a reservoir boundary, not
/// a physical network): given the mean delivered mass flow of the last periodic solve,
/// the compressor model returns the outlet pressure/temperature that delivers exactly
/// that flow (positive-displacement: bisection on leakage; centrifugal: map evaluation at
/// the corrected flow). The caller iterates engine↔compressor to the intersection and
/// subtracts the shaft power once. Intra-cycle pulsations are not resolved in this mode;
/// the quasi-steady map use is documented in SOBREALIMENTACION-2T.md.
/// </summary>
public static class MeanCoupledCompressor
{
    public static MeanCoupledPoint EvaluateAtMassFlow(EngineSupercharging chain, CompressorInlet ambient,
        double engineSpeedRpm, double meanMassFlowKgPerS)
    {
        chain.Validate();
        ambient.Validate();
        if (!(engineSpeedRpm > 0 && double.IsFinite(engineSpeedRpm)) || !(meanMassFlowKgPerS >= 0 && double.IsFinite(meanMassFlowKgPerS)))
            throw new ArgumentException("Régimen o caudal medio inválidos para el acoplamiento medio.");
        double shaftRpm = chain.Compressor.DriveRatio * engineSpeedRpm;
        CompressorEvaluation evaluation;
        if (chain.Compressor.Kind == GasLinkComponentKind.CompressorCentrifugal)
        {
            var model = new CentrifugalCompressorModel(chain.Compressor.Map!, chain.Compressor.MechanicalEfficiency,
                chain.Compressor.MaximumShaftSpeedRpm > 0 ? chain.Compressor.MaximumShaftSpeedRpm : null);
            var map = model.Map;
            double tRef = map.Metadata.ReferenceTemperatureK, pRef = map.Metadata.ReferencePressurePa;
            double nCorr = shaftRpm * Math.Sqrt(tRef / ambient.TemperatureK);
            double mdotCorr = meanMassFlowKgPerS * Math.Sqrt(ambient.TemperatureK / tRef) / (ambient.PressurePa / pRef);
            double pr = map.PressureRatioAt(Math.Clamp(mdotCorr, 1e-9, 1e9), nCorr);
            evaluation = model.Evaluate(ambient, shaftRpm, ambient.PressurePa * pr);
        }
        else
        {
            double pMin = ambient.PressurePa, pMax = 290000;
            double FlowAt(double pressure) => chain.Compressor.Kind == GasLinkComponentKind.CompressorRoots
                ? RootsCompressorModel.Evaluate(chain.Compressor.RootsParameters, ambient, shaftRpm, pressure).MassFlowKgPerS
                : ScrewCompressorModel.Evaluate(chain.Compressor.ScrewParameters, ambient, shaftRpm, pressure).MassFlowKgPerS;
            double pressure;
            if (FlowAt(pMin) < meanMassFlowKgPerS) pressure = pMin;
            else if (FlowAt(pMax) > meanMassFlowKgPerS) pressure = pMax;
            else
            {
                double lo = pMin, hi = pMax;
                for (int i = 0; i < 64; i++)
                {
                    double mid = .5 * (lo + hi);
                    if (FlowAt(mid) > meanMassFlowKgPerS) lo = mid; else hi = mid;
                }
                pressure = .5 * (lo + hi);
            }
            evaluation = chain.Compressor.Kind == GasLinkComponentKind.CompressorRoots
                ? RootsCompressorModel.Evaluate(chain.Compressor.RootsParameters, ambient, shaftRpm, pressure)
                : ScrewCompressorModel.Evaluate(chain.Compressor.ScrewParameters, ambient, shaftRpm, pressure);
        }
        double pOut = ambient.PressurePa * evaluation.PressureRatio;
        double tOut = evaluation.DischargeTemperatureK;
        IntercoolerEvaluation? intercooler = null;
        var status = evaluation.DomainStatus;
        if (chain.Intercooler is { } ic)
        {
            var hot = new CompressorInlet(pOut, tOut, pOut / (ambient.GasConstantJPerKgK * tOut),
                ambient.Gamma, ambient.GasConstantJPerKgK);
            intercooler = IntercoolerModel.Evaluate(ic.IntercoolerParameters, hot, Math.Max(evaluation.MassFlowKgPerS, 0));
            pOut -= intercooler.PressureDropPa;
            tOut = intercooler.OutletTemperatureK;
            if (!(pOut > ambient.PressurePa * .5)) { pOut = Math.Max(pOut, ambient.PressurePa * .5); status = CompressorDomainStatus.OutsideMap; }
        }
        return new(pOut, tOut, evaluation, intercooler, status);
    }

    /// <summary>
    /// Chain evaluation at a prescribed outlet (post-intercooler) pressure. The compressor
    /// discharge pressure is inflated by the intercooler pressure drop at the delivered
    /// flow (two fixed-point passes). This is the well-conditioned direction for positive
    /// displacement machines, whose delivery curve is nearly flat in pressure.
    /// </summary>
    public static MeanCoupledPoint EvaluateAtPressure(EngineSupercharging chain, CompressorInlet ambient,
        double engineSpeedRpm, double outletPressurePa, double massFlowHintKgPerS)
        => EvaluateAtPressure(chain, ambient, engineSpeedRpm, outletPressurePa, massFlowHintKgPerS, null);

    internal static MeanCoupledPoint EvaluateAtPressure(EngineSupercharging chain, CompressorInlet ambient,
        double engineSpeedRpm, double outletPressurePa, double massFlowHintKgPerS, double? turboShaftSpeedRpm)
    {
        chain.Validate();
        ambient.Validate();
        if (!(outletPressurePa > 0 && double.IsFinite(outletPressurePa)))
            throw new ArgumentException("Presión de salida inválida para la cadena.");
        double shaftRpm = chain.Compressor.DriveRatio * (turboShaftSpeedRpm ?? engineSpeedRpm);
        double pComp = outletPressurePa;
        CompressorEvaluation evaluation = null!;
        IntercoolerEvaluation? intercooler = null;
        double tOut = ambient.TemperatureK;
        for (int pass = 0; pass < 3; pass++)
        {
            evaluation = chain.Compressor.Kind switch
            {
                GasLinkComponentKind.CompressorRoots =>
                    RootsCompressorModel.Evaluate(chain.Compressor.RootsParameters, ambient, shaftRpm, pComp),
                GasLinkComponentKind.CompressorScrew =>
                    ScrewCompressorModel.Evaluate(chain.Compressor.ScrewParameters, ambient, shaftRpm, pComp),
                GasLinkComponentKind.CompressorCentrifugal =>
                    new CentrifugalCompressorModel(chain.Compressor.Map!, chain.Compressor.MechanicalEfficiency,
                        chain.Compressor.MaximumShaftSpeedRpm > 0 ? chain.Compressor.MaximumShaftSpeedRpm : null)
                        .Evaluate(ambient, shaftRpm, pComp),
                _ => throw new ArgumentOutOfRangeException(nameof(chain))
            };
            tOut = evaluation.DischargeTemperatureK;
            if (chain.Intercooler is not { } ic) break;
            double mdotIc = Math.Max(Math.Abs(evaluation.MassFlowKgPerS) > 1e-12 ? evaluation.MassFlowKgPerS : massFlowHintKgPerS, 0);
            var hot = new CompressorInlet(pComp, tOut, pComp / (ambient.GasConstantJPerKgK * tOut),
                ambient.Gamma, ambient.GasConstantJPerKgK);
            intercooler = IntercoolerModel.Evaluate(ic.IntercoolerParameters, hot, mdotIc);
            double pNew = outletPressurePa + intercooler.PressureDropPa;
            if (Math.Abs(pNew - pComp) / pComp < 1e-9) { pComp = pNew; break; }
            pComp = pNew;
        }
        if (chain.Intercooler is not null && intercooler is not null) tOut = intercooler.OutletTemperatureK;
        return new(outletPressurePa, tOut, evaluation, intercooler, evaluation.DomainStatus);
    }

    /// <summary>
    /// Analytic pre-estimate of the compressor/engine intersection from a reference
    /// (atmospheric) mean flow: engine demand scales roughly with supply density
    /// (times a modest delivery improvement), compressor delivery with the model.
    /// Pure model evaluations only — gives the first periodic solve a sane outlet
    /// state instead of extrapolating from the atmospheric flow alone.
    /// </summary>
    public static MeanCoupledPoint EstimateOutlet(EngineSupercharging chain, CompressorInlet ambient,
        double engineSpeedRpm, double referenceMassFlowKgPerS)
    {
        double mdotPred = Math.Max(referenceMassFlowKgPerS, 1e-9);
        var point = EvaluateAtMassFlow(chain, ambient, engineSpeedRpm, mdotPred);
        for (int i = 0; i < 12; i++)
        {
            double demand = referenceMassFlowKgPerS
                * (point.OutletPressurePa / ambient.PressurePa)
                * (ambient.TemperatureK / point.OutletTemperatureK) * 1.1;
            if (Math.Abs(demand - mdotPred) / Math.Max(mdotPred, 1e-12) < .02) break;
            mdotPred = .5 * (mdotPred + demand);
            point = EvaluateAtMassFlow(chain, ambient, engineSpeedRpm, mdotPred);
        }
        return point;
    }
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
