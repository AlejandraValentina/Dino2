using System.Text.Json.Serialization;

namespace Dino2.Core.Calibration;

public sealed record LikelihoodProfilePoint(double FixedValue,
    [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double Objective,
    [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double DeltaObjective,
    IReadOnlyDictionary<string, double> ReoptimizedParameters, bool BudgetExhausted,
    IReadOnlyDictionary<string, int> InvalidEvaluationsByState, bool AnyNuisanceBoundActive)
{
    public int? ObjectiveEvaluations { get; init; }
    public int? SearchSolverRuns { get; init; }
    public int? DiagnosticSolverRuns { get; init; }
    public int? FinalSolverRuns { get; init; }
}
public sealed record LikelihoodProfileResult(string Parameter, double BestValue, double BestObjective,
    double Threshold, IReadOnlyList<LikelihoodProfilePoint> Points, bool ProfileOpenAtLowerBound,
    bool ProfileOpenAtUpperBound, IReadOnlyList<IReadOnlyDictionary<string, double>> CompetingModes,
    string Method);

/// <summary>Conditional profile likelihood with nuisance parameters reoptimized independently at every grid value.</summary>
public static class LikelihoodProfiles
{
    public static LikelihoodProfileResult Calculate(CalibrationProblem problem,
        Func<double[], CalibrationObservation, double> prediction, string parameterName,
        IReadOnlyList<double> grid, int seed = 16016, int startsPerPoint = 3, int maximumEvaluationsPerPoint = 3000,
        double deltaObjectiveThreshold = 3.841459, CancellationToken cancellation = default)
    {
        problem.Validate();
        if (grid.Count < 3 || grid.Any(v => !double.IsFinite(v)) || grid.Distinct().Count() != grid.Count ||
            startsPerPoint < 1 || maximumEvaluationsPerPoint < 1 || !double.IsFinite(deltaObjectiveThreshold) || !(deltaObjectiveThreshold > 0))
            throw new ArgumentException("Profile requires ≥3 unique finite points and positive solver controls.");
        int index = Array.FindIndex(problem.Parameters.ToArray(), p => p.Name == parameterName);
        if (index < 0) throw new ArgumentException($"Unknown profile parameter {parameterName}.");
        var parameter = problem.Parameters[index];
        if (parameter.IsFixed) throw new ArgumentException("A fixed parameter has no profile likelihood.");
        if (grid.Any(v => v < parameter.Lower || v > parameter.Upper)) throw new ArgumentOutOfRangeException(nameof(grid), "Profile grid exceeds parameter bounds.");
        var points = new List<LikelihoodProfilePoint>();
        foreach (double fixedValue in grid.Order())
        {
            cancellation.ThrowIfCancellationRequested();
            var parameters = problem.Parameters.ToArray();
            parameters[index] = parameters[index] with { Initial = fixedValue, IsFixed = true };
            var conditioned = problem with { Parameters = parameters };
            CalibrationResult fit;
            CalibrationSearchState? search = null;
            try { fit = CalibrationEngine.Run(conditioned, prediction, unchecked(seed + points.Count), startsPerPoint,
                maximumEvaluationsPerPoint, cancellation: cancellation, checkpoint: state => search = state); }
            catch (CalibrationEvaluationException ex) when (ex.State == "NoValidEvaluation")
            {
                points.Add(new(fixedValue, double.PositiveInfinity, double.PositiveInfinity, new Dictionary<string, double>(),
                    search!.Evaluations >= maximumEvaluationsPerPoint, search.InvalidStates, false)
                { ObjectiveEvaluations = search.Evaluations });
                continue;
            }
            var values = fit.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
            bool bound = fit.Parameters.Where(p => p.Name != parameterName).Any(p => p.BoundaryActive);
            points.Add(new(fixedValue, fit.WeightedObjective, 0, values, fit.BudgetExhausted, fit.InvalidEvaluationsByState, bound)
            { ObjectiveEvaluations = fit.Evaluations });
        }
        return Summarize(parameterName, points, deltaObjectiveThreshold,
            "conditional likelihood profile; nuisance parameters reoptimized at each point");
    }

    /// <summary>Summarize reoptimized grid points and identify sampled minima within the likelihood threshold.</summary>
    public static LikelihoodProfileResult Summarize(string parameter, IReadOnlyList<LikelihoodProfilePoint> points,
        double threshold, string method)
    {
        double minimum = points.Min(p => p.Objective);
        if (!double.IsFinite(minimum)) throw new CalibrationEvaluationException("ProfileInvalid", "Every profile grid point was outside the valid physical domain.");
        var ordered = points.OrderBy(p => p.FixedValue).Select(p => p with { DeltaObjective = p.Objective - minimum }).ToArray();
        var modes = new List<IReadOnlyDictionary<string, double>>();
        for (int first = 0; first < ordered.Length;)
        {
            int last = first;
            double objective = ordered[first].Objective;
            while (last + 1 < ordered.Length && ordered[last + 1].Objective == objective) last++;
            bool leftHigher = first == 0 || ordered[first - 1].Objective > objective;
            bool rightHigher = last == ordered.Length - 1 || ordered[last + 1].Objective > objective;
            if (ordered[first].DeltaObjective <= threshold && leftHigher && rightHigher)
                modes.Add(ordered[first + (last - first) / 2].ReoptimizedParameters);
            first = last + 1;
        }
        double bestValue = ordered.OrderBy(p => p.Objective).First().FixedValue;
        return new(parameter, bestValue, minimum, threshold, ordered, ordered[0].DeltaObjective <= threshold,
            ordered[^1].DeltaObjective <= threshold, modes, method);
    }
}
