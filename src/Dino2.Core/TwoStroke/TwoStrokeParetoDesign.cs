using Dino2.Core.Studies;

namespace Dino2.Core.TwoStroke;

/// <summary>Objectives available to the deterministic 2T gas-exchange design grid.</summary>
public enum TwoStrokeDesignObjectiveKind
{
    PeakPower, PeakTorque, MeanPower, MeanTorque, TrappingEfficiency, ScavengingEfficiency,
    FreshShortCircuitMass, UsefulBandwidth, MinimumBsfc, MaximumPressure
}

public sealed record TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind Kind, RpmBand? Band = null,
    double UsefulPowerFraction = .8)
{
    public bool Minimizes => Kind is TwoStrokeDesignObjectiveKind.FreshShortCircuitMass or
        TwoStrokeDesignObjectiveKind.MinimumBsfc or TwoStrokeDesignObjectiveKind.MaximumPressure;
    public string Unit => Kind switch
    {
        TwoStrokeDesignObjectiveKind.PeakPower or TwoStrokeDesignObjectiveKind.MeanPower => "W",
        TwoStrokeDesignObjectiveKind.PeakTorque or TwoStrokeDesignObjectiveKind.MeanTorque => "N·m",
        TwoStrokeDesignObjectiveKind.FreshShortCircuitMass => "kg/cycle",
        TwoStrokeDesignObjectiveKind.MinimumBsfc => "g/kWh",
        TwoStrokeDesignObjectiveKind.MaximumPressure => "Pa",
        TwoStrokeDesignObjectiveKind.UsefulBandwidth => "RPM",
        _ => "1"
    };
}

public enum TwoStrokeDesignConstraintKind { MaximumPeakPressurePa, MinimumTrappingEfficiency, MaximumFreshShortCircuitKg }
public sealed record TwoStrokeDesignConstraint(TwoStrokeDesignConstraintKind Kind, double Limit);
public sealed record TwoStrokeDesignSensitivity(TwoStrokeParameter Parameter, double Step,
    int Neighbors, IReadOnlyList<double?> ScoreChangePerStep);
public sealed record TwoStrokeDesignCheckpoint(TwoStrokeStudyRun Study, string Fingerprint);

public sealed record TwoStrokeParetoCandidate(int Id, IReadOnlyList<double> ParameterValues,
    IReadOnlyList<double?> Scores, bool Eligible, string? Exclusion);
public sealed record TwoStrokeParetoDesignRun(TwoStrokeStudyRun Study,
    IReadOnlyList<TwoStrokeDesignObjective> Objectives,
    IReadOnlyList<TwoStrokeParetoCandidate> Candidates, IReadOnlyList<int> ParetoFront,
    bool Cancelled, double Milliseconds);

/// <summary>
/// Exhaustive multiobjective ranking over the existing physically validated 2T study grid.
/// Every candidate is solved once; this is a grid search (up to the study's existing 96-point
/// limit), not a continuous/adaptive optimizer or an experimental prediction.
/// </summary>
public static class TwoStrokeParetoDesign
{
    /// <summary>Finite-difference sensitivity to already evaluated adjacent grid points.</summary>
    public static IReadOnlyList<TwoStrokeDesignSensitivity> Sensitivity(TwoStrokeParetoDesignRun run, int candidateId)
    {
        ArgumentNullException.ThrowIfNull(run);
        var target = run.Candidates.SingleOrDefault(candidate => candidate.Id == candidateId && candidate.Eligible)
            ?? throw new ArgumentException("La sensibilidad requiere un candidato elegible.", nameof(candidateId));
        var axes = run.Study.Definition.Axes;
        var results = new List<TwoStrokeDesignSensitivity>(axes.Count);
        for (int axis = 0; axis < axes.Count; axis++)
        {
            var neighbors = run.Candidates.Where(candidate => candidate.Eligible && candidate.Id != candidateId &&
                candidate.ParameterValues.Count == target.ParameterValues.Count &&
                Enumerable.Range(0, axes.Count).Where(index => index != axis)
                    .All(index => candidate.ParameterValues[index] == target.ParameterValues[index]) &&
                candidate.ParameterValues[axis] != target.ParameterValues[axis]).ToArray();
            var changes = new double?[run.Objectives.Count];
            for (int objective = 0; objective < changes.Length; objective++)
            {
                var slopes = neighbors.Where(neighbor => neighbor.Scores[objective].HasValue && target.Scores[objective].HasValue)
                    .Select(neighbor => (neighbor.Scores[objective]!.Value - target.Scores[objective]!.Value) * axes[axis].Step /
                        (neighbor.ParameterValues[axis] - target.ParameterValues[axis])).ToArray();
                if (slopes.Length > 0) changes[objective] = slopes.Average();
            }
            results.Add(new(axes[axis].Parameter, axes[axis].Step, neighbors.Length, Array.AsReadOnly(changes)));
        }
        return Array.AsReadOnly(results.ToArray());
    }

