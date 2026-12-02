using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Concurrent;

namespace Dino2.Core.Calibration;

/// <summary>Bounded weighted least-squares calibration. Feature models are deliberately explicit;
/// engine-specific callers can supply equivalent feature vectors derived from solver runs.</summary>
public static class CalibrationEngine
{
    public static CalibrationResult Run(CalibrationProblem problem, int seed = 1601, int starts = 8,
        int maximumEvaluations = 20000, double stoppingFraction = 1e-7)
        => Run(problem, (x, o) => Predict(problem, x, o), seed, starts, maximumEvaluations, stoppingFraction, CancellationToken.None);

    public static CalibrationResult Run(CalibrationProblem problem,
        Func<double[], CalibrationObservation, double> prediction, int seed = 1601, int starts = 8,
        int maximumEvaluations = 20000, double stoppingFraction = 1e-7,
        CancellationToken cancellation = default, Action<CalibrationProgress>? progress = null,
        Func<double[], IReadOnlyList<CalibrationCovarianceBlock>>? covarianceProvider = null,
        CalibrationSearchState? continuation = null, Action<CalibrationSearchState>? checkpoint = null,
        string searchMethod = "coordinate", bool verifySensitivitySteps = false)
    {
        problem.Validate();
        ArgumentNullException.ThrowIfNull(prediction);
        if (covarianceProvider is null && problem.CovarianceModels is { Count: > 0 })
            covarianceProvider = values =>
            {
                var dictionary = problem.Parameters.Select((p, i) => (p.Name, values[i]))
                    .ToDictionary(p => p.Name, p => p.Item2, StringComparer.Ordinal);
                return (problem.CovarianceBlocks ?? []).Concat(problem.CovarianceModels.Select(model => model.Materialize(dictionary))).ToArray();
            };
        if (starts < 1 || maximumEvaluations < 1 || !(stoppingFraction > 0)) throw new ArgumentOutOfRangeException(nameof(starts));
        var free = problem.Parameters.Select((p, i) => (p, i)).Where(x => !x.p.IsFixed).ToArray();
        var x = problem.Parameters.Select(p => Math.Clamp(p.Initial, p.Lower, p.Upper)).ToArray();
        int actualStarts = Math.Min(starts, maximumEvaluations);
        if (searchMethod is not ("coordinate" or "simplex")) throw new ArgumentException("Unknown calibration search method.", nameof(searchMethod));
        var search = continuation ?? new CalibrationSearchState { BestVector = x, Method = searchMethod };
        if (search.Method != searchMethod) throw new ArgumentException("The checkpoint uses a different search method.", nameof(continuation));
        var simplex = searchMethod == "simplex" && free.Length > 0
            ? new CalibrationSimplexSearch(search, free, actualStarts, maximumEvaluations, stoppingFraction) : null;
        if (continuation is null)
        {
            // Materialize all draws once, preserving the historical System.Random sequence.
            var rng = new Random(seed);
            search.Initializations.Add(x);
            for (int start = 1; start < actualStarts; start++)
            {
                var trial = (double[])x.Clone();
                foreach (var (p, i) in free)
                    trial[i] = p.Lower + ((start - 1 + rng.NextDouble()) / (actualStarts - 1)) * (p.Upper - p.Lower);
                search.Initializations.Add(trial);
            }
        }
        if (search.Initializations.Count != actualStarts || search.Evaluations > maximumEvaluations ||
            search.BestVector.Length != x.Length)
            throw new ArgumentException("Optimizer state does not match the search dimensions or budget.");
        if (covarianceProvider is { } provider)
            covarianceProvider = vector =>
            {
                var current = provider(vector);
                if (search.CovarianceReference is null)
                {
                    foreach (var block in current) _ = Factor(block, ObservationScales(problem, block));
                    search.CovarianceReference = current;
                    return current;
                }
                var reference = search.CovarianceReference;
                if (reference.Count != current.Count)
                    throw new CalibrationEvaluationException("CovarianceSupportChanges", "The number of active covariance blocks changed.");
                for (int i = 0; i < reference.Count; i++)
                {
                    var expected = reference[i];
                    var block = current[i];
                    var scales = ObservationScales(problem, expected);
                    if (expected.Name != block.Name || !expected.ObservationIds.SequenceEqual(block.ObservationIds) ||
                        !Factor(expected, scales).HasSameSupport(Factor(block, scales)))
                        throw new CalibrationEvaluationException("CovarianceSupportChanges", $"Covariance block {expected.Name} changed statistical support.");
                }
                return current;
            };
        var invalidStates = new ConcurrentDictionary<string, int>(search.InvalidStates, StringComparer.Ordinal);
        var failedEvaluations = search.Failures;
        double EvaluateObjective(double[] values)
        {
            try { return Objective(problem, values, prediction, covarianceProvider); }
            catch (ArgumentException ex) when (covarianceProvider is not null)
            {
                invalidStates.AddOrUpdate("CovarianceInvalid", 1, (_, count) => count + 1);
                failedEvaluations.Add(new("CovarianceInvalid", problem.Parameters.Select((p, i) => (p.Name, values[i]))
                    .ToDictionary(v => v.Name, v => v.Item2, StringComparer.Ordinal), null, ex.Message));
                return double.PositiveInfinity;
            }
            catch (CalibrationEvaluationBatchException ex)
            {
                var vector = problem.Parameters.Select((p, i) => (p.Name, values[i]))
                    .ToDictionary(v => v.Name, v => v.Item2, StringComparer.Ordinal);
                foreach (var failure in ex.Failures)
                {
                    invalidStates.AddOrUpdate(failure.State, 1, (_, count) => count + 1);
                    failedEvaluations.Add(new(failure.State, vector, failure.Run, failure.Message, ex.CompletedRuns));
                }
                return double.PositiveInfinity;
            }
            catch (CalibrationEvaluationException ex)
            {
                invalidStates.AddOrUpdate(ex.State, 1, (_, count) => count + 1);
                failedEvaluations.Add(new(ex.State, problem.Parameters.Select((p, i) => (p.Name, values[i]))
                    .ToDictionary(v => v.Name, v => v.Item2, StringComparer.Ordinal), ex.Run, ex.Message));
                return double.PositiveInfinity;
            }
        }
        void PrepareNext()
        {
            if (simplex is not null)
            {
                simplex.Prepare();
                return;
            }
            while (search.Pending is null && search.Start < actualStarts && !search.Exhausted)
            {
                if (search.Trial is null)
                {
                    search.Reservation = Math.Max(1, (maximumEvaluations - search.Evaluations) / (actualStarts - search.Start));
                    search.StartEvaluations = 0;
                    search.Steps = free.Select(q => (q.p.Upper - q.p.Lower) * .25).ToArray();
                    search.Cursor = 0;
                    search.Improved = false;
                    search.Pending = search.Initializations[search.Start];
                    return;
                }

                if (free.Length > 0 && search.Cursor < 2 * free.Length)
                {
                    if (search.Evaluations >= maximumEvaluations) search.Exhausted = true;
                    else if (search.StartEvaluations >= search.Reservation) search.Cursor = 2 * free.Length;
                    else
                    {
                        int cursor = search.Cursor++;
                        int j = cursor / 2;
                        var (p, i) = free[j];
                        var candidate = (double[])search.Trial.Clone();
                        candidate[i] = Math.Clamp(candidate[i] + (cursor % 2 == 0 ? -1 : 1) * search.Steps[j], p.Lower, p.Upper);
                        if (candidate[i] != search.Trial[i]) search.Pending = candidate;
                        continue;
                    }
                }

                if (!search.Improved)
                    for (int j = 0; j < search.Steps.Length; j++) search.Steps[j] *= .5;
                search.Cursor = 0;
                search.Improved = false;
                if (search.Exhausted || (search.StartEvaluations >= search.Reservation && search.Evaluations < maximumEvaluations) ||
                    Enumerable.Range(0, free.Length).All(j => search.Steps[j] <= stoppingFraction * Math.Max(1, free[j].p.Upper - free[j].p.Lower)))
                {
                    search.Modes.Add(new(search.TrialValue, search.Trial));
                    search.Start++;
                    search.Trial = null;
                }
            }
        }

        PrepareNext();
        if (continuation is null) checkpoint?.Invoke(search);
        while (search.Pending is { } candidate)
        {
            cancellation.ThrowIfCancellationRequested();
            double objective = EvaluateObjective(candidate);
            search.Evaluations++;
            search.StartEvaluations++;
            if (objective < search.BestObjective)
            {
                search.BestObjective = objective;
                search.BestVector = candidate;
            }
            if (simplex is not null)
                simplex.Accept(candidate, objective);
            else if (search.Trial is null)
            {
                search.StartsExecuted++;
                search.Trial = candidate;
                search.TrialValue = objective;
            }
            else if (objective < search.TrialValue && (!double.IsFinite(search.TrialValue) ||
                objective + 1e-12 * Math.Max(1, Math.Abs(search.TrialValue)) < search.TrialValue))
            {
                search.Trial = candidate;
                search.TrialValue = objective;
                search.Improved = true;
            }
            search.Pending = null;
            PrepareNext();
            if (checkpoint is not null)
            {
                search.InvalidStates = new(invalidStates, StringComparer.Ordinal);
                checkpoint(search);
            }
            if (progress is not null)
                progress(new(search.Evaluations, objective, search.BestObjective,
                    problem.Parameters.Select((p, i) => (p.Name, search.BestVector[i]))
                        .ToDictionary(v => v.Name, v => v.Item2, StringComparer.Ordinal)));
        }
        cancellation.ThrowIfCancellationRequested();
        double best = search.BestObjective;
        double[] bestX = search.BestVector;
        if (!double.IsFinite(best))
        {
            string reasons = string.Join(", ", invalidStates.OrderBy(state => state.Key, StringComparer.Ordinal)
                .Select(state => $"{state.Key}={state.Value}"));
            throw new CalibrationEvaluationException("NoValidEvaluation", $"All attempted parameter vectors were inadmissible ({reasons}).");
        }
        var jac = Jacobian(problem, bestX, prediction, invalidStates, covarianceProvider);
        var parameterScales = free.Select(q => q.p.MeasuredStandardUncertainty ?? (q.p.Upper - q.p.Lower)).ToArray();
        var information = (double[,])jac.Clone();
        for (int r = 0; r < jac.GetLength(0); r++) for (int k = 0; k < free.Length; k++) information[r, k] *= parameterScales[k];
        if (covarianceProvider is not null && free.Length > 0)
            information = AppendCovarianceInformation(information, problem, bestX, free, parameterScales, covarianceProvider);
        var stepChecks = new List<CalibrationSensitivityStepDiagnostic>();
        if (verifySensitivitySteps && free.Length > 0)
        {
            var fine = Jacobian(problem, bestX, prediction, invalidStates, covarianceProvider, .5);
            var fineInformation = covarianceProvider is null ? null : AppendCovarianceInformation(
                new double[0, free.Length], problem, bestX, free, parameterScales, covarianceProvider, .5);
            for (int k = 0; k < free.Length; k++)
            {
                var (relative, norm) = CompareColumn(jac, fine, k);
                var (covarianceRelative, covarianceNorm) = fineInformation is null
                    ? (0d, 0d) : CompareColumn(information, fineInformation, k, jac.GetLength(0));
                double step = SensitivityStep(free[k].p, bestX[free[k].i]);
                stepChecks.Add(new(free[k].p.Name, step, step / 2, relative,
                    Math.Max(relative, covarianceRelative) > .1 ? "PerturbationSensitive" :
                    norm == 0 && covarianceNorm == 0 ? "VanishingDifferential" : "StableAcrossPerturbationSteps")
                { CovarianceRelativeDisagreement = covarianceProvider is null ? null : covarianceRelative });
            }
        }
        var (singular, covariance, weak) = Information(information);
        if (stepChecks.Any(check => check.Status == "PerturbationSensitive")) covariance = null;
        var weakDirections = weak.Select(direction => new CalibrationSingularDirection(direction.Relative,
            free.Select((entry, index) => (entry.p.Name, direction.Vector[index]))
                .ToDictionary(entry => entry.Name, entry => entry.Item2, StringComparer.Ordinal))).ToArray();
        if (covariance is not null)
            for (int i = 0; i < free.Length; i++) for (int jx = 0; jx < free.Length; jx++) covariance[i, jx] *= parameterScales[i] * parameterScales[jx];
        var diagnostics = new List<ParameterDiagnostic>();
        for (int i = 0; i < problem.Parameters.Count; i++)
        {
            var p = problem.Parameters[i];
            if (p.IsFixed) { diagnostics.Add(new(p.Name, bestX[i], 0, p.MeasuredValue is null ? "fixed" : "measured-and-fixed", ParameterStatus.Fixed, false, new Dictionary<string, double>())); continue; }
            int fi = Array.FindIndex(free, f => f.i == i);
            bool unstable = stepChecks.Any(check => check.Parameter == p.Name && check.Status == "PerturbationSensitive");
            double se = covariance is null || unstable ? double.PositiveInfinity : Math.Sqrt(Math.Max(0, covariance[fi, fi]));
            double range = p.Upper - p.Lower;
            bool boundaryActive = bestX[i] <= p.Lower + 1e-6 * range || bestX[i] >= p.Upper - 1e-6 * range;
            var status = boundaryActive || unstable ? ParameterStatus.Indeterminate : singular.Count == 0 || singular[^1] < 1e-3
                ? (double.IsFinite(se) && 3.92 * se < .8 * range ? ParameterStatus.PartiallyIdentified : ParameterStatus.Indeterminate)
                : (double.IsFinite(se) && 3.92 * se < .5 * range ? ParameterStatus.Identified : ParameterStatus.PartiallyIdentified);
            var cor = new Dictionary<string, double>();
            if (covariance is not null)
                for (int j = 0; j < free.Length; j++) if (j != fi)
                {
                    double den = Math.Sqrt(Math.Max(0, covariance[fi, fi] * covariance[j, j]));
                    if (den > 0) cor[problem.Parameters[free[j].i].Name] = covariance[fi, j] / den;
                }
            string inputClass = p.MeasuredValue is null ? "estimated" : "estimated-with-measurement-prior";
            diagnostics.Add(new(p.Name, bestX[i], double.IsFinite(se) ? 1.96 * se : null, inputClass, status, boundaryActive, cor));
        }
        var predicted = problem.Observations.ToDictionary(o => ObservationKey(o.Condition, o.Observable), o => prediction(bestX, o), StringComparer.Ordinal);
        var whitened = problem.Observations.ToDictionary(o => ObservationKey(o.Condition, o.Observable),
            o => (predicted[ObservationKey(o.Condition, o.Observable)] - o.Measured) / o.StandardUncertainty, StringComparer.Ordinal);
        double covarianceLogDeterminant = 0;
        var covarianceDiagnostics = new List<CovarianceBlockDiagnostic>();
        foreach (var block in covarianceProvider?.Invoke(bestX) ?? problem.CovarianceBlocks ?? [])
        {
            var raw = block.ObservationIds.Select(k => predicted[ObservationKey(k.Condition, k.Observable)] -
                problem.Observations.Single(o => o.Condition == k.Condition && o.Observable == k.Observable).Measured).ToArray();
            var scales = ObservationScales(problem, block);
            var normalized = raw.Select((value, i) => value / scales[i]).ToArray();
            var factor = Factor(block, scales);
            double logDeterminant = LogDeterminant(factor, scales);
            if (covarianceProvider is not null) covarianceLogDeterminant += logDeterminant;
            double[] whitenedBlock;
            if (factor.Rank == factor.Dimension)
                whitenedBlock = ForwardSolve(Cholesky(block), raw);
            else
                whitenedBlock = factor.WhitenInInputCoordinates(normalized);
            for (int i = 0; i < whitenedBlock.Length; i++)
            {
                var key = block.ObservationIds[i];
                whitened[ObservationKey(key.Condition, key.Observable)] = whitenedBlock[i];
            }
            covarianceDiagnostics.Add(new(block.Name, factor.Dimension, factor.Rank, factor.RelativeEigenvalueTolerance,
                factor.NullspaceNorm(normalized), logDeterminant, factor.ProjectedEigenvalues)
            { StandardizationScales = scales });
        }
        var residuals = problem.Observations.Select(o =>
        {
            string key = ObservationKey(o.Condition, o.Observable);
            return new ResidualDiagnostic(o.Condition, o.Observable, o.Measured, predicted[key], predicted[key] - o.Measured, whitened[key]);
        }).ToArray();
        string? hash = problem.SourceSha256 ?? (File.Exists(problem.Source) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(problem.Source))) : null);
        var fullCovariance = covariance is null ? null : Enumerable.Range(0, problem.Parameters.Count)
            .Select(i => (IReadOnlyList<double>)Enumerable.Range(0, problem.Parameters.Count).Select(j =>
            {
                int a = Array.FindIndex(free, f => f.i == i), b = Array.FindIndex(free, f => f.i == j);
                return a >= 0 && b >= 0 ? covariance[a, b] : 0;
            }).ToArray()).ToArray();
        double modeTolerance = 1e-6 * Math.Max(1, Math.Abs(best));
        var alternatives = search.Modes.Where(m => Math.Abs(m.Objective - best) <= modeTolerance &&
                Enumerable.Range(0, m.Parameters.Length).Any(i => Math.Abs(m.Parameters[i] - bestX[i]) > 1e-3 * Math.Max(1, problem.Parameters[i].Upper - problem.Parameters[i].Lower)))
            .GroupBy(m => string.Join("|", m.Parameters.Select(v => Math.Round(v, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture))))
            .Select(g => g.First()).Select(m => new CalibrationMode(m.Objective,
                problem.Parameters.Select((p, i) => (p.Name, m.Parameters[i])).ToDictionary(q => q.Name, q => q.Item2))).ToArray();
        string uncertaintyMethod = covarianceProvider is null
            ? "local-linear Gaussian approximation with fixed observation uncertainties; not a profile or posterior interval"
            : "expected Gaussian Fisher information includes the mean Jacobian and covariance derivatives; objective includes Gaussian log determinant; not a profile or posterior interval";
        return new CalibrationResult(problem.Name, problem.DataClass, search.Evaluations, search.StartsExecuted, seed, best, search.Exhausted, diagnostics, singular, fullCovariance,
            uncertaintyMethod, alternatives, residuals,
            new Dictionary<string, int>(invalidStates), failedEvaluations.AsReadOnly(), hash, covarianceLogDeterminant)
        { CovarianceDiagnostics = covarianceDiagnostics, WeakDirections = weakDirections, SearchMethod = searchMethod, SensitivityStepChecks = stepChecks };
    }

    private static double Predict(CalibrationProblem problem, double[] x, CalibrationObservation o)
    {
        if (problem.ModelKind == "physical-solver") throw new InvalidOperationException("physical-solver requires a solver adapter.");
        double y = 0;
        for (int i = 0; i < problem.Parameters.Count; i++)
        {
            double feature = o.Features.TryGetValue(problem.Parameters[i].Name, out double f) ? f : 0;
            y += (problem.ModelKind == "quadratic-feature" ? x[i] * x[i] : x[i]) * feature;
        }
        return y;
    }

    private static double Objective(CalibrationProblem problem, double[] x, Func<double[], CalibrationObservation, double> prediction,
        Func<double[], IReadOnlyList<CalibrationCovarianceBlock>>? covarianceProvider)
    {
        double sum = 0;
        var predictions = problem.Observations.ToDictionary(o => ObservationKey(o.Condition, o.Observable), o => prediction(x, o), StringComparer.Ordinal);
        var covarianceIds = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<CalibrationCovarianceBlock> blocks = covarianceProvider?.Invoke(x) ?? problem.CovarianceBlocks ?? [];
        foreach (var block in blocks)
        {
            var raw = new double[block.ObservationIds.Count];
            for (int i = 0; i < raw.Length; i++)
            {
                var key = block.ObservationIds[i];
                string id = ObservationKey(key.Condition, key.Observable);
                var observation = problem.Observations.Single(o => o.Condition == key.Condition && o.Observable == key.Observable);
                raw[i] = predictions[id] - observation.Measured;
                covarianceIds.Add(id);
            }
            var scales = ObservationScales(problem, block);
            CovarianceSubspace factor;
            try { factor = Factor(block, scales); }
            catch (ArgumentException ex) { throw new CalibrationEvaluationException("CovarianceInvalid", ex.Message); }
            var normalized = raw.Select((value, i) => value / scales[i]).ToArray();
            double nullspaceResidual = factor.NullspaceNorm(normalized);
            const double relativeSupportTolerance = 1e-9;
            double supportTolerance = relativeSupportTolerance * Math.Max(1, Math.Sqrt(normalized.Sum(v => v * v)));
            if (factor.Rank < factor.Dimension && nullspaceResidual > supportTolerance)
                throw new CalibrationEvaluationException("CovarianceSupportMismatch",
                    $"Covariance block {block.Name}: standardized null-space residual {nullspaceResidual:R} exceeds {supportTolerance:R}.");
            foreach (double residual in factor.Whiten(normalized)) sum += residual * residual;
            if (covarianceProvider is not null)
                sum += LogDeterminant(factor, scales);
        }
        foreach (var o in problem.Observations)
        {
            string id = ObservationKey(o.Condition, o.Observable);
            if (covarianceIds.Contains(id)) continue;
            double r = (predictions[id] - o.Measured) / o.StandardUncertainty;
            sum += r * r;
        }
        foreach (int i in Enumerable.Range(0, x.Length))
        {
            var p = problem.Parameters[i];
            if (p.MeasuredValue is double m && p.MeasuredStandardUncertainty is double s)
            { double r = (x[i] - m) / s; sum += r * r; }
        }
        return sum;
    }

    private static double[,] Jacobian(CalibrationProblem problem, double[] x,
        Func<double[], CalibrationObservation, double> prediction, ConcurrentDictionary<string, int> invalidStates,
        Func<double[], IReadOnlyList<CalibrationCovarianceBlock>>? covarianceProvider, double stepScale = 1)
    {
        var free = problem.Parameters.Select((p, i) => (p, i)).Where(v => !v.p.IsFixed).ToArray();
        var covarianceBlocks = covarianceProvider?.Invoke(x) ?? problem.CovarianceBlocks ?? [];
        int covarianceRows = covarianceBlocks.Sum(block => Factor(block, ObservationScales(problem, block)).Rank);
        var j = new double[problem.Observations.Count + problem.Parameters.Count + covarianceRows, free.Length];
        for (int k = 0; k < free.Length; k++)
        {
            var (p, i) = free[k];
            double h = stepScale * SensitivityStep(p, x[i]);
            var xp = (double[])x.Clone(); var xm = (double[])x.Clone(); xp[i] = Math.Min(p.Upper, x[i] + h); xm[i] = Math.Max(p.Lower, x[i] - h);
            for (int r = 0; r < problem.Observations.Count; r++)
            {
                var o = problem.Observations[r];
                double baseValue = prediction(x, o);
                double? plus = xp[i] > x[i] ? TryPredict(xp, o) : null;
                double? minus = xm[i] < x[i] ? TryPredict(xm, o) : null;
                j[r, k] = plus is double pv && minus is double mv ? (pv - mv) / (xp[i] - xm[i]) :
                    plus is double onlyPlus ? (onlyPlus - baseValue) / (xp[i] - x[i]) :
                    minus is double onlyMinus ? (baseValue - onlyMinus) / (x[i] - xm[i]) :
                    throw new CalibrationEvaluationException("SensitivityInvalid", $"No valid one-sided perturbation for {problem.Parameters[free[k].i].Name}.");

                double? TryPredict(double[] vector, CalibrationObservation observation)
                {
                    try { return prediction(vector, observation); }
                    catch (CalibrationEvaluationException ex) { invalidStates.AddOrUpdate(ex.State, 1, (_, count) => count + 1); return null; }
                }
            }
            if (p.MeasuredValue is double && p.MeasuredStandardUncertainty is double s) j[problem.Observations.Count + i, k] = 1 / s;
        }
        var blockIds = new HashSet<string>(StringComparer.Ordinal);
        int covarianceRow = problem.Observations.Count + problem.Parameters.Count;
        foreach (var block in covarianceBlocks)
        {
            var scales = ObservationScales(problem, block);
            var factor = Factor(block, scales);
            for (int i = 0; i < block.ObservationIds.Count; i++) blockIds.Add(ObservationKey(block.ObservationIds[i].Condition, block.ObservationIds[i].Observable));
            var raw = new double[block.ObservationIds.Count, free.Length];
            for (int i = 0; i < block.ObservationIds.Count; i++)
            {
                int row = Array.FindIndex(problem.Observations.ToArray(), o => o.Condition == block.ObservationIds[i].Condition && o.Observable == block.ObservationIds[i].Observable);
                for (int k = 0; k < free.Length; k++) raw[i, k] = j[row, k] / scales[i];
            }
            var solved = factor.WhitenRows(raw);
            for (int i = 0; i < block.ObservationIds.Count; i++)
            {
                int row = Array.FindIndex(problem.Observations.ToArray(), o => o.Condition == block.ObservationIds[i].Condition && o.Observable == block.ObservationIds[i].Observable);
                for (int k = 0; k < free.Length; k++) j[row, k] = 0;
            }
            for (int i = 0; i < factor.Rank; i++) for (int k = 0; k < free.Length; k++) j[covarianceRow + i, k] = solved[i, k];
            covarianceRow += factor.Rank;
        }
        for (int r = 0; r < problem.Observations.Count; r++)
        {
            var o = problem.Observations[r];
            if (blockIds.Contains(ObservationKey(o.Condition, o.Observable))) continue;
            for (int k = 0; k < free.Length; k++) j[r, k] /= o.StandardUncertainty;
        }
        return j;
    }

    private static double SensitivityStep(CalibrationParameter parameter, double center) =>
        Math.Max((parameter.Upper - parameter.Lower) * 1e-5, 1e-8 * Math.Max(1, Math.Abs(center)));

    private static string ObservationKey(string condition, string observable) => condition + "\u001f" + observable;

    private static double[] ObservationScales(CalibrationProblem problem, CalibrationCovarianceBlock block) =>
        block.ObservationIds.Select(key => problem.Observations.Single(o =>
            o.Condition == key.Condition && o.Observable == key.Observable).StandardUncertainty).ToArray();

    private static double LogDeterminant(CovarianceSubspace factor, double[] scales) =>
        factor.PseudoLogDeterminant + (factor.Rank == factor.Dimension ? 2 * scales.Sum(scale => Math.Log(scale)) : 0);

    private static CovarianceSubspace Factor(CalibrationCovarianceBlock block, double[] scales)
    {
        int n = block.Covariance.Count;
        var matrix = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) matrix[i, j] = block.Covariance[i][j] / scales[i] / scales[j];
        return CovarianceSubspace.Factor(matrix);
    }

    private static double[,] Cholesky(CalibrationCovarianceBlock block)
    {
        int n = block.Covariance.Count;
        var lower = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j <= i; j++)
        {
            double sum = block.Covariance[i][j];
            for (int k = 0; k < j; k++) sum -= lower[i, k] * lower[j, k];
            if (i == j)
            {
                if (!(sum > 0)) throw new ArgumentException($"Covariance block {block.Name} is not positive definite.");
                lower[i, j] = Math.Sqrt(sum);
            }
            else lower[i, j] = sum / lower[j, j];
        }
        return lower;
    }

    private static (double Relative, double Norm) CompareColumn(double[,] coarse, double[,] fine, int column, int coarseStart = 0)
    {
        double difference = 0, norm = 0;
        for (int row = 0; row < fine.GetLength(0); row++)
        {
            difference += Math.Pow(coarse[row + coarseStart, column] - fine[row, column], 2);
            norm += Math.Pow(fine[row, column], 2);
        }
        return (Math.Sqrt(difference) / Math.Max(Math.Sqrt(norm), 1e-15), Math.Sqrt(norm));
    }

    private static double[,] AppendCovarianceInformation(double[,] meanJacobian, CalibrationProblem problem,
        double[] optimum, (CalibrationParameter p, int i)[] free, double[] parameterScales,
        Func<double[], IReadOnlyList<CalibrationCovarianceBlock>> provider, double stepFactor = 1)
    {
        var centerBlocks = provider(optimum);
        var rows = new List<double[]>();
        for (int b = 0; b < centerBlocks.Count; b++)
        {
            var center = centerBlocks[b];
            int n = center.ObservationIds.Count;
            var scales = ObservationScales(problem, center);
            var factor = Factor(center, scales);
            var derivatives = new double[free.Length][,];
            for (int p = 0; p < free.Length; p++)
            {
                int parameterIndex = free[p].i;
                double h = Math.Max(Math.Abs(optimum[parameterIndex]) * 1e-5,
                    Math.Max((free[p].p.Upper - free[p].p.Lower) * 1e-7, 1e-10)) * stepFactor;
                double[] plusX = (double[])optimum.Clone(), minusX = (double[])optimum.Clone();
                plusX[parameterIndex] = Math.Min(free[p].p.Upper, optimum[parameterIndex] + h);
                minusX[parameterIndex] = Math.Max(free[p].p.Lower, optimum[parameterIndex] - h);
                double denominator = plusX[parameterIndex] - minusX[parameterIndex];
                if (!(denominator > 0)) continue;
                var plus = FindMatchingBlock(provider(plusX), center);
                var minus = FindMatchingBlock(provider(minusX), center);
                var sigmaDerivative = new double[n, n];
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
                    sigmaDerivative[i, j] = (plus.Covariance[i][j] - minus.Covariance[i][j]) / denominator * parameterScales[p] / scales[i] / scales[j];
                // A_i=L^-1 (dΣ/dθ_i) L^-T; vec(A_i)/sqrt(2) adds the covariance term
                // 1/2 tr(Σ^-1 Σ_i Σ^-1 Σ_j) to the expected Gaussian Fisher matrix.
                if (!factor.HasSameSupport(Factor(plus, scales)) || !factor.HasSameSupport(Factor(minus, scales)))
                    throw new CalibrationEvaluationException("CovarianceSupportChanges",
                        $"Covariance block {center.Name} changes resolved support under parameter perturbation.");
                derivatives[p] = factor.WhitenCovarianceDerivative(sigmaDerivative);
            }
            for (int i = 0; i < factor.Rank; i++) for (int j = 0; j < factor.Rank; j++)
            {
                var row = new double[free.Length];
                for (int p = 0; p < free.Length; p++) row[p] = derivatives[p][i, j] / Math.Sqrt(2);
                rows.Add(row);
            }
        }
        var result = new double[meanJacobian.GetLength(0) + rows.Count, meanJacobian.GetLength(1)];
        for (int i = 0; i < meanJacobian.GetLength(0); i++) for (int j = 0; j < meanJacobian.GetLength(1); j++) result[i, j] = meanJacobian[i, j];
        for (int i = 0; i < rows.Count; i++) for (int j = 0; j < free.Length; j++) result[meanJacobian.GetLength(0) + i, j] = rows[i][j];
        return result;

        static CalibrationCovarianceBlock FindMatchingBlock(IReadOnlyList<CalibrationCovarianceBlock> blocks, CalibrationCovarianceBlock expected) =>
            blocks.SingleOrDefault(b => b.Name == expected.Name && b.ObservationIds.SequenceEqual(expected.ObservationIds))
            ?? throw new ArgumentException($"Covariance block {expected.Name} changed identity while differentiating its Fisher information.");
    }

    private static double[,] InverseLower(double[,] lower)
    {
        int n = lower.GetLength(0); var inverse = new double[n, n];
        for (int column = 0; column < n; column++)
        {
            var basis = new double[n]; basis[column] = 1;
            var solved = ForwardSolve(lower, basis);
            for (int row = 0; row < n; row++) inverse[row, column] = solved[row];
        }
        return inverse;
    }

    private static double[,] Multiply(double[,] a, double[,] b)
    {
        int rows = a.GetLength(0), inner = a.GetLength(1), columns = b.GetLength(1);
        if (inner != b.GetLength(0)) throw new ArgumentException("Matrix dimensions do not align.");
        var result = new double[rows, columns];
        for (int i = 0; i < rows; i++) for (int k = 0; k < inner; k++) for (int j = 0; j < columns; j++)
            result[i, j] += a[i, k] * b[k, j];
        return result;
    }

    private static double[,] Transpose(double[,] a)
    {
        var result = new double[a.GetLength(1), a.GetLength(0)];
        for (int i = 0; i < a.GetLength(0); i++) for (int j = 0; j < a.GetLength(1); j++) result[j, i] = a[i, j];
        return result;
    }

    private static double[] ForwardSolve(double[,] lower, IReadOnlyList<double> source)
    {
        int n = source.Count;
        var result = new double[n];
        for (int i = 0; i < n; i++)
        {
            double value = source[i];
            for (int j = 0; j < i; j++) value -= lower[i, j] * result[j];
            result[i] = value / lower[i, i];
        }
        return result;
    }

    private static (List<double> Singular, double[,]? Covariance, List<(double Relative, double[] Vector)> Weak) Information(double[,] j)
    {
        int rows = j.GetLength(0), n = j.GetLength(1);
        if (n == 0) return ([], new double[0, 0], []);
        var a = (double[,])j.Clone();
        var vectors = new double[n, n];
        for (int i = 0; i < n; i++) vectors[i, i] = 1;
        for (int sweep = 0; sweep < Math.Max(12, 8 * n * n); sweep++)
        {
            bool changed = false;
            for (int p = 0; p < n; p++) for (int q = p + 1; q < n; q++)
            {
                double alpha = 0, beta = 0, gamma = 0;
                for (int r = 0; r < rows; r++) { double x = a[r, p], y = a[r, q]; alpha += x * x; beta += y * y; gamma += x * y; }
                if (alpha == 0 || beta == 0 || Math.Abs(gamma) <= 1e-14 * Math.Sqrt(alpha * beta)) continue;
                double tau = (beta - alpha) / (2 * gamma);
                double t = tau == 0 ? 1 : Math.CopySign(1, tau) / (Math.Abs(tau) + Math.Sqrt(1 + tau * tau));
                double c = 1 / Math.Sqrt(1 + t * t), s = c * t;
                for (int r = 0; r < rows; r++)
                {
                    double x = a[r, p], y = a[r, q];
                    a[r, p] = c * x - s * y; a[r, q] = s * x + c * y;
                }
                for (int r = 0; r < n; r++)
                {
                    double x = vectors[r, p], y = vectors[r, q];
                    vectors[r, p] = c * x - s * y; vectors[r, q] = s * x + c * y;
                }
                changed = true;
            }
            if (!changed) break;
        }
        var norms = new double[n];
        for (int col = 0; col < n; col++) for (int r = 0; r < rows; r++) norms[col] += a[r, col] * a[r, col];
        int[] order = Enumerable.Range(0, n).OrderByDescending(i => norms[i]).ToArray();
        double[] singular = order.Select(i => Math.Sqrt(Math.Max(0, norms[i]))).ToArray();
        double max = singular.Length == 0 ? 0 : singular[0];
        var relative = singular.Select(value => max > 0 ? value / max : 0).ToList();
        var weak = new List<(double Relative, double[] Vector)>();
        for (int i = 0; i < n; i++)
            if (relative[i] < 1e-3)
                weak.Add((relative[i], Enumerable.Range(0, n).Select(row => vectors[row, order[i]]).ToArray()));
        if (max == 0 || singular.Any(value => value <= max * 1e-12)) return (relative, null, weak);
        var covariance = new double[n, n];
        for (int k = 0; k < n; k++)
        {
            int source = order[k];
            for (int i = 0; i < n; i++) for (int q = 0; q < n; q++)
                covariance[i, q] += vectors[i, source] * vectors[q, source] / norms[source];
        }
        return (relative, covariance, weak);
    }

    public static void SaveResult(string path, CalibrationResult result) =>
        File.WriteAllText(path, JsonSerializer.Serialize(result, new JsonSerializerOptions
        { WriteIndented = true, Converters = { new JsonStringEnumConverter() } }));
}
