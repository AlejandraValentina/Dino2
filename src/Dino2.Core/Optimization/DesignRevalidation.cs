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
                Scale = l.Scale, CandidateScore = l.CandidateScore, ReferenceScore = l.ReferenceScore,
                Advantage = l.Advantage, Error = l.Error
            }).ToList()
        }).ToList()
    };

    /// <summary>
    /// Reconstruye desde el registro persistido: las curvas vienen vacías (no se persisten; son
    /// reproducibles desde candidato + campaña + escala ×1), mismo criterio que la reconstrucción
    /// del checkpoint de búsqueda (OPT-02).
    /// </summary>
    public static DesignRevalidation Reconstruct(DesignRevalidationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(record.CandidateId, record.ReferenceId,
            Array.AsReadOnly(record.Objectives.Select(o => new DesignObjectiveRevalidation(o.Objective,
                o.Verdict, o.Band, Array.AsReadOnly(o.Levels.Select(l => new DesignRevalidationLevel(
                    l.Scale, l.CandidateScore, l.ReferenceScore, l.Advantage, l.Error)).ToArray())).ToArray()).ToArray()),
            Array.Empty<StudyPoint>(), Array.Empty<StudyPoint>(), record.Milliseconds);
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