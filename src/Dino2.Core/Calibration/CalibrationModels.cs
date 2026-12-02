using System.Collections.ObjectModel;

namespace Dino2.Core.Calibration;

public enum ParameterStatus { Fixed, Identified, PartiallyIdentified, Indeterminate }

public sealed record CalibrationParameter(
    string Name, double Initial, double Lower, double Upper,
    bool IsFixed = false, double? MeasuredValue = null, double? MeasuredStandardUncertainty = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || !double.IsFinite(Initial) || !double.IsFinite(Lower) ||
            !double.IsFinite(Upper) || Lower > Initial || Initial > Upper || Lower == Upper && !IsFixed)
            throw new ArgumentException($"Invalid parameter definition: {Name}");
        if (MeasuredStandardUncertainty is <= 0) throw new ArgumentException($"Invalid measurement uncertainty for {Name}");
    }
}

public sealed record CalibrationObservation(
    string Condition, string Observable, double Measured, double StandardUncertainty,
    IReadOnlyDictionary<string, double> Features);

public sealed record CalibrationProblem(
    string Name, string ModelKind, IReadOnlyList<CalibrationParameter> Parameters,
    IReadOnlyList<CalibrationObservation> Observations, string DataClass,
    string Source, string? SourceSha256 = null,
    IReadOnlyList<CalibrationCovarianceBlock>? CovarianceBlocks = null,
    IReadOnlyList<CalibrationCovarianceModel>? CovarianceModels = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Parameters.Count == 0 || Observations.Count == 0)
            throw new ArgumentException("Calibration requires a name, parameters, and observations.");
        if (ModelKind is not ("linear-feature" or "quadratic-feature" or "physical-solver")) throw new ArgumentException("Supported model kinds are linear-feature, quadratic-feature and physical-solver.");
        if (DataClass is not ("synthetic" or "experimental-raw" or "experimental-digitized" or "analytical"))
            throw new ArgumentException("DataClass must distinguish synthetic, raw experimental, digitized experimental, or analytical data.");
        foreach (var p in Parameters) p.Validate();
        var names = Parameters.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        if (names.Count != Parameters.Count) throw new ArgumentException("Parameter names must be unique.");
        foreach (var o in Observations)
        {
            if (!double.IsFinite(o.Measured) || !(o.StandardUncertainty > 0) || !double.IsFinite(o.StandardUncertainty))
                throw new ArgumentException($"Observation {o.Condition}/{o.Observable} has invalid value or uncertainty.");
            if (o.Features.Keys.Any(k => !names.Contains(k)) || o.Features.Values.Any(v => !double.IsFinite(v)))
                throw new ArgumentException($"Observation {o.Condition}/{o.Observable} has an invalid feature mapping.");
        }
        var observationIds = Observations.Select(o => o.Condition + "\u001f" + o.Observable).ToHashSet(StringComparer.Ordinal);
        var observationById = Observations.ToDictionary(o => o.Condition + "\u001f" + o.Observable, StringComparer.Ordinal);
        var usedCovarianceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var block in CovarianceBlocks ?? [])
        {
            ValidateCovarianceShape(block, observationIds, observationById, usedCovarianceIds);
            _ = CovarianceSubspace.Factor(ToMatrix(block, observationById));
        }
        var parameterValues = Parameters.ToDictionary(p => p.Name, p => p.Initial, StringComparer.Ordinal);
        foreach (var model in CovarianceModels ?? [])
        {
            var block = model.Materialize(parameterValues);
            ValidateCovarianceShape(block, observationIds, observationById, usedCovarianceIds);
            _ = CovarianceSubspace.Factor(ToMatrix(block, observationById));
        }
    }

    private static void ValidateCovarianceShape(CalibrationCovarianceBlock block, HashSet<string> observationIds,
        IReadOnlyDictionary<string, CalibrationObservation> observationById, HashSet<string> usedCovarianceIds)
    {
            if (string.IsNullOrWhiteSpace(block.Name) || block.ObservationIds.Count == 0 ||
                block.ObservationIds.Count != block.Covariance.Count ||
                block.Covariance.Any(row => row.Count != block.ObservationIds.Count))
                throw new ArgumentException($"Covariance block {block.Name} must be a nonempty square matrix keyed to observations.");
            foreach (var key in block.ObservationIds)
            {
                string id = key.Condition + "\u001f" + key.Observable;
                if (!observationIds.Contains(id)) throw new ArgumentException($"Covariance block {block.Name} references unknown observation {id}.");
                if (!usedCovarianceIds.Add(id)) throw new ArgumentException($"Observation {id} appears in more than one covariance block.");
            }
            for (int i = 0; i < block.Covariance.Count; i++)
                for (int j = 0; j < block.Covariance.Count; j++)
                {
                    double value = block.Covariance[i][j];
                    if (!double.IsFinite(value) || Math.Abs(value - block.Covariance[j][i]) > 1e-10 * Math.Max(1, Math.Abs(value)))
                        throw new ArgumentException($"Covariance block {block.Name} must be finite and symmetric.");
                }
            for (int i = 0; i < block.Covariance.Count; i++)
            {
                string id = block.ObservationIds[i].Condition + "\u001f" + block.ObservationIds[i].Observable;
                double sigmaSquared = Math.Pow(observationById[id].StandardUncertainty, 2);
                if (Math.Abs(block.Covariance[i][i] - sigmaSquared) > 1e-8 * sigmaSquared)
                    throw new ArgumentException($"Covariance block {block.Name} diagonal must match the declared standard uncertainties.");
            }
    }

    private static double[,] ToMatrix(CalibrationCovarianceBlock block, IReadOnlyDictionary<string, CalibrationObservation> observations)
    {
        int n = block.Covariance.Count;
        var scales = block.ObservationIds.Select(key => observations[key.Condition + "\u001f" + key.Observable].StandardUncertainty).ToArray();
        var matrix = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) matrix[i, j] = block.Covariance[i][j] / scales[i] / scales[j];
        return matrix;
    }
}

