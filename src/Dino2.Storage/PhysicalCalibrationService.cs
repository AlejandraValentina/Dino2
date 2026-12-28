using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Dino2.Core;
using Dino2.Core.Calibration;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

namespace Dino2.Storage;

/// <summary>Runs calibration evaluations through the certified physical solvers and their existing guards.</summary>
public static class PhysicalCalibrationService
{
    private sealed record PropagatedInputSource(string Name, IReadOnlyList<PhysicalMeasuredInput> Inputs, double[,] Covariance, Func<double[], double[]>? Center = null);

    private static readonly JsonSerializerOptions CampaignJson = new(JsonSerializerDefaults.Web)
    { PropertyNameCaseInsensitive = true, WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private static readonly JsonSerializerOptions ConfigJson = new(JsonSerializerDefaults.Web)
    { IgnoreReadOnlyProperties = true, Converters = { new JsonStringEnumConverter() } };
    private static readonly ObservationOperatorRegistry ExperimentalOperators = Dino2ExperimentalObservationOperators.CreateRegistry();
    private static readonly ObservationOperatorRegistry SolverDerivedOperators = Dino2ExperimentalObservationOperators.CreateSolverDerivedRegistry();

    /// <summary>Profile a physical parameter by fixing it at every grid point and rerunning the physical optimizer for nuisance terms.</summary>
    public static LikelihoodProfileResult Profile(string campaignPath, string parameterName, IReadOnlyList<double> grid,
        int startsPerPoint = 2, int maximumEvaluationsPerPoint = 1200, double deltaObjectiveThreshold = 3.841459,
        CancellationToken cancellation = default, Action<int, double, double>? progress = null)
    {
        string full = Path.GetFullPath(campaignPath);
        var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(full), CampaignJson)
            ?? throw new InvalidDataException("Physical calibration campaign is empty.");
        int index = Array.FindIndex(campaign.Parameters.ToArray(), p => p.Name == parameterName);
        if (index < 0 || campaign.Parameters[index].IsFixed) throw new ArgumentException("Profile parameter must exist and be free.");
        var original = campaign.Parameters[index];
        if (grid.Count < 3 || grid.Any(v => !double.IsFinite(v) || v < original.Lower || v > original.Upper) ||
            grid.Distinct().Count() != grid.Count || startsPerPoint < 1 || maximumEvaluationsPerPoint < 1 ||
            !double.IsFinite(deltaObjectiveThreshold) || !(deltaObjectiveThreshold > 0))
            throw new ArgumentException("Invalid physical profile grid or execution controls.");

        string configPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(full)!, campaign.ConfigurationFile));
        byte[] bytes = File.ReadAllBytes(configPath);
        var state = PhysicalModel.Load(campaign, configPath, bytes);
        ValidateCampaign(campaign, state);
        string? radiationWarmStart = campaign.RadiationWarmStartFile is { } file
            ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(configPath)!, file)) : null;
        string scratch = Path.Combine(Path.GetTempPath(), "dino2-physical-profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        var points = new List<LikelihoodProfilePoint>();
        try
        {
            int pointIndex = 0; double best = double.PositiveInfinity;
            foreach (double value in grid.Order())
            {
                cancellation.ThrowIfCancellationRequested();
                var parameters = campaign.Parameters.ToArray();
                parameters[index] = original with { Initial = value, IsFixed = true };
                var pointCampaign = campaign with { Name = $"{campaign.Name}-profile-{parameterName}-{value:R}",
                    ConfigurationFile = "base.json", Parameters = parameters, Seed = unchecked(campaign.Seed + pointIndex),
                    Starts = startsPerPoint, MaximumEvaluations = maximumEvaluationsPerPoint, ResumeFrom = null,
                    RadiationWarmStartFile = radiationWarmStart };
                string basePath = Path.Combine(scratch, $"base-{pointIndex}.json");
                var vector = parameters.Select(p => p.Initial).ToArray();
                var configurationParameters = parameters.Select((p, i) => i == index ? p with { IsFixed = false } : p).ToArray();
                state.Save(basePath, pointCampaign with { Parameters = configurationParameters }, parameters.Select((p, i) => (p.Name, vector[i]))
                    .ToDictionary(p => p.Name, p => p.Item2, StringComparer.Ordinal));
                pointCampaign = pointCampaign with { ConfigurationFile = Path.GetFileName(basePath) };
                string pointCampaignPath = Path.Combine(scratch, $"campaign-{pointIndex}.json");
                string pointResultPath = Path.Combine(scratch, $"fit-{pointIndex}.json");
                File.WriteAllText(pointCampaignPath, JsonSerializer.Serialize(pointCampaign, CampaignJson));
                try
                {
                    var result = Run(pointCampaignPath, pointResultPath, cancellation);
                    var fit = result.Optimization;
                    best = Math.Min(best, fit.WeightedObjective);
                    var values = fit.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                    bool nuisanceBoundary = fit.Parameters.Where(p => p.Name != parameterName).Any(p => p.BoundaryActive);
                    points.Add(new(value, fit.WeightedObjective, 0, values, fit.BudgetExhausted, fit.InvalidEvaluationsByState, nuisanceBoundary)
                    {
                        ObjectiveEvaluations = fit.Evaluations, SearchSolverRuns = result.SearchSolverRuns,
                        DiagnosticSolverRuns = result.DiagnosticSolverRuns, FinalSolverRuns = result.FinalSolverRuns
                    });
                }
                catch (CalibrationEvaluationException ex) when (ex.State == "NoValidEvaluation")
                {
                    var saved = JsonSerializer.Deserialize<PhysicalCheckpoint>(
                        File.ReadAllText(pointResultPath + ".checkpoint.json"), CampaignJson)!;
                    var snapshot = saved.ContinuationState!.Value.Deserialize<PhysicalContinuation>(CheckpointJson)!;
                    points.Add(new(value, double.PositiveInfinity, double.PositiveInfinity,
                        new Dictionary<string, double>(), saved.CompletedEvaluations >= maximumEvaluationsPerPoint,
                        snapshot.Search.InvalidStates, false)
                    {
                        ObjectiveEvaluations = saved.CompletedEvaluations, SearchSolverRuns = snapshot.SearchSolverRuns,
                        DiagnosticSolverRuns = 0, FinalSolverRuns = 0
                    });
                }
                progress?.Invoke(++pointIndex, value, best);
            }
            return LikelihoodProfiles.Summarize(parameterName, points, deltaObjectiveThreshold,
                "physical conditional profile; every grid point reruns the active solver and reoptimizes nuisance parameters");
        }
        finally { try { Directory.Delete(scratch, true); } catch (IOException) { } }
    }

    public static PhysicalSyntheticTruth GenerateSynthetic(string designPath, string campaignOutputPath,
        string? truthOutputPath = null, CancellationToken cancellation = default)
    {
        string designFullPath = Path.GetFullPath(designPath);
        var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(designFullPath), CampaignJson)
            ?? throw new InvalidDataException("Synthetic physical design is empty.");
        string sourceConfiguration = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(designFullPath)!, design.Campaign.ConfigurationFile));
        byte[] sourceBytes = File.ReadAllBytes(sourceConfiguration);
        string configHash = Convert.ToHexString(SHA256.HashData(sourceBytes));
        var state = PhysicalModel.Load(design.Campaign, sourceConfiguration, sourceBytes);
        ValidateCampaign(design.Campaign with { DataClass = "synthetic" }, state);
        var known = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in design.Campaign.Parameters)
        {
            if (!design.KnownParameters.TryGetValue(p.Name, out double value))
                throw new InvalidDataException($"Synthetic truth is missing parameter {p.Name}.");
            if (!double.IsFinite(value) || value < p.Lower || value > p.Upper || p.IsFixed && value != p.Initial)
                throw new InvalidDataException($"Synthetic truth for {p.Name} is outside its declared physical bounds.");
            known[p.Name] = value;
        }
        if (design.KnownParameters.Keys.Any(k => !known.ContainsKey(k))) throw new InvalidDataException("Synthetic truth names an unknown parameter.");
        if (!double.IsFinite(design.NoiseStandardDeviations) || design.NoiseStandardDeviations < 0)
            throw new InvalidDataException("Synthetic noise scale must be finite and nonnegative.");
        var outputConfigurationPath = Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(campaignOutputPath))!, sourceConfiguration);
        var outputCampaign = design.Campaign with { ConfigurationFile = outputConfigurationPath, DataClass = "synthetic", ResumeFrom = null };
        var truthVector = outputCampaign.Parameters.Select(p => known[p.Name]).ToArray();
        var generated = state.Evaluate(outputCampaign, truthVector, cancellation,
            ConditionalCenters(state.CdInputSources(outputCampaign).ToArray(), state, truthVector));
        var rng = new Random(design.NoiseSeed);
        double Normal() { double u1 = 1 - rng.NextDouble(), u2 = 1 - rng.NextDouble(); return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2); }
        var observations = outputCampaign.Observations.Select(o => o with
        {
            Measured = generated.Predictions[o.Id] + design.NoiseStandardDeviations * o.StandardUncertainty * Normal()
        }).ToArray();
        outputCampaign = outputCampaign with { Observations = observations };
        WriteJsonAtomic(campaignOutputPath, outputCampaign);
        string truthPath = truthOutputPath ?? Path.GetFullPath(campaignOutputPath) + ".truth.json";
        var truth = new PhysicalSyntheticTruth(outputCampaign.Name, outputCampaign.SolverKind, configHash,
            state.ModelId, state.Revision, design.NoiseSeed, design.NoiseStandardDeviations, known,
            generated.Predictions, generated.Runs);
        WriteJsonAtomic(truthPath, truth);
        return truth;
    }

    public static void Review(PhysicalCalibrationCampaign campaign, string campaignDirectory)
    {
        string configuration = Path.GetFullPath(Path.Combine(campaignDirectory, campaign.ConfigurationFile));
        ValidateCampaign(campaign, PhysicalModel.Load(campaign, configuration, File.ReadAllBytes(configuration)));
    }

    public static PhysicalCalibrationResult Run(string campaignPath, string resultPath,
        CancellationToken cancellation = default, Action<CalibrationProgress>? progress = null,
        string? continuationCheckpoint = null)
    {
        string campaignFullPath = Path.GetFullPath(campaignPath);
        var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(campaignFullPath), CampaignJson)
            ?? throw new InvalidDataException("Empty physical calibration campaign.");
        if (continuationCheckpoint is not null)
            campaign = campaign with { ResumeFrom = Path.GetFullPath(continuationCheckpoint), ResumeMode = "continue" };
        string configPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(campaignFullPath)!, campaign.ConfigurationFile));
        byte[] configBytes = File.ReadAllBytes(configPath);
        string configHash = Convert.ToHexString(SHA256.HashData(configBytes));
        string campaignContractHash = HashJson(campaign with { ResumeFrom = null, ResumeMode = "approximate-restart", MaximumEvaluations = 0 });
        string observationsHash = HashJson(new { campaign.Observations, campaign.CovarianceBlocks, campaign.CovarianceModels });
        string bindingsHash = HashJson(new { campaign.Parameters, campaign.Bindings });
        string controlsHash = HashJson(new { campaign.Seed, campaign.Starts,
            campaign.MaximumParallelConditions, campaign.CacheCapacity });
        var state = PhysicalModel.Load(campaign, configPath, configBytes);
        ValidateCampaign(campaign, state);
        if (state.RadiationWarmStartSha256 is { } initialHash)
            controlsHash = HashJson(new { Controls = controlsHash, RadiationWarmStartSha256 = initialHash });

        var propagatedInputSources = InputSources(campaign, state);
        bool includesCd = ContainsCd(propagatedInputSources);
        PhysicalCheckpoint? resumed = null;
        PhysicalContinuation? continuation = null;
        if (!string.IsNullOrWhiteSpace(campaign.ResumeFrom))
        {
            string checkpointPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(campaignFullPath)!, campaign.ResumeFrom));
            resumed = JsonSerializer.Deserialize<PhysicalCheckpoint>(File.ReadAllText(checkpointPath), CampaignJson)
                ?? throw new InvalidDataException("Resume checkpoint is empty.");
            if (resumed.Version is not (3 or 4) || resumed.ConfigurationSha256 != configHash || resumed.SolverKind != campaign.SolverKind ||
                resumed.ModelId != state.ModelId || resumed.Revision != state.Revision ||
                resumed.CampaignContractSha256 != campaignContractHash || resumed.ObservationsSha256 != observationsHash ||
                resumed.BindingsSha256 != bindingsHash || resumed.ControlsSha256 != controlsHash)
                throw new InvalidDataException("Checkpoint is incompatible: base configuration, observations/sigmas, bindings, controls, or solver revision changed.");
            if (campaign.ResumeMode == "exact-replay")
            {
                if (resumed.ResumeSemantics is not ("deterministic-replay-capable" or "optimizer-continuation-capable") ||
                    campaign.MaximumEvaluations < resumed.MaximumEvaluationsAtCheckpoint ||
                    resumed.RuntimeFingerprint != (resumed.Version == 3 ? LegacyRuntimeFingerprint() : RuntimeFingerprint()))
                    throw new InvalidDataException("Exact replay requires a compatible deterministic checkpoint, the same runtime fingerprint, and an equal or larger objective budget.");
                // Replaying from the immutable initial vector/seed reconstructs the exact optimizer sequence.
            }
            else if (campaign.ResumeMode == "continue")
            {
                if (resumed.Version != 4 || resumed.ResumeSemantics != "optimizer-continuation-capable" ||
                    campaign.Seed != resumed.Seed || campaign.MaximumEvaluations != resumed.MaximumEvaluationsAtCheckpoint ||
                    resumed.RuntimeFingerprint != RuntimeFingerprint() || resumed.ContinuationState is not { } payload ||
                    resumed.ContinuationSha256 != HashJson(payload))
                    throw new InvalidDataException("Continuation requires an intact optimizer snapshot, the original objective budget and seed, and the same runtime and software build.");
                continuation = payload.Deserialize<PhysicalContinuation>(CheckpointJson)
                    ?? throw new InvalidDataException("Checkpoint optimizer snapshot is empty.");
                if (continuation.Search.Evaluations != resumed.CompletedEvaluations)
                    throw new InvalidDataException("Checkpoint evaluation counts disagree.");
            }
            else if (campaign.ResumeMode == "approximate-restart")
            {
                campaign = campaign with
                {
                    Parameters = campaign.Parameters.Select(p => resumed.BestParameters.TryGetValue(p.Name, out double v) && !p.IsFixed ? p with { Initial = v } : p).ToArray(),
                    Seed = unchecked(campaign.Seed + Math.Max(1, resumed.CompletedEvaluations))
                };
            }
            else throw new InvalidDataException("ResumeMode must be continue, exact-replay or approximate-restart.");
        }

        var problem = new CalibrationProblem(campaign.Name, "physical-solver", campaign.Parameters,
            campaign.Observations.Select(o => new CalibrationObservation(o.Id, o.Observable, o.Measured,
                o.StandardUncertainty, new Dictionary<string, double>())).ToArray(), campaign.DataClass, campaignFullPath,
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(campaignFullPath))), campaign.CovarianceBlocks, campaign.CovarianceModels);
        var cache = new PhysicalEvaluationCache(campaign.CacheCapacity);
        if (continuation is not null) cache.Restore(continuation.Evaluations, continuation.CacheInvalidStates);
        int solverEvaluations = continuation?.SolverEvaluations ?? 0;
        PhysicalEvaluation Evaluate(double[] vector, IReadOnlyDictionary<string, double>? overrides = null)
        {
            try
            {
                var evaluation = state.Evaluate(campaign, vector, cancellation, overrides ?? ConditionalCenters(propagatedInputSources, state, vector));
                solverEvaluations += evaluation.Runs.Count;
                return evaluation;
            }
            catch (CalibrationEvaluationBatchException ex)
            {
                solverEvaluations += ex.CompletedRuns.Count;
                throw;
            }
        }
        PhysicalInputPropagationDiagnostic? inputPropagation = null;
        Func<double[], IReadOnlyList<CalibrationCovarianceBlock>>? covarianceProvider = null;
        var covarianceCache = new Dictionary<string, CovarianceCacheEntry>(StringComparer.Ordinal);
        var covarianceOrder = new Queue<string>();
        foreach (var entry in continuation?.Covariances ?? [])
        {
            covarianceCache.Add(entry.Key, entry);
            covarianceOrder.Enqueue(entry.Key);
        }
        if (propagatedInputSources.Count > 0)
        {
            string[] observationIds = campaign.Observations.Select(o => o.Id).ToArray();
            var allInputs = propagatedInputSources.SelectMany(source => source.Inputs).ToArray();
            var combinedInputCovariance = CombineInputCovariance(propagatedInputSources);
            covarianceProvider = vector =>
            {
                string vectorKey = VectorKey(vector);
                if (covarianceCache.TryGetValue(vectorKey, out var existing))
                {
                    inputPropagation = existing.Diagnostic;
                    return [existing.Block];
                }

                var baseResult = cache.GetOrEvaluate(vector, () => Evaluate(vector));
                int n = campaign.Observations.Count;
                var indices = campaign.Observations.Select((o, i) => (o.Id, o.Observable, i))
                    .ToDictionary(x => x.Id + "\u001f" + x.Observable, x => x.i, StringComparer.Ordinal);
                var total = new double[n, n];
                for (int i = 0; i < n; i++) total[i, i] = Math.Pow(campaign.Observations[i].StandardUncertainty, 2);
                var parameterValues = campaign.Parameters.Select((p, i) => (p.Name, vector[i]))
                    .ToDictionary(p => p.Name, p => p.Item2, StringComparer.Ordinal);
                foreach (var block in (campaign.CovarianceBlocks ?? []).Concat((campaign.CovarianceModels ?? []).Select(m => m.Materialize(parameterValues))))
                {
                    int[] positions = block.ObservationIds.Select(key => indices[key.Condition + "\u001f" + key.Observable]).ToArray();
                    for (int i = 0; i < positions.Length; i++) for (int j = 0; j < positions.Length; j++)
                        total[positions[i], positions[j]] = block.Covariance[i][j];
                }

                var inputs = allInputs;
                double[] centers = propagatedInputSources.SelectMany(source => source.Center?.Invoke(vector) ??
                    source.Inputs.Select(input => input.Value).ToArray()).ToArray();
                double[] Map(double[] geometry)
                {
                    var overrides = inputs.Select((input, i) => (input, i)).ToDictionary(
                        x => state.NormalizeBinding(x.input.JsonPath), x => geometry[x.i], StringComparer.Ordinal);
                    bool atMean = centers.SequenceEqual(geometry);
                    var evaluation = atMean ? baseResult : Evaluate(vector, overrides);
                    return observationIds.Select(id => evaluation.Predictions.TryGetValue(id, out double value)
                        ? value : throw new CalibrationEvaluationException("GeometryObservableUnavailable", $"Geometry propagation has no solver prediction for {id}." )).ToArray();
                }
                var inputMeasurements = inputs.Select((input, i) => new GeometryMeasurement(input.Name, centers[i], input.Unit)).ToArray();
                GeometryUncertaintyResult? geometryPropagated = null;
                CdDifferentialPropagation.Result? cdPropagated = null;
                try
                {
                    if (includesCd)
                        cdPropagated = CdDifferentialPropagation.Evaluate(centers, combinedInputCovariance, Map);
                    else
                        geometryPropagated = GeometryUncertaintyPropagation.Linearize(inputMeasurements, combinedInputCovariance, Map, observationIds);
                }
                catch (Exception ex) when (ex is ArgumentException or ArithmeticException or InvalidOperationException)
                { throw new CalibrationEvaluationException("InputUncertaintyPropagationFailed", ex.Message); }

                var propagated = cdPropagated?.Covariance ?? geometryPropagated!.Covariance;
                for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) total[i, j] += propagated[i][j];
                var combined = Enumerable.Range(0, n).Select(i => (IReadOnlyList<double>)Enumerable.Range(0, n).Select(j => total[i, j]).ToArray()).ToArray();
                var resultBlock = new CalibrationCovarianceBlock("physical-observation-plus-measured-inputs",
                    campaign.Observations.Select(o => new CalibrationCovarianceKey(o.Id, o.Observable)).ToArray(), combined);
                inputPropagation = new(inputs.Select(i => i.Name).ToArray(), observationIds,
                    cdPropagated?.Responses ?? geometryPropagated!.Sensitivity, propagated,
                    cdPropagated?.Modes.Count ?? CovarianceSubspace.Factor(combinedInputCovariance).Rank,
                    includesCd ? "central differences along standardized covariance modes at 0.25 and 0.5 mode sigma" : geometryPropagated!.Method,
                    "Map conditioning describes fixed inputs given the controlled nodes. Parameter priors are specified independently by the campaign.")
                {
                    InputModes = cdPropagated?.Modes,
                    RelativeDifferentialDisagreement = cdPropagated?.Disagreement,
                    ResolutionStatus = cdPropagated?.Status
                };
                covarianceCache[vectorKey] = new(vectorKey, resultBlock, inputPropagation);
                covarianceOrder.Enqueue(vectorKey);
                while (covarianceCache.Count > 12 && covarianceOrder.TryDequeue(out string? oldest))
                    covarianceCache.Remove(oldest);
                return [resultBlock];
            };
        }
        string checkpointOutput = Path.GetFullPath(resultPath) + ".checkpoint.json";
        CalibrationSearchState? terminalSearch = continuation?.Search;
        int lastSearchRuns = continuation?.SearchSolverRuns ?? solverEvaluations;
        void SaveCheckpoint(CalibrationSearchState search, CalibrationResult? diagnosticFit = null, PhysicalEvaluation? finalEvaluation = null)
        {
            terminalSearch = search;
            if (diagnosticFit is null) lastSearchRuns = solverEvaluations;
            var snapshot = new PhysicalContinuation(search, cache.Snapshot(), cache.InvalidStateCounts,
                covarianceOrder.Select(key => covarianceCache[key]).ToArray(), solverEvaluations,
                lastSearchRuns, diagnosticFit, finalEvaluation, inputPropagation);
            var payload = JsonSerializer.SerializeToElement(snapshot, CheckpointJson);
            var bestParameters = campaign.Parameters.Select((p, i) => (p.Name, search.BestVector[i]))
                .ToDictionary(p => p.Name, p => p.Item2, StringComparer.Ordinal);
            WriteJsonAtomic(checkpointOutput, new PhysicalCheckpoint(campaignFullPath, configHash, 4, campaignContractHash,
                observationsHash, bindingsHash, controlsHash, "optimizer-continuation-capable",
                campaign.SolverKind, state.ModelId, state.Revision, campaign.Seed, search.Evaluations,
                double.IsFinite(search.BestObjective) ? search.BestObjective : double.MaxValue, bestParameters,
                cache.InvalidStateCounts, DateTimeOffset.UtcNow, campaign.MaximumEvaluations, RuntimeFingerprint())
            { ContinuationState = payload, ContinuationSha256 = HashJson(payload) });
        }

        double Predict(double[] parameters, CalibrationObservation observation)
        {
            cancellation.ThrowIfCancellationRequested();
            var evaluated = cache.GetOrEvaluate(parameters, () => Evaluate(parameters));
            if (!evaluated.Predictions.TryGetValue(observation.Condition, out double predicted))
                throw new CalibrationEvaluationException("ObservableUnavailable", $"No solver value for observation {observation.Condition}.");
            return predicted;
        }

        CalibrationResult? fit = continuation?.DiagnosticFit;
        if (fit is null)
        {
            fit = CalibrationEngine.Run(problem, Predict, campaign.Seed, campaign.Starts, campaign.MaximumEvaluations,
                cancellation: cancellation, progress: progress, covarianceProvider: covarianceProvider,
                continuation: continuation?.Search, checkpoint: search => SaveCheckpoint(search),
                searchMethod: campaign.SearchMethod ?? "coordinate", verifySensitivitySteps: campaign.VerifySensitivitySteps);
            SaveCheckpoint(terminalSearch!, fit);
        }
        cancellation.ThrowIfCancellationRequested();
        int diagnosticsEnd = solverEvaluations - (continuation?.FinalEvaluation?.Runs.Count ?? 0);
        var best = fit.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        var vector = campaign.Parameters.Select(p => best[p.Name]).ToArray();
        PhysicalEvaluation? final = continuation?.FinalEvaluation;
        if (final is null)
        {
            _ = covarianceProvider?.Invoke(vector);
            diagnosticsEnd = solverEvaluations;
            final = Evaluate(vector);
            SaveCheckpoint(terminalSearch!, fit, final);
        }
        else inputPropagation = continuation!.FinalInputPropagation;
        var calibratedPath = Path.GetFullPath(resultPath) + ".calibrated.json";
        state.Save(calibratedPath, campaign, best, ConditionalCenters(propagatedInputSources, state, vector));
        string key = MakeCacheKey(configHash, vector, state.ModelId, state.Revision);
        var result = new PhysicalCalibrationResult(campaign.Name, campaign.SolverKind, configHash, state.ModelId,
            state.Revision, fit, final.Runs, calibratedPath, solverEvaluations, key,
            campaign.DataClass == "synthetic" ? "synthetic-solver-verification-only" : "experimental-development-calibration")
        {
            CalibratedMapNodes = state.MapNodeDiagnostics(campaign, best, fit), InputUncertaintyPropagation = inputPropagation,
            SearchSolverRuns = lastSearchRuns,
            DiagnosticSolverRuns = diagnosticsEnd - lastSearchRuns,
            FinalSolverRuns = solverEvaluations - diagnosticsEnd
        };
        if (includesCd)
            result = result.WithNumericalAssessment(inputPropagation?.ResolutionStatus == "PerturbationSensitive"
                ? "NumericallyUnresolved" : "PendingDifferentialRefinement");
        WriteJsonAtomic(resultPath, result);
        return result;
    }

    /// <summary>Automatically runs spatial, temporal, periodic and joint variants of one physical campaign.</summary>
    public static PhysicalRefinementResult Refine(string campaignPath, string resultPath, string? fitPath = null,
        double maximumNumericalBudgetSigma = .3, CancellationToken cancellation = default)
    {
        string fullCampaign = Path.GetFullPath(campaignPath);
        byte[] campaignBytes = File.ReadAllBytes(fullCampaign);
        var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(fullCampaign), CampaignJson)
            ?? throw new InvalidDataException("Empty physical refinement campaign.");
        string configPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fullCampaign)!, campaign.ConfigurationFile));
        byte[] configBytes = File.ReadAllBytes(configPath);
        string configHash = Convert.ToHexString(SHA256.HashData(configBytes));
        var state = PhysicalModel.Load(campaign, configPath, configBytes);
        ValidateCampaign(campaign, state);
        if (!(maximumNumericalBudgetSigma > 0) || !double.IsFinite(maximumNumericalBudgetSigma))
            throw new ArgumentOutOfRangeException(nameof(maximumNumericalBudgetSigma));

        double[] vector = campaign.Parameters.Select(p => p.Initial).ToArray();
        PhysicalCalibrationResult? fit = null;
        if (fitPath is not null)
        {
            fit = JsonSerializer.Deserialize<PhysicalCalibrationResult>(File.ReadAllText(fitPath), CampaignJson)
                ?? throw new InvalidDataException("Physical fit result is empty.");
            if (fit.ConfigurationSha256 != configHash || fit.SolverKind != campaign.SolverKind || fit.Name != campaign.Name ||
                fit.Optimization.InputSha256 != Convert.ToHexString(SHA256.HashData(campaignBytes)))
                throw new InvalidDataException("Refinement fit does not match campaign identity, solver and base configuration.");
            var fitted = fit.Optimization.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
            vector = campaign.Parameters.Select(p => fitted[p.Name]).ToArray();
        }

        var sources = InputSources(campaign, state);
        var centers = ConditionalCenters(sources, state, vector);
        var baseline = state.Evaluate(campaign, vector, cancellation, centers);
        var cdInputs = ContainsCd(sources) ? sources.SelectMany(source => source.Inputs).ToArray() : [];
        var cdCovariance = cdInputs.Length == 0 ? null : CombineInputCovariance(sources);

        CdDifferentialPropagation.Result? Differential(PhysicalModel model, PhysicalEvaluation nominal,
            List<PhysicalSolverRunRecord> probeRuns)
        {
            if (cdCovariance is null) return null;
            double[] mean = cdInputs.Select(input => centers?.GetValueOrDefault(model.NormalizeBinding(input.JsonPath), input.Value) ?? input.Value).ToArray();
            return CdDifferentialPropagation.Evaluate(mean, cdCovariance, values =>
            {
                if (mean.SequenceEqual(values))
                    return campaign.Observations.Select(observation => nominal.Predictions[observation.Id]).ToArray();
                PhysicalEvaluation perturbed;
                try
                {
                    perturbed = model.Evaluate(campaign, vector, cancellation,
                        cdInputs.Select((input, i) => (model.NormalizeBinding(input.JsonPath), values[i]))
                            .ToDictionary(pair => pair.Item1, pair => pair.Item2, StringComparer.Ordinal));
                    probeRuns.AddRange(perturbed.Runs);
                }
                catch (CalibrationEvaluationBatchException ex)
                {
                    probeRuns.AddRange(ex.CompletedRuns);
                    throw;
                }
                return campaign.Observations.Select(observation => perturbed.Predictions[observation.Id]).ToArray();
            });
        }
        var baselineProbes = new List<PhysicalSolverRunRecord>();
        CdDifferentialPropagation.Result? baseDifferential = null;
        string? baselineCdFailure = null;
        try { baseDifferential = Differential(state, baseline, baselineProbes); }
        catch (CalibrationEvaluationBatchException ex)
        {
            baselineCdFailure = string.Join(" | ", ex.Failures.Select(failure => $"{failure.State}: {failure.Message}"));
        }
        catch (CalibrationEvaluationException ex)
        {
            baselineCdFailure = $"{ex.State}: {ex.Message}";
        }
        string scratch = Path.Combine(Path.GetTempPath(), "dino2-refinement-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            var (suggested, available) = state.SuggestRefinementControls();
            var categories = new List<PhysicalRefinementCategoryResult>();
            foreach (string category in new[] { "spatial", "temporal", "periodic", "joint" })
            {
                cancellation.ThrowIfCancellationRequested();
                if (!suggested.TryGetValue(category, out var overrides) || overrides.Count == 0)
                {
                    bool atLimit = category == "joint" ? available.Count > 0 : available.Contains(category);
                    categories.Add(new(category, atLimit ? "AtControlLimit" : "NotApplicable", atLimit
                        ? "No stricter setting exists within the validated solver limits."
                        : "The active configuration has no control for this refinement.", null, []));
                    continue;
                }
                if (campaign.RadiationWarmStartFile is not null)
                {
                    categories.Add(new(category, "AtControlLimit",
                        "This refinement requires a separately certified compatible radiation restart for the changed mesh or controls.", null, [])
                    { EffectiveOverrides = overrides });
                    continue;
                }
                var probes = new List<PhysicalSolverRunRecord>();
                int nominalRuns = 0;
                try
                {
                    string variantConfig = Path.Combine(scratch, category + ".json");
                    state.SaveRefinementVariant(variantConfig, campaign, vector, overrides);
                    byte[] variantBytes = File.ReadAllBytes(variantConfig);
                    var variantState = PhysicalModel.Load(campaign, variantConfig, variantBytes);
                    var evaluation = variantState.Evaluate(campaign, vector, cancellation, centers);
                    nominalRuns = evaluation.Runs.Count;
                    var variantDifferential = baseDifferential is null ? null : Differential(variantState, evaluation, probes);
                    var comparisons = new List<CdDifferentialRefinement>();
                    if (baseDifferential is not null && variantDifferential is not null)
                        for (int i = 0; i < campaign.Observations.Count; i++)
                        {
                            var reference = baseDifferential.Responses[i];
                            var refined = variantDifferential.Responses[i];
                            double norm = Math.Sqrt(refined.Sum(value => value * value));
                            double change = Math.Sqrt(reference.Zip(refined, (a, b) => (a - b) * (a - b)).Sum()) / Math.Max(norm, 1e-15);
                            string resolution = baseDifferential.Disagreement[i] > .1 || variantDifferential.Disagreement[i] > .1
                                ? "PerturbationSensitive" : change > .1 ? "NumericallyUnresolved" : norm == 0 ? "VanishingDifferential" : "AgreesWithBaseline";
                            comparisons.Add(new(campaign.Observations[i].Id, norm, change, resolution));
                        }
                    var runs = new[] { baseline }.Concat([evaluation]).Select((run, i) => new RefinementRun(
                        i == 0 ? "baseline" : category, i == 0 ? "base" : string.Join(";", overrides.Where(p => p.Key.EndsWith(".cells", StringComparison.Ordinal)).Select(p => p.Key + "=" + p.Value.ToString("G", System.Globalization.CultureInfo.InvariantCulture))),
                        i == 0 ? "base" : string.Join(";", overrides.Where(p => p.Key.EndsWith("maximumStepDeg", StringComparison.Ordinal)).Select(p => p.Key + "=" + p.Value.ToString("G", System.Globalization.CultureInfo.InvariantCulture))),
                        i == 0 ? "base" : string.Join(";", overrides.Where(p => p.Key.EndsWith("periodicTolerance", StringComparison.Ordinal)).Select(p => p.Key + "=" + p.Value.ToString("G", System.Globalization.CultureInfo.InvariantCulture))),
                        run.Predictions)).ToArray();
                    var sigma = campaign.Observations.ToDictionary(o => o.Id, o => o.StandardUncertainty, StringComparer.Ordinal);
                    var compared = RefinementCampaigns.Compare(runs, sigma,
                        campaign.Observations.ToDictionary(o => o.Id, _ => maximumNumericalBudgetSigma, StringComparer.Ordinal));
                    categories.Add(new(category, "Evaluated", "Variants were generated from the active solver configuration and executed through the physical solver.", compared,
                        baseline.Runs.Concat(evaluation.Runs).ToArray())
                    { EffectiveOverrides = overrides, CdDifferentials = comparisons,
                        AdditionalNominalSolverRuns = nominalRuns, PerturbationSolverRuns = probes });
                }
                catch (CalibrationEvaluationBatchException ex)
                {
                    categories.Add(new(category, "Failed", ex.Message, null, nominalRuns == 0 ? ex.CompletedRuns : [])
                    { EffectiveOverrides = overrides, PerturbationSolverRuns = probes,
                        AdditionalNominalSolverRuns = nominalRuns == 0 ? ex.CompletedRuns.Count : nominalRuns });
                }
                catch (Exception ex) when (ex is CalibrationEvaluationException or ArgumentException or InvalidDataException)
                {
                    categories.Add(new(category, "Failed", ex.Message, null, ex is CalibrationEvaluationException { Run: { } run } ? [run] : [])
                    { EffectiveOverrides = overrides, AdditionalNominalSolverRuns = nominalRuns, PerturbationSolverRuns = probes });
                }
            }
            string vectorHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(
                string.Join("|", vector.Select(BitConverter.DoubleToInt64Bits)))));
            string[] budgetExceeded = categories.Where(category => category.ErrorBudget is not null)
                .SelectMany(category => category.ErrorBudget!.Observables.Where(observable =>
                    observable.NumericalToExperimentalRatio > category.ErrorBudget.PerObservableBudgetSigma[observable.Observable]))
                .Select(observable => observable.Observable).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            string assessment = baselineCdFailure is null ? PhysicalRefinementResult.Assess(categories, budgetExceeded.Length > 0)
                : "NumericallyUnresolved";
            var result = new PhysicalRefinementResult(campaign.Name, configHash, campaign.SolverKind, vectorHash, categories,
                "Automatic solver-in-the-loop variants: spatial mesh ×1.5 (capped at 256 cells), maximum crank step ÷2, periodic tolerance ÷2 within the existing solver validation bounds, and their joint combination. The reported per-observable spread is compared with declared experimental standard uncertainty; numerical and experimental terms remain separate.",
                campaign.DataClass == "synthetic" ? "synthetic-solver-verification-only" : "experimental-development-refinement")
            {
                ObservablesExceedingNumericalBudget = budgetExceeded,
                NumericalIdentificationStatus = assessment,
                ObservablesWithUnresolvedCd = baselineCdFailure is not null ? campaign.Observations.Select(observation => observation.Id).ToArray() :
                    categories.SelectMany(category => category.CdDifferentials)
                    .Where(differential => differential.Status is "NumericallyUnresolved" or "PerturbationSensitive")
                    .Select(differential => differential.ObservationId).Distinct(StringComparer.Ordinal).ToArray(),
                BaselinePerturbationSolverRuns = baselineProbes,
                BaselineCdFailure = baselineCdFailure,
                SolverEvaluations = baseline.Runs.Count + baselineProbes.Count + categories.Sum(category =>
                    category.AdditionalNominalSolverRuns + category.PerturbationSolverRuns.Count),
                AuditedFit = cdCovariance is not null ? fit?.WithNumericalAssessment(assessment) : null
            };
            WriteJsonAtomic(resultPath, result);
            return result;
        }
        finally { try { Directory.Delete(scratch, true); } catch (IOException) { } }
    }

    private static void ValidateCampaign(PhysicalCalibrationCampaign c, PhysicalModel state)
    {
        if (string.IsNullOrWhiteSpace(c.Name) || c.SolverKind != state.Kind || c.DataClass is not ("synthetic" or "experimental-raw" or "experimental-digitized"))
            throw new InvalidDataException("Campaign identity, solver kind, or data class is invalid.");
        if (c.RadiationWarmStartFile is not null && c.SolverKind != "multi-two-stroke")
            throw new InvalidDataException("Radiation warm starts require a 2T network.");
        if (c.ResumeMode is not ("continue" or "exact-replay" or "approximate-restart"))
            throw new InvalidDataException("ResumeMode must be continue, exact-replay or approximate-restart.");
        if (c.Parameters.Count == 0 || c.Observations.Count == 0 || c.MaximumEvaluations < 1 || c.Starts < 1 ||
            c.MaximumParallelConditions < 1 || c.CacheCapacity < 1)
            throw new InvalidDataException("Campaign must contain parameters and observations and positive run controls.");
        if (c.Observations.Select(o => o.Id).Distinct(StringComparer.Ordinal).Count() != c.Observations.Count)
            throw new InvalidDataException("Physical observation IDs must be unique.");
        foreach (var o in c.Observations)
        {
            if (string.IsNullOrWhiteSpace(o.Id) || o.Rpm < 1 || string.IsNullOrWhiteSpace(o.Observable) ||
                !double.IsFinite(o.Measured) || !(o.StandardUncertainty > 0) || !double.IsFinite(o.StandardUncertainty))
                throw new InvalidDataException($"Invalid measurement {o.Id}.");
            string expected = ObservableUnit(c.SolverKind, o.Observable);
            if (o.Unit != expected) throw new InvalidDataException($"{o.Id}: {o.Observable} requires units {expected}, not {o.Unit}.");
            if (string.IsNullOrWhiteSpace(o.Plane))
                throw new InvalidDataException($"{o.Id}: an explicit sensor/derived-observable plane is required.");
            if (AcousticMouthObservation.IsReflection(o.Observable))
                AcousticMouthObservation.Validate(o, c.SolverKind);
            else if (PhysicalTraceObservations.IsSpecialized(o.Observable))
                PhysicalTraceObservations.Validate(o, c.SolverKind);
            else if (o.Plane == "solver-derived")
            {
                if (o.SensorResponse is not null)
                    throw new InvalidDataException($"{o.Id}: solver-derived observations cannot carry an unrelated experimental sensor response.");
                if (o.OperatorId is not null)
                {
                    string family = Dino2ExperimentalObservationOperators.SolverDerivedOperatorFor(o.Observable) ??
                        throw new InvalidDataException($"{o.Id}: observable {o.Observable} has no solver-derived observation operator.");
                    if (o.OperatorId != family + ":" + o.Observable || o.Route is null || o.Component is null || o.PositionM is null)
                        throw new InvalidDataException($"{o.Id}: solver-derived operator {o.OperatorId} requires its registered route, component and chamber position.");
                    if (o.Route != c.SolverKind)
                        throw new InvalidDataException($"{o.Id}: solver-derived operator {o.OperatorId} declares route {o.Route}, but the campaign solver is {c.SolverKind}.");
                    if (o.AngleDeg is not null)
                        throw new InvalidDataException($"{o.Id}: cycle-scalar solver-derived operators do not accept a crank phase; use a phase-resolved observable channel.");
                    var resolved = SolverDerivedOperators.Resolve(new(o.OperatorId, o.Route, o.Component, o.Plane, o.PositionM.Value, 0, o.Unit));
                    // A component=cylinder solver-derived operator predicts per cylinder; on multi-cylinder networks the
                    // cylinder selection is part of the contract and must be present before any extraction (no global metric exists).
                    if (resolved.Component == "cylinder" && c.SolverKind.StartsWith("multi-", StringComparison.Ordinal) && o.Cylinder is null)
                        throw new InvalidDataException($"{o.Id}: solver-derived operator {o.OperatorId} with component cylinder on a multi-cylinder network requires an explicit cylinder selection.");
                }
            }
            else
            {
                if (o.Observable != "cylinder_pressure_pa" || o.AngleDeg is null || o.SensorResponse is null ||
                    o.Route != c.SolverKind || o.Component != "cylinder" || o.PositionM != 0 ||
                    c.SolverKind.StartsWith("multi-", StringComparison.Ordinal) != (o.Cylinder is not null))
                    throw new InvalidDataException($"{o.Id}: plane '{o.Plane}' has no compatible experimental operator; a pressure operator requires cylinder pressure, explicit route/component, chamber position, phase, sensor response, and cylinder selection for networks.");
                o.SensorResponse.Validate();
                double period = c.SolverKind.Contains("four-stroke", StringComparison.Ordinal) ? 720 : 360;
                double phase = ((o.AngleDeg.Value % period) / period * 2 * Math.PI + Math.PI) % (2 * Math.PI) - Math.PI;
                ExperimentalOperators.Resolve(new(o.OperatorId ?? "", o.Route, o.Component, o.Plane, o.PositionM.Value,
                    phase, o.Unit, o.Direction, o.Face));
            }
            foreach (var (field, value) in new[] { ("specimenId", o.SpecimenId), ("installationId", o.InstallationId),
                         ("sessionId", o.SessionId), ("conditionId", o.ConditionId), ("channel", o.Channel),
                         ("clockReference", o.ClockReference), ("pmsReference", o.PmsReference), ("cycle", o.Cycle), ("reduction", o.Reduction) })
                if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException($"{o.Id}: required measurement provenance field {field} is missing.");
            if (o.AngleDeg is double angle && (!double.IsFinite(angle) || angle < 0 || angle > (c.SolverKind.Contains("four-stroke", StringComparison.Ordinal) ? 720 : 360)))
                throw new InvalidDataException($"{o.Id}: crank angle is outside the cycle convention.");
            if (o.AngleDeg is not null && (o.ClockReference == "not-applicable" || o.PmsReference == "not-applicable"))
                throw new InvalidDataException($"{o.Id}: phase-resolved data require a clock and a measured or solver PMS reference.");
            if (o.Cylinder is int cylinder && (c.SolverKind is "two-stroke" or "four-stroke" || cylinder < 1 || cylinder > state.CylinderCount))
                throw new InvalidDataException($"{o.Id}: cylinder selection is invalid for this model.");
            if (o.Observable == "transfer_pressure_pa" && (string.IsNullOrWhiteSpace(o.Branch) || string.IsNullOrWhiteSpace(o.Face) || string.IsNullOrWhiteSpace(o.Direction)))
                throw new InvalidDataException($"{o.Id}: transfer pressure requires branch, face and flow direction.");
        }
        foreach (var (power, torque) in new[] { ("indicated_power_w", "indicated_torque_nm"), ("shaft_power_w", "shaft_torque_nm"), ("brake_power_w", "brake_torque_nm") })
        {
            var powerRpms = c.Observations.Where(o => o.Observable == power).Select(o => (o.Rpm, o.Cylinder)).ToHashSet();
            if (c.Observations.Any(o => o.Observable == torque && powerRpms.Contains((o.Rpm, o.Cylinder))))
                throw new InvalidDataException($"Power and its matching torque are algebraically dependent at the same RPM; do not count both as independent measurements ({power}/{torque}).");
        }

        var bindingMap = c.Bindings.ToDictionary(b => b.Parameter, StringComparer.Ordinal);
        if (bindingMap.Count != c.Bindings.Count || c.Parameters.Any(p => !bindingMap.ContainsKey(p.Name)))
            throw new InvalidDataException("Every physical parameter must have exactly one configuration binding.");
        if (c.Bindings.Select(b => state.NormalizeBinding(b.JsonPath)).Distinct(StringComparer.Ordinal).Count() != c.Bindings.Count)
            throw new InvalidDataException("A physical configuration field may have only one calibration parameter.");
        foreach (var p in c.Parameters)
        {
            p.Validate();
            var binding = bindingMap[p.Name];
            string normalized = state.NormalizeBinding(binding.JsonPath);
            ValidateBinding(c.SolverKind, binding with { JsonPath = normalized });
            if (!state.IsBindingActive(normalized))
                throw new InvalidDataException($"Binding {normalized} is inactive in the effective configuration.");
            if (!double.IsFinite(state.ReadBinding(normalized)) ||
                Math.Abs(state.ReadBinding(normalized) - p.Initial) > 1e-9 * Math.Max(1, Math.Abs(p.Initial)))
                throw new InvalidDataException($"Parameter {p.Name}: initial value must equal the value in the loaded base configuration at {normalized}.");
            if (p.MeasuredValue is double m && (!double.IsFinite(m) || p.MeasuredStandardUncertainty is not > 0))
                throw new InvalidDataException($"Parameter {p.Name} has an invalid measured prior.");
        }
        var measuredInputs = c.MeasuredInputs ?? [];
        if (measuredInputs.Count == 0 != (c.MeasuredInputCovariance is null))
            throw new InvalidDataException("Measured-input covariance must be supplied exactly when measured geometry inputs are declared.");
        if (measuredInputs.Select(i => i.Name).Distinct(StringComparer.Ordinal).Count() != measuredInputs.Count ||
            measuredInputs.Select(i => state.NormalizeBinding(i.JsonPath)).Distinct(StringComparer.Ordinal).Count() != measuredInputs.Count)
            throw new InvalidDataException("Measured input names and configuration paths must be unique.");
        var optimizedPaths = c.Bindings.Select(b => state.NormalizeBinding(b.JsonPath)).ToHashSet(StringComparer.Ordinal);
        for (int i = 0; i < measuredInputs.Count; i++)
        {
            var input = measuredInputs[i];
            string path = state.NormalizeBinding(input.JsonPath);
            if (string.IsNullOrWhiteSpace(input.Name) || !double.IsFinite(input.Value) ||
                !(IsMeasuredGeometryPath(path, input.Unit) || input.Unit == "1" && IsCdMapNodePath(path) && state.IsBindingActive(path)) || optimizedPaths.Contains(path))
                throw new InvalidDataException($"Measured input {input.Name} must be a supported fixed geometry or Cd measurement and cannot also be a parameter binding.");
            if (Math.Abs(state.ReadBinding(path) - input.Value) > 1e-9 * Math.Max(1, Math.Abs(input.Value)))
                throw new InvalidDataException($"Measured input {input.Name} must equal the effective base configuration value at {path}.");
        }
        if (measuredInputs.Count > 0)
        {
            var covariance = c.MeasuredInputCovariance!;
            if (covariance.Count != measuredInputs.Count || covariance.Any(row => row.Count != measuredInputs.Count))
                throw new InvalidDataException("Measured-input covariance dimension must match its ordered input list.");
            var matrix = new double[measuredInputs.Count, measuredInputs.Count];
            for (int i = 0; i < measuredInputs.Count; i++) for (int j = 0; j < measuredInputs.Count; j++) matrix[i, j] = covariance[i][j];
            try { _ = CovarianceSubspace.Factor(matrix); }
            catch (ArgumentException ex) { throw new InvalidDataException("Measured-input covariance must be finite, symmetric, and positive-semidefinite.", ex); }
        }
        if (c.ResumeFrom is not null && string.IsNullOrWhiteSpace(c.ResumeFrom)) throw new InvalidDataException("Invalid resume reference.");
    }

    private static bool IsMeasuredGeometryPath(string path, string unit)
    {
        string leaf = path.StartsWith("cylinder.", StringComparison.Ordinal) ? path["cylinder.".Length..] : path;
        string? expected = leaf switch
        {
            "geometry.boreM" or "geometry.strokeM" or "geometry.rodLengthM" => "m",
            "geometry.displacementM3" or "crankcaseMinimumM3" => "m^3",
            "geometry.compressionRatio" => "1",
            _ => null
        };
        return expected is not null && unit == expected;
    }

    private static void ValidateBinding(string kind, PhysicalParameterBinding b)
    {
        if (b.Block == "G" || b.JsonPath.Contains("numerics", StringComparison.OrdinalIgnoreCase) ||
            b.JsonPath.StartsWith("geometry.", StringComparison.OrdinalIgnoreCase) ||
            b.JsonPath.Contains("solver", StringComparison.OrdinalIgnoreCase) || b.JsonPath.StartsWith("speeds.", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Parameter binding {b.JsonPath} is measured geometry, unsupported physics, or a numerical control and cannot be optimized.");
        string path = kind is "multi-two-stroke" or "multi-four-stroke" ? b.JsonPath.Replace("cylinder.", "", StringComparison.Ordinal) : b.JsonPath;
        bool allowed = b.Block switch
        {
            "A" => kind == "multi-two-stroke" && path is "sharedExhaust.radiation.endCorrection" or "sharedExhaust.radiation.resistanceCoefficient",
            "D" => kind.Contains("two-stroke", StringComparison.Ordinal)
                ? path is "reed.cd" or "transfer.cd" or "exhaust.cd" || IsCdMapNodePath(path)
                : path is "intakeValve.dischargeCoefficient" or "exhaustValve.dischargeCoefficient",
            "L" => kind.Contains("two-stroke", StringComparison.Ordinal) && path is "reed.stiffnessNPerM" or "reed.openingPressurePa" or "reed.dynamicLeaf.youngModulusPa" or "reed.dynamicLeaf.dampingRatio"
                or "reed.dynamicLeaf.densityKgM3",
            "F" => path is "friction.constantPa" or "friction.peakPressureFactor" or "friction.speedPaPerMPerS" or "friction.speedSquaredPaPerM2PerS2",
            "T" => path == "thermal.hohenbergMultiplier" || kind == "two-stroke" &&
                (path is "intakeDuct.wall.thermalCapacity.heatCapacityJPerMK" or "expansion.wall.thermalCapacity.heatCapacityJPerMK"
                    or "intakeDuct.wall.thermalCapacity.ambientConductanceWPerMK" or "expansion.wall.thermalCapacity.ambientConductanceWPerMK"),
            "J" => kind.Contains("two-stroke", StringComparison.Ordinal) && path is "scavenging.jetMixingTimeS" or "scavenging.exhaustJetAccess",
            "C" => kind.Contains("two-stroke", StringComparison.Ordinal)
                ? path is "combustion.advanceDeg" or "combustion.delayS" or "combustion.durationS" or "combustion.durationDeg" or "combustion.burnFraction" or "combustion.wiebeExponent"
                : path is "combustion.sparkAdvanceDeg" or "combustion.ignitionDelayS" or "combustion.durationS" or "combustion.durationDeg" or "combustion.heatReleaseEfficiency" or "combustion.wiebeExponent",
            _ => false
        };
        if (!allowed) throw new InvalidDataException($"Binding {b.JsonPath} is not an approved, currently supported parameter in block {b.Block} for {kind}.");
        string expectedUnit = ExpectedBindingUnit(path);
        if (b.Unit != expectedUnit) throw new InvalidDataException($"{b.JsonPath} expects parameter unit {expectedUnit}.");
    }

    private static string ExpectedBindingUnit(string path) => path switch
    {
        "reed.cd" or "transfer.cd" or "exhaust.cd" or "intakeValve.dischargeCoefficient" or "exhaustValve.dischargeCoefficient" or
        "reed.dynamicLeaf.dampingRatio" or "scavenging.exhaustJetAccess" or "combustion.burnFraction" or
        "combustion.heatReleaseEfficiency" or "combustion.wiebeExponent" or "thermal.hohenbergMultiplier" or
        "friction.peakPressureFactor" => "1",
        "sharedExhaust.radiation.endCorrection" or "sharedExhaust.radiation.resistanceCoefficient" => "1",
        _ when IsCdMapNodePath(path) => "1",
        "reed.stiffnessNPerM" => "N/m",
        "reed.dynamicLeaf.densityKgM3" => "kg/m^3",
        "intakeDuct.wall.thermalCapacity.heatCapacityJPerMK" or "expansion.wall.thermalCapacity.heatCapacityJPerMK" => "J/(m*K)",
        "intakeDuct.wall.thermalCapacity.ambientConductanceWPerMK" or "expansion.wall.thermalCapacity.ambientConductanceWPerMK" => "W/(m*K)",
        "reed.openingPressurePa" or "friction.constantPa" or "reed.dynamicLeaf.youngModulusPa" => "Pa",
        "friction.speedPaPerMPerS" => "Pa/(m/s)",
        "friction.speedSquaredPaPerM2PerS2" => "Pa/(m/s)^2",
        "scavenging.jetMixingTimeS" or "combustion.delayS" or "combustion.durationS" or "combustion.ignitionDelayS" => "s",
        "combustion.advanceDeg" or "combustion.durationDeg" or "combustion.sparkAdvanceDeg" => "deg",
        _ => throw new InvalidDataException($"No unit contract for parameter path {path}.")
    };

    private static bool IsCdMapNodePath(string path)
    {
        if (path.StartsWith("cylinder.", StringComparison.Ordinal)) path = path["cylinder.".Length..];
        return
        Regex.IsMatch(path, @"^(?:reed|transfer|exhaust)\.(?:dischargeMap|reverseDischargeMap|portsV4DischargeMap|portsV4ReverseDischargeMap)\.points\[\d+\]\.cd$", RegexOptions.CultureInvariant) ||
        Regex.IsMatch(path, @"^independentTransfers\.paths\[\d+\]\.(?:crankcaseFace|cylinderFace)\.portsV4(?:Reverse)?DischargeMap\.points\[\d+\]\.cd$", RegexOptions.CultureInvariant);

    }

    private static string ObservableUnit(string kind, string name) => name switch
    {
        "reflection_real" or "reflection_imag" or "cylinder_o2_mole_fraction" or "cylinder_co2_mole_fraction" or "cylinder_co_mole_fraction" => "1",
        "transfer_branch_pressure_pa" => "Pa",
        "transfer_branch_mass_flow_kg_s" or "transfer_branch_fresh_flow_kg_s" => "kg/s",
        "transfer_branch_wall_mean_temperature_k" => "K",
        "indicated_power_w" or "shaft_power_w" or "brake_power_w" => "W",
        "indicated_torque_nm" or "shaft_torque_nm" or "brake_torque_nm" or "gas_torque_nm" => "N*m",
        "imep_pa" or "bmep_pa" or "cylinder_pressure_pa" or "crankcase_pressure_pa" or "intake_pressure_pa" or "exhaust_pressure_pa" or "transfer_pressure_pa" or "intake_junction_pressure_pa" or "exhaust_junction_pressure_pa" or "intake_trunk_pressure_pa" or "exhaust_trunk_pressure_pa" or "pressure_pa" => "Pa",
        "temperature_k" or "cylinder_temperature_k" or "intake_wall_mean_temperature_k" or "expansion_wall_mean_temperature_k"
            or "intake_duct_wall_temperature_k" or "exhaust_expansion_wall_temperature_k" => "K",
        "cylinder_work_j" or "crankcase_work_j" or "pumping_work_j" or "wall_heat_j" or "heat_released_j"
            or "gross_work_j" or "friction_work_j" or "net_work_j" or "duct_wall_heat_j"
            or "reed_cycle_impact_loss_j" or "local_duct_cycle_heat_j" => "J",
        "peak_pressure_pa" => "Pa",
        "peak_temperature_k" => "K",
        "fresh_marker_kg" or "fresh_delivered_kg" or "fresh_trapped_kg" or "fresh_exhaust_out_kg" or "residual_mass_kg" or "fuel_mass_kg"
            or "fresh_transfer_return_kg" or "fresh_exhaust_return_kg" or "fresh_cylinder_kg" or "jet_mass_kg" or "fuel_burned_kg" => "kg",
        "jet_fresh_exhaust_kg_s" => "kg/s",
        "reed_differential_pressure_pa" => "Pa",
        "reed_pressure_force_n" => "N",
        "reed_seat_impulse_ns" or "reed_stop_impulse_ns" or "reed_cycle_seat_impulse_ns" or "reed_cycle_stop_impulse_ns" => "N*s",
        "delivery_ratio" or "trapping_efficiency" or "scavenging_efficiency" or "charging_efficiency" or "volumetric_efficiency" => "1",
        "intake_lift_m" or "exhaust_lift_m" or "reed_lift_m" => "m",
        "reed_flow_kg_s" or "transfer_flow_kg_s" or "exhaust_flow_kg_s" or "intake_flow_kg_s" => "kg/s",
        "radiated_acoustic_power_w" => "W",
        _ => throw new InvalidDataException($"Unsupported observable {name} for {kind}.")
    };

    private static string MakeCacheKey(string configHash, double[] values, string model, string revision)
    {
        string material = configHash + "|" + model + "|" + revision + "|" + string.Join(",", values.Select(BitConverter.DoubleToInt64Bits));
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(material)));
    }

    private static void WriteJsonAtomic<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, CampaignJson);
                stream.Flush(flushToDisk: true);
            }
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, true);
                    break;
                }
                catch (Exception ex) when (attempt < 4 && ex is IOException or UnauthorizedAccessException)
                {
                    // Windows scanners and readers can hold the previous atomic snapshot briefly.
                    // Retry the replace with a bounded backoff; persistent access failures still surface.
                    Thread.Sleep(25 << attempt);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { throw new IOException($"Could not atomically write physical calibration file '{Path.GetFullPath(path)}'.", ex); }
        finally { File.Delete(temporary); }
    }

    private static readonly JsonSerializerOptions CheckpointJson = new(CampaignJson)
    { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    private static string HashJson<T>(T value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, CampaignJson)));
    private static string LegacyRuntimeFingerprint() => $"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}|{System.Runtime.InteropServices.RuntimeInformation.OSDescription}|{System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}";
    private static string RuntimeFingerprint() => $"{LegacyRuntimeFingerprint()}|{typeof(PhysicalCalibrationService).Module.ModuleVersionId}|{typeof(CalibrationEngine).Module.ModuleVersionId}";
    private static string VectorKey(double[] values) =>
        string.Join(";", values.Select(v => BitConverter.DoubleToInt64Bits(v).ToString("X16")));

    private sealed record CovarianceCacheEntry(string Key, CalibrationCovarianceBlock Block, PhysicalInputPropagationDiagnostic Diagnostic);
    private sealed record CachedEvaluation(string Key, PhysicalEvaluation Evaluation);
    private sealed record PhysicalContinuation(CalibrationSearchState Search, IReadOnlyList<CachedEvaluation> Evaluations,
        IReadOnlyDictionary<string, int> CacheInvalidStates, IReadOnlyList<CovarianceCacheEntry> Covariances, int SolverEvaluations,
        int SearchSolverRuns, CalibrationResult? DiagnosticFit, PhysicalEvaluation? FinalEvaluation,
        PhysicalInputPropagationDiagnostic? FinalInputPropagation);

    private static List<PropagatedInputSource> InputSources(PhysicalCalibrationCampaign campaign, PhysicalModel model)
    {
        var sources = model.CdInputSources(campaign).ToList();
        if (campaign.MeasuredInputs is { Count: > 0 } inputs)
        {
            var covariance = new double[inputs.Count, inputs.Count];
            for (int i = 0; i < inputs.Count; i++)
                for (int j = 0; j < inputs.Count; j++) covariance[i,j] = campaign.MeasuredInputCovariance![i][j];
            sources.Add(new("measured-geometry", inputs, covariance));
        }
        if (sources.SelectMany(source => source.Inputs).Select(input => model.NormalizeBinding(input.JsonPath))
            .GroupBy(path => path, StringComparer.Ordinal).Any(group => group.Count() > 1))
            throw new InvalidDataException("A fixed input appears in multiple uncertainty sources.");
        return sources;
    }

    private static bool ContainsCd(IEnumerable<PropagatedInputSource> sources) =>
        sources.Any(source => source.Inputs.Any(input => IsCdMapNodePath(input.JsonPath)));

    private static double[,] CombineInputCovariance(IReadOnlyList<PropagatedInputSource> sources)
    {
        int count = sources.Sum(source => source.Inputs.Count);
        var covariance = new double[count, count];
        int offset = 0;
        foreach (var source in sources)
        {
            for (int i = 0; i < source.Inputs.Count; i++)
                for (int j = 0; j < source.Inputs.Count; j++) covariance[offset+i,offset+j] = source.Covariance[i,j];
            offset += source.Inputs.Count;
        }
        return covariance;
    }

    private static Dictionary<string, double>? ConditionalCenters(IReadOnlyList<PropagatedInputSource> sources, PhysicalModel model, double[] vector)
    {
        if (!sources.Any(source => source.Center is not null)) return null;
        return sources.Where(source => source.Center is not null).SelectMany(source =>
                source.Inputs.Zip(source.Center!(vector), (input, value) => (model.NormalizeBinding(input.JsonPath), value)))
            .ToDictionary(entry => entry.Item1, entry => entry.value, StringComparer.Ordinal);
    }

    private sealed record PhysicalEvaluation(IReadOnlyDictionary<string, double> Predictions,
        IReadOnlyList<PhysicalSolverRunRecord> Runs);

    private sealed class PhysicalEvaluationCache(int capacity)
    {
        private readonly Dictionary<string, PhysicalEvaluation> items = new(StringComparer.Ordinal);
        private readonly Queue<string> order = new();
        private readonly object gate = new();
        private readonly ConcurrentDictionary<string, int> invalid = new(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, int> InvalidStateCounts => new Dictionary<string, int>(invalid);
        public IReadOnlyList<CachedEvaluation> Snapshot() => order.Select(key => new CachedEvaluation(key, items[key])).ToArray();
        public void Restore(IReadOnlyList<CachedEvaluation> entries, IReadOnlyDictionary<string, int> invalidStates)
        {
            foreach (var entry in entries) { items.Add(entry.Key, entry.Evaluation); order.Enqueue(entry.Key); }
            foreach (var state in invalidStates) invalid.TryAdd(state.Key, state.Value);
        }
        public PhysicalEvaluation GetOrEvaluate(double[] values, Func<PhysicalEvaluation> evaluate)
        {
            string key = VectorKey(values);
            lock (gate) if (items.TryGetValue(key, out var found)) return found;
            PhysicalEvaluation result;
            try { result = evaluate(); }
            catch (CalibrationEvaluationBatchException ex)
            {
                foreach (var failure in ex.Failures) invalid.AddOrUpdate(failure.State, 1, (_, count) => count + 1);
                throw;
            }
            catch (CalibrationEvaluationException ex) { invalid.AddOrUpdate(ex.State, 1, (_, count) => count + 1); throw; }
            lock (gate)
            {
                if (items.TryGetValue(key, out var found)) return found;
                items[key] = result; order.Enqueue(key);
                while (items.Count > capacity && order.TryDequeue(out string? oldest)) items.Remove(oldest);
                return result;
            }
        }
    }

    private sealed class PhysicalModel
    {
        private readonly string configPath;
        private readonly byte[] configBytes;
        private readonly object baseConfiguration;
        private readonly string rootPrefix;
        public string Kind { get; }
        public string ModelId { get; }
        public string Revision { get; }
        public int CylinderCount { get; }
        private MultiTwoStrokeRestartState? radiationWarmStart;
        public string? RadiationWarmStartSha256 { get; private set; }

        private PhysicalModel(string kind, string path, byte[] bytes, object config, string prefix,
            string modelId, string revision, int cylinderCount)
        { Kind = kind; configPath = path; configBytes = bytes; baseConfiguration = config; rootPrefix = prefix; ModelId = modelId; Revision = revision; CylinderCount = cylinderCount; }

        public static PhysicalModel Load(PhysicalCalibrationCampaign campaign, string path, byte[] bytes)
        {
            switch (campaign.SolverKind)
            {
                case "two-stroke":
                {
                    var p = TwoStrokeFiles.Load(path);
                    return new(campaign.SolverKind, path, bytes, p.Current, "", TwoStrokeConfiguration.ModelId, p.Current.Revision, 1);
                }
                case "four-stroke":
                {
                    var p = FourStrokeFiles.Load(path); var c = p.Current;
                    return new(campaign.SolverKind, path, bytes, c, "", c.ModelIdentifier, c.ModelIdentifier + "-solver-v1", 1);
                }
                case "multi-two-stroke":
                {
                    var p = TwoStrokeFiles.LoadMulti(path); var c = p.Current;
                    var model = new PhysicalModel(campaign.SolverKind, path, bytes, c, "cylinder.",
                        MultiTwoStrokeConfiguration.ModelId, c.Revision, c.Phases.Count);
                    if (campaign.RadiationWarmStartFile is { } file)
                    {
                        string initialPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, file));
                        byte[] initialBytes = File.ReadAllBytes(initialPath);
                        model.radiationWarmStart = JsonSerializer.Deserialize<MultiTwoStrokeRestartState>(initialBytes, CampaignJson)
                            ?? throw new InvalidDataException("Empty radiation warm start.");
                        model.RadiationWarmStartSha256 = Convert.ToHexString(SHA256.HashData(initialBytes));
                    }
                    return model;
                }
                case "multi-four-stroke":
                {
                    var p = MultiFiles.Load(path); var c = p.Current;
                    return new(campaign.SolverKind, path, bytes, c, "cylinder.", MultiConfiguration.ModelId,
                        c.Cylinder.ModelIdentifier + "-network-recovery-v1", c.Phases.Count);
                }
                default: throw new InvalidDataException("solverKind must be two-stroke, four-stroke, multi-two-stroke, or multi-four-stroke.");
            }
        }

        public string NormalizeBinding(string path) => rootPrefix.Length == 0 || path.StartsWith(rootPrefix, StringComparison.Ordinal) ||
            (Kind == "multi-two-stroke" && path.StartsWith("sharedExhaust.", StringComparison.Ordinal)) ? path : rootPrefix + path;

        public void Save(string path, PhysicalCalibrationCampaign campaign, IReadOnlyDictionary<string, double> values,
            IReadOnlyDictionary<string, double>? conditionalCenters = null)
        {
            var vector = campaign.Parameters.Select(p => values[p.Name]).ToArray();
            var bindings = campaign.Bindings.ToDictionary(b => b.Parameter, b => NormalizeBinding(b.JsonPath), StringComparer.Ordinal);
            var measured = (campaign.MeasuredInputs ?? []).ToDictionary(input => NormalizeBinding(input.JsonPath), input => input.Value, StringComparer.Ordinal);
            if (conditionalCenters is not null) foreach (var (field, value) in conditionalCenters) measured[field] = value;
            var config = PatchConfiguration(vector, campaign.Parameters, bindings, measured);
            switch (config)
            {
                case TwoStrokeConfiguration c: TwoStrokeFiles.Save(path, new TwoStrokeProject(c, null)); break;
                case FourStrokeConfiguration c: FourStrokeFiles.Save(path, new FourStrokeProject(c, null)); break;
                case MultiTwoStrokeConfiguration c: TwoStrokeFiles.SaveMulti(path, new MultiTwoStrokeProject(c)); break;
                case MultiConfiguration c: MultiFiles.Save(path, new MultiProject(c)); break;
                default: throw new InvalidDataException("Unsupported final physical configuration type.");
            }
        }

        public void SaveRefinementVariant(string path, PhysicalCalibrationCampaign campaign, double[] values,
            IReadOnlyDictionary<string, double> numericalOverrides)
        {
            var config = PatchConfiguration(values, campaign.Parameters,
                campaign.Bindings.ToDictionary(b => b.Parameter, b => NormalizeBinding(b.JsonPath), StringComparer.Ordinal),
                (campaign.MeasuredInputs ?? []).ToDictionary(i => NormalizeBinding(i.JsonPath), i => i.Value, StringComparer.Ordinal),
                numericalOverrides);
            switch (config)
            {
                case TwoStrokeConfiguration c: TwoStrokeFiles.Save(path, new TwoStrokeProject(c, null)); break;
                case FourStrokeConfiguration c: FourStrokeFiles.Save(path, new FourStrokeProject(c, null)); break;
                case MultiTwoStrokeConfiguration c: TwoStrokeFiles.SaveMulti(path, new MultiTwoStrokeProject(c)); break;
                case MultiConfiguration c: MultiFiles.Save(path, new MultiProject(c)); break;
                default: throw new InvalidDataException("Unsupported refinement configuration type.");
            }
        }

        public (IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> Overrides, HashSet<string> Available)
            SuggestRefinementControls()
        {
            var root = JsonSerializer.SerializeToNode(baseConfiguration, ConfigJson) ?? throw new InvalidDataException("Cannot serialize refinement base configuration.");
            var available = new HashSet<string>(StringComparer.Ordinal);
            var spatial = new Dictionary<string, double>(StringComparer.Ordinal);
            var temporal = new Dictionary<string, double>(StringComparer.Ordinal);
            var periodic = new Dictionary<string, double>(StringComparer.Ordinal);
            void Visit(JsonNode? node, string path)
            {
                if (node is JsonObject obj)
                    foreach (var property in obj)
                    {
                        string child = path.Length == 0 ? property.Key : path + "." + property.Key;
                        if (property.Value is JsonValue scalar && scalar.TryGetValue<double>(out double value))
                        {
                            if (property.Key.Equals("cells", StringComparison.OrdinalIgnoreCase))
                            {
                                available.Add("spatial");
                                if (value < 256) spatial[child] = Math.Min(256, Math.Max(value + 1, Math.Ceiling(value * 1.5)));
                            }
                            else if (property.Key.Equals("maximumStepDeg", StringComparison.OrdinalIgnoreCase) && value > 0)
                            {
                                available.Add("temporal");
                                double lower = Kind.Contains("two-stroke", StringComparison.Ordinal) ? .02 : .025;
                                double refined = Math.Max(lower, value * .5);
                                if (refined < value) temporal[child] = refined;
                            }
                            else if (property.Key.Equals("periodicTolerance", StringComparison.OrdinalIgnoreCase))
                            {
                                available.Add("periodic");
                                double lower = Kind.Contains("two-stroke", StringComparison.Ordinal) ? 1e-8 : 1e-9;
                                double refined = Math.Max(lower, value * .5);
                                if (refined < value) periodic[child] = refined;
                            }
                        }
                        Visit(property.Value, child);
                    }
                else if (node is JsonArray array)
                    for (int i = 0; i < array.Count; i++) Visit(array[i], path + $"[{i}]");
            }
            Visit(root, "");
            var joint = new Dictionary<string, double>(spatial, StringComparer.Ordinal);
            foreach (var p in temporal) joint[p.Key] = p.Value;
            foreach (var p in periodic) joint[p.Key] = p.Value;
            return (new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal)
            {
                ["spatial"] = spatial, ["temporal"] = temporal, ["periodic"] = periodic, ["joint"] = joint
            }, available);
        }

        public IReadOnlyList<PhysicalMapNodeDiagnostic> MapNodeDiagnostics(PhysicalCalibrationCampaign campaign,
            IReadOnlyDictionary<string, double> values, CalibrationResult fit)
        {
            var config = PatchConfiguration(campaign.Parameters.Select(p => values[p.Name]).ToArray(), campaign.Parameters,
                campaign.Bindings.ToDictionary(b => b.Parameter, b => NormalizeBinding(b.JsonPath), StringComparer.Ordinal),
                (campaign.MeasuredInputs ?? []).ToDictionary(input => NormalizeBinding(input.JsonPath), input => input.Value, StringComparer.Ordinal));
            var node = JsonSerializer.SerializeToNode(config, ConfigJson) ?? throw new InvalidDataException("Cannot serialize calibrated map configuration.");
            var diagnostics = fit.Parameters.ToDictionary(p => p.Name, StringComparer.Ordinal);
            var result = new List<PhysicalMapNodeDiagnostic>();
            foreach (var binding in campaign.Bindings)
            {
                string path = NormalizeBinding(binding.JsonPath);
                var match = Regex.Match(path, @"^(?<map>.+)\.points\[(?<index>\d+)\]\.cd$", RegexOptions.CultureInvariant);
                if (!match.Success) continue;
                string mapPath = match.Groups["map"].Value;
                int index = int.Parse(match.Groups["index"].Value, System.Globalization.CultureInfo.InvariantCulture);
                var point = GetPath(node, mapPath + ".points[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");
                var metadata = GetPath(node, mapPath + ".metadata");
                double ReadNumber(string suffix) => ReadNumberNode(GetPath(node, mapPath + ".points[" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]." + suffix), path);
                string ReadString(string suffix) => GetPath(node, mapPath + ".metadata." + suffix)?.GetValue<string>()
                    ?? throw new InvalidDataException($"Map metadata {mapPath}.{suffix} is missing.");
                if (point is null || metadata is null) throw new InvalidDataException($"Calibrated map node {path} is missing.");
                var d = diagnostics[binding.Parameter];
                string face = path.Contains("crankcaseFace", StringComparison.Ordinal) ? "crankcase" :
                    path.Contains("cylinderFace", StringComparison.Ordinal) ? "cylinder" : "aggregate";
                string? sourceSha = metadata["dataSha256"]?.GetValue<string>();
                result.Add(new(binding.Parameter, path, index, ReadNumber("opening"), ReadNumber("pressureRatio"),
                    ReadNumber("cd"), d.StandardUncertainty95, d.Correlations, ReadString("direction"), face,
                    ReadString("compatibleModel"), ReadString("referenceArea"), ReadString("pressureConvention"),
                    ReadString("dataKind"), ReadString("source"), sourceSha));
            }
            return result;
        }

        public IEnumerable<PropagatedInputSource> CdInputSources(PhysicalCalibrationCampaign campaign)
        {
            var selected = (campaign.MarginalizedCdMaps ?? []).Select(NormalizeBinding).ToArray();
            if (selected.Length == 0) yield break;
            if (!Kind.Contains("two-stroke", StringComparison.Ordinal) || selected.Distinct(StringComparer.Ordinal).Count() != selected.Length)
                throw new InvalidDataException("Marginalized Cd maps must select distinct native 2T map paths.");
            var root = JsonSerializer.SerializeToNode(baseConfiguration, ConfigJson)!;
            // A profile point can pin an originally fitted node. Its measured map prior
            // still must stay out of propagated uncertainty for the conditional fit.
            var controlledNodes = campaign.Bindings.Select(b => NormalizeBinding(b.JsonPath)).ToHashSet(StringComparer.Ordinal);
            foreach (string path in selected)
            {
                if (!IsCdMapNodePath(path + ".points[0].cd") || !IsCdMapActive(path))
                    throw new InvalidDataException($"Unsupported Cd covariance path {path}.");
                var map = GetPath(root, path)?.Deserialize<DischargeMap>(ConfigJson)
                    ?? throw new InvalidDataException($"Cd map {path} is missing.");
                if (map.Metadata.ObservedCoverageFraction != 1 || map.Metadata.NodeDiagnosticsJson is not { } json)
                    throw new InvalidDataException($"Cd map {path} requires full observed coverage and ordered covariance metadata.");
                var meta = JsonSerializer.Deserialize<CdNodeCovariance>(json, CampaignJson);
                int n = map.Points.Count;
                if (meta is null || meta.Format != "cd-node-covariance-v1" || meta.Source != map.Metadata.DataSha256 ||
                    meta.Direction != map.Metadata.Direction || meta.Points.Count != n || meta.Covariance.Count != n ||
                    meta.Covariance.Any(row => row.Count != n))
                    throw new InvalidDataException($"Cd map {path} covariance metadata is incompatible with its source or grid.");
                var inputs = new List<PhysicalMeasuredInput>();
                var fixedIndices = new List<int>();
                var freeIndices = new List<int>();
                var matrix = new double[n, n];
                for (int i = 0; i < n; i++)
                {
                    var point = map.Points[i];
                    var metadataPoint = meta.Points[i];
                    string nodePath = $"{path}.points[{i}].cd";
                    if (!metadataPoint.Observed || metadataPoint.SolverOpeningFraction != point.Opening ||
                        metadataPoint.PressureRatio != point.PressureRatio)
                        throw new InvalidDataException($"Cd covariance node {nodePath} is uncovered or out of order.");
                    for (int j = 0; j < n; j++) matrix[i, j] = meta.Covariance[i][j];
                    if (controlledNodes.Contains(nodePath)) freeIndices.Add(i);
                    else if (matrix[i, i] > 0)
                    {
                        if (metadataPoint.Cd != point.Cd)
                            throw new InvalidDataException($"Cd covariance for fixed node {nodePath} is centered at a different coefficient.");
                        fixedIndices.Add(i);
                        inputs.Add(new(nodePath, "1", nodePath, point.Cd));
                    }
                }
                if (matrix.Cast<double>().Any(value => value != 0)) _ = CovarianceSubspace.Factor(matrix);
                if (inputs.Count == 0) continue;
                var covariance = new double[inputs.Count, inputs.Count];
                for (int i = 0; i < inputs.Count; i++)
                    for (int j = 0; j < inputs.Count; j++)
                        covariance[i, j] = matrix[fixedIndices[i], fixedIndices[j]];

                bool correlated = fixedIndices.Any(f => freeIndices.Any(a => matrix[f, a] != 0));
                if (!correlated)
                {
                    yield return new(path, inputs, covariance);
                    continue;
                }
                var controlled = freeIndices.Where(index => matrix[index, index] > 0).ToArray();
                var controlledPositions = controlled.Select(index =>
                {
                    string field = $"{path}.points[{index}].cd";
                    string name = campaign.Bindings.Single(binding => NormalizeBinding(binding.JsonPath) == field).Parameter;
                    return Array.FindIndex(campaign.Parameters.ToArray(), parameter => parameter.Name == name);
                }).ToArray();
                var conditioning = CdDifferentialPropagation.Condition(matrix, fixedIndices, controlled);
                yield return new(path, inputs, conditioning.Covariance, vector =>
                {
                    var adjustment = controlled.Select((index, j) => vector[controlledPositions[j]] - meta.Points[index].Cd).ToArray();
                    return conditioning.Means(inputs.Select(input => input.Value).ToArray(), adjustment);
                });
            }
        }

        private bool IsCdMapActive(string path)
        {
            var cylinder = baseConfiguration switch
            {
                TwoStrokeConfiguration single => single,
                MultiTwoStrokeConfiguration multiple => multiple.Cylinder,
                _ => throw new InvalidOperationException("A 2T configuration is required.")
            };
            if (path.StartsWith(rootPrefix + "independentTransfers.", StringComparison.Ordinal))
                return cylinder.IndependentTransfers is not null && cylinder.Numerics.Exterior == ExteriorBoundary.PressureReservoir;
            if (path.StartsWith(rootPrefix + "transfer.", StringComparison.Ordinal))
                return cylinder.IndependentTransfers is null;
            return true;
        }

        private sealed record CdNodeCovariance(string Format, string Source, string Direction,
            IReadOnlyList<CdNodeCoordinate> Points, IReadOnlyList<IReadOnlyList<double>> Covariance);
        private sealed record CdNodeCoordinate(double SolverOpeningFraction, double PressureRatio, double Cd, bool Observed);

        public double ReadBinding(string path)
        {
            var node = JsonSerializer.SerializeToNode(baseConfiguration, ConfigJson) ?? throw new InvalidDataException("Cannot serialize base configuration.");
            return ReadPath(node, path);
        }

        public bool IsBindingActive(string path)
        {
            if (IsCdMapNodePath(path)) return IsCdMapActive(path[..path.IndexOf(".points[", StringComparison.Ordinal)]);
            var cylinder = baseConfiguration is MultiTwoStrokeConfiguration multi ? multi.Cylinder : baseConfiguration as TwoStrokeConfiguration;
            if (cylinder is not null)
            {
                string local = path[rootPrefix.Length..];
                if (local is "reed.stiffnessNPerM" or "reed.openingPressurePa") return cylinder.Reed.DynamicLeaf is null;
                if (local.StartsWith("reed.dynamicLeaf.", StringComparison.Ordinal)) return cylinder.Reed.DynamicLeaf is not null;
                if (local.StartsWith("scavenging.", StringComparison.Ordinal)) return cylinder.Scavenging is not null;
            }
            string? overridePath = path.EndsWith(".durationS", StringComparison.Ordinal) ? path[..^"durationS".Length] + "durationDeg" :
                path.EndsWith(".durationDeg", StringComparison.Ordinal) ? path[..^"durationDeg".Length] + "durationS" : null;
            if (overridePath is null) return true;
            var node = JsonSerializer.SerializeToNode(baseConfiguration, ConfigJson) ?? throw new InvalidDataException("Cannot serialize base configuration.");
            return path.EndsWith(".durationDeg", StringComparison.Ordinal) ? HasValue(node, path) : !HasValue(node, overridePath);
        }

        public PhysicalEvaluation Evaluate(PhysicalCalibrationCampaign campaign, double[] values, CancellationToken cancellation,
            IReadOnlyDictionary<string, double>? measuredOverrides = null)
        {
            var parameters = campaign.Parameters.ToDictionary(p => p.Name, p => p, StringComparer.Ordinal);
            var bindings = campaign.Bindings.ToDictionary(b => b.Parameter, b => NormalizeBinding(b.JsonPath), StringComparer.Ordinal);
            object config;
            var measured = (campaign.MeasuredInputs ?? []).ToDictionary(input => NormalizeBinding(input.JsonPath), input => input.Value, StringComparer.Ordinal);
            if (measuredOverrides is not null) foreach (var (path, value) in measuredOverrides) measured[path] = value;
            try { config = PatchConfiguration(values, campaign.Parameters, bindings, measured); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or JsonException)
            { throw new CalibrationEvaluationException("InvalidConfiguration", ex.Message); }
            int[] rpms = campaign.Observations.Select(o => o.Rpm).Distinct().Order().ToArray();
            var runs = new ConcurrentDictionary<int, PhysicalSolverRunRecord>();
            var predictions = new ConcurrentDictionary<string, double>(StringComparer.Ordinal);
            var failures = new ConcurrentBag<CalibrationEvaluationException>();
            try
            {
                Parallel.ForEach(rpms, new ParallelOptions { MaxDegreeOfParallelism = campaign.MaximumParallelConditions, CancellationToken = cancellation }, rpm =>
                {
                    try
                    {
                        var needed = campaign.Observations.Where(o => o.Rpm == rpm).ToArray();
                        var one = RunAt(config, rpm, needed, cancellation);
                        runs[rpm] = one.Record;
                        foreach (var observation in needed)
                        {
                            if (!one.Values.TryGetValue(observation.Id, out double value))
                                throw new CalibrationEvaluationException("ObservableUnavailable", $"{observation.Id}: observable could not be extracted from a valid solver state.", one.Record);
                            predictions[observation.Id] = value;
                        }
                        if (one.Record.State != "Periodic") throw new CalibrationEvaluationException(one.Record.State,
                            $"RPM {rpm}: {one.Record.Detail}", one.Record);
                    }
                    catch (CalibrationEvaluationException ex)
                    {
                        if (ex.Run is not null) runs[rpm] = ex.Run;
                        failures.Add(ex);
                    }
                });
            }
            catch (AggregateException ex) when (ex.Flatten().InnerExceptions.Count > 0 &&
                ex.Flatten().InnerExceptions.All(inner => inner is CalibrationEvaluationException))
            {
                foreach (var failure in ex.Flatten().InnerExceptions.OfType<CalibrationEvaluationException>()) failures.Add(failure);
            }
            if (!failures.IsEmpty)
                throw new CalibrationEvaluationBatchException(failures.OrderBy(f => f.Run?.Rpm).ThenBy(f => f.State, StringComparer.Ordinal).ThenBy(f => f.Message, StringComparer.Ordinal).ToArray(), runs.Values.OrderBy(r => r.Rpm).ToArray());
            return new(new Dictionary<string, double>(predictions), rpms.Select(r => runs[r]).ToArray());
        }

        private object PatchConfiguration(double[] values, IReadOnlyList<CalibrationParameter> parameters,
            IReadOnlyDictionary<string, string> bindings, IReadOnlyDictionary<string, double>? measuredInputs = null,
            IReadOnlyDictionary<string, double>? numericalOverrides = null)
        {
            var node = JsonSerializer.SerializeToNode(baseConfiguration, ConfigJson) ?? throw new InvalidDataException("Cannot serialize base configuration.");
            for (int i = 0; i < values.Length; i++)
            {
                var p = parameters[i];
                if (p.IsFixed) continue;
                SetPath(node, bindings[p.Name], values[i]);
            }
            if (measuredInputs is not null)
                foreach (var (path, value) in measuredInputs) SetPath(node, path, value);
            if (numericalOverrides is not null)
                foreach (var (path, value) in numericalOverrides) SetPath(node, path, value);
            return Kind switch
            {
                "two-stroke" => JsonSerializer.Deserialize<TwoStrokeConfiguration>(node, ConfigJson) ?? throw new InvalidDataException("Invalid 2T config."),
                "four-stroke" => JsonSerializer.Deserialize<FourStrokeConfiguration>(node, ConfigJson) ?? throw new InvalidDataException("Invalid 4T config."),
                "multi-two-stroke" => JsonSerializer.Deserialize<MultiTwoStrokeConfiguration>(node, ConfigJson) ?? throw new InvalidDataException("Invalid multi-2T config."),
                "multi-four-stroke" => JsonSerializer.Deserialize<MultiConfiguration>(node, ConfigJson) ?? throw new InvalidDataException("Invalid multi-4T config."),
                _ => throw new InvalidDataException("Unknown physical solver.")
            };
        }

        private (PhysicalSolverRunRecord Record, IReadOnlyDictionary<string, double> Values) RunAt(object config, int rpm,
            IReadOnlyList<PhysicalObservation> observations, CancellationToken cancellation)
        {
            var timer = Stopwatch.StartNew();
            try
            {
                return Kind switch
                {
                    "two-stroke" => RunTwoStroke((TwoStrokeConfiguration)config, rpm, observations, cancellation, timer),
                    "four-stroke" => RunFourStroke((FourStrokeConfiguration)config, rpm, observations, cancellation, timer),
                    "multi-two-stroke" => RunMultiTwoStroke((MultiTwoStrokeConfiguration)config, rpm, observations, cancellation, timer),
                    "multi-four-stroke" => RunMultiFourStroke((MultiConfiguration)config, rpm, observations, cancellation, timer),
                    _ => throw new InvalidDataException("Unknown physical solver.")
                };
            }
            catch (OperationCanceledException) { throw; }
            catch (CalibrationEvaluationException) { throw; }
            catch (ModelDomainException ex) { return Invalid(rpm, "OutsideDomain", ex.Message, timer, conditionId: ConditionIdentifier(rpm, observations)); }
            catch (CycleConvergenceException ex) { return Invalid(rpm, "NonConverged", ex.Message, timer, conditionId: ConditionIdentifier(rpm, observations)); }
            catch (WorkBudgetExceededException ex) { return Invalid(rpm, "WorkBudgetExceeded", ex.Message, timer, conditionId: ConditionIdentifier(rpm, observations)); }
            catch (ArgumentException ex) { return Invalid(rpm, "InvalidConfiguration", ex.Message, timer, conditionId: ConditionIdentifier(rpm, observations)); }
            catch (Exception ex) when (ex is ArithmeticException or InvalidOperationException)
            { return Invalid(rpm, "NumericalFailure", ex.Message, timer, conditionId: ConditionIdentifier(rpm, observations)); }
        }

        private (PhysicalSolverRunRecord, IReadOnlyDictionary<string, double>) RunTwoStroke(TwoStrokeConfiguration baseConfig,
            int rpm, IReadOnlyList<PhysicalObservation> observations, CancellationToken cancellation, Stopwatch timer)
        {
            var config = baseConfig with
            {
                Speeds = new RpmRange(rpm, rpm, 1),
                Numerics = baseConfig.Numerics with { TraceCalibrationChannels = observations.Any(o => PhysicalTraceObservations.IsSpecialized(o.Observable)) }
            };
            config.Validate();
            var run = TwoStrokeSimulator.Sweep(config, true, cancellation: cancellation).Runs.Single();
            if (run.Status != TwoStrokeRunStatus.Periodic || run.Point is null)
                return Invalid(rpm, run.Status.ToString(), run.Failure, timer, TwoStrokeConfiguration.ModelId, config.Revision, run.Convergence?.Residual,
                    run.Convergence is null ? null : (long)run.Convergence.AcceptedSteps + run.Convergence.RejectedSteps, ConditionIdentifier(rpm, observations));
            timer.Stop();
            var p = run.Point;
            var metrics = new Dictionary<string, double?>
            {
                ["indicated_power_w"] = p.IndicatedPowerW, ["shaft_power_w"] = p.ShaftPowerW,
                ["indicated_torque_nm"] = p.IndicatedTorqueNm, ["shaft_torque_nm"] = p.ShaftTorqueNm,
                ["imep_pa"] = p.ImepPa, ["bmep_pa"] = p.BmepPa, ["cylinder_work_j"] = p.CylinderWorkJ,
                ["crankcase_work_j"] = p.CrankcaseWorkJ, ["wall_heat_j"] = p.WallHeatJ,
                ["fresh_delivered_kg"] = p.FreshDeliveredKg, ["fresh_trapped_kg"] = p.FreshTrappedKg,
                ["fresh_exhaust_out_kg"] = p.FreshExhaustOutKg, ["residual_mass_kg"] = p.ResidualMassKg,
                ["fuel_mass_kg"] = p.FuelMassKg, ["delivery_ratio"] = p.DeliveryRatio,
                ["trapping_efficiency"] = p.TrappingEfficiency, ["scavenging_efficiency"] = p.ScavengingEfficiency,
                ["charging_efficiency"] = p.ChargingEfficiency, ["peak_pressure_pa"] = p.PeakPressurePa,
                ["peak_temperature_k"] = p.PeakTemperatureK, ["fresh_marker_kg"] = p.Balance.FreshMarkerKg,
                ["fresh_transfer_return_kg"] = p.FreshTransferReturnKg, ["fresh_exhaust_return_kg"] = p.FreshExhaustReturnKg,
                ["fuel_burned_kg"] = p.FuelBurnedKg, ["duct_wall_heat_j"] = p.Balance.DuctWallHeatJ,
                ["reed_seat_impulse_ns"] = config.Reed.DynamicLeaf is null ? null : p.Balance.ReedSeatImpulseNs,
                ["reed_stop_impulse_ns"] = config.Reed.DynamicLeaf is null ? null : p.Balance.ReedStopImpulseNs
            };
            var record = new PhysicalSolverRunRecord(ConditionIdentifier(rpm, observations), rpm, "Periodic", TwoStrokeConfiguration.ModelId, config.Revision, p.PeriodicError,
                (long)p.TotalAcceptedSteps + p.TotalRejectedSteps, timer.Elapsed.TotalMilliseconds, null, ToReadOnly(metrics));
            try
            {
                var values = observations.ToDictionary(o => o.Id, o => ExtractTwoStroke(o, p, metrics, config.Reed.DynamicLeaf), StringComparer.Ordinal);
                return (record, values);
            }
            catch (CalibrationEvaluationException ex) when (ex.Run is null)
            { throw new CalibrationEvaluationException(ex.State, ex.Message, record); }
        }

        private (PhysicalSolverRunRecord, IReadOnlyDictionary<string, double>) RunFourStroke(FourStrokeConfiguration baseConfig,
            int rpm, IReadOnlyList<PhysicalObservation> observations, CancellationToken cancellation, Stopwatch timer)
        {
            var config = baseConfig with { Speeds = new RpmRange(rpm, rpm, 1) };
            var p = config.Thermochemistry is null
                ? FourStrokeSimulator.Simulate(config, rpm, cancellation)
                : ReactiveSimulator.Simulate(config, rpm, cancellation);
            timer.Stop();
            var metrics = new Dictionary<string, double?>
            {
                ["indicated_power_w"] = p.IndicatedPowerW, ["brake_power_w"] = p.BrakePowerW,
                ["indicated_torque_nm"] = p.IndicatedTorqueNm, ["brake_torque_nm"] = p.BrakeTorqueNm,
                ["pumping_work_j"] = p.PumpingWorkJ, ["wall_heat_j"] = p.WallHeatJ,
                ["fuel_mass_kg"] = p.FuelMassKg, ["peak_pressure_pa"] = p.PeakPressurePa,
                ["peak_temperature_k"] = p.PeakTemperatureK, ["volumetric_efficiency"] = p.VolumetricEfficiency,
                ["mass_residual_kg"] = p.MassResidualKg, ["energy_residual_j"] = p.EnergyResidualJ,
                ["heat_released_j"] = p.HeatReleasedJ, ["gross_work_j"] = p.GrossWorkJ,
                ["friction_work_j"] = p.FrictionWorkJ, ["net_work_j"] = p.NetWorkJ
            };
            string revision = config.ModelIdentifier + "-solver-v1";
            var record = new PhysicalSolverRunRecord(ConditionIdentifier(rpm, observations), rpm, "Periodic",
                config.ModelIdentifier, revision, p.PeriodicError, p.AcceptedSteps + (long)p.RejectedSteps,
                timer.Elapsed.TotalMilliseconds, null, ToReadOnly(metrics));
            try { return (record, observations.ToDictionary(o => o.Id, o => ExtractFourStroke(o, p, metrics), StringComparer.Ordinal)); }
            catch (CalibrationEvaluationException ex) when (ex.Run is null)
            { throw new CalibrationEvaluationException(ex.State, ex.Message, record); }
        }

        private (PhysicalSolverRunRecord, IReadOnlyDictionary<string, double>) RunMultiTwoStroke(MultiTwoStrokeConfiguration baseConfig,
            int rpm, IReadOnlyList<PhysicalObservation> observations, CancellationToken cancellation, Stopwatch timer)
        {
            var config = baseConfig with { Cylinder = baseConfig.Cylinder with
            {
                Speeds = new RpmRange(rpm, rpm, 1),
                Numerics = baseConfig.Cylinder.Numerics with
                    { TraceCalibrationChannels = observations.Any(o => PhysicalTraceObservations.IsSpecialized(o.Observable)) }
            } };
            var run = radiationWarmStart is null
                ? TwoStrokeSimulator.Sweep(config, true, cancellation: cancellation).Runs.Single()
                : TwoStrokeSimulator.ResumeRadiationCalibration(config, radiationWarmStart, cancellation);
            if (run.Status != TwoStrokeRunStatus.Periodic || run.Point is null)
                return Invalid(rpm, run.Status.ToString(), run.Failure, timer, MultiTwoStrokeConfiguration.ModelId, config.Revision,
                    run.Convergence?.Residual, run.Convergence is null ? null : (long)run.Convergence.AcceptedSteps + run.Convergence.RejectedSteps,
                    ConditionIdentifier(rpm, observations));
            timer.Stop(); var p = run.Point;
            var metrics = new Dictionary<string, double?>
            {
                ["indicated_power_w"] = p.IndicatedPowerW, ["shaft_power_w"] = p.ShaftPowerW,
                ["indicated_torque_nm"] = p.IndicatedTorqueNm, ["shaft_torque_nm"] = p.ShaftTorqueNm,
                ["imep_pa"] = p.ImepPa, ["bmep_pa"] = p.BmepPa,
                ["intake_junction_pressure_pa"] = p.Cycle.FirstOrDefault().IntakeJunctionPa,
                ["exhaust_junction_pressure_pa"] = p.Cycle.FirstOrDefault().ExhaustJunctionPa
            };
            var record = new PhysicalSolverRunRecord(ConditionIdentifier(rpm, observations), rpm, "Periodic", MultiTwoStrokeConfiguration.ModelId, config.Revision,
                run.Convergence?.Residual, run.Convergence is null ? null : (long)run.Convergence.AcceptedSteps + run.Convergence.RejectedSteps,
                timer.Elapsed.TotalMilliseconds, null, ToReadOnly(metrics));
            try
            {
                return (record, observations.ToDictionary(o => o.Id, o => AcousticMouthObservation.IsReflection(o.Observable)
                    ? AcousticMouthObservation.Predict(o, config, p)
                    : ExtractMultiTwoStroke(o, p, metrics, config.Cylinder), StringComparer.Ordinal));
            }
            catch (CalibrationEvaluationException ex) when (ex.Run is null)
            { throw new CalibrationEvaluationException(ex.State, ex.Message, record); }
        }

        private (PhysicalSolverRunRecord, IReadOnlyDictionary<string, double>) RunMultiFourStroke(MultiConfiguration baseConfig,
            int rpm, IReadOnlyList<PhysicalObservation> observations, CancellationToken cancellation, Stopwatch timer)
        {
            var config = baseConfig with { Cylinder = baseConfig.Cylinder with { Speeds = new RpmRange(rpm, rpm, 1) } };
            var run = MultiSimulator.Run(config, cancellation: cancellation).Points.Single();
            timer.Stop();
            if (run.Status != MultiStatus.Converged || run.Metrics is null)
                return Invalid(rpm, run.Status.ToString(), run.Detail, timer, MultiConfiguration.ModelId,
                    config.Cylinder.ModelIdentifier + "-network-recovery-v1", run.PeriodicError, run.AcceptedSteps + run.RejectedSteps,
                    ConditionIdentifier(rpm, observations));
            var m = run.Metrics;
            var metrics = new Dictionary<string, double?>
            {
                ["indicated_power_w"] = m.IndicatedPowerW, ["brake_power_w"] = m.BrakePowerW,
                ["indicated_torque_nm"] = m.IndicatedTorqueNm, ["brake_torque_nm"] = m.BrakeTorqueNm,
                ["imep_pa"] = m.ImepPa, ["bmep_pa"] = m.BmepPa, ["volumetric_efficiency"] = m.VolumetricEfficiency,
                ["intake_junction_pressure_pa"] = run.Cycle.FirstOrDefault().IntakeJunctionPa,
                ["exhaust_junction_pressure_pa"] = run.Cycle.FirstOrDefault().ExhaustJunctionPa,
                ["intake_trunk_pressure_pa"] = run.Cycle.FirstOrDefault().IntakeTrunkPa,
                ["exhaust_trunk_pressure_pa"] = run.Cycle.FirstOrDefault().ExhaustTrunkPa
            };
            var record = new PhysicalSolverRunRecord(ConditionIdentifier(rpm, observations), rpm, "Periodic", MultiConfiguration.ModelId,
                config.Cylinder.ModelIdentifier + "-network-recovery-v1", run.PeriodicError,
                run.AcceptedSteps + run.RejectedSteps, timer.Elapsed.TotalMilliseconds, null, ToReadOnly(metrics));
            try { return (record, observations.ToDictionary(o => o.Id, o => ExtractMultiFourStroke(o, run, metrics), StringComparer.Ordinal)); }
            catch (CalibrationEvaluationException ex) when (ex.Run is null)
            { throw new CalibrationEvaluationException(ex.State, ex.Message, record); }
        }

        private (PhysicalSolverRunRecord, IReadOnlyDictionary<string, double>) Invalid(int rpm, string state, string? detail,
            Stopwatch timer, string? model = null, string? revision = null, double? error = null, long? attempts = null,
            string? conditionId = null)
        {
            timer.Stop();
            var record = new PhysicalSolverRunRecord(conditionId ?? ConditionIdentifier(rpm, []), rpm, state, model ?? ModelId, revision ?? Revision, error, attempts,
                timer.Elapsed.TotalMilliseconds, detail, new Dictionary<string, double?>());
            throw new CalibrationEvaluationException(state, detail ?? state, record);
        }

        private static string ConditionIdentifier(int rpm, IReadOnlyList<PhysicalObservation> observations)
        {
            var conditions = observations.Select(o => o.ConditionId).Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).ToArray();
            return conditions.Length == 0 ? $"rpm:{rpm}" : string.Join("+", conditions);
        }

        private static double ExtractTwoStroke(PhysicalObservation o, TwoStrokePoint p, IReadOnlyDictionary<string, double?> m, ReedLeaf? leaf)
        {
            if (PhysicalTraceObservations.IsCycleLedger(o.Observable))
                return PhysicalTraceObservations.CycleLedger(o.Observable, p.Balance, leaf is not null);
            if (o.AngleDeg is null)
                return m.TryGetValue(o.Observable, out var value) && value.HasValue ? value.Value :
                    throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no scalar {o.Observable}.");
            Func<TwoStrokeSample, double> get = s => o.Observable switch
            {
                "cylinder_pressure_pa" => s.CylinderPressurePa, "crankcase_pressure_pa" => s.CrankcasePressurePa,
                "intake_pressure_pa" => s.IntakeValvePressurePa, "exhaust_pressure_pa" => s.ExhaustPortPressurePa,
                // The current 0D cylinder adapter has no branch-resolved transfer tap.
                // Never substitute cylinder pressure for that missing measurement.
                "transfer_pressure_pa" => double.NaN, "cylinder_temperature_k" or "temperature_k" => s.CylinderTemperatureK,
                _ when PhysicalTraceObservations.IsSpecies(o.Observable) => PhysicalTraceObservations.Species(o.Observable, s.CylinderSpeciesKg),
                _ when PhysicalTraceObservations.IsBranch(o.Observable) => PhysicalTraceObservations.Branch(o, s),
                "reed_flow_kg_s" => s.ReedKgPerS, "transfer_flow_kg_s" => s.TransferKgPerS,
                "exhaust_flow_kg_s" => s.ExhaustOutKgPerS, "reed_lift_m" when leaf is not null => s.ReedLiftM,
                "reed_differential_pressure_pa" => s.IntakeValvePressurePa - s.CrankcasePressurePa,
                "reed_pressure_force_n" when leaf is not null =>
                    (s.IntakeValvePressurePa - s.CrankcasePressurePa) * leaf.TotalPressureAreaM2,
                "intake_wall_mean_temperature_k" or "intake_duct_wall_temperature_k" => s.IntakeWallMeanTemperatureK ?? double.NaN,
                "expansion_wall_mean_temperature_k" or "exhaust_expansion_wall_temperature_k" => s.ExpansionWallMeanTemperatureK ?? double.NaN,
                "fresh_cylinder_kg" => s.FreshCylinderKg, "jet_mass_kg" => s.JetMassKg ?? double.NaN,
                "jet_fresh_exhaust_kg_s" => s.JetFreshExhaustKgPerS ?? double.NaN,
                _ => double.NaN
            };
            return Observe(o, 360, p.Rpm, p.Trace, get);
        }

        private static double ExtractFourStroke(PhysicalObservation o, FourStrokePoint p, IReadOnlyDictionary<string, double?> m)
        {
            if (o.AngleDeg is null)
                return m.TryGetValue(o.Observable, out var value) && value.HasValue ? value.Value :
                    throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no scalar {o.Observable}.");
            Func<CycleSample, double> get = s => o.Observable switch
            {
                "cylinder_pressure_pa" => s.PressurePa, "cylinder_temperature_k" or "temperature_k" => s.TemperatureK,
                "intake_pressure_pa" => s.IntakePortPressurePa, "exhaust_pressure_pa" => s.ExhaustPortPressurePa,
                "intake_lift_m" => s.IntakeLiftM, "exhaust_lift_m" => s.ExhaustLiftM,
                "intake_flow_kg_s" => s.IntakeFlowKgPerS, "exhaust_flow_kg_s" => s.ExhaustFlowKgPerS,
                "heat_released_j" => s.HeatReleasedJ, "wall_heat_j" => s.WallHeatJ,
                _ when PhysicalTraceObservations.IsSpecies(o.Observable) => PhysicalTraceObservations.Species(o.Observable, s.Composition),
                _ => double.NaN
            };
            return Observe(o, 720, p.Rpm, p.Trace, get);
        }

        private static double ExtractMultiTwoStroke(PhysicalObservation o, MultiTwoStrokePoint p, IReadOnlyDictionary<string, double?> m, TwoStrokeConfiguration config)
        {
            if (o.Cylinder is null && o.AngleDeg is null && m.TryGetValue(o.Observable, out var value) && value.HasValue) return value.Value;
            if (o.AngleDeg is null)
            {
                if (o.Cylinder is int c)
                {
                    var member = p.Cylinders.Single(x => x.Number == c).Point;
                    if (PhysicalTraceObservations.IsCycleLedger(o.Observable))
                        return PhysicalTraceObservations.CycleLedger(o.Observable, member.Balance, config.Reed.DynamicLeaf is not null);
                    return o.Observable switch { "cylinder_work_j" => member.CylinderWorkJ, "crankcase_work_j" => member.CrankcaseWorkJ,
                        "wall_heat_j" => member.WallHeatJ, "fresh_delivered_kg" => member.FreshDeliveredKg,
                        "fresh_trapped_kg" => member.FreshTrappedKg, "residual_mass_kg" => member.ResidualMassKg,
                        "fresh_transfer_return_kg" => member.FreshTransferReturnKg, "fresh_exhaust_return_kg" => member.FreshExhaustReturnKg,
                        "fresh_exhaust_out_kg" => member.FreshExhaustOutKg, "fuel_burned_kg" => member.FuelBurnedKg,
                        "peak_pressure_pa" => member.PeakPressurePa, "peak_temperature_k" => member.PeakTemperatureK,
                        "delivery_ratio" => member.DeliveryRatio, "scavenging_efficiency" => member.ScavengingEfficiency,
                        _ => throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no per-cylinder scalar {o.Observable}.") };
                }
                throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no scalar {o.Observable}.");
            }
            if (o.Observable is "intake_junction_pressure_pa" or "exhaust_junction_pressure_pa")
                return Trace(o.AngleDeg.Value, 360, p.Cycle, s => o.Observable == "intake_junction_pressure_pa" ? s.IntakeJunctionPa ?? double.NaN : s.ExhaustJunctionPa ?? double.NaN, o.Id);
            if (o.Cylinder is int cylinder)
            {
                var member = p.Cylinders.Single(x => x.Number == cylinder);
                double localToNetwork = member.PhaseDeg - config.Exhaust.Opening(config.Geometry);
                return ExtractTwoStroke(o with { AngleDeg = o.AngleDeg + localToNetwork }, member.Point,
                    new Dictionary<string, double?>(), config.Reed.DynamicLeaf);
            }
            throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: angle-resolved multi-2T observation requires a cylinder or a junction channel.");
        }

        private static double ExtractMultiFourStroke(PhysicalObservation o, MultiPoint p, IReadOnlyDictionary<string, double?> m)
        {
            if (o.Cylinder is null && o.AngleDeg is null && m.TryGetValue(o.Observable, out var value) && value.HasValue) return value.Value;
            if (o.AngleDeg is null)
            {
                if (o.Cylinder is int c)
                {
                    var member = p.Cylinders.Single(x => x.CylinderNumber == c);
                    return o.Observable switch { "pumping_work_j" => member.PumpingWorkJ,
                        "wall_heat_j" => member.Trace.Count == 0 ? throw new CalibrationEvaluationException("TraceUnavailable", $"{o.Id}: no cylinder heat trace.") : member.Trace[^1].WallHeatJ,
                        "heat_released_j" => member.Trace.Count == 0 ? throw new CalibrationEvaluationException("TraceUnavailable", $"{o.Id}: no cylinder heat trace.") : member.Trace[^1].HeatReleasedJ,
                        "cylinder_temperature_k" => member.PeakTemperatureK,
                        _ => throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no per-cylinder scalar {o.Observable}.") };
                }
                if (o.Observable == "wall_heat_j")
                {
                    if (p.Cylinders.Any(cylinder => cylinder.Trace.Count == 0))
                        throw new CalibrationEvaluationException("TraceUnavailable", $"{o.Id}: one or more cylinders have no heat trace.");
                    return p.Cylinders.Sum(cylinder => cylinder.Trace[^1].WallHeatJ);
                }
                throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: no scalar {o.Observable}.");
            }
            if (o.Observable is "intake_junction_pressure_pa" or "exhaust_junction_pressure_pa" or "intake_trunk_pressure_pa" or "exhaust_trunk_pressure_pa" or "indicated_torque_nm")
                return Trace(o.AngleDeg.Value, 720, p.Cycle, s => o.Observable switch
                {
                    "intake_junction_pressure_pa" => s.IntakeJunctionPa, "exhaust_junction_pressure_pa" => s.ExhaustJunctionPa,
                    "intake_trunk_pressure_pa" => s.IntakeTrunkPa, "exhaust_trunk_pressure_pa" => s.ExhaustTrunkPa,
                    _ => s.IndicatedTorqueNm
                }, o.Id);
            if (o.Cylinder is int cylinder)
            {
                var member = p.Cylinders.Single(x => x.CylinderNumber == cylinder);
                Func<CycleSample, double> get = s => o.Observable switch
                {
                    "cylinder_pressure_pa" => s.PressurePa, "cylinder_temperature_k" or "temperature_k" => s.TemperatureK,
                    "intake_pressure_pa" => s.IntakePortPressurePa, "exhaust_pressure_pa" => s.ExhaustPortPressurePa,
                    "intake_lift_m" => s.IntakeLiftM, "exhaust_lift_m" => s.ExhaustLiftM,
                    "heat_released_j" => s.HeatReleasedJ, "wall_heat_j" => s.WallHeatJ,
                    _ when PhysicalTraceObservations.IsSpecies(o.Observable) => PhysicalTraceObservations.Species(o.Observable, s.Composition),
                    _ => double.NaN
                };
                return Observe(o with { AngleDeg = o.AngleDeg + member.FiringOffsetDeg }, 720, p.Rpm, member.Trace, get);
            }
            throw new CalibrationEvaluationException("ObservableUnavailable", $"{o.Id}: angle-resolved multicylinder observation requires cylinder or manifold channel.");
        }

        private static double Trace<T>(double requestedAngle, double period, IReadOnlyList<T> samples, Func<T, double> getValue, string id)
        {
            if (samples.Count < 2) throw new CalibrationEvaluationException("TraceUnavailable", $"{id}: solver returned no trace.");
            var angleProp = typeof(T).GetProperty("AngleDeg") ?? typeof(T).GetProperty("CrankAngleDeg");
            if (angleProp is null) throw new CalibrationEvaluationException("TraceUnavailable", $"{id}: trace has no phase coordinate.");
            double Angle(T sample) => (double)(angleProp.GetValue(sample) ?? throw new InvalidDataException("Null angle."));
            var sorted = samples.OrderBy(Angle).ToArray();
            double start = Angle(sorted[0]);
            double elapsed = (requestedAngle - start) % period;
            double target = start + (elapsed < 0 ? elapsed + period : elapsed);
            if (target >= start + period) target = start;
            int upper = Array.FindIndex(sorted, sample => Angle(sample) >= target);
            if (upper == 0) return Interpolate(sorted[0], sorted[0], start, start, target);
            if (upper < 0)
            {
                var left = sorted[^1]; var right = sorted[0];
                return Interpolate(left, right, Angle(left), Angle(right) + period, target);
            }
            var lo = sorted[upper - 1]; var hi = sorted[upper];
            return Interpolate(lo, hi, Angle(lo), Angle(hi), target);
            double Interpolate(T left, T right, double a, double b, double x)
            {
                double y0 = getValue(left), y1 = getValue(right);
                if (!double.IsFinite(y0) || !double.IsFinite(y1)) throw new CalibrationEvaluationException("ObservableUnavailable", $"{id}: trace does not contain the requested observable.");
                if (b == a) return y0;
                if (b < a || x < a || x > b)
                    throw new CalibrationEvaluationException("TraceUnavailable", $"{id}: the requested phase has no valid periodic interpolation bracket.");
                return y0 + (x - a) / (b - a) * (y1 - y0);
            }
        }

        private sealed record PhaseValue(double AngleDeg, double Value);

        private static double Observe<T>(PhysicalObservation observation, double phasePeriodDeg, int rpm,
            IReadOnlyList<T> samples, Func<T, double> getValue)
        {
            if (observation.AngleDeg is not double phase) throw new CalibrationEvaluationException("ObservableUnavailable", $"{observation.Id}: phase observation has no phase coordinate.");
            if (observation.SensorResponse is null) return Trace(phase, phasePeriodDeg, samples, getValue, observation.Id);
            double periodSeconds = phasePeriodDeg / 360 * 60 / rpm;
            var response = observation.SensorResponse;
            response.Validate();
            if (response.TimeConstantS > 20 * periodSeconds || response.DelayS > 20 * periodSeconds)
                throw new CalibrationEvaluationException("OperatorDomain", $"{observation.Id}: instrument response time/delay exceeds the registered periodic reconstruction domain.");
            var angleProperty = typeof(T).GetProperty("AngleDeg") ?? typeof(T).GetProperty("CrankAngleDeg")
                ?? throw new CalibrationEvaluationException("TraceUnavailable", $"{observation.Id}: no phase coordinate in the source trace.");
            double Angle(T s) => (double)(angleProperty.GetValue(s) ?? throw new InvalidDataException("Null trace phase."));
            var sorted = samples.OrderBy(Angle).ToArray();
            if (sorted.Length < 2) throw new CalibrationEvaluationException("TraceUnavailable", $"{observation.Id}: the sensor response requires a physical phase trace.");
            double firstAngle = Angle(sorted[0]);
            if (Angle(sorted[^1]) >= firstAngle + phasePeriodDeg - 1e-10) sorted = sorted[..^1];
            if (sorted.Length < 2) throw new CalibrationEvaluationException("TraceUnavailable", $"{observation.Id}: insufficient samples in one phase period.");
            int warmup = (int)Math.Ceiling((20 * response.TimeConstantS + response.DelayS) / periodSeconds);
            int cycles = Math.Clamp(warmup + 4, 8, 512);
            int n = checked(cycles * sorted.Length); var time = new double[n]; var pressure = new double[n];
            for (int cycle = 0; cycle < cycles; cycle++) for (int i = 0; i < sorted.Length; i++)
            {
                int k = cycle * sorted.Length + i;
                time[k] = cycle * periodSeconds + (Angle(sorted[i]) - firstAngle) / phasePeriodDeg * periodSeconds;
                pressure[k] = getValue(sorted[i]);
                if (!double.IsFinite(pressure[k])) throw new CalibrationEvaluationException("ObservableUnavailable", $"{observation.Id}: transducer source channel is absent from the physical trace.");
            }
            var filtered = response.ApplyTimeSeries(time, pressure, response.Gain * pressure[0] + response.Offset);
            var lastCycle = Enumerable.Range(0, sorted.Length).Select(i => new PhaseValue(Angle(sorted[i]), filtered[(cycles - 1) * sorted.Length + i])).ToArray();
            return Trace(phase, phasePeriodDeg, lastCycle, s => s.Value, observation.Id);
        }

        private static IReadOnlyDictionary<string, double?> ToReadOnly(Dictionary<string, double?> values) => values;
        private static double ReadPath(JsonNode node, string path) => ReadNumberNode(GetPath(node, path), path);

        private static double ReadNumberNode(JsonNode? current, string path)
        {
            if (current is null || !current.AsValue().TryGetValue<double>(out double value))
                throw new InvalidDataException($"Binding path is missing or not numeric: {path}.");
            return value;
        }

        private static bool HasValue(JsonNode node, string path)
        {
            try { return GetPath(node, path) is not null; }
            catch (InvalidDataException) { return false; }
        }

        private static JsonNode? GetPath(JsonNode node, string path)
        {
            var segments = ParsePath(path);
            JsonNode? current = node;
            foreach (var segment in segments)
            {
                current = segment.Index is int index
                    ? current is JsonArray array && index < array.Count ? array[index] : null
                    : current is JsonObject obj ? obj[segment.Name!] : null;
                if (current is null) throw new InvalidDataException($"Binding path {path} is missing.");
            }
            return current;
        }

        private static void SetPath(JsonNode node, string path, double value)
        {
            if (!double.IsFinite(value)) throw new InvalidDataException($"Binding {path} is nonfinite.");
            var segments = ParsePath(path);
            JsonNode current = node;
            foreach (var segment in segments[..^1])
                current = GetChild(current, segment, path) ?? throw new InvalidDataException($"Binding path {path} is missing.");
            var last = segments[^1];
            if (last.Index is int index)
            {
                if (current is not JsonArray array || index >= array.Count || array[index] is null)
                    throw new InvalidDataException($"Binding path {path} is missing.");
                array[index] = JsonValue.Create(value);
            }
            else
            {
                if (current is not JsonObject obj || obj[last.Name!] is null) throw new InvalidDataException($"Binding path {path} is missing.");
                obj[last.Name!] = JsonValue.Create(value);
            }
        }

        private sealed record PathSegment(string? Name, int? Index);
        private static PathSegment[] ParsePath(string path)
        {
            if (!Regex.IsMatch(path, @"^[A-Za-z_][A-Za-z0-9_]*(?:\.[A-Za-z_][A-Za-z0-9_]*|\[\d+\])*$", RegexOptions.CultureInvariant))
                throw new InvalidDataException($"Binding path syntax is invalid: {path}.");
            return Regex.Matches(path, @"([A-Za-z_][A-Za-z0-9_]*)|\[(\d+)\]", RegexOptions.CultureInvariant)
                .Select(m => m.Groups[1].Success
                    ? new PathSegment(m.Groups[1].Value, null)
                    : new PathSegment(null, int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        }

        private static JsonNode? GetChild(JsonNode current, PathSegment segment, string path) => segment.Index is int index
            ? current is JsonArray array && index < array.Count ? array[index] : null
            : current is JsonObject obj ? obj[segment.Name!] : null;
    }
}
