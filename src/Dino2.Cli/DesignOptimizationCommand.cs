using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core.FourStroke;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;

/// <summary>
/// Parámetro editable de la solicitud: nombre del <see cref="StudyParameter"/>, límites de campaña
/// (dentro de la cota física) y paso de fabricación (0 = continuo).
/// </summary>
public sealed record DesignParameterRequest(string Parameter, double Minimum, double Maximum, double Step);

/// <summary>
/// Objetivo de la solicitud: <see cref="ObjectiveKind"/> con bandas RPM opcionales y pérdida baja
/// permitida (compromiso HighTorqueLimitedLowLoss).
/// </summary>
public sealed record DesignObjectiveRequest(string Kind, RpmBand? Band = null, RpmBand? LowBand = null, double AllowedLowLossNm = 0);

/// <summary>Restricción de la solicitud: id, <see cref="DesignConstraintKind"/>, límite y dureza.</summary>
public sealed record DesignConstraintRequest(string Id, string Kind, double Limit, bool Hard);

/// <summary>
/// Solicitud de optimización de diseño 4T (JSON): proyecto base 4T de solo lectura, parámetros
/// editables, objetivos, restricciones, semilla, muestra y presupuesto. Los enums se aceptan con
/// cualquier caja (comparación insensible a mayúsculas).
/// </summary>
public sealed record DesignOptimizationRequest(string Name, string Project, long Seed, int SampleSize, int MaximumEvaluations,
    bool AdaptiveProbe = true, IReadOnlyList<DesignParameterRequest>? Parameters = null,
    IReadOnlyList<DesignObjectiveRequest>? Objectives = null, IReadOnlyList<DesignConstraintRequest>? Constraints = null);

/// <summary>
/// Resumen clasificado de una evaluación (sin curvas: las curvas A/B del resultado salen de la
/// revalidación ×1, nunca de curvas reconstruidas del checkpoint como si fueran observadas).
/// </summary>
public sealed record DesignEvaluationSummary(int CandidateId, double[] Values, StudyStatus Status, DesignOutcome Outcome,
    double?[] Scores, bool Feasible, List<DesignViolationRecord> Violations, string? Error);

/// <summary>
/// Resultado terminal del flujo de optimización (JSON): estado de la campaña, evaluaciones
/// clasificadas, frente Pareto, revalidación (registro de decisiones o motivo explícito del salto)
/// y curvas A/B ×1 de la revalidación. Predicción del modelo simulado, sin validación experimental.
/// </summary>
public sealed record DesignOptimizationResult(string Name, string CampaignHash, string AlgorithmVersion,
    bool Cancelled, bool BudgetExhausted, int BudgetUsed, int EvaluationCount, IReadOnlyList<int> ParetoFront,
    IReadOnlyList<DesignEvaluationSummary> Evaluations, DesignRevalidationRecord? Revalidation, string? RevalidationSkipped,
    IReadOnlyList<StudyPoint>? CandidateCurve, IReadOnlyList<StudyPoint>? ReferenceCurve, double Milliseconds);

