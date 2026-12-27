using Dino2.Core.Studies;

namespace Dino2.Core.TwoStroke;

/// <summary>Objectives available to the deterministic 2T gas-exchange design grid.</summary>
public enum TwoStrokeDesignObjectiveKind
{
    PeakPower, PeakTorque, MeanPower, MeanTorque, TrappingEfficiency, ScavengingEfficiency,
    FreshShortCircuitMass
}

public sealed record TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind Kind, RpmBand? Band = null)
{
    public bool Minimizes => Kind == TwoStrokeDesignObjectiveKind.FreshShortCircuitMass;
    public string Unit => Kind switch
    {
        TwoStrokeDesignObjectiveKind.PeakPower or TwoStrokeDesignObjectiveKind.MeanPower => "W",
        TwoStrokeDesignObjectiveKind.PeakTorque or TwoStrokeDesignObjectiveKind.MeanTorque => "N·m",
        TwoStrokeDesignObjectiveKind.FreshShortCircuitMass => "kg/cycle",
        _ => "1"
    };
}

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
    public static TwoStrokeParetoDesignRun Run(TwoStrokeConfiguration basis, IReadOnlyList<TwoStrokeAxis> axes,
        IReadOnlyList<TwoStrokeDesignObjective> objectives, int workers = 1, CancellationToken cancellation = default,
        IProgress<TwoStrokeStudyProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(basis);
        if (objectives is null || objectives.Count is < 2 or > 6 || objectives.Any(o => o is null) ||
            objectives.Distinct().Count() != objectives.Count)
            throw new ArgumentException("El frente requiere entre dos y seis objetivos distintos.", nameof(objectives));
        var rpm = basis.SpeedValues().ToArray();
        foreach (var objective in objectives)
        {
            if (!Enum.IsDefined(objective.Kind)) throw new ArgumentException("Objetivo 2T desconocido.", nameof(objectives));
            if (objective.Band is { } band && (band.Start > band.End || !rpm.Contains(band.Start) || !rpm.Contains(band.End)))
                throw new ArgumentException("Los extremos de cada banda deben coincidir con RPM del proyecto.", nameof(objectives));
        }

        // Study owns physical validation, parameter application, geometry-aware mesh spacing,
        // cancellation, parallelism and one solver run per unique candidate configuration.
        var study = TwoStrokeStudy.Create(new(basis, axes, new StudyObjective(ObjectiveKind.PeakPower)));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var run = study.Run(workers, cancellation, progress);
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
            _ => null
        };
    }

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
