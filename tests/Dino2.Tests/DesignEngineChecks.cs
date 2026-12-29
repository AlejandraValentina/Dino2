using System.Text.Json;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;
using Dino2.Storage;

/// <summary>
/// Comprobaciones deterministas del núcleo de optimización de diseño (OPT-02, Core sin solver
/// para el coordinador; una integración con el simulador 4T real). Usa un doble controlado para
/// verificar presupuesto, pausa/reanudación y clasificación sin latencia ni orden de terminación.
/// </summary>
public static class DesignEngineChecks
{
    private static void Assert(bool c, string m) { if (!c) throw new Exception(m); }
    private static void Near(double a, double e, double tol, string m) =>
        Assert(Math.Abs(a - e) <= tol, $"{m}: {a:R} != {e:R} (tol {tol:R})");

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

    // Doble determinista de revalidación (OPT-04): implementa IScaledDesignEvaluator con una fábrica
    // de puntos por (id, escala); null = lado no completado (Inadmissible con motivo fijo). Las
    // puntuaciones las calcula el coordinador desde los puntos: no reutiliza puntuaciones de campaña.
    private sealed class ScaledDouble : IScaledDesignEvaluator
    {
        public List<(int Id, int Scale)> Calls { get; } = new();
        private readonly Func<int, int, StudyPoint?> point;
        private readonly int throwAtScale; // escala en la que lanza ArgumentException (0 = nunca)

        public ScaledDouble(Func<int, int, StudyPoint?> point, int throwAtScale = 0)
        { this.point = point; this.throwAtScale = throwAtScale; }

        public DesignEvaluation EvaluateAtScale(DesignCandidate candidate, int scale, CancellationToken cancellation)
        {
            Calls.Add((candidate.Id, scale));
            if (scale == throwAtScale)
                throw new ArgumentException("El paso angular necesario queda por debajo del límite del solver.");
            var p = point(candidate.Id, scale);
            return p is null
                ? new DesignEvaluation(candidate.Id, StudyStatus.Inadmissible, Array.Empty<StudyPoint>(),
                    Array.Empty<double?>(), new DesignFeasibility(false, Array.Empty<DesignViolation>()), "fuera de dominio", 0)
                : new DesignEvaluation(candidate.Id, StudyStatus.Completed, new[] { p }, Array.Empty<double?>(),
                    DesignFeasibility.Ok, null, 0);
        }
    }

    // Punto de potencia: MeanPower de un solo punto = BrakePowerW (Average con 1 punto devuelve la muestra).
    private static StudyPoint PowerPoint(double watts) =>
        new(1000, watts, watts, watts, 1, 1, watts, 1, 1, 1, 0, 0, 0);

    // Punto de BSFC: con rpm=1000 y 2 vueltas/ciclo, BSFC = 3e10·fuel/power → fuel = bsfc·power/3e10.
    private static StudyPoint BsfcPoint(double bsfc)
    {
        const double power = 1e5;
        return new(1000, power, power, power, 1, bsfc * power / 3e10, power, 1, 1, 1, 0, 0, 0);
    }

