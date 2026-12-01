using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dino2.Core.Calibration;

/// <summary>Bounded weighted least-squares calibration. Feature models are deliberately explicit;
/// engine-specific callers can supply equivalent feature vectors derived from solver runs.</summary>
public static class CalibrationEngine
{
    public static CalibrationResult Run(CalibrationProblem problem, int seed = 1601, int starts = 8,
        int maximumEvaluations = 20000, double stoppingFraction = 1e-7)
    {
        problem.Validate();
        if (starts < 1 || maximumEvaluations < 1 || !(stoppingFraction > 0)) throw new ArgumentOutOfRangeException(nameof(starts));
        var free = problem.Parameters.Select((p, i) => (p, i)).Where(x => !x.p.IsFixed).ToArray();
        var x = problem.Parameters.Select(p => Math.Clamp(p.Initial, p.Lower, p.Upper)).ToArray();
        int evals = 0;
        int startsExecuted = 0;
        bool exhausted = false;
        double best = double.PositiveInfinity;
        double[] bestX = (double[])x.Clone();
        var rng = new Random(seed);
        int actualStarts = Math.Min(starts, maximumEvaluations);
        var localModes = new List<(double Objective, double[] Parameters)>();
        for (int start = 0; start < actualStarts && !exhausted; start++)
        {
            startsExecuted++;
            var trial = (double[])x.Clone();
            if (start > 0)
            {
                foreach (var (p, i) in free)
                    trial[i] = p.Lower + ((start - 1 + rng.NextDouble()) / Math.Max(1, actualStarts - 1)) * (p.Upper - p.Lower);
            }
            double value = Objective(problem, trial);
            evals++;
            if (value < best) { best = value; bestX = (double[])trial.Clone(); }
            var steps = free.Select(q => (q.p.Upper - q.p.Lower) * .25).ToArray();
            while (steps.Length > 0)
            {
                bool improved = false;
                for (int j = 0; j < free.Length; j++)
                {
                    foreach (int direction in new[] { -1, 1 })
                    {
                        if (evals >= maximumEvaluations) { exhausted = true; break; }
                        var candidate = (double[])trial.Clone();
                        var (p, i) = free[j];
                        candidate[i] = Math.Clamp(trial[i] + direction * steps[j], p.Lower, p.Upper);
                        if (candidate[i] == trial[i]) continue;
                        var candidateValue = Objective(problem, candidate); evals++;
                        if (candidateValue + 1e-12 * Math.Max(1, value) < value)
                        {
                            trial = candidate; value = candidateValue; improved = true;
                            if (value < best) { best = value; bestX = (double[])trial.Clone(); }
                        }
                    }
                    if (exhausted) break;
                }
                if (!improved) for (int j = 0; j < steps.Length; j++) steps[j] *= .5;
                if (steps.Length == 0 || Enumerable.Range(0, steps.Length).All(j => steps[j] <= stoppingFraction * Math.Max(1, free[j].p.Upper - free[j].p.Lower))) break;
            }
            localModes.Add((value, (double[])trial.Clone()));
        }
        var jac = Jacobian(problem, bestX);
        var (singular, covariance) = Information(jac);
        var diagnostics = new List<ParameterDiagnostic>();
        for (int i = 0; i < problem.Parameters.Count; i++)
        {
            var p = problem.Parameters[i];
            if (p.IsFixed) { diagnostics.Add(new(p.Name, bestX[i], 0, p.MeasuredValue is null ? "fixed" : "measured-and-fixed", ParameterStatus.Fixed, false, new Dictionary<string, double>())); continue; }
            int fi = Array.FindIndex(free, f => f.i == i);
            double se = covariance is null ? double.PositiveInfinity : Math.Sqrt(Math.Max(0, covariance[fi, fi]));
            double range = p.Upper - p.Lower;
            bool boundaryActive = bestX[i] <= p.Lower + 1e-6 * range || bestX[i] >= p.Upper - 1e-6 * range;
            var status = boundaryActive ? ParameterStatus.Indeterminate : singular.Count == 0 || singular[^1] < 1e-3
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
        var residuals = problem.Observations.Select(o =>
        {
            double pred = Predict(problem, bestX, o);
            return new ResidualDiagnostic(o.Condition, o.Observable, o.Measured, pred, pred - o.Measured, (pred - o.Measured) / o.StandardUncertainty);
        }).ToArray();
        string? hash = problem.SourceSha256 ?? (File.Exists(problem.Source) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(problem.Source))) : null);
        var fullCovariance = covariance is null ? null : Enumerable.Range(0, problem.Parameters.Count)
            .Select(i => (IReadOnlyList<double>)Enumerable.Range(0, problem.Parameters.Count).Select(j =>
            {
                int a = Array.FindIndex(free, f => f.i == i), b = Array.FindIndex(free, f => f.i == j);
                return a >= 0 && b >= 0 ? covariance[a, b] : 0;
            }).ToArray()).ToArray();
        double modeTolerance = 1e-6 * Math.Max(1, Math.Abs(best));
        var alternatives = localModes.Where(m => Math.Abs(m.Objective - best) <= modeTolerance &&
                Enumerable.Range(0, m.Parameters.Length).Any(i => Math.Abs(m.Parameters[i] - bestX[i]) > 1e-3 * Math.Max(1, problem.Parameters[i].Upper - problem.Parameters[i].Lower)))
            .GroupBy(m => string.Join("|", m.Parameters.Select(v => Math.Round(v, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture))))
            .Select(g => g.First()).Select(m => new CalibrationMode(m.Objective,
                problem.Parameters.Select((p, i) => (p.Name, m.Parameters[i])).ToDictionary(q => q.Name, q => q.Item2))).ToArray();
        return new(problem.Name, problem.DataClass, evals, startsExecuted, seed, best, exhausted, diagnostics, singular, fullCovariance,
            "local-linear Gaussian approximation with fixed observation uncertainties; not a profile or posterior interval", alternatives, residuals, hash);
    }

    private static double Predict(CalibrationProblem problem, double[] x, CalibrationObservation o)
    {
        double y = 0;
        for (int i = 0; i < problem.Parameters.Count; i++)
        {
            double feature = o.Features.TryGetValue(problem.Parameters[i].Name, out double f) ? f : 0;
            y += (problem.ModelKind == "quadratic-feature" ? x[i] * x[i] : x[i]) * feature;
        }
        return y;
    }

    private static double Objective(CalibrationProblem problem, double[] x)
    {
        double sum = 0;
        foreach (var o in problem.Observations) { double r = (Predict(problem, x, o) - o.Measured) / o.StandardUncertainty; sum += r * r; }
        foreach (int i in Enumerable.Range(0, x.Length))
        {
            var p = problem.Parameters[i];
            if (p.MeasuredValue is double m && p.MeasuredStandardUncertainty is double s)
            { double r = (x[i] - m) / s; sum += r * r; }
        }
        return sum;
    }

    private static double[,] Jacobian(CalibrationProblem problem, double[] x)
    {
        var free = problem.Parameters.Select((p, i) => (p, i)).Where(v => !v.p.IsFixed).ToArray();
        var j = new double[problem.Observations.Count + problem.Parameters.Count, free.Length];
        for (int k = 0; k < free.Length; k++)
        {
            var (p, i) = free[k]; double h = Math.Max((p.Upper - p.Lower) * 1e-5, 1e-8 * Math.Max(1, Math.Abs(x[i])));
            var xp = (double[])x.Clone(); var xm = (double[])x.Clone(); xp[i] = Math.Min(p.Upper, x[i] + h); xm[i] = Math.Max(p.Lower, x[i] - h);
            for (int r = 0; r < problem.Observations.Count; r++)
            {
                var o = problem.Observations[r];
                j[r, k] = (Predict(problem, xp, o) - Predict(problem, xm, o)) / (xp[i] - xm[i]) / o.StandardUncertainty;
            }
            if (p.MeasuredValue is double && p.MeasuredStandardUncertainty is double s) j[problem.Observations.Count + i, k] = 1 / s;
        }
        return j;
    }

    private static (List<double> Singular, double[,]? Covariance) Information(double[,] j)
    {
        int n = j.GetLength(1); if (n == 0) return ([], new double[0, 0]);
        var a = new double[n, n];
        for (int r = 0; r < j.GetLength(0); r++) for (int u = 0; u < n; u++) for (int v = 0; v < n; v++) a[u, v] += j[r, u] * j[r, v];
        var (eigen, vectors) = SymmetricEigen(a);
        var vals = eigen.Select(v => Math.Sqrt(Math.Max(0, v))).OrderByDescending(v => v).ToArray();
        double max = vals.Length == 0 ? 0 : vals[0];
        var relative = vals.Select(v => max > 0 ? v / max : 0).ToList();
        if (max == 0 || vals.Any(v => v <= max * 1e-12)) return (relative, null);
        var inv = new double[n, n];
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) for (int jx = 0; jx < n; jx++) inv[i, jx] += vectors[i, k] * vectors[jx, k] / eigen[k];
        return (relative, inv);
    }

    private static (double[] Values, double[,] Vectors) SymmetricEigen(double[,] source)
    {
        int n = source.GetLength(0); var a = (double[,])source.Clone(); var v = new double[n, n];
        for (int i = 0; i < n; i++) v[i, i] = 1;
        for (int iter = 0; iter < 100 * n * n; iter++)
        {
            int p = 0, q = 0; double largest = 0;
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) if (Math.Abs(a[i, j]) > largest) { largest = Math.Abs(a[i, j]); p = i; q = j; }
            if (largest < 1e-14 * Math.Max(1, Enumerable.Range(0, n).Max(i => Math.Abs(a[i, i])))) break;
            double phi = .5 * Math.Atan2(2 * a[p, q], a[q, q] - a[p, p]); double c = Math.Cos(phi), s = Math.Sin(phi);
            for (int k = 0; k < n; k++) { double apk = a[p, k], aqk = a[q, k]; a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk; }
            for (int k = 0; k < n; k++) { double akp = a[k, p], akq = a[k, q]; a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq; }
            for (int k = 0; k < n; k++) { double vkp = v[k, p], vkq = v[k, q]; v[k, p] = c * vkp - s * vkq; v[k, q] = s * vkp + c * vkq; }
        }
        return (Enumerable.Range(0, n).Select(i => a[i, i]).ToArray(), v);
    }

    public static void SaveResult(string path, CalibrationResult result) =>
        File.WriteAllText(path, JsonSerializer.Serialize(result, new JsonSerializerOptions
        { WriteIndented = true, Converters = { new JsonStringEnumConverter() } }));
}
