using Dino2.Core.FourStroke;
using Dino2.Core.Supercharging;
using Dino2.Core.Thermochemistry;
using CompressorInlet = Dino2.Core.Supercharging.CompressorInlet;
using System.Text.Json.Serialization;

namespace Dino2.Core.TwoStroke;

public sealed record TwoStrokePortMapDiagnostic(string Face, bool Queried, bool UniquenessCertified,
    string Regime, bool FlowFromReservoir, double OpeningFraction, double PressureRatio, double FlowKgPerS,
    double? EffectiveAreaM2, double? Cd, double? CapacityDeficitKgPerS, int OutOfDomainSamples);

public sealed record TwoStrokeCdExposure(string Face, double PreperiodDeficitKg, double CycleDeficitKg,
    double PreperiodFlowExposureKg, double CycleFlowExposureKg, double PreperiodQueriedSeconds,
    double CycleQueriedSeconds, double PreperiodUncertifiedSeconds, double CycleUncertifiedSeconds,
    double PreperiodMeanPhaseDeg, double CycleMeanPhaseDeg);

public sealed record TwoStrokeCdDomain(string Face, int QueriedSamples, int OutsideDomainSamples, bool PlateauUsed)
{
    public double? OutsideDomainFraction => QueriedSamples > 0 ? (double)OutsideDomainSamples / QueriedSamples : null;
}

public readonly record struct TransferBranchSample(double CrankcaseFacePressurePa, double CylinderFacePressurePa,
    double CrankcaseMassKgPerS, double CylinderMassKgPerS, double CrankcaseFreshKgPerS, double CylinderFreshKgPerS,
    double? MeanWallTemperatureK);

public sealed record TransferFaceArea(int Branch, double? CrankcaseEffectiveM2, double? CylinderEffectiveM2);