/// <summary>
/// Flujo end-to-end del optimizador de diseño 4T (OPT-05): define objetivos desde una solicitud
/// JSON, ejecuta la campaña con el evaluador 4T real (solo lectura del proyecto base), pausa en
/// frontera de evaluación tras N evaluaciones, reanuda desde el checkpoint JSON, clasifica cada
/// evaluación y revalida el mejor candidato con la precisión del solver (×1/×2/×4, sin consumir
/// presupuesto de campaña). Escritura atómica de checkpoint y resultado (archivo temporal + move).
/// Códigos de salida: 0 = completada (puede agotar presupuesto), 3 = pausada, 1 = error.
/// </summary>
public static class DesignOptimizationCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Ejecuta el flujo. Con <paramref name="resume"/> falso exige que el checkpoint no exista
    /// (campaña nueva; <paramref name="pauseAfter"/> opcional); con verdadero exige que exista y
    /// lo reanuda hasta terminar. La revalidación se intenta siempre: en pausa salta con motivo.
    /// </summary>
    public static int Execute(string requestPath, string checkpointPath, string resultPath, string? pauseAfter, bool resume)
    {
        ArgumentNullException.ThrowIfNull(requestPath);
        ArgumentNullException.ThrowIfNull(checkpointPath);
        ArgumentNullException.ThrowIfNull(resultPath);
        int? pause = null;
        if (pauseAfter is not null)
        {
            if (!int.TryParse(pauseAfter, out int parsed) || parsed < 1)
                throw new ArgumentException("--pause-after requiere un entero ≥ 1.");
            pause = parsed;
        }
        var request = LoadRequest(requestPath);
        var projectPath = Path.GetFullPath(request.Project);
        if (!File.Exists(projectPath))
            throw new IOException($"Proyecto base no encontrado: {projectPath}");
        OutputPathGuard.EnsureDistinct([requestPath, projectPath], [checkpointPath, resultPath]);
        using IDisposable outputLease = OutputPathGuard.AcquireOutputLease([checkpointPath, resultPath]);
        var project = FourStrokeFiles.Load(projectPath); // solo lectura: el proyecto original no se modifica
        var campaign = BuildCampaign(request, project.Current);
        var evaluator = new FourStrokeDesignEvaluator(campaign);

        if (campaign.Objectives.Any(objective => objective.RequiresReference))
        {
            var baseline = EngineSimulation.Run(campaign.Base);
            if (!baseline.Complete)
                throw new InvalidDataException("No se pudo establecer una curva base completa y convergida para el objetivo de par limitado.");
            evaluator.SetBaseline(baseline.Points.Select(StudyPoint.From).ToArray());
        }

        DesignSearchState? checkpoint = null;
        if (File.Exists(checkpointPath))
        {
            if (!resume)
                throw new InvalidDataException($"El checkpoint ya existe ({Path.GetFullPath(checkpointPath)}); usa --resume-design-4t para reanudar.");
            checkpoint = LoadCheckpoint(checkpointPath);
        }
        else if (resume)
            throw new InvalidDataException($"Checkpoint no encontrado ({Path.GetFullPath(checkpointPath)}); usa --design-4t para iniciar la campaña.");

        using var cancellation = new CancellationTokenSource();
        IProgress<DesignProgress>? progress = pause is null ? null : new PauseAfter(pause.Value, cancellation);
        var run = DesignEngine.Run(campaign, evaluator, cancellation.Token, checkpoint, progress);
        if (!run.State.Cancelled && run.Evaluations.All(evaluation => !evaluation.Eligible))
            throw new InvalidDataException("La campaña terminó sin candidatos elegibles. Revise los objetivos, sus bandas y el dominio del modelo.");
        // La revalidación se intenta siempre: en pausa el coordinador salta con motivo explícito.
        var outcome = DesignEngine.RevalidateBest(campaign, evaluator, run.State, run.Evaluations);
        WriteJson(resultPath, BuildResult(campaign, run, outcome));
        if (!resume || run.State.BudgetExhausted)
            WriteJson(checkpointPath, run.State);

        Console.WriteLine($"Optimización 4T '{campaign.Name}': huella={campaign.CampaignHash}; algoritmo={DesignEngine.Version}; " +
            $"evaluaciones={run.Evaluations.Count}; presupuesto={run.State.BudgetUsed}/{campaign.MaximumEvaluations}; " +
            $"fase={run.State.Phase}; pareto=[{string.Join(",", run.ParetoFront)}]");
        if (run.State.Cancelled)
            Console.WriteLine($"Pausada tras {run.State.BudgetUsed} evaluaciones; checkpoint={Path.GetFullPath(checkpointPath)}; reanudá con --resume-design-4t.");
        else if (run.State.BudgetExhausted)
            Console.WriteLine("Presupuesto agotado (terminación normal).");
        if (outcome.Revalidated)
        {
            foreach (var objective in outcome.Revalidation!.Objectives)
                Console.WriteLine($"Revalidación {objective.Objective.Kind}: {objective.Verdict}" +
                    (objective.Band is double band ? $" (banda {band:G6} {objective.Objective.Unit})" : ""));
            Console.WriteLine($"Curvas A/B ×1 de la revalidación: candidato={outcome.Revalidation.CandidateCurve.Count} puntos, referencia={outcome.Revalidation.ReferenceCurve.Count} puntos.");
        }
        else
            Console.WriteLine($"Revalidación saltada: {outcome.Skipped}");
        Console.WriteLine("Predicción del modelo simulado, sin validación experimental.");
        return run.State.Cancelled ? 3 : 0;
    }

    /// <summary>
    /// Pausa determinista tras N evaluaciones: cancela de forma síncrona en el informe de progreso,
    /// de modo que la frontera siguiente de <see cref="DesignEngine.Run"/> pausa sin excepción y el
    /// cursor queda identificando la propuesta pendiente.
    /// </summary>
    private sealed class PauseAfter : IProgress<DesignProgress>
    {
        private readonly int pauseAfter;
        private readonly CancellationTokenSource source;
        public PauseAfter(int pauseAfter, CancellationTokenSource source)
        {
            this.pauseAfter = pauseAfter;
            this.source = source;
        }
        public void Report(DesignProgress value)
        {
            if (value.Evaluated >= pauseAfter) source.Cancel();
        }
    }

    private static DesignOptimizationRequest LoadRequest(string path)
    {
        var full = Path.GetFullPath(path);
        if (!File.Exists(full))
            throw new IOException($"Solicitud no encontrada: {full}");
        var request = JsonSerializer.Deserialize<DesignOptimizationRequest>(File.ReadAllText(full), JsonOptions)
            ?? throw new InvalidDataException("La solicitud JSON está vacía.");
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ArgumentException("La solicitud requiere un nombre de campaña.");
        if (string.IsNullOrWhiteSpace(request.Project))
            throw new ArgumentException("La solicitud requiere la ruta del proyecto base 4T.");
        return request;
    }

    private static DesignCampaign BuildCampaign(DesignOptimizationRequest request, FourStrokeConfiguration basis)
    {
        if (request.Parameters is null || request.Parameters.Count == 0)
            throw new ArgumentException("La solicitud requiere al menos un parámetro editable.");
        if (request.Objectives is null || request.Objectives.Count == 0)
            throw new ArgumentException("La solicitud requiere al menos un objetivo.");
        var parameters = request.Parameters.Select(p => DesignParameterSpec.FromStudy(
            ParseEnum<StudyParameter>(p.Parameter, "parámetro"), p.Minimum, p.Maximum, p.Step)).ToArray();
        var objectives = request.Objectives.Select(o => new StudyObjective(
            ParseEnum<ObjectiveKind>(o.Kind, "objetivo"), o.Band, o.LowBand, o.AllowedLowLossNm)).ToArray();
        // Bandas y compromiso validados contra la grilla RPM del proyecto base (mismo criterio que StudyPlan).
        var speeds = basis.Speeds.Values().ToArray();
        foreach (var objective in objectives)
            objective.Validate(speeds, basis.Thermochemistry is not null);
        var constraints = (request.Constraints ?? Array.Empty<DesignConstraintRequest>()).Select(c =>
            new DesignConstraint(c.Id, ParseEnum<DesignConstraintKind>(c.Kind, "restricción"), c.Limit, c.Hard)).ToArray();
        return new DesignCampaign(request.Name, basis, parameters, objectives, constraints,
            request.Seed, request.SampleSize, request.MaximumEvaluations, request.AdaptiveProbe);
    }

    private static T ParseEnum<T>(string value, string field) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out T parsed) ? parsed
            : throw new ArgumentException($"Valor '{value}' desconocido para {field}; usa los nombres de {typeof(T).Name}.");

    private static DesignSearchState LoadCheckpoint(string path)
    {
        var full = Path.GetFullPath(path);
        var state = JsonSerializer.Deserialize<DesignSearchState>(File.ReadAllText(full), JsonOptions)
            ?? throw new InvalidDataException($"El checkpoint JSON está vacío: {full}");
        return state;
    }

    private static DesignOptimizationResult BuildResult(DesignCampaign campaign, DesignRun run, DesignRevalidationOutcome outcome) => new(
        campaign.Name, campaign.CampaignHash, DesignEngine.Version,
        run.State.Cancelled, run.State.BudgetExhausted, run.State.BudgetUsed, run.Evaluations.Count,
        run.ParetoFront,
        run.Evaluations.Select(e => Summarize(run.State, e)).ToArray(),
        run.State.Revalidation, outcome.Skipped,
        outcome.Revalidation?.CandidateCurve, outcome.Revalidation?.ReferenceCurve,
        run.Milliseconds);

    private static DesignEvaluationSummary Summarize(DesignSearchState state, DesignEvaluation evaluation) => new(
        evaluation.CandidateId,
        evaluation.CandidateId < state.Proposals.Count ? state.Proposals[evaluation.CandidateId] : Array.Empty<double>(),
        evaluation.Status, DesignEngine.Classify(evaluation),
        evaluation.Scores.ToArray(), evaluation.Feasibility.Feasible,
        evaluation.Feasibility.Violations.Select(v => new DesignViolationRecord
        {
            ConstraintId = v.ConstraintId,
            Observed = double.IsFinite(v.Observed) ? v.Observed : null,
            Limit = v.Limit
        }).ToList(),
        evaluation.Error);

    /// <summary>Escritura atómica: archivo temporal + move (mismo patrón que FourStrokeFiles.Save).</summary>
    private static void WriteJson(string path, object value)
    {
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                JsonSerializer.Serialize(stream, value, JsonOptions);
            File.Move(temporary, destination, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
