using System.Diagnostics;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Optimization;

/// <summary>
/// Evaluador 4T de diseño: reconstruye la configuración desde los valores del candidato, valida el
/// dominio, ejecuta <see cref="EngineSimulation.Run"/> y mapea fallos con el mismo criterio que
/// <see cref="StudyRunner"/> (OutsideDomain → Inadmissible, NonConverged → NonConverged, resto →
/// NumericalFailure; excepciones de dominio → Inadmissible). Evalúa los objetivos de la campaña
/// sobre el contrato común <see cref="StudyPoint"/> y las restricciones con
/// <see cref="DesignConstraintSet"/>. No duplica fórmulas: reutiliza <see cref="StudyObjective"/>
/// y el simulador existente. Con <see cref="IScaledDesignEvaluator"/> expone la misma evaluación a
/// precisión de malla ×scale (OPT-04), reutilizando el criterio exacto de refinamiento de
/// <see cref="StudyVerification"/>.
/// </summary>
public sealed class FourStrokeDesignEvaluator : IDesignEvaluator, IScaledDesignEvaluator, IDesignBaselineProvider
{
    private readonly DesignCampaign campaign;
    private IReadOnlyList<StudyPoint>? baseline;
    private readonly Dictionary<int, IReadOnlyList<StudyPoint>?> refinedBaselines = new();

    public bool HasRequiredBaseline => campaign.Objectives.All(objective =>
        !objective.RequiresReference || baseline is { Count: > 0 });

    public IReadOnlyList<StudyPoint>? Baseline => baseline;

    public void SetBaseline(IReadOnlyList<StudyPoint> convergedBaseline)
    {
        ArgumentNullException.ThrowIfNull(convergedBaseline);
        if (convergedBaseline.Count == 0)
            throw new ArgumentException("La curva base convergida no puede estar vacía.", nameof(convergedBaseline));
        baseline = Array.AsReadOnly(convergedBaseline.ToArray());
        refinedBaselines.Clear();
    }

    public IReadOnlyList<StudyPoint>? BaselineAtScale(int scale, CancellationToken cancellation)
    {
        if (scale == 1) return baseline;
        if (refinedBaselines.TryGetValue(scale, out var cached)) return cached;
        cancellation.ThrowIfCancellationRequested();
        try
        {
            var configuration = StudyVerification.Refine(campaign.Base, scale);
            var result = EngineSimulation.Run(configuration, cancellation);
            IReadOnlyList<StudyPoint>? points = result.Complete
                ? Array.AsReadOnly(result.Points.Select(StudyPoint.From).ToArray()) : null;
            refinedBaselines.Add(scale, points);
            return points;
        }
        catch (ArgumentException) { refinedBaselines.Add(scale, null); return null; }
    }

    /// <summary>
    /// <paramref name="baseline"/> es la curva convergida de referencia para objetivos que la
    /// requieren (HighTorqueLimitedLowLoss); null deja ese objetivo sin puntuación (exclusión
    /// explícita, nunca potencia ficticia).
    /// </summary>
    public FourStrokeDesignEvaluator(DesignCampaign campaign, IReadOnlyList<StudyPoint>? baseline = null)
    {
        this.campaign = campaign ?? throw new ArgumentNullException(nameof(campaign));
        this.baseline = baseline;
    }

    /// <summary>Evaluación en la malla base (×1): idéntica a <see cref="EvaluateAtScale"/> con escala 1.</summary>
    public DesignEvaluation Evaluate(DesignCandidate candidate, CancellationToken cancellation) =>
        EvaluateAtScale(candidate, 1, cancellation);

