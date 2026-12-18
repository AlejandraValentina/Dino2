namespace Dino2.Core.FourStroke;

public readonly record struct CycleSample(double AngleDeg, double VolumeM3, double MassKg, double TemperatureK,
    double PressurePa, double FreshMassKg, double IntakeLiftM, double ExhaustLiftM,
    double IntakeFlowKgPerS, double ExhaustFlowKgPerS, double InternalEnergyJ, double WorkJ,
    double HeatReleasedJ, double WallHeatJ, double FlowEnthalpyJ)
{
    public double IntakePortPressurePa { get; init; }
    public double ExhaustPortPressurePa { get; init; }
    public Thermochemistry.SpeciesMasses Composition { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public double? IntakeEffectiveAreaM2 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public double? ExhaustEffectiveAreaM2 { get; init; }
}

public sealed record FourStrokePoint(int Rpm, double IndicatedPowerW, double BrakePowerW,
    double IndicatedTorqueNm, double BrakeTorqueNm, double GrossWorkJ, double PumpingWorkJ,
    double NetWorkJ, double FrictionWorkJ, double BmepPa, double VolumetricEfficiency,
    double IndicatedEfficiency, double BrakeEfficiency, double FuelMassKg,
    double PeakPressurePa, double PeakTemperatureK, double HeatReleasedJ, double WallHeatJ,
    double FlowEnthalpyJ, double MassResidualKg, double EnergyResidualJ, double PeriodicError,
    int Cycles, int AcceptedSteps, int RejectedSteps, int RhsEvaluations, double ElapsedMilliseconds,
    IReadOnlyList<CycleSample> Trace)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<GasDynamics.DuctPressureFrame>? DuctPressure { get; init; }
    public DuctDiagnostics? GasDynamics { get; init; }
    /// <summary>Sobrealimentación mecánica acoplada en media (1.5); nulo en atmosférico.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Supercharging.EngineSuperchargingSummary? Supercharging { get; init; }
    public Thermochemistry.ReactiveDiagnostics? Chemistry { get; init; }
    public IReadOnlyList<EntrainmentTraceSample>? EntrainmentTrace { get; init; }
    public Dino2.Core.Combustion.TwoZoneReunionDiagnostics? EntrainmentReunion { get; init; }
}

public sealed record EntrainmentTraceSample(double AngleDeg, double PressurePa, double UnburnedTemperatureK,
    double BurnedTemperatureK, double UnburnedVolumeM3, double EntrainedZoneVolumeM3,
    double EntrainedMassKg, double BurnedMassKg, double BurnRateKgPerS,
    double FlameAreaM2, double FlameRadiusM, bool TouchesHead, bool TouchesPiston,
    bool TouchesLiner, double PistonWorkJ, double WallHeatJ, double FuelConsumedKg)
{
    public double AvailableMassKg { get; init; }
    public double PendingMassKg { get; init; }
    public double AvailableFuelKg { get; init; }
    public double RemainingOxygenKg { get; init; }
    public double UnburnedDensityKgPerM3 { get; init; }
    public double LaminarSpeedMPerS { get; init; }
    public double TurbulenceIntensityMPerS { get; init; }
    public double EffectiveFlameSpeedMPerS { get; init; }
    public double IntegralScaleM { get; init; }
    public double BurnUpTimeS { get; init; }
    public double EntrainmentRateKgPerS { get; init; }
    public double FuelConsumptionRateKgPerS { get; init; }
    public double ChemicalHeatReleaseW { get; init; }
    public string CorrelationDomain { get; init; } = "unknown";
}

public sealed record DuctDiagnostics(double MassResidualKg, double MaximumSpeciesResidualKg, double EnergyResidualJ,
    double PeriodicError, long CellEvaluations, double MomentumResidualNs = 0);

public enum FourStrokeFailureKind { OutsideDomain, NonConverged, NumericalFailure }
public sealed record FourStrokeFailure(int Rpm, FourStrokeFailureKind Kind, string Message);

public sealed record FourStrokeResult(FourStrokeConfiguration Configuration,
    IReadOnlyList<FourStrokePoint> Points, double ElapsedMilliseconds)
{
    public const string ModelId = "four-stroke-0d-air-v1";
    public string Model { get; init; } = ModelId;
    public ResultProvenance? Provenance { get; init; }
    public IReadOnlyList<FourStrokeFailure> Failures { get; init; } = [];
    public bool Complete => Failures.Count == 0 && Points.Count == Configuration.Speeds.Values().Count();
}

internal static class FourStrokeSweep
{
    internal static FourStrokeResult Execute(FourStrokeConfiguration c, Func<int, FourStrokePoint> solve,
        CancellationToken cancellation, IProgress<string>? progress)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var points = new List<FourStrokePoint>();
        var failures = new List<FourStrokeFailure>();
        foreach (int rpm in c.Speeds.Values())
        {
            cancellation.ThrowIfCancellationRequested();
            progress?.Report($"Simulando {rpm} RPM…");
            try { points.Add(solve(rpm)); }
            catch (ArithmeticException error)
            {
                var kind = error switch
                {
                    ModelDomainException => FourStrokeFailureKind.OutsideDomain,
                    CycleConvergenceException => FourStrokeFailureKind.NonConverged,
                    _ => FourStrokeFailureKind.NumericalFailure
                };
                failures.Add(new(rpm, kind, error.Message));
            }
        }
        return new(c, points.AsReadOnly(), clock.Elapsed.TotalMilliseconds)
            { Model = c.ModelIdentifier, Failures = failures.AsReadOnly(),
                Provenance = ResultProvenance.Capture(c.ModelIdentifier, "four-stroke-recovery-v1" +
                    (c.Combustion.DurationDeg.HasValue ? "-wiebe-angle" : "")) };
    }
}

public sealed record ComparisonPoint(int Rpm, double OriginalBrakePowerW, double VariantBrakePowerW,
    double PowerDifferenceW, double OriginalBrakeTorqueNm, double VariantBrakeTorqueNm, double TorqueDifferenceNm)
{
    public double FillingDifference { get; init; }
}

public static class EngineComparison
{
    public static IReadOnlyList<ComparisonPoint> Compare(FourStrokeResult original, FourStrokeResult variant)
    {
        var byRpm = variant.Points.ToDictionary(p => p.Rpm);
        return original.Points.Where(p => byRpm.ContainsKey(p.Rpm)).Select(p =>
        {
            var b = byRpm[p.Rpm];
            return new ComparisonPoint(p.Rpm, p.BrakePowerW, b.BrakePowerW, b.BrakePowerW - p.BrakePowerW,
                p.BrakeTorqueNm, b.BrakeTorqueNm, b.BrakeTorqueNm - p.BrakeTorqueNm) { FillingDifference = b.VolumetricEfficiency - p.VolumetricEfficiency };
        }).ToList().AsReadOnly();
    }
}
