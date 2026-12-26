using System.Diagnostics;
using Dino2.Core.Studies;

namespace Dino2.Core.Optimization;

/// <summary>
/// Candidato de una campaña de diseño: id entero (0 = línea base) y valores reales de los
/// parámetros editables, ya redondeados al paso de fabricación. Los valores son la moneda de
/// la campaña; el evaluador reconstruye la configuración a partir de ellos.
/// </summary>
public sealed record DesignCandidate
{
    public int Id { get; }
    public double[] Values { get; }

    public DesignCandidate(int id, double[] values)
    {
        if (id < 0) throw new ArgumentOutOfRangeException(nameof(id));
        if (values is null || values.Length < 1 || values.Any(v => !double.IsFinite(v)))
            throw new ArgumentException("El candidato requiere al menos un valor finito.");
        Id = id;
        Values = (double[])values.Clone();
    }

    /// <summary>Igualdad exacta de vectores: criterio de deduplicación documentado (casi-duplicados se reevalúan).</summary>
    public static bool Same(double[] a, double[] b) =>
        a.Length == b.Length && a.SequenceEqual(b);
}

/// <summary>
/// Evaluador de dominio: aplica los valores del candidato a la configuración, valida el dominio,
/// ejecuta el simulador y devuelve estado, puntuaciones por objetivo y veredicto de restricciones.
/// El coordinador (<see cref="DesignEngine"/>) no depende de un simulador concreto.
/// </summary>
public interface IDesignEvaluator
{
    DesignEvaluation Evaluate(DesignCandidate candidate, CancellationToken cancellation);
}

/// <summary>
/// Clasificación propia del optimizador (diseño OPT-01, corrección 3): distingue entrada
/// físicamente inadmissible, incumplimiento de restricción dura, ausencia de resultado numérico
/// válido, no convergencia y fallo numérico. No extiende <see cref="StudyStatus"/>.
/// </summary>
public enum DesignOutcome { Feasible, Infeasible, Inadmissible, NonConverged, NumericalFailure, NonFiniteObjective }

/// <summary>
/// Evaluación de un candidato: estado del solver (<see cref="StudyStatus"/>, sin valores nuevos),
/// puntuaciones por objetivo (null = sin resultado numérico válido), veredicto de restricciones
/// (<see cref="DesignFeasibility"/>, separado del estado del solver) y error.
/// </summary>
public sealed record DesignEvaluation(int CandidateId, StudyStatus Status, IReadOnlyList<StudyPoint> Points,
    IReadOnlyList<double?> Scores, DesignFeasibility Feasibility, string? Error, double Milliseconds)
{
    /// <summary>Clasificación que separa inadmisibles, violaciones de restricción, no convergencia, fallos numéricos y objetivos no finitos.</summary>
    public DesignOutcome Outcome => DesignEngine.Classify(this);

    /// <summary>Elegible para ranking y frente Pareto: convergido, factible y con todas las puntuaciones finitas.</summary>
    public bool Eligible => Status == StudyStatus.Completed && Feasibility.Feasible &&
        Scores.Count > 0 && Scores.All(s => s.HasValue && double.IsFinite(s.Value));
}

public sealed record DesignProgress(DesignEvaluation Evaluation, int Evaluated, int Budget);

/// <summary>
/// Resultado terminal de una ejecución (o de un segmento reanudado desde checkpoint): estado
/// persistido, evaluaciones (con curvas las nuevas; sin curvas las recargadas del checkpoint),
/// frente Pareto, cancelación y agotamiento de presupuesto.
/// </summary>
public sealed record DesignRun(DesignSearchState State, IReadOnlyList<DesignEvaluation> Evaluations,
    IReadOnlyList<int> ParetoFront, bool Cancelled, bool BudgetExhausted, double Milliseconds);

/// <summary>
/// Resultado de la revalidación del mejor candidato (OPT-05): la revalidación completa (con curvas
/// ×1 de esta revalidación) cuando se ejecutó, o el motivo explícito del salto. El registro
/// persistible queda en <see cref="DesignSearchState.Revalidation"/>. Revalidar no valida
/// experimentalmente: son potencias del modelo simulado (misión, objetivo 4).
/// </summary>
public sealed record DesignRevalidationOutcome(DesignRevalidation? Revalidation, string? Skipped)
{
    public bool Revalidated => Revalidation is not null;
}