    public static void Register(Action<string, Action> check)
    {
        check("Design 4T checkpoint atomically preserves campaign definition and deterministic continuation", () =>
        {
            var basis = FourStrokeConfiguration.Example with { Speeds = new RpmRange(1000, 2000, 500) };
            var intake = new CamLobeDesign { MaximumValveLiftM = basis.IntakeValve.MaximumLiftM,
                DurationCrankDeg = basis.IntakeValve.ClosesDeg - basis.IntakeValve.OpensDeg,
                CenterCrankDeg = (basis.IntakeValve.OpensDeg + basis.IntakeValve.ClosesDeg) / 2 };
            var exhaust = new CamLobeDesign { MaximumValveLiftM = basis.ExhaustValve.MaximumLiftM,
                DurationCrankDeg = basis.ExhaustValve.ClosesDeg - basis.ExhaustValve.OpensDeg,
                CenterCrankDeg = (basis.ExhaustValve.OpensDeg + basis.ExhaustValve.ClosesDeg) / 2 };
            var parameter = FourStrokeDesignParameters.Create(FourStrokeDesignParameters.StudyPrefix + StudyParameter.Compression,
                basis, intake, exhaust, 9, 12, 1);
            var campaign = FourStrokeCamCampaign.Create("checkpoint-test", basis, [parameter],
                [new StudyObjective(ObjectiveKind.MeanPower)], [], 7126, 2, 8, adaptiveProbe: false);
            var initial = DesignEngine.Run(campaign, new Recorder(ScoreSum));
            string path = Path.Combine(Path.GetTempPath(), "Dino2-design-campaign-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                FourStrokeDesignCampaignFile.Save(path, campaign, initial.State, intake, exhaust);
                var loaded = FourStrokeDesignCampaignFile.Load(path);
                Assert(loaded.Campaign.CampaignHash == campaign.CampaignHash && loaded.State.CampaignHash == campaign.CampaignHash &&
                    loaded.Campaign.Parameters.Single().Id == parameter.Id && loaded.Campaign.Base == campaign.Base,
                    "The reloaded checkpoint lost stable campaign inputs.");
                var resumed = DesignEngine.Run(loaded.Campaign, new Recorder(ScoreSum), default, loaded.State);
                Assert(!resumed.Cancelled && resumed.State.Phase == "done" && resumed.State.BudgetUsed == initial.State.BudgetUsed &&
                    resumed.ParetoFront.SequenceEqual(initial.ParetoFront), "Continuation differs after atomic save/load.");
                string json = File.ReadAllText(path).Replace(campaign.CampaignHash, new string('0', 64), StringComparison.Ordinal);
                File.WriteAllText(path, json);
                try { FourStrokeDesignCampaignFile.Load(path); throw new Exception("A campaign hash mismatch was accepted."); }
                catch (InvalidDataException) { }
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        });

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

        check("Design engine sensibilidad: pendientes y coeficiente lineal sobre función conocida", () =>
        {
            // Función lineal conocida: score = 2·valor sobre el rango editable [10,30] del avance.
            // Base (id 0) + 8 muestras: todas elegibles, valores distintos y puntuaciones finitas.
            var campaign = Campaign(8, 9, adaptive: false);
            double[][] values = { new double[] { 15.0 }, new double[] { 10 }, new double[] { 12 }, new double[] { 14 }, new double[] { 16 },
                new double[] { 18 }, new double[] { 20 }, new double[] { 22 }, new double[] { 24 } };
            var evaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { 2 * v[0] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var sensitivity = DesignInsights.Sensitivity(campaign, evaluations, values);
            Assert(sensitivity.Count == 1, $"Se esperaba un parámetro sensible, obtuvo {sensitivity.Count}.");
            var s = sensitivity[0];
            Assert(s.ParameterId == "Spark", $"Parámetro esperado Spark, obtuvo {s.ParameterId}.");
            Near(s.MinimumSlope, 2, 1e-12, "Pendiente mínima");
            Near(s.MaximumSlope, 2, 1e-12, "Pendiente máxima");
            Near(s.SlopeRange, 0, 1e-12, "Rango de pendientes");
            Near(s.LinearCoefficient, 2, 1e-12, "Coeficiente lineal");
            Near(s.NormalizedCoefficient, 40, 1e-9, "Coeficiente normalizado (2 × rango 20)");
            Assert(s.Pairs == 36 && s.Samples == 9, $"Pares/muestras esperados 36/9, obtuvo {s.Pairs}/{s.Samples}.");
            // Regresión revisión OPT-03 (contrato unificado): en minimización el coeficiente se
            // ajusta sobre la preferencia (−score) y el signo se invierte; las pendientes |Δ| no cambian.
            var minimizing = new DesignCampaign("test-min-sens", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
                new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, 0) },
                new[] { new StudyObjective(ObjectiveKind.MinimumBsfc) },
                Array.Empty<DesignConstraint>(), 12345, 3, 4, false);
            double[][] minValues = { new double[] { 15.0 }, new double[] { 10 }, new double[] { 30 }, new double[] { 20 } };
            double[] minScores = { 30, 20, 60, 40 }; // score = 2·valor crudo
            var minEvaluations = minValues.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { minScores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var minSensitivity = DesignInsights.Sensitivity(minimizing, minEvaluations, minValues);
            Assert(minSensitivity.Count == 1, $"Se esperaba un parámetro sensible minimizador, obtuvo {minSensitivity.Count}.");
            Near(minSensitivity[0].LinearCoefficient, -2, 1e-12, "Coeficiente sobre la preferencia (minimización invierte el signo)");
            Near(minSensitivity[0].NormalizedCoefficient, -40, 1e-9, "Coeficiente normalizado minimizador (−2 × rango 20)");
            Near(minSensitivity[0].MinimumSlope, 2, 1e-12, "Pendiente mínima (|Δ| conserva el signo físico)");
            Assert(minSensitivity[0].Samples == 4, $"Muestras minimizador esperadas 4, obtuvo {minSensitivity[0].Samples}.");
        });

        check("Design engine sensibilidad: no elegibles y refinamiento adaptativo excluidos; parámetro sin variación omitido", () =>
        {
            // Muestra inicial (ids 0-3) + un refinamiento adaptativo (id 4). Solo las elegibles de la
            // muestra inicial entran: la infeasible, la de puntuación NaN y el refinamiento se excluyen.
            // El parámetro Compression constante en la muestra queda sin pendientes (omitido).
            var campaign = TwoParamCampaign(3, 10, seed: 4242);
            double[][] values = { new double[] { 15.0, 8 }, new double[] { 25, 8 }, new double[] { 20, 8 }, new double[] { 12, 8 }, new double[] { 30, 16 } };
            var evaluations = new[]
            {
                new DesignEvaluation(0, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { 100 }, DesignFeasibility.Ok, null, 0),
                new DesignEvaluation(1, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { 200 }, DesignFeasibility.Ok, null, 0),
                new DesignEvaluation(2, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { 300 },
                    new DesignFeasibility(false, new[] { new DesignViolation("p", 1e6, 2e6) }), null, 0),
                new DesignEvaluation(3, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { double.NaN }, DesignFeasibility.Ok, null, 0),
                new DesignEvaluation(4, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { 1e6 }, DesignFeasibility.Ok, null, 0)
            };
            var sensitivity = DesignInsights.Sensitivity(campaign, evaluations, values);
            Assert(sensitivity.Count == 1, $"Se esperaba solo Spark sensible, obtuvo {sensitivity.Count} parámetros.");
            var s = sensitivity[0];
            Assert(s.ParameterId == "Spark", $"Parámetro esperado Spark, obtuvo {s.ParameterId}.");
            Near(s.MinimumSlope, 10, 1e-12, "Pendiente mínima (exclusiones aplicadas)");
            Near(s.MaximumSlope, 10, 1e-12, "Pendiente máxima (exclusiones aplicadas)");
            Near(s.LinearCoefficient, 10, 1e-12, "Coeficiente lineal (exclusiones aplicadas)");
            Near(s.NormalizedCoefficient, 200, 1e-9, "Coeficiente normalizado");
            Assert(s.Pairs == 1 && s.Samples == 2, $"Pares/muestras esperados 1/2, obtuvo {s.Pairs}/{s.Samples}.");
            // Sin evaluaciones elegibles de la muestra inicial: sin sensibilidad medible.
            var none = DesignInsights.Sensitivity(campaign, Array.Empty<DesignEvaluation>(), values);
            Assert(none.Count == 0, "Sensibilidad con muestra vacía debía estar vacía.");
        });

        check("Design engine interacciones: término cruzado bilineal identificable en esquinas", () =>
        {
            // Esquinas del rango editable con normalización u=(x−mín)/(máx−mín): score = u_d·u_e
            // (más un punto interior) identifica el ajuste bilineal con c_de = 1 exacto.
            var campaign = TwoParamCampaign(4, 12, seed: 1);
            double[][] values = { new double[] { 10.0, 4 }, new double[] { 30, 4 }, new double[] { 10, 16 }, new double[] { 30, 16 }, new double[] { 20, 10 } };
            double[] scores = { 0, 0, 0, 1, 0.25 };
            var evaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { scores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var interactions = DesignInsights.Interactions(campaign, evaluations, values);
            Assert(interactions.Count == 1, $"Se esperaba un par con interacción, obtuvo {interactions.Count}.");
            var i = interactions[0];
            Assert(i.ParameterA == "Spark" && i.ParameterB == "Compression", $"Par esperado Spark/Compression, obtuvo {i.ParameterA}/{i.ParameterB}.");
            Near(i.CrossCoefficient, 1, 1e-9, "Término cruzado de esquinas");
            Assert(i.Samples == 5, $"Muestras esperadas 5, obtuvo {i.Samples}.");
            // Efecto principal puro (score = u_d): c_de = 0 identificable, distinto de omitido.
            double[] mainOnly = { 0, 1, 0, 1, 0.5 };
            var mainEvaluations = values.Select((v, k) => new DesignEvaluation(k, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { mainOnly[k] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var pure = DesignInsights.Interactions(campaign, mainEvaluations, values);
            Assert(pure.Count == 1 && pure[0].CrossCoefficient == 0,
                $"Efecto principal puro debía dar c_de = 0 identificable, obtuvo {pure.Count} pares.");
        });

        check("Design engine interacciones: menos de cuatro muestras o columna degenerada omiten el par", () =>
        {
            // Menos de cuatro muestras: el término cruzado no es identificable → par omitido.
            var small = TwoParamCampaign(2, 8, seed: 7);
            double[][] smallValues = { new double[] { 15.0, 8 }, new double[] { 25, 8 }, new double[] { 20, 12 } };
            double[] smallScores = { 100, 200, 150 };
            var smallEvaluations = smallValues.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { smallScores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            Assert(DesignInsights.Interactions(small, smallEvaluations, smallValues).Count == 0,
                "Con menos de cuatro muestras el par debía omitirse.");
            // Columna degenerada (Compression constante): columnas linealmente dependientes → rango < 4 → omitido.
            var degenerate = TwoParamCampaign(4, 12, seed: 7);
            double[][] degenerateValues = { new double[] { 15.0, 8 }, new double[] { 25, 8 }, new double[] { 20, 8 }, new double[] { 12, 8 }, new double[] { 30, 8 } };
            double[] degenerateScores = { 100, 200, 150, 120, 250 };
            var degenerateEvaluations = degenerateValues.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { degenerateScores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            Assert(DesignInsights.Interactions(degenerate, degenerateEvaluations, degenerateValues).Count == 0,
                "Con columna degenerada el par debía omitirse (no identificable).");
        });

        check("Design engine cambios recomendados: dirección, ganancia y evidencia; sin base elegible no hay cambio", () =>
        {
            // Función lineal conocida score = valor + 85 (maximización): base 15→100, mejor punto 30→115.
            var campaign = Campaign(3, 6, adaptive: false);
            double[][] values = { new double[] { 15.0 }, new double[] { 10 }, new double[] { 30 }, new double[] { 20 } };
            double[] scores = { 100, 95, 115, 105 };
            var evaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { scores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var recommendations = DesignInsights.Recommendations(campaign, evaluations, values);
            Assert(recommendations.Count == 1, $"Se esperaba un cambio recomendado, obtuvo {recommendations.Count}.");
            var r = recommendations[0];
            Assert(r.ParameterId == "Spark", $"Parámetro esperado Spark, obtuvo {r.ParameterId}.");
            Near(r.CurrentValue, 15, 1e-12, "Valor actual (base)");
            Near(r.RecommendedValue, 30, 1e-12, "Valor recomendado (mejor punto observado)");
            Near(r.ExpectedGain, 15, 1e-9, "Ganancia observada (preferencia del mejor punto − preferencia de la base)");
            Assert(r.BestCandidateId == 2, $"BestCandidateId esperado 2 (mejor punto observado), obtuvo {r.BestCandidateId}.");
            Near(r.LinearCoefficient, 1, 1e-12, "Coeficiente lineal");
            Near(r.BaseScore, 100, 1e-12, "Puntuación base");
            Near(r.CurrentScore, 115, 1e-12, "Puntuación del mejor punto");
            Near(r.SlopeRange, 0, 1e-12, "Rango de pendientes por pares");
            // Objetivo minimizador (MinimumBsfc): la preferencia invierte el signo del coeficiente.
            var minimizing = new DesignCampaign("test-min", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
                new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, 0) },
                new[] { new StudyObjective(ObjectiveKind.MinimumBsfc) },
                Array.Empty<DesignConstraint>(), 12345, 3, 6, false);
            double[] minScores = { 15, 10, 30, 20 };
            var minEvaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { minScores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var minRecommendations = DesignInsights.Recommendations(minimizing, minEvaluations, values);
            Assert(minRecommendations.Count == 1, $"Se esperaba un cambio recomendado minimizador, obtuvo {minRecommendations.Count}.");
            Near(minRecommendations[0].RecommendedValue, 10, 1e-12, "Valor recomendado minimizador (menor puntuación)");
            Near(minRecommendations[0].ExpectedGain, 5, 1e-9, "Ganancia esperada minimizador");
            // Regresión revisión OPT-03: el coeficiente se ajusta sobre la preferencia (contrato
            // declarado del XML), no sobre la puntuación cruda; en minimización el signo se invierte.
            Near(minRecommendations[0].LinearCoefficient, -1, 1e-12,
                "Coeficiente lineal sobre la preferencia (minimización invierte el signo respecto al crudo +1)");
            // Sin base elegible (id 0 infeasible): sin cambio defendible → lista vacía.
            var noBase = TwoParamCampaign(3, 10, seed: 99);
            double[][] noBaseValues = { new double[] { 15.0, 8 }, new double[] { 25, 8 }, new double[] { 20, 8 }, new double[] { 12, 8 } };
            double[] noBaseScores = { 100, 200, 150, 120 };
            var noBaseEvaluations = new[]
            {
                new DesignEvaluation(0, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { noBaseScores[0] },
                    new DesignFeasibility(false, new[] { new DesignViolation("p", 1e6, 2e6) }), null, 0),
                new DesignEvaluation(1, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { noBaseScores[1] }, DesignFeasibility.Ok, null, 0),
                new DesignEvaluation(2, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { noBaseScores[2] }, DesignFeasibility.Ok, null, 0),
                new DesignEvaluation(3, StudyStatus.Completed, Array.Empty<StudyPoint>(), new double?[] { noBaseScores[3] }, DesignFeasibility.Ok, null, 0)
            };
            Assert(DesignInsights.Recommendations(noBase, noBaseEvaluations, noBaseValues).Count == 0,
                "Sin base elegible no debía haber cambios recomendados.");
            // Parámetro sin cambio en el mejor punto: se omite; solo Spark aparece.
            // Base elegible con Compression constante: el mejor punto no cambia su valor → sin recomendación.
            var constantParam = TwoParamCampaign(3, 10, seed: 99);
            double[][] constantValues = { new double[] { 15.0, 8 }, new double[] { 25, 8 }, new double[] { 20, 8 }, new double[] { 12, 8 } };
            double[] constantScores = { 100, 200, 150, 120 };
            var constantEvaluations = constantValues.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { constantScores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var constantRecommendations = DesignInsights.Recommendations(constantParam, constantEvaluations, constantValues);
            Assert(constantRecommendations.Count == 1 && constantRecommendations[0].ParameterId == "Spark",
                $"Solo Spark debía tener cambio recomendado (Compression con coeficiente 0), obtuvo {constantRecommendations.Count}.");
            Near(constantRecommendations[0].RecommendedValue, 25, 1e-12, "Valor recomendado (mejor punto observado)");
        });

        check("Design engine comparación A/B: veredictos, ventaja y curvas", () =>
        {
            var campaign = Campaign(3, 6, adaptive: false);
            StudyPoint Point(double power) => new(1000, power, power, 10, .8, .001, 100, 1e6, 1500, 1, 0, 0, 0);
            DesignEvaluation Eval(int id, double score, string? error = null) => new(
                id, StudyStatus.Completed, new[] { Point(score) }, new double?[] { score }, DesignFeasibility.Ok, error, 0);
            var reference = Eval(0, 5000);
            // Candidato mejor: Superior con ventaja = diferencia de preferencia (maximización).
            var superior = DesignInsights.Compare(campaign, Eval(1, 6000), reference);
            Assert(superior.Verdict == StudyVerdict.Superior, $"Veredicto esperado Superior, obtuvo {superior.Verdict}.");
            Near(superior.Advantage!.Value, 1000, 1e-12, "Ventaja de preferencia");
            Assert(superior.CandidateId == 1 && superior.ReferenceId == 0, "Ids del contraste incorrectos.");
            Assert(superior.CandidateCurve.Count == 1 && superior.ReferenceCurve.Count == 1,
                "Las curvas A/B no se trajeron de las evaluaciones.");
            // Candidato peor: Inferior con ventaja negativa.
            var inferior = DesignInsights.Compare(campaign, Eval(2, 4000), reference);
            Assert(inferior.Verdict == StudyVerdict.Inferior, $"Veredicto esperado Inferior, obtuvo {inferior.Verdict}.");
            Near(inferior.Advantage!.Value, -1000, 1e-12, "Ventaja de preferencia negativa");
            // Empate: Indistinguishable con ventaja cero.
            var equal = DesignInsights.Compare(campaign, Eval(3, 5000), reference);
            Assert(equal.Verdict == StudyVerdict.Indistinguishable, $"Veredicto esperado Indistinguishable, obtuvo {equal.Verdict}.");
            Near(equal.Advantage!.Value, 0, 1e-12, "Ventaja cero");
            // Puntuación no finita del candidato: Unavailable sin ventaja fabricada.
            var nan = DesignInsights.Compare(campaign, Eval(4, double.NaN), reference);
            Assert(nan.Verdict == StudyVerdict.Unavailable, $"Veredicto esperado Unavailable, obtuvo {nan.Verdict}.");
            Assert(nan.Advantage is null, "Ventaja no debía fabricarse con puntuación no finita.");
            // Error del solver en la escala: DiscretizationSensitive (veredicto de ClassifySingle).
            var errored = DesignInsights.Compare(campaign, Eval(5, 6000, "fallo de malla"), reference);
            Assert(errored.Verdict == StudyVerdict.DiscretizationSensitive, $"Veredicto esperado DiscretizationSensitive, obtuvo {errored.Verdict}.");
            Near(errored.Advantage!.Value, 1000, 1e-12, "Ventaja conservada con error registrado");
            // Mismo id y puntuación ausente: errores de contrato.
            bool threw = false;
            try { DesignInsights.Compare(campaign, reference, reference); }
            catch (ArgumentException) { threw = true; }
            Assert(threw, "Mismo id debía lanzar ArgumentException.");
            threw = false;
            try { DesignInsights.Compare(campaign, new DesignEvaluation(6, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                Array.Empty<double?>(), DesignFeasibility.Ok, null, 0), reference); }
            catch (ArgumentException) { threw = true; }
            Assert(threw, "Puntuación ausente debía lanzar ArgumentException.");
        });

        check("Design engine comparación A/B: evaluaciones no elegibles no se clasifican (regresión revisión OPT-03)", () =>
        {
            var campaign = Campaign(3, 6, adaptive: false);
            StudyPoint Point(double power) => new(1000, power, power, 10, .8, .001, 100, 1e6, 1500, 1, 0, 0, 0);
            DesignEvaluation Eval(int id, double score, StudyStatus status = StudyStatus.Completed,
                DesignFeasibility? feasibility = null, string? error = null) => new(
                id, status, new[] { Point(score) }, new double?[] { score },
                feasibility ?? DesignFeasibility.Ok, error, 0);
            var reference = Eval(0, 5000);
            // Candidato Completed con puntuación finita pero Feasibility=false (restricción dura
            // violada, caso que FourStrokeDesignEvaluator puede producir): no puede declararse
            // Superior frente a una referencia válida.
            var infeasibleCandidate = Eval(1, 6000, feasibility: new DesignFeasibility(false, new[] { new DesignViolation("p", 1e6, 2e6) }));
            var comparison = DesignInsights.Compare(campaign, infeasibleCandidate, reference);
            Assert(comparison.Verdict == StudyVerdict.Unavailable, $"Veredicto esperado Unavailable, obtuvo {comparison.Verdict}.");
            Assert(comparison.Advantage is null, "Ventaja no debía fabricarse con candidato no elegible.");
            Assert(comparison.CandidateCurve.Count == 1 && comparison.ReferenceCurve.Count == 1,
                "Las curvas se conservan aunque la comparación no sea clasificable.");
            // Referencia no elegible (infeasible) frente a candidato válido: tampoco se clasifica.
            var infeasibleReference = Eval(2, 4000, feasibility: new DesignFeasibility(false, new[] { new DesignViolation("p", 1e6, 2e6) }));
            var otherSide = DesignInsights.Compare(campaign, Eval(3, 6000), infeasibleReference);
            Assert(otherSide.Verdict == StudyVerdict.Unavailable, $"Veredicto esperado Unavailable, obtuvo {otherSide.Verdict}.");
            Assert(otherSide.Advantage is null, "Ventaja no debía fabricarse con referencia no elegible.");
            // Candidato no convergido con puntuación finita: tampoco es elegible.
            var nonConverged = Eval(4, 6000, status: StudyStatus.NonConverged);
            var nc = DesignInsights.Compare(campaign, nonConverged, reference);
            Assert(nc.Verdict == StudyVerdict.Unavailable, $"Veredicto esperado Unavailable, obtuvo {nc.Verdict}.");
            Assert(nc.Advantage is null, "Ventaja no debía fabricarse con candidato no convergido.");
        });

        check("Design engine cambios recomendados: coherencia con la evidencia observada (regresión revisión OPT-03)", () =>
        {
            // Caso no monótono demostrado en la revisión: coeficiente lineal positivo (8/7) pero el
            // mejor punto observado es id=1 en 10. La recomendación debe ser 15→10 con la ganancia
            // observada +100, no una extrapolación lineal −40/7 que contradice la dirección y la
            // mejora observada.
            var campaign = Campaign(3, 6, adaptive: false);
            double[][] values = { new double[] { 15.0 }, new double[] { 10 }, new double[] { 20 }, new double[] { 30 } };
            double[] scores = { 50, 150, 140, 140 };
            var evaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { scores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var recommendations = DesignInsights.Recommendations(campaign, evaluations, values);
            Assert(recommendations.Count == 1, $"Se esperaba un cambio recomendado, obtuvo {recommendations.Count}.");
            var r = recommendations[0];
            Near(r.CurrentValue, 15, 1e-12, "Valor actual (base)");
            Near(r.RecommendedValue, 10, 1e-12, "Valor recomendado (mejor punto observado)");
            Near(r.ExpectedGain, 100, 1e-9, "Ganancia observada base→mejor punto");
            Assert(r.ExpectedGain > 0, "La ganancia recomendada contradice la mejora observada.");
            Assert(r.BestCandidateId == 1, $"BestCandidateId esperado 1 (mejor punto observado), obtuvo {r.BestCandidateId}.");
            Near(r.LinearCoefficient, 8.0 / 7.0, 1e-12, "Coeficiente lineal (evidencia adicional, no condiciona la dirección)");
            // Base = mejor punto observado: sin mejora observada no hay cambio defendible
            // (antes se emitía CurrentValue==RecommendedValue con ExpectedGain=0).
            double[] bestAtBase = { 150, 50, 140, 140 };
            var bestAtBaseEvaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { bestAtBase[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            Assert(DesignInsights.Recommendations(campaign, bestAtBaseEvaluations, values).Count == 0,
                "Con la base como mejor punto observado no debía haber cambios recomendados.");
        });

        check("Design engine cambios recomendados: refinamiento adaptativo elegible incluido (regresión revisión OPT-03)", () =>
        {
            // Caso determinista de la revisión 2 (maximización, SampleSize=1): base id=0 (15, 100),
            // muestra id=1 (10, 90) y refinamiento adaptativo id=2 (30, 200). El mejor cambio
            // observado está en el refinamiento (+100); el método antiguo descartaba todo
            // id > SampleSize, elegía la base y devolvía lista vacía pese a la mejora elegible.
            var campaign = Campaign(1, 3, adaptive: true);
            double[][] values = { new double[] { 15.0 }, new double[] { 10 }, new double[] { 30 } };
            double[] scores = { 100, 90, 200 };
            var evaluations = values.Select((v, i) => new DesignEvaluation(i, StudyStatus.Completed,
                Array.Empty<StudyPoint>(), new double?[] { scores[i] }, DesignFeasibility.Ok, null, 0)).ToArray();
            var recommendations = DesignInsights.Recommendations(campaign, evaluations, values);
            Assert(recommendations.Count == 1, $"Se esperaba un cambio recomendado con el refinamiento, obtuvo {recommendations.Count}.");
            var r = recommendations[0];
            Near(r.CurrentValue, 15, 1e-12, "Valor actual (base)");
            Near(r.RecommendedValue, 30, 1e-12, "Valor recomendado (refinamiento adaptativo id=2)");
            Near(r.ExpectedGain, 100, 1e-9, "Ganancia observada base→refinamiento");
            Assert(r.BestCandidateId == 2, $"BestCandidateId esperado 2 (refinamiento adaptativo), obtuvo {r.BestCandidateId}.");
            Near(r.BaseScore, 100, 1e-12, "Puntuación base");
            Near(r.CurrentScore, 200, 1e-12, "Puntuación del refinamiento");
            // Coeficiente sobre las evaluaciones observadas (ids 0-2): pendiente de (15,100),(10,90),(30,200).
            Near(r.LinearCoefficient, 75.0 / 13.0, 1e-12, "Coeficiente lineal sobre la muestra observada");
            // La exclusión adaptativa se conserva en sensibilidad: solo ids ≤ SampleSize (0-1),
            // pendiente (90−100)/(10−15) = 2; el refinamiento no sesga la estimación.
            var sensitivity = DesignInsights.Sensitivity(campaign, evaluations, values);
            Assert(sensitivity.Count == 1, $"Se esperaba un parámetro sensible, obtuvo {sensitivity.Count}.");
            Near(sensitivity[0].LinearCoefficient, 2, 1e-12, "Coeficiente de sensibilidad (muestra inicial, sin refinamiento)");
            Assert(sensitivity[0].Samples == 2, $"Sensibilidad debía usar solo la muestra inicial (2 puntos), obtuvo {sensitivity[0].Samples}.");
            // Un refinamiento no elegible (infeasible) no se incluye: la elegibilidad sigue filtrando;
            // con ids 0-1 la base (100) supera a la muestra (90) y no hay cambio defendible.
            var infeasibleRefinement = new DesignEvaluation(2, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { 200 }, new DesignFeasibility(false, new[] { new DesignViolation("p", 1e6, 2e6) }), null, 0);
            var mixed = new[] { evaluations[0], evaluations[1], infeasibleRefinement };
            Assert(DesignInsights.Recommendations(campaign, mixed, values).Count == 0,
                "Con refinamiento no elegible y base como mejor punto no debía haber cambio recomendado.");
        });

        check("Design engine insights integración 4T: conclusiones con simulador real y curvas", () =>
        {
            // Campaña real (3 RPM, paso continuo) con el evaluador 4T: las conclusiones se calculan
            // sobre evaluaciones y curvas del simulador, no sobre dobles.
            var campaign = Campaign(4, 6, adaptive: false, seed: 2024, step: 0);
            var evaluator = new FourStrokeDesignEvaluator(campaign);
            var run = DesignEngine.Run(campaign, evaluator);
            Assert(!run.Cancelled && run.State.Phase == "done", "Integración 4T de insights no terminó.");
            Assert(run.Evaluations.Count == 5 && run.State.Proposals.Count == 5,
                $"Se esperaban 5 evaluaciones/propuestas, obtuvo {run.Evaluations.Count}/{run.State.Proposals.Count}.");
            var values = run.State.Proposals;
            var sensitivity = DesignInsights.Sensitivity(campaign, run.Evaluations, values);
            foreach (var s in sensitivity)
            {
                Assert(double.IsFinite(s.MinimumSlope) && double.IsFinite(s.MaximumSlope) &&
                    double.IsFinite(s.LinearCoefficient) && s.Pairs >= 1 && s.Samples >= 2,
                    $"Sensibilidad no finita o sin datos para {s.ParameterId}.");
            }
            var recommendations = DesignInsights.Recommendations(campaign, run.Evaluations, values);
            Assert(recommendations.Count <= 1, $"Campaña de un parámetro: se esperaba ≤ 1 recomendación, obtuvo {recommendations.Count}.");
            foreach (var r in recommendations)
            {
                var spec = campaign.Parameters.Single(p => p.Id == r.ParameterId);
                Assert(r.RecommendedValue >= spec.Minimum - 1e-9 && r.RecommendedValue <= spec.Maximum + 1e-9,
                    $"Valor recomendado {r.RecommendedValue:R} fuera del rango editable [{spec.Minimum}, {spec.Maximum}].");
                Assert(double.IsFinite(r.ExpectedGain) && double.IsFinite(r.LinearCoefficient) &&
                    double.IsFinite(r.BaseScore) && double.IsFinite(r.CurrentScore),
                    $"Evidencia no finita en la recomendación de {r.ParameterId}.");
            }
            // A/B entre el mejor candidato elegible (distinto de la base) y la línea base: curvas reales.
            var candidate = run.Evaluations.Where(e => e.Eligible && e.CandidateId != 0)
                .OrderByDescending(e => e.Scores[0] ?? double.NegativeInfinity).FirstOrDefault();
            Assert(candidate is not null, "No hubo candidatos elegibles distintos de la base en la integración 4T.");
            var comparison = DesignInsights.Compare(campaign, candidate!, run.Evaluations[0]);
            Assert(comparison.CandidateCurve.Count == 3 && comparison.ReferenceCurve.Count == 3,
                $"Curvas A/B con simulador real: se esperaban 3 puntos RPM, obtuvo {comparison.CandidateCurve.Count}/{comparison.ReferenceCurve.Count}.");
            Assert(comparison.Advantage is not null && double.IsFinite(comparison.Advantage.Value),
                "Ventaja A/B no finita con evaluaciones convergidas.");
            var expected = comparison.Advantage!.Value > 0 ? StudyVerdict.Superior
                : comparison.Advantage!.Value < 0 ? StudyVerdict.Inferior : StudyVerdict.Indistinguishable;
            Assert(comparison.Verdict == expected,
                $"Veredicto {comparison.Verdict} inconsistente con la ventaja {comparison.Advantage.Value:R} (esperado {expected}).");
        });

        // ── OPT-04: revalidación de mejores candidatos con precisión de malla ×1/×2/×4 ──

        check("Design engine revalidación determinista: dobles ×1/×2/×4, veredictos, bandas y motivos", () =>
        {
            var campaign = Campaign(1, 2, adaptive: false);
            var candidate = new DesignCandidate(1, new double[] { 15 });
            var reference = new DesignCandidate(0, new double[] { 20 });

            // Superior: ventaja constante +10 en las tres escalas → banda 0 y |c| > banda.
            var superior = new ScaledDouble((id, _) => PowerPoint(id == 1 ? 110 : 100));
            var revalidation = DesignRevalidator.Run(campaign, superior, candidate, reference);
            Assert(revalidation.CandidateId == 1 && revalidation.ReferenceId == 0, "Identidades de revalidación incorrectas.");
            var objective = revalidation.Objectives.Single();
            Assert(objective.Verdict == StudyVerdict.Superior, $"Veredicto esperado Superior, obtuvo {objective.Verdict}.");
            Assert(objective.Band == 0, $"Banda esperada 0, obtuvo {objective.Band}.");
            Assert(objective.Levels.Count == 3 && objective.Levels.Select(l => l.Scale).SequenceEqual(new[] { 1, 2, 4 }),
                "Se esperaban niveles ×1/×2/×4.");
            foreach (var level in objective.Levels)
                Assert(level.CandidateScore == 110 && level.ReferenceScore == 100 && level.Advantage == 10 && level.Error is null,
                    $"Nivel ×{level.Scale} incorrecto: {level.CandidateScore}/{level.ReferenceScore}/{level.Advantage}/{level.Error}.");
            Assert(revalidation.CandidateCurve.Count == 1 && revalidation.ReferenceCurve.Count == 1,
                "Las curvas ×1 deben venir de esta revalidación (evidencia acotada).");
            // Secuencia de llamadas: candidato y referencia por escala, en orden ×1/×2/×4.
            Assert(superior.Calls.SequenceEqual(new[] { (1, 1), (0, 1), (1, 2), (0, 2), (1, 4), (0, 4) }),
                $"Secuencia de llamadas inesperada: {string.Join(",", superior.Calls)}.");

            // Inferior: ventaja −10 constante.
            var inferior = new ScaledDouble((id, _) => PowerPoint(id == 1 ? 90 : 100));
            Assert(DesignRevalidator.Run(campaign, inferior, candidate, reference).Objectives.Single().Verdict == StudyVerdict.Inferior,
                "Veredicto esperado Inferior.");

            // Indistinguible: puntuaciones iguales → ventaja 0 en las tres escalas.
            var equal = new ScaledDouble((_, _) => PowerPoint(100));
            var indistinguishable = DesignRevalidator.Run(campaign, equal, candidate, reference).Objectives.Single();
            Assert(indistinguishable.Verdict == StudyVerdict.Indistinguishable && indistinguishable.Band == 0,
                $"Veredicto/banda esperados Indistinguable/0, obtuvo {indistinguishable.Verdict}/{indistinguishable.Band}.");

            // DiscretizationSensitive: el signo de la ventaja cambia entre escalas (+1, −1, +1).
            var flip = new ScaledDouble((id, scale) => PowerPoint(id == 1 ? (scale == 2 ? 99 : 101) : 100));
            var sensitive = DesignRevalidator.Run(campaign, flip, candidate, reference).Objectives.Single();
            Assert(sensitive.Verdict == StudyVerdict.DiscretizationSensitive,
                $"Veredicto esperado DiscretizationSensitive, obtuvo {sensitive.Verdict}.");
            Assert(sensitive.Band == 4, $"Banda esperada 2·max(|−1−1|,|1−(−1)|)=4, obtuvo {sensitive.Band}.");

            // Unavailable: lado no completado (inadmisible) → nivel con motivo y sin puntuaciones.
            var infeasible = new ScaledDouble((id, _) => id == 0 ? null : PowerPoint(110));
            var unavailable = DesignRevalidator.Run(campaign, infeasible, candidate, reference).Objectives.Single();
            Assert(unavailable.Verdict == StudyVerdict.Unavailable && unavailable.Band is null,
                $"Veredicto/banda esperados Unavailable/null, obtuvo {unavailable.Verdict}/{unavailable.Band}.");
            Assert(unavailable.Levels.All(l => l.CandidateScore is null && l.ReferenceScore is null && l.Advantage is null &&
                l.Error == "Referencia Inadmissible: fuera de dominio"),
                "Los niveles no revalidables deben carecer de puntuaciones y llevar el motivo.");

            // Unavailable: refinamiento por encima de los límites del solver (ArgumentException → Inadmissible con motivo).
            var beyond = new ScaledDouble((id, _) => PowerPoint(id == 1 ? 110 : 100), throwAtScale: 4);
            var capped = DesignRevalidator.Run(campaign, beyond, candidate, reference).Objectives.Single();
            Assert(capped.Verdict == StudyVerdict.Unavailable, $"Veredicto esperado Unavailable, obtuvo {capped.Verdict}.");
            Assert(capped.Levels[2].Error == "Candidato Inadmissible: El paso angular necesario queda por debajo del límite del solver.",
                $"Motivo del refinamiento límite esperado, obtuvo {capped.Levels[2].Error}.");
            Assert(capped.Levels[0].Error is null && capped.Levels[1].Error is null,
                "Las escalas dentro de los límites no deben llevar motivo.");

            // Contrato: candidato y referencia idénticos lanzan ArgumentException.
            try
            {
                DesignRevalidator.Run(campaign, superior, candidate, candidate);
                Assert(false, "La revalidación con candidato y referencia idénticos debe lanzar ArgumentException.");
            }
            catch (ArgumentException) { }

            // Cancelación: OCE se propaga (no es un fallo de revalidación).
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            try
            {
                DesignRevalidator.Run(campaign, superior, candidate, reference, cts.Token);
                Assert(false, "La revalidación cancelada debe propagar OperationCanceledException.");
            }
            catch (OperationCanceledException) { }
        });

        check("Design engine revalidación determinista: preferencia de minimización (MinimumBsfc)", () =>
        {
            // Objetivo de minimización: la ventaja es Preference(candidato) − Preference(referencia) =
            // referencia − candidato. Un candidato con menor BSFC debe ser Superior aunque su
            // puntuación bruta sea menor (el signo de la preferencia no se invierte).
            var campaign = new DesignCampaign("test-bsfc", FourStrokeConfiguration.Example with { Speeds = new(1000, 2000, 500) },
                new[] { DesignParameterSpec.FromStudy(StudyParameter.Spark, 10, 30, 5) },
                new[] { new StudyObjective(ObjectiveKind.MinimumBsfc) },
                Array.Empty<DesignConstraint>(), 12345, 1, 2, false);
            var candidate = new DesignCandidate(1, new double[] { 15 });
            var reference = new DesignCandidate(0, new double[] { 20 });
            var dbl = new ScaledDouble((id, _) => BsfcPoint(id == 1 ? 140 : 150));
            var objective = DesignRevalidator.Run(campaign, dbl, candidate, reference).Objectives.Single();
            Assert(objective.Objective.Kind == ObjectiveKind.MinimumBsfc && objective.Objective.Minimizes,
                "El objetivo de minimización debe conservarse.");
            Assert(objective.Verdict == StudyVerdict.Superior, $"Veredicto esperado Superior, obtuvo {objective.Verdict}.");
            foreach (var level in objective.Levels)
            {
                Assert(level.CandidateScore is not null && level.ReferenceScore is not null,
                    $"Nivel ×{level.Scale} sin puntuaciones: {level.CandidateScore}/{level.ReferenceScore}.");
                Near(level.Advantage!.Value, level.ReferenceScore!.Value - level.CandidateScore!.Value, 1e-9,
                    $"Ventaja ×{level.Scale} (preferencia de minimización)");
            }
            // Candidato con mayor BSFC (peor en minimización) → Inferior.
            var worse = new ScaledDouble((id, _) => BsfcPoint(id == 1 ? 160 : 150));
            Assert(DesignRevalidator.Run(campaign, worse, candidate, reference).Objectives.Single().Verdict == StudyVerdict.Inferior,
                "Veredicto esperado Inferior para el candidato con mayor consumo.");
        });

        check("Design engine revalidación persistible: registro JSON, reconstrucción y normalización no finita (OPT-04)", () =>
        {
            var campaign = Campaign(1, 2, adaptive: false);
            var candidate = new DesignCandidate(1, new double[] { 15 });
            var reference = new DesignCandidate(0, new double[] { 20 });

            // Ciclo completo: revalidación → registro → JSON (veredicto predeterminado) → reconstrucción.
            var dbl = new ScaledDouble((id, _) => PowerPoint(id == 1 ? 110 : 100));
            var revalidation = DesignRevalidator.Run(campaign, dbl, candidate, reference);
            var record = revalidation.ToRecord();
            string json = JsonSerializer.Serialize(record);
            var reloaded = JsonSerializer.Deserialize<DesignRevalidationRecord>(json)!;
            var reconstructed = DesignRevalidation.Reconstruct(reloaded);
            Assert(reconstructed.CandidateId == 1 && reconstructed.ReferenceId == 0 &&
                reconstructed.Milliseconds == revalidation.Milliseconds,
                "Identidades o tiempo perdidos en el registro persistido.");
            Assert(reconstructed.Objectives.Count == 1 && reconstructed.Objectives[0].Verdict == StudyVerdict.Superior &&
                reconstructed.Objectives[0].Band == 0, "Veredicto o banda perdidos en el registro persistido.");
            Assert(reconstructed.Objectives[0].Levels.SequenceEqual(objectiveLevels(revalidation)),
                "Niveles perdidos en el registro persistido.");
            Assert(reconstructed.Objectives[0].Objective.Kind == ObjectiveKind.MeanPower,
                "El objetivo debe persistirse y reconstruirse.");
            Assert(reconstructed.CandidateCurve.Count == 0 && reconstructed.ReferenceCurve.Count == 0,
                "Las curvas no se persisten: la reconstrucción debe devolverlas vacías (reproducibles desde ×1).");

            // Normalización no finita: puntuación NaN en ×2 → ventaja NaN → Unavailable; el registro
            // normaliza a ausencia y el JSON predeterminado no lanza (mismo criterio que OPT-02).
            var nan = new ScaledDouble((id, scale) => PowerPoint(id == 1 && scale == 2 ? double.NaN : (id == 1 ? 110 : 100)));
            var nonFinite = DesignRevalidator.Run(campaign, nan, candidate, reference);
            Assert(nonFinite.Objectives.Single().Verdict == StudyVerdict.Unavailable,
                "La puntuación no finita debe producir Unavailable.");
            var nanRecord = nonFinite.ToRecord();
            string nanJson = JsonSerializer.Serialize(nanRecord); // antes de la normalización lanzaba (NaN no serializable)
            var nanReloaded = JsonSerializer.Deserialize<DesignRevalidationRecord>(nanJson)!;
            var nanReconstructed = DesignRevalidation.Reconstruct(nanReloaded);
            var level2 = nanReconstructed.Objectives.Single().Levels[1];
            Assert(level2.Scale == 2 && level2.CandidateScore is null && level2.ReferenceScore == 100 &&
                level2.Advantage is null && level2.Error is null,
                $"La puntuación no finita debe persistirse normalizada a ausencia: {level2.CandidateScore}/{level2.Advantage}.");
            Assert(nanReconstructed.Objectives.Single().Verdict == StudyVerdict.Unavailable &&
                nanReconstructed.Objectives.Single().Band is null,
                "El veredicto Unavailable debe conservarse a través del registro.");
        });

        check("Design engine revalidación integración 4T: simulador real ×1/×2/×4, determinismo y persistencia", () =>
        {
            // Campaña real (3 RPM, paso continuo) con el evaluador 4T: la revalidación reejecuta el
            // simulador en ×1/×2/×4 (no reutiliza las puntuaciones de la campaña).
            var campaign = Campaign(4, 6, adaptive: false, seed: 2024, step: 0);
            var evaluator = new FourStrokeDesignEvaluator(campaign);
            var run = DesignEngine.Run(campaign, evaluator);
            Assert(!run.Cancelled && run.State.Phase == "done", "La campaña de integración 4T no terminó.");
            var candidateEval = run.Evaluations.Where(e => e.Eligible && e.CandidateId != 0)
                .OrderByDescending(e => e.Scores[0] ?? double.NegativeInfinity).FirstOrDefault();
            Assert(candidateEval is not null, "No hubo candidatos elegibles distintos de la base en la integración 4T.");
            var candidate = new DesignCandidate(candidateEval!.CandidateId, run.State.Proposals[candidateEval.CandidateId]);
            var reference = new DesignCandidate(0, run.State.Proposals[0]);
            var revalidation = DesignRevalidator.Run(campaign, evaluator, candidate, reference);
            Assert(revalidation.Objectives.Count == 1, $"Se esperaba 1 objetivo, obtuvo {revalidation.Objectives.Count}.");
            var objective = revalidation.Objectives.Single();
            Assert(objective.Objective.Kind == ObjectiveKind.MeanPower, "El objetivo de la campaña debe conservarse.");
            Assert(objective.Levels.Select(l => l.Scale).SequenceEqual(new[] { 1, 2, 4 }),
                "Se esperaban niveles ×1/×2/×4 con el simulador real.");
            foreach (var level in objective.Levels)
            {
                Assert(level.CandidateScore is not null && double.IsFinite(level.CandidateScore.Value) &&
                    level.ReferenceScore is not null && double.IsFinite(level.ReferenceScore.Value) &&
                    level.Advantage is not null && double.IsFinite(level.Advantage.Value) && level.Error is null,
                    $"Nivel ×{level.Scale} no revalidable con el simulador real: {level.CandidateScore}/{level.ReferenceScore}/{level.Advantage}/{level.Error}.");
                Near(level.Advantage!.Value, level.CandidateScore!.Value - level.ReferenceScore!.Value, 1e-12,
                    $"Ventaja ×{level.Scale} (MeanPower maximiza)");
            }
            Assert(revalidation.CandidateCurve.Count == 3 && revalidation.ReferenceCurve.Count == 3,
                $"Curvas ×1 con el simulador real: se esperaban 3 puntos RPM, obtuvo {revalidation.CandidateCurve.Count}/{revalidation.ReferenceCurve.Count}.");
            // Determinismo: la misma revalidación dos veces debe dar veredicto, banda y niveles idénticos.
            var second = DesignRevalidator.Run(campaign, evaluator, candidate, reference).Objectives.Single();
            Assert(second.Verdict == objective.Verdict && second.Band == objective.Band,
                $"Veredicto/banda no deterministas: {objective.Verdict}/{objective.Band} vs {second.Verdict}/{second.Band}.");
            for (int i = 0; i < objective.Levels.Count; i++)
                Assert(objective.Levels[i] == second.Levels[i], $"Nivel ×{objective.Levels[i].Scale} no determinista.");
            // Persistencia: registro → JSON → reconstrucción conserva las decisiones (curvas vacías).
            var record = revalidation.ToRecord();
            string json = JsonSerializer.Serialize(record);
            var reconstructed = DesignRevalidation.Reconstruct(JsonSerializer.Deserialize<DesignRevalidationRecord>(json)!);
            Assert(reconstructed.CandidateId == candidate.Id && reconstructed.ReferenceId == reference.Id &&
                reconstructed.Objectives.Count == 1 && reconstructed.Objectives[0].Verdict == objective.Verdict &&
                reconstructed.Objectives[0].Band == objective.Band &&
                reconstructed.Objectives[0].Levels.SequenceEqual(objective.Levels),
                "Decisiones perdidas en el ciclo de persistencia 4T.");
            Assert(reconstructed.CandidateCurve.Count == 0 && reconstructed.ReferenceCurve.Count == 0,
                "Las curvas no se persisten: la reconstrucción debe devolverlas vacías.");
            // Contrato: candidato y referencia idénticos lanzan ArgumentException.
            try
            {
                DesignRevalidator.Run(campaign, evaluator, reference, reference);
                Assert(false, "La revalidación con candidato y referencia idénticos debe lanzar ArgumentException.");
            }
            catch (ArgumentException) { }
        });

        // ── OPT-05: revalidación del mejor candidato en el flujo completo ──────────────────────

        check("Design engine revalidación tras pausa/reanudación: registro persistido y determinismo", () =>
        {
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242);
            // Referencia ininterrumpida + revalidación con doble determinista (mismo evaluador en ambos brazos).
            var referenceRecorder = new Recorder(ScoreSum);
            var uninterrupted = DesignEngine.Run(campaign, referenceRecorder);
            Assert(!uninterrupted.Cancelled && uninterrupted.State.Phase == "done", "La referencia no terminó.");
            var referenceScaled = new ScaledDouble((id, scale) => PowerPoint(100 + id + scale));
            var referenceOutcome = DesignEngine.RevalidateBest(campaign, referenceScaled, uninterrupted.State, uninterrupted.Evaluations);
            Assert(referenceOutcome.Revalidated, "La revalidación de la referencia debe ejecutarse.");
            var referenceRecord = referenceOutcome.Revalidation!.ToRecord();

            // Ejecución pausada: la revalidación salta con motivo explícito (no consume presupuesto ni evalúa).
            using var cts = new CancellationTokenSource();
            var pausedRecorder = new Recorder(ScoreSum, cts, cancelAt: 3);
            var paused = DesignEngine.Run(campaign, pausedRecorder, cts.Token);
            Assert(paused.Cancelled && paused.State.Cancelled, "La ejecución pausada debe estar cancelada.");
            var pausedScaled = new ScaledDouble((id, scale) => PowerPoint(100 + id + scale));
            var pausedOutcome = DesignEngine.RevalidateBest(campaign, pausedScaled, paused.State, paused.Evaluations);
            Assert(!pausedOutcome.Revalidated && pausedOutcome.Skipped == "pausado: la revalidación se reintenta al reanudar",
                $"La revalidación en pausa debe saltar con motivo explícito: {pausedOutcome.Skipped}.");
            Assert(paused.State.Revalidation is null, "El estado en pausa no debe tener registro de revalidación.");
            Assert(pausedScaled.Calls.Count == 0, "La revalidación en pausa no debe invocar al evaluador escalado.");

            // Checkpoint persistido: estado → JSON → recarga (patrón OPT-02).
            string json = JsonSerializer.Serialize(paused.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;

            // Reanudar hasta terminar + revalidación.
            var resumedRecorder = new Recorder(ScoreSum);
            var resumed = DesignEngine.Run(campaign, resumedRecorder, default, reloaded);
            Assert(!resumed.Cancelled && resumed.State.Phase == "done", "La ejecución reanudada no terminó.");
            var resumedScaled = new ScaledDouble((id, scale) => PowerPoint(100 + id + scale));
            var resumedOutcome = DesignEngine.RevalidateBest(campaign, resumedScaled, resumed.State, resumed.Evaluations);
            Assert(resumedOutcome.Revalidated, "La revalidación tras reanudar debe ejecutarse.");
            var resumedRecord = resumedOutcome.Revalidation!.ToRecord();

            // Contrato de búsqueda: pausada+reanudada == ininterrumpida (no se evalúa de más ni se pierde).
            AssertSameAsUninterrupted(campaign, uninterrupted, resumed, pausedRecorder.Calls, resumedRecorder.Calls, referenceRecorder.Calls);

            // Las decisiones de revalidación son idénticas entre ininterrumpida y pausada+reanudada.
            Assert(SameRevalidationRecord(resumedRecord, referenceRecord),
                $"Las decisiones de revalidación difieren entre ininterrumpida y pausada+reanudada: {resumedRecord.CandidateId}/{referenceRecord.CandidateId}.");
            Assert(resumed.State.Revalidation is not null && SameRevalidationRecord(resumed.State.Revalidation, referenceRecord),
                "El registro de revalidación debe persistir en el estado reanudado.");
        });

        check("Design engine revalidación persistida en checkpoint: decisiones conservadas y curvas vacías", () =>
        {
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242);
            var recorder = new Recorder(ScoreSum);
            var run = DesignEngine.Run(campaign, recorder);
            Assert(!run.Cancelled && run.State.Phase == "done", "La ejecución no terminó.");
            var scaled = new ScaledDouble((id, scale) => PowerPoint(100 + id + scale));
            var outcome = DesignEngine.RevalidateBest(campaign, scaled, run.State, run.Evaluations);
            Assert(outcome.Revalidated, "La revalidación debe ejecutarse en una ejecución terminada.");
            var record = outcome.Revalidation!.ToRecord();
            Assert(run.State.Revalidation is not null && run.State.Revalidation.CandidateId == record.CandidateId,
                "El registro de revalidación debe persistir en el estado de búsqueda.");

            // Persistencia del checkpoint: estado → JSON → recarga conserva las decisiones.
            string json = JsonSerializer.Serialize(run.State);
            var reloaded = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            Assert(reloaded.Revalidation is not null, "El checkpoint recargado debe tener registro de revalidación.");
            Assert(SameRevalidationRecord(reloaded.Revalidation!, record),
                "Las decisiones de revalidación se perdieron en la persistencia del checkpoint.");
            var reconstructed = DesignRevalidation.Reconstruct(reloaded.Revalidation!);
            Assert(reconstructed.CandidateCurve.Count == 0 && reconstructed.ReferenceCurve.Count == 0,
                "Las curvas no se persisten: la reconstrucción debe devolverlas vacías.");

            // Checkpoints anteriores a OPT-05 (sin la propiedad) siguen siendo válidos: registro opcional.
            var legacy = JsonSerializer.Deserialize<DesignSearchState>(
                JsonSerializer.Serialize(new DesignSearchState { CampaignHash = campaign.CampaignHash }))!;
            Assert(legacy.Revalidation is null, "Un checkpoint sin revalidación debe recargarse con registro nulo.");
        });

        check("Design engine revalidación: motivos explícitos de salto (sin elegibles, base mejor)", () =>
        {
            var campaign = Campaign(4, 12, adaptive: false, seed: 4242);
            var scaled = new ScaledDouble((id, scale) => PowerPoint(100));

            // Sin candidato elegible: todas las evaluaciones con puntuación no finita.
            var nonFinite = new Recorder(c => new DesignEvaluation(c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { double.NaN }, DesignFeasibility.Ok, null, 0));
            var run = DesignEngine.Run(campaign, nonFinite);
            Assert(!run.Cancelled && run.State.Phase == "done", "La ejecución con puntuaciones no finitas no terminó.");
            var outcome = DesignEngine.RevalidateBest(campaign, scaled, run.State, run.Evaluations);
            Assert(!outcome.Revalidated && outcome.Skipped == "sin candidato elegible: nada que revalidar",
                $"Debe saltar con motivo 'sin elegible': {outcome.Skipped}.");
            Assert(run.State.Revalidation is null && scaled.Calls.Count == 0,
                "El salto por sin elegibles no debe registrar revalidación ni invocar al evaluador.");

            // El mejor candidato es la línea base: sin comparación A/B (DesignRevalidator.Run lanzaría con ids idénticos).
            var baseBest = new Recorder(c => new DesignEvaluation(c.Id, StudyStatus.Completed, Array.Empty<StudyPoint>(),
                new double?[] { c.Id == 0 ? 1e9 : c.Id }, DesignFeasibility.Ok, null, 0));
            var run2 = DesignEngine.Run(campaign, baseBest);
            Assert(!run2.Cancelled && run2.State.Phase == "done", "La ejecución con mejor base no terminó.");
            var outcome2 = DesignEngine.RevalidateBest(campaign, scaled, run2.State, run2.Evaluations);
            Assert(!outcome2.Revalidated && outcome2.Skipped == "el mejor candidato es la línea base: sin comparación A/B",
                $"Debe saltar con motivo 'base mejor': {outcome2.Skipped}.");
            Assert(run2.State.Revalidation is null && scaled.Calls.Count == 0,
                "El salto por base mejor no debe registrar revalidación ni invocar al evaluador.");
        });

        check("Design engine checkpoint alterado: versión y huella inválidas rechazadas", () =>
        {
            var campaign = Campaign(4, 12, adaptive: true, seed: 4242);
            using var cts = new CancellationTokenSource();
            var recorder = new Recorder(ScoreSum, cts, cancelAt: 3);
            var paused = DesignEngine.Run(campaign, recorder, cts.Token);
            Assert(paused.Cancelled, "La ejecución pausada debe estar cancelada.");
            string json = JsonSerializer.Serialize(paused.State);

            // Huella de campaña alterada: la reanudación debe rechazar (InvalidDataException).
            var tamperedHash = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            tamperedHash.CampaignHash = "huella-alterada";
            try
            {
                DesignEngine.Run(campaign, new Recorder(ScoreSum), default, tamperedHash);
                Assert(false, "El checkpoint con huella alterada debe rechazarse.");
            }
            catch (InvalidDataException) { }

            // Versión de algoritmo anterior: la reanudación debe rechazar.
            var tamperedVersion = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            tamperedVersion.AlgorithmVersion = "opt-01-design";
            try
            {
                DesignEngine.Run(campaign, new Recorder(ScoreSum), default, tamperedVersion);
                Assert(false, "El checkpoint con versión de algoritmo anterior debe rechazarse.");
            }
            catch (InvalidDataException) { }

            // Control: el checkpoint intacto reanuda hasta terminar.
            var valid = JsonSerializer.Deserialize<DesignSearchState>(json)!;
            var resumed = DesignEngine.Run(campaign, new Recorder(ScoreSum), default, valid);
            Assert(!resumed.Cancelled && resumed.State.Phase == "done", "El checkpoint válido debe reanudar hasta terminar.");
        });
    }

    // Comparación campo a campo de registros de revalidación (clases mutables sin igualdad por valor).
    private static bool SameRevalidationRecord(DesignRevalidationRecord a, DesignRevalidationRecord b)
    {
        if (a.CandidateId != b.CandidateId || a.ReferenceId != b.ReferenceId || a.Objectives.Count != b.Objectives.Count)
            return false;
        for (int i = 0; i < a.Objectives.Count; i++)
        {
            var x = a.Objectives[i]; var y = b.Objectives[i];
            if (x.Verdict != y.Verdict || x.Band != y.Band || x.Levels.Count != y.Levels.Count) return false;
            for (int j = 0; j < x.Levels.Count; j++)
            {
                var lx = x.Levels[j]; var ly = y.Levels[j];
                if (lx.Scale != ly.Scale || lx.CandidateScore != ly.CandidateScore || lx.ReferenceScore != ly.ReferenceScore ||
                    lx.Advantage != ly.Advantage || lx.Error != ly.Error) return false;
            }
        }
        return true;
    }

    private static IReadOnlyList<DesignRevalidationLevel> objectiveLevels(DesignRevalidation revalidation) =>
        revalidation.Objectives.Single().Levels;
}
