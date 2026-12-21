using System.Text.Json;
using Dino2.Core.FourStroke;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;

/// <summary>
/// Comprobaciones deterministas del núcleo de optimización de diseño (OPT-02, Core sin solver
/// para el coordinador; una integración con el simulador 4T real). Usa un doble controlado para
/// verificar presupuesto, pausa/reanudación y clasificación sin latencia ni orden de terminación.
/// </summary>
public static class DesignEngineChecks
{
    private static void Assert(bool c, string m) { if (!c) throw new Exception(m); }

    // Campaña de prueba: un parámetro (avance), objetivo de potencia media, base 4T con 3 RPM.
    // `step` es el paso de fabricación (5 por defecto; 0 = continuo para campañas sin colisión LHS).
    private static DesignCampaign Campaign(int sampleSize, int budget, bool adaptive, long seed = 12345,
        IReadOnlyList<DesignConstraint>? constraints = null, double step = 5) => new(
        "test", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
        new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, step) },
        new[] { new StudyObjective(ObjectiveKind.MeanPower) },
        constraints ?? Array.Empty<DesignConstraint>(), seed, sampleSize, budget, adaptive);

    // Campaña de dos parámetros (avance + compresión), paso continuo: cubre la reanudación
    // multidimensional (corrección OPT-02: dirección de sonda y mejora persistidas).
    private static DesignCampaign TwoParamCampaign(int sampleSize, int budget, long seed, double step = 0) => new(
        "test-2d", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
        new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, step),
                DesignParameterSpec.FromStudy(StudyParameter.Compression, 4, 16, step) },
        new[] { new StudyObjective(ObjectiveKind.MeanPower) },
        Array.Empty<DesignConstraint>(), seed, sampleSize, budget, true);

    // Doble ScoreId: puntuación = id del candidato. Como MeanPower maximiza, toda sonda adaptativa
    // (id creciente) domina a la mejor anterior: mejora garantizada e independiente de los valores LHS.
    private static DesignEvaluation ScoreId(DesignCandidate c) => new(
        c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
        new double?[] { c.Id }, DesignFeasibility.Ok, null, 0);

    // Doble determinista: puntuación = suma de valores (función pura del candidato), siempre factible.
    private static DesignEvaluation ScoreSum(DesignCandidate c) => new(
        c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
        new double?[] { c.Values.Sum() }, DesignFeasibility.Ok, null, 0);

    /// <summary>
    /// Comparación contractual ininterrumpida vs checkpoint/recarga/continuación (revisión OPT-02):
    /// cursor, presupuesto, fase, estado adaptativo completo (base/dimensión/pasos/activa/dirección/
    /// mejora), propuestas, resultados, secuencia de llamadas del doble y frente Pareto idénticos.
    /// Los elementos de las llamadas son double[]: se comparan valor a valor, no por referencia.
    /// </summary>
    private static void AssertSameAsUninterrupted(DesignCampaign campaign, DesignRun uninterrupted,
        DesignRun resumed, IReadOnlyList<double[]> pausedCalls, IReadOnlyList<double[]> resumedCalls, IReadOnlyList<double[]> referenceCalls)
    {
        Assert(!resumed.Cancelled && resumed.State.Phase == "done", "La ejecución reanudada no terminó.");
        Assert(resumed.State.Cursor == uninterrupted.State.Cursor, $"Cursor {resumed.State.Cursor} != {uninterrupted.State.Cursor}");
        Assert(resumed.State.BudgetUsed == uninterrupted.State.BudgetUsed, $"Presupuesto {resumed.State.BudgetUsed} != {uninterrupted.State.BudgetUsed}");
        Assert(resumed.State.BudgetExhausted == uninterrupted.State.BudgetExhausted, "Agotamiento de presupuesto distinto.");
        Assert(resumed.State.AdaptiveBaseId == uninterrupted.State.AdaptiveBaseId, $"Base adaptativa {resumed.State.AdaptiveBaseId} != {uninterrupted.State.AdaptiveBaseId}");
        Assert(resumed.State.AdaptiveDimension == uninterrupted.State.AdaptiveDimension, "Dimensión adaptativa distinta.");
        Assert(resumed.State.AdaptiveSteps.SequenceEqual(uninterrupted.State.AdaptiveSteps), "Pasos adaptativos distintos.");
        Assert(resumed.State.AdaptiveActive == uninterrupted.State.AdaptiveActive, "Estado adaptativo activo distinto.");
        Assert(resumed.State.AdaptiveSign == uninterrupted.State.AdaptiveSign, $"Dirección de sonda {resumed.State.AdaptiveSign} != {uninterrupted.State.AdaptiveSign}.");
        Assert(resumed.State.AdaptiveImproved == uninterrupted.State.AdaptiveImproved, $"Mejora acumulada de la pasada {resumed.State.AdaptiveImproved} != {uninterrupted.State.AdaptiveImproved}.");
        Assert(resumed.State.Proposals.Count == uninterrupted.State.Proposals.Count, "Recuento de propuestas distinto.");
        for (int i = 0; i < resumed.State.Proposals.Count; i++)
            Assert(DesignCandidate.Same(resumed.State.Proposals[i], uninterrupted.State.Proposals[i]), $"Propuesta {i} distinta.");
        Assert(resumed.State.Results.Count == uninterrupted.State.Results.Count, "Recuento de resultados distinto.");
        for (int i = 0; i < resumed.State.Results.Count; i++)
        {
            var r = resumed.State.Results[i]; var u = uninterrupted.State.Results[i];
            Assert(r.CandidateId == u.CandidateId && r.Status == u.Status && r.Feasible == u.Feasible &&
                r.Scores.SequenceEqual(u.Scores), $"Resultado {i} distinto.");
        }
        var combined = pausedCalls.Concat(resumedCalls).ToArray();
        bool sameSequence = combined.Length == referenceCalls.Count;
        for (int i = 0; sameSequence && i < combined.Length; i++)
            sameSequence = combined[i].SequenceEqual(referenceCalls[i]);
        Assert(sameSequence, "La secuencia de evaluaciones difiere entre pausada+reanudada e ininterrumpida.");
        Assert(resumed.ParetoFront.SequenceEqual(uninterrupted.ParetoFront), "Frente Pareto distinto tras reanudar.");
    }

    private sealed class Recorder : IDesignEvaluator
    {
        public List<double[]> Calls { get; } = new();
        public List<int> Ids { get; } = new();
        private readonly Func<DesignCandidate, DesignEvaluation> factory;
        private readonly CancellationTokenSource? source;
        private readonly int cancelAt;
        private readonly int adaptiveBoundary; // cancela tras evaluar una sonda adaptativa (id ≥ boundary)
        private readonly bool throwAtAdaptive; // cancela y lanza OCE en la primera sonda adaptativa (camino de excepción)

        public Recorder(Func<DesignCandidate, DesignEvaluation> factory, CancellationTokenSource? source = null, int cancelAt = -1,
            int adaptiveBoundary = -1, bool throwAtAdaptive = false)
        { this.factory = factory; this.source = source; this.cancelAt = cancelAt; this.adaptiveBoundary = adaptiveBoundary; this.throwAtAdaptive = throwAtAdaptive; }

        public DesignEvaluation Evaluate(DesignCandidate candidate, CancellationToken cancellation)
        {
            Calls.Add(candidate.Values);
            Ids.Add(candidate.Id);
            // Camino de excepción (revisión OPT-02): el evaluador cancela el token y lanza OCE en una sonda adaptativa.
            if (throwAtAdaptive && candidate.Id >= adaptiveBoundary)
            {
                source?.Cancel();
                throw new OperationCanceledException(cancellation);
            }
            var result = factory(candidate);
            // Cancela después de la evaluación cancelAt-ésima y devuelve: la pausa ocurre en la frontera siguiente.
            if (cancelAt >= 0 && Calls.Count >= cancelAt) source?.Cancel();
            // Cancela tras la primera sonda adaptativa evaluada: la pausa ocurre en la frontera adaptativa siguiente.
            if (adaptiveBoundary >= 0 && candidate.Id >= adaptiveBoundary) source?.Cancel();
            return result;
        }
    }

    public static void Register(Action<string, Action> check)
    {
        check("Design engine LHS: secuencia reproducible y estratificación por dimensión", () =>
        {
            var prngA = new DesignPrng(987);
            var prngB = new DesignPrng(987);
            var a = DesignSampler.Sample(8, 3, prngA);
            var b = DesignSampler.Sample(8, 3, prngB);
            for (int i = 0; i < a.Length; i++)
                for (int d = 0; d < a[i].Length; d++)
                    Assert(a[i][d] == b[i][d], $"LHS no reproducible en [{i}][{d}]: {a[i][d]:R} != {b[i][d]:R}");
            // Estratificación: cada dimensión tiene exactamente un valor por estrato [k/8,(k+1)/8).
            for (int d = 0; d < 3; d++)
            {
                var strata = a.Select(row => (int)(row[d] * 8)).OrderBy(x => x).ToArray();
                Assert(strata.SequenceEqual(Enumerable.Range(0, 8)), $"Dimensión {d} no estratificada: {string.Join(",", strata)}");
            }
            // Semilla distinta → secuencia distinta (la semilla gobierna la generación).
            var c = DesignSampler.Sample(8, 3, new DesignPrng(988));
            Assert(c[0][0] != a[0][0], "Semillas distintas produjeron la misma primera muestra.");
        });

        check("Design engine pausa/reanudación: checkpoint JSON idéntico a ejecución ininterrumpida", () =>
        {
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242);
            // Ejecución ininterrumpida de referencia (con su propio registrador de llamadas).
            var referenceRecorder = new Recorder(ScoreSum);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(!uninterrupted.Cancelled && uninterrupted.State.Phase == "done", "Referencia no terminó.");

            // Ejecución con pausa: cancela tras 3 evaluaciones (línea base + 2 muestras LHS), serializa y recarga.
            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(ScoreSum, cts, cancelAt: 3);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor < paused.State.Proposals.Count, "El cursor no apunta a una propuesta pendiente.");
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AlgorithmVersion == DesignEngine.Version && reloaded.CampaignHash == campaign.CampaignHash,
                "El checkpoint perdió versión o huella.");
            var resumedRecorder = new Recorder(ScoreSum);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);

            // Comparación contractual: cursor, presupuesto, fase, estado adaptativo, propuestas y resultados idénticos.
            Assert(resumed.State.Cursor == uninterrupted.State.Cursor, $"Cursor {resumed.State.Cursor} != {uninterrupted.State.Cursor}");
            Assert(resumed.State.BudgetUsed == uninterrupted.State.BudgetUsed, $"Presupuesto {resumed.State.BudgetUsed} != {uninterrupted.State.BudgetUsed}");
            Assert(resumed.State.Phase == uninterrupted.State.Phase, $"Fase {resumed.State.Phase} != {uninterrupted.State.Phase}");
            Assert(resumed.State.AdaptiveBaseId == uninterrupted.State.AdaptiveBaseId, "Base adaptativa distinta.");
            Assert(resumed.State.AdaptiveDimension == uninterrupted.State.AdaptiveDimension, "Dimensión adaptativa distinta.");
            Assert(resumed.State.AdaptiveSteps.SequenceEqual(uninterrupted.State.AdaptiveSteps), "Pasos adaptativos distintos.");
            Assert(resumed.State.Proposals.Count == uninterrupted.State.Proposals.Count, "Recuento de propuestas distinto.");
            for (int i = 0; i < resumed.State.Proposals.Count; i++)
                Assert(DesignCandidate.Same(resumed.State.Proposals[i], uninterrupted.State.Proposals[i]), $"Propuesta {i} distinta.");
            Assert(resumed.State.Results.Count == uninterrupted.State.Results.Count, "Recuento de resultados distinto.");
            for (int i = 0; i < resumed.State.Results.Count; i++)
            {
                var r = resumed.State.Results[i]; var u = uninterrupted.State.Results[i];
                Assert(r.CandidateId == u.CandidateId && r.Status == u.Status && r.Feasible == u.Feasible &&
                    r.Scores.SequenceEqual(u.Scores), $"Resultado {i} distinto.");
            }
            // Sin duplicar ni perder evaluaciones: las llamadas del doble (pausada + reanudada) == ininterrumpida.
            // Comparación valor a valor: los elementos son double[], cuya igualdad por defecto es por referencia.
            var combined = recorder.Calls.Concat(resumedRecorder.Calls).ToArray();
            bool sameSequence = combined.Length == referenceRecorder.Calls.Count;
            for (int i = 0; sameSequence && i < combined.Length; i++)
                sameSequence = combined[i].SequenceEqual(referenceRecorder.Calls[i]);
            Assert(sameSequence, "La secuencia de evaluaciones difiere entre pausada+reanudada e ininterrumpida.");
            Assert(resumed.ParetoFront.SequenceEqual(uninterrupted.ParetoFront), "Frente Pareto distinto tras reanudar.");
        });

        check("Design engine clasificación: inválidos separados, sin potencia ficticia ni NaN/inf óptimo", () =>
        {
            DesignEvaluation Eval(StudyStatus status, bool feasible, params double?[]? scores) =>
                new(0, status, Array.Empty<StudyPoint>(), scores ?? Array.Empty<double?>(),
                    new DesignFeasibility(feasible, feasible
                        ? Array.Empty<DesignViolation>()
                        : new[] { new DesignViolation("c", 0, 0) }),
                    null, 0);
            Assert(DesignEngine.Classify(Eval(StudyStatus.Inadmissible, false, null)) == DesignOutcome.Inadmissible, "Inadmissible mal clasificado.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.NonConverged, false, null)) == DesignOutcome.NonConverged, "NonConverged mal clasificado.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.NumericalFailure, false, null)) == DesignOutcome.NumericalFailure, "NumericalFailure mal clasificado.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, false, 1.0)) == DesignOutcome.Infeasible, "Violación de restricción dura no es Infeasible.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, true, new double?[] { null })) == DesignOutcome.NonFiniteObjective, "Puntuación ausente no es NonFiniteObjective.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, true, Array.Empty<double?>())) == DesignOutcome.NonFiniteObjective, "Sin puntuaciones no es NonFiniteObjective.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, true, double.NaN)) == DesignOutcome.NonFiniteObjective, "NaN no es NonFiniteObjective.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, true, double.PositiveInfinity)) == DesignOutcome.NonFiniteObjective, "Infinito no es NonFiniteObjective.");
            Assert(DesignEngine.Classify(Eval(StudyStatus.Completed, true, 1.0, 2.0)) == DesignOutcome.Feasible, "Válido mal clasificado.");
            // Elegibilidad: solo el válido completo es elegible; los inválidos nunca son óptimo ni entran al frente.
            Assert(Eval(StudyStatus.Completed, true, 1.0, 2.0).Eligible, "Válido no elegible.");
            Assert(!Eval(StudyStatus.Completed, false, 1.0).Eligible, "Inviable marcado elegible.");
            Assert(!Eval(StudyStatus.Completed, true, new double?[] { null }).Eligible, "Puntuación ausente marcada elegible.");
            Assert(!Eval(StudyStatus.Completed, true, double.NaN).Eligible, "NaN marcado elegible.");
            Assert(!Eval(StudyStatus.Inadmissible, false, null).Eligible, "Inadmissible marcado elegible.");
        });

        check("Design engine presupuesto: agotamiento exacto sin duplicados, reanudación sin llamadas extra e inválidas cuentan", () =>
        {
            // Caso controlado sin duplicados (paso continuo: el LHS no colisiona): exige agotamiento exacto.
            var exact = new DesignCampaign("test-exact", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
                new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, 0) },
                new[] { new StudyObjective(ObjectiveKind.MeanPower) },
                Array.Empty<DesignConstraint>(), 99, 2, 3, false);
            var recorder = new Recorder(ScoreSum);
            var run = DesignEngine.Run(exact, recorder);
            Assert(run.State.BudgetUsed == exact.MaximumEvaluations,
                $"Agotamiento exacto esperado: BudgetUsed {run.State.BudgetUsed} != {exact.MaximumEvaluations} (deduplicación involuntaria).");
            Assert(run.BudgetExhausted, "Presupuesto al tope sin marcar agotamiento.");
            Assert(run.State.Phase == "done", "La búsqueda no terminó.");
            Assert(recorder.Calls.Count == run.State.BudgetUsed, "Las llamadas del doble deben igualar el presupuesto consumido.");
            int before = recorder.Calls.Count;
            var resumed = DesignEngine.Run(exact, recorder, default, run.State);
            Assert(recorder.Calls.Count == before, "Reanudar produjo evaluaciones extra.");
            Assert(resumed.State.BudgetUsed == run.State.BudgetUsed, "Reanudar cambió el presupuesto consumido.");
            Assert(resumed.State.Cursor == run.State.Cursor, "Reanudar movió el cursor.");
            Assert(resumed.BudgetExhausted, "Reanudar perdió el agotamiento de presupuesto.");

            // Las evaluaciones inválidas también consumen presupuesto y no entran al frente.
            DesignEvaluation Bad(DesignCandidate c) => new(
                c.Id, StudyStatus.NonConverged, Array.Empty<StudyPoint>(),
                new double?[] { null }, DesignFeasibility.Ok, null, 0);
            var invalidRecorder = new Recorder(Bad);
            var invalidRun = DesignEngine.Run(exact, invalidRecorder);
            Assert(invalidRun.State.BudgetUsed == exact.MaximumEvaluations,
                $"Las evaluaciones inválidas deben consumir presupuesto: {invalidRun.State.BudgetUsed} != {exact.MaximumEvaluations}.");
            Assert(invalidRun.BudgetExhausted, "Agotamiento con evaluaciones inválidas sin marcar.");
            Assert(invalidRecorder.Calls.Count == invalidRun.State.BudgetUsed, "Las llamadas inválidas deben igualar el presupuesto consumido.");
            Assert(invalidRun.ParetoFront.Count == 0, "Evaluaciones inválidas entraron al frente Pareto.");
            Assert(invalidRun.Evaluations.All(e => e.Outcome == DesignOutcome.NonConverged), "Inválidas mal clasificadas.");
        });

        check("Design engine frente Pareto: dominancia declarada, minimización y empates conservados", () =>
        {
            var objectives = new[] { new StudyObjective(ObjectiveKind.MeanPower), new StudyObjective(ObjectiveKind.MinimumBsfc) };
            // MeanPower maximiza, MinimumBsfc minimiza → preferencia = (potencia, −bsfc), sin ponderaciones.
            DesignEvaluation C(int id, double power, double bsfc) =>
                new(id, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { power, bsfc }, DesignFeasibility.Ok, null, 0);
            var evals = new[]
            {
                C(1, 100, 6),   // (100,−6)
                C(2, 90, 4),    // (90,−4) domina a 3 y 4
                C(3, 80, 5),    // (80,−5) dominado por 2
                C(4, 85, 4.2),  // (85,−4.2) dominado por 2
                C(5, 100, 6),   // igual a 1: empate, ambos conservados
                new DesignEvaluation(6, StudyStatus.NonConverged, Array.Empty<StudyPoint>(), new double?[] { 100, 1 }, DesignFeasibility.Ok, null, 0)
            };
            var front = DesignEngine.ParetoFront(objectives, evals);
            Assert(front.SequenceEqual(new[] { 1, 2, 5 }), $"Frente esperado {{1,2,5}}, obtenido {{{string.Join(",", front)}}}.");
        });

        check("Design engine integración 4T: evaluador real produce curvas, puntuaciones y presupuesto", () =>
        {
            var campaign = Campaign(3, 4, adaptive: false, seed: 2024);
            var evaluator = new FourStrokeDesignEvaluator(campaign);
            var run = DesignEngine.Run(campaign, evaluator);
            Assert(!run.Cancelled, "Integración 4T cancelada.");
            Assert(run.State.BudgetUsed <= 4, "Presupuesto 4T excedido.");
            Assert(run.Evaluations.Count == run.State.Results.Count, "Evaluaciones no coinciden con resultados persistidos.");
            var baseline = run.Evaluations[0];
            Assert(baseline.CandidateId == 0 && baseline.Status == StudyStatus.Completed, "Línea base 4T no convergió.");
            Assert(baseline.Points.Count == 3, $"Línea base esperaba 3 puntos RPM, obtuvo {baseline.Points.Count}.");
            var baselineScore = baseline.Scores[0];
            Assert(baseline.Scores.Count == 1 && baselineScore.HasValue && double.IsFinite(baselineScore.Value), "Línea base sin puntuación finita.");
            foreach (var e in run.Evaluations)
            {
                Assert(e.Scores.Count == campaign.Objectives.Count, $"Candidato {e.CandidateId}: puntuaciones fuera de contrato.");
                Assert(e.Outcome == DesignEngine.Classify(e), "Clasificación inconsistente.");
            }
            Assert(run.ParetoFront.Count >= 1, "Frente Pareto vacío tras integración 4T.");
        });

        check("Design engine pausa adaptativa: fase y base persistidas, reanudación coincide con ininterrumpida", () =>
        {
            // Muestra 4 (ids 0-4 = línea base + 4 LHS). La cancelación ocurre tras evaluar la última
            // muestra LHS (id 4), así la pausa cae en la frontera LHS→adaptativa: la fase debe seguir
            // "adaptive" y la base persistida conservarse (corrección de la revisión OPT-02).
            // Paso continuo (step 0): con rejilla de fabricación el LHS puede deduplicar y las sondas
            // pueden cuantizar al mejor (ambas direcciones se omiten), y el disparador por id nunca
            // llega a evaluarse; la cuantización se prueba en la comprobación "cuantización".
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242, step: 0);
            var referenceRecorder = new Recorder(ScoreSum);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(!uninterrupted.Cancelled && uninterrupted.State.Phase == "done", "Referencia no terminó.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(ScoreSum, cts, adaptiveBoundary: 4);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Phase == "adaptive", $"La fase pausada debe ser 'adaptive', obtuvo '{paused.State.Phase}'.");
            Assert(paused.State.AdaptiveActive, "La búsqueda adaptativa debe quedar activa tras pausar.");
            Assert(paused.State.AdaptiveBaseId >= 0, "La base adaptativa persistida debe conservarse.");
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            var resumedRecorder = new Recorder(ScoreSum);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
        });

        check("Design engine pausa por excepción: OCE del evaluador deja sonda pendiente y reanudación la recupera", () =>
        {
            // Muestra 3 (ids 0-3 = línea base + 3 LHS). El evaluador cancela y lanza OCE en la primera
            // sonda adaptativa (id 4), registrando la llamada antes de lanzar. La pausa deja el cursor
            // identificando la sonda pendiente; la reanudación la reintenta (id 4 duplicado en llamadas).
            // Paso continuo (step 0): garantiza que la primera sonda se evalúa (disparador determinista);
            // con rejilla de fabricación la sonda puede cuantizar al mejor y omitirse.
            var campaign = Campaign(3, 10, adaptive: true, seed: 4242, step: 0);
            var referenceRecorder = new Recorder(ScoreSum);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(!uninterrupted.Cancelled && uninterrupted.State.Phase == "done", "Referencia no terminó.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(ScoreSum, cts, adaptiveBoundary: 4, throwAtAdaptive: true);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Phase == "adaptive", $"La fase pausada debe ser 'adaptive', obtuvo '{paused.State.Phase}'.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count - 1,
                $"El cursor debe identificar la sonda pendiente: {paused.State.Cursor} != {paused.State.Proposals.Count - 1}.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 1,
                $"Presupuesto pausado esperado {campaign.SampleSize + 1}, obtuvo {paused.State.BudgetUsed}.");

            // Instancia independiente vía checkpoint JSON (corrección de la revisión OPT-02): la
            // reanudación debe reconstruir la transición exacta desde el estado persistido, no sobre
            // paused.State mutado (Run muta el checkpoint en sitio).
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.Cursor == paused.State.Cursor && reloaded.BudgetUsed == paused.State.BudgetUsed,
                "El checkpoint JSON perdió el cursor o el presupuesto de la sonda pendiente.");
            var resumedRecorder = new Recorder(ScoreSum);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            Assert(!resumed.Cancelled, "La ejecución reanudada no terminó.");
            // Comparación contractual completa: la sonda pendiente (id 4) se reintenta una sola vez y
            // el estado adaptativo completo (base/dimensión/pasos/activa/dirección/mejora), propuestas,
            // resultados, secuencia de llamadas y frente coinciden con la referencia ininterrumpida.
            // La llamada abortada (id 4) queda registrada en el pausado; el reintento está en
            // resumedCalls. Se compara excluyendo el intento abortado explícitamente registrado.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls.SkipLast(1).ToArray(), resumedRecorder.Calls, referenceRecorder.Calls);
            Assert(resumed.State.Cursor == resumed.State.Proposals.Count, "El cursor debe quedar sin pendiente tras reanudar.");
        });

        check("Design engine mejora persistida: AdaptiveBaseId se actualiza en el estado, no solo en locales", () =>
        {
            // Doble determinista: puntuación = id del candidato. Como MeanPower maximiza, cada sonda
            // adaptativa (id > muestra) domina a la mejor anterior → mejora garantizada e independiente
            // de los valores LHS. La mejora debe persistirse en state.AdaptiveBaseId (corrección OPT-02).
            // Paso continuo (step 0): la primera sonda adaptativa (id 5) se evalúa siempre, de modo que
            // la cancelación tras evaluarla es determinista (con rejilla puede cuantizar al mejor y omitirse).
            DesignEvaluation ScoreId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242, step: 0);
            // Referencia ininterrumpida para la comparación contractual completa.
            var referenceRecorder = new Recorder(ScoreId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(!uninterrupted.Cancelled && uninterrupted.State.Phase == "done", "Referencia no terminó.");

            using var cts = new CancellationTokenSource();
            // Cancela tras evaluar la primera sonda adaptativa (id 5 = muestra + 1): la mejora debe quedar persistida.
            var recorder = new Recorder(ScoreId, cts, adaptiveBoundary: 5);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.AdaptiveBaseId > campaign.SampleSize,
                $"La base adaptativa persistida debe superar la muestra ({paused.State.AdaptiveBaseId} <= {campaign.SampleSize}): la mejora no se persistió.");
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveBaseId == paused.State.AdaptiveBaseId, "El checkpoint perdió la base adaptativa persistida.");
            // Comparación contractual: checkpoint/recarga/continuación vs ejecución ininterrumpida
            // (cursor, presupuesto, fase, estado adaptativo completo, propuestas, resultados, llamadas y frente).
            var resumedRecorder = new Recorder(ScoreId);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
        });

        check("Design engine cuantización: sondas adaptativas caen en la rejilla de fabricación", () =>
        {
            // Doble NegId: puntuación = −id, así la línea base (id 0, spark 20) es siempre la mejor
            // (independiente de la semilla). La sonda +2.5 desde spark 20 → 22.5 → cuantiza a 25 (paso 5).
            // Sin la corrección OPT-02 la sonda sería 22.5 (fuera de rejilla).
            DesignEvaluation NegId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = Campaign(3, 10, adaptive: true, seed: 4242, step: 5);
            var recorder = new Recorder(NegId);
            var run = DesignEngine.Run(campaign, recorder);
            Assert(!run.Cancelled, "Ejecución cancelada inesperadamente.");
            // La primera sonda adaptativa (id 4) debe cuantizar a 25, no a 22.5.
            Assert(run.State.Proposals.Count > 4, "No se emitió ninguna sonda adaptativa.");
            Assert(run.State.Proposals[4][0] == 25,
                $"La sonda +2.5 desde spark 20 debe cuantizar a 25, obtuvo {run.State.Proposals[4][0]:R}.");
            // Toda propuesta debe estar en la rejilla {10,15,20,25,30}.
            foreach (var proposal in run.State.Proposals)
                Assert(proposal[0] >= 10 && proposal[0] <= 30 && (proposal[0] - 10) % 5 == 0,
                    $"Propuesta fuera de rejilla: {proposal[0]:R}.");
        });

        check("Design engine pausa multidimensional: dirección y mejora persistidas, reanudación sin repetir la sonda positiva", () =>
        {
            // Campaña de dos parámetros (avance + compresión), paso continuo. Doble ScoreId: puntuación
            // = id, así toda sonda adaptativa domina a la mejor anterior (mejora garantizada e
            // independiente de los valores LHS). El presupuesto agota la ejecución de forma determinista.
            var campaign = TwoParamCampaign(3, 12, seed: 4242);
            var referenceRecorder = new Recorder(ScoreId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");
            // La referencia debe haber cubierto más de una dimensión (avance y compresión).
            Assert(referenceRecorder.Ids.Count > campaign.SampleSize + 2,
                $"La referencia debe emitir sondas en ambas dimensiones: {referenceRecorder.Ids.Count} llamadas.");

            // Pausa tras evaluar la primera sonda adaptativa (id = muestra+1, dirección +): mejora
            // positiva confirmada y sonda negativa aún no emitida (frontera exacta del defecto OPT-02).
            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(ScoreId, cts, adaptiveBoundary: campaign.SampleSize + 1);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Phase == "adaptive", $"La fase pausada debe ser 'adaptive', obtuvo '{paused.State.Phase}'.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count,
                "La pausa debe quedar entre sondas (sin pendiente): la cancelación es en la frontera inmediata.");
            Assert(paused.State.AdaptiveBaseId > campaign.SampleSize,
                $"La mejora positiva debe persistirse: base {paused.State.AdaptiveBaseId} <= muestra {campaign.SampleSize}.");
            Assert(paused.State.AdaptiveSign == -1,
                $"La dirección persistida debe ser negativa tras la sonda positiva: {paused.State.AdaptiveSign}.");
            Assert(paused.State.AdaptiveImproved, "La mejora acumulada de la pasada debe persistirse.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveSign == -1 && reloaded.AdaptiveImproved && reloaded.AdaptiveBaseId == paused.State.AdaptiveBaseId,
                "El checkpoint JSON perdió dirección, mejora o base persistidas.");
            var resumedRecorder = new Recorder(ScoreId);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
            // El defecto corregido: la reanudación no vuelve a invocar la sonda positiva ya evaluada.
            Assert(!resumedRecorder.Ids.Contains(campaign.SampleSize + 1),
                $"La reanudación repitió la sonda positiva {campaign.SampleSize + 1}: {string.Join(",", resumedRecorder.Ids)}.");
        });

        check("Design engine pausa multidimensional por excepción: sonda negativa pendiente conserva dirección y presupuesto", () =>
        {
            // Dos parámetros, paso continuo. Doble NegId (puntuación = −id): la sonda positiva no mejora
            // (id mayor = peor) y la negativa se emite como vector nuevo (no coincide con el mejor
            // anterior). El evaluador cancela y lanza OCE en la segunda sonda adaptativa (id = muestra+2,
            // dirección −). La reanudación evalúa la pendiente una sola vez y cierra la pasada sin
            // reiniciar la dimensión ni repetir la sonda positiva.
            // Nota: con un doble que mejora en la sonda positiva, la sonda negativa coincide con el vector
            // del mejor anterior y cae en caché (sin evaluación); por eso este caso usa NegId.
            DesignEvaluation NegId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(NegId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(NegId, cts, adaptiveBoundary: campaign.SampleSize + 2, throwAtAdaptive: true);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count - 1,
                $"El cursor debe identificar la sonda negativa pendiente: {paused.State.Cursor} != {paused.State.Proposals.Count - 1}.");
            Assert(paused.State.AdaptiveSign == -1,
                $"La dirección pendiente debe ser negativa: {paused.State.AdaptiveSign}.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 2,
                $"Presupuesto pausado esperado {campaign.SampleSize + 2}, obtuvo {paused.State.BudgetUsed}.");

            var resumedRecorder = new Recorder(NegId);
            // Instancia independiente vía checkpoint JSON (no se reanuda sobre paused.State mutado):
            // la reanudación debe reconstruir la transición exacta desde el estado persistido.
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveSign == -1 && reloaded.BudgetUsed == paused.State.BudgetUsed,
                "El checkpoint JSON perdió dirección o presupuesto de la sonda pendiente.");
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            Assert(!resumed.Cancelled, "La ejecución reanudada no terminó.");
            // Comparación contractual completa: la sonda pendiente (id muestra+2) se reintenta una sola
            // vez y el estado adaptativo completo (dirección, mejora, base, pasos, dimensión), propuestas,
            // resultados, secuencia de llamadas y frente coinciden con la referencia ininterrumpida.
            // La llamada abortada queda registrada en el pausado; el reintento está en resumedCalls.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls.SkipLast(1).ToArray(), resumedRecorder.Calls, referenceRecorder.Calls);
            Assert(resumed.State.BudgetUsed == campaign.MaximumEvaluations,
                $"Presupuesto reanudado esperado {campaign.MaximumEvaluations}, obtuvo {resumed.State.BudgetUsed}.");
        });

        check("Design engine agotamiento desde sonda pendiente: dirección, mejora, base, pasos y dimensión idénticos a la referencia (regresión OPT-02)", () =>
        {
            // Frontera demostrada del defecto: una sonda pendiente por OCE consume la última evaluación.
            // La ejecución ininterrumpida ejecuta Exhaust y sale ANTES de avanzar la dirección; la ruta
            // pendiente debe hacer exactamente lo mismo (transición posterior unificada).
            // Presupuesto 6: LHS 4 (línea base + 3 muestras) + sonda positiva id 4 + sonda negativa id 5.
            // Doble NegId (puntuación = −id): ninguna sonda mejora, por lo que la negativa es vector nuevo
            // (no caché) y la mejora acumulada queda false en ambas direcciones de la pasada.
            DesignEvaluation NegId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 6, seed: 4242);
            var referenceRecorder = new Recorder(NegId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");
            Assert(referenceRecorder.Ids.Count == 6,
                $"La referencia debe evaluar exactamente 6 candidatos, obtuvo {referenceRecorder.Ids.Count}.");

            // Pausa con OCE en la sonda negativa (id muestra+2), dejando exactamente una evaluación restante.
            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(NegId, cts, adaptiveBoundary: campaign.SampleSize + 2, throwAtAdaptive: true);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count - 1,
                $"El cursor debe identificar la sonda negativa pendiente: {paused.State.Cursor} != {paused.State.Proposals.Count - 1}.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 2,
                $"Presupuesto pausado esperado {campaign.SampleSize + 2}, obtuvo {paused.State.BudgetUsed}.");
            Assert(campaign.MaximumEvaluations - paused.State.BudgetUsed == 1,
                "Debe quedar exactamente una evaluación restante para la sonda pendiente.");
            Assert(paused.State.AdaptiveSign == -1,
                $"La dirección pendiente debe ser negativa: {paused.State.AdaptiveSign}.");

            // Recarga JSON en instancia independiente y reanudación: la pendiente agota el presupuesto.
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            var resumedRecorder = new Recorder(NegId);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            Assert(resumed.State.BudgetExhausted, "La reanudación debe agotar el presupuesto.");
            // Comparación completa contra la referencia: dirección, mejora, base, pasos, dimensión,
            // propuestas, resultados, secuencia de llamadas y frente. Antes de la corrección la ruta
            // pendiente avanzaba la dirección (y reducía paso/avanzaba dimensión) tras agotar.
            // La llamada abortada (id muestra+2) queda registrada en el pausado; el reintento está en
            // resumedCalls. Se compara excluyendo el intento abortado explícitamente registrado.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls.SkipLast(1).ToArray(), resumedRecorder.Calls, referenceRecorder.Calls);
            Assert(resumed.State.AdaptiveSign == -1,
                $"Tras agotar desde la pendiente la dirección no debe avanzar: {resumed.State.AdaptiveSign}.");
            Assert(!resumed.State.AdaptiveImproved, "La pasada sin mejora no debe registrar mejora acumulada.");
        });

        check("Design engine OCE en sonda positiva: sonda pendiente positiva se recupera y coincide con la referencia", () =>
        {
            // Cancelación con OCE en la primera sonda adaptativa (id muestra+1, dirección +): la sonda
            // queda pendiente con la dirección positiva persistida; la reanudación la evalúa una sola vez.
            DesignEvaluation NegId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(NegId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(NegId, cts, adaptiveBoundary: campaign.SampleSize + 1, throwAtAdaptive: true);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count - 1,
                $"El cursor debe identificar la sonda positiva pendiente: {paused.State.Cursor} != {paused.State.Proposals.Count - 1}.");
            Assert(paused.State.AdaptiveSign == 1,
                $"La dirección pendiente debe seguir siendo positiva: {paused.State.AdaptiveSign}.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 1,
                $"Presupuesto pausado esperado {campaign.SampleSize + 1}, obtuvo {paused.State.BudgetUsed}.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            var resumedRecorder = new Recorder(NegId);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            // La llamada abortada (id muestra+1) queda registrada en el pausado; el reintento está en
            // resumedCalls. Se compara excluyendo el intento abortado explícitamente registrado.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls.SkipLast(1).ToArray(), resumedRecorder.Calls, referenceRecorder.Calls);
        });

        check("Design engine mejora negativa: pausa tras pasada con mejora de la sonda negativa persiste la nueva base", () =>
        {
            // Doble LowSparkScore (puntuación = −avance): la sonda positiva desde el mejor LHS no
            // mejora (avance mayor = peor) y la negativa sí (avance menor = mejor). La pasada se cierra
            // con mejora: el paso NO se reduce y la base pasa a la sonda negativa (corrección de la
            // revisión OPT-02: antes no había pausa tras una mejora obtenida por la sonda negativa).
            DesignEvaluation LowSparkScore(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Values[0] }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(LowSparkScore);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");
            Assert(referenceRecorder.Ids.Count == campaign.MaximumEvaluations,
                $"La referencia debe evaluar exactamente {campaign.MaximumEvaluations} candidatos, obtuvo {referenceRecorder.Ids.Count}.");

            using var cts = new CancellationTokenSource();
            // Cancela tras evaluar la sonda negativa (id muestra+2): la mejora queda en la base y la
            // pasada se cierra sin reducción de paso (indicador reiniciado al cerrar).
            var recorder = new Recorder(LowSparkScore, cts, adaptiveBoundary: campaign.SampleSize + 2);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.AdaptiveBaseId == campaign.SampleSize + 2,
                $"La mejora de la sonda negativa debe persistirse en la base: {paused.State.AdaptiveBaseId} != {campaign.SampleSize + 2}.");
            Assert(paused.State.AdaptiveDimension == 1,
                $"La dimensión debe avanzar tras la pasada con mejora: {paused.State.AdaptiveDimension} != 1.");
            Assert(paused.State.AdaptiveSteps[0] == (campaign.Parameters[0].Maximum - campaign.Parameters[0].Minimum) / 8,
                $"Una pasada con mejora no reduce el paso: {paused.State.AdaptiveSteps[0]:R}.");
            Assert(!paused.State.AdaptiveImproved, "El indicador se reinicia al cerrar la pasada con mejora.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveBaseId == campaign.SampleSize + 2,
                "El checkpoint JSON perdió la base actualizada por la mejora negativa.");
            var resumedRecorder = new Recorder(LowSparkScore);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
        });

        check("Design engine OCE en sonda negativa con mejora: el reintento actualiza base y trayectoria (regresión OPT-02)", () =>
        {
            // Doble LowSparkScore con OCE en la sonda negativa (id muestra+2, dirección −): la mejora
            // aún no está registrada (la sonda está pendiente). El reintento de la reanudación debe
            // registrarla (base = sonda negativa, pasada sin reducción de paso); si no, los pasos y la
            // dimensión divergirían de la referencia y el comparador completo fallaría. Las pruebas OCE
            // anteriores usaban NegId, donde el reintento nunca mejora (corrección de la revisión).
            DesignEvaluation LowSparkScore(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Values[0] }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(LowSparkScore);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");
            Assert(referenceRecorder.Ids.Count == campaign.MaximumEvaluations,
                $"La referencia debe evaluar exactamente {campaign.MaximumEvaluations} candidatos, obtuvo {referenceRecorder.Ids.Count}.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(LowSparkScore, cts, adaptiveBoundary: campaign.SampleSize + 2, throwAtAdaptive: true);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count - 1,
                $"El cursor debe identificar la sonda negativa pendiente: {paused.State.Cursor} != {paused.State.Proposals.Count - 1}.");
            Assert(paused.State.AdaptiveSign == -1,
                $"La dirección pendiente debe seguir siendo negativa: {paused.State.AdaptiveSign}.");
            Assert(paused.State.AdaptiveBaseId != campaign.SampleSize + 2,
                $"La mejora de la pendiente no debe estar registrada antes del reintento: base {paused.State.AdaptiveBaseId}.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 2,
                $"Presupuesto pausado esperado {campaign.SampleSize + 2}, obtuvo {paused.State.BudgetUsed}.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveSign == -1 && reloaded.BudgetUsed == paused.State.BudgetUsed,
                "El checkpoint JSON perdió dirección o presupuesto de la sonda pendiente.");
            var resumedRecorder = new Recorder(LowSparkScore);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            Assert(!resumed.Cancelled, "La ejecución reanudada no terminó.");
            // La llamada abortada (id muestra+2) queda registrada en el pausado; el reintento está en
            // resumedCalls. Se compara excluyendo el intento abortado explícitamente registrado.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls.SkipLast(1).ToArray(), resumedRecorder.Calls, referenceRecorder.Calls);
            Assert(resumedRecorder.Ids.Contains(campaign.SampleSize + 2),
                $"El reintento debe evaluar la sonda negativa pendiente: {string.Join(",", resumedRecorder.Ids)}.");
        });

        check("Design engine pausa tras pasada sin mejora: reanudación conserva reducción de paso y avance de dimensión", () =>
        {
            // Pausa (token, sin excepción) tras cerrar la pasada completa (doble NegId: la sonda
            // positiva y la negativa NO mejoran). La cancelación se detecta en la frontera de la
            // siguiente sonda, después de que la transición de cierre se aplicó: paso reducido a la
            // mitad, dimensión avanzada e indicador reiniciado. La reanudación debe continuar desde
            // la nueva dimensión con el paso reducido, sin volver a reducirla (corrección de la
            // revisión OPT-02: antes la pausa caía antes de la sonda negativa y de la transición).
            DesignEvaluation NegId(DesignCandidate c) => new(
                c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { -c.Id }, DesignFeasibility.Ok, null, 0);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(NegId);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");
            // La referencia debe haber cubierto ambas dimensiones (avance y compresión).
            Assert(referenceRecorder.Ids.Count > campaign.SampleSize + 2,
                $"La referencia debe emitir sondas en ambas dimensiones: {referenceRecorder.Ids.Count} llamadas.");

            using var cts = new CancellationTokenSource();
            // Cancela tras evaluar la sonda negativa (id muestra+2): la pasada de la dimensión 0 queda
            // cerrada y su transición aplicada cuando la pausa se hace efectiva.
            var recorder = new Recorder(NegId, cts, adaptiveBoundary: campaign.SampleSize + 2);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            Assert(paused.State.Cursor == paused.State.Proposals.Count,
                "La pausa debe quedar entre sondas (sin pendiente): la cancelación es en la frontera inmediata.");
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 3,
                $"Presupuesto pausado esperado {campaign.SampleSize + 3} (línea base + muestra + 2 sondas), obtuvo {paused.State.BudgetUsed}.");
            Assert(!paused.State.AdaptiveImproved, "La pasada sin mejora no debe registrar mejora acumulada.");
            Assert(paused.State.AdaptiveDimension == 1,
                $"La dimensión debe haber avanzado tras cerrar la pasada: {paused.State.AdaptiveDimension} != 1.");
            Assert(paused.State.AdaptiveSteps[0] == (campaign.Parameters[0].Maximum - campaign.Parameters[0].Minimum) / 16,
                $"El paso de la dimensión cerrada debe quedar reducido a la mitad: {paused.State.AdaptiveSteps[0]:R}.");
            Assert(paused.State.AdaptiveSign == 1,
                $"La dirección debe volver a positiva al cerrar la pasada: {paused.State.AdaptiveSign}.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.AdaptiveDimension == 1 && reloaded.AdaptiveSign == 1 && !reloaded.AdaptiveImproved,
                "El checkpoint JSON perdió la transición de cierre de pasada.");
            var resumedRecorder = new Recorder(NegId);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            // Comparación completa: la reanudación continúa en la dimensión 1 con el paso reducido;
            // no vuelve a reducir el paso de la dimensión 0 ni reinicia la pasada.
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
        });

        check("Design engine puntuaciones no finitas: pausa, recarga JSON y continuación con NaN e infinitos (regresión OPT-02)", () =>
        {
            // Defecto demostrado de persistencia: Classify admite y clasifica evaluaciones Completed
            // con puntuaciones NaN/Inf, y Append las copiaba sin normalizar; el veredicto JSON
            // predeterminado rechaza NaN/Inf, por lo que una pausa tras NonFiniteObjective producía un
            // checkpoint no guardable por el propio mecanismo de las pruebas. Con la normalización a
            // ausencia (clasificación conservada), el ciclo pausa → serialización → recarga
            // independiente → continuación debe funcionar para NaN y ambos infinitos.
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            foreach (var bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                // La primera sonda adaptativa (id muestra+1) devuelve una puntuación no finita; el
                // resto usa ScoreSum (suma de valores, siempre factible y finita).
                DesignEvaluation NonFiniteProbe(DesignCandidate c) => c.Id == campaign.SampleSize + 1
                    ? new DesignEvaluation(c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                        new double?[] { bad }, DesignFeasibility.Ok, null, 0)
                    : ScoreSum(c);

                var referenceRecorder = new Recorder(NonFiniteProbe);
                var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
                Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                    $"La referencia debe agotar el presupuesto y terminar (puntuación {bad}).");
                Assert(referenceRecorder.Ids.Count == campaign.MaximumEvaluations,
                    $"La referencia debe evaluar exactamente {campaign.MaximumEvaluations} candidatos, obtuvo {referenceRecorder.Ids.Count}.");

                using var cts = new CancellationTokenSource();
                var recorder = new Recorder(NonFiniteProbe, cts, adaptiveBoundary: campaign.SampleSize + 1);
                var paused = DesignEngine.Run(campaign, recorder, cts.Token);
                Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
                var record = paused.State.Results.FirstOrDefault(r => r.CandidateId == campaign.SampleSize + 1);
                Assert(record is not null && record.Status == StudyStatus.Completed && record.Feasible &&
                    record.Scores.Length == 1 && !record.Scores[0].HasValue,
                    $"La puntuación no finita debe persistirse normalizada a ausencia con su estado (puntuación {bad}).");

                // Serialización con el veredicto JSON predeterminado: antes de la corrección lanzaba
                // (NaN/Inf no serializables); ahora el checkpoint es guardable y recargable.
                string json = JsonSerializer.Serialize(paused.State);
                var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
                Assert(reloaded.Results.First(r => r.CandidateId == campaign.SampleSize + 1).Scores[0] is null,
                    "El checkpoint JSON perdió la normalización de la puntuación no finita.");

                var resumedRecorder = new Recorder(NonFiniteProbe);
                var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
                AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
                // La clasificación se conserva a través del checkpoint y la inválida queda fuera del frente.
                var resumedEval = resumed.Evaluations.First(e => e.CandidateId == campaign.SampleSize + 1);
                Assert(resumedEval.Outcome == DesignOutcome.NonFiniteObjective,
                    $"La clasificación NonFiniteObjective debe conservarse tras recarga (puntuación {bad}).");
                Assert(!resumed.ParetoFront.Contains(campaign.SampleSize + 1),
                    "La evaluación no finita entró al frente Pareto.");
            }
        });

        check("Design engine candidato inválido en sonda: pausa tras evaluación inválida y reanudación idéntica", () =>
        {
            // La primera sonda adaptativa (id muestra+1) devuelve NonConverged: consume presupuesto, no
            // mejora y queda clasificada inválida. La pausa tras esa evaluación y la reanudación deben
            // coincidir con la referencia en estado adaptativo completo, propuestas, resultados y frente.
            DesignEvaluation InvalidFirstProbe(DesignCandidate c) => c.Id == 4
                ? new DesignEvaluation(c.Id, StudyStatus.NonConverged, Array.Empty<StudyPoint>(),
                    new double?[] { null }, DesignFeasibility.Ok, null, 0)
                : ScoreSum(c);
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            var referenceRecorder = new Recorder(InvalidFirstProbe);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(uninterrupted.BudgetExhausted && uninterrupted.State.Phase == "done",
                "La referencia debe agotar el presupuesto y terminar.");

            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(InvalidFirstProbe, cts, adaptiveBoundary: campaign.SampleSize + 1);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada no reportó cancelación.");
            // La evaluación inválida cuenta en el presupuesto y se persiste con su estado.
            Assert(paused.State.BudgetUsed == campaign.SampleSize + 2,
                $"Las evaluaciones inválidas deben consumir presupuesto: {paused.State.BudgetUsed} != {campaign.SampleSize + 2}.");
            var invalidRecord = paused.State.Results.FirstOrDefault(r => r.CandidateId == campaign.SampleSize + 1);
            Assert(invalidRecord is not null && invalidRecord.Status == StudyStatus.NonConverged,
                "La evaluación inválida de la sonda no se persistió con su estado.");

            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            var resumedRecorder = new Recorder(InvalidFirstProbe);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, recorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);
            Assert(resumed.ParetoFront.All(id => id != campaign.SampleSize + 1),
                "El candidato inválido entró al frente Pareto.");
        });

        check("Design engine restricciones no finitas: NaN/Inf rechazan y excluyen del frente", () =>
        {
            // Punto de referencia con valores finitos; se altera un campo por vez con NaN/Inf.
            StudyPoint Point(double pressure, double temperature, double power) =>
                new(1000, power, power, 10, .8, .001, 100, pressure, temperature, 1, 0, 0, 0);
            var finite = new[] { Point(1e6, 1500, 5000) };
            // Control: observaciones finitas → factible.
            var ok = DesignConstraintSet.Evaluate(new[]
            {
                new DesignConstraint("p", DesignConstraintKind.MaxPeakPressurePa, 2e6, true),
                new DesignConstraint("t", DesignConstraintKind.MaxPeakTemperatureK, 2000, false),
                new DesignConstraint("w", DesignConstraintKind.MinMeanPowerW, 1000, false)
            }, finite);
            Assert(ok.Feasible, "Observaciones finitas no son factibles.");
            // NaN en presión (dura) → rechaza.
            var nanPressure = DesignConstraintSet.Evaluate(new[]
            {
                new DesignConstraint("p", DesignConstraintKind.MaxPeakPressurePa, 2e6, true)
            }, new[] { Point(double.NaN, 1500, 5000) });
            Assert(!nanPressure.Feasible, "NaN en presión dura no rechaza.");
            // Inf en temperatura (blanda) → rechaza (falla cerrada, independientemente de la dureza).
            var infTemp = DesignConstraintSet.Evaluate(new[]
            {
                new DesignConstraint("t", DesignConstraintKind.MaxPeakTemperatureK, 2000, false)
            }, new[] { Point(1e6, double.PositiveInfinity, 5000) });
            Assert(!infTemp.Feasible, "Inf en temperatura blanda no rechaza (falla cerrada).");
            // NaN en potencia media (blanda, MinMeanPowerW) → rechaza.
            var nanPower = DesignConstraintSet.Evaluate(new[]
            {
                new DesignConstraint("w", DesignConstraintKind.MinMeanPowerW, 1000, false)
            }, new[] { Point(1e6, 1500, double.NaN) });
            Assert(!nanPower.Feasible, "NaN en potencia blanda no rechaza (falla cerrada).");
            // Violación blanda finita → factible pero con violación registrada.
            var softBreach = DesignConstraintSet.Evaluate(new[]
            {
                new DesignConstraint("w", DesignConstraintKind.MinMeanPowerW, 6000, false)
            }, new[] { Point(1e6, 1500, 5000) });
            Assert(softBreach.Feasible && softBreach.Violations.Count == 1,
                "Violación blanda finita debe ser factible con violación registrada.");
            // Exclusión del frente: una evaluación no factible no es elegible ni entra al frente Pareto.
            var objectives = new[] { new StudyObjective(ObjectiveKind.MeanPower) };
            var infeasibleEval = new DesignEvaluation(0, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { 5000 }, new DesignFeasibility(false, new[] { new DesignViolation("p", double.NaN, 2e6) }), null, 0);
            Assert(!infeasibleEval.Eligible, "Evaluación no factible marcada elegible.");
            var front = DesignEngine.ParetoFront(objectives, new[] { infeasibleEval });
            Assert(front.Count == 0, "Evaluación no factible entró al frente Pareto.");
        });
    }
}