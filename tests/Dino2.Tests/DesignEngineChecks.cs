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
    private static DesignCampaign Campaign(int sampleSize, int budget, bool adaptive, long seed = 12345,
        IReadOnlyList<DesignConstraint>? constraints = null) => new(
        "test", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
        new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, 5) },
        new[] { new StudyObjective(ObjectiveKind.MeanPower) },
        constraints ?? Array.Empty<DesignConstraint>(), seed, sampleSize, budget, adaptive);

    // Doble determinista: puntuación = suma de valores (función pura del candidato), siempre factible.
    private static DesignEvaluation ScoreSum(DesignCandidate c) => new(
        c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
        new double?[] { c.Values.Sum() }, DesignFeasibility.Ok, null, 0);

    private sealed class Recorder : IDesignEvaluator
    {
        public List<double[]> Calls { get; } = new();
        private readonly Func<DesignCandidate, DesignEvaluation> factory;
        private readonly CancellationTokenSource? source;
        private readonly int cancelAt;

        public Recorder(Func<DesignCandidate, DesignEvaluation> factory, CancellationTokenSource? source = null, int cancelAt = -1)
        { this.factory = factory; this.source = source; this.cancelAt = cancelAt; }

        public DesignEvaluation Evaluate(DesignCandidate candidate, CancellationToken cancellation)
        {
            Calls.Add(candidate.Values);
            var result = factory(candidate);
            // Cancela después de la evaluación cancelAt-ésima y devuelve: la pausa ocurre en la frontera siguiente.
            if (cancelAt >= 0 && Calls.Count >= cancelAt) source?.Cancel();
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

        check("Design engine presupuesto: no excede el tope y reanudar tras agotar no evalúa de más", () =>
        {
            var campaign = Campaign(2, 3, adaptive: false, seed: 99);
            var recorder = new Recorder(ScoreSum);
            var run = DesignEngine.Run(campaign, recorder);
            Assert(run.State.BudgetUsed <= campaign.MaximumEvaluations, $"Presupuesto excedido: {run.State.BudgetUsed} > {campaign.MaximumEvaluations}");
            // Cada consumo de presupuesto corresponde a una llamada al evaluador; la deduplicación no llama ni consume.
            Assert(recorder.Calls.Count == run.State.BudgetUsed, "Las llamadas del doble deben igualar el presupuesto consumido.");
            Assert(run.State.Phase == "done", "La búsqueda no terminó.");
            int before = recorder.Calls.Count;
            var resumed = DesignEngine.Run(campaign, recorder, default, run.State);
            Assert(recorder.Calls.Count == before, "Reanudar produjo evaluaciones extra.");
            Assert(resumed.State.BudgetUsed == run.State.BudgetUsed, "Reanudar cambió el presupuesto consumido.");
            Assert(resumed.State.Cursor == run.State.Cursor, "Reanudar movió el cursor.");
            if (run.State.BudgetUsed == campaign.MaximumEvaluations)
                Assert(run.BudgetExhausted, "Presupuesto al tope sin marcar agotamiento.");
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
    }
}