/// <summary>
/// Estado de búsqueda persistible (checkpoint): versión del algoritmo, huella de la campaña,
/// semilla, estado completo del PRNG, matriz LHS normalizada, cursor, propuestas emitidas,
/// resultados con puntuaciones y veredictos de restricciones, estado adaptativo y presupuesto
/// consumado. Las curvas no se persisten (son reproducibles desde candidato + campaña): el
/// checkpoint conserva decisiones, no datos. Serializable con el veredicto JSON predeterminado:
/// las puntuaciones no finitas se normalizan a ausencia al persistir (corrección OPT-02), de modo
/// que una pausa tras una evaluación NonFiniteObjective produce un checkpoint guardable y recargable.
/// </summary>
public sealed class DesignSearchState
{
    public string AlgorithmVersion { get; set; } = DesignEngine.Version;
    public string CampaignHash { get; set; } = "";
    public long Seed { get; set; }
    public ulong[] PrngState { get; set; } = new ulong[4];
    public double[][] SampleValues { get; set; } = Array.Empty<double[]>();
    public int Cursor { get; set; }
    public List<double[]> Proposals { get; set; } = new();
    public List<DesignResultRecord> Results { get; set; } = new();
    public int BudgetUsed { get; set; }
    public string Phase { get; set; } = DesignEngine.LhsPhase;
    public int AdaptiveBaseId { get; set; } = -1;
    public int AdaptiveDimension { get; set; }
    public double[] AdaptiveSteps { get; set; } = Array.Empty<double>();
    public bool AdaptiveActive { get; set; }
    /// <summary>
    /// Dirección de la sonda de la pasada en curso (+1 = +paso, −1 = −paso). Se persiste para que
    /// la reanudación continúe la misma pasada sin repetir la sonda positiva (corrección OPT-02,
    /// defecto de dirección perdida al cancelar entre sondas).
    /// </summary>
    public int AdaptiveSign { get; set; } = 1;
    /// <summary>
    /// Indica si la pasada de la dimensión en curso ya mejoró al mejor candidato. Se persiste para
    /// que la reanudación conserve la reducción de paso correcta (corrección OPT-02).
    /// </summary>
    public bool AdaptiveImproved { get; set; }
    public bool Cancelled { get; set; }
    public bool BudgetExhausted { get; set; }
    /// <summary>
    /// Revalidación del mejor candidato contra la línea base (OPT-05): registro persistible de
    /// decisiones (veredictos, bandas y niveles ×1/×2/×4). Null mientras no se revalida (pausa,
    /// sin elegibles o mejor = línea base); las curvas no se persisten (reproducibles desde
    /// candidato + campaña + ×1), mismo criterio que este checkpoint. Propiedad opcional: los
    /// checkpoints anteriores a OPT-05 siguen siendo válidos (la semántica de búsqueda no cambia).
    /// </summary>
    public DesignRevalidationRecord? Revalidation { get; set; }
}

/// <summary>
/// Resultado persistido de un candidato: suficiente para reanudar sin reevaluar (puntuaciones,
/// veredicto, estado). Las puntuaciones no finitas (NaN/±Inf) se normalizan a <c>null</c> al
/// persistir (corrección OPT-02, defecto de checkpoint no serializable): el veredicto JSON
/// predeterminado rechaza NaN/Inf, y la clasificación <see cref="DesignOutcome.NonFiniteObjective"/>
/// se conserva porque <c>Classify</c> trata puntuación ausente y no finita igual (mismo criterio que
/// <see cref="DesignViolationRecord.Observed"/>).
/// </summary>
public sealed class DesignResultRecord
{
    public int CandidateId { get; set; }
    public StudyStatus Status { get; set; }
    public double?[] Scores { get; set; } = Array.Empty<double?>();
    public bool Feasible { get; set; }
    public List<DesignViolationRecord> Violations { get; set; } = new();
    public string? Error { get; set; }
}

public sealed class DesignViolationRecord
{
    public string ConstraintId { get; set; } = "";
    /// <summary>Observación persistida; null = no finita (NaN/Inf): el veredicto de factibilidad es el que gobierna.</summary>
    public double? Observed { get; set; }
    public double Limit { get; set; }
}

