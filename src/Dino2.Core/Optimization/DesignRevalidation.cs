using System.Diagnostics;
using Dino2.Core.Studies;

namespace Dino2.Core.Optimization;

/// <summary>
/// Evaluador de diseño con precisión de malla escalable (OPT-04): ejecuta el simulador con la malla
/// base (scale = 1) o refinada ×scale usando el criterio exacto de refinamiento de
/// <see cref="StudyVerification"/>. El coordinador de revalidación no depende de un simulador
/// concreto: las pruebas deterministas usan dobles que implementan este contrato.
/// </summary>
public interface IScaledDesignEvaluator
{
    DesignEvaluation EvaluateAtScale(DesignCandidate candidate, int scale, CancellationToken cancellation);
}

public interface IDesignBaselineProvider
{
    IReadOnlyList<StudyPoint>? Baseline { get; }
    IReadOnlyList<StudyPoint>? BaselineAtScale(int scale, CancellationToken cancellation);
}

/// <summary>
/// Nivel de revalidación (OPT-04): puntuaciones de objetivo del candidato y la referencia en la
/// escala ×Scale con la precisión del solver, ventaja de preferencia (candidato − referencia) y
/// motivo de invalidez. Las puntuaciones y la ventaja son null cuando el nivel no es revalidable
/// (lado no elegible o puntuación ausente/no finita): nunca se fabrica potencia.
/// </summary>
public sealed record DesignRevalidationLevel(int Scale, double? CandidateScore, double? ReferenceScore,
    double? Advantage, string? Error);

/// <summary>
/// Revalidación de un objetivo (OPT-04): veredicto A/B con la banda empírica de resolución
/// numérica de <see cref="StudyVerification.Classify"/> (tres escalas ×1/×2/×4), o Unavailable
/// cuando algún nivel no es revalidable (mismo criterio que <see cref="StudyVerification.Compare"/>).
/// El veredicto compara la preferencia del objetivo: Superior/Inferior/Indistinguishable/
/// DiscretizationSensitive.
/// </summary>
public sealed record DesignObjectiveRevalidation(StudyObjective Objective, StudyVerdict Verdict,
    double? Band, IReadOnlyList<DesignRevalidationLevel> Levels);

/// <summary>
/// Resultado de revalidar un candidato contra una referencia con la precisión del solver (OPT-04):
/// reejecuta el simulador real en ×1/×2/×4 — no reutiliza las puntuaciones de la campaña (predicción
/// de la malla base) — y clasifica cada objetivo con el criterio exacto de
/// <see cref="StudyVerification.Classify"/> (banda empírica de resolución). CandidateCurve/
/// ReferenceCurve son las curvas ×1 de esta revalidación (evidencia acotada); las curvas ×2/×4 no se
/// conservan (solo decisiones). Revalidar no valida experimentalmente: son potencias del modelo
/// simulado, no de banco (misión, objetivo 4).
/// </summary>
public sealed record DesignRevalidation(int CandidateId, int ReferenceId,
    IReadOnlyList<DesignObjectiveRevalidation> Objectives,
    IReadOnlyList<StudyPoint> CandidateCurve, IReadOnlyList<StudyPoint> ReferenceCurve,
    double Milliseconds)
{
    /// <summary>Registro persistible (decisiones, no curvas): mismo patrón que DesignSearchState.</summary>
    public DesignRevalidationRecord ToRecord() => new()
    {
        CandidateId = CandidateId,
        ReferenceId = ReferenceId,
        Milliseconds = Milliseconds,
        Objectives = Objectives.Select(o => new DesignObjectiveRevalidationRecord
        {
            Objective = o.Objective,
            Verdict = o.Verdict,
            Band = o.Band,
            Levels = o.Levels.Select(l => new DesignRevalidationLevelRecord
            {
                Scale = l.Scale, CandidateScore = Finite(l.CandidateScore), ReferenceScore = Finite(l.ReferenceScore),
                Advantage = Finite(l.Advantage), Error = l.Error
            }).ToList()
        }).ToList()
    };

    /// <summary>Normaliza puntuaciones no finitas a ausencia al persistir (mismo criterio que
    /// <see cref="DesignResultRecord.Scores"/>): el veredicto JSON predeterminado rechaza NaN/Inf.</summary>
    private static double? Finite(double? value) => value is double v && double.IsFinite(v) ? v : null;

    /// <summary>
    /// Reconstruye desde el registro persistido: las curvas vienen vacías (no se persisten; son
    /// reproducibles desde candidato + campaña + escala ×1), mismo criterio que la reconstrucción
    /// del checkpoint de búsqueda (OPT-02).
    /// </summary>
    public static DesignRevalidation Reconstruct(DesignRevalidationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var objectives = record.Objectives.Select(o => new DesignObjectiveRevalidation(o.Objective, o.Verdict, o.Band,
            Array.AsReadOnly(o.Levels.Select(l => new DesignRevalidationLevel(
                l.Scale, l.CandidateScore, l.ReferenceScore, l.Advantage, l.Error)).ToArray()))).ToArray();
        return new DesignRevalidation(record.CandidateId, record.ReferenceId,
            Array.AsReadOnly(objectives), Array.Empty<StudyPoint>(), Array.Empty<StudyPoint>(), record.Milliseconds);
    }
}

