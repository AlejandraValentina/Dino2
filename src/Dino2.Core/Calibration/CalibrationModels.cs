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
    string Source, string? SourceSha256 = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Parameters.Count == 0 || Observations.Count == 0)
            throw new ArgumentException("Calibration requires a name, parameters, and observations.");
        if (ModelKind is not ("linear-feature" or "quadratic-feature")) throw new ArgumentException("Supported model kinds are linear-feature and quadratic-feature.");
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
    }
}

public sealed record CalibrationCampaignDefinition(string Name, string DataClass, string Source,
    IReadOnlyList<CalibrationParameter> Parameters, int Seed = 1601, int Starts = 8,
    int MaximumEvaluations = 20000);

public sealed record ParameterDiagnostic(string Name, double Value, double? StandardUncertainty95,
    string InputClass, ParameterStatus Status, bool BoundaryActive, IReadOnlyDictionary<string, double> Correlations);

public sealed record CalibrationMode(double WeightedObjective, IReadOnlyDictionary<string, double> Parameters);

public sealed record CalibrationResult(
    string Name, string DataClass, int Evaluations, int Starts, int Seed, double WeightedObjective,
    bool BudgetExhausted, IReadOnlyList<ParameterDiagnostic> Parameters,
    IReadOnlyList<double> SingularValuesRelative, IReadOnlyList<IReadOnlyList<double>>? JointCovariance,
    string UncertaintyMethod, IReadOnlyList<CalibrationMode> AlternativeSolutions,
    IReadOnlyList<ResidualDiagnostic> Residuals, string? InputSha256);

public sealed record ResidualDiagnostic(string Condition, string Observable, double Measured,
    double Predicted, double Residual, double WhitenedResidual, string State = "Evaluated");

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