/// <summary>
/// Coordinador del optimizador de diseño: muestreo LHS reproducible, búsqueda secuencial
/// determinista, presupuesto que cuenta todas las evaluaciones (incluidas inválidas), deduplicación
/// por vector exacto que reutiliza resultados sin consumir presupuesto, pausa en frontera de
/// evaluación (sin excepciones), reanudación validando versión de algoritmo y huella de campaña,
/// sonda adaptativa por coordenadas con reducción de paso y frente Pareto por dominancia declarada
/// (sin ponderaciones arbitrarias).
/// </summary>
public static class DesignEngine
{
    /// <summary>Versión estable del algoritmo: cambiar la semántica de búsqueda exige incrementarla e invalidar checkpoints viejos.</summary>
    public const string Version = "opt-02-design-v3";

    internal const string LhsPhase = "lhs";
    internal const string AdaptivePhase = "adaptive";
    internal const string DonePhase = "done";

    /// <summary>Umbral relativo por dimensión para dar por cerrada la sonda adaptativa.</summary>
    internal const double AdaptiveTolerance = 1e-3;

    /// <summary>
    /// Ejecuta (o reanuda) una campaña. Con <paramref name="checkpoint"/> nulo genera el LHS desde
    /// la semilla y evalúa la línea base (id 0) primero; con checkpoint valida versión y huella y
    /// continúa desde el cursor sin duplicar ni perder evaluaciones. La cancelación pausa en una
    /// frontera de evaluación y devuelve el estado (no lanza).
    /// </summary>
    public static DesignRun Run(DesignCampaign campaign, IDesignEvaluator evaluator,
        CancellationToken cancellation = default, DesignSearchState? checkpoint = null,
        IProgress<DesignProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluator);
        var clock = Stopwatch.StartNew();
        var state = checkpoint is null ? NewState(campaign) : Resume(campaign, checkpoint);
        // La cancelación es por segmento: reanudar limpia la bandera del checkpoint pausado.
        if (checkpoint is not null) state.Cancelled = false;
        var evaluations = new List<DesignEvaluation>();
        foreach (var record in state.Results) evaluations.Add(Reconstruct(record));

        if (checkpoint is null)
        {
            // Generación reproducible: LHS desde la semilla; la matriz normalizada y el estado del PRNG se persisten.
            var prng = new DesignPrng(campaign.Seed);
            var samples = DesignSampler.Sample(campaign.SampleSize, campaign.Parameters.Count, prng);
            state.SampleValues = samples;
            state.PrngState = prng.State;
            state.Proposals.Add(BaseValues(campaign));
            foreach (var sample in samples) state.Proposals.Add(RoundToStep(campaign, sample));
        }

        while (state.Phase == LhsPhase && !state.Cancelled && !state.BudgetExhausted)
        {
            if (state.Cursor >= state.Proposals.Count)
            {
                state.Phase = campaign.AdaptiveProbe ? AdaptivePhase : DonePhase;
                continue;
            }
            if (cancellation.IsCancellationRequested) { state.Cancelled = true; break; }
            if (state.BudgetUsed >= campaign.MaximumEvaluations) { Exhaust(state); continue; }
            EvaluateNext(campaign, evaluator, state, evaluations, progress, cancellation);
        }

        if (state.Phase == AdaptivePhase && !state.Cancelled && !state.BudgetExhausted)
            Probe(campaign, evaluator, state, evaluations, progress, cancellation);

        if (!state.Cancelled && !state.BudgetExhausted && state.Phase != DonePhase) state.Phase = DonePhase;

