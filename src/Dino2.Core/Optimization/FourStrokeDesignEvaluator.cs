using System.Diagnostics;
using Dino2.Core.FourStroke;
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
/// y el simulador existente.
/// </summary>
public sealed class FourStrokeDesignEvaluator : IDesignEvaluator
{
    private readonly DesignCampaign campaign;
    private readonly IReadOnlyList<StudyPoint>? baseline;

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

    public DesignEvaluation Evaluate(DesignCandidate candidate, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var clock = Stopwatch.StartNew();
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var configuration = campaign.Base;
            for (int i = 0; i < campaign.Parameters.Count; i++)
                configuration = campaign.Parameters[i].Write(configuration, candidate.Values[i]);
            configuration.Validate(false);
            var result = EngineSimulation.Run(configuration, cancellation);
            var failure = result.Failures.FirstOrDefault();
            var status = failure?.Kind switch
            {
                null => StudyStatus.Completed,
                FourStrokeFailureKind.OutsideDomain => StudyStatus.Inadmissible,
                FourStrokeFailureKind.NonConverged => StudyStatus.NonConverged,
                _ => StudyStatus.NumericalFailure
            };
            var points = Array.AsReadOnly(result.Points.Select(StudyPoint.From).ToArray());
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
        var scores = campaign.Objectives
            .Select(o => status == StudyStatus.Completed ? o.Evaluate(points, baseline).Score : null)
            .ToArray();
        var feasibility = status == StudyStatus.Completed
            ? DesignConstraintSet.Evaluate(campaign.Constraints, points)
            : new DesignFeasibility(false, Array.Empty<DesignViolation>());
        return new DesignEvaluation(id, status, points, Array.AsReadOnly(scores), feasibility, error, milliseconds);
    }

    private static DesignEvaluation Failed(int id, StudyStatus status, string message, Stopwatch clock) =>
        new(id, status, Array.Empty<StudyPoint>(), Array.Empty<double?>(),
            new DesignFeasibility(false, Array.Empty<DesignViolation>()), message, clock.Elapsed.TotalMilliseconds);
}