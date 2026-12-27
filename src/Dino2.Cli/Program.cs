using System.Text.Json;
using System.Security.Cryptography;
using Dino2.Core;
using Dino2.Storage;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.Multicylinder;
using Dino2.Core.Calibration;
using Dino2.Core.Studies;

static void WriteTwoStrokeNotices(TwoStrokeConfiguration configuration)
{
    foreach (string notice in configuration.ConfigurationNotices()) Console.Error.WriteLine(notice);
}

static void WriteTwoStrokeDomainNotices(TwoStrokeRun run)
{
    if (run.Status == TwoStrokeRunStatus.OutsideDomain)
        Console.Error.WriteLine($"{run.Rpm} RPM · fuera de dominio: {run.Failure}");
    if (run.Point?.CdDomain is { } domains)
        foreach (var domain in domains.Where(face => face.OutsideDomainSamples > 0))
            Console.Error.WriteLine(FormattableString.Invariant(
                $"{run.Rpm} RPM · {domain.Face}: {domain.OutsideDomainSamples}/{domain.QueriedSamples} muestras Cd/Cda fuera de dominio{(domain.PlateauUsed ? "; se usó plateau" : "")}."));
}

if (args.Length == 3 && args[0] == "--import-cfd-scavenging-profile")
{
    try
    {
        OutputPathGuard.EnsureDistinct([args[1]], [args[2]]);
        var profile = CfdScavengingProfileImporter.Load(args[1]);
        File.WriteAllText(args[2], JsonSerializer.Serialize(profile, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        Console.WriteLine($"CFD scavenging profile imported: {profile.Id}; points={profile.Curve!.Count}; SR=[0,{profile.MaximumSr:G6}]; evidence={profile.Source.Evidence}; source SHA-256={profile.Source.Sha256}");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

if (args is ["--experimental", var caseId, var repository, var comparisonOutput])
{
    using var cancellation = new CancellationTokenSource();
    ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    Console.CancelKeyPress += handler;
    try
    {
        OutputPathGuard.EnsureDistinct([], [args[3]]);
        var comparison = ExperimentalValidation.Run(repository, caseId, cancellation.Token);
        File.WriteAllText(comparisonOutput, JsonSerializer.Serialize(comparison, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{comparison.Case.Name}; {comparison.Case.Role}; {ResultProvenance.Describe(comparison.Solver)}");
        return 0;
    }
    catch (OperationCanceledException) { return 130; }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    finally { Console.CancelKeyPress -= handler; }
}
if ((args.Length == 3 && args[0] == "--calibrate-physical") ||
    (args.Length == 4 && args[0] == "--continue-physical"))
{
    using var cancellation = new CancellationTokenSource();
    ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    Console.CancelKeyPress += handler;
    try
    {
        OutputPathGuard.EnsureDistinct(args.Length == 4 ? [args[1], args[3]] : [args[1]], [args[2]]);
        var result = PhysicalCalibrationService.Run(args[1], args[2], cancellation.Token,
            p => Console.WriteLine($"evaluations={p.Evaluations} objective={p.Objective:G6} best={p.BestObjective:G6}"),
            continuationCheckpoint: args.Length == 4 ? args[3] : null);
        Console.WriteLine($"Physical calibration complete: {result.Name}; solver={result.SolverKind}; class={result.Classification}; objective={result.Optimization.WeightedObjective:G6}; evals={result.Optimization.Evaluations}; solverRuns={result.SolverEvaluations}");
        return result.Optimization.BudgetExhausted ? 3 : 0;
    }
    catch (OperationCanceledException) { Console.Error.WriteLine("Physical calibration cancelled; checkpoint saved when progress was available."); return 130; }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    finally { Console.CancelKeyPress -= handler; }
}
if (args.Length == 4 && args[0] == "--generate-physical-synthetic")
{
    try
    {
        OutputPathGuard.EnsureDistinct([args[1], args[2]], [args[4]]);
        var truth = PhysicalCalibrationService.GenerateSynthetic(args[1], args[2], args[3]);
        Console.WriteLine($"Synthetic solver campaign generated: {truth.Name}; solver={truth.SolverKind}; observations={truth.SolverPredictions.Count}; classification={truth.Classification}");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 3 && args[0] == "--design-2t-pareto")
    return TwoStrokeParetoDesignCommand.Execute(args[1], args[2]);
if (args.Length is 5 or 7 && args[0] == "--profile-physical")
{
    using var cancellation = new CancellationTokenSource();
    ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
    Console.CancelKeyPress += handler;
    try
    {
        var grid = args[3].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        int starts = args.Length == 7 ? int.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture) : 2;
        int evaluations = args.Length == 7 ? int.Parse(args[6], System.Globalization.CultureInfo.InvariantCulture) : 1200;
        var profile = PhysicalCalibrationService.Profile(args[1], args[2], grid, starts, evaluations, cancellation: cancellation.Token,
            progress: (i, value, best) => Console.WriteLine($"profile={i} fixed={value:G8} best={best:G8}"));
        File.WriteAllText(args[4], JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Physical profile complete: {profile.Parameter}; minimum={profile.BestValue:G8}; objective={profile.BestObjective:G8}; lowerOpen={profile.ProfileOpenAtLowerBound}; upperOpen={profile.ProfileOpenAtUpperBound}");
        return 0;
    }
    catch (OperationCanceledException) { Console.Error.WriteLine("Physical profile cancelled; completed points remain available only in progress output."); return 130; }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    finally { Console.CancelKeyPress -= handler; }
}
if (args.Length is 3 or 4 && args[0] == "--refine-physical")
{
    try
    {
        OutputPathGuard.EnsureDistinct([args[1]], [args[2]]);
        var result = PhysicalCalibrationService.Refine(args[1], args[2], args.Length == 4 ? args[3] : null);
        Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Physical refinement complete: {result.CampaignName}; {string.Join(", ", result.Categories.Select(c => c.Category + "=" + c.Status))}");
        return result.Categories.Any(c => c.Status == "Failed") ? 2 : 0;
    }
    catch (OperationCanceledException) { Console.Error.WriteLine("Physical refinement cancelled."); return 130; }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length is 3 or 4 && args[0] == "--calibrate-acoustic")
{
    try
    {
        string input = Path.GetFullPath(args[1]);
        double maxKa = args.Length == 4 ? double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : .25;
        var data = AcousticCalibrationCsv.Read(input, maxKa);
        var result = SinglePoleAcousticCalibrator.Fit(data.Observations, data.SourceSha256, maximumKa: maxKa);
        File.WriteAllText(args[2], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        var values = result.Fit.Parameters.ToDictionary(p => p.Name, p => p.Value);
        Console.WriteLine($"Acoustic auxiliary calibration complete: data={result.DataClass}; beta={values["beta"]:G8}; delta={values["delta"]:G8}; objective={result.Fit.WeightedObjective:G8}; points={data.Observations.Count}; not engine calibration");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 3 && args[0] == "--calibrate-cd-map")
{
    try
    {
        string input = Path.GetFullPath(args[1]);
        var request = JsonSerializer.Deserialize<CdMapCalibrationRequest>(File.ReadAllText(input), new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Cd map calibration request is empty.");
        string actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));
        var result = CdMapCalibrator.Fit(request with { SourceSha256 = actualHash });
        File.WriteAllText(args[2], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Cd map fit complete: nodes={result.Map.Nodes.Count}; observedCoverage={string.Join(",", result.CoverageByFaceDirection.Select(p => p.Key + ":" + p.Value.ToString("P0")))}; class={result.DataClass}");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length is 7 or 8 && args[0] == "--install-cd-map")
{
    try
    {
        int transferPathIndex = args.Length == 8
            ? int.Parse(args[7], System.Globalization.CultureInfo.InvariantCulture) : 0;
        var installed = CdMapCalibrationInstaller.Install(args[1], args[2], args[3], args[4], args[5], args[6], transferPathIndex);
        Console.WriteLine($"Cd map installed: target={installed.Target}; face={installed.Face}; direction={installed.Direction}; nodes={installed.GridNodes}; observedCoverage={installed.ObservedCoverageFraction:P0}; model={installed.CompatibleModel}; source={installed.SourceSha256}");
        Console.WriteLine("The output project preserves the fitted node covariance and provenance; include the matching reverse-direction fit before evaluating reverse flow.");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 3 && args[0] == "--calibrate-thermal")
{
    try
    {
        var request = JsonSerializer.Deserialize<ThermalCalibrationRequest>(File.ReadAllText(args[1]), new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Thermal calibration request is empty.");
        request = request with { SourceSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(args[1]))) };
        var result = LumpedThermalCalibrator.Fit(request);
        File.WriteAllText(args[2], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Thermal auxiliary calibration complete: objective={result.Fit.WeightedObjective:G8}; class={request.DataClass}; not engine calibration");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

if (args.Length == 2 && args[0] == "--calibrate-synthetic")
{
    try
    {
        var results = CalibrationExamples.VerifySyntheticBanks();
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { stage = 16, classification = "synthetic-method-verification-only", results }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Synthetic calibration banks passed: {results.Count}; output={args[1]}");
        return 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 3 && args[0] == "--calibrate")
{
    try
    {
        var input = Path.GetFullPath(args[1]);
        var problem = JsonSerializer.Deserialize<CalibrationProblem>(File.ReadAllText(input), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Calibration problem JSON is empty.");
        problem = problem with { Source = input, SourceSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input))) };
        var result = CalibrationEngine.Run(problem);
        CalibrationEngine.SaveResult(args[2], result);
        Console.WriteLine($"Calibration complete: {result.Name}; data={result.DataClass}; objective={result.WeightedObjective:G6}; evaluations={result.Evaluations}; budgetExhausted={result.BudgetExhausted}");
        return result.BudgetExhausted ? 3 : 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 4 && args[0] == "--calibrate-csv")
{
    try
    {
        var designPath = Path.GetFullPath(args[1]);
        var definition = JsonSerializer.Deserialize<CalibrationCampaignDefinition>(File.ReadAllText(designPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Calibration design JSON is empty.");
        var dataPath = Path.GetFullPath(args[2]);
        byte[] designBytes = File.ReadAllBytes(designPath), dataBytes = File.ReadAllBytes(dataPath);
        byte[] combined = new byte[designBytes.Length + dataBytes.Length];
        Buffer.BlockCopy(designBytes, 0, combined, 0, designBytes.Length);
        Buffer.BlockCopy(dataBytes, 0, combined, designBytes.Length, dataBytes.Length);
        var problem = CalibrationObservationSet.ReadCsv(dataPath, definition.Name, definition.Parameters, definition.DataClass, dataPath)
            with { Source = $"{designPath};{dataPath}", SourceSha256 = Convert.ToHexString(SHA256.HashData(combined)) };
        var result = CalibrationEngine.Run(problem, definition.Seed, definition.Starts, definition.MaximumEvaluations);
        CalibrationEngine.SaveResult(args[3], result);
        Console.WriteLine($"Calibration complete: {result.Name}; data={result.DataClass}; objective={result.WeightedObjective:G6}; evaluations={result.Evaluations}; budgetExhausted={result.BudgetExhausted}");
        return result.BudgetExhausted ? 3 : 0;
    }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

// OPT-05: flujo end-to-end del optimizador de diseño 4T (definir objetivos, ejecutar, pausar,
// reanudar, clasificar, revalidar). 0 = completada (puede agotar presupuesto), 3 = pausada, 1 = error.
if (args.Length == 4 && (args[0] == "--design-4t" || args[0] == "--resume-design-4t"))
{
    try { return DesignOptimizationCommand.Execute(args[1], args[2], args[3], null, args[0] == "--resume-design-4t"); }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}
if (args.Length == 6 && args[0] == "--design-4t" && args[4] == "--pause-after")
{
    try { return DesignOptimizationCommand.Execute(args[1], args[2], args[3], args[5], false); }
    catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
}

if (args.Length is < 2 or > 5 || (args.Length == 5 && args[0] != "--2t"))
{
    Console.Error.WriteLine("Uso: Dino2.Cli --experimental tcc-iii|x30 raíz salida.json | --calibrate-physical campaña.json resultado.json | --continue-physical campaña.json resultado.json checkpoint.json | --refine-physical campaña.json resultado.json [fit.json] | --profile-physical campaña.json parámetro v1,v2,... perfil.json [arranques evaluacionesPorPunto] | --calibrate-acoustic datos.csv resultado.json [maxKa] | --calibrate-cd-map request.json resultado.json | --install-cd-map fit.json base-2t.json salida-2t.json target face direction [pathIndex] | --calibrate-thermal request.json resultado.json | --generate-physical-synthetic diseño.json campaña.json truth.json | --calibrate problema.json resultado.json | --calibrate-csv diseño.json mediciones.csv resultado.json | --calibrate-synthetic resultado.json | otto.json resultados.csv | --2t proyecto.json curva.csv traza.csv presion.csv | --4t/--2t/--multi/--multi-2t proyecto.json curva.csv [traza.csv] | --example-4t/--example-2t/--example-transfer-faces-2t proyecto.json | --example-multi/--example-multi-2t proyecto.json cilindros | --example-dynamic-2t/--example-dynamic-multi-2t proyecto.json [cilindros] | --design-2t-pareto solicitud.json resultado.json | --design-4t solicitud.json checkpoint.json resultado.json [--pause-after n] | --resume-design-4t solicitud.json checkpoint.json resultado.json");
    return 2;
}
try
{
    if (args[0] == "--example-recovery-2t" && args.Length == 2)
    {
        TwoStrokeFiles.Save(args[1], new(TwoStrokeConfiguration.RecoveryExample, null));
        return 0;
    }
    if (args[0] == "--example-dynamic-2t" && args.Length == 2)
    {
        var basis = TwoStrokeConfiguration.RecoveryExample;
        TwoStrokeFiles.Save(args[1], new(basis with
        {
            Reed = basis.Reed with { DynamicLeaf = new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4) }
        }, null));
        return 0;
    }
    if (args[0] == "--example-transfer-faces-2t" && args.Length == 2)
    {
        var basis = TwoStrokeConfiguration.RecoveryExample;
        var transfers = new TransferDuctSet([
            new TransferDuctPath(new Dino2.Core.GasDynamics.DuctGeometry(.12, .030, .026, 12), .4)
            {
                CrankcaseFace = new PistonPort(.042, .009, .011, .00020, .73),
                CylinderFace = new PistonPort(.043, .009, .011, .00018, .74),
                CrankcasePhaseDeg = .5, CylinderPhaseDeg = -.5
            },
            new TransferDuctPath(new Dino2.Core.GasDynamics.DuctGeometry(.22, .026, .033, 20), .6)
            {
                CrankcaseFace = new PistonPort(.043, .009, .010, .00016, .75),
                CylinderFace = new PistonPort(.042, .010, .011, .00020, .73),
                CrankcasePhaseDeg = -.5, CylinderPhaseDeg = .5
            }
        ]);
        var configuration = basis with
        {
            IndependentTransfers = transfers,
            Speeds = new(5000, 5000, 1),
            Numerics = basis.Numerics with { MaximumCycles = 160, PeriodicTolerance = 1e-6,
                Courant = .25, MaximumStepDeg = .35 }
        };
        configuration.Validate();
        TwoStrokeFiles.Save(args[1], new(configuration, null));
        return 0;
    }
    if (args[0] == "--example-dynamic-multi-2t" && args.Length == 3 && int.TryParse(args[2], out int dynamicCount))
    {
        var basis = MultiTwoStrokeConfiguration.Example(dynamicCount, ExteriorBoundary.PressureReservoir);
        TwoStrokeFiles.SaveMulti(args[1], new(basis with
        {
            Cylinder = basis.Cylinder with
            {
                Reed = basis.Cylinder.Reed with { DynamicLeaf = new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4) }
            }
        }));
        return 0;
    }
    if (args[0] == "--example-recovery-4t" && args.Length == 2)
    {
        var basis = ThermochemicalOptions.EquilibriumExample;
        FourStrokeFiles.Save(args[1], new(basis with
        {
            Thermochemistry = basis.Thermochemistry! with { BurnLaw = BurnLaw.PrescribedWiebe },
            Ducts = GasPath.RecoveryExample, Speeds = new(3000, 6000, 1500),
            Solver = basis.Solver with { PeriodicTolerance = .0001, MaximumCycles = 125 }
        }, null));
        return 0;
    }
    if (args[0] == "--example-multi-2t" && args.Length == 3 && int.TryParse(args[2], out int count2T))
    {
        TwoStrokeFiles.SaveMulti(args[1], new(MultiTwoStrokeConfiguration.Example(count2T, ExteriorBoundary.PressureReservoir)));
        return 0;
    }
    if (args[0] == "--multi-2t" && args.Length >= 3)
    {
        var project = TwoStrokeFiles.LoadMulti(args[1]);
        WriteTwoStrokeNotices(project.Current.Cylinder);
        var sweep = TwoStrokeSimulator.Sweep(project.Current);
        TwoStrokeFiles.ExportMulti(args[2], sweep);
        foreach (var run in sweep.Runs.Where(r => r.RestartState is not null))
        {
            string restartPath = args[2] + $".{run.Rpm}.restart.json";
            TwoStrokeFiles.SaveMultiRestart(restartPath, run.RestartState!);
            long? diagnosticAttempts = run.Convergence is { } diagnostic
                ? (long)diagnostic.AcceptedSteps + diagnostic.RejectedSteps : null;
            Console.Error.WriteLine($"Work budget exhausted; EVO restart saved to {restartPath}; " +
                $"diagnostic through last complete cycle accepted={run.Convergence?.AcceptedSteps}, rejected={run.Convergence?.RejectedSteps}, attempts={diagnosticAttempts}; " +
                $"checkpoint accumulated accepted={run.RestartState!.AcceptedSteps}, rejected={run.RestartState.RejectedSteps}, attempts={run.RestartState.StepAttempts}");
        }
        if (args.Length == 4 && sweep.Runs.FirstOrDefault(r => r.Point is not null) is { } solved)
            TwoStrokeFiles.ExportMultiCycle(args[3], sweep, solved.Rpm);
        if (project.Original is { } a)
        {
            var baseline = TwoStrokeSimulator.Sweep(a, false);
            TwoStrokeFiles.ExportMultiComparison(Path.ChangeExtension(args[2], ".comparison.csv"), baseline, sweep, null);
        }
        foreach (var run in sweep.Runs)
        {
            Console.WriteLine(run.Point is { } p
                ? FormattableString.Invariant($"{run.Rpm}: Pi={p.IndicatedPowerW:F2} W, P={p.ShaftPowerW:F2} W, T={p.ShaftTorqueNm:F4} Nm, cycles={run.Convergence?.Cycles}, periodic={run.Convergence?.Residual:E3}")
                : $"{run.Rpm}: {run.Status} · {run.Failure}");
            if (run.Convergence?.Shooting is { } shooting)
                Console.WriteLine(FormattableString.Invariant(
                    $"evaluations={shooting.Evaluations}, restarts={shooting.AcceptedRestarts}, rejected={shooting.RejectedRestarts}, invalid={shooting.InvalidProposals}, period_two={run.Convergence.PeriodTwoResidual:E3}"));
        }
        return sweep.Complete ? 0 : 1;
    }
    if (args[0] == "--resume-multi-2t" && args.Length == 4)
    {
        var project = TwoStrokeFiles.LoadMulti(args[1]);
        var restart = TwoStrokeFiles.LoadMultiRestart(args[2]);
        var run = TwoStrokeSimulator.Resume(project.Current, restart, trace: true);
        var sweep = new MultiTwoStrokeSweep(project.Current, [run])
            { Provenance = ResultProvenance.Capture(MultiTwoStrokeConfiguration.ModelId, project.Current.Revision) };
        TwoStrokeFiles.ExportMulti(args[3], sweep);
        if (run.RestartState is not null) TwoStrokeFiles.SaveMultiRestart(args[3] + ".restart.json", run.RestartState);
        Console.WriteLine(run.Point is { } point
            ? FormattableString.Invariant($"{run.Rpm}: periodic; W={point.ShaftPowerW:F2} W; cycles={run.Convergence?.Cycles}")
            : $"{run.Rpm}: {run.Status} · {run.Failure}");
        return run.Status == TwoStrokeRunStatus.Periodic ? 0 : 1;
    }
    if (args[0] == "--example-multi" && args.Length == 3 && int.TryParse(args[2], out int count))
    {
        MultiFiles.Save(args[1], new(MultiConfiguration.Example(count, ExteriorBoundary.PressureReservoir)));
        return 0;
    }
    if (args[0] == "--multi" && args.Length >= 3)
    {
        var project = MultiFiles.Load(args[1]);
        if (project.Current.Cylinder.Ducts?.BoundaryNotice() is { } notice) Console.Error.WriteLine(notice);
        var multicylinder = MultiSimulator.Run(project.Current);
        MultiFiles.Export(args[2], multicylinder);
        if (args.Length == 4 && multicylinder.Points.FirstOrDefault(p => p.Status == MultiStatus.Converged) is { } cycle)
            MultiFiles.ExportTrace(args[3], multicylinder, cycle.Rpm);
        if (project.Original is { } a)
        {
            var original = MultiSimulator.Run(a);
            MultiFiles.ExportComparison(Path.ChangeExtension(args[2], ".comparison.csv"), original, multicylinder,
                MultiComparison.Compare(original, multicylinder));
        }
        foreach (var point in multicylinder.Points)
            Console.WriteLine(point.Metrics is { } m
                ? FormattableString.Invariant($"{point.Rpm}: Pi={m.IndicatedPowerW:F2} W, Pb={m.BrakePowerW:F2} W, Tb={m.BrakeTorqueNm:F4} Nm, cycles={point.Cycles}, periodic={point.PeriodicError:E3}")
                : $"{point.Rpm}: {point.Status} · {point.Detail}");
        Console.WriteLine(FormattableString.Invariant($"{MultiConfiguration.ModelId}: {multicylinder.ElapsedMilliseconds / 1000:F3} s."));
        return multicylinder.Points.All(p => p.Status == MultiStatus.Converged) ? 0 : 1;
    }
    if (args[0] == "--example-2t" && args.Length == 2)
    {
        var template = TwoStrokeConfiguration.MotorcycleTemplate;
        TwoStrokeFiles.Save(args[1], new(template, null));
        WriteTwoStrokeNotices(template);
        return 0;
    }
    if (args[0] == "--2t" && args.Length is >= 3 and <= 5)
    {
        var project = TwoStrokeFiles.Load(args[1]);
        WriteTwoStrokeNotices(project.Current);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        bool pressureMap = args.Length == 5;
        var current = TwoStrokeSimulator.Sweep(project.Current, trace: args.Length >= 4, observeDuctPressure: pressureMap);
        if (pressureMap) TwoStrokeFiles.ExportExhaustPressure(args[4], current);
        TwoStrokeFiles.Export(args[2], current);
        foreach (var run in current.Runs.Where(r => r.RestartState is not null))
        {
            string restartPath = args[2] + $".{run.Rpm}.restart.json";
            TwoStrokeFiles.SaveRestart(restartPath, run.RestartState!);
            Console.Error.WriteLine($"Work budget exhausted; compatible EVO restart saved to {restartPath}");
        }
        if (pressureMap)
        {
            foreach (var run in current.Runs)
                if (run.Point is { } point)
                    TwoStrokeFiles.ExportTrace(Path.ChangeExtension(args[3], $".{run.Rpm}.csv"), point, current.Provenance);
        }
        else if (args.Length == 4 && current.Runs.FirstOrDefault(r => r.Point is not null)?.Point is { } p)
            TwoStrokeFiles.ExportTrace(args[3], p, current.Provenance);
        if (project.Original is not null)
        {
            WriteTwoStrokeNotices(project.Original);
            var original = TwoStrokeSimulator.Sweep(project.Original, false);
            foreach (var run in original.Runs) WriteTwoStrokeDomainNotices(run);
            TwoStrokeFiles.ExportComparison(Path.ChangeExtension(args[2], ".comparison.csv"), original, current);
        }
        foreach (var run in current.Runs)
        {
            WriteTwoStrokeDomainNotices(run);
            Console.WriteLine(run.Point is { } point
                ? FormattableString.Invariant($"{point.Rpm}: Pi={point.IndicatedPowerW:F2} W, P={point.ShaftPowerW:F2} W, T={point.ShaftTorqueNm:F4} Nm, fresh={point.FreshTrappedKg:E4} kg, cycles={point.Cycles}, periodic={point.PeriodicError:E3}")
                : $"{run.Rpm}: {run.Failure}");
        }
        Console.WriteLine(FormattableString.Invariant($"{current.ModelId}: {timer.Elapsed.TotalSeconds:F3} s."));
        return current.Complete ? 0 : 1;
    }
    if (args[0] == "--resume-2t" && args.Length == 4)
    {
        var project = TwoStrokeFiles.Load(args[1]);
        WriteTwoStrokeNotices(project.Current);
        var restart = TwoStrokeFiles.LoadRestart(args[2]);
        var run = TwoStrokeSimulator.Resume(project.Current, restart, trace: true);
        WriteTwoStrokeDomainNotices(run);
        var sweep = new TwoStrokeSweep(project.Current, [run], project.Current.Revision)
            { Provenance = ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, project.Current.Revision) };
        TwoStrokeFiles.Export(args[3], sweep);
        if (run.Point is { } point) TwoStrokeFiles.ExportTrace(args[3] + ".trace.csv", point, sweep.Provenance);
        if (run.RestartState is not null) TwoStrokeFiles.SaveRestart(args[3] + ".restart.json", run.RestartState);
        Console.WriteLine(run.Point is { } resumedPoint
            ? FormattableString.Invariant($"{run.Rpm}: periodic; W={resumedPoint.ShaftPowerW:F2} W; cycles={resumedPoint.Cycles}")
            : $"{run.Rpm}: {run.Status} · {run.Failure}");
        return run.Status == TwoStrokeRunStatus.Periodic ? 0 : 1;
    }
    if ((args[0] == "--example-4t" || args[0] == "--example-reactive" || args[0] == "--example-equilibrium" || args[0] == "--example-ducts") && args.Length == 2)
    {
        FourStrokeFiles.Save(args[1], new(args[0] switch
        {
            "--example-ducts" => ThermochemicalOptions.EquilibriumExample with
            {
                Thermochemistry = ThermochemicalOptions.Default with { Products = ProductChemistry.ClosedCycleEquilibrium, BurnLaw = BurnLaw.PrescribedWiebe },
                Ducts = GasPath.RecoveryExample, Speeds = new(2000, 6000, 1000)
            },
            "--example-equilibrium" => ThermochemicalOptions.EquilibriumExample,
            "--example-reactive" => ThermochemicalOptions.Example,
            _ => FourStrokeConfiguration.Example
        }, null));
        return 0;
    }
    if (args[0] == "--4t" && args.Length >= 3)
    {
        var project = FourStrokeFiles.Load(args[1]);
        if (project.Current.Ducts?.BoundaryNotice() is { } notice) Console.Error.WriteLine(notice);
        var simulation = EngineSimulation.Run(project.Current);
        FourStrokeFiles.Export(args[2], simulation);
        if (args.Length == 4 && simulation.Points.FirstOrDefault() is { } firstPoint)
            FourStrokeFiles.ExportTrace(args[3], simulation, firstPoint.Rpm);
        if (project.Original is not null)
        {
            var original = EngineSimulation.Run(project.Original);
            FourStrokeFiles.ExportComparison(Path.ChangeExtension(args[2], ".comparison.csv"), original, simulation);
        }
        Console.WriteLine($"{simulation.Model}: {simulation.Points.Count} RPM, {simulation.ElapsedMilliseconds:F1} ms. Sin validación experimental.");
        foreach (var p in simulation.Points)
            Console.WriteLine(FormattableString.Invariant($"{p.Rpm}: Pi={p.IndicatedPowerW:F2} W, Pb={p.BrakePowerW:F2} W, Tb={p.BrakeTorqueNm:F4} Nm, VE={p.VolumetricEfficiency:F5}, cycles={p.Cycles}, periodic={p.PeriodicError:E3}"));
        foreach (var f in simulation.Failures) Console.WriteLine($"{f.Rpm}: {f.Kind} · {f.Message}");
        return simulation.Complete ? 0 : 1;
    }
    if (args.Length != 2) throw new ArgumentException("Argumentos inválidos. Use --4t proyecto.json resultados.csv [traza.csv].");
    var result = OttoCycle.Calculate(ConfigurationFile.Load(args[0]));
    ResultCsv.Save(args[1], result);
    Console.WriteLine(FormattableString.Invariant(
        $"{OttoCycle.ModelId}: {result.Points.Count} puntos; W={result.WorkJ:R} J/ciclo; eta={result.Efficiency:R}; par={result.Points[0].IndicatedTorqueNm:R} Nm indicados ideales."));
    return 0;
}
catch (Exception e) when (e is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArithmeticException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