/// <summary>
/// Coordinador de revalidación (OPT-04): reejecuta el simulador (vía <see cref="IScaledDesignEvaluator"/>)
/// para el candidato y la referencia en ×1/×2/×4 — no reutiliza las puntuaciones de la campaña
/// (predicción de la malla base) — y clasifica cada objetivo con el criterio exacto de
/// <see cref="StudyVerification.Classify"/> (banda empírica de resolución). Un lado no completado o
/// sin puntuación finita produce un nivel no revalidable (veredicto Unavailable; nunca potencia
/// fabricada); un refinamiento por encima de los límites del solver se reporta con motivo en el
/// nivel (mismo criterio que <see cref="StudyVerification.Compare"/>). CandidateCurve/ReferenceCurve
/// son las curvas ×1 de esta revalidación. Objetivos que requieren una curva base usan esa misma
/// referencia convergida en las tres escalas.
/// </summary>
public static class DesignRevalidator
{
    public static DesignRevalidation Run(DesignCampaign campaign, IScaledDesignEvaluator evaluator,
        DesignCandidate candidate, DesignCandidate reference, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(reference);
        if (candidate.Id == reference.Id)
            throw new ArgumentException("La revalidación necesita un candidato y una referencia distintos.");
        var clock = Stopwatch.StartNew();
        // StudyLevel (con márgenes) alimenta el criterio exacto de Classify; DesignRevalidationLevel
        // (decisiones, sin márgenes) es la forma expuesta y persistible del nivel.
        var levels = campaign.Objectives.Select(_ => new List<StudyLevel>(3)).ToArray();
        var designLevels = campaign.Objectives.Select(_ => new List<DesignRevalidationLevel>(3)).ToArray();
        IReadOnlyList<StudyPoint> candidateCurve = Array.Empty<StudyPoint>();
        IReadOnlyList<StudyPoint> referenceCurve = Array.Empty<StudyPoint>();
        foreach (int scale in new[] { 1, 2, 4 })
        {
            cancellation.ThrowIfCancellationRequested();
            var candidateEval = EvaluateOrError(candidate, scale);
            var referenceEval = EvaluateOrError(reference, scale);
            if (scale == 1) { candidateCurve = candidateEval.Points; referenceCurve = referenceEval.Points; }
            for (int i = 0; i < campaign.Objectives.Count; i++)
            {
                var objective = campaign.Objectives[i];
                if (candidateEval.Status != StudyStatus.Completed || referenceEval.Status != StudyStatus.Completed)
                {
                    // Nivel no revalidable con motivo (mismo criterio que Compare ante un lado inválido).
                    string reason = candidateEval.Status != StudyStatus.Completed
                        ? $"Candidato {candidateEval.Status}: {candidateEval.Error}"
                        : $"Referencia {referenceEval.Status}: {referenceEval.Error}";
                    levels[i].Add(new StudyLevel(scale, null, null, null, null, null, reason));
                    designLevels[i].Add(new DesignRevalidationLevel(scale, null, null, null, reason));
                    continue;
                }
                var baseline = objective.RequiresReference && evaluator is IDesignBaselineProvider provider
                    ? provider.BaselineAtScale(scale, cancellation)
                    : null;
                var a = objective.Evaluate(referenceEval.Points, baseline);
                var b = objective.Evaluate(candidateEval.Points, baseline);
                double? advantage = a.Score is double av && b.Score is double bv
                    ? objective.Preference(bv) - objective.Preference(av) : null;
                string? error = b.Exclusion ?? a.Exclusion;
                levels[i].Add(new StudyLevel(scale, b.Score, a.Score, advantage,
                    b.LowMarginNm, a.LowMarginNm, error));
                designLevels[i].Add(new DesignRevalidationLevel(scale, b.Score, a.Score, advantage, error));
            }
        }
        var objectives = campaign.Objectives.Select((o, i) =>
        {
            var (verdict, band) = StudyVerification.Classify(levels[i]);
            return new DesignObjectiveRevalidation(o, verdict, band, Array.AsReadOnly(designLevels[i].ToArray()));
        }).ToArray();
        return new DesignRevalidation(candidate.Id, reference.Id, Array.AsReadOnly(objectives),
            candidateCurve, referenceCurve, clock.Elapsed.TotalMilliseconds);

        DesignEvaluation EvaluateOrError(DesignCandidate c, int scale)
        {
            try { return evaluator.EvaluateAtScale(c, scale, cancellation); }
            catch (ArgumentException ex)
            {
                // Refinamiento por encima de los límites del solver o dominio inválido: nivel no
                // revalidable con motivo (OCE se propaga: la cancelación no es un fallo de revalidación).
                return new DesignEvaluation(c.Id, StudyStatus.Inadmissible, Array.Empty<StudyPoint>(),
                    Array.Empty<double?>(), new DesignFeasibility(false, Array.Empty<DesignViolation>()), ex.Message, 0);
            }
        }
    }
}

