namespace Dino2.Core.Calibration;

public sealed record LikelihoodProfilePoint(double FixedValue, double Objective, double DeltaObjective,
    IReadOnlyDictionary<string, double> ReoptimizedParameters, bool BudgetExhausted,
    IReadOnlyDictionary<string, int> InvalidEvaluationsByState, bool AnyNuisanceBoundActive);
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
            startsPerPoint < 1 || maximumEvaluationsPerPoint < 1 || !(deltaObjectiveThreshold > 0))
            throw new ArgumentException("Profile requires ≥3 unique finite points and positive solver controls.");
        int index = Array.FindIndex(problem.Parameters.ToArray(), p => p.Name == parameterName);
        if (index < 0) throw new ArgumentException($"Unknown profile parameter {parameterName}.");
        var parameter = problem.Parameters[index];
        if (parameter.IsFixed) throw new ArgumentException("A fixed parameter has no profile likelihood.");
        if (grid.Any(v => v < parameter.Lower || v > parameter.Upper)) throw new ArgumentOutOfRangeException(nameof(grid), "Profile grid exceeds parameter bounds.");
        var points = new List<LikelihoodProfilePoint>();
        double minimum = double.PositiveInfinity;
        foreach (double fixedValue in grid.Order())
        {
            cancellation.ThrowIfCancellationRequested();
            var parameters = problem.Parameters.ToArray();
            parameters[index] = parameters[index] with { Initial = fixedValue, IsFixed = true };
            var conditioned = problem with { Parameters = parameters };
            CalibrationResult fit;
            try { fit = CalibrationEngine.Run(conditioned, prediction, unchecked(seed + points.Count), startsPerPoint,
                maximumEvaluationsPerPoint, cancellation: cancellation); }
            catch (CalibrationEvaluationException ex) when (ex.State == "NoValidEvaluation")
            {
                points.Add(new(fixedValue, double.PositiveInfinity, double.PositiveInfinity, new Dictionary<string, double>(), true,
                    new Dictionary<string, int> { [ex.State] = 1 }, false));
                continue;
            }
            minimum = Math.Min(minimum, fit.WeightedObjective);
            var values = fit.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
            bool bound = fit.Parameters.Where(p => p.Name != parameterName).Any(p => p.BoundaryActive);
            points.Add(new(fixedValue, fit.WeightedObjective, 0, values, fit.BudgetExhausted, fit.InvalidEvaluationsByState, bound));
        }
        if (!double.IsFinite(minimum)) throw new CalibrationEvaluationException("ProfileInvalid", "Every profile grid point was outside the valid physical domain.");
        points = points.Select(p => p with { DeltaObjective = p.Objective - minimum }).ToList();
        var ordered = points.OrderBy(p => p.FixedValue).ToArray();
        bool lowerOpen = ordered[0].DeltaObjective <= deltaObjectiveThreshold;
        bool upperOpen = ordered[^1].DeltaObjective <= deltaObjectiveThreshold;
        var modes = ordered.Where(p => p.DeltaObjective <= deltaObjectiveThreshold && double.IsFinite(p.Objective))
            .Select(p => p.ReoptimizedParameters).ToArray();
        double bestValue = ordered.OrderBy(p => p.Objective).First().FixedValue;
        return new(parameterName, bestValue, minimum, deltaObjectiveThreshold, ordered, lowerOpen, upperOpen, modes,
            "conditional likelihood profile; nuisance parameters reoptimized at each point; Δobjective threshold supplied by caller");
    }
}