public sealed record CalibrationCovarianceKey(string Condition, string Observable);

public sealed record CalibrationCovarianceBlock(string Name, IReadOnlyList<CalibrationCovarianceKey> ObservationIds,
    IReadOnlyList<IReadOnlyList<double>> Covariance);

public sealed record CalibrationCovarianceModel(string Name, IReadOnlyList<CalibrationCovarianceKey> ObservationIds,
    IReadOnlyList<IReadOnlyList<double>> BaseCovariance,
    IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<double>>> ParameterDerivatives,
    IReadOnlyDictionary<string, double> Centers)
{
    public CalibrationCovarianceBlock Materialize(IReadOnlyDictionary<string, double> parameters)
    {
        int n = ObservationIds.Count;
        if (n == 0 || BaseCovariance.Count != n || BaseCovariance.Any(r => r.Count != n)) throw new ArgumentException($"Covariance model {Name} has invalid dimensions.");
        if (ParameterDerivatives.Keys.Any(p => !Centers.ContainsKey(p)) || Centers.Keys.Any(p => !parameters.ContainsKey(p)))
            throw new ArgumentException($"Covariance model {Name} has a missing linearization center or an unknown parameter.");
        var covariance = BaseCovariance.Select(row => row.ToArray()).ToArray();
        foreach (var (parameter, derivative) in ParameterDerivatives)
        {
            if (!parameters.TryGetValue(parameter, out double value) || derivative.Count != n || derivative.Any(r => r.Count != n))
                throw new ArgumentException($"Covariance model {Name} references an unknown parameter or invalid derivative.");
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                if (!double.IsFinite(derivative[i][j]) || Math.Abs(derivative[i][j] - derivative[j][i]) > 1e-10 * Math.Max(1, Math.Abs(derivative[i][j])))
                    throw new ArgumentException($"Covariance model {Name} derivative for {parameter} must be finite and symmetric.");
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) covariance[i][j] += (value - ParameterDerivativesCenter(parameter)) * derivative[i][j];
        }
        return new(Name, ObservationIds, covariance);

        double ParameterDerivativesCenter(string parameter) => Centers.TryGetValue(parameter, out double center)
            ? center : throw new ArgumentException($"Covariance model {Name} has no linearization center for {parameter}.");
    }
}

public sealed record CalibrationCampaignDefinition(string Name, string DataClass, string Source,
    IReadOnlyList<CalibrationParameter> Parameters, int Seed = 1601, int Starts = 8,
    int MaximumEvaluations = 20000);

public sealed record ParameterDiagnostic(string Name, double Value, double? StandardUncertainty95,
    string InputClass, ParameterStatus Status, bool BoundaryActive, IReadOnlyDictionary<string, double> Correlations);