/// <summary>
/// Registro persistido de una revalidación (decisiones): veredictos, bandas y niveles por objetivo.
/// Las puntuaciones no finitas se normalizan a null al persistir (mismo criterio que
/// <see cref="DesignResultRecord"/>): el veredicto JSON predeterminado rechaza NaN/Inf.
/// </summary>
public sealed class DesignRevalidationRecord
{
    public int CandidateId { get; set; }
    public int ReferenceId { get; set; }
    public List<DesignObjectiveRevalidationRecord> Objectives { get; set; } = new();
    public double Milliseconds { get; set; }
}

public sealed class DesignObjectiveRevalidationRecord
{
    /// <summary>
    /// Se serializa/deserializa por el constructor de <see cref="StudyObjective"/> (Kind, Band,
    /// LowBand, AllowedLowLossNm); el valor por defecto solo cubre documentos sin la propiedad.
    /// </summary>
    public StudyObjective Objective { get; set; } = new(ObjectiveKind.PeakPower);
    public StudyVerdict Verdict { get; set; }
    public double? Band { get; set; }
    public List<DesignRevalidationLevelRecord> Levels { get; set; } = new();
}

public sealed class DesignRevalidationLevelRecord
{
    public int Scale { get; set; }
    public double? CandidateScore { get; set; }
    public double? ReferenceScore { get; set; }
    public double? Advantage { get; set; }
    public string? Error { get; set; }
}