public readonly record struct TwoStrokeSample(double AngleDeg, double CylinderPressurePa, double CylinderTemperatureK,
    double CrankcasePressurePa, double CrankcaseTemperatureK, double ReedKgPerS, double TransferKgPerS,
    double ExhaustOutKgPerS, double CylinderVolumeM3, double CrankcaseVolumeM3, double FreshCylinderKg,
    double CylinderMassKg, double IntakeValvePressurePa, double ExhaustPortPressurePa)
{
    [JsonIgnore]
    internal IReadOnlyList<TwoStrokePortMapDiagnostic>? CdDiagnostics { get; init; }
    [JsonIgnore]
    public double? HeatReleaseJPerDegree { get; init; }
    [JsonIgnore]
    public double? FreshIntakeKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? FreshExhaustOutKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustCellTemperatureK { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustCellSoundSpeedMPerS { get; init; }
    [JsonIgnore]
    internal CycleFlux EnergyRates { get; init; }
    [JsonIgnore]
    public double? ReedEffectiveAreaM2 { get; init; }
    [JsonIgnore]
    public double? TransferEffectiveAreaM2 { get; init; }
    [JsonIgnore]
    public IReadOnlyList<TransferFaceArea>? TransferFaceAreas { get; init; }
    [JsonIgnore]
    public double? ExhaustEffectiveAreaM2 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedLiftM { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SpeciesMasses? CylinderSpeciesKg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TransferBranchSample>? TransferBranches { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TransferJetSample>? TransferJets { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? IntakeWallMeanTemperatureK { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExpansionWallMeanTemperatureK { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMapCd { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMapMassResidualKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ReedMapCd { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ReedMapMassResidualKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReedMapCapacityLimited { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExhaustMapCapacityLimited { get; init; }
    public int ReedMapOutOfDomainSamples { get; init; }
    public int ExhaustMapOutOfDomainSamples { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? JetMassKg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? JetTemperatureK { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? JetFreshExhaustKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BlairScavengeRatio { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BlairDisplacementMassKg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BlairBypassKgPerS { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedSeatImpulseNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedStopImpulseNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double SupportReactionForceN { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double RadiatedAcousticPowerW { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double AcousticPowerOutW { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CdFacesJson { get; init; }
    /// <summary>Flujos por rama de escape avanzado (1.3): principal y auxiliares, kg/s positivos fuera del cilindro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ExhaustBranchSample>? ExhaustBranches { get; init; }
    /// <summary>Flujo total de boost ports cárter→cilindro [kg/s] (1.3).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BoostKgPerS { get; init; }
    /// <summary>Integral de Livengood–Wu acumulada hasta la muestra (1.3, experimental).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? KnockIntegral { get; init; }
    /// <summary>Presión del colector común de escape avanzado [Pa] (1.3).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustJunctionPressurePa { get; init; }
}

/// <summary>Muestra instantánea de una rama de escape (1.3).</summary>
public readonly record struct ExhaustBranchSample(string Id, double MassKgPerS, double? EffectiveAreaM2);

public sealed record TwoStrokeBalance(double MassKg, SpeciesMasses SpeciesKg, double CarbonKg, double HydrogenKg,
    double OxygenKg, double NitrogenKg, double EnergyJ, double FreshMarkerKg)
{
    public double ReedDissipatedEnergyJ { get; init; }
    public double ReedViscousDissipationJ { get; init; }
    public double ReedImpactDissipationJ { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedSeatImpulseNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedStopImpulseNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double SupportReactionImpulseNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SharedExhaustMomentumResidualNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? SharedIntakeMomentumResidualNs { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double RadiatedAcousticEnergyJ { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double AcousticEnergyQuadratureCorrectionJ { get; init; }
    public double ReedEnergyProjectionJ { get; init; }
    public double ReedEnergyProjectionSignedJ { get; init; }
    public double DuctWallHeatJ { get; init; }
}

public sealed record TwoStrokeDuctCourantAudit(string Duct, double MaximumAdvectiveCourant,
    double MaximumAcousticCourant);

public sealed record TwoStrokeNumericalAudit(int AcceptedSteps, int RejectedSteps, int SolverEvaluations,
    double MinimumStepDeg, double MeanStepDeg, double MaximumStepDeg,
    double MinimumStepS, double MeanStepS, double MaximumStepS,
    double MaximumAdvectiveCourant, double MaximumAcousticCourant,
    IReadOnlyList<TwoStrokeDuctCourantAudit> DuctCourant,
    int ZoneNegativeReadCount, double ZoneNegativeMassReadSumKg, double ZoneMaximumNegativeReadKg,
    int AcceptedZoneProjectionCount, double AcceptedZoneProjectedMassKg,
    double MaximumAcceptedZoneProjectionKg, double ProjectedFreshMarkerKg,
    double ZoneProjectionEnergyChangeJ, IReadOnlyList<double> ProjectedZoneSpeciesKg);

internal sealed class TwoStrokeNumericalAuditBuilder
{
    private readonly Dictionary<string, (double Advective, double Acoustic)> cfl = new(StringComparer.Ordinal);
    private double minStepDeg = double.PositiveInfinity, maxStepDeg, sumStepDeg;
    private double minStepS = double.PositiveInfinity, maxStepS, sumStepS;
    private double maxAdvective, maxAcoustic;
    private int accepted;

    internal void Add(double stepDeg, double degreesPerSecond,
        (string Duct, double Advective, double Acoustic)[] ducts, int ductCount)
    {
        double stepS = stepDeg / degreesPerSecond;
        accepted++;
        minStepDeg = Math.Min(minStepDeg, stepDeg);
        maxStepDeg = Math.Max(maxStepDeg, stepDeg);
        sumStepDeg += stepDeg;
        minStepS = Math.Min(minStepS, stepS);
        maxStepS = Math.Max(maxStepS, stepS);
        sumStepS += stepS;
        for (int i = 0; i < ductCount; i++)
        {
            var duct = ducts[i];
            maxAdvective = Math.Max(maxAdvective, duct.Advective);
            maxAcoustic = Math.Max(maxAcoustic, duct.Acoustic);
            if (!cfl.TryGetValue(duct.Duct, out var prior)) prior = default;
            cfl[duct.Duct] = (Math.Max(prior.Advective, duct.Advective), Math.Max(prior.Acoustic, duct.Acoustic));
        }
    }

    internal TwoStrokeNumericalAudit Build(int rejected, int solverEvaluations, int zoneNegativeReadCount,
        double zoneNegativeMassReadSumKg, double zoneMaximumNegativeReadKg,
        int acceptedZoneProjectionCount, double acceptedZoneProjectedMassKg,
        double maximumAcceptedZoneProjectionKg, double projectedFreshMarkerKg,
        IReadOnlyList<double> projectedZoneSpeciesKg) =>
        new(accepted, rejected, solverEvaluations,
            accepted == 0 ? 0 : minStepDeg, accepted == 0 ? 0 : sumStepDeg / accepted, maxStepDeg,
            accepted == 0 ? 0 : minStepS, accepted == 0 ? 0 : sumStepS / accepted, maxStepS,
            maxAdvective, maxAcoustic,
            cfl.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new TwoStrokeDuctCourantAudit(pair.Key, pair.Value.Advective, pair.Value.Acoustic)).ToArray(),
            zoneNegativeReadCount, zoneNegativeMassReadSumKg, zoneMaximumNegativeReadKg,
            acceptedZoneProjectionCount, acceptedZoneProjectedMassKg, maximumAcceptedZoneProjectionKg,
            projectedFreshMarkerKg, 0, projectedZoneSpeciesKg.ToArray());
}

public sealed record TwoStrokeOxidationDiagnostics(double SocResidualMassFraction,
    double SeedChemicalReleaseJ, double FrozenChemicalReleaseJ);

public sealed record TwoStrokeCombustionPhases(double Ca10DegAtdc, double Ca50DegAtdc, double Ca90DegAtdc);

public sealed record TwoStrokeCombustionCorrelationDiagnostics(string Model, string Reference,
    double DensityAtSparkKgM3, double MeanPistonSpeedMPerS, double ResidualFraction,
    double DurationDeg, double WiebeExponent, IReadOnlyList<string> Warnings);

public sealed record TwoStrokeChargeIndicators(double SweptReferenceKg, double BlairReferenceKg,
    double FreshMeteredNetKg, double FreshReedNetKg, double? TransferSrInstantaneous,
    double? MeanExhaustDonorTemperatureK, double TrappedFreshKg, double TransferInKg,
    double TransferBackKg, double ExhaustOutKg, double ExhaustBackKg)
{
    private double? TrapPer(double denominator) => denominator > 0 ? TrappedFreshKg / denominator : null;
    public double TeGrossTransferDenominatorKg => TransferInKg;
    public double TeNetSupplyDenominatorKg => TransferInKg - TransferBackKg + ExhaustBackKg;
    public double TeIncludingExhaustReturnDenominatorKg => TransferInKg + ExhaustBackKg;
    public double TeMeteredDenominatorKg => FreshMeteredNetKg;
    public double? TeGrossTransfer => TrapPer(TeGrossTransferDenominatorKg);
    public double? TeNetSupply => TrapPer(TeNetSupplyDenominatorKg);
    public double? TeIncludingExhaustReturn => TrapPer(TeIncludingExhaustReturnDenominatorKg);
    public double? TeMetered => TrapPer(TeMeteredDenominatorKg);
    public double DrMeteredSwept => FreshMeteredNetKg / SweptReferenceKg;
    public double DrMeteredBlair => FreshMeteredNetKg / BlairReferenceKg;
    public double SrFreshTransferAtInlet => TransferInKg / SweptReferenceKg;
    public double CeBlair => TrappedFreshKg / BlairReferenceKg;
}

public sealed record TwoStrokePoint(int Rpm, double IndicatedPowerW, double ShaftPowerW, double ShaftTorqueNm,
    double ImepPa, double BmepPa, double CylinderWorkJ, double CrankcaseWorkJ, double WallHeatJ,
    double FuelMassKg, double FuelBurnedKg, double? BsfcGPerKwh, double FreshDeliveredKg, double FreshTransferReturnKg,
    double FreshTrappedKg, double FreshExhaustOutKg, double FreshExhaustReturnKg, double DeliveryRatio,
    double? TrappingEfficiency, double ScavengingEfficiency, double ChargingEfficiency,
    double ResidualMassKg, SpeciesMasses TrappedCompositionKg, SpeciesMasses ResidualCompositionKg,
    double PeakPressurePa, double PeakTemperatureK, int Cycles, int Steps, int TotalAcceptedSteps, int TotalRejectedSteps, double PeriodicError,
    TwoStrokeBalance Balance, IReadOnlyList<TwoStrokeSample> Trace)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeOxidationDiagnostics? Oxidation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeCycleEnergy? CycleEnergy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeChargeIndicators? ChargeIndicators { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeCombustionPhases? CombustionPhases { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeCombustionCorrelationDiagnostics? CombustionCorrelation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EntrainmentTraceSample>? EntrainmentTrace { get; init; }
    public Dino2.Core.Combustion.TwoZoneReunionDiagnostics? EntrainmentReunion { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeNumericalAudit? NumericalAudit { get; init; }
    [JsonIgnore]
    public IReadOnlyList<Dino2.Core.GasDynamics.DuctPressureFrame>? DuctPressure { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TwoStrokeCdExposure>? CdExposure { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TwoStrokeCdDomain>? CdDomain { get; init; }
    /// <summary>Integral de Livengood–Wu al fin de combustión del ciclo medido (1.3 experimental; ≥1 = riesgo según correlación).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? KnockIntegral { get; init; }
    /// <summary>Masa total por ciclo que cruzó cada rama de escape hacia el colector [kg] (1.3): principal + auxiliares.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<double>? ExhaustBranchMassKg { get; init; }
    /// <summary>Masa fresca entregada por boost ports en el ciclo [kg] (1.3).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BoostFreshMassKg { get; init; }
    /// <summary>Sobrealimentación mecánica acoplada en media (1.5); nulo en atmosférico/prescrito.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EngineSuperchargingSummary? Supercharging { get; init; }
    internal ExhaustSpeciesFlux TailSpecies { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeTurboSummary? Turbocharging { get; init; }
    public double IndicatedTorqueNm => IndicatedPowerW / (Rpm * Math.PI / 30);
    public double NetFreshExhaustKg => FreshExhaustOutKg - FreshExhaustReturnKg;
    public double NetFreshTransferKg => FreshDeliveredKg - FreshTransferReturnKg;
    public double? TrappingPerTransferDelivery => FreshDeliveredKg > 0 ? FreshTrappedKg / FreshDeliveredKg : null;
    public double FreshAccountingResidualKg => FreshTrappedKg - NetFreshTransferKg + NetFreshExhaustKg;
}

public enum TwoStrokeRunStatus { Periodic, NonConverged, OutsideDomain, NumericalFailure, WorkBudgetExceeded }
public sealed class WorkBudgetExceededException(string message, TwoStrokeRestartState? restartState = null,
    MultiTwoStrokeRestartState? multiRestartState = null) : ArithmeticException(message)
{
    public TwoStrokeRestartState? RestartState { get; } = restartState;
    public MultiTwoStrokeRestartState? MultiRestartState { get; } = multiRestartState;
}
public sealed record TwoStrokeConvergence(int Cycles, double Residual, double? PreviousResidual, string Dominant,
    int AcceptedSteps, int RejectedSteps)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PeriodicShootingDiagnostic? Shooting { get; init; }
    public double? PeriodTwoResidual { get; init; }
    public string? PeriodTwoDominant { get; init; }
    public IReadOnlyList<TwoStrokeCycleDiagnostic> History { get; init; } = [];
}

public sealed record PeriodicShootingDiagnostic(int Evaluations, int AcceptedRestarts, int RejectedRestarts,
    int InvalidProposals, bool AlternatingResponse);

public sealed record TwoStrokeCycleDiagnostic(int Cycle, double Residual, double? PeriodTwoResidual,
    string Dominant, double EscapeEnergyStateDeltaJ, double MaximumEscapeEnergyRelativeDelta, int EscapeEnergyWorstCell,
    double EscapeMassStateDeltaKg, double EscapeMeanTemperatureDeltaK, double EscapeMeanPressureDeltaPa,
    double ReedStoredEnergyDeltaJ, double ReedViscousDissipationJ, double ReedImpactDissipationJ,
    double ReedEnergyProjectionJ, double ReedEnergyProjectionSignedJ,
    double ExternalEnergyTransferJ, double DuctWallHeatJ,
    double WholeSystemEnergyResidualUncorrectedJ, double WholeSystemEnergyResidualJ);

public sealed record TwoStrokeRun(int Rpm, TwoStrokePoint? Point, string? Failure, TwoStrokeRunStatus Status,
    TwoStrokeConvergence? Convergence = null)
{
    public TwoStrokeRestartState? RestartState { get; init; }
}
public sealed record TwoStrokeSweep(TwoStrokeConfiguration Configuration, IReadOnlyList<TwoStrokeRun> Runs,
    string? NumericalRevision = null)
{
    public string ModelId => TwoStrokeConfiguration.ModelId;
    public ResultProvenance? Provenance { get; init; }
    public bool Complete => Runs.Count == Configuration.SpeedValues().Count() &&
        Runs.All(run => run.Status == TwoStrokeRunStatus.Periodic && run.Point is not null);
}

public sealed partial class TwoStrokeSimulator
{
    public static TwoStrokeRun Resume(TwoStrokeConfiguration configuration, TwoStrokeRestartState restart,
        bool trace = true, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(restart);
        configuration.Validate();
        if (configuration.Turbocharging is not null)
            throw new ArgumentException("El turbo 2T medio requiere recalcular el equilibrio exterior al reanudar.");
        if (!restart.IsCompatible(configuration, restart.Rpm))
            throw new ArgumentException("El reinicio 2T no coincide con la configuración física, RPM o sección EVO.", nameof(restart));
        var simulator = new TwoStrokeSimulator(configuration, restart.Rpm);
        if (restart.State.Length != simulator.dimension)
            throw new ArgumentException("La dimensión del estado 2T no coincide con la configuración.", nameof(restart));
        simulator.ValidateAccepted(simulator.open, restart.State);
        if (configuration.Supercharging is not null)
            return SolveMeanCoupled(configuration, restart.Rpm, trace, cancellation, restart.State);
        return Solve(configuration, restart.Rpm, trace, cancellation, restart.State, out _, restart.StepAttempts,
            restart.CompletedCycles, restart.AcceptedSteps, restart.RejectedSteps);
    }

    public static TwoStrokeSweep Sweep(TwoStrokeConfiguration configuration, bool trace = true,
        IProgress<TwoStrokeRun>? progress = null, CancellationToken cancellation = default, bool observeDuctPressure = false,
        bool observeNumericalAudit = false)
    {
        configuration.Validate();
        var results = new List<TwoStrokeRun>();
        foreach (int rpm in configuration.SpeedValues())
        {
            cancellation.ThrowIfCancellationRequested();
            var run = configuration.Turbocharging is not null
                ? SolveMeanTurbo(configuration, rpm, trace, cancellation, observeDuctPressure, observeNumericalAudit)
                : configuration.Supercharging is null
                ? Solve(configuration, rpm, trace, cancellation, null, out _, observeDuctPressure: observeDuctPressure,
                    observeNumericalAudit: observeNumericalAudit)
                : SolveMeanCoupled(configuration, rpm, trace, cancellation, null, observeDuctPressure, observeNumericalAudit);
            results.Add(run);
            progress?.Report(run);
        }
        return new(configuration, results.AsReadOnly(), configuration.Revision)
            { Provenance = ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, configuration.Revision) };
    }

    public static TwoStrokePoint Simulate(TwoStrokeConfiguration configuration, int rpm, bool trace = true,
        CancellationToken cancellation = default)
    {
        configuration = configuration with { Speeds = new RpmRange(rpm, rpm, 1) };
        configuration.Validate();
        configuration.ValidateOperatingPoint(rpm);
        if (configuration.Supercharging is not null || configuration.Turbocharging is not null)
        {
            var coupledRun = configuration.Turbocharging is not null
                ? SolveMeanTurbo(configuration, rpm, trace, cancellation)
                : SolveMeanCoupled(configuration, rpm, trace, cancellation, null);
            if (coupledRun.Status != TwoStrokeRunStatus.Periodic)
                throw new ModelDomainException($"La simulación 2T sobrealimentada no es un resultado físico aceptado a {rpm} RPM ({coupledRun.Status}): {coupledRun.Failure}");
            return coupledRun.Point ?? throw new InvalidOperationException(
                $"La simulación 2T sobrealimentada no convergió a {rpm} RPM: {coupledRun.Failure}");
        }
        var simulator = new TwoStrokeSimulator(configuration, rpm);
        double[]? initial = simulator.EstablishOxidationStart(cancellation, out _);
        return simulator.Run(trace, cancellation, initial, out _, out _);
    }

    /// <summary>
    /// Mean-coupled supercharging (1.5): iterate (boosted intake reservoir) ↔ (engine mean
    /// fresh flow) to the compressor/engine intersection. The internal periodic solve is
    /// untouched, so its conservation balances close exactly; the compressor shaft power
    /// at the converged mean point is subtracted once from shaft power/torque/BMEP/BSFC.
    /// `configuration.Intake` is the ambient (compressor inlet) in this mode.
    /// </summary>
    internal static TwoStrokeRun SolveMeanCoupled(TwoStrokeConfiguration configuration, int rpm, bool trace,
        CancellationToken cancellation, double[]? seed, bool observeDuctPressure = false, bool observeNumericalAudit = false)
    {
        var chain = configuration.Supercharging!;
        var ambient = configuration.Intake;
        double[] fresh = SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
        double gamma = SpeciesThermodynamics.Gamma(fresh, ambient.TemperatureK);
        double r = SpeciesThermodynamics.GasConstant(fresh);
        var inlet = new CompressorInlet(ambient.PressurePa, ambient.TemperatureK,
            ambient.PressurePa / (r * ambient.TemperatureK), gamma, r);
        double[]? state = seed;
        double mdot;
        if (state is null)
        {
            // Continuation seed: the periodic atmospheric state at the ambient intake.
            // Starting the boosted solve from a uniform boosted charge can blow the
            // exhaust duct cell out of the thermodynamic domain on the first transient.
            var atmosphericRun = Solve(configuration with { Supercharging = null }, rpm, false, cancellation, null, out state);
            if (atmosphericRun.Point is null) return atmosphericRun;
            mdot = Math.Max(0, (atmosphericRun.Point.ChargeIndicators?.FreshMeteredNetKg
                ?? (atmosphericRun.Point.FreshDeliveredKg - atmosphericRun.Point.FreshTransferReturnKg
                    + atmosphericRun.Point.FreshExhaustOutKg - atmosphericRun.Point.FreshExhaustReturnKg)) * rpm / 60);
        }
        else mdot = inlet.DensityKgM3 * configuration.Geometry.DisplacementM3 * rpm / 60;
        double p3 = Math.Min(MeanCoupledCompressor.EstimateOutlet(chain, inlet, rpm, mdot).OutletPressurePa, 290000);
        TwoStrokeRun? run = null;
        bool converged = false;
        int iterations = 0;
        double couplingRelativeError = double.PositiveInfinity;
        (double Pressure, double Error)? lowerFlowBracket = null, upperFlowBracket = null;
        MeanCoupledPoint? coupled = null;
        for (iterations = 1; iterations <= 32; iterations++)
        {
            var atPressure = MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            var boosted = configuration with { Intake = new Reservoir(p3, atPressure.OutletTemperatureK), Supercharging = null };
            try
            {
                run = Solve(boosted, rpm, trace, cancellation, state, out state,
                    observeDuctPressure: observeDuctPressure, observeNumericalAudit: observeNumericalAudit);
            }
            catch (ArgumentException ex)
            {
                return new(rpm, null, ex.Message, TwoStrokeRunStatus.OutsideDomain);
            }
            if (run.Point is null) return run;
            mdot = Math.Max(0, (run.Point.ChargeIndicators?.FreshMeteredNetKg
                ?? (run.Point.FreshDeliveredKg - run.Point.FreshTransferReturnKg
                    + run.Point.FreshExhaustOutKg - run.Point.FreshExhaustReturnKg)) * rpm / 60);
            coupled = MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            double error = coupled.Compressor.MassFlowKgPerS - mdot;
            couplingRelativeError = Math.Abs(error) / Math.Max(mdot, 1e-12);
            if (couplingRelativeError <= .02 && iterations > 1) { converged = true; break; }
            double nextPressure;
            if (chain.Compressor.Kind == GasLinkComponentKind.CompressorCentrifugal)
            {
                if (error > 0) lowerFlowBracket = (p3, error); else upperFlowBracket = (p3, error);
                if (lowerFlowBracket is { } lo && upperFlowBracket is { } hi)
                {
                    double secant = lo.Pressure - lo.Error * (hi.Pressure - lo.Pressure) / (hi.Error - lo.Error);
                    double width = hi.Pressure - lo.Pressure;
                    nextPressure = double.IsFinite(secant) && secant > lo.Pressure + .1 * width && secant < hi.Pressure - .1 * width
                        ? secant : .5 * (lo.Pressure + hi.Pressure);
                }
                else
                {
                    double step = Math.Clamp(p3 * .12 * error / Math.Max(mdot, 1e-12), -.05 * p3, .05 * p3);
                    nextPressure = p3 + step;
                }
            }
            else
            {
                double step = Math.Clamp(p3 * .35 * error / Math.Max(mdot, 1e-12), -.15 * p3, .15 * p3);
                nextPressure = p3 + step;
            }
            p3 = Math.Clamp(nextPressure, ambient.PressurePa * .95, 290000);
        }
        var point = run!.Point!;
        var finalEval = coupled ?? MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
        double shaftPower = finalEval.Compressor.ShaftPowerW;
        double displacement = configuration.Geometry.DisplacementM3;
        double compWork = shaftPower * 60 / rpm;
        double newShaftPower = point.ShaftPowerW - shaftPower;
        var adjusted = point with
        {
            ShaftPowerW = newShaftPower,
            ShaftTorqueNm = (point.BmepPa * displacement - compWork) / (2 * Math.PI),
            BmepPa = (point.BmepPa * displacement - compWork) / displacement,
            BsfcGPerKwh = newShaftPower > 0 && point.FuelMassKg > 0
                ? point.FuelMassKg * rpm / 60 * 3.6e9 / newShaftPower : null,
            Supercharging = new EngineSuperchargingSummary(chain.Compressor.Kind,
                finalEval.OutletPressurePa, finalEval.OutletTemperatureK, mdot, shaftPower,
                finalEval.Compressor.GasPowerW, finalEval.Intercooler?.HeatExtractedW ?? 0,
                finalEval.DomainStatus, iterations, converged)
        };
        if (!converged)
            return run with { Point = adjusted, Status = TwoStrokeRunStatus.NonConverged,
                Failure = $"El acoplamiento medio compresor↔motor no cerró en 32 iteraciones (error relativo {couplingRelativeError:P2}); el punto no se acepta como resultado físico." };
        if (finalEval.DomainStatus != CompressorDomainStatus.Inside)
            return run with { Point = adjusted, Status = TwoStrokeRunStatus.OutsideDomain,
                Failure = $"Compresor fuera de dominio ({finalEval.DomainStatus}); el punto no se acepta como resultado físico." };
        return run with { Point = adjusted };
    }

    // A converged state is transferred only within a single fixed engine and at the same EVO phase.
    // Kept as a diagnostic so reference sweeps retain independent initial conditions.
    internal static IReadOnlyList<TwoStrokeRun> ExploreContinuation(TwoStrokeConfiguration configuration,
        IEnumerable<int> sequence, CancellationToken cancellation = default)
    {
        configuration.Validate();
        var allowedSpeeds = configuration.SpeedValues().ToHashSet();
        var results = new List<TwoStrokeRun>();
        double[]? seed = null;
        foreach (int rpm in sequence)
        {
            if (!allowedSpeeds.Contains(rpm)) throw new ArgumentException("RPM fuera de la grilla de continuación.");
            cancellation.ThrowIfCancellationRequested();
            results.Add(Solve(configuration, rpm, false, cancellation, seed, out seed));
        }
        return results.AsReadOnly();
    }

    internal static TwoStrokeRun Solve(TwoStrokeConfiguration configuration, int rpm, bool trace,
        CancellationToken cancellation, double[]? seed, out double[]? periodicState, long priorAttempts = 0,
        int completedCycleOffset = 0, int priorAccepted = 0, int priorRejected = 0, bool observeDuctPressure = false,
        bool observeNumericalAudit = false)
    {
        TwoStrokeConvergence? diagnostic = null;
        periodicState = null;
        try
        {
            configuration.ValidateOperatingPoint(rpm);
            var simulator = new TwoStrokeSimulator(configuration, rpm, observeVisuals: observeDuctPressure,
                observeNumericalAudit: observeNumericalAudit);
            seed ??= simulator.EstablishOxidationStart(cancellation, out diagnostic);
            var point = simulator.Run(trace, cancellation, seed,
                out periodicState, out diagnostic, initialStepAttempts: priorAttempts,
                completedCycleOffset: completedCycleOffset, initialAcceptedSteps: priorAccepted,
                initialRejectedSteps: priorRejected);
            return new(rpm, point, null, TwoStrokeRunStatus.Periodic, diagnostic);
        }
        catch (ArithmeticException exception)
        {
            var status = exception switch
            {
                CycleConvergenceException => TwoStrokeRunStatus.NonConverged,
                ModelDomainException => TwoStrokeRunStatus.OutsideDomain,
                WorkBudgetExceededException => TwoStrokeRunStatus.WorkBudgetExceeded,
                _ => TwoStrokeRunStatus.NumericalFailure
            };
            return new(rpm, null, exception.Message, status, diagnostic)
            { RestartState = (exception as WorkBudgetExceededException)?.RestartState };
        }
    }

    private double[]? EstablishOxidationStart(CancellationToken cancellation, out TwoStrokeConvergence? pilotDiagnostic)
    {
        pilotDiagnostic = null;
        if (c.Combustion.PartialOxidation is null || c.Combustion.BurnFraction == 0) return null;
        // The research closure is for an already fired engine. Initialize it
        // with the conservative state from a periodic stoichiometric pilot,
        // then apply the specified mixture and iterate the target operator.
        var pilot = c with { Combustion = c.Combustion with
        {
            PartialOxidation = null, AirFuelRatio = SpeciesThermodynamics.StoichiometricAfr
        } };
        TwoStrokeConvergence? diagnostic = null;
        try
        {
            new TwoStrokeSimulator(pilot, rpm).Run(false, cancellation, null, out var state, out diagnostic);
            pilotDiagnostic = diagnostic;
            return state;
        }
        catch (CycleConvergenceException)
        {
            // The pilot Run assigns its diagnostic each cycle before throwing; preserve that
            // history instead of reporting the rich run as failed without a cause.
            pilotDiagnostic = diagnostic;
            throw;
        }
    }
}