        return new DesignRun(state, Array.AsReadOnly(evaluations.ToArray()),
            ParetoFront(campaign.Objectives, evaluations), state.Cancelled, state.BudgetExhausted,
            clock.Elapsed.TotalMilliseconds);
    }

    /// <summary>
    /// Revalida el mejor candidato elegible contra la línea base (id 0) con la precisión del solver
    /// (OPT-05): reejecuta el simulador en ×1/×2/×4 vía <see cref="DesignRevalidator"/> (no consume
    /// presupuesto de campaña) y persiste el registro de decisiones en
    /// <see cref="DesignSearchState.Revalidation"/>. No revalida en pausa (la reanudación lo
    /// reintenta); salta con motivo explícito cuando no hay candidato elegible o el mejor es la
    /// propia línea base (<see cref="DesignRevalidator.Run"/> lanza con ids idénticos). Revalidar no
    /// valida experimentalmente: son potencias del modelo simulado (misión, objetivo 4).
    /// </summary>
    public static DesignRevalidationOutcome RevalidateBest(DesignCampaign campaign, IScaledDesignEvaluator evaluator,
        DesignSearchState state, IReadOnlyList<DesignEvaluation> evaluations, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(evaluations);
        if (state.Cancelled)
            return new DesignRevalidationOutcome(null, "pausado: la revalidación se reintenta al reanudar");
        int best = BestEligible(campaign, evaluations);
        if (best < 0)
            return new DesignRevalidationOutcome(null, "sin candidato elegible: nada que revalidar");
        if (best == 0)
            return new DesignRevalidationOutcome(null, "el mejor candidato es la línea base: sin comparación A/B");
        var candidate = new DesignCandidate(best, state.Proposals[best]);
        var reference = new DesignCandidate(0, state.Proposals[0]);
        var revalidation = DesignRevalidator.Run(campaign, evaluator, candidate, reference, cancellation);
        state.Revalidation = revalidation.ToRecord();
        return new DesignRevalidationOutcome(revalidation, null);
    }

    /// <summary>Clasifica una evaluación separando los motivos de invalidez (nunca potencia ficticia ni NaN/inf como óptimo).</summary>
    public static DesignOutcome Classify(DesignEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        return evaluation.Status switch
        {
            StudyStatus.Completed => !evaluation.Feasibility.Feasible ? DesignOutcome.Infeasible
                : evaluation.Scores.Count == 0 || evaluation.Scores.Any(s => !s.HasValue || !double.IsFinite(s.Value))
                    ? DesignOutcome.NonFiniteObjective
                : DesignOutcome.Feasible,
            StudyStatus.Inadmissible => DesignOutcome.Inadmissible,
            StudyStatus.NonConverged => DesignOutcome.NonConverged,
            _ => DesignOutcome.NumericalFailure
        };
    }

    /// <summary>
    /// Frente Pareto sobre candidatos elegibles: la puntuación de preferencia de cada objetivo es
    /// <see cref="StudyObjective.Preference"/> (minimiza → negativo), por lo que no hay ponderaciones
    /// arbitrarias ni mezcla de escalas. A domina a B si todas sus preferencias son ≥ y al menos una &gt;.
    /// Empates se conservan (sin orden arbitrario); el orden de salida es por id de candidato.
    /// </summary>
    public static IReadOnlyList<int> ParetoFront(IReadOnlyList<StudyObjective> objectives,
        IReadOnlyList<DesignEvaluation> evaluations)
    {
        ArgumentNullException.ThrowIfNull(objectives);
        ArgumentNullException.ThrowIfNull(evaluations);
        var eligible = evaluations.Where(e => e.Eligible).ToArray();
        var preferences = eligible.Select(e => PreferenceVector(objectives, e)).ToArray();
        var front = new List<int>();
        for (int i = 0; i < eligible.Length; i++)
        {
            bool dominated = false;
            for (int j = 0; j < eligible.Length && !dominated; j++)
            {
                if (i != j && Dominates(preferences[j], preferences[i])) dominated = true;
            }
            if (!dominated) front.Add(eligible[i].CandidateId);
        }
        return Array.AsReadOnly(front.OrderBy(id => id).ToArray());
    }

    private static DesignSearchState NewState(DesignCampaign campaign) => new()
    {
        AlgorithmVersion = Version,
        CampaignHash = campaign.CampaignHash,
        Seed = campaign.Seed
    };

    private static DesignSearchState Resume(DesignCampaign campaign, DesignSearchState checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        if (checkpoint.AlgorithmVersion != Version || checkpoint.CampaignHash != campaign.CampaignHash)
            throw new InvalidDataException(
                $"Checkpoint incompatible: versión {checkpoint.AlgorithmVersion} ≠ {Version} o huella de campaña distinta.");
        return checkpoint;
    }

    private static double[] BaseValues(DesignCampaign campaign) =>
        campaign.Parameters.Select(p => p.Read(campaign.Base)).ToArray();

    /// <summary>Redondea valores normalizados a [min, max] al paso de fabricación (0 = continuo), acotando al intervalo.</summary>
    private static double[] RoundToStep(DesignCampaign campaign, double[] normalized)
    {
        var values = new double[normalized.Length];
        for (int d = 0; d < normalized.Length; d++)
        {
            var spec = campaign.Parameters[d];
            values[d] = QuantizeStep(campaign, d, spec, spec.Minimum + normalized[d] * (spec.Maximum - spec.Minimum));
        }
        return values;
    }

    /// <summary>
    /// Cuantiza un valor al paso de fabricación de la dimensión d (0 = continuo), acotando a [min, max].
    /// Lo aplican tanto el LHS como las sondas adaptativas: toda propuesta emitida queda en la rejilla
    /// de fabricación antes de deduplicar y evaluar (corrección de la revisión OPT-02).
    /// </summary>
    internal static double QuantizeStep(DesignCampaign campaign, int d, DesignParameterSpec spec, double value)
    {
        if (spec.Step <= 0) return Math.Clamp(value, spec.Minimum, spec.Maximum);
        double k = Math.Round((value - spec.Minimum) / spec.Step, MidpointRounding.AwayFromZero);
        return Math.Clamp(spec.Minimum + k * spec.Step, spec.Minimum, spec.Maximum);
    }

    private static void EvaluateNext(DesignCampaign campaign, IDesignEvaluator evaluator, DesignSearchState state,
        List<DesignEvaluation> evaluations, IProgress<DesignProgress>? progress, CancellationToken cancellation)
    {
        var values = state.Proposals[state.Cursor];
        var candidate = new DesignCandidate(state.Cursor, values);
        state.Cursor++;

        // Deduplicación por vector exacto: reutiliza el resultado previo sin consumir presupuesto.
        for (int i = 0; i < state.Cursor - 1; i++)
        {
            if (!DesignCandidate.Same(state.Proposals[i], values)) continue;
            var reused = evaluations[i] with { CandidateId = candidate.Id };
            evaluations.Add(reused);
            Append(state, reused);
            progress?.Report(new DesignProgress(reused, evaluations.Count, campaign.MaximumEvaluations));
            return;
        }

        DesignEvaluation evaluation;
        try
        {
            evaluation = evaluator.Evaluate(candidate, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // Pausa en frontera definida: el candidato no se evaluó; el cursor retrocede y la reanudación lo reintenta.
            state.Cursor--;
            state.Cancelled = true;
            return;
        }
        state.BudgetUsed++;
        evaluations.Add(evaluation);
        Append(state, evaluation);
        progress?.Report(new DesignProgress(evaluation, evaluations.Count, campaign.MaximumEvaluations));
        if (state.BudgetUsed >= campaign.MaximumEvaluations) Exhaust(state);
    }

    /// <summary>
    /// Sonda adaptativa por coordenadas (secuencial y determinista): parte del mejor candidato
    /// elegible por el objetivo 0 (empate: id menor), con paso inicial (max−min)/8 por dimensión.
    /// Por dimensión intenta +paso y −paso desde el mejor actual; si alguna sonda domina al mejor
    /// (dominancia declarada, sin ponderaciones), pasa a ser el mejor y conserva el paso; si no, se
    /// reduce el paso a la mitad y se cierra la dimensión. Termina cuando todos los pasos quedan por
    /// debajo de (max−min)·AdaptiveTolerance, al agotar el presupuesto o al cancelar. Las sondas ya
    /// evaluadas se reutilizan sin consumir presupuesto (caché de vector exacto).
    ///
    /// Pausa/reanudación determinista (corrección OPT-02, defecto de dirección/mejora): la dirección
    /// de la sonda (AdaptiveSign) y la mejora acumulada de la pasada (AdaptiveImproved) se persisten,
    /// igual que la base (AdaptiveBaseId) y la sonda pendiente que el cursor identifica. La
    /// reanudación no reinicia la pasada en la dirección positiva ni repite una sonda ya emitida:
    /// evalúa la pendiente (si existe), avanza la dirección exactamente una vez y conserva el
    /// indicador de mejora, de modo que la trayectoria coincide con la ejecución ininterrumpida.
    /// La transición posterior a cada evaluación (dominancia, avance de dirección, cierre de pasada,
    /// reducción de paso y avance de dimensión) es idéntica en la ruta normal y en la ruta de sonda
    /// pendiente, y ambas comprueban <c>BudgetExhausted</c>/<c>Cancelled</c> antes de aplicarla.
    /// Todas las sondas se cuantizan al paso de fabricación antes de deduplicar y evaluar.
    /// </summary>
    private static void Probe(DesignCampaign campaign, IDesignEvaluator evaluator, DesignSearchState state,
        List<DesignEvaluation> evaluations, IProgress<DesignProgress>? progress, CancellationToken cancellation)
    {
        if (!state.AdaptiveActive)
        {
            int initialBest = BestEligible(campaign, evaluations);
            if (initialBest < 0) { state.Phase = DonePhase; return; } // sin candidato elegible: no hay búsqueda adaptativa (documentado)
            state.AdaptiveBaseId = initialBest;
            state.AdaptiveActive = true;
            var initialSteps = new double[campaign.Parameters.Count];
            for (int d = 0; d < initialSteps.Length; d++)
                initialSteps[d] = (campaign.Parameters[d].Maximum - campaign.Parameters[d].Minimum) / 8;
            state.AdaptiveSteps = initialSteps;
            state.AdaptiveDimension = 0;
            state.AdaptiveSign = 1;
            state.AdaptiveImproved = false;
        }

        int best = state.AdaptiveBaseId;
        var steps = state.AdaptiveSteps;
        var bestValues = state.Proposals[best];
        var bestScores = PreferenceVector(campaign.Objectives, evaluations[best]);

        while (state.AdaptiveActive && !state.Cancelled && !state.BudgetExhausted)
        {
            int d = state.AdaptiveDimension;
            bool passDone = false;

            // Frontera de reanudación: hay una sonda pendiente (emitida pero no evaluada). Su dirección
            // es la persistida (AdaptiveSign); al evaluarla se avanza la dirección exactamente una vez.
            // pendingExhausted: la pendiente consumió la última evaluación; la transición posterior se
            // unifica con la ruta normal (sin avance de dirección ni cierre de pasada, pero con la cola
            // de reducción de paso/avance de dimensión que la referencia sí ejecuta).
            bool pendingExhausted = false;
            if (state.Cursor < state.Proposals.Count)
            {
                if (cancellation.IsCancellationRequested) { state.Cancelled = true; break; }
                if (state.BudgetUsed >= campaign.MaximumEvaluations) { Exhaust(state); break; }
                var pending = state.Proposals[state.Cursor];
                var candidate = new DesignCandidate(state.Cursor, pending);
                DesignEvaluation evaluation;
                try { evaluation = evaluator.Evaluate(candidate, cancellation); }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                { state.Cancelled = true; break; } // el cursor sigue identificando la pendiente; la reanudación la evalúa
                state.Cursor++;
                state.BudgetUsed++;
                evaluations.Add(evaluation);
                Append(state, evaluation);
                progress?.Report(new DesignProgress(evaluation, evaluations.Count, campaign.MaximumEvaluations));
                if (state.BudgetUsed >= campaign.MaximumEvaluations) Exhaust(state);
                var pref = evaluation.Eligible ? PreferenceVector(campaign.Objectives, evaluation) : null;
                if (pref is not null && Dominates(pref, bestScores))
                { best = candidate.Id; state.AdaptiveBaseId = best; bestValues = pending; bestScores = pref; state.AdaptiveImproved = true; }
                // Transición posterior unificada con la ruta normal (corrección OPT-02: divergencia al
                // agotar desde una sonda pendiente): si se canceló, se sale sin cierre de pasada (la
                // reanudación repite esta); si el presupuesto se agotó, no se avanza la dirección ni se
                // cierra la pasada, pero la cola de reducción de paso/avance de dimensión se ejecuta igual
                // que en la referencia ininterrumpida.
                if (state.Cancelled) break;
                if (state.BudgetExhausted) pendingExhausted = true;
                else if (state.AdaptiveSign > 0) state.AdaptiveSign = -1;
                else { state.AdaptiveSign = 1; passDone = true; }
            }

            // Pasada cerrada por la sonda negativa pendiente: reducir paso y avanzar de dimensión una vez.
            if (passDone)
            {
                if (state.Cancelled) break;
                if (!state.AdaptiveImproved) steps[d] /= 2;
                state.AdaptiveImproved = false; // pasada siguiente: indicador reiniciado
                state.AdaptiveDimension = (d + 1) % steps.Length;
                continue;
            }

            // Con la pendiente agotada no se emiten más sondas ni se revisan límites: la cola de cierre
            // de pasada se ejecuta igual que en la referencia (que también sale del bucle exterior).
            if (!pendingExhausted)
            {
            if (state.Cursor >= state.Proposals.Count)
            {
                var spec = campaign.Parameters[d];
                double range = spec.Maximum - spec.Minimum;
                if (steps[d] < range * AdaptiveTolerance)
                {
                    steps[d] = 0; // dimensión convergida: cerrarla
                    if (steps.All(s => s <= 0)) { state.AdaptiveActive = false; break; }
                    state.AdaptiveDimension = (d + 1) % steps.Length;
                    continue;
                }
            }

            // Bucle de sondas en la dirección persistida (+1 y luego −1), una transición por sonda.
            while (true)
            {
                // Revisa el token entre sondas: la cancelación pausa en la frontera inmediata, sin emitir más.
                if (cancellation.IsCancellationRequested) { state.Cancelled = true; break; }
                var spec = campaign.Parameters[d];
                double sign = state.AdaptiveSign > 0 ? 1.0 : -1.0;
                double value = QuantizeStep(campaign, d, spec, bestValues[d] + sign * steps[d]);
                if (value == bestValues[d]) // límite del intervalo: sin sonda en esa dirección
                {
                    if (state.AdaptiveSign > 0) { state.AdaptiveSign = -1; continue; }
                    state.AdaptiveSign = 1; passDone = true; break;
                }
                var probe = (double[])bestValues.Clone();
                probe[d] = value;
                int cached = AlreadyEvaluatedIndex(state, probe);
                if (cached >= 0)
                {
                    // Caché: sin presupuesto. Se reutiliza el resultado persistido y se aplica la misma
                    // dominancia que en la ejecución ininterrumpida, para que la mejora quede registrada.
                    var cachedPref = evaluations[cached].Eligible ? PreferenceVector(campaign.Objectives, evaluations[cached]) : null;
                    if (cachedPref is not null && Dominates(cachedPref, bestScores))
                    { best = cached; state.AdaptiveBaseId = best; bestValues = probe; bestScores = cachedPref; state.AdaptiveImproved = true; }
                    if (state.AdaptiveSign > 0) { state.AdaptiveSign = -1; continue; }
                    state.AdaptiveSign = 1; passDone = true; break;
                }
                if (state.BudgetUsed >= campaign.MaximumEvaluations) { Exhaust(state); break; }
                var candidate = new DesignCandidate(state.Proposals.Count, probe);
                state.Proposals.Add(probe);
                state.Cursor = state.Proposals.Count - 1; // el cursor identifica la sonda pendiente hasta evaluarla
                DesignEvaluation evaluation;
                try { evaluation = evaluator.Evaluate(candidate, cancellation); }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                { state.Cancelled = true; break; } // cursor identifica la pendiente; la reanudación la evalúa
                state.Cursor++;
                state.BudgetUsed++;
                evaluations.Add(evaluation);
                Append(state, evaluation);
                progress?.Report(new DesignProgress(evaluation, evaluations.Count, campaign.MaximumEvaluations));
                if (state.BudgetUsed >= campaign.MaximumEvaluations) Exhaust(state);
                var pref = evaluation.Eligible ? PreferenceVector(campaign.Objectives, evaluation) : null;
                if (pref is not null && Dominates(pref, bestScores))
                { best = candidate.Id; state.AdaptiveBaseId = best; bestValues = probe; bestScores = pref; state.AdaptiveImproved = true; }
                if (state.BudgetExhausted || state.Cancelled) break;
                if (state.AdaptiveSign > 0) { state.AdaptiveSign = -1; continue; }
                state.AdaptiveSign = 1; passDone = true; break;
            }
            }
            if (state.Cancelled) break; // no se reduce el paso ni se avanza la dimensión: la reanudación repite esta
            if (!state.AdaptiveImproved) steps[d] /= 2; // reducción de paso en una pasada sin mejora
            state.AdaptiveImproved = false; // pasada siguiente: indicador reiniciado
            state.AdaptiveDimension = (d + 1) % steps.Length;
        }
        // Solo se cierra la búsqueda si terminó de verdad: al cancelar o agotar, la fase "adaptive"
        // y el mejor persistido se conservan para la reanudación (corrección de la revisión OPT-02).
        if (!state.Cancelled && !state.BudgetExhausted)
        {
            state.AdaptiveActive = false;
            if (state.Phase != DonePhase) state.Phase = DonePhase;
        }
    }

    /// <summary>Mejor candidato elegible por el objetivo 0 (preferencia); empate: id menor. −1 si no hay elegibles.</summary>
    private static int BestEligible(DesignCampaign campaign, IReadOnlyList<DesignEvaluation> evaluations)
    {
        int best = -1;
        double bestPreference = double.NegativeInfinity;
        foreach (var evaluation in evaluations)
        {
            if (!evaluation.Eligible || evaluation.Scores.Count == 0) continue;
            double preference = campaign.Objectives[0].Preference(evaluation.Scores[0]!.Value);
            if (preference > bestPreference || (preference == bestPreference && (best < 0 || evaluation.CandidateId < best)))
            { best = evaluation.CandidateId; bestPreference = preference; }
        }
        return best;
    }

    /// <summary>Índice de la propuesta ya evaluada con el mismo vector exacto (caché); −1 si no existe.</summary>
    private static int AlreadyEvaluatedIndex(DesignSearchState state, double[] values)
    {
        for (int i = 0; i < state.Cursor; i++)
            if (DesignCandidate.Same(state.Proposals[i], values)) return i;
        return -1;
    }

    private static double[] PreferenceVector(IReadOnlyList<StudyObjective> objectives, DesignEvaluation evaluation) =>
        evaluation.Scores.Select((s, i) => objectives[i].Preference(s!.Value)).ToArray();

    /// <summary>Dominancia de Pareto sobre vectores de preferencia: todas ≥ y al menos una &gt;.</summary>
    private static bool Dominates(double[] candidate, double[] reference)
    {
        if (candidate.Length != reference.Length || candidate.Length == 0) return false;
        bool strictly = false;
        for (int i = 0; i < candidate.Length; i++)
        {
            if (candidate[i] < reference[i]) return false;
            if (candidate[i] > reference[i]) strictly = true;
        }
        return strictly;
    }

    private static void Exhaust(DesignSearchState state)
    {
        state.BudgetExhausted = true;
        state.Phase = DonePhase;
    }

    private static void Append(DesignSearchState state, DesignEvaluation evaluation)
    {
        state.Results.Add(new DesignResultRecord
        {
            CandidateId = evaluation.CandidateId,
            Status = evaluation.Status,
            // Normalización no finita (corrección OPT-02): NaN/±Inf no son serializables con el
            // veredicto JSON predeterminado; se persisten como ausencia de puntuación válida.
            // Classify conserva la clasificación NonFiniteObjective (ausente ≡ no finito) y
            // Eligible/Pareto siguen excluyéndolas. Mismo criterio que Observed abajo.
            Scores = evaluation.Scores.Select(s => s.HasValue && double.IsFinite(s.Value) ? s.Value : (double?)null).ToArray(),
            Feasible = evaluation.Feasibility.Feasible,
            Violations = evaluation.Feasibility.Violations
                .Select(v => new DesignViolationRecord { ConstraintId = v.ConstraintId, Observed = double.IsFinite(v.Observed) ? v.Observed : null, Limit = v.Limit })
                .ToList(),
            Error = evaluation.Error
        });
    }

    /// <summary>Reconstruye una evaluación desde el checkpoint (sin curvas: son reproducibles desde candidato + campaña).</summary>
    private static DesignEvaluation Reconstruct(DesignResultRecord record) => new(
        record.CandidateId, record.Status, Array.Empty<StudyPoint>(), record.Scores,
        new DesignFeasibility(record.Feasible, record.Violations
            .Select(v => new DesignViolation(v.ConstraintId, v.Observed ?? double.NaN, v.Limit)).ToArray()),
        record.Error, 0);
}