public sealed record CalibrationMode(double WeightedObjective, IReadOnlyDictionary<string, double> Parameters);

public sealed record CalibrationSingularDirection(double RelativeSingularValue,
    IReadOnlyDictionary<string, double> ScaledParameterComponents);

public sealed record CalibrationSensitivityStepDiagnostic(string Parameter, double CoarseStep, double FineStep,
    double RelativeDisagreement, string Status)
{
    public double? CovarianceRelativeDisagreement { get; init; }
}

public sealed record CalibrationResult(
    string Name, string DataClass, int Evaluations, int Starts, int Seed, double WeightedObjective,
    bool BudgetExhausted, IReadOnlyList<ParameterDiagnostic> Parameters,
    IReadOnlyList<double> SingularValuesRelative, IReadOnlyList<IReadOnlyList<double>>? JointCovariance,
    string UncertaintyMethod, IReadOnlyList<CalibrationMode> AlternativeSolutions,
    IReadOnlyList<ResidualDiagnostic> Residuals, IReadOnlyDictionary<string, int> InvalidEvaluationsByState,
    IReadOnlyList<CalibrationFailureRecord> FailedEvaluations, string? InputSha256,
    double CovarianceLogDeterminant = 0)
{
    public IReadOnlyList<CovarianceBlockDiagnostic> CovarianceDiagnostics { get; init; } = [];
    public string SearchMethod { get; init; } = "coordinate";
    public IReadOnlyList<CalibrationSensitivityStepDiagnostic> SensitivityStepChecks { get; init; } = [];
    public IReadOnlyList<CalibrationSingularDirection> WeakDirections { get; init; } = [];
}

public sealed record ResidualDiagnostic(string Condition, string Observable, double Measured,
    double Predicted, double Residual, double WhitenedResidual, string State = "Evaluated");

public sealed record CalibrationFailureRecord(string State, IReadOnlyDictionary<string, double> ParameterVector,
    PhysicalSolverRunRecord? Run, string Detail, IReadOnlyList<PhysicalSolverRunRecord>? CompletedRuns = null);

public class CalibrationEvaluationException(string state, string message, PhysicalSolverRunRecord? run = null) : ArithmeticException(message)
{
    public string State { get; } = state;
    public PhysicalSolverRunRecord? Run { get; } = run;
}

public sealed class CalibrationEvaluationBatchException(IReadOnlyList<CalibrationEvaluationException> failures,
    IReadOnlyList<PhysicalSolverRunRecord> completedRuns)
    : CalibrationEvaluationException("ConditionFailures", $"{failures.Count} condition(s) failed ({string.Join(", ", failures.Select(failure => failure.State).Distinct(StringComparer.Ordinal))}); successful condition records were retained.")
{
    public IReadOnlyList<CalibrationEvaluationException> Failures { get; } = failures;
    public IReadOnlyList<PhysicalSolverRunRecord> CompletedRuns { get; } = completedRuns;
}