    public static string Fingerprint(TwoStrokeConfiguration basis, IReadOnlyList<TwoStrokeAxis> axes,
        IReadOnlyList<TwoStrokeDesignObjective> objectives, IReadOnlyList<TwoStrokeDesignConstraint>? constraints = null)
    {
        var payload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { basis, axes, objectives, constraints = constraints ?? [] });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
    }

    public static TwoStrokeParetoDesignRun Run(TwoStrokeConfiguration basis, IReadOnlyList<TwoStrokeAxis> axes,
        IReadOnlyList<TwoStrokeDesignObjective> objectives, int workers = 1, CancellationToken cancellation = default,
        IProgress<TwoStrokeStudyProgress>? progress = null, IReadOnlyList<TwoStrokeDesignConstraint>? constraints = null,
        TwoStrokeStudyRun? resume = null, Action<TwoStrokeStudyRun>? checkpoint = null)
    {
        ArgumentNullException.ThrowIfNull(basis);
        if (objectives is null || objectives.Count is < 2 or > 6 || objectives.Any(o => o is null) ||
            objectives.Distinct().Count() != objectives.Count)
            throw new ArgumentException("El frente requiere entre dos y seis objetivos distintos.", nameof(objectives));
        var rpm = basis.SpeedValues().ToArray();
        foreach (var objective in objectives)
        {
            if (!Enum.IsDefined(objective.Kind)) throw new ArgumentException("Objetivo 2T desconocido.", nameof(objectives));
            if (!double.IsFinite(objective.UsefulPowerFraction) || objective.UsefulPowerFraction is < 0 or > 1 ||
                (objective.Kind == TwoStrokeDesignObjectiveKind.UsefulBandwidth && objective.Band is null))
                throw new ArgumentException("La banda útil requiere banda RPM y una fracción de potencia entre 0 y 1.", nameof(objectives));
            if (objective.Band is { } band && (band.Start > band.End || !rpm.Contains(band.Start) || !rpm.Contains(band.End)))
                throw new ArgumentException("Los extremos de cada banda deben coincidir con RPM del proyecto.", nameof(objectives));
        }
        constraints ??= [];
        if (constraints.Any(c => c is null || !Enum.IsDefined(c.Kind) || !double.IsFinite(c.Limit) || c.Limit < 0 ||
            c.Kind == TwoStrokeDesignConstraintKind.MinimumTrappingEfficiency && c.Limit > 1) ||
            constraints.Select(c => c.Kind).Distinct().Count() != constraints.Count)
            throw new ArgumentException("Restricciones 2T inválidas: límites finitos, no negativos y tipos únicos.", nameof(constraints));

        // Study owns physical validation, parameter application, geometry-aware mesh spacing,
        // cancellation, parallelism and one solver run per unique candidate configuration.
        var study = TwoStrokeStudy.Create(new(basis, axes, new StudyObjective(ObjectiveKind.PeakPower)));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var run = study.Run(workers, cancellation, progress, resume, checkpoint);
        // Per-candidate snapshots are resumable while work is in flight. Persist the terminal
        // state too, so a completed campaign is not reopened as cancelled.
        checkpoint?.Invoke(run);
        var curves = run.Evaluations.ToDictionary(row => row.Id, row => row.Sweep?.Runs
            .Where(r => r.Point is not null).Select(r => r.Point!).OrderBy(p => p.Rpm).ToArray() ?? []);
        var candidates = new List<TwoStrokeParetoCandidate>(run.Evaluations.Count);
        foreach (var row in run.Evaluations)
        {
            bool eligible = row.Status == StudyStatus.Completed && row.Sweep?.Complete == true &&
                curves[row.Id].Length == rpm.Length;
            var scores = new double?[objectives.Count];
            string? exclusion = eligible ? null : row.Error ?? row.Status.ToString();
            if (eligible)
            {
                for (int j = 0; j < objectives.Count; j++)
                {
                    scores[j] = Score(objectives[j], curves[row.Id]);
                    if (scores[j] is not double value || !double.IsFinite(value))
                    {
                        eligible = false;
                        exclusion ??= $"Objetivo {objectives[j].Kind} sin valor finito";
                    }
                }
                foreach (var constraint in constraints)
                {
                    var observed = ConstraintValue(constraint.Kind, curves[row.Id]);
                    bool satisfied = observed is double actual && constraint.Kind == TwoStrokeDesignConstraintKind.MinimumTrappingEfficiency
                        ? actual >= constraint.Limit : observed is double value && value <= constraint.Limit;
                    if (!satisfied)
                    {
                        eligible = false;
                        exclusion ??= $"Restricción {constraint.Kind}: observado {observed?.ToString("G6", System.Globalization.CultureInfo.InvariantCulture) ?? "no disponible"}, límite {constraint.Limit:G6}";
                    }
                }
            }
            candidates.Add(new(row.Id, study.Variants[row.Id].Values, Array.AsReadOnly(scores), eligible, exclusion));
        }

        var front = candidates.Where(c => c.Eligible).Where(candidate => !candidates.Any(other =>
            other.Eligible && other.Id != candidate.Id && Dominates(other.Scores, candidate.Scores, objectives)))
            .Select(c => c.Id).Order().ToArray();
        clock.Stop();
        return new(run, Array.AsReadOnly(objectives.ToArray()), Array.AsReadOnly(candidates.ToArray()),
            Array.AsReadOnly(front), run.Cancelled, clock.Elapsed.TotalMilliseconds);
    }

    private static double? Score(TwoStrokeDesignObjective objective, IReadOnlyList<TwoStrokePoint> all)
    {
        var points = all.Where(p => objective.Band is null ||
            p.Rpm >= objective.Band.Start && p.Rpm <= objective.Band.End).ToArray();
        if (points.Length == 0) return null;
        return objective.Kind switch
        {
            TwoStrokeDesignObjectiveKind.PeakPower => points.Max(p => p.ShaftPowerW),
            TwoStrokeDesignObjectiveKind.PeakTorque => points.Max(p => p.ShaftTorqueNm),
            TwoStrokeDesignObjectiveKind.MeanPower => Average(points, p => p.ShaftPowerW),
            TwoStrokeDesignObjectiveKind.MeanTorque => Average(points, p => p.ShaftTorqueNm),
            TwoStrokeDesignObjectiveKind.TrappingEfficiency => AverageNullable(points, p => p.TrappingEfficiency),
            TwoStrokeDesignObjectiveKind.ScavengingEfficiency => Average(points, p => p.ScavengingEfficiency),
            TwoStrokeDesignObjectiveKind.FreshShortCircuitMass => Average(points, p => p.NetFreshExhaustKg),
            TwoStrokeDesignObjectiveKind.MinimumBsfc => points.Where(p => p.BsfcGPerKwh is > 0).Select(p => p.BsfcGPerKwh!.Value).DefaultIfEmpty(double.NaN).Min(),
            TwoStrokeDesignObjectiveKind.MaximumPressure => points.Max(p => p.PeakPressurePa),
            TwoStrokeDesignObjectiveKind.UsefulBandwidth => Bandwidth(objective, points),
            _ => null
        };
    }

    private static double Bandwidth(TwoStrokeDesignObjective objective, TwoStrokePoint[] points)
    {
        double threshold = points.Max(p => p.ShaftPowerW) * objective.UsefulPowerFraction;
        var useful = points.Where(p => p.ShaftPowerW >= threshold).ToArray();
        return useful.Length < 2 ? 0 : useful[^1].Rpm - useful[0].Rpm;
    }

    private static double? ConstraintValue(TwoStrokeDesignConstraintKind kind, TwoStrokePoint[] points) => kind switch
    {
        TwoStrokeDesignConstraintKind.MaximumPeakPressurePa => points.Max(p => p.PeakPressurePa),
        TwoStrokeDesignConstraintKind.MinimumTrappingEfficiency => AverageNullable(points, p => p.TrappingEfficiency),
        TwoStrokeDesignConstraintKind.MaximumFreshShortCircuitKg => Average(points, p => p.NetFreshExhaustKg),
        _ => null
    };

    private static double Average(TwoStrokePoint[] points, Func<TwoStrokePoint, double> read)
    {
        if (points.Length == 1) return read(points[0]);
        double area = 0;
        for (int i = 1; i < points.Length; i++)
            area += (read(points[i - 1]) + read(points[i])) * .5 * (points[i].Rpm - points[i - 1].Rpm);
        return area / (points[^1].Rpm - points[0].Rpm);
    }

    private static double? AverageNullable(TwoStrokePoint[] points, Func<TwoStrokePoint, double?> read)
    {
        var values = points.Select(read).ToArray();
        return values.Any(v => !v.HasValue) ? null : Average(points, p => read(p)!.Value);
    }

    private static bool Dominates(IReadOnlyList<double?> a, IReadOnlyList<double?> b,
        IReadOnlyList<TwoStrokeDesignObjective> objectives)
    {
        bool strict = false;
        for (int i = 0; i < objectives.Count; i++)
        {
            double av = objectives[i].Minimizes ? -a[i]!.Value : a[i]!.Value;
            double bv = objectives[i].Minimizes ? -b[i]!.Value : b[i]!.Value;
            if (av < bv) return false;
            if (av > bv) strict = true;
        }
        return strict;
    }
}