    /// <summary>
    /// Evalúa el candidato con la malla ×scale (OPT-04): scale = 1 es la malla base; scale &gt; 1
    /// refinada con el criterio exacto de <see cref="StudyVerification.Refine"/> (paso angular y
    /// tolerancias divididos por scale², celdas de conducto por scale). Un refinamiento que excede
    /// los límites del solver (paso &lt; 0.025°, conductos &gt; 256 celdas) se mapea con el criterio
    /// del evaluador (ArgumentException → Inadmissible con motivo), de modo que la revalidación lo
    /// reporta como no revalidable en vez de lanzar.
    /// </summary>
    public DesignEvaluation EvaluateAtScale(DesignCandidate candidate, int scale, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (scale < 1) throw new ArgumentOutOfRangeException(nameof(scale), "La escala de malla debe ser ≥ 1.");
        var clock = Stopwatch.StartNew();
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var configuration = campaign.Base;
            for (int i = 0; i < campaign.Parameters.Count; i++)
                configuration = campaign.Parameters[i].Write(configuration, candidate.Values[i]);
            configuration.Validate(false);
            if (scale > 1) configuration = StudyVerification.Refine(configuration, scale);
            var result = EngineSimulation.Run(configuration, cancellation);
            var failure = result.Failures.FirstOrDefault();
            var status = failure?.Kind switch
            {
                null => StudyStatus.Completed,
                FourStrokeFailureKind.OutsideDomain => StudyStatus.Inadmissible,
                FourStrokeFailureKind.NonConverged => StudyStatus.NonConverged,
                _ => StudyStatus.NumericalFailure
            };
            var points = Array.AsReadOnly(result.Points.Select(point => WithValveDynamics(point, configuration)).ToArray());
            return Build(candidate.Id, status, points,
                failure is null ? null : $"{failure.Rpm} RPM · {failure.Message}", clock.Elapsed.TotalMilliseconds);
        }
        catch (CycleConvergenceException ex) { return Failed(candidate.Id, StudyStatus.NonConverged, ex.Message, clock); }
        catch (ModelDomainException ex) { return Failed(candidate.Id, StudyStatus.Inadmissible, ex.Message, clock); }
        catch (ArgumentException ex) { return Failed(candidate.Id, StudyStatus.Inadmissible, ex.Message, clock); }
        catch (ArithmeticException ex) { return Failed(candidate.Id, StudyStatus.NumericalFailure, ex.Message, clock); }
    }

    private DesignEvaluation Build(int id, StudyStatus status, IReadOnlyList<StudyPoint> points, string? error, double milliseconds)
    {
        var objectiveValues = status == StudyStatus.Completed
            ? campaign.Objectives.Select(o => o.Evaluate(points, baseline)).ToArray()
            : Array.Empty<ObjectiveValue>();
        var scores = objectiveValues.Select(value => value.Score).ToArray();
        var exclusions = objectiveValues.Where(value => !value.Eligible).Select(value => value.Exclusion ?? "Objetivo sin puntuación finita").ToArray();
        var objectiveFeasible = objectiveValues.All(value => value.LowMarginNm is not double margin || margin >= 0);
        var feasibility = status == StudyStatus.Completed && objectiveFeasible
            ? DesignConstraintSet.Evaluate(campaign.Constraints, points)
            : new DesignFeasibility(false, Array.Empty<DesignViolation>());
        string? combinedError = error ?? (exclusions.Length == 0 ? null : string.Join("; ", exclusions));
        return new DesignEvaluation(id, status, points, Array.AsReadOnly(scores), feasibility, combinedError, milliseconds);
    }

    private static DesignEvaluation Failed(int id, StudyStatus status, string message, Stopwatch clock) =>
        new(id, status, Array.Empty<StudyPoint>(), Array.Empty<double?>(),
            new DesignFeasibility(false, Array.Empty<DesignViolation>()), message, clock.Elapsed.TotalMilliseconds);

    private static StudyPoint WithValveDynamics(FourStrokePoint point, FourStrokeConfiguration configuration)
    {
        var intake = Estimate(configuration.IntakeValve.CamDesign, configuration.IntakeValveSpring, point.Rpm);
        var exhaust = Estimate(configuration.ExhaustValve.CamDesign, configuration.ExhaustValveSpring, point.Rpm);
        if (intake is null || exhaust is null) return StudyPoint.From(point);
        var p = StudyPoint.From(point);
        return p with
        {
            MaximumValveContactLoadN = Math.Max(intake.Value.MaximumAbsoluteContactLoadN, exhaust.Value.MaximumAbsoluteContactLoadN),
            MinimumValveContactForceN = Math.Min(intake.Value.MinimumContactForceN, exhaust.Value.MinimumContactForceN),
            MinimumSpringBlockMarginM = Math.Min(intake.Value.MinimumBlockMarginM, exhaust.Value.MinimumBlockMarginM)
        };
    }

    private static (double MaximumAbsoluteContactLoadN, double MinimumContactForceN, double MinimumBlockMarginM)?
        Estimate(CamLobeDesign? cam, ValveSpringDesign? spring, int rpm)
    {
        if (cam is null || spring is null) return null;
        var analysis = ValveSpringModel.Evaluate(cam, spring, rpm);
        double maximumAbsoluteLoad = analysis.Samples.Max(sample => Math.Abs(sample.RequiredCamContactForceN));
        return (maximumAbsoluteLoad, analysis.MinimumContactForceN, analysis.MinimumBlockMarginM);
    }
}