public sealed record PhysicalObservation(string Id, int Rpm, string Observable, string Unit,
    double Measured, double StandardUncertainty, double? AngleDeg = null, int? Cylinder = null,
    string? Channel = null, string? Plane = null, string? SpecimenId = null, string? InstallationId = null,
    string? SessionId = null, string? ConditionId = null, string? ClockReference = null,
    string? PmsReference = null, string? Cycle = null, string? Reduction = null,
    string? Branch = null, string? Face = null, string? Direction = null,
    string? OperatorId = null, string? Route = null, string? Component = null, double? PositionM = null,
    InstrumentResponse? SensorResponse = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? HarmonicOrder { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AcousticLinePropagation? AcousticPropagation { get; init; }
}

/// <summary>Measured per-harmonic propagation in a uniform, reciprocal, no-mean-flow stinger.</summary>
public sealed record AcousticLinePropagation(double AttenuationNpPerM, double PhaseWavenumberRadPerM);

public sealed record PhysicalParameterBinding(string Parameter, string Block, string Unit, string JsonPath);

/// <summary>A measured, non-optimizable physical input whose covariance is propagated through the active solver.</summary>
public sealed record PhysicalMeasuredInput(string Name, string Unit, string JsonPath, double Value);

public sealed record PhysicalCalibrationCampaign(string Name, string SolverKind, string ConfigurationFile,
    IReadOnlyList<CalibrationParameter> Parameters, IReadOnlyList<PhysicalParameterBinding> Bindings,
    IReadOnlyList<PhysicalObservation> Observations, string DataClass, int Seed = 1601,
    int Starts = 8, int MaximumEvaluations = 2000, int MaximumParallelConditions = 1,
    int CacheCapacity = 64, string? ResumeFrom = null,
    IReadOnlyList<CalibrationCovarianceBlock>? CovarianceBlocks = null,
    string ResumeMode = "approximate-restart",
    IReadOnlyList<CalibrationCovarianceModel>? CovarianceModels = null,
    IReadOnlyList<PhysicalMeasuredInput>? MeasuredInputs = null,
    IReadOnlyList<IReadOnlyList<double>>? MeasuredInputCovariance = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? MarginalizedCdMaps { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SearchMethod { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RadiationWarmStartFile { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool VerifySensitivitySteps { get; init; }
}

public sealed record PhysicalSolverRunRecord(string ConditionId, int Rpm, string State, string ModelId,
    string Revision, double? PeriodicError, long? WorkAttempts, double ElapsedMilliseconds,
    string? Detail, IReadOnlyDictionary<string, double?> Observables);

public sealed record PhysicalCalibrationResult(string Name, string SolverKind, string ConfigurationSha256,
    string ConfigurationModelId, string ConfigurationRevision, CalibrationResult Optimization,
    IReadOnlyList<PhysicalSolverRunRecord> FinalRuns, string CalibratedConfigurationPath,
    int SolverEvaluations, string EvaluationCacheKey, string Classification)
{
    public IReadOnlyList<PhysicalMapNodeDiagnostic> CalibratedMapNodes { get; init; } = [];
    public PhysicalInputPropagationDiagnostic? InputUncertaintyPropagation { get; init; }
    public int SearchSolverRuns { get; init; }
    public int DiagnosticSolverRuns { get; init; }
    public int FinalSolverRuns { get; init; }
    public string? NumericalIdentificationStatus { get; init; }

    public PhysicalCalibrationResult WithNumericalAssessment(string status)
    {
        if (status is "WithinNumericalBudget" or "PendingDifferentialRefinement")
            return this with { NumericalIdentificationStatus = status };
        return this with
        {
            NumericalIdentificationStatus = status,
            Optimization = Optimization with
            {
                JointCovariance = null,
                Parameters = Optimization.Parameters.Select(parameter => parameter.Status == ParameterStatus.Fixed ? parameter :
                    parameter with { Status = ParameterStatus.Indeterminate, StandardUncertainty95 = null,
                        Correlations = new Dictionary<string, double>() }).ToArray()
            },
            CalibratedMapNodes = CalibratedMapNodes.Select(node => node with
                { StandardUncertainty95 = null, Correlations = new Dictionary<string, double>() }).ToArray()
        };
    }
}

public sealed record PhysicalInputPropagationDiagnostic(IReadOnlyList<string> InputNames,
    IReadOnlyList<string> ObservationIds, IReadOnlyList<IReadOnlyList<double>> Sensitivity,
    IReadOnlyList<IReadOnlyList<double>> PredictedObservableCovariance, int InputRank,
    string Method, string DoubleCountingPolicy)
{
    public IReadOnlyList<double[]>? InputModes { get; init; }
    public IReadOnlyList<double>? RelativeDifferentialDisagreement { get; init; }
    public string? ResolutionStatus { get; init; }
}

public sealed record CdDifferentialRefinement(string ObservationId, double PropagatedStandardDeviation,
    double RelativeDifferentialChange, string Status);

public sealed record PhysicalRefinementCategoryResult(string Category, string Status, string? Detail,
    RefinementCampaignResult? ErrorBudget, IReadOnlyList<PhysicalSolverRunRecord> SolverRuns)
{
    public IReadOnlyDictionary<string, double>? EffectiveOverrides { get; init; }
    public IReadOnlyList<CdDifferentialRefinement> CdDifferentials { get; init; } = [];
    public int AdditionalNominalSolverRuns { get; init; }
    public IReadOnlyList<PhysicalSolverRunRecord> PerturbationSolverRuns { get; init; } = [];
}

public sealed record PhysicalRefinementResult(string CampaignName, string ConfigurationSha256,
    string SolverKind, string ParameterVectorSha256, IReadOnlyList<PhysicalRefinementCategoryResult> Categories,
    string Method, string Classification)
{
    public IReadOnlyList<string> ObservablesExceedingNumericalBudget { get; init; } = [];
    public string? NumericalIdentificationStatus { get; init; }
    public IReadOnlyList<string> ObservablesWithUnresolvedCd { get; init; } = [];
    public string? BaselineCdFailure { get; init; }
    public IReadOnlyList<PhysicalSolverRunRecord> BaselinePerturbationSolverRuns { get; init; } = [];
    public int SolverEvaluations { get; init; }
    public PhysicalCalibrationResult? AuditedFit { get; init; }

    public static string Assess(IReadOnlyList<PhysicalRefinementCategoryResult> categories, bool exceedsAbsoluteBudget)
    {
        if (categories.SelectMany(category => category.CdDifferentials)
            .Any(differential => differential.Status is "NumericallyUnresolved" or "PerturbationSensitive"))
            return "NumericallyUnresolved";
        if (exceedsAbsoluteBudget) return "LimitedByNumericalSpread";
        if (categories.Any(category => category.Status is "Failed" or "AtControlLimit") ||
            categories.All(category => category.Status != "Evaluated")) return "IncompleteRefinementEvidence";
        return "WithinNumericalBudget";
    }
}

public sealed record PhysicalMapNodeDiagnostic(string Parameter, string JsonPath, int PointIndex,
    double Opening, double PressureRatio, double Cd, double? StandardUncertainty95,
    IReadOnlyDictionary<string, double> Correlations, string Direction, string Face,
    string CompatibleModel, string ReferenceArea, string PressureConvention, string DataKind,
    string Source, string? SourceSha256);

public sealed record PhysicalSyntheticDesign(PhysicalCalibrationCampaign Campaign,
    IReadOnlyDictionary<string, double> KnownParameters, int NoiseSeed = 16016,
    double NoiseStandardDeviations = 0);

public sealed record PhysicalSyntheticTruth(string Name, string SolverKind, string ConfigurationSha256,
    string ModelId, string Revision, int NoiseSeed, double NoiseStandardDeviations,
    IReadOnlyDictionary<string, double> KnownParameters, IReadOnlyDictionary<string, double> SolverPredictions,
    IReadOnlyList<PhysicalSolverRunRecord> SolverRuns, string Classification = "synthetic-solver-data-not-experiment");

public sealed class CalibrationObservationSet
{
    public static CalibrationProblem ReadCsv(string path, string name, IReadOnlyList<CalibrationParameter> parameters,
        string dataClass, string source)
    {
        var lines = File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
        if (lines.Length < 2) throw new InvalidDataException("Calibration CSV must contain a header and observations.");
        var headers = lines[0].Split(',').Select(h => h.Trim()).ToArray();
        int Index(string n) => Array.FindIndex(headers, h => string.Equals(h, n, StringComparison.OrdinalIgnoreCase));
        int condition = Index("condition"), observable = Index("observable"), measured = Index("measured"), sigma = Index("sigma");
        if (condition < 0 || observable < 0 || measured < 0 || sigma < 0) throw new InvalidDataException("CSV requires condition,observable,measured,sigma columns.");
        var featureColumns = parameters.Select(p => (p.Name, Index("feature_" + p.Name))).ToArray();
        var missing = featureColumns.FirstOrDefault(x => x.Item2 < 0 && !parameters.Single(p => p.Name == x.Name).IsFixed);
        if (missing.Name is not null) throw new InvalidDataException($"CSV is missing feature_{missing.Name}; omit only fixed parameter features.");
        var rows = new List<CalibrationObservation>();
        for (int i = 1; i < lines.Length; i++)
        {
            var cells = lines[i].Split(',').Select(c => c.Trim()).ToArray();
            string Cell(int j) => j >= 0 && j < cells.Length ? cells[j] : throw new InvalidDataException($"CSV row {i + 1} is incomplete.");
            double Number(int j) => double.Parse(Cell(j), System.Globalization.CultureInfo.InvariantCulture);
            rows.Add(new(Cell(condition), Cell(observable), Number(measured), Number(sigma),
                new ReadOnlyDictionary<string, double>(featureColumns.Where(x => x.Item2 >= 0).ToDictionary(x => x.Name, x => Number(x.Item2), StringComparer.Ordinal))));
        }
        return new(name, "linear-feature", parameters, rows, dataClass, source);
    }
}
