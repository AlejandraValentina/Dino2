using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Core.Supercharging;
using Dino2.Storage;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["--2t-pareto-design"])
{
    var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
    var result = TwoStrokeParetoDesign.Run(basis,
        [new(TwoStrokeParameter.StingerLength, 120, 140, 20)],
        [new(TwoStrokeDesignObjectiveKind.PeakPower), new(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass)]);
    foreach (var row in result.Study.Evaluations)
        Console.WriteLine($"candidate={row.Id}; status={row.Status}; error={row.Error ?? "none"}");
    foreach (var candidate in result.Candidates)
        Console.WriteLine($"rank={candidate.Id}; eligible={candidate.Eligible}; scores={string.Join(',', candidate.Scores)}; exclusion={candidate.Exclusion ?? "none"}");
    Check(!result.Cancelled && result.Candidates.Count == 3 && result.Candidates.All(c => c.Eligible),
        "2T Pareto: una evaluación convergida por candidato");
    Check(result.ParetoFront.Count is > 0 && result.ParetoFront.Count <= result.Candidates.Count &&
        result.ParetoFront.All(id => result.Candidates[id].Eligible),
        "2T Pareto: frente contiene solo soluciones elegibles");
    Check(result.Candidates[0].Scores.Count == 2 && result.Candidates[0].ParameterValues.Count == 0 &&
        result.Candidates.Skip(1).All(c => c.ParameterValues.Count == 1),
        "2T Pareto: línea base y cambios geométricos quedan trazables");
    Console.WriteLine($"2T_PARETO_DESIGN=PASS candidates={result.Candidates.Count} front={string.Join(',', result.ParetoFront)} elapsed_ms={result.Milliseconds:F1}");
    return;
}
if (args is ["--2t-pareto-hardening"])
{
    var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
    TwoStrokeStudyRun? checkpoint = null;
    var axes = new[] { new TwoStrokeAxis(TwoStrokeParameter.StingerLength, 120, 140, 20) };
    var objectives = new[] { new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.PeakPower), new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.MaximumPressure) };
    var firstRun = TwoStrokeParetoDesign.Run(basis, axes, objectives, workers: 2, checkpoint: snapshot => checkpoint = snapshot);
    Check(firstRun.Candidates.Count == 3 && firstRun.Candidates.All(c => c.Eligible), "Pareto checkpoint: ejecución y candidatos factibles");
    var sensitivity = TwoStrokeParetoDesign.Sensitivity(firstRun, 1);
    Check(sensitivity.Count == 1 && sensitivity[0].Neighbors == 1 && sensitivity[0].ScoreChangePerStep.All(value => value.HasValue),
        "Pareto robustness: sensibilidad finita a vecino de diseño perturbado");
    Check(checkpoint?.Evaluations.Count == 3, "Pareto checkpoint: persiste cada evaluación terminada");
    var fingerprint = TwoStrokeParetoDesign.Fingerprint(basis, axes, objectives);
    string folder = Path.Combine(Path.GetTempPath(), "dino2-pareto-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
    try
    {
        string file = Path.Combine(folder, "run.json");
        TwoStrokeFiles.SaveParetoCheckpoint(file, new(checkpoint!, fingerprint));
        var restored = TwoStrokeFiles.LoadParetoCheckpoint(file, fingerprint);
        var resumedPareto = TwoStrokeParetoDesign.Run(basis, axes, objectives, workers: 2, resume: restored.Study);
        Check(resumedPareto.Candidates.Zip(firstRun.Candidates).All(pair => pair.First.Scores.SequenceEqual(pair.Second.Scores)) &&
            resumedPareto.ParetoFront.SequenceEqual(firstRun.ParetoFront), "Pareto checkpoint: reanudación reproducible y paralela");
        bool rejectsMismatch = false;
        try { TwoStrokeFiles.LoadParetoCheckpoint(file, new string('0', 64)); } catch (InvalidDataException) { rejectsMismatch = true; }
        Check(rejectsMismatch, "Pareto checkpoint: huella incompatible rechazada");
    }
    finally { Directory.Delete(folder, true); }
    var rejected = TwoStrokeParetoDesign.Run(basis, axes, objectives, constraints:
        [new(TwoStrokeDesignConstraintKind.MaximumPeakPressurePa, 1)], resume: checkpoint);
    Check(rejected.Candidates.All(c => !c.Eligible && c.Exclusion?.Contains("MaximumPeakPressurePa", StringComparison.Ordinal) == true),
        "Pareto constraints: límite duro de presión excluye candidato");
    bool rejectsInvalidTrap = false;
    try { _ = TwoStrokeParetoDesign.Run(basis, axes, objectives, constraints: [new(TwoStrokeDesignConstraintKind.MinimumTrappingEfficiency, 1.01)], resume: checkpoint); }
    catch (ArgumentException) { rejectsInvalidTrap = true; }
    Check(rejectsInvalidTrap, "Pareto constraints: dominio de eficiencia [0,1]");
    var useful = TwoStrokeParetoDesign.Run(basis, axes,
        [new(TwoStrokeDesignObjectiveKind.UsefulBandwidth, new RpmBand(4000, 4000)), new(TwoStrokeDesignObjectiveKind.PeakTorque)], resume: checkpoint);
    Check(useful.Candidates.All(c => c.Scores[0] == 0), "Pareto objective: banda útil mide anchura de RPM");
    using (var cancelled = new CancellationTokenSource())
    {
        cancelled.Cancel();
        var stopped = TwoStrokeParetoDesign.Run(basis, axes, objectives, cancellation: cancelled.Token);
        Check(stopped.Cancelled && stopped.Study.Evaluations.Count == 0, "Pareto cancellation: no inicia ni pierde estado incompleto");
    }
    Console.WriteLine("2T_PARETO_HARDENING=PASS objectives=bandwidth,pressure constraints=hard checkpoint=resume-parallel");
    return;
}
if (args is ["--turbo-2t"])
{
    var basis = TwoStrokeConfiguration.Example with { Speeds = new(6000, 6000, 1) };
    var shaft = new TurboShaftConfiguration("2t", .00002, .0005, 32000, 150000);
    var compressor = new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
    { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = shaft.Id,
        MechanicalEfficiency = .96, DisplacementM3PerRev = 1.8e-5, EffectiveLeakageAreaM2 = 2e-6 };
    var turbine = new GasLinkComponent(GasLinkComponentKind.Turbine)
    { TurboShaftId = shaft.Id, TurbineEffectiveAreaM2 = .000085, TurbineDischargeCoefficient = .85,
        TurbineTotalToTotalEfficiency = .75, TurbineMechanicalEfficiency = .95 };
    var wastegate = new GasLinkComponent(GasLinkComponentKind.Wastegate)
    { OpeningMode = BypassOpeningMode.Fixed, FixedFraction = .1, GeometricAreaM2 = .00002, DischargeCoefficient = .7 };
    var turboConfig = basis with { Turbocharging = new(shaft, compressor, turbine, wastegate,
        InitialIntakePressureRatio: 1.32, InitialExhaustPressureRatio: 1.23, InitialCollectorTemperatureK: 950) };
    long allocation = GC.GetTotalAllocatedBytes(true);
    var clock = Stopwatch.StartNew();
    var sweep = TwoStrokeSimulator.Sweep(turboConfig, trace: false);
    clock.Stop();
    var run = sweep.Runs.Single();
    Console.WriteLine($"2T-TURBO status={run.Status} detail={run.Failure} {run.Point?.Turbocharging}");
    Check(run.Status == TwoStrokeRunStatus.Periodic && run.Point?.Turbocharging is not null, "2T turbo: equilibrio del acoplamiento medio");
    var point = run.Point!;
    var turbo = point.Turbocharging!;
    using (var benchmarkProcess = Process.GetCurrentProcess())
        Console.WriteLine(FormattableString.Invariant($"BENCH,2T-turbo,{run.Rpm},{run.Status},{clock.Elapsed.TotalMilliseconds:F0},{benchmarkProcess.PeakWorkingSet64},{GC.GetTotalAllocatedBytes(true) - allocation},{turbo.Cycles},{turbo.AcceptedSteps},{turbo.RejectedSteps},{turbo.Evaluations},{turbo.ShaftResidualW:G9}"));
    Console.WriteLine(FormattableString.Invariant($"  freshDelivered={point.FreshDeliveredKg:G9} freshTrapped={point.FreshTrappedKg:G9} trapping={point.TrappingEfficiency:G6} scavenging={point.ScavengingEfficiency:G6} freshShortCircuitNet={point.NetFreshExhaustKg:G9} brakeW={point.ShaftPowerW:G9} peakK={point.PeakTemperatureK:G8} mass={point.Balance.MassKg:E3} energy={point.Balance.EnergyJ:E3} periodic={point.PeriodicError:G6}"));
    Check(turbo.CollectorPressurePa > basis.Tail.PressurePa && turbo.IntakePressurePa > basis.Intake.PressurePa &&
        Math.Abs(turbo.ShaftResidualW) < 2 && turbo.WastegateMassFlowKgPerS > 0 && point.ShaftPowerW > 0 &&
        Math.Abs(point.Balance.MassKg) < 1e-7 && Math.Abs(point.Balance.EnergyJ) < 1e-3, "2T turbo: operación y conservación");
    string path = Path.Combine(Path.GetTempPath(), $"Dino2-Turbo2T-{Guid.NewGuid():N}.d2s");
    try
    {
        TwoStrokeFiles.Save(path, new(turboConfig, null, sweep));
        var restored = TwoStrokeFiles.Load(path);
        Check(restored.Current.Turbocharging == turboConfig.Turbocharging &&
            restored.CurrentResult!.Runs.Single().Point!.Turbocharging == turbo, "2T turbo: persistencia");
    }
    finally { File.Delete(path); }
    var blower = new EngineSupercharging(new(GasLinkComponentKind.CompressorRoots)
    { DriveRatio = 2, DisplacementM3PerRev = 4.5e-5, EffectiveLeakageAreaM2 = 3e-6, MechanicalEfficiency = .95 });
    var combined = TwoStrokeSimulator.Sweep(turboConfig with { Supercharging = blower }, false).Runs.Single();
    Console.WriteLine($"2T-COMBINED status={combined.Status} detail={combined.Failure} {combined.Point?.Turbocharging}");
    Check(combined is { Status: TwoStrokeRunStatus.Periodic, Point.Turbocharging.MechanicalCompressorPowerW: > 0 },
        "2T turbo y compresor mecánico en serie: los dos caudales intermedios y el eje cierran");
    var combinedPoint = combined.Point!;
    Console.WriteLine(FormattableString.Invariant($"  freshDelivered={combinedPoint.FreshDeliveredKg:G9} freshTrapped={combinedPoint.FreshTrappedKg:G9} trapping={combinedPoint.TrappingEfficiency:G6} scavenging={combinedPoint.ScavengingEfficiency:G6} freshShortCircuitNet={combinedPoint.NetFreshExhaustKg:G9} brakeW={combinedPoint.ShaftPowerW:G9} peakK={combinedPoint.PeakTemperatureK:G8} mass={combinedPoint.Balance.MassKg:E3} energy={combinedPoint.Balance.EnergyJ:E3} periodic={combinedPoint.PeriodicError:G6}"));
    Check(Math.Abs(combinedPoint.Balance.MassKg) < 1e-7 && Math.Abs(combinedPoint.Balance.EnergyJ) < 1e-3,
        "2T combinado: conserva masa y energía del ciclo");

    var noBalance = TwoStrokeSimulator.Sweep(turboConfig with { Turbocharging = turboConfig.Turbocharging! with
        { Turbine = turbine with { TurbineEffectiveAreaM2 = .00005 }, Shaft = shaft with { InitialSpeedRpm = 48000 },
          InitialIntakePressureRatio = 1.25, InitialExhaustPressureRatio = 1.15, InitialCollectorTemperatureK = 700 } }, false).Runs.Single();
    Console.WriteLine($"2T-UNBALANCED status={noBalance.Status} detail={noBalance.Failure}");
    Check(noBalance is { Status: TwoStrokeRunStatus.NonConverged, Point: null }, "2T turbo: no se publica un punto sin equilibrio encontrado");

    var outsideMap = new TurbineMap(new("Sintético Dino2", "2T fuera de cobertura", "Fixture", "2026",
        TurbineMapDataKind.Synthetic, 101325, 288.15, TurbineMapOutletConvention.TotalPressure, "Sin datos medidos"),
        new[] { 200000.0, 220000.0 }.Select(n => new TurbineSpeedLine(n, [new(1.1, .005, .7), new(2, .009, .72)])).ToArray());
    var outside = TwoStrokeSimulator.Sweep(turboConfig with { Turbocharging = turboConfig.Turbocharging! with
        { Turbine = turbine with { TurbineMap = outsideMap } } }, false).Runs.Single();
    Console.WriteLine($"2T-OUTSIDE status={outside.Status} detail={outside.Failure}");
    Check(outside is { Status: TwoStrokeRunStatus.OutsideDomain, Point: null }, "2T turbo: mapa fuera de cobertura");
    return;
}
if (args is ["--2t-port-maps"])
{
    TwoStrokeMapPortsChecks();
    return;
}
if (args is ["--2t-galindo"])
{
    Galindo2011CombustionChecks();
    return;
}
if (args is ["--supercharging-2t"])
{
    var basis = TwoStrokeConfiguration.Example with { Speeds = new(6000, 6000, 1) };
    var atmospheric = TwoStrokeSimulator.Simulate(basis, 6000);
    Console.WriteLine(FormattableString.Invariant(
        $"2T-ATM rpm=6000 shaftW={atmospheric.ShaftPowerW:G9} trappedKg={atmospheric.FreshTrappedKg:G9} delivery={atmospheric.DeliveryRatio:G7} scavEff={atmospheric.ScavengingEfficiency:G7} trapEff={atmospheric.TrappingEfficiency:G7} massRes={atmospheric.Balance.MassKg:E3} energyRes={atmospheric.Balance.EnergyJ:E3}"));
    var rootsChain = new EngineSupercharging(
        new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
        { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = 6e-5, EffectiveLeakageAreaM2 = 2e-6, Provenance = "genérico de prueba" },
        new GasLinkComponent(GasLinkComponentKind.Intercooler)
        { IntercoolerKind = IntercoolerModelKind.Effectiveness, Effectiveness = .7, CoolantTemperatureK = 300, FaceAreaM2 = .01, PressureLossCoefficient = 2 });
    var boosted = TwoStrokeSimulator.Simulate(basis with { Supercharging = rootsChain }, 6000);
    var sum = boosted.Supercharging!;
    Console.WriteLine(FormattableString.Invariant(
        $"2T-ROOTS-IC outletPa={sum.OutletPressurePa:F0} outletK={sum.OutletTemperatureK:F2} mdotMean={sum.MeanMassFlowKgPerS:G9} shaftCompW={sum.ShaftPowerW:G9} heatW={sum.HeatExtractedW:G9} iters={sum.Iterations} coupled={sum.CouplingConverged} status={sum.DomainStatus} shaftW={boosted.ShaftPowerW:G9} trappedKg={boosted.FreshTrappedKg:G9} delivery={boosted.DeliveryRatio:G7} scavEff={boosted.ScavengingEfficiency:G7} trapEff={boosted.TrappingEfficiency:G7} massRes={boosted.Balance.MassKg:E3} energyRes={boosted.Balance.EnergyJ:E3}"));
    Check(sum.OutletPressurePa > 120000, "2T Roots: sobrepresión acoplada en media");
    Check(sum.ShaftPowerW > 0 && boosted.ShaftPowerW > atmospheric.ShaftPowerW, "2T Roots: neto supera al atmosférico tras restar el compresor una vez");
    Check(boosted.FreshTrappedKg > atmospheric.FreshTrappedKg * 1.05, "2T Roots: masa fresca atrapada mayor (sin equiparar suministrada con atrapada)");
    Check(Math.Abs(boosted.Balance.MassKg) < 1e-7 && Math.Abs(boosted.Balance.EnergyJ) < 1e-3, "2T Roots: balances internos conservativos");
    var centrifugalChain = new EngineSupercharging(
        new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
        { DriveRatio = 20, MechanicalEfficiency = .97, Map = SyntheticCompressorMap.Generate(140000, .03, 1.9, .72), MaximumShaftSpeedRpm = 150000, Provenance = "mapa sintético de prueba" });
    var centBoosted = TwoStrokeSimulator.Simulate(basis with { Supercharging = centrifugalChain }, 6000);
    var centSum = centBoosted.Supercharging!;
    Console.WriteLine(FormattableString.Invariant(
        $"2T-CENT outletPa={centSum.OutletPressurePa:F0} outletK={centSum.OutletTemperatureK:F2} mdotMean={centSum.MeanMassFlowKgPerS:G9} shaftCompW={centSum.ShaftPowerW:G9} coupled={centSum.CouplingConverged} status={centSum.DomainStatus} shaftW={centBoosted.ShaftPowerW:G9} trappedKg={centBoosted.FreshTrappedKg:G9}"));
    Check(centSum.OutletPressurePa > 115000 && centBoosted.ShaftPowerW > 0, "2T centrífugo: punto de mapa acoplado en media");
    // Multicylinder 2T with common intake, one compressor (mean-coupled, booked once).
    var multiBasis = MultiTwoStrokeConfiguration.Example(2);
    var multiCylinder = multiBasis.Cylinder with { Speeds = new(5000, 5000, 1) };
    var multiAtmospheric = TwoStrokeSimulator.Sweep(multiBasis with { Cylinder = multiCylinder }, trace: false).Runs.Single();
    Check(multiAtmospheric.Status == TwoStrokeRunStatus.Periodic && multiAtmospheric.Point is not null,
        $"2T multi atmosférico: {multiAtmospheric.Failure}");
    var multiChain = new EngineSupercharging(
        new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
        { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = 2.2e-4, EffectiveLeakageAreaM2 = 3e-6, Provenance = "genérico de prueba" });
    var multiBoosted = TwoStrokeSimulator.Sweep(
        multiBasis with { Cylinder = multiCylinder with { Supercharging = multiChain } }, trace: false).Runs.Single();
    Check(multiBoosted.Status == TwoStrokeRunStatus.Periodic && multiBoosted.Point is not null,
        $"2T multi Roots: {multiBoosted.Failure}");
    var multiSum = multiBoosted.Point!.Supercharging!;
    Console.WriteLine(FormattableString.Invariant(
        $"2T-MULTI-ROOTS outletPa={multiSum.OutletPressurePa:F0} mdotMean={multiSum.MeanMassFlowKgPerS:G9} shaftCompW={multiSum.ShaftPowerW:G9} coupled={multiSum.CouplingConverged} shaftW={multiBoosted.Point.ShaftPowerW:G9} atmShaftW={multiAtmospheric.Point!.ShaftPowerW:G9} ifaceSpecies={multiBoosted.Point.MaximumInterfaceSpeciesKg:E3} ifaceEnergy={multiBoosted.Point.MaximumInterfaceEnergyJ:E3}"));
    Check(multiSum.OutletPressurePa > 115000 && multiBoosted.Point.ShaftPowerW > multiAtmospheric.Point!.ShaftPowerW,
        "2T multi: compresor común acoplado y neto mayor que el atmosférico");
    Console.WriteLine("PASS 2T sobrealimentado: monocilíndrico Roots+IC, centrífugo por mapa y multicilíndrico común.");
    return;
}
if (args is ["--final-stage-02-contracts", var root, var templatePath])
{
    FinalStage02Checks.Run(root, templatePath);
    return;
}
if (args is ["--blair-multicylinder-shared"])
{
    var cylinder = TwoStrokeConfiguration.RecoveryExample with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        Speeds = new(4000, 4000, 1000),
        Numerics = TwoStrokeConfiguration.RecoveryExample.Numerics with
        { MaximumStepDeg = .3, Courant = .25 },
        IndependentTransfers = new TransferDuctSet([
            new(new DuctGeometry(.15, .08, .08, 10), .5) { Jet = new TransferJetGeometry("shared-A", 0, 0, 0) },
            new(new DuctGeometry(.19, .07, .07, 12), .5) { Jet = new TransferJetGeometry("shared-B", 180, 0, 0) }])
    };
    var sharedExample = MultiTwoStrokeConfiguration.Example(2);
    var shared = sharedExample with { Cylinder = cylinder, Phases = new FiringPhases(120) };
    var sharedRun = TwoStrokeSimulator.Sweep(shared, trace: true).Runs.Single();
    Check(sharedRun.Status == TwoStrokeRunStatus.Periodic && sharedRun.Point is not null,
        $"shared Blair multicylinder periodicity: {sharedRun.Failure}");
    Near(sharedRun.Point!.Balance.EnergyJ, 0, 1e-7, "shared Blair system energy closure");
    foreach (var member in sharedRun.Point.Cylinders)
    {
        Near(member.Point.Balance.EnergyJ, 0, 1e-7, $"shared Blair cylinder {member.Number} energy closure");
        Near(member.Point.FreshAccountingResidualKg, 0, 1e-9, $"shared Blair cylinder {member.Number} tracer closure");
        Check(member.Point.Trace.Any(sample => sample.BlairScavengeRatio > 0),
            $"shared Blair cylinder {member.Number} independent SR progression");
    }
    var sharedCycle = sharedRun.Point.Cycle;
    Check(sharedCycle.Any(sample => sample.IntakeJunctionPa is not null && sample.ExhaustJunctionPa is not null) &&
        sharedCycle.Select(sample => sample.IntakeJunctionPa).Distinct().Count() > 1 &&
        sharedCycle.Select(sample => sample.ExhaustJunctionPa).Distinct().Count() > 1,
        "different firing phases interact through common intake and exhaust states");
    Console.WriteLine("BLAIR_MULTICYLINDER_SHARED=PASS");
    return;
}
if (args.Length is 1 or 2 && args[0] == "--blair-2t-grid-convergence")
{
    var baseCylinder = TwoStrokeConfiguration.RecoveryExample with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        Speeds = new(4000, 4000, 1000),
        IndependentTransfers = new TransferDuctSet([
            new(new DuctGeometry(.15, .08, .08, 12), .6) { Jet = new TransferJetGeometry("A", 0, 0, 0) },
            new(new DuctGeometry(.19, .07, .07, 12), .4) { Jet = new TransferJetGeometry("B", 180, 0, 0) }])
    };
    Console.WriteLine("kind,level,cells_per_runner,max_step_deg,courant,shaft_w,trapped_fresh_kg,peak_pressure_pa,max_sr,max_zone_kg,scavenging_efficiency,trapping_efficiency,flow_A_max,flow_B_max");
    var cases = new[]
    {
        ("space_time", 1), ("space_time", 2), ("space_time", 4),
        ("space", 1), ("space", 2), ("space", 4),
        ("temporal", 1), ("temporal", 2), ("temporal", 4)
    };
    if (args.Length == 2 && args[1] == "--spatial-only")
        cases = cases.Where(item => item.Item1 == "space").ToArray();
    foreach (var (kind, scale) in cases)
    {
        var refined = TwoStrokeStudy.Refine(baseCylinder, scale);
        var numerics = kind switch
        {
            "space_time" => refined.Numerics,
            "space" => refined.Numerics with
            {
                MaximumStepDeg = baseCylinder.Numerics.MaximumStepDeg,
                Courant = baseCylinder.Numerics.Courant
            },
            _ => baseCylinder.Numerics with
            {
                MaximumStepDeg = baseCylinder.Numerics.MaximumStepDeg / scale,
                Courant = baseCylinder.Numerics.Courant / scale,
                PeriodicTolerance = baseCylinder.Numerics.PeriodicTolerance
            }
        };
        numerics = numerics with { PeriodicTolerance = baseCylinder.Numerics.PeriodicTolerance };
        var configuration = kind == "temporal"
            ? baseCylinder with { Numerics = numerics }
            : refined with { Numerics = numerics };
        var run = TwoStrokeSimulator.Sweep(configuration, trace: true).Runs.Single();
        if (run.Status != TwoStrokeRunStatus.Periodic || run.Point is null)
        {
            Console.WriteLine($"{kind},{scale},FAIL,{run.Failure}");
            continue;
        }
        var point = run.Point;
        double maxSr = point.Trace.Max(sample => sample.BlairScavengeRatio ?? 0);
        double maxZone = point.Trace.Max(sample => sample.BlairDisplacementMassKg ?? 0);
        var jets = point.Trace.SelectMany(sample => sample.TransferJets ?? []).ToArray();
        double flowA = jets.Where(sample => sample.Geometry.Id == "A").Select(sample => Math.Abs(sample.MassKgPerS)).DefaultIfEmpty(0).Max();
        double flowB = jets.Where(sample => sample.Geometry.Id == "B").Select(sample => Math.Abs(sample.MassKgPerS)).DefaultIfEmpty(0).Max();
        int cells = configuration.IndependentTransfers!.Paths[0].Geometry.Cells;
        Console.WriteLine(FormattableString.Invariant($"{kind},{scale},{cells},{configuration.Numerics.MaximumStepDeg:R},{configuration.Numerics.Courant:R},{point.ShaftPowerW:R},{point.FreshTrappedKg:R},{point.PeakPressurePa:R},{maxSr:R},{maxZone:R},{point.ScavengingEfficiency:R},{point.TrappingEfficiency:R},{flowA:R},{flowB:R}"));
    }
    return;
}
if (args.Length is 5 or 6 && args[0] == "--final-stage-01-case")
{
    string caseKind = args[1], cellText = args[2], courantText = args[3], outputDirectory = args[4];
    bool numericalAudit = args.Length != 6 || args[5] != "no-audit";
    int transferCells = int.Parse(cellText, CultureInfo.InvariantCulture);
    double courant = double.Parse(courantText, CultureInfo.InvariantCulture);
    int scale = transferCells / 12;
    if (transferCells is not (12 or 24 or 48 or 96) || !double.IsFinite(courant) || courant is < .05 or > .5)
        throw new ArgumentOutOfRangeException(nameof(args), "Celdas 12/24/48/96 y Courant 0,05–0,5 requeridos.");
    var baseCylinder = TwoStrokeConfiguration.RecoveryExample with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        Speeds = new(4000, 4000, 1000),
        IndependentTransfers = new TransferDuctSet([
            new(new DuctGeometry(.15, .08, .08, 12), .6) { Jet = new TransferJetGeometry("A", 0, 0, 0) },
            new(new DuctGeometry(.19, .07, .07, 12), .4) { Jet = new TransferJetGeometry("B", 180, 0, 0) }])
    };
    TwoStrokeConfiguration RefinedAllDucts() => baseCylinder with
    {
        IntakeDuct = baseCylinder.IntakeDuct with { Cells = baseCylinder.IntakeDuct.Cells * scale },
        Expansion = baseCylinder.Expansion with { Cells = Math.Min(baseCylinder.Expansion.Cells * scale, 256) },
        IndependentTransfers = new TransferDuctSet(baseCylinder.IndependentTransfers!.Paths.Select(path =>
            path with { Geometry = path.Geometry with { Cells = transferCells } }).ToArray()),
        Numerics = baseCylinder.Numerics with { Courant = courant,
            MaximumStepDeg = baseCylinder.Numerics.MaximumStepDeg,
            PeriodicTolerance = baseCylinder.Numerics.PeriodicTolerance }
    };
    TwoStrokeConfiguration configuration = caseKind switch
    {
        "all-cfl" => RefinedAllDucts(),
        "common-dt" => RefinedAllDucts(),
        "transfer-only" => baseCylinder with
        { IndependentTransfers = new TransferDuctSet(baseCylinder.IndependentTransfers!.Paths.Select(path =>
            path with { Geometry = path.Geometry with { Cells = transferCells } }).ToArray()),
          Numerics = baseCylinder.Numerics with { Courant = courant } },
        "main-only" => baseCylinder with
        {
            IntakeDuct = baseCylinder.IntakeDuct with { Cells = baseCylinder.IntakeDuct.Cells * scale },
            Expansion = baseCylinder.Expansion with { Cells = Math.Min(baseCylinder.Expansion.Cells * scale, 256) },
            Numerics = baseCylinder.Numerics with { Courant = courant }
        },
        "time-only" when transferCells == 12 => baseCylinder with
        { Numerics = baseCylinder.Numerics with { Courant = courant } },
        _ => throw new ArgumentException($"Variante de banco desconocida: {caseKind}.", nameof(caseKind))
    };
    string folder = Path.GetFullPath(outputDirectory);
    Directory.CreateDirectory(folder);
    string name = $"{caseKind}-{transferCells}-cfl-{courant.ToString("0.###", CultureInfo.InvariantCulture)}";
    TwoStrokeFiles.Save(Path.Combine(folder, name + ".json"), new TwoStrokeProject(configuration, null));
    var process = Process.GetCurrentProcess();
    var wall = Stopwatch.StartNew();
    TimeSpan cpuStart = process.TotalProcessorTime;
    var run = TwoStrokeSimulator.Sweep(configuration, trace: true, observeDuctPressure: true,
        observeNumericalAudit: numericalAudit).Runs.Single();
    wall.Stop();
    process.Refresh();
    if (run.Status != TwoStrokeRunStatus.Periodic || run.Point is null)
        throw new Exception($"{caseKind}/{transferCells}/CFL={courant}: {run.Status}: {run.Failure}");
    var point = run.Point;
    var pressurePath = Path.Combine(folder, name + "-presion-conductos.csv");
    using (var writer = new StreamWriter(pressurePath, false, System.Text.Encoding.UTF8))
    {
        writer.WriteLine("angle_deg,duct,cell,x_m,pressure_pa");
        foreach (var frame in point.DuctPressure ?? [])
        {
            void Write(string duct, double step, IReadOnlyList<float> pressure, bool reversed = false)
            {
                for (int i = 0; i < pressure.Count; i++)
                {
                    double x = (reversed ? pressure.Count - i - .5 : i + .5) * step;
                    writer.WriteLine(FormattableString.Invariant($"{frame.AngleDeg:R},{duct},{i + 1},{x:R},{pressure[i]:R}"));
                }
            }
            Write("intake", frame.IntakeStepM, frame.IntakePa);
            Write("exhaust", frame.ExhaustStepM, frame.ExhaustPa, reversed: true);
            foreach (var transfer in frame.Transfers ?? [])
                Write(configuration.IndependentTransfers!.Paths[transfer.Branch - 1].Jet!.Id,
                    transfer.StepM, transfer.PressurePa);
        }
    }
    var tracePath = Path.Combine(folder, name + "-traza-cilindro.csv");
    using (var writer = new StreamWriter(tracePath, false, System.Text.Encoding.UTF8))
    {
        writer.WriteLine("angle_deg,cylinder_pressure_pa,crankcase_pressure_pa,transfer_A_kg_s,transfer_B_kg_s,sr,displacement_zone_kg");
        foreach (var sample in point.Trace)
        {
            var jets = sample.TransferJets ?? [];
            double flowA = jets.Where(jet => jet.Geometry.Id == "A").Sum(jet => jet.MassKgPerS);
            double flowB = jets.Where(jet => jet.Geometry.Id == "B").Sum(jet => jet.MassKgPerS);
            writer.WriteLine(FormattableString.Invariant($"{sample.AngleDeg:R},{sample.CylinderPressurePa:R},{sample.CrankcasePressurePa:R},{flowA:R},{flowB:R},{sample.BlairScavengeRatio ?? 0:R},{sample.BlairDisplacementMassKg ?? 0:R}"));
        }
    }
    var lengths = new
    {
        intakeCellM = configuration.IntakeDuct.LengthM / configuration.IntakeDuct.Cells,
        exhaustCellM = configuration.Expansion.LengthM / configuration.Expansion.Cells,
        transferCellM = configuration.IndependentTransfers!.Paths.Select(path =>
            new { id = path.Jet!.Id, path.Geometry.LengthM, effectiveCellM = path.Geometry.LengthM / path.Geometry.Cells }).ToArray()
    };
    var result = new
    {
        variant = caseKind, cells = new { intake = configuration.IntakeDuct.Cells, exhaust = configuration.Expansion.Cells,
            transfers = configuration.IndependentTransfers!.Paths.Select(path => new { id = path.Jet!.Id, path.Geometry.Cells }).ToArray() },
        cellLengthsM = lengths, configuration.Numerics.MaximumStepDeg, configuration.Numerics.Courant,
        configuration.Numerics.PeriodicTolerance, configuration.Numerics.MaximumCycles, configuration.Numerics.Scheme,
        rpm = point.Rpm, point.Cycles, acceptedStepsLastCycle = point.Steps,
        point.TotalAcceptedSteps, point.TotalRejectedSteps, point.PeriodicError,
        point.IndicatedPowerW, point.ShaftPowerW, point.ShaftTorqueNm, point.CylinderWorkJ,
        point.PeakPressurePa, peakPressureAngleDeg = point.Trace.MaxBy(sample => sample.CylinderPressurePa).AngleDeg,
        point.FreshTrappedKg, point.TrappingEfficiency, point.ScavengingEfficiency,
        point.ChargeIndicators?.TransferSrInstantaneous,
        point.NumericalAudit, durationS = wall.Elapsed.TotalSeconds,
        cpuSeconds = (process.TotalProcessorTime - cpuStart).TotalSeconds,
        peakWorkingSetBytes = process.PeakWorkingSet64,
        configurationPath = Path.Combine(folder, name + ".json"), pressurePath, tracePath
    };
    Console.WriteLine(JsonSerializer.Serialize(result));
    return;
}
if (args is ["--blair-multicylinder-restart"])
{
    var baseCylinder = TwoStrokeConfiguration.RecoveryExample with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        Speeds = new(4000, 4000, 1000),
        IndependentTransfers = new TransferDuctSet([new(new DuctGeometry(.15, .08, .08, 10), 1)
            { Jet = new TransferJetGeometry("restart-runner", 0, 0, 0) }])
    };
    var restartProfiles = new[]
    {
        new TwoStrokeBlairProfile("restart-cyl-1", new("restart persistence bank", ScavengingEvidence.Estimated, .05), 2,
            Incremental: Blair1990Scavenging.Scre),
        new TwoStrokeBlairProfile("restart-cyl-2", new("restart persistence bank", ScavengingEvidence.Estimated, .05), 2,
            Incremental: Blair1990Scavenging.Scre with { ScavengeRatioAtZeroDisplacement = .75 })
    };
    var configuration = new MultiTwoStrokeConfiguration(baseCylinder, FiringPhases.Even(2, 360))
        { BlairProfilesByCylinder = restartProfiles };
    var budgetLimited = configuration with
    { Cylinder = baseCylinder with { Numerics = baseCylinder.Numerics with { MaximumStepAttempts = 1 } } };
    var interrupted = TwoStrokeSimulator.Sweep(budgetLimited, trace: false).Runs.Single();
    Check(interrupted.Status == TwoStrokeRunStatus.WorkBudgetExceeded && interrupted.RestartState is not null,
        "multi-cylinder Blair work budget produces a persisted section checkpoint");
    string checkpointPath = Path.Combine(Path.GetTempPath(), $"dino2-multi-blair-restart-{Guid.NewGuid():N}.json");
    string restartProjectPath = checkpointPath + ".project.json";
    try
    {
        TwoStrokeFiles.SaveMulti(restartProjectPath, new MultiTwoStrokeProject(configuration));
        var restoredProject = TwoStrokeFiles.LoadMulti(restartProjectPath).Current;
        Check(restoredProject.BlairProfilesByCylinder?.Select(profile => profile.Id)
                .SequenceEqual(restartProfiles.Select(profile => profile.Id)) == true,
            "per-cylinder Blair profiles survive multicylinder project round trip");
        TwoStrokeFiles.SaveMultiRestart(checkpointPath, interrupted.RestartState!);
        var persisted = TwoStrokeFiles.LoadMultiRestart(checkpointPath);
        Check(persisted.IsCompatible(configuration, 4000), "multi-cylinder Blair checkpoint round trip and fingerprint");
        var multiResumed = TwoStrokeSimulator.Resume(configuration, persisted, trace: true);
        var continuous = TwoStrokeSimulator.Sweep(configuration, trace: true).Runs.Single();
        Check(multiResumed.Status == TwoStrokeRunStatus.Periodic && continuous.Status == TwoStrokeRunStatus.Periodic,
            $"multi-cylinder Blair resumed/continuous periodicity: {multiResumed.Failure} / {continuous.Failure}");
        Near(multiResumed.Point!.ShaftPowerW, continuous.Point!.ShaftPowerW, 1e-10,
            "continuous and persisted-restart multicylinder Blair power");
        Near(multiResumed.Point.Balance.EnergyJ, continuous.Point.Balance.EnergyJ, 1e-10,
            "continuous and persisted-restart multicylinder Blair energy");
        for (int i = 0; i < multiResumed.Point.Cylinders.Count; i++)
        {
            Near(multiResumed.Point.Cylinders[i].Point.FreshTrappedKg,
                continuous.Point.Cylinders[i].Point.FreshTrappedKg, 1e-13,
                $"continuous and persisted-restart cylinder {i + 1} trapped fresh");
            Near(multiResumed.Point.Cylinders[i].Point.Balance.EnergyJ,
                continuous.Point.Cylinders[i].Point.Balance.EnergyJ, 1e-10,
                $"continuous and persisted-restart cylinder {i + 1} energy");
        }
        Console.WriteLine("BLAIR_MULTICYLINDER_RESTART=PASS");
    }
    finally
    {
        if (File.Exists(checkpointPath)) File.Delete(checkpointPath);
        if (File.Exists(restartProjectPath)) File.Delete(restartProjectPath);
    }
    return;
}
if (args is ["--blair-heterogeneous-packet-bank"])
{
    int speciesCount = SpeciesThermodynamics.ExtendedCount;
    int energyIndex = speciesCount, tagIndex = speciesCount + 1;
    TransferCylinderFacePacket Packet(string id, double mass, double freshFraction, double[] composition, double temperature)
    {
        var flux = new double[speciesCount + 2];
        for (int i = 0; i < Math.Min(speciesCount, composition.Length); i++) flux[i] = mass * composition[i];
        flux[energyIndex] = SpeciesThermodynamics.Enthalpy(flux.AsSpan(0, speciesCount), temperature);
        flux[tagIndex] = mass * freshFraction;
        return new(id, flux, mass, flux[tagIndex], flux[energyIndex], 115000, temperature, .001, null);
    }
    var packets = new[]
    {
        Packet("runner-fresh", .012, .8, SpeciesThermodynamics.FreshMixture(12.9), 330),
        Packet("runner-hot", .006, .1, SpeciesThermodynamics.ExhaustMixture(15), 720),
        Packet("runner-reverse", -.002, .2, SpeciesThermodynamics.ExhaustMixture(18), 510)
    };
    var route = BlairTransferFaceRouting.Route(packets, speciesCount, energyIndex, tagIndex, .7, .3);
    var permuted = BlairTransferFaceRouting.Route(packets.Reverse().ToArray(), speciesCount, energyIndex, tagIndex, .7, .3);
    double incomingMass = packets.Where(packet => packet.MassFlowKgPerS > 0).Sum(packet => packet.MassFlowKgPerS);
    double incomingTag = packets.Where(packet => packet.MassFlowKgPerS > 0).Sum(packet => packet.FreshTracerKgPerS);
    double incomingEnergy = packets.Where(packet => packet.MassFlowKgPerS > 0).Sum(packet => packet.TotalEnthalpyW);
    Near(route.BypassMassKgPerS + route.DisplacementMassKgPerS + route.MixingMassKgPerS,
        incomingMass, 1e-15, "heterogeneous runner mass partition");
    Near(route.BypassFreshKgPerS + route.DisplacementFreshKgPerS + route.MixingFreshKgPerS,
        incomingTag, 1e-15, "heterogeneous runner tracer partition");
    Near(route.BypassEnthalpyW + route.DisplacementEnthalpyW + route.MixingEnthalpyW,
        incomingEnergy, 1e-9, "heterogeneous runner enthalpy partition");
    for (int i = 0; i < speciesCount; i++)
    {
        double incomingSpecies = packets.Where(packet => packet.MassFlowKgPerS > 0)
            .Sum(packet => packet.Flux.Span[i]);
        Near(route.BypassSpeciesKgPerS[i] + route.DisplacementSpeciesKgPerS[i] +
            route.MixingSpeciesKgPerS[i], incomingSpecies, 1e-15, $"heterogeneous runner species {i}");
        Near(route.ReverseSpeciesKgPerS[i], packets[^1].Flux.Span[i], 1e-15,
            $"reverse runner retains its own zonal donor species {i}");
        Near(route.BypassSpeciesKgPerS[i], permuted.BypassSpeciesKgPerS[i], 0,
            $"heterogeneous packet order invariance species {i}");
    }
    Near(route.ReverseMassKgPerS, -.002, 1e-15, "simultaneous reverse runner mass");
    Near(route.ReverseFreshKgPerS, packets[^1].FreshTracerKgPerS, 1e-15, "reverse runner fresh marker donor");
    Near(route.DisplacementEnthalpyW, permuted.DisplacementEnthalpyW, 0, "permuted displacement enthalpy");
    Near(route.MixingFreshKgPerS, permuted.MixingFreshKgPerS, 0, "permuted mixing tracer");
    Near(route.ReverseEnthalpyW, permuted.ReverseEnthalpyW, 0, "permuted reverse donor enthalpy");
    Check(route.BypassSpeciesKgPerS.Any(value => value > 0) && route.BypassSpeciesKgPerS.Sum() > 0 &&
        route.BypassFreshSpeciesKgPerS.Sum() > 0 &&
        route.BypassSpeciesKgPerS.SequenceEqual(permuted.BypassSpeciesKgPerS) &&
        route.BypassFreshSpeciesKgPerS.SequenceEqual(permuted.BypassFreshSpeciesKgPerS) &&
        route.DisplacementSpeciesKgPerS.SequenceEqual(permuted.DisplacementSpeciesKgPerS) &&
        route.MixingSpeciesKgPerS.SequenceEqual(permuted.MixingSpeciesKgPerS) &&
        route.ReverseSpeciesKgPerS.SequenceEqual(permuted.ReverseSpeciesKgPerS),
        "short circuit mixes hot and fresh donors while preserving their tracer packages");
    Console.WriteLine("BLAIR_HETEROGENEOUS_PACKET_BANK=PASS");
    return;
}
if (args is ["--blair-x30-synthetic-sensitivity"])
{
    Console.WriteLine("engine,rpm,case,length_m,status,shaft_power_w,fresh_trapped_kg,peak_pressure_pa,tracer_residual_kg,max_sr,max_abs_face_flow_kg_s");
    var configurationDirectory = Path.GetFullPath("evidence/real-engines/configurations");
    foreach (string engine in new[] { "Senior", "Junior" })
    {
        var source = TwoStrokeFiles.Load(Path.Combine(configurationDirectory,
            $"X30-{engine}-trazado-fig9-sweep.json")).Current;
        foreach (int rpm in new[] { 8500, 11500, 13500 })
        {
            var aggregate = source with
            {
                Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
                Speeds = new(rpm, rpm, 1000)
            };
            var reference = TwoStrokeSimulator.Sweep(aggregate, trace: true).Runs.Single();
            Console.WriteLine($"{engine},{rpm},aggregate,,{reference.Status},{reference.Point?.ShaftPowerW:R},{reference.Point?.FreshTrappedKg:R},{reference.Point?.PeakPressurePa:R},{reference.Point?.FreshAccountingResidualKg:R},,");
            foreach (double lengthM in new[] { .08, .12, .20 })
            {
                var geometry = new DuctGeometry(lengthM, .03, .03, 12);
                var paths = Enumerable.Range(0, 3).Select(index => new TransferDuctPath(geometry, 1d / 3)
                {
                    Jet = new TransferJetGeometry($"X30-{index + 1}", index * 120, 0, 0)
                }).ToArray();
                var independent = aggregate with { IndependentTransfers = new TransferDuctSet(paths) };
                var run = TwoStrokeSimulator.Sweep(independent, trace: true).Runs.Single();
                var point = run.Point;
                double maxSr = point?.Trace.Max(sample => sample.BlairScavengeRatio ?? 0) ?? double.NaN;
                double maxJetFlow = point?.Trace.SelectMany(sample => sample.TransferJets ?? [])
                    .Select(sample => Math.Abs(sample.MassKgPerS)).DefaultIfEmpty(double.NaN).Max() ?? double.NaN;
                Console.WriteLine($"{engine},{rpm},synthetic,{lengthM:R},{run.Status},{point?.ShaftPowerW:R},{point?.FreshTrappedKg:R},{point?.PeakPressurePa:R},{point?.FreshAccountingResidualKg:R},{maxSr:R},{maxJetFlow:R}");
            }
        }
    }
    return;
}
if (args is ["--blair-multicylinder-bank"] or ["--blair-multicylinder-special"])
{
    bool runSizeBank = args[0] == "--blair-multicylinder-bank";
    var basis = TwoStrokeConfiguration.RecoveryExample with
    { Blair1990Scavenging = Blair1990ScavengingProfile.Scre, Speeds = new(4000, 4000, 1000) };
    for (int count = 2; runSizeBank && count <= 4; count++)
    {
        var multiConfiguration = new MultiTwoStrokeConfiguration(basis, FiringPhases.Even(count, 360));
        var network = TwoStrokeSimulator.Sweep(multiConfiguration, trace: true).Runs.Single();
        Check(network.Status == TwoStrokeRunStatus.Periodic && network.Point is not null,
            $"Blair {count}-cylinder network periodicity: {network.Failure}");
        Near(network.Point!.Balance.EnergyJ, 0, 1e-7, $"Blair {count}-cylinder system energy closure");
        foreach (var cylinder in network.Point.Cylinders)
        {
            Near(cylinder.Point.Balance.EnergyJ, 0, 1e-7, $"Blair cylinder {cylinder.Number} energy closure");
            Near(cylinder.Point.FreshAccountingResidualKg, 0, 1e-9, $"Blair cylinder {cylinder.Number} tracer closure");
            Check(cylinder.Point.Trace.Any(s => s.BlairScavengeRatio > 0), $"Blair cylinder {cylinder.Number} retains individual SR state");
        }
        Console.WriteLine($"BLAIR_MULTICYLINDER_{count}=PASS");
    }
    var standalone = TwoStrokeSimulator.Simulate(basis, 4000, trace: true);
    var isolatedNetwork = TwoStrokeSimulator.Sweep(
        new MultiTwoStrokeConfiguration(basis, FiringPhases.Even(2, 360)), trace: true).Runs.Single().Point!;
    foreach (var cylinder in isolatedNetwork.Cylinders)
    {
        Near(cylinder.Point.ShaftPowerW, standalone.ShaftPowerW, 1, $"isolated member {cylinder.Number} equals standalone shaft power");
        Near(cylinder.Point.FreshTrappedKg, standalone.FreshTrappedKg, 2e-8, $"isolated member {cylinder.Number} equals standalone trapped fresh");
    }
    var profiles = new[]
    {
        new TwoStrokeBlairProfile("cyl-1", new("multicylinder bank", ScavengingEvidence.Estimated, .05), 2,
            Incremental: Blair1990Scavenging.Scre),
        new TwoStrokeBlairProfile("cyl-2", new("multicylinder bank", ScavengingEvidence.Estimated, .05), 2,
            Incremental: Blair1990Scavenging.Scre with { ScavengeRatioAtZeroDisplacement = .75 })
    };
    var personalized = new MultiTwoStrokeConfiguration(basis, FiringPhases.Even(2, 360))
        { BlairProfilesByCylinder = profiles };
    var personalizedRun = TwoStrokeSimulator.Sweep(personalized, trace: true).Runs.Single();
    Check(personalizedRun.Status == TwoStrokeRunStatus.Periodic && personalizedRun.Point is not null,
        $"personalized Blair profiles periodicity: {personalizedRun.Failure}");
    var profileOutputs = personalizedRun.Point!.Cylinders.Select(cylinder => cylinder.Point.FreshTrappedKg).ToArray();
    Check(Math.Abs(profileOutputs[0] - profileOutputs[1]) > 1e-12,
        "each multicylinder member retains its own custom scavenging profile");
    Console.WriteLine("BLAIR_MULTICYLINDER_ISOLATION=PASS");
    Console.WriteLine("BLAIR_MULTICYLINDER_PERSONALIZED_PROFILES=PASS");
    return;
}
if (args is ["--blair-independent-single"])
{
    var configuration = TwoStrokeConfiguration.RecoveryExample with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        IndependentTransfers = new TransferDuctSet([new(new DuctGeometry(.15, .08, .08, 10), 1)
            { Jet = new TransferJetGeometry("T1", 0, 0, 0) }])
    };
    var point = TwoStrokeSimulator.Simulate(configuration, 4000, trace: true);
    Near(point.Balance.EnergyJ, 0, 1e-7, "single independent transfer Blair energy closure");
    Near(point.FreshAccountingResidualKg, 0, 1e-13, "single independent transfer Blair tracer closure");
    Check(point.Trace.Any(s => s.BlairDisplacementMassKg > 0) && point.Trace.Any(s => s.TransferJets is not null),
        "single independent transfer carries its accepted face packet through zonal scavenging");
    Console.WriteLine("BLAIR_INDEPENDENT_SINGLE=PASS");
    return;
}
if (args is ["--blair-independent-multi-order"])
{
    var basis = TwoStrokeConfiguration.RecoveryExample;
    TransferDuctPath Path(string id, double azimuth) => new(new DuctGeometry(.15, .08, .08, 10), .5)
    { Jet = new TransferJetGeometry(id, azimuth, 0, 0) };
    var paths = new[] { Path("A", 0), Path("B", 180) };
    TwoStrokeConfiguration Configuration(IEnumerable<TransferDuctPath> order) => basis with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        IndependentTransfers = new TransferDuctSet(order.ToArray())
    };
    var forward = TwoStrokeSimulator.Simulate(Configuration(paths), 4000, trace: true);
    var reversed = TwoStrokeSimulator.Simulate(Configuration(paths.Reverse()), 4000, trace: true);
    foreach (var point in new[] { forward, reversed })
    {
        Near(point.Balance.EnergyJ, 0, 1e-7, "multiple independent transfers energy closure");
        Near(point.FreshAccountingResidualKg, 0, 1e-13, "multiple independent transfers tracer closure");
    }
    Near(forward.ShaftPowerW, reversed.ShaftPowerW, 1e-12, "permuted runner shaft power");
    Near(forward.FreshTrappedKg, reversed.FreshTrappedKg, 1e-14, "permuted runner trapped fresh mass");
    var jetRows = forward.Trace.Select(s => s.TransferJets).Where(jets => jets is { Count: 2 }).ToArray();
    Check(jetRows.Length > 0 && jetRows.All(jets => jets!.Select(j => j.Geometry.Id).SequenceEqual(["A", "B"]) &&
        jets!.All(j => double.IsFinite(j.MassKgPerS + j.FreshKgPerS + j.EnthalpyW) && j.CylinderPressurePa > 0 &&
            j.SpeciesKgPerS is { Count: > 0 } species && Math.Abs(species.Sum() - j.MassKgPerS) < 1e-14)),
        "each signed species/tracer/enthalpy package retains its stable TransferJet identity at the cylinder face");
    Check(forward.Trace.Select(s => s.CylinderPressurePa).SequenceEqual(reversed.Trace.Select(s => s.CylinderPressurePa)),
        "stable TransferJet identifiers make crank-angle pressure exactly independent of runner enumeration");
    Console.WriteLine("BLAIR_INDEPENDENT_MULTI_ORDER=PASS");
    return;
}
if (args is ["--2t-predictive-contracts"])
{
    var law = new TwoStrokeWiebe(5.25);
    var combustion = TwoStrokeConfiguration.Example.Combustion with { BurnFraction = .85, WiebeExponent = 1.25, Wiebe = law };
    foreach (double z in new[] { 0, .1, .5, .9, 1 })
        Near(combustion.EffectiveBurnFraction * law.Shape(z, 1.25),
            .85 * (1 - Math.Exp(-5.25 * Math.Pow(z, 2.25))), 1e-15, "original Blair Wiebe amplitude");
    foreach (var (fraction, expected) in new[] { (.1, .176), (.5, .405), (.9, .687) })
    {
        double phase = law.Phase(fraction, 1.25);
        Near(phase, expected, .001, "Blair CA fraction from combustion bank");
        Near(law.Shape(phase, 1.25), fraction, 1e-15, "Wiebe inverse for attained heat");
    }
    Near((combustion with { Wiebe = law with { Normalize = true } }).EffectiveBurnFraction, .85, 0,
        "explicit normalization preserves target burn");

    var charge = new TwoStrokeChargeIndicators(.2, .21, .20, .20, 1.2, 900, .15, .22, .02, .10, .05);
    Near(charge.TeGrossTransfer!.Value, .15 / .22, 1e-14, "gross TE");
    Near(charge.TeNetSupply!.Value, .15 / .25, 1e-14, "net TE with reverse flows");
    Near(charge.TeIncludingExhaustReturn!.Value, .15 / .27, 1e-14, "historic TE");
    Near(charge.TeMetered!.Value, .15 / .20, 1e-14, "metered TE");

    var yamaha = TwoStrokeBlairProfile.Yamaha14;
    yamaha.Validate();
    Check(yamaha.Source.Evidence == ScavengingEvidence.Derived, "Yamaha 14 provenance");
    var fit = TwoStrokeBlairProfile.Reconstruct("yam14-bank", "B96 Fig. 3.16", .029204, -1.0508, -.34226,
        .2, 1.8, 1.8, .02);
    Check(fit.Incremental is { ScavengeRatioAtZeroDisplacement: > .85 and < 1.05 }, "admissible B96 reconstruction");
    var cfdProfilePath = Path.GetFullPath("evidence/2t-cfd-scavenging-development/configuraciones/perfil_cilindro_slice.json");
    bool sourceDomainMismatch = false;
    try { _ = CfdScavengingProfileImporter.Load(cfdProfilePath); }
    catch (ArgumentException ex) { sourceDomainMismatch = ex.Message.Contains("termina en SR=1.9694", StringComparison.Ordinal); }
    Check(sourceDomainMismatch, "CFD importer identifies the source CSV ending at SR=1.9694 instead of the declared 2.0, without extrapolation");
    string cfdFixture = Path.Combine(Path.GetTempPath(), "dino2-cfd-profile-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(cfdFixture);
    try
    {
        File.WriteAllText(Path.Combine(cfdFixture, "curve.csv"), "SR,SEv,pureza_salida\n0,0,0\n0.5,0.4,0.2\n1,0.75,0.35\n");
        File.WriteAllText(Path.Combine(cfdFixture, "profile.json"), "{\"id\":\"synthetic-import-check\",\"source\":\"interoperability fixture\",\"maximumSr\":1,\"curveFile\":\"curve.csv\",\"uncertainty\":0.04,\"geometry\":\"test geometry\",\"conditions\":\"test conditions\"}");
        var importedCfd = CfdScavengingProfileImporter.Load(Path.Combine(cfdFixture, "profile.json"));
        var importedCurve = importedCfd.Curve ?? throw new Exception("Imported CFD profile lost its tabulated curve.");
        Check(importedCurve.SequenceEqual(new[] { new ScavengingCurvePoint(0, 0), new(.5, .4), new(1, .75) }),
            "CFD importer preserves every tabulated SEv(SR) sample without smoothing or refitting");
        Check(importedCfd.Source.Evidence == ScavengingEvidence.Cfd && importedCfd.Source.StandardUncertaintySe == .04,
            "CFD importer retains evidence class and uncertainty");
        Check(importedCfd.Cfd?.ExhaustPurity?.Count == importedCurve.Count, "CFD importer retains exhaust purity samples");
        Check(importedCfd.Cfd?.Geometry == "test geometry", "CFD importer retains associated geometry");
        Check(importedCfd.Source.Sha256?.Length == 64, "CFD importer records source CSV hash");
    }
    finally { Directory.Delete(cfdFixture, recursive: true); }
    var curve = new TwoStrokeBlairProfile("synthetic", new("bank", ScavengingEvidence.Estimated, .05), 2,
        Curve: [new(0, 0), new(.5, .4), new(2, .85)]);
    curve.Validate();
    Near(curve.Route(.25).Bypass, .2, 1e-15, "table exhaust purity");
    Near(curve.Route(1).Bypass, .7, 1e-15, "table segment purity");
    bool rejected = false;
    try { (curve with { Curve = [new(0, 0), new(.5, .6), new(2, .85)] }).Validate(); }
    catch (ArgumentException) { rejected = true; }
    Check(rejected, "impossible table rejected");
    var reach = new BlairJetReach(.06, 0);
    Near(reach.Access(0, 30, 3, 1), 0, 0, "zero penetration");
    Near((reach with { AngleToExhaustDeg = 180 }).Access(.01, 30, 3, 1), 0, 0, "jet points away");
    Near(reach.Access(.01, 30, 3, 1), 1, 0, "aligned jet reaches escape");
    var scavengingFixture = TwoStrokeConfiguration.RecoveryExample;
    var tabulated = curve with { MaximumSr = 3, Curve = [new(0, 0), new(3, .45)] };
    foreach (var scenario in new[]
    {
        scavengingFixture with { CustomBlairProfile = tabulated },
        scavengingFixture with { Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
            BlairExtraction = new(JetReach: reach) }
    })
    {
        var point = TwoStrokeSimulator.Simulate(scenario, 4000);
        Near(point.Balance.EnergyJ, 0, 1e-7, "experimental scavenging cycle energy");
        Near(point.FreshAccountingResidualKg, 0, 1e-13, "experimental scavenging cycle tracer");
        Check(point.Trace.Any(s => s.BlairDisplacementMassKg > 0), "experimental scavenging activates displacement");
    }
    var independentBlair = scavengingFixture with
    {
        Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
        IndependentTransfers = new TransferDuctSet([new(new DuctGeometry(.15, .08, .08, 10), 1)
            { Jet = new TransferJetGeometry("T1", 0, 0, 0) }])
    };
    var independentBlairPoint = TwoStrokeSimulator.Simulate(independentBlair, 4000);
    Near(independentBlairPoint.Balance.EnergyJ, 0, 1e-7, "single independent transfer Blair energy closure");
    Near(independentBlairPoint.FreshAccountingResidualKg, 0, 1e-13, "single independent transfer Blair tracer closure");
    Check(independentBlairPoint.Trace.Any(s => s.BlairDisplacementMassKg > 0) &&
        independentBlairPoint.Trace.Any(s => s.TransferJets is not null),
        "single independent transfer carries its accepted face packet through zonal scavenging");
    TransferFaceContractChecks();
    Console.WriteLine("2T_PREDICTIVE_CONTRACTS=PASS");
    return;
}
if (args is ["--blair-scavenging-bank"])
{
    foreach (var (name, parameters, publishedM, publishedC) in new[]
    {
        ("SCRE", Blair1990Scavenging.Scre, -1.5644, .1457),
        ("YAM6", Blair1990Scavenging.Yamaha6, -1.3610, .1492)
    })
    {
        var states = Blair1990Scavenging.Integrate(parameters);
        Check(states.Count == 1400, $"{name} original 0.001 increment and 1400 steps");
        Check(states.All(s => s.FreshVolume >= -1e-13 && s.MixedVolume >= -1e-13 &&
                              s.DisplacementVolume >= -1e-13 && s.CumulativeFreshExhaust >= -1e-13 &&
                              s.CumulativeShortCircuit >= -1e-13 && s.ExhaustFreshPurity is >= 0 and <= 1 &&
                              s.TrappingEfficiency is >= 0 and <= 1),
            $"{name} inventory positivity and exhaust purity bounds");
        foreach (var state in states)
        {
            Near(state.MixedVolume + state.DisplacementVolume, 1, 2e-12, $"{name} volume conservation");
            Near(state.FreshVolume + state.CumulativeFreshExhaust, state.ScavengeRatio, 2e-12,
                $"{name} fresh tracer conservation");
            Check(state.ScavengingEfficiency <= Math.Min(1, state.ScavengeRatio) + 2e-12,
                $"{name} scavenging efficiency bounds");
        }
        for (int i = 1; i < states.Count; i++)
        {
            Check(Math.Abs(states[i].ScavengingEfficiency - states[i - 1].ScavengingEfficiency) <= .001 + 1e-12,
                $"{name} scavenging efficiency is continuous at the resolved increment");
            Check(Math.Abs(states[i].ExhaustFreshPurity - states[i - 1].ExhaustFreshPurity) < .02,
                $"{name} instantaneous exhaust purity has no finite jump at model transitions");
        }
        Check(states[0].FreshVolume > 0 && states[0].FreshVolume < .0011,
            $"{name} begins continuously from residual-only charge");
        var fine = Blair1990Scavenging.Integrate(parameters, .0005);
        Near(fine[^1].ScavengingEfficiency, states[^1].ScavengingEfficiency, .0008,
            $"{name} increment refinement at SR=1.4");
        (double slope, double intercept) = FitBlair1990(states);
        string figure = name == "SCRE" ? "17" : "18";
        Near(slope, publishedM, .03, $"{name} theoretical Fig.3.{figure} slope");
        Near(intercept, publishedC, .02, $"{name} theoretical Fig.3.{figure} intercept");
        Console.WriteLine($"B90,{name},SR={states[^1].ScavengeRatio:F3},SE={states[^1].ScavengingEfficiency:F6},TE={states[^1].TrappingEfficiency:F6},PiExh={states[^1].ExhaustFreshPurity:F6},M={slope:F5},C={intercept:F5}");
    }
    var yam12 = Blair1996Scavenging.Evaluate(Blair1996Scavenging.ReferenceFit.Yamaha12, 0);
    Check(yam12.FreshExhaustPurityVolume > 0 && yam12.ScavengingEfficiencyVolume > 0,
        "Yamaha 12 Blair 1996 has positive initial purity despite incompatible nonzero initial fresh inventory");
    var zeroSrp = Blair1990Scavenging.Integrate(Blair1990Scavenging.Scre, .001, .02,
        reproduceBasicRegularization: false);
    Check(zeroSrp.All(x => double.IsFinite(x.TrappingEfficiency + x.ExhaustFreshPurity)),
        "conservative SRPD=0 limiting implementation is finite");
    Near(Blair1990Scavenging.ExhaustFreshVolumePurityAt(Blair1990Scavenging.Scre, .5),
        Blair1990Scavenging.Integrate(Blair1990Scavenging.Scre)[499].ExhaustFreshPurity, 1e-12,
        "thermodynamic adapter reuses the verified original volume-purity bank");
    double massPurity = Blair1990Scavenging.VolumePurityToMassShare(.5, 287, 320, 300, 850);
    Near(massPurity, (.5 / (287 * 320)) / (.5 / (287 * 320) + .5 / (300 * 850)), 1e-15,
        "Blair volume purity converts using distinct donor temperatures and gas constants");
    var fits = Enum.GetValues<Blair1996Scavenging.ReferenceFit>();
    foreach (var fit in fits)
    {
        var coefficients = Blair1996Scavenging.Coefficients(fit);
        var state = Blair1996Scavenging.Evaluate(fit, .8);
        double gValue = coefficients.K0 + coefficients.K1 * .8 + coefficients.K2 * .8 * .8;
        double derivative = -(Math.Exp(gValue) * (coefficients.K1 + 2 * coefficients.K2 * .8));
        Near(state.FreshExhaustPurityVolume, 1 - derivative, 1e-14,
            $"{fit} purity follows independent derivative/balance");
        Check(state.WithinPhysicalBounds, $"{fit} reference point lies in physical domain");
        Check(!Blair1996Scavenging.Evaluate(fit, .01).WithinPhysicalBounds,
            $"{fit} fit exposes low-delivery extrapolation");
    }
    Near(Blair1996Scavenging.PerfectMixing(1).ScavengingEfficiencyVolume, 1 - Math.Exp(-1), 1e-15,
        "perfect mixing curve");
    Near(Blair1996Scavenging.PerfectDisplacement(.4).FreshExhaustPurityVolume, 0, 0,
        "perfect displacement has no early short circuit");
    Near(Blair1996Scavenging.PerfectDisplacement(1.2).FreshExhaustPurityVolume, 1, 0,
        "perfect displacement exhausts fresh charge after full displacement");
    Near(Blair1996Scavenging.VolumeShareToMassShare(.5, 287, 300, 300, 700),
        (.5 / (287 * 300)) / (.5 / (287 * 300) + .5 / (300 * 700)), 1e-15,
        "volume to mass conversion accounts for gas and temperature");
    foreach (double invalid in new[] { -1.0, double.NaN, double.PositiveInfinity })
    {
        try { _ = Blair1996Scavenging.Evaluate(Blair1996Scavenging.ReferenceFit.Scre, invalid); throw new Exception("invalid SR accepted"); }
        catch (ArgumentOutOfRangeException) { }
    }
    Console.WriteLine("BLAIR_SCAVENGING_BANK=PASS");
    return;
}
if (args is ["--scavenging-reference-closures"])
{
    var references = new[]
    {
        new ScavengingReference(ScavengingReferenceModel.PerfectMixing, MaximumSr: 1.8),
        new ScavengingReference(ScavengingReferenceModel.PerfectDisplacement, MaximumSr: 1.8),
        new ScavengingReference(ScavengingReferenceModel.DisplacementThenMixing,
            PerfectDisplacementSr: .65, DirectShortCircuitFraction: .12, MaximumSr: 1.8)
    };
    foreach (var reference in references)
    {
        var profile = reference.BuildProfile();
        var curve = profile.Curve!;
        foreach (double sr in new[] { .2, .65, 1.0, 1.4 })
        {
            var upper = curve.First(p => p.Sr >= sr);
            var lower = curve.Last(p => p.Sr <= sr);
            double interpolated = upper.Sr == lower.Sr ? lower.Se :
                lower.Se + (sr - lower.Sr) / (upper.Sr - lower.Sr) * (upper.Se - lower.Se);
            double effective = (1 - reference.DirectShortCircuitFraction) * sr;
            double expected = reference.Model switch
            {
                ScavengingReferenceModel.PerfectMixing => 1 - Math.Exp(-effective),
                ScavengingReferenceModel.PerfectDisplacement => Math.Min(effective, 1),
                _ => effective <= reference.PerfectDisplacementSr ? effective :
                    1 - (1 - reference.PerfectDisplacementSr) *
                        Math.Exp(-(effective - reference.PerfectDisplacementSr))
            };
            Near(interpolated, expected, 1e-12, $"{reference.Model} analytical SE at SR={sr}");
            Check(expected >= 0 && expected <= Math.Min(1, sr), $"{reference.Model} physical SE bounds");
        }

        var configuration = TwoStrokeConfiguration.RecoveryExample with { ScavengingReference = reference };
        var baseline = reference.Model == ScavengingReferenceModel.PerfectMixing
            ? TwoStrokeSimulator.Simulate(TwoStrokeConfiguration.RecoveryExample, 4000, trace: false) : null;
        var point = TwoStrokeSimulator.Simulate(configuration, 4000);
        Near(point.Balance.EnergyJ, 0, 1e-7, $"{reference.Model} full-cycle energy balance");
        Near(point.FreshAccountingResidualKg, 0, 1e-13, $"{reference.Model} fresh tracer balance");
        Check(point.FreshTrappedKg > 0 && point.ResidualMassKg > 0 &&
            point.TrappingEfficiency is >= 0 and <= 1 && point.ScavengingEfficiency is >= 0 and <= 1 &&
            point.ChargingEfficiency is >= 0,
            $"{reference.Model} integrated cycle state and efficiency bounds");
        Check(reference.Model == ScavengingReferenceModel.PerfectMixing
                ? point.Trace.Count > 0 && point.Trace.All(sample => sample.CylinderMassKg > 0)
                : point.Trace.Any(sample => sample.BlairScavengeRatio is > 0) &&
                  point.Trace.Any(sample => sample.BlairBypassKgPerS is not null),
            $"{reference.Model} exposes its transient scavenging state in cycle trace");
        if (reference.Model == ScavengingReferenceModel.PerfectDisplacement)
            Check(point.Trace.Any(sample => sample.BlairScavengeRatio is > 1.4 && sample.TransferKgPerS < 0),
                "perfect-displacement post-depletion reverse transfer remains conservative");
        if (baseline is not null)
        {
            Near(point.FreshTrappedKg, baseline.FreshTrappedKg, 1e-14, "perfect-mixing reference preserves baseline trapped fresh mass");
            Near(point.ShaftPowerW, baseline.ShaftPowerW, 1e-7, "perfect-mixing reference preserves baseline shaft power");
        }
        if (reference.Model != ScavengingReferenceModel.PerfectMixing)
        {
            var refinedConfiguration = configuration with
            {
                Numerics = configuration.Numerics with { MaximumStepDeg = configuration.Numerics.MaximumStepDeg / 2 }
            };
            var refined = TwoStrokeSimulator.Simulate(refinedConfiguration, 4000, trace: false);
            Near(refined.Balance.EnergyJ, 0, 1e-7, $"{reference.Model} refined-step energy conservation");
            Near(refined.FreshAccountingResidualKg, 0, 1e-13, $"{reference.Model} refined-step tracer conservation");
            Check(Math.Abs(refined.FreshTrappedKg - point.FreshTrappedKg) < 2e-8 &&
                Math.Abs(refined.ResidualMassKg - point.ResidualMassKg) < 2e-8,
                $"{reference.Model} depletion transition sensitivity to half maximum step");
        }
        Console.WriteLine(FormattableString.Invariant($"REFERENCE,{reference.Model},rpm=4000,SE={point.ScavengingEfficiency:G8},TE={point.TrappingEfficiency:G8},CE={point.ChargingEfficiency:G8},trapped_kg={point.FreshTrappedKg:G8},residual_kg={point.ResidualMassKg:G8},energy_j={point.Balance.EnergyJ:E3},tracer_kg={point.FreshAccountingResidualKg:E3}"));
    }
    Console.WriteLine("SCAVENGING_REFERENCE_CLOSURES=PASS");
    return;
}
if (args is ["--blair-thermodynamic-bank"])
{
    BlairThermodynamicBankChecks();
    Console.WriteLine("BLAIR_THERMODYNAMIC_BANK=PASS");
    return;
}
if (args is ["--blair-thermodynamic-mechanisms"])
{
    BlairThermodynamicMechanismChecks();
    Console.WriteLine("BLAIR_THERMODYNAMIC_MECHANISMS=PASS");
    return;
}
if (args is ["--blair-thermodynamic-reversals"])
{
    BlairThermodynamicReversalChecks();
    Console.WriteLine("BLAIR_THERMODYNAMIC_REVERSALS=PASS");
    return;
}
if (args is ["--blair-trajectory-replay"])
{
    BlairTrajectoryReplayChecks.Run();
    Console.WriteLine("BLAIR_TRAJECTORY_REPLAY=PASS");
    return;
}
if (args is ["--radial-cell-diagnostic-regression"])
{
    foreach (var (temperature, expectedStatus) in new[] { (6500.0, "above_maximum"), (150.0, "below_minimum") })
    {
        var equation = new GasEquation(SpeciesThermodynamics.ExtendedCount);
        var mesh = new DuctMesh(new(.08, .021, .019, 8), equation, DuctScheme.Muscl, boundedPassiveTag: true);
        var state = new double[mesh.Size];
        double[] mixture = [.. SpeciesThermodynamics.FreshMixture(12.5), 0, 0];
        var cell = new double[equation.Size];
        for (int i = 0; i < mesh.Cells; i++)
        {
            equation.Encode(cell, mixture, 101325, i == 6 ? temperature : 300, 0, 1);
            cell.AsSpan().CopyTo(state.AsSpan(i * equation.Size, equation.Size));
        }
        string diagnostic;
        try { mesh.Prepare(state); throw new Exception("Out-of-domain radial cell unexpectedly decoded."); }
        catch (ModelDomainException exception) { diagnostic = exception.Message; }
        foreach (string token in new[] { "Celda 7/8", "rho_kg_m3=", "mass_kg=", "velocity_m_s=",
                     "total_energy_density_J_m3=", "internal_energy_density_J_m3=", "mass_fractions=[",
                     "internal_energy_bounds_J_m3=", "energy_margin_to_nearest_valid_bound_J_m3=",
                     "pressure_bounds_at_domain_K_Pa=", "Mach_bounds_at_temperature_domain=",
                     "linearized_energy_equivalent_temperature_K=" })
            Check(diagnostic.Contains(token, StringComparison.Ordinal), $"radial invalid-state diagnostic includes {token}");
        Check(diagnostic.Contains($"temperature_domain_status={expectedStatus}", StringComparison.Ordinal),
            $"radial invalid-state diagnostic identifies {expectedStatus}");
    }
    Console.WriteLine("RADIAL_CELL_DIAGNOSTIC=PASS");
    return;
}
if (args is ["--pressure-sampling"])
{
    var legacy = TwoStrokeConfiguration.Example.Numerics;
    Check(legacy.EffectivePressureSampleStepDeg == 4, "default pressure sample step");
    Check(!legacy.PressureSampleDue(100, 100, false), "pressure sample rejects duplicate angle");
    Check(!legacy.PressureSampleDue(100, 103.9, false), "pressure sample respects default interval");
    Check(legacy.PressureSampleDue(100, 104, false), "pressure sample accepts default interval");
    Check(legacy.PressureSampleDue(100, 100.1, true), "pressure sample accepts final angle");
    Check(!legacy.PressureSampleDue(100, 100, true), "pressure sample does not repeat final duplicate");
    var fine = legacy with { PressureSampleStepDeg = .5 };
    Check(fine.EffectivePressureSampleStepDeg == .5, "configured pressure sample step");
    Check(!fine.PressureSampleDue(100, 100.49, false), "fine pressure sample rejects short interval");
    Check(fine.PressureSampleDue(100, 100.5, false), "fine pressure sample accepts interval");
    foreach (double invalid in new[] { 0.01, 20, double.NaN })
    {
        try
        {
            (TwoStrokeConfiguration.Example with { Numerics = legacy with { PressureSampleStepDeg = invalid } }).Validate();
            throw new Exception("invalid pressure sample step accepted");
        }
        catch (ArgumentOutOfRangeException) { }
    }
    Console.WriteLine("PRESSURE_SAMPLING=PASS");
    return;
}
if (args is ["--stage16-periodic-seeds", var projectPath])
{
    var project = TwoStrokeFiles.LoadMulti(projectPath).Current;
    var configuration = project with { Cylinder = project.Cylinder with { Speeds = new(4000, 4000, 1) } };
    var reference = TwoStrokeSimulator.Sweep(configuration).Runs.Single();
    var coldSeed = TwoStrokeSimulator.SweepFromThermalSeed(configuration, .98).Runs.Single();
    var warmSeed = TwoStrokeSimulator.SweepFromThermalSeed(configuration, 1.02).Runs.Single();
    foreach (var run in new[] { reference, coldSeed, warmSeed })
        Console.WriteLine($"status={run.Status}; power_w={run.Point?.IndicatedPowerW:R}; " +
            $"cycle_residual={run.Convergence?.Residual:E8}; cycles={run.Convergence?.Cycles}; {run.Failure}");
    if (reference.Point is not { } nominal || coldSeed.Point is not { } colder || warmSeed.Point is not { } warmer ||
        new[] { colder, warmer }.Any(result => Math.Abs(result.IndicatedPowerW / nominal.IndicatedPowerW - 1) > .002))
        throw new InvalidOperationException("The accepted network did not reproduce periodic power across seed temperatures.");
    Console.WriteLine("STAGE16_PERIODIC_SEEDS=PASS");
    return;
}
if (args.Contains("--stage15-final-factorial"))
{
    Stage15BPhysicalCampaign.RunFinalFactorial(Option("--output") ?? "evidence/stage15-final/campaigns/factorial-access-mix-wall.csv",
        int.Parse(Option("--spatial-scale") ?? "1"), double.Parse(Option("--time-scale") ?? "1"));
    return;
}
if (args.Contains("--stage15-complementary"))
{
    Stage15BPhysicalCampaign.RunComplementaryPerturbations(Option("--output") ?? "evidence/stage15-final/campaigns/complementary.csv",
        int.Parse(Option("--spatial-scale") ?? "1"), double.Parse(Option("--time-scale") ?? "1"));
    return;
}
if (args.Contains("--stage15-network-shooting"))
{
    Stage15BPhysicalCampaign.RunNetworkShooting(args.Contains("--conventional"),
        int.Parse(Option("--mesh-scale") ?? (args.Contains("--refine") ? "2" : "1")),
        args.Contains("--offset-phase"), int.Parse(Option("--rpm") ?? "4000"),
        int.Parse(Option("--cycles") ?? "96"), args.Contains("--steel"), args.Contains("--coupled"),
        Option("--save-project"), double.Parse(Option("--jet-access") ?? "0"),
        !args.Contains("--adiabatic"), double.Parse(Option("--initial-density") ?? "1"),
        double.Parse(Option("--tolerance") ?? ".0002"), args.Contains("--distributed-work"),
        Option("--time-scale") is { } timeScale ? double.Parse(timeScale) : null, args.Contains("--radiating"),
        double.Parse(Option("--radiation-base-temperature") ?? "400"),
        double.Parse(Option("--initial-temperature") ?? "1"),
        args.Contains("--acoustic-control"), args.Contains("--flanged"), args.Contains("--compact-exhaust"),
        args.Contains("--dry-motoring"), args.Contains("--temperature-controlled"), args.Contains("--bench-exhaust"),
        args.Contains("--compare-radiation"), long.Parse(Option("--step-budget") ?? "0"),
        args.Contains("--archived-acoustic-topology"), args.Contains("--insulated-cylinder"),
        args.Contains("--thermal-conditioner"), args.Contains("--conditioned-intake"),
        Option("--exhaust-bath-k") is { } bath ? double.Parse(bath) : null,
        int.Parse(Option("--cylinders") ?? "2"),
        Option("--trace-step-deg") is { } traceStep ? double.Parse(traceStep) : null);
    return;
}
if (args.Contains("--stage15-periodic"))
{
    Stage15BPhysicalCampaign.RunPeriodicExperiment(
        Option("--snapshot") ?? "evidence/stage15b/dynamic-state-Heun-5820.json",
        int.Parse(Option("--cycles") ?? "240"), args.Contains("--conventional"),
        args.Contains("--cold"), args.Contains("--refine"), Option("--experiment-output"),
        int.Parse(Option("--verification-cycles") ?? "8"), args.Contains("--perturb-crankcase"),
        args.Contains("--double-mesh"));
    return;
}
if (args.Contains("--stage15-anderson-positive"))
{
    Stage15BPhysicalCampaign.RunAndersonPositiveRegression(
        Option("--output") ?? "evidence/stage15-periodic/anderson-positive-current.json");
    return;
}
if (args.Contains("--stage15b-physical"))
{
    Stage15BPhysicalCampaign.Run(args.Contains("--rk4") ? TwoStrokeIntegrator.RungeKutta4 : TwoStrokeIntegrator.Heun,
        args.Contains("--refine"), args.Contains("--warm-start"), args.Contains("--cycles-80"),
        args.Contains("--dynamic-only"), args.Contains("--cycles-500"), Option("--seed-state"), Option("--save-state"));
    return;
}
if (args is ["--stage15-transfer-faces"])
{
    Stage15BPhysicalCampaign.RunTransferFaceEngine();
    return;
}
if (args.Contains("--stage15-cell-wall") || args.Contains("--stage15-scavenging"))
{
    Stage15BPhysicalCampaign.RunCellWall(args.Contains("--stage15-scavenging"), args.Contains("--refine"),
        Option("--configuration-output"), int.Parse(Option("--spatial-scale") ?? "1"),
        double.Parse(Option("--mixing-time-ms") ?? ".35"));
    return;
}
if (args.Contains("--stage10"))
{
    Stage10Checks.Run(args.Skip(1).ToArray());
    return;
}
if (args is ["--transfer-face-areas"])
{
    TransferFaceContractChecks();
    TransferTimingChecks();
    return;
}
if (args is ["--transfer-pressure"])
{
    TransferPressureChecks();
    return;
}
if (args is ["--2t-physical-domain"])
{
    var domainConfig = TwoStrokeConfiguration.Example;
    bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (ArgumentException) { return true; }
    }
    // Cartwright 125 specification values that the historical guards rejected:
    // geometric CR 17.71 (trapped 9.0), reed throat/perimeter/stop and AFR 11.5 (phi 1.31).
    var cartwrightLike = domainConfig with
    {
        Geometry = domainConfig.Geometry with { CompressionRatio = 17.71 },
        Reed = domainConfig.Reed with { ThroatM2 = .00376, PerimeterM = .619, LimitM = .013 },
        Combustion = domainConfig.Combustion with
        {
            AirFuelRatio = 11.5,
            PartialOxidation = new()
        }
    };
    cartwrightLike.Validate();
    Check(cartwrightLike.TrappedCompressionRatio > 1 && double.IsFinite(cartwrightLike.TrappedCompressionRatio),
        "2T geometric CR 17.71 yields a positive trapped CR");
    Check(Rejected(() => (domainConfig with { Geometry = domainConfig.Geometry with { CompressionRatio = 25.01 } }).Validate()),
        "2T geometric CR above the widened physical bound is rejected");
    (domainConfig with { Geometry = domainConfig.Geometry with { CompressionRatio = 25 } }).Validate();
    Check(Rejected(() => FourStrokeConfiguration.ValidateGeometry(new(.08, .08, .135, 17.71))),
        "4T geometric CR guard is unchanged by the 2T widening");
    Check(Rejected(() => (domainConfig with { Reed = domainConfig.Reed with { ThroatM2 = .010001 } }).Validate()),
        "reed throat above the widened bound is rejected");
    Check(Rejected(() => (domainConfig with { Combustion = domainConfig.Combustion with { AirFuelRatio = 9.5, PartialOxidation = new() } }).Validate()),
        "AFR beyond the rich partial-oxidation domain is rejected");

    // Rich partial oxidation at AFR 11.5: atom conservation and species positivity.
    double[] fresh = SpeciesThermodynamics.FreshMixture(11.5);
    double[] products = RestrictedOxidation.ReservoirProducts(11.5);
    Check(products.All(v => v >= -1e-15 && double.IsFinite(v)), "rich products are non-negative and finite");
    Check(products[0] == 0 && products[5] > 0 && products[6] == 0 && products[1] <= 1e-15,
        "rich seed allocation at phi 1.31 yields CO without H2 and consumes fuel/oxygen");
    for (int element = 0; element < 4; element++)
    {
        double freshElement = fresh.Select((v, i) => v * SpeciesThermodynamics.ElementMassFraction(i, element)).Sum();
        double productElement = products.Select((v, i) => v * SpeciesThermodynamics.ElementMassFraction(i, element)).Sum();
        Near(productElement, freshElement, 1e-12, $"rich oxidation conserves element {element}");
    }
    double boundaryAfr = SpeciesThermodynamics.StoichiometricAfr * 17 / 25;
    double[] boundary = RestrictedOxidation.ReservoirProducts(boundaryAfr);
    Check(boundary.All(v => v >= -1e-12), "phi=25/17 boundary still yields non-negative products");
    double temperature = SpeciesThermodynamics.Temperature(boundary,
        SpeciesThermodynamics.Energy(boundary, 900));
    Near(temperature, 900, 1e-6, "temperature inversion closes on rich boundary products");
    // Segmented A2 expansion (Blair 1996 Fig. 5.7): three-piece diffuser, single rear cone.
    var a2 = new ExpansionChamber(.0375, .083, .463, .116, .078, .205, .021, .25, 64)
    {
        DiffuserSegments = [new(.189, .0485), new(.209, .100), new(.065, .116)],
        ConeSegments = [new(.205, .021)]
    };
    Near(a2.LengthM, 1.079, 1e-12, "A2 total length from tail");
    foreach (var (x, diameter) in new[]
    {
        (0.0, .021), (.25, .021), (.455, .116), (.533, .116), (.598, .100), (.807, .0485), (.996, .0375), (1.079, .0375)
    })
        Near(a2.DiameterFromTail(x), diameter, 1e-12, $"A2 diameter at joint x={x}");
    foreach (double joint in new[] { .25, .455, .533, .598, .807, .996 })
        Check(Math.Abs(a2.DiameterFromTail(joint + 1e-7) - a2.DiameterFromTail(joint - 1e-7)) < 1e-6,
            $"A2 diameter is continuous at joint x={joint}");
    double Frustum(double length, double d1, double d2) => Math.PI * length / 12 * (d1 * d1 + d1 * d2 + d2 * d2);
    double analyticVolume = Math.PI / 4 * .0375 * .0375 * .083
        + Frustum(.189, .0375, .0485) + Frustum(.209, .0485, .100) + Frustum(.065, .100, .116)
        + Math.PI / 4 * .116 * .116 * .078 + Frustum(.205, .116, .021)
        + Math.PI / 4 * .021 * .021 * .25;
    var equation = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double MeshVolume(ExpansionChamber chamber)
    {
        var mesh = TwoStrokeDuct.ExpansionMesh(chamber, equation, DuctScheme.Muscl);
        return Enumerable.Range(0, mesh.Cells).Sum(mesh.Volume);
    }
    Near(MeshVolume(a2), analyticVolume, analyticVolume * 1e-7, "A2 mesh volume matches piecewise frustum volume");
    Near(MeshVolume(a2 with { Cells = 32 }), analyticVolume, analyticVolume * 1e-7,
        "A2 mesh volume is cell-count independent with segment knots");
    var legacy = a2 with { DiffuserSegments = null, ConeSegments = null };
    double LegacyDiameter(double x)
    {
        if (x <= .25) return .021;
        x -= .25;
        if (x <= .205) return .021 + (.116 - .021) * x / .205;
        x -= .205 + .078;
        if (x <= 0) return .116;
        if (x <= .463) return .116 + (.0375 - .116) * x / .463;
        return .0375;
    }
    foreach (double x in new[] { 0.0, .1, .25, .35, .455, .533, .7, .9, 1.0, 1.079 })
        Near(legacy.DiameterFromTail(x), LegacyDiameter(x), 1e-15, $"legacy single-cone diameter preserved at x={x}");
    Check(Math.Abs(a2.DiameterFromTail(.7) - legacy.DiameterFromTail(.7)) > .01,
        "segmented diffuser differs from the linearized legacy cone inside the diffuser");
    Check(Math.Abs(a2.DiameterFromTail(.35) - legacy.DiameterFromTail(.35)) < 1e-15,
        "segmented single-piece cone coincides with legacy outside the diffuser");
    (domainConfig with { Expansion = a2 }).Validate();
    Check(Rejected(() => (domainConfig with { Expansion = a2 with { DiffuserM = .46 } }).Validate()),
        "segment lengths must sum to the declared diffuser length");
    Check(Rejected(() => (domainConfig with
    {
        Expansion = a2 with { DiffuserSegments = [new(.189, .0485), new(.209, .100), new(.065, .115)] }
    }).Validate()), "last diffuser segment must end at the belly diameter");
    string segmentPath = Path.Combine(Path.GetTempPath(), "dino2-a2-" + Guid.NewGuid().ToString("N") + ".dino2");
    try
    {
        var segmented = domainConfig with { Expansion = a2 };
        TwoStrokeFiles.Save(segmentPath, new(segmented, null));
        var loaded = TwoStrokeFiles.Load(segmentPath).Current;
        Check(loaded.Expansion.DiffuserSegments is { Count: 3 } segments && segments[1].EndDiameterM == .100 &&
              loaded.Expansion.ConeSegments is { Count: 1 },
            "segmented expansion survives project JSON round-trip");
        Check(loaded.Revision.Contains("expansion-segments-v1"), "segmented expansion is revisioned for provenance");
    }
    finally { if (File.Exists(segmentPath)) File.Delete(segmentPath); }
    // Cartwright glass-fibre petal (Blair 1996 Â§6.3.2: E=21.5 GPa, rho=1850 kg/m3, f1=160 Hz).
    var cartwrightLeaf = new ReedLeaf(.038, .0227, .00042, 1850, 21.5e9, .05, .013, 6.272e-4) { PetalCount = 6 };
    double exactHz = Math.Pow(1.875104068711961, 2) * Math.Sqrt(21.5e9 * cartwrightLeaf.SecondMomentM4 /
        (1850 * .0227 * .00042 * Math.Pow(.038, 4))) / (2 * Math.PI);
    Near(exactHz, 160.2, .5, "Blair Prog.6.4 reed natural frequency");
    Near(cartwrightLeaf.NaturalFrequencyHz, exactHz, exactHz * .02, "reduced modal frequency within 2% of beam theory");
    double fullArea = cartwrightLeaf.ModalEffectivePressureAreaM2(0, .038, .0227);
    Near(fullArea, .0227 * .038 * .3914958780226806, fullArea * 1e-9, "full-petal modal pressure area from first mode");
    double portArea = cartwrightLeaf.ModalEffectivePressureAreaM2(.004, .032, .0196);
    Check(portArea > 0 && portArea < .032 * .0196 * .6,
        "port-strip modal area is well below the plan port area (historical dynreed parametrization)");
    double modalLift = 10000 * fullArea / cartwrightLeaf.TipStiffnessNPerM;
    double beamLift = 10000 * .0227 * Math.Pow(.038, 4) / (8 * 21.5e9 * cartwrightLeaf.SecondMomentM4);
    Near(modalLift, beamLift, beamLift * .06, "modal static lift under full-petal pressure vs uniform-load beam");
    var reedState = new ReedState(.005, 1.5);
    Near(cartwrightLeaf.StoredEnergyTotalJ(reedState), 6 * ReedDynamics.StoredEnergy(cartwrightLeaf, reedState), 1e-18,
        "stored reed energy totals over six petals");
    Near(cartwrightLeaf.TotalPressureAreaM2, 6 * 6.272e-4, 1e-18, "total pressure area totals over six petals");
    var decayed = ReedDynamics.Advance(cartwrightLeaf with { EffectivePressureAreaM2 = portArea },
        new(.010, 0), 0, .05);
    Check(decayed.LiftM >= 0 && decayed.LiftM <= .013 && double.IsFinite(decayed.VelocityMps),
        "free decay remains bounded by seat and stop");
    Check(Rejected(() => cartwrightLeaf.ModalEffectivePressureAreaM2(.02, .032, .0196).ToString()),
        "pressure strip beyond the petal tip is rejected");
    // Blair A2.3 Cda contract: area-ratio map in (k, P), distinct from ports-v4 mass maps.
    var cdaSha = new string('a', 64);
    BlairCdaMap CdaMap(string direction, BlairCdaOutsidePolicy policy) => new(
        new(direction, "test fixture", "measured", cdaSha) { OutsidePolicy = policy },
        [new(.437, [new(1.1, .71), new(1.3, .76), new(1.6, .805)]),
         new(.824, [new(1.05, .596), new(1.15, .62), new(1.25, .635)])]);
    var cdaThrow = CdaMap("forward", BlairCdaOutsidePolicy.Throw);
    Near(cdaThrow.Evaluate(.437, 1.3).Cda, .76, 1e-15, "Cda exact node value");
    Check(!cdaThrow.Evaluate(.437, 1.3).OutsideMeasuredDomain, "Cda inside hull is not flagged");
    Near(cdaThrow.Evaluate(.6305, 1.15).Cda, .67125, 1e-12, "Cda bilinear interpolation in (k,P)");
    bool cdaOutsideRejected = false;
    try { _ = cdaThrow.Evaluate(.9, 1.15); }
    catch (ArgumentOutOfRangeException) { cdaOutsideRejected = true; }
    Check(cdaOutsideRejected, "Cda Throw policy rejects k beyond the measured hull");
    var cdaPlateau = CdaMap("forward", BlairCdaOutsidePolicy.Plateau);
    var plateauK = cdaPlateau.Evaluate(.9, 1.15);
    Near(plateauK.Cda, .62, 1e-15, "Cda Plateau holds nearest measured k curve");
    Check(plateauK.OutsideMeasuredDomain, "Cda Plateau flags out-of-hull use");
    var plateauP = CdaMap("forward", BlairCdaOutsidePolicy.Plateau).Evaluate(.437, 3.0);
    Near(plateauP.Cda, .805, 1e-15, "Cda Plateau holds last measured P value");
    Check(plateauP.OutsideMeasuredDomain, "Cda Plateau flags P beyond the measured curve");

    // Duct-level Blair Cda coupling in both directions (RecoveryExample geometry).
    var recovery = TwoStrokeConfiguration.RecoveryExample;
    var ductGas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    var exhaustDuct = TwoStrokeDuct.Exhaust(recovery, ductGas, null);
    var reversePlateau = new BlairCdaMap(
        new("reverse", "test fixture", "measured", cdaSha) { OutsidePolicy = BlairCdaOutsidePolicy.Plateau },
        [new(.437, [new(.6, .72), new(.8, .70), new(1.0, .69)]),
         new(.824, [new(.6, .66), new(.8, .645), new(1.0, .638)])]);
    var blairPort = recovery.Exhaust with { BlairCdaMap = cdaPlateau, BlairCdaReverseMap = reversePlateau, Cd = .75 };
    double blairTravel = blairPort.RoofM + .65 * blairPort.HeightM;
    double blairGeometric = blairPort.GeometricArea(blairTravel);
    foreach (var (cylinderPressure, expectedForward) in new[] { (185000.0, true), (50000.0, false) })
    {
        var tube = new double[exhaustDuct.Size];
        exhaustDuct.Initialize(tube);
        var donor = new double[ductGas.Size];
        var fractions = TwoStrokeDuct.TailMixture(recovery);
        var chamberState = ductGas.EncodeFace(donor, fractions, cylinderPressure, 410, 0, 0);
        var rate = new double[exhaustDuct.Size];
        var outer = new double[ductGas.Size];
        var inner = new double[ductGas.Size];
        exhaustDuct.Rates(tube, rate, chamberState, donor, blairGeometric, null, outer, inner,
            out double face, out _, out var blairTrace, mappedPort: blairPort, pistonTravelM: blairTravel);
        Check(face > 0 && blairTrace is { } traceValue && traceValue.FlowFromReservoir == expectedForward &&
              traceValue.MapCd is not null && traceValue.MapEffectiveAreaM2 is not null,
            $"Blair Cda duct flux resolves {(expectedForward ? "forward outflow" : "reverse inflow")}");
        var resolved = blairTrace!.Value;
        Near(resolved.MapEffectiveAreaM2!.Value, resolved.MapCd!.Value * blairGeometric,
            Math.Max(1e-18, blairGeometric * 1e-9), "Blair Cda effective area equals Cda times geometric throat");
        double speciesMass = Enumerable.Range(0, ductGas.SpeciesCount).Sum(i => inner[i]);
        Near(speciesMass, resolved.ThroatMassKgPerS, Math.Abs(resolved.ThroatMassKgPerS) * 2e-8 + 1e-15,
            "Blair Cda species mass equals accepted interface mass");
        Check(double.IsFinite(inner[ductGas.Energy]) && double.IsFinite(inner[ductGas.Momentum]),
            "Blair Cda conservative fluxes are finite");
    }
    Check(Rejected(() => (recovery with { Transfer = recovery.Transfer with { BlairCdaMap = cdaThrow } }).Validate()),
        "Blair Cda map on transfers is rejected (exhaust measurements only)");
    Check(Rejected(() => (recovery with
    {
        Exhaust = blairPort,
        Numerics = recovery.Numerics with { Exterior = ExteriorBoundary.HistoricalRiemann }
    }).Validate()), "Blair Cda map requires the pressure-reservoir ports-v4 interface");
    string cdaPath = Path.Combine(Path.GetTempPath(), "dino2-cda-" + Guid.NewGuid().ToString("N") + ".dino2");
    try
    {
        TwoStrokeFiles.Save(cdaPath, new(recovery with { Exhaust = blairPort }, null));
        var loadedCda = TwoStrokeFiles.Load(cdaPath).Current;
        Check(loadedCda.Exhaust.BlairCdaMap is { Curves.Count: 2 } roundTrip &&
              roundTrip.Metadata.OutsidePolicy == BlairCdaOutsidePolicy.Plateau &&
              loadedCda.Exhaust.BlairCdaReverseMap is not null,
            "Blair Cda maps survive project JSON round-trip with policy");
    }
    finally { if (File.Exists(cdaPath)) File.Delete(cdaPath); }
    Console.WriteLine("PASS 2T physical domain: widened CR/reed/rich guards, 4T guard unchanged, rich atom conservation");
    return;
}
var example = TwoStrokeConfiguration.Example;
{
    var legacy = example with { FrictionModel = TwoStrokeFrictionModel.LegacyCoefficients };
    var blair = example with { FrictionModel = TwoStrokeFrictionModel.Blair1996 };
    const int rpm = 11500;
    double speed = 2 * example.Geometry.StrokeM * rpm / 60;
    Near(legacy.FrictionMepPa(8e6, speed, rpm),
        LossModels.FrictionMep(example.Friction, 8e6, speed), 1e-12, "2T legacy friction selector preserves historical coefficients");
    Near(blair.FrictionMepPa(8e6, speed, rpm), 105 * example.Geometry.StrokeM * rpm, 1e-10,
        "2T Blair 1996 friction correlation");
    Near(blair.FrictionMepPa(8e6, speed, rpm), 3150 * speed, 1e-10,
        "Blair correlation is equivalent to 3150 Pa per mean piston speed");
    Check(legacy.Revision != blair.Revision, "friction model selection is revisioned for provenance");
    string path = Path.Combine(Path.GetTempPath(), "dino2-blair-" + Guid.NewGuid().ToString("N") + ".dino2");
    try
    {
        TwoStrokeFiles.Save(path, new(blair, null));
        Check(TwoStrokeFiles.Load(path).Current.FrictionModel == TwoStrokeFrictionModel.Blair1996,
            "Blair friction selector persists in 2T project");
    }
    finally { if (File.Exists(path)) File.Delete(path); }
}
{
    // Synthetic leaf only: compare the reduced stiffness/frequency with Euler-Bernoulli cantilever references.
    var leaf = new ReedLeaf(.025, .018, .00025, 1200, 4.5e9, .04, .004, .0002);
    leaf.Validate();
    double ei = leaf.YoungModulusPa * leaf.SecondMomentM4;
    double force = .02;
    double staticDeflection = force * Math.Pow(leaf.LengthM, 3) / (3 * ei);
    Near(force / leaf.TipStiffnessNPerM, staticDeflection, 1e-15, "cantilever tip stiffness");
    double exactCantileverHz = Math.Pow(1.875104068711961, 2) * Math.Sqrt(ei /
        (leaf.DensityKgM3 * leaf.WidthM * leaf.ThicknessM * Math.Pow(leaf.LengthM, 4))) / (2 * Math.PI);
    Near(leaf.NaturalFrequencyHz, exactCantileverHz, exactCantileverHz * .015, "first cantilever mode");
    double equilibrium = force / leaf.TipStiffnessNPerM;
    var relaxed = ReedDynamics.Advance(leaf, new(0, 0), force / leaf.EffectivePressureAreaM2, 1.0);
    Near(relaxed.LiftM, equilibrium, equilibrium * .025, "damped static equilibrium");
    var impact = ReedDynamics.Advance(leaf, new(leaf.LimitM * .99, 2), 0, .001);
    Check(impact.LiftM <= leaf.LimitM && impact.LiftM >= 0, "reed stop non-penetration");
    Check(ReedDynamics.StoredEnergy(leaf, impact) <= ReedDynamics.StoredEnergy(leaf, new(leaf.LimitM * .99, 2)),
        "perfectly inelastic stop created mechanical energy");
    foreach (bool atStop in new[] { false, true })
    {
        double incomingVelocity = atStop ? 3 : -3;
        var resolved = ReedDynamics.ResolveImpact(leaf,
            new(atStop ? leaf.LimitM + 1e-8 : -1e-8, incomingVelocity), atStop);
        Near(resolved.ImpulseNs, leaf.ModalMassKg * 3, 1e-15, "unilateral impact impulse J=m Î”v");
        Near(resolved.EnergyLossJ, .5 * leaf.ModalMassKg * 9, 1e-15, "inelastic impact energy loss");
        Check(resolved.State.LiftM == (atStop ? leaf.LimitM : 0) && resolved.State.VelocityMps == 0,
            "seat and stop impacts resolve to nonpenetrating rest");
    }
    Near(ReedDynamics.FirstContactFraction(leaf, 3e-6, -1e-6), .75, 1e-15,
        "seat event fraction from a common trial candidate");
    Near(ReedDynamics.FirstContactFraction(leaf, leaf.LimitM - 3e-6, leaf.LimitM + 1e-6), .75, 1e-15,
        "stop event fraction from the same trial candidate");
    Check(ReedDynamics.FirstContactFraction(leaf, 1e-12, -1e-2) is > 0 and < 1e-9,
        "near-grazing event retains its small positive root fraction");
    Console.WriteLine($"PASS synthetic cantilever leaf: k={leaf.TipStiffnessNPerM:R} N/m f1={leaf.NaturalFrequencyHz:R} Hz");
}
TwoStrokeMapPortsChecks();
TransferDuctConservationChecks();
TransferPressureChecks();
TransferOpposingBranchChecks();
TransferFaceContractChecks();
TransferTimingChecks();
ScavengingZonesChecks();
ScavengingMergeIsolationChecks();
TwoStrokeStateLabelChecks();
AcousticModelsChecks();
RadiationLoadChecks();
RadiatingDuctChecks();
CellWallEnergyChecks();
CycleAndersonChecks();
ScientificCompatibilityChecks();
BudgetCounterExportChecks();
DistributedReedWorkChecks();
if (args is ["--stage15-local"]) return;
var config = example with { Speeds = new(5000, 5000, 1) };
var definition = new TwoStrokeStudyDefinition(config, [new(TwoStrokeParameter.DiffuserLength, 250, 290, 40)],
    new(ObjectiveKind.PeakTorque));
if (args is ["--stage7", var campaign])
{
    Stage7Campaign.Run(campaign);
    return;
}

if (args.Contains("--stage7-profile"))
{
    Console.WriteLine("model,run,rpm,total_ms,duct_prepare_ms,interface_ms,duct_balance_ms,cylinder_ms,crankcase_ms,evaluations,cycles,steps,shaft_w,allocated");
    double Ms(long ticks) => TwoStrokeProfile.Milliseconds(ticks);
    var profileBase = config with { Numerics = config.Numerics with { Exterior = ExteriorBoundary.PressureReservoir } };
    var profiles = new[]
    {
        ("un-zoned", profileBase),
        ("perfect-displacement", profileBase with { ScavengingReference = new ScavengingReference(
            ScavengingReferenceModel.PerfectDisplacement, MaximumSr: 1.8) })
    };
    foreach (var (model, profileConfig) in profiles)
    for (int i = 0; i < 4; i++)
    {
        long alloc = GC.GetAllocatedBytesForCurrentThread();
        var (point, profile) = TwoStrokeSimulator.ProfileOperatingPoint(profileConfig, 5000);
        Console.WriteLine($"{model},{i},{point.Rpm},{Ms(profile.Total):F3},{Ms(profile.DuctPreparation):F3},{Ms(profile.InterfaceFlux):F3},{Ms(profile.DuctBalance):F3},{Ms(profile.CylinderThermo):F3},{Ms(profile.CrankcaseThermo):F3},{profile.Evaluations},{point.Cycles},{point.TotalAcceptedSteps},{point.ShaftPowerW:R},{GC.GetAllocatedBytesForCurrentThread() - alloc}");
    }
    return;
}

if (args.Contains("--sensitivity"))
{
    var cases = new (string label, TwoStrokeConfiguration caseConfig)[]
    {
        ("reference", config),
        ("case_160cm3", config with { CrankcaseMinimumM3 = .000160 }),
        ("reed_700N_m", config with { Reed = config.Reed with { StiffnessNPerM = 700 } }),
        ("exhaust_roof_30mm", config with { Exhaust = config.Exhaust with { RoofM = .030 } }),
        ("transfer_throat_450mm2", config with { Transfer = config.Transfer with { ThroatM2 = .000450 } }),
        ("compression_11.5", config with { Geometry = config.Geometry with { CompressionRatio = 11.5 } }),
        ("fresh_extraction_0.75", config with { FreshExtractionRatio = .75 }),
        ("periodic_tol_1e-5", config with { Numerics = config.Numerics with { PeriodicTolerance = 1e-5 } })
    };
    Console.WriteLine("case,shaft_w,torque_nm,trapped_mg,delivery_ratio,scavenging,periodic_error,cycles");
    foreach (var (label, caseConfig) in cases)
    {
        var p = TwoStrokeSimulator.Simulate(caseConfig, 5000, false);
        Balance(p);
        Console.WriteLine($"{label},{p.ShaftPowerW:R},{p.ShaftTorqueNm:R},{p.FreshTrappedKg * 1e6:R},{p.DeliveryRatio:R},{p.ScavengingEfficiency:R},{p.PeriodicError:R},{p.Cycles}");
    }
    return;
}

if (args.Contains("--benchmark"))
{
    var study = TwoStrokeStudy.Create(definition);
    Console.WriteLine($"logical_cpus={Environment.ProcessorCount}; runtime={Environment.Version}");
    var rpmInput = example;
    var serialTimer = Stopwatch.StartNew();
    var serial = TwoStrokeSimulator.Sweep(rpmInput, false);
    Console.WriteLine($"rpm_serial_ms={serialTimer.Elapsed.TotalMilliseconds:F2}; all_periodic={serial.Complete}");
    serialTimer.Restart();
    var parallel = new TwoStrokePoint[serial.Runs.Count];
    Parallel.For(0, parallel.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 },
        i => parallel[i] = TwoStrokeSimulator.Simulate(rpmInput, serial.Runs[i].Rpm, false));
    Console.WriteLine($"rpm_three_workers_ms={serialTimer.Elapsed.TotalMilliseconds:F2}; working_set={Process.GetCurrentProcess().WorkingSet64}");
    for (int i = 0; i < parallel.Length; i++)
        Near(parallel[i].ShaftPowerW, serial.Runs[i].Point!.ShaftPowerW, 0, "parallel RPM reproducibility");
    TwoStrokeStudyRun? reference = null;
    foreach (int workers in new[] { 1, 2, 4 })
    {
        var run = study.Run(workers);
        Console.WriteLine($"workers={workers}; study_ms={run.Milliseconds:F2}; process_working_set={Process.GetCurrentProcess().WorkingSet64}");
        foreach (var row in run.Evaluations)
        {
            var point = row.Sweep?.Runs.Single().Point;
            Console.WriteLine($"id={row.Id}; status={row.Status}; ms={row.Milliseconds:F2}; shaft_w={point?.ShaftPowerW:F6}; steps={point?.Steps}; total_steps={point?.TotalAcceptedSteps}; rejected={point?.TotalRejectedSteps}; cycles={point?.Cycles}; trap_kg={point?.FreshTrappedKg:E7}");
            if (reference is not null)
                Near(reference.Evaluations[row.Id].Sweep!.Runs[0].Point!.ShaftPowerW, point!.ShaftPowerW, 0, "parallel reproducibility");
        }
        reference ??= run;
    }
    var twoAxis = TwoStrokeStudy.Create(definition with
    {
        Axes = [.. definition.Axes, new(TwoStrokeParameter.SparkAdvance, 19, 21, 2)]
    });
    var grid = twoAxis.Run(2);
    Console.WriteLine($"two_axes_ms={grid.Milliseconds:F2}; curves={grid.Evaluations.Count}; converged={grid.Evaluations.Count(r => r.Status == StudyStatus.Completed)}; allocated_bytes_total={GC.GetTotalAllocatedBytes(true)}; peak_working_set={Process.GetCurrentProcess().PeakWorkingSet64}");
    foreach (var row in grid.Evaluations)
        Console.WriteLine($"grid_id={row.Id}; shaft_w={row.Sweep?.Runs[0].Point?.ShaftPowerW:G10}; ms={row.Milliseconds:F2}");
    var result = study.Verify(reference!, 2, 0, progress: new Immediate<string>(Console.WriteLine));
    Console.WriteLine($"verification={result.Verdict}; ms={result.Milliseconds:F2}; band_nm={result.ObservedBand:G9}");
    foreach (var level in result.Levels) Console.WriteLine(level);
    foreach (var (scheme, scale, temporal, equilibrium) in new[]
    {
        (DuctScheme.FirstOrder, 1, 1.0, true), (DuctScheme.Muscl, 1, .5, true),
        (DuctScheme.Muscl, 1, 1.0, false)
    })
    {
        var merged = TwoStrokeStudy.Refine(config, scale);
        merged = merged with
        {
            Combustion = merged.Combustion with { ProductEquilibrium = equilibrium },
            Numerics = merged.Numerics with { Scheme = scheme, Courant = merged.Numerics.Courant * temporal, MaximumStepDeg = merged.Numerics.MaximumStepDeg * temporal }
        };
        var timer = Stopwatch.StartNew();
        var p = TwoStrokeSimulator.Simulate(merged, 5000, false);
        Console.WriteLine($"scheme={scheme}; scale={scale}; time_factor={temporal}; equilibrium={equilibrium}; shaft_w={p.ShaftPowerW:F6}; peak_k={p.PeakTemperatureK:F4}; fresh_kg={p.FreshTrappedKg:E7}; cycles={p.Cycles}; ms={timer.Elapsed.TotalMilliseconds:F2}");
    }
    return;
}

var g = config.Geometry;
Near(TwoStrokeGeometry.Travel(g, 0), 0, 1e-15, "TDC travel");
Near(TwoStrokeGeometry.Travel(g, 180), g.StrokeM, 1e-15, "BDC travel");
Near(TwoStrokeGeometry.CrankcaseVolume(g, config.CrankcaseMinimumM3, 180), config.CrankcaseMinimumM3, 1e-15, "minimum case");
Near(config.PrimaryCompressionRatio, TwoStrokeGeometry.CrankcaseVolume(g, config.CrankcaseMinimumM3, 0) / config.CrankcaseMinimumM3, 1e-12, "primary ratio");
Check(config.TrappedCompressionRatio < g.CompressionRatio, "trapped compression");
double evo = config.Exhaust.Opening(g);
Near(config.Exhaust.RoofM, TwoStrokeGeometry.Travel(g, evo), 1e-13, "opening");
Near(config.Exhaust.Area(TwoStrokeGeometry.Travel(g, 360 - evo)), 0, 1e-15, "closing");
Near(config.Transfer.Area(config.Transfer.RoofM + .002), config.Transfer.Cd * config.Transfer.WidthM * .002, 1e-15, "window area");
Near(config.Exhaust.Area(2), config.Exhaust.Cd * Math.Min(config.Exhaust.ThroatM2, config.Exhaust.WidthM * config.Exhaust.HeightM), 1e-15, "saturated area");
{
    var height = config.Transfer.HeightM;
    var halfWidth = config.Transfer.WidthM;
    var triangle = config.Transfer with
    {
        WidthProfile = [new(0, 0), new(height / 2, halfWidth), new(height, 0)],
        WidthProfileSource = "synthetic-triangle.csv", WidthProfileSha256 = new string('c', 64)
    };
    Near(triangle.GeometricOpeningArea(config.Transfer.RoofM + height), halfWidth * height / 2, 1e-15,
        "analytic triangular port area");
    Near(triangle.Area(config.Transfer.RoofM + height / 2), config.Transfer.Cd * halfWidth * height / 4, 1e-15,
        "partial contour integration");
    Near(triangle.Area(config.Transfer.RoofM), 0, 0, "contour closure");
    var rectangle = config.Transfer with
    {
        WidthProfile = [new(0, halfWidth), new(height, halfWidth)],
        WidthProfileSource = "synthetic-rectangle.csv", WidthProfileSha256 = new string('d', 64)
    };
    Near(rectangle.Area(config.Transfer.RoofM + height / 3), config.Transfer.Cd * halfWidth * height / 3, 1e-15,
        "rectangular contour matches historical width law");
    string csv = Path.Combine(Path.GetTempPath(), "dino2-port-width-" + Guid.NewGuid().ToString("N") + ".csv");
    try
    {
        File.WriteAllText(csv, $"height_mm,width_mm\n0,0\n{height * 500}, {halfWidth * 1000:R}\n{height * 1000:R},0\n");
        var imported = PistonPortWidthProfileFile.Load(csv, height, halfWidth);
        Check(imported.Points.SequenceEqual(triangle.WidthProfile!) && imported.Sha256.Length == 64,
            "CSV contour import and hash");
    }
    finally { File.Delete(csv); }
}
Near(config.Reed.EffectiveArea(-10000), 0, 0, "reed reverse");
Near(config.Reed.EffectiveArea(config.Reed.OpeningPressurePa), 0, 0, "reed crack");
double lift = config.Reed.ThroatM2 * 1000 / config.Reed.StiffnessNPerM;
Near(config.Reed.EffectiveArea(1000 + config.Reed.OpeningPressurePa), config.Reed.Cd * config.Reed.PerimeterM * lift, 1e-16, "reed static");
SegmentedMesh(config.Expansion);
ExpansionReflection();
Stage7Campaign.CheckAnalyticLimits();

var watch = Stopwatch.StartNew();
var pointA = TwoStrokeSimulator.Simulate(config, 5000);
Console.WriteLine($"2T reference {watch.Elapsed.TotalMilliseconds:F1} ms, {pointA.Cycles} cycles, {pointA.Steps} steps, {pointA.ShaftPowerW:G10} W.");
Check(pointA.PeriodicError <= config.Numerics.PeriodicTolerance && pointA.Cycles > 3, "periodic");
Check(pointA.Trace.Count > 250 && pointA.Trace.Zip(pointA.Trace.Skip(1)).All(x => x.First.AngleDeg < x.Second.AngleDeg), "trace sorted");
{
    var tracePoint = pointA with
    {
        Trace = [pointA.Trace[0] with
        {
            ExhaustMapCd = .17,
            ExhaustMapMassResidualKgPerS = 2e-12,
            ExhaustMapCapacityLimited = true,
            ReedSeatImpulseNs = 1.25e-5,
            ReedStopImpulseNs = 2.5e-5
        }]
    };
    string csvPath = Path.GetTempFileName();
    try
    {
        TwoStrokeFiles.ExportTrace(csvPath, tracePoint);
        var csvRows = File.ReadAllLines(csvPath);
        var headings = csvRows[0].Split(',');
        var values = csvRows[1].Split(',');
        string Value(string name) => values[Array.IndexOf(headings, name)];
        Check(headings.Contains("exhaust_map_capacity_limited") && Value("exhaust_map_cd") == "0.17" &&
            Value("exhaust_map_mass_residual_kg_s") == "2E-12" && Value("exhaust_map_capacity_limited") == "True" &&
            Value("reed_seat_impulse_ns") == "1.25E-05" && Value("reed_stop_impulse_ns") == "2.5E-05",
            "2T mapped Cd and structural event diagnostics are traceable in CSV export");
    }
    finally { File.Delete(csvPath); }
}
{
    var height = config.Transfer.HeightM;
    var port = config.Transfer with
    {
        WidthProfile = [new(0, 0), new(height / 2, config.Transfer.WidthM), new(height, 0)],
        WidthProfileSource = "synthetic-area-time.csv", WidthProfileSha256 = new string('f', 64)
    };
    var profiled = TwoStrokeSimulator.Simulate(config with { Transfer = port }, 5000, false);
    Check(double.IsFinite(profiled.ShaftPowerW) && Math.Abs(profiled.ShaftPowerW - pointA.ShaftPowerW) > .1,
        "contour geometry changes a complete 2T cycle");
    Console.WriteLine($"PORT CONTOUR 2T 5000 RPM reference={pointA.ShaftPowerW:F5} W profile={profiled.ShaftPowerW:F5} W · synthetic verification, not experiment");
    var profiledConfiguration = config with { Transfer = port };
    var profiledSweep = new TwoStrokeSweep(profiledConfiguration,
        [new(5000, profiled, null, TwoStrokeRunStatus.Periodic)]);
    string contourProject = Path.Combine(Path.GetTempPath(), "dino2-contour-project-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        TwoStrokeFiles.Save(contourProject, new(profiledConfiguration, null, profiledSweep));
        var restored = TwoStrokeFiles.Load(contourProject);
        Check(restored.Current == profiledConfiguration && restored.CurrentResult!.Configuration == profiledConfiguration,
            "profiled port project and matching result survive integrity round trip");
    }
    finally { File.Delete(contourProject); }
}
Check(pointA.Trace.All(s => s.ReedKgPerS >= -1e-12 && s.FreshCylinderKg >= -1e-12 &&
    s.FreshCylinderKg <= s.CylinderMassKg + 1e-12), "admissible marker and reed");
Check(pointA.Trace.Any(s => s.ReedKgPerS > 0) && pointA.Trace.Any(s => s.TransferKgPerS > 0) &&
    pointA.Trace.Any(s => s.ExhaustOutKgPerS < 0) && pointA.Trace.Any(s => s.ExhaustOutKgPerS > 0), "aerodynamic exchange");
Check(pointA.PeakTemperatureK > 1800 && pointA.FuelBurnedKg > 0, "firing");
Check(pointA.FreshTrappedKg > 0 && pointA.FreshExhaustOutKg > 0 && pointA.ResidualMassKg > 0, "scavenging");
Near(pointA.FreshTrappedKg, pointA.FreshDeliveredKg + pointA.FreshExhaustReturnKg -
    pointA.FreshTransferReturnKg - pointA.FreshExhaustOutKg, 1e-13, "scavenging accounting");
Near(pointA.ShaftPowerW, pointA.ShaftTorqueNm * 2 * Math.PI * pointA.Rpm / 60, 1e-10, "one revolution per cycle");
Balance(pointA);
var energy = pointA.CycleEnergy ?? throw new Exception("Cycle energy missing");
Near(energy.SensibleClosureJ, pointA.Balance.EnergyJ, 1e-9, "sensible and formation-inclusive conservation agree");
Near(energy.FuelAdmittedKg - energy.FuelIntakeReturnedKg, pointA.FuelMassKg, 1e-13, "bidirectional fuel quadrature");
Near(energy.IntakeChemicalNetJ - energy.TailChemicalNetJ - energy.ChemicalPotentialChangeJ,
    energy.FrozenChemicalReleaseJ, 1e-9, "chemical potential and frozen chemistry agree");
Near(energy.MechanicalConstantJ + energy.MechanicalPressureJ + energy.MechanicalLinearJ + energy.MechanicalQuadraticJ,
    (pointA.IndicatedPowerW - pointA.ShaftPowerW) * 60 / pointA.Rpm, 1e-10, "FMEP terms sum to shaft loss");
Check(energy.FreshFuelExhaustedKg > energy.FreshFuelExhaustReturnedKg &&
    energy.OxygenAtIgnitionKg > 0 && energy.FuelAtIgnitionKg >= pointA.FuelBurnedKg, "fresh fuel and ignition inventory");
{
    var geometry = config.Geometry;
    var tdc = SliderCrank.At(geometry, 0);
    double area = geometry.DisplacementM3 / geometry.StrokeM;
    var walls = new TwoStrokeChamberWalls(area, area, tdc.WettedAreaM2 - 2 * area, 440, 440, 440);
    foreach (double angle in new[] { 0d, 90d, 180d, 270d })
    {
        var position = SliderCrank.At(geometry, angle);
        Near(walls.AreaTemperatureDifference(geometry.BoreM, (position.VolumeM3 - tdc.VolumeM3) / area, 1000),
            position.WettedAreaM2 * (1000 - 440), 1e-14, "legacy wall limit at equal temperatures and areas");
    }
}
Near(pointA.FreshAccountingResidualKg, 0, 1e-13, "net fresh accounting");
Near(pointA.DeliveryRatio * pointA.TrappingPerTransferDelivery!.Value, pointA.ChargingEfficiency, 1e-13, "charge and delivery identity");
var pointRepeat = TwoStrokeSimulator.Simulate(config with { Numerics = config.Numerics with { MaximumStepAttempts = 2_000_001 } }, 5000, false);
Check(pointA with { Trace = pointRepeat.Trace } == pointRepeat, "deterministic point including all diagnostics");
var variant = config with { Expansion = config.Expansion with { DiffuserM = .29, Cells = 33 }, FreshExtractionRatio = .75 };
var pointB = TwoStrokeSimulator.Simulate(variant, 5000, false);
Check(Math.Abs(pointB.FreshTrappedKg - pointA.FreshTrappedKg) > 1e-8, "geometry plus nonuniform exhaust sampling");
Balance(pointB);
var motored = config with { Combustion = config.Combustion with { BurnFraction = 0 } };
var cold = TwoStrokeSimulator.Simulate(motored, 5000, false);
Check(cold.FuelBurnedKg == 0 && cold.PeakTemperatureK < pointA.PeakTemperatureK && cold.ShaftPowerW < 0 && cold.BsfcGPerKwh is null, "motored limit");
Balance(cold);

var failure = TwoStrokeSimulator.Sweep(config with { Numerics = config.Numerics with { MaximumCycles = 3 } });
Check(!failure.Complete && failure.Runs[0].Status == TwoStrokeRunStatus.NonConverged &&
    failure.Runs[0].Point is null && failure.Runs[0].Convergence is { Cycles: 3, Residual: > 0, PreviousResidual: > 0 },
    "nonconvergence diagnostic and unpublished power");
var workLimitedConfiguration = config with { Numerics = config.Numerics with { MaximumStepAttempts = 1 } };
var workLimited = TwoStrokeSimulator.Sweep(workLimitedConfiguration, false);
Check(workLimited.Runs[0].Status == TwoStrokeRunStatus.WorkBudgetExceeded &&
    workLimited.Runs[0].RestartState is { CompletedCycles: 0, StepAttempts: 1 },
    "configurable work budget returns a complete EVO restart and distinct status");
var resumed = TwoStrokeSimulator.Resume(config, workLimited.Runs[0].RestartState!, false);
Near(resumed.Point!.ShaftPowerW, pointA.ShaftPowerW, 1e-8, "resume from EVO preserves P(x) when only the work budget changes");
var incompatibleRestart = config with { Thermal = config.Thermal with { WallTemperatureK = config.Thermal.WallTemperatureK + 1 } };
try { _ = TwoStrokeSimulator.Resume(incompatibleRestart, workLimited.Runs[0].RestartState!, false); throw new Exception("incompatible restart accepted"); }
catch (ArgumentException) { Console.WriteLine("PASS incompatible physical restart rejected"); }
var invalidOperatingPoint = config with { Speeds = new(5000, 10000, 5000),
    Combustion = config.Combustion with { DurationS = .002 } };
var partialDomain = TwoStrokeSimulator.Sweep(invalidOperatingPoint, false);
Check(partialDomain.Runs[0].Status == TwoStrokeRunStatus.Periodic &&
    partialDomain.Runs[1].Status == TwoStrokeRunStatus.OutsideDomain && partialDomain.Runs[1].Point is null &&
    !partialDomain.Complete, "out-of-domain RPM preserves adjacent periodic result");
var plan = TwoStrokeStudy.Create(definition with { Axes = [.. definition.Axes, new(TwoStrokeParameter.SparkAdvance, 19, 20, 1)] });
Check(plan.Variants.Count == 5 && plan.Variants[4].Configuration.Combustion.AdvanceDeg == 20 &&
    config.Expansion.DiffuserM == .27 && config.Combustion.AdvanceDeg == 19, "Cartesian and immutable baseline");
var invalidStudy = TwoStrokeStudy.Create(definition with { Base = config with { Numerics = config.Numerics with { MaximumCycles = 3 } },
    Axes = [new(TwoStrokeParameter.SparkAdvance, 19, 60, 41)] });
var failedStudy = invalidStudy.Run();
var rows = failedStudy.Evaluations;
Check(rows[0].Status == StudyStatus.NonConverged && rows[1].Milliseconds == 0 && rows[2].Status == StudyStatus.Inadmissible, "isolation and deduplication");
using var cancel = new CancellationTokenSource();
cancel.Cancel();
Check(plan.Run(token: cancel.Token).Cancelled, "study cancellation");
Check(StudyVerification.Classify([new(1, 3, 1, 2, null, null, null), new(2, 3, 1, 2, null, null, null), new(4, 3, 1, 2, null, null, null)]).Verdict == StudyVerdict.Superior, "independent classification");
var synthetic = new StudyPoint(6000, 1200, 1000, 1, .5, .000001, 12, 3e6, 2450, 8, 1e-6, 0, 0);
Near(new StudyObjective(ObjectiveKind.MinimumBsfc).Evaluate([synthetic], revolutionsPerCycle: 1).Score!.Value, 360, 1e-10, "2T BSFC scoring");

string temporary = Path.Combine(Path.GetTempPath(), $"dino2-two-stroke-{Guid.NewGuid():N}");
Directory.CreateDirectory(temporary);
try
{
    var first = new TwoStrokeSweep(config, [new(5000, pointA, null, TwoStrokeRunStatus.Periodic)], config.Revision)
        { Provenance = ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, config.Revision) };
    var second = new TwoStrokeSweep(variant, [new(5000, pointB, null, TwoStrokeRunStatus.Periodic)], variant.Revision)
        { Provenance = ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, variant.Revision) };
    string path = Path.Combine(temporary, "test.json");
    TwoStrokeFiles.Save(path, new(variant, config, second, first));
    var reloaded = TwoStrokeFiles.Load(path);
    Check(reloaded.Current == variant && reloaded.Original == config &&
        reloaded.OriginalResult!.Runs[0].Point!.Trace.SequenceEqual(pointA.Trace), "project round trip");
    string restartPath = Path.Combine(temporary, "restart.json");
    TwoStrokeFiles.Save(restartPath, new(workLimitedConfiguration, null, workLimited));
    var persistedRestart = TwoStrokeFiles.Load(restartPath).CurrentResult!.Runs.Single().RestartState!;
    Check(persistedRestart.IsCompatible(config, 5000) && persistedRestart.CompletedCycles == 0 &&
        persistedRestart.StepAttempts == 1, "work-budget EVO restart persists with physical configuration signature");
    string restartStatePath = Path.Combine(temporary, "restart-state.json");
    TwoStrokeFiles.SaveRestart(restartStatePath, persistedRestart);
    Check(TwoStrokeFiles.LoadRestart(restartStatePath).IsCompatible(config, 5000),
        "CLI restart sidecar round trip");
    var profiled = config with { Transfer = config.Transfer with
    {
        WidthProfile = [new(0, 0), new(config.Transfer.HeightM, config.Transfer.WidthM)],
        WidthProfileSource = "synthetic-contour.csv", WidthProfileSha256 = new string('e', 64)
    } };
    string profiledPath = Path.Combine(temporary, "profiled.json");
    TwoStrokeFiles.Save(profiledPath, new(profiled, null));
    var restoredProfile = TwoStrokeFiles.Load(profiledPath).Current.Transfer;
    Check(restoredProfile.WidthProfile!.SequenceEqual(profiled.Transfer.WidthProfile!) &&
        restoredProfile.WidthProfileSha256 == profiled.Transfer.WidthProfileSha256, "contour profile persistence and integrity");
    var edited = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
    var editedPoint = edited["project"]!["currentResult"]!["runs"]![0]!["point"]!;
    editedPoint["peakPressurePa"] = pointB.PeakPressurePa + 100;
    string editedFile = Path.Combine(temporary, "tamper.json");
    File.WriteAllText(editedFile, edited.ToJsonString());
    try { TwoStrokeFiles.Load(editedFile); throw new Exception("Digest alterado aceptado."); }
    catch (InvalidDataException ex) when (ex.Message.Contains("SHA-256", StringComparison.Ordinal)) { }
    edited["format"] = "dino2-two-stroke-project-v1";
    edited.AsObject().Remove("integrity");
    editedPoint["shaftPowerW"] = pointB.IndicatedPowerW * 32;
    File.WriteAllText(editedFile, edited.ToJsonString());
    try { TwoStrokeFiles.Load(editedFile); throw new Exception("Potencia incoherente aceptada."); }
    catch (InvalidDataException ex) when (ex.Message.Contains("deben corresponder", StringComparison.Ordinal)) { }
    TwoStrokeFiles.ExportComparison(Path.Combine(temporary, "compare.csv"), first, second);
    TwoStrokeFiles.Export(Path.Combine(temporary, "curve.csv"), first);
    TwoStrokeFiles.ExportTrace(Path.Combine(temporary, "trace.csv"), pointA);
    Check(File.ReadLines(Path.Combine(temporary, "compare.csv")).Count() == 4, "comparison export retains both provenance stamps");
    Check(File.ReadLines(Path.Combine(temporary, "trace.csv")).Count() == pointA.Trace.Count + 1, "trace export");
    string partial = Path.Combine(temporary, "partial.json");
    TwoStrokeFiles.Save(partial, new(invalidOperatingPoint, null, partialDomain));
    var replay = TwoStrokeFiles.Load(partial).CurrentResult!;
    Check(replay.NumericalRevision == TwoStrokeConfiguration.NumericalRevision &&
        replay.Provenance is { ResultSchema: 1 } stamp && stamp.Build.Length > 0 &&
        replay.Runs[0].Convergence is { } replayDiagnostic && partialDomain.Runs[0].Convergence is { } sourceDiagnostic &&
        replayDiagnostic.Cycles == sourceDiagnostic.Cycles && replayDiagnostic.History.SequenceEqual(sourceDiagnostic.History) &&
        replay.Runs[1].Status == TwoStrokeRunStatus.OutsideDomain, "partial RPM persistence and numerical revision");
    string partialCsv = Path.Combine(temporary, "partial.csv");
    TwoStrokeFiles.Export(partialCsv, replay);
    using var csv = new Microsoft.VisualBasic.FileIO.TextFieldParser(partialCsv);
    csv.SetDelimiters(",");
    var header = csv.ReadFields()!;
    var successfulRow = csv.ReadFields()!;
    var unavailableRow = csv.ReadFields()!;
    Check(header.Length == successfulRow.Length && header.Length == unavailableRow.Length &&
        unavailableRow[Array.IndexOf(header, "status")] == "OutsideDomain" &&
        unavailableRow[Array.IndexOf(header, "p_shaft_w")] == "", "complete schema for failed RPM rows");
    var studyPath = Path.Combine(temporary, "study.json");
    TwoStrokeFiles.SaveStudy(studyPath, failedStudy);
    var restored = TwoStrokeFiles.LoadStudy(studyPath);
    Check(restored.Definition.Base == failedStudy.Definition.Base &&
        restored.Definition.Axes.SequenceEqual(failedStudy.Definition.Axes) &&
        restored.Evaluations.Select(row => row.Status).SequenceEqual(rows.Select(row => row.Status)), "study round trip");
    var studyCsv = Path.Combine(temporary, "study.csv");
    TwoStrokeFiles.ExportStudy(studyCsv, restored);
    Check(File.ReadLines(studyCsv).Count() == 4, "study CSV with rejected and unsteady cases");

    // --- Dino2 1.2: admisión por pistón ---
    var pistonPort = new PistonPort(0.048, 0.010, 0.028, 0.00028, 0.72);
    var pistonIntake = new PistonIntake(pistonPort, SkirtLengthM: 0.030, ReverseCd: 0.65);
    // ventana centrada en el PMS: abierta en PMS, cerrada en PMI (falda cubre)
    Check(pistonIntake.GeometricAreaM2(0) > 0, "piston intake open at TDC");
    Check(pistonIntake.GeometricAreaM2(TwoStrokeConfiguration.RecoveryExample.Geometry.StrokeM) == 0, "piston intake closed at BDC");
    var pistonConfig = TwoStrokeConfiguration.RecoveryExample with
    { Speeds = new(5000, 5000, 1), PistonIntake = pistonIntake };
    pistonConfig.Validate();
    var pistonPoint = TwoStrokeSimulator.Simulate(pistonConfig, 5000, trace: true);
    Check(double.IsFinite(pistonPoint.ShaftPowerW) && pistonPoint.PeriodicError < 5e-5, "piston intake periodic at 5000 rpm");
    Check(pistonPoint.Trace.Any(s => s.ReedKgPerS > 0), "piston intake admits charge");
    bool hybridRejected = false;
    try { (pistonConfig with { RotaryIntake = new RotaryIntake(0, 180, 0.01, 0.03, 40, 0.7, 0.7) }).Validate(); }
    catch (ArgumentException) { hybridRejected = true; }
    Check(hybridRejected, "piston+rotary hybrid must be rejected");
    bool dynamicHybridRejected = false;
    try { (pistonConfig with { Reed = pistonConfig.Reed with { DynamicLeaf = new ReedLeaf(0.04, 0.02, 0.0004, 1850, 21.5e9, 0.05, 0.006, 0.0002) } }).Validate(); }
    catch (ArgumentException) { dynamicHybridRejected = true; }
    Check(dynamicHybridRejected, "piston+dynamic reed hybrid must be rejected");

    // --- Dino2 1.2: combustión turbulenta reducida (experimental) ---
    var turbConfig = TwoStrokeConfiguration.RecoveryExample with
    { Speeds = new(5000, 5000, 1), TurbulentCombustion = new TwoStrokeTurbulentCombustion(1.5) };
    var turbPoint = TwoStrokeSimulator.Simulate(turbConfig, 5000, trace: true);
    Check(double.IsFinite(turbPoint.ShaftPowerW) && turbPoint.PeriodicError < 5e-5, "turbulent burn periodic at 5000 rpm");
    Check(turbPoint.CombustionPhases is { } phases && double.IsFinite(phases.Ca50DegAtdc)
        && phases.Ca10DegAtdc < phases.Ca50DegAtdc && phases.Ca50DegAtdc < phases.Ca90DegAtdc,
        "turbulent burn CA10<CA50<CA90 finite");
    Check(turbPoint.PeakPressurePa > 0 && turbPoint.PeakPressurePa < 3e7, "turbulent burn peak pressure physical");
    var wiebePoint = TwoStrokeSimulator.Simulate(TwoStrokeConfiguration.RecoveryExample with { Speeds = new(5000, 5000, 1) }, 5000, trace: true);
    Check(Math.Abs(turbPoint.ShaftPowerW - wiebePoint.ShaftPowerW) > 1, "turbulent duration actually changes the cycle vs nominal Wiebe duration");
}
finally { Directory.Delete(temporary, true); }
Console.WriteLine("2T: geometry, mesh, reed, conservation, scavenging, periodicity, determinism, variants, limits, storage and CSV passed.");

string? Option(string name)
{
    int index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static void SegmentedMesh(ExpansionChamber expansion)
{
    var gas = new GasEquation(1);
    var mesh = new DuctMesh(new(expansion.LengthM, expansion.StingerDiameterM, expansion.InletDiameterM, expansion.Cells),
        gas, DuctScheme.Muscl, expansion.DiameterFromTail, expansion.MeshKnots());
    static double Frustum(double length, double a, double b) => Math.PI * length / 12 * (a * a + a * b + b * b);
    double apparent = Enumerable.Range(0, mesh.Cells).Sum(mesh.Volume);
    double expected = Frustum(expansion.HeaderM, expansion.InletDiameterM, expansion.InletDiameterM)
        + Frustum(expansion.DiffuserM, expansion.InletDiameterM, expansion.BellyDiameterM)
        + Frustum(expansion.BellyM, expansion.BellyDiameterM, expansion.BellyDiameterM)
        + Frustum(expansion.ConeM, expansion.BellyDiameterM, expansion.StingerDiameterM)
        + Frustum(expansion.StingerM, expansion.StingerDiameterM, expansion.StingerDiameterM);
    Near(apparent, expected, 1e-15, "segmented volume");
    var state = new double[mesh.Size];
    for (int i = 0; i < mesh.Cells; i++) gas.Encode(state.AsSpan(i * gas.Size, gas.Size), [1], 1e5, 300, 0, 0);
    var rates = new double[mesh.Size];
    var left = new double[gas.Size];
    var right = new double[gas.Size];
    left[gas.Momentum] = 1e5 * mesh.ReservoirArea;
    right[gas.Momentum] = 1e5 * mesh.ValveArea;
    mesh.Prepare(state);
    mesh.Rates(state, rates, left, right);
    Check(rates.All(v => Math.Abs(v) < 1e-7), "segmented hydrostatic balance");
}

static void TwoStrokeMapPortsChecks()
{
    var c = TwoStrokeConfiguration.RecoveryExample;
    var aggregateLow = c.Transfer with { DischargeMap = AggregateMap(.1) };
    var aggregateHigh = c.Transfer with { DischargeMap = AggregateMap(.9) };
    double aggregateTravel = c.Transfer.RoofM + .65 * c.Transfer.HeightM;
    Near(aggregateLow.Area(aggregateTravel, 200000, 100000, true),
        .1 * c.Transfer.GeometricArea(aggregateTravel), 1e-15, "aggregate transfer applies low Cd map");
    Near(aggregateHigh.Area(aggregateTravel, 200000, 100000, true),
        .9 * c.Transfer.GeometricArea(aggregateTravel), 1e-15, "aggregate transfer applies high Cd map");
    Near((c.Transfer with { DischargeMap = AggregateMap(0) }).Area(aggregateTravel, 200000, 100000, true),
        0, 0, "aggregate transfer reports covered Cd zero as zero area");
    bool aggregateCoverageRejected = false;
    try { _ = aggregateLow.Area(aggregateTravel, 1000000, 10000, true); }
    catch (ModelDomainException ex) { aggregateCoverageRejected = ex.Message.Contains("fuera de cobertura", StringComparison.Ordinal); }
    Check(aggregateCoverageRejected, "aggregate transfer rejects an uncovered map query as a model-domain result");
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    var forward = PortMap("forward", .16);
    var reverse = PortMap("reverse", .22);
    var port = c.Exhaust with { DischargeMap = forward, ReverseDischargeMap = reverse };
    var duct = TwoStrokeDuct.Exhaust(c, gas, null);
    double travel = port.RoofM + .65 * port.HeightM;
    var tube = new double[duct.Size];
    duct.Initialize(tube);
    var donor = new double[gas.Size];
    var fractions = TwoStrokeDuct.TailMixture(c);
    var chamber = gas.EncodeFace(donor, fractions, 185000, 410, 0, 0);
    var rate = new double[duct.Size];
    var outer = new double[gas.Size];
    var inner = new double[gas.Size];
    double dt = duct.Rates(tube, rate, chamber, donor, port.GeometricArea(travel), null, outer, inner,
        out double face, out _, out var trace, mappedPort: port, pistonTravelM: travel);
    Check(dt > 0 && face > 0 && trace is { FlowFromReservoir: true, MapCd: not null },
        "2T 1D exhaust map resolves a forward ports-v4 state");
    Near(trace!.Value.MapCd!.Value, .16, 2e-12, "2T forward exhaust map selection");
    double speciesMass = Enumerable.Range(0, gas.SpeciesCount).Sum(i => inner[i]);
    Near(speciesMass, trace.Value.ThroatMassKgPerS, Math.Abs(trace.Value.ThroatMassKgPerS) * 2e-8,
        "2T exhaust ports-v4 species mass equals accepted interface mass");
    Check(Math.Abs(trace.Value.MapMassResidualKgPerS ?? double.PositiveInfinity) < 1e-8 &&
        double.IsFinite(inner[gas.Energy]) && double.IsFinite(inner[gas.Momentum]),
        "2T map residual and conservative energy/momentum flux are finite");
    var certifiedConfiguration = c with { Numerics = c.Numerics with { CdPolicy = CdMapPolicy.Certified } };
    var certifiedDuct = TwoStrokeDuct.Exhaust(certifiedConfiguration, gas, null);
    bool exploratoryRejected = false;
    try
    {
        certifiedDuct.Rates(tube, rate, chamber, donor, port.GeometricArea(travel), null, outer, inner,
            out _, out _, out _, mappedPort: port, pistonTravelM: travel);
    }
    catch (ModelDomainException ex) { exploratoryRejected = ex.Message.Contains("sin certificado", StringComparison.Ordinal); }
    Check(exploratoryRejected, "certified Cd policy rejects a finite-scan branch with face and domain cause");

    var prescribed = PrescribedAreaMap();
    var prescribedPort = c.Exhaust with { DischargeMap = prescribed };
    Array.Clear(rate); Array.Clear(outer); Array.Clear(inner);
    certifiedDuct.Rates(tube, rate, chamber, donor, prescribedPort.GeometricArea(travel), null, outer, inner,
        out _, out _, out var prescribedTrace, mappedPort: prescribedPort, pistonTravelM: travel);
    Check(prescribedTrace is { MapUniquenessCertified: true },
        "certified Cd policy accepts the prescribed-area certificate with a public uniqueness flag");

    var scalarPort = prescribedPort with { DischargeMap = null, Cd = .5 };
    var constantArea = new DischargeMap(prescribed.Metadata,
        [new(0, .1, .5), new(0, 1, .5), new(1, .1, .5), new(1, 1, .5)]);
    foreach (double pressure in new[] { 75000.0, 160000.0 })
    {
        var scalarDonor = new double[gas.Size];
        var pressureState = gas.EncodeFace(scalarDonor, fractions, pressure, chamber.Temperature, 0, .27);
        var scalarFlux = new double[gas.Size];
        certifiedDuct.Rates(tube, rate, pressureState, scalarDonor, scalarPort.Area(travel), null, outer, scalarFlux,
            out _, out _, out _);
        var constantPort = scalarPort with { DischargeMap = constantArea };
        certifiedDuct.Rates(tube, rate, pressureState, scalarDonor, constantPort.GeometricArea(travel), null, outer, inner,
            out _, out _, out _, mappedPort: constantPort, pistonTravelM: travel);
        Check(scalarFlux.Zip(inner).All(pair => Math.Abs(pair.First - pair.Second) <= 1e-10 * Math.Max(1, Math.Abs(pair.First))),
            "constant prescribed area reproduces the scalar species, energy, momentum and tag flux");
    }

    var mappedRunConfiguration = c with
    {
        Exhaust = prescribedPort,
        FreshExtractionRatio = 1,
        Scavenging = new TwoStrokeScavenging(.00035) { ExhaustJetAccess = .6 },
        IndependentTransfers = new TransferDuctSet([
            new(new DuctGeometry(.12, .030, .026, 12), 1)
            {
                CrankcaseFace = c.Transfer with { PortsV4DischargeMap = prescribed },
                CylinderFace = c.Transfer with { PortsV4DischargeMap = prescribed }
            }]),
        Speeds = new(4000, 4000, 1),
        Numerics = c.Numerics with { CdPolicy = CdMapPolicy.Certified, MaximumCycles = 120, PeriodicTolerance = 2e-5 }
    };
    var mappedSweep = TwoStrokeSimulator.Sweep(mappedRunConfiguration, trace: true);
    var mappedRun = mappedSweep.Runs.Single();
    Check(mappedRun.Status == TwoStrokeRunStatus.Periodic && mappedRun.Point?.CdExposure is { Count: 3 },
        $"certified mapped exhaust and both transfer faces reach periodicity with public exposure trace: {mappedRun.Failure}");
    Console.WriteLine($"PASS integrated jet SOC + mapped exhaust/transfer faces: {mappedRun.Status}; cycles={mappedRun.Point!.Cycles}; " +
        $"jet_access={mappedRunConfiguration.Scavenging?.ExhaustJetAccess ?? 0:R}; mapped_exposure_faces={mappedRun.Point.CdExposure!.Count}");
    foreach (var exposure in mappedRun.Point!.CdExposure!)
        Check(exposure.PreperiodQueriedSeconds > 0 && exposure.PreperiodUncertifiedSeconds == 0 &&
            exposure.CycleQueriedSeconds > 0 && exposure.CycleUncertifiedSeconds == 0 &&
            exposure.CycleDeficitKg == 0 && exposure.CycleFlowExposureKg > 0 &&
            double.IsFinite(exposure.CycleMeanPhaseDeg),
            $"accepted-stage quadrature publishes certified {exposure.Face} flow exposure, deficit, time and cycle phase: " +
            $"pretime={exposure.PreperiodQueriedSeconds:R}, preflow={exposure.PreperiodFlowExposureKg:R}, " +
            $"time={exposure.CycleQueriedSeconds:R}, flow={exposure.CycleFlowExposureKg:R}, " +
            $"uncertified={exposure.PreperiodUncertifiedSeconds:R}/{exposure.CycleUncertifiedSeconds:R}, deficit={exposure.CycleDeficitKg:R}");
    string exposureDirectory = Path.Combine(Path.GetTempPath(), $"dino2-cd-exposure-{Guid.NewGuid():N}");
    Directory.CreateDirectory(exposureDirectory);
    try
    {
        string projectPath = Path.Combine(exposureDirectory, "mapped.json");
        TwoStrokeFiles.Save(projectPath, new(mappedRunConfiguration, null, mappedSweep));
        var restored = TwoStrokeFiles.Load(projectPath);
        Check(restored.Current == mappedRunConfiguration &&
            restored.CurrentResult!.Runs.Single().Point!.CdExposure!.SequenceEqual(mappedRun.Point!.CdExposure!),
            "certified per-face preperiod/cycle exposure persists with the result integrity signature");
        string exportPath = Path.Combine(exposureDirectory, "mapped.csv");
        TwoStrokeFiles.Export(exportPath, mappedSweep);
        using var fields = new Microsoft.VisualBasic.FileIO.TextFieldParser(exportPath);
        fields.SetDelimiters(",");
        var header = fields.ReadFields()!;
        var row = fields.ReadFields()!;
        var exportedExposure = System.Text.Json.JsonSerializer.Deserialize<TwoStrokeCdExposure[]>(
            row[Array.IndexOf(header, "cd_exposure_json")], new System.Text.Json.JsonSerializerOptions
            { PropertyNameCaseInsensitive = true });
        Check(exportedExposure?.Select(e => e.Face).Order().SequenceEqual(
            new[] { "exhaust", "transfer[1].crankcase", "transfer[1].cylinder" }.Order()) == true,
            "summary CSV retains every certified mapped face's exposure JSON");
        string tracePath = Path.Combine(exposureDirectory, "trace.csv");
        TwoStrokeFiles.ExportTrace(tracePath, mappedRun.Point!);
        using var traceFields = new Microsoft.VisualBasic.FileIO.TextFieldParser(tracePath);
        traceFields.SetDelimiters(",");
        var traceHeader = traceFields.ReadFields()!;
        var traceRow = traceFields.ReadFields()!;
        var faceTrace = System.Text.Json.JsonDocument.Parse(traceRow[
            Array.IndexOf(traceHeader, "cd_face_diagnostics_json")]);
        Check(faceTrace.RootElement.GetArrayLength() == 3,
            "angular CSV traces certificate, branch, direction, deficit and validity for each mapped face");
    }
    finally { Directory.Delete(exposureDirectory, true); }
    var mappedNetworkConfiguration = new MultiTwoStrokeConfiguration(mappedRunConfiguration, FiringPhases.Even(2, 360));
    var mappedNetwork = TwoStrokeSimulator.Sweep(mappedNetworkConfiguration, trace: true).Runs.Single();
    Check(mappedNetwork.Status == TwoStrokeRunStatus.Periodic && mappedNetwork.Point is { Cylinders.Count: 2 },
        $"two-cylinder certified mapped network reaches a conventional one-turn return: {mappedNetwork.Failure}");
    foreach (var member in mappedNetwork.Point!.Cylinders)
        Check(member.Point.CdExposure is { Count: 3 } exposures && exposures.All(e =>
                e.PreperiodQueriedSeconds > 0 && e.PreperiodUncertifiedSeconds == 0 &&
                e.CycleQueriedSeconds > 0 && e.CycleUncertifiedSeconds == 0 &&
                e.CycleDeficitKg == 0 && e.CycleFlowExposureKg > 0),
            $"multi-cylinder face exposures distinguish preperiod from the last accepted cycle, cylinder {member.Number}: " +
            string.Join(";", member.Point.CdExposure!.Select(e => $"{e.Face} pre={e.PreperiodQueriedSeconds:R} cycle={e.CycleQueriedSeconds:R} flow={e.CycleFlowExposureKg:R}")));

    var thermalGas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    foreach (double temperature in new[] { 350d, 900d, 1600d })
    {
        double[] hotFractions = [.. SpeciesThermodynamics.FreshMixture(14.7), 0, 0];
        double entropy = SpeciesThermodynamics.FrozenEntropy(hotFractions, temperature, 200000);
        double backTemperature = SpeciesThermodynamics.IsentropicTemperatureAtPressure(hotFractions,
            temperature, 200000, 196000);
        Near(SpeciesThermodynamics.FrozenEntropy(hotFractions, backTemperature, 196000), entropy, 2e-7,
            $"Thermally perfect frozen entropy inversion at {temperature:F0} K");
        var hotValues = new double[thermalGas.Size];
        var backValues = new double[thermalGas.Size];
        var hotPipe = thermalGas.Encode(hotValues, hotFractions, 200000, temperature, 0, 0);
        var backReservoir = thermalGas.Encode(backValues, hotFractions, 196000, temperature, 0, 0);
        var hotFlux = new double[thermalGas.Size];
        double hotPressure = PortBoundary.MappedFlux(thermalGas, .001, .001, .001, .5, "port_open_area",
            "ports-v4-equivalent-capacity-v1", null, PortMap("reverse", .18), true,
            backValues, backReservoir, hotValues, hotPipe, hotFlux, out var thermalTrace, requireCertificate: true);
        Check(hotPressure > 0 && thermalTrace is { MapUniquenessCertified: true } &&
            (Math.Abs(thermalTrace.Value.MapMassResidualKgPerS ?? double.PositiveInfinity) < 1e-8 ||
             thermalTrace.Value.MapCapacityLimited && thermalTrace.Value.MapMassResidualKgPerS < 0),
            $"Thermally perfect frozen return certificate closes or certifies saturation at {temperature:F0} K");
    }

    for (int i = 0; i < duct.Cells; i++)
        gas.Encode(tube.AsSpan(i * gas.Size, gas.Size), fractions, 185000, 410, 0, 0);
    Array.Clear(rate); Array.Clear(outer); Array.Clear(inner);
    var lowChamberValues = new double[gas.Size];
    var lowChamber = gas.EncodeFace(lowChamberValues, fractions, 100000, 300, 0, 0);
    duct.Rates(tube, rate, lowChamber, lowChamberValues, port.GeometricArea(travel), null, outer, inner,
        out face, out _, out trace, mappedPort: port, pistonTravelM: travel);
    Check(trace is { FlowFromReservoir: false, MapCd: not null }, "2T 1D exhaust map resolves reverse flow");
    Near(trace!.Value.MapCd!.Value, .22, 2e-12, "2T reverse exhaust map selection");
    Check(face > 0 && Math.Abs(trace.Value.MapMassResidualKgPerS ?? double.PositiveInfinity) < 1e-8,
        "2T reverse exhaust map closes mass residual");
    Console.WriteLine("PASS 2T 1D exhaust Cd map: forward/reverse ports-v4, accepted mass conservation, residual and trace values");

    var reed = c.Reed with
    {
        DischargeMap = PortMap("forward", .15, "reed_open_area"),
        ReverseDischargeMap = PortMap("reverse", .21, "reed_open_area")
    };
    var intake = TwoStrokeDuct.Intake(c, gas, fractions, null);
    var intakeTube = new double[intake.Size];
    intake.Initialize(intakeTube);
    var intakeRate = new double[intake.Size];
    Array.Clear(outer); Array.Clear(inner);
    var lowCaseValues = new double[gas.Size];
    var lowCase = gas.EncodeFace(lowCaseValues, fractions, 90000, 300, 0, 0);
    intake.Rates(intakeTube, intakeRate, lowCase, lowCaseValues, 0, reed, outer, inner,
        out face, out _, out trace, mappedReed: reed);
    Check(trace is { FlowFromReservoir: false, MapCd: not null }, "quasi-static reed map resolves forward inlet flow");
    Near(trace!.Value.MapCd!.Value, .15, 2e-12, "quasi-static reed forward map selection");
    var highCaseValues = new double[gas.Size];
    var highCase = gas.EncodeFace(highCaseValues, fractions, 115000, 330, 0, 0);
    Array.Clear(intakeRate); Array.Clear(outer); Array.Clear(inner);
    intake.Rates(intakeTube, intakeRate, highCase, highCaseValues, 0, reed, outer, inner,
        out face, out _, out trace, dynamicReedLiftM: .001, mappedReed: reed);
    Check(trace is { FlowFromReservoir: true, MapCd: not null }, "dynamic reed map resolves reverse flow while leaf is open");
    Near(trace!.Value.MapCd!.Value, .21, 2e-12, "dynamic reed reverse map selection");
    Check(face > 0 && Math.Abs(trace.Value.MapMassResidualKgPerS ?? double.PositiveInfinity) < 1e-8,
        "reed map closes accepted-state mass residual");
    var adversarialGas = new GasEquation(1);
    var chamberValues = new double[adversarialGas.Size];
    var pipeValues = new double[adversarialGas.Size];
    var mappedFlux = new double[adversarialGas.Size];
    var upstream = adversarialGas.Encode(chamberValues, [1], 140000, 300, 0, 0);
    var pipeState = adversarialGas.Encode(pipeValues, [1], 100000, 300, 0, 0);
    var adversarialMetadata = new DischargeMapMetadata("port_open_area", "upstream_stagnation_to_downstream_static",
        "both", "opening_fraction,pressure_ratio,dimensionless", "five-root scientific adversary",
        "ports-v4-equivalent-capacity-v1", "stage15-root-audit");
    double[][] nodes = [[.001, .09], [.743128317543, .015857821827], [.851541590413, .282268470457],
        [.920596361085, .506454170043], [.952849517469, .82462113493], [1, .09]];
    var adversarialMap = new DischargeMap(adversarialMetadata,
        [.. from opening in new[] { 0d, 1d } from node in nodes
            select new DischargeMapPoint(opening, node[0], node[1])]);
    bool ambiguous = false;
    try
    {
        PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
            "ports-v4-equivalent-capacity-v1", adversarialMap, null, true,
            chamberValues, upstream, pipeValues, pipeState, mappedFlux, out _);
    }
    catch (ModelDomainException) { ambiguous = true; }
    Check(ambiguous, "five-root Cd adversary is rejected as scientifically ambiguous instead of selecting the last root");

    const double contactArea = .00031723;
    PortBoundary.Flux(adversarialGas, .001, contactArea, chamberValues, upstream,
        pipeValues, pipeState, mappedFlux, out var contactTrace);
    var contact = contactTrace!.Value;
    double contactRatio = contact.MixedPressurePa / upstream.Pressure;
    double unitCapacity = ReactiveCylinder.Nozzle(.001, upstream.Pressure, upstream.Temperature,
        upstream.GasConstant, upstream.Gamma, contact.MixedPressurePa, contact.MixedTemperatureK,
        upstream.GasConstant, upstream.Gamma);
    double tangentCd = Math.Abs(contact.ThroatMassKgPerS / unitCapacity);
    foreach (double drop in new[] { 0d, 1e-5 })
    {
        var contactMap = new DischargeMap(adversarialMetadata,
            [.. from opening in new[] { 0d, 1d }
                from point in new[] { (.01, 3d), (contactRatio - .0001, 3d), (contactRatio, tangentCd - drop),
                    (contactRatio + .0001, 3d), (1d, 3d) }
                select new DischargeMapPoint(opening, point.Item1, point.Item2)]);
        string? classification = null;
        try
        {
            PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
                "ports-v4-equivalent-capacity-v1", contactMap, null, true,
                chamberValues, upstream, pipeValues, pipeState, mappedFlux, out _);
        }
        catch (ModelDomainException ex) { classification = ex.Message; }
        Check(classification?.Contains(drop == 0 ? "tangente" : "2 intervalos", StringComparison.Ordinal) == true,
            $"Cd root scan recognizes {(drop == 0 ? "same-sign contact" : "a close pair of simple roots")} at an interior pressure knot");
    }
    var equalValues = new double[adversarialGas.Size];
    var equalState = adversarialGas.Encode(equalValues, [1], 100000, 300, 0, 0);
    Array.Clear(mappedFlux);
    double equalPressure = PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", PortMap("both", .18), null, true,
        equalValues, equalState, equalValues, equalState, mappedFlux, out _);
    Check(equalPressure > 0 && mappedFlux[0] == 0 && mappedFlux[adversarialGas.Energy] == 0 &&
        mappedFlux[adversarialGas.Tag] == 0 && mappedFlux[adversarialGas.Momentum] == .001 * equalPressure,
        "equal-pressure mapped port returns the exact zero-flow limit without searching for a spurious area root");
    var zeroCdMap = PortMap("both", 0);
    Array.Clear(mappedFlux);
    double zeroOpening = PortBoundary.MappedFlux(adversarialGas, .001, 0, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", PortMap("both", .18), null, true,
        chamberValues, upstream, pipeValues, pipeState, mappedFlux, out _);
    Check(double.IsFinite(zeroOpening) && mappedFlux[0] == 0,
        "exactly closed geometric area has zero transported mass and finite wall pressure");
    Array.Clear(mappedFlux);
    double closedForward = PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", zeroCdMap, null, true,
        chamberValues, upstream, pipeValues, pipeState, mappedFlux, out var closedTrace);
    Check(closedForward > 0 && mappedFlux[0] == 0 && closedTrace is null,
        "zero Cd closes forward mapped mass flow at the pressure-wall limit without inventing an active throat trace");
    var reverseReservoirValues = new double[adversarialGas.Size];
    var reversePipeValues = new double[adversarialGas.Size];
    var reverseReservoir = adversarialGas.Encode(reverseReservoirValues, [1], 100000, 300, 0, 0);
    var reversePipe = adversarialGas.Encode(reversePipeValues, [1], 140000, 300, 0, 0);
    Array.Clear(mappedFlux);
    double closedReverse = PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", null, zeroCdMap, true,
        reverseReservoirValues, reverseReservoir, reversePipeValues, reversePipe, mappedFlux, out closedTrace);
    Check(closedReverse > 0 && mappedFlux[0] == 0 && closedTrace is null,
        "zero Cd closes reverse mapped mass flow at the pressure-wall limit without inventing an active throat trace");
    var localZeroMap = new DischargeMap(adversarialMetadata,
        [.. from opening in new[] { 0d, .2, .6, 1d } from ratio in new[] { .01, .7, 1d }
            select new DischargeMapPoint(opening, ratio, opening is .2 or .6 ? 0 : .18)]);
    foreach (double opening in new[] { .2, .4, .6 })
    {
        double wallPressure = PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, opening, "port_open_area",
            "ports-v4-equivalent-capacity-v1", localZeroMap, null, true,
            chamberValues, upstream, pipeValues, pipeState, mappedFlux, out closedTrace);
        Check(closedTrace is null && mappedFlux[0] == 0 &&
            mappedFlux[adversarialGas.Momentum] == .001 * wallPressure && mappedFlux[adversarialGas.Energy] == 0,
            "a locally closed opening band preserves wall momentum and transports no mass or energy");
    }
    PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .9, "port_open_area",
        "ports-v4-equivalent-capacity-v1", localZeroMap, null, true,
        chamberValues, upstream, pipeValues, pipeState, mappedFlux, out var localOpenTrace);
    Check(localOpenTrace is { MapCd: > 0 } && mappedFlux[0] < 0,
        "a variable map with a local Cd zero band remains active in adjacent openings");
    var pressureZeroMap = new DischargeMap(adversarialMetadata,
        [.. from opening in new[] { 0d, 1d }
            from point in new[] { (.01, .01), (.70, 0d), (.73, 0d), (.76, .01), (1d, .01) }
            select new DischargeMapPoint(opening, point.Item1, point.Item2)]);
    double pressureClosed = PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", pressureZeroMap, null, true,
        chamberValues, upstream, pipeValues, pipeState, mappedFlux, out closedTrace);
    Check(closedTrace is null && mappedFlux[0] == 0 && mappedFlux[adversarialGas.Momentum] == .001 * pressureClosed,
        "a local zero near the wall pressure ratio closes a face despite positive Cd at full effective area");
    double vanishingArea = PortBoundary.MappedFlux(adversarialGas, .001, 1e-12, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", PortMap("both", .18), null, true,
        chamberValues, upstream, pipeValues, pipeState, mappedFlux, out _);
    Check(double.IsFinite(vanishingArea) && Math.Abs(mappedFlux[0]) < 1e-8,
        "mapped flow tends toward the closed-face limit as geometric open area vanishes");
    var smallAreaFlux = new double[adversarialGas.Size];
    PortBoundary.MappedFlux(adversarialGas, .001, 1e-8, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", PortMap("both", .18), null, true,
        chamberValues, upstream, pipeValues, pipeState, smallAreaFlux, out _);
    Check(Math.Abs(mappedFlux[0]) < Math.Abs(smallAreaFlux[0]),
        "mapped mass flow decreases monotonically over a four-decade approach to zero geometric area");
    var nearForwardValues = new double[adversarialGas.Size];
    var nearForwardPipeValues = new double[adversarialGas.Size];
    var nearForwardReservoir = adversarialGas.Encode(nearForwardValues, [1], 100001, 300, 0, 0);
    var nearForwardPipe = adversarialGas.Encode(nearForwardPipeValues, [1], 100000, 300, 0, 0);
    Array.Clear(mappedFlux);
    PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", PortMap("both", .18), null, true,
        nearForwardValues, nearForwardReservoir, nearForwardPipeValues, nearForwardPipe, mappedFlux, out var nearTrace);
    Check(nearTrace is { FlowFromReservoir: true } && double.IsFinite(mappedFlux[0]),
        "mapped forward flow approaches equal pressure continuously from the positive pressure-drop side");
    var nearReverseValues = new double[adversarialGas.Size];
    var nearReversePipeValues = new double[adversarialGas.Size];
    var nearReverseReservoir = adversarialGas.Encode(nearReverseValues, [1], 100000, 300, 0, 0);
    var nearReversePipe = adversarialGas.Encode(nearReversePipeValues, [1], 100001, 300, 0, 0);
    Array.Clear(mappedFlux);
    PortBoundary.MappedFlux(adversarialGas, .001, .001, .001, .5, "port_open_area",
        "ports-v4-equivalent-capacity-v1", null, PortMap("both", .18), true,
        nearReverseValues, nearReverseReservoir, nearReversePipeValues, nearReversePipe, mappedFlux, out nearTrace);
    Check(nearTrace is { FlowFromReservoir: false } && double.IsFinite(mappedFlux[0]),
        "mapped reverse flow approaches equal pressure continuously from the negative pressure-drop side");
    Console.WriteLine("PASS 2T reed Cd maps: quasi-static and dynamic ports-v4 flow with directional selection");

    static DischargeMap PortMap(string direction, double cd, string referenceArea = "port_open_area")
    {
        var metadata = new DischargeMapMetadata(referenceArea, "upstream_stagnation_to_downstream_static",
            direction, "opening_fraction,pressure_ratio,dimensionless", "synthetic 2T ports-v4 interface test",
            "ports-v4-equivalent-capacity-v1", "synthetic");
        return new(metadata, new DischargeMapPoint[]
        {
            new(0,.2,cd), new(0,1,cd), new(1,.2,cd), new(1,1,cd)
        });
    }

    static DischargeMap PrescribedAreaMap() => new(
        new("port_open_area", DischargeMap.WallPressureConvention, "both",
            "opening_fraction,pressure_ratio,dimensionless", "synthetic prescribed-area certificate",
            DischargeMap.PrescribedAreaModel, "synthetic"),
        [new(0, .1, .4), new(0, 1, .4), new(1, .1, .6), new(1, 1, .6)]);

    static DischargeMap AggregateMap(double cd) => new(
        new("port_open_area", "upstream_stagnation_to_downstream_static", "both",
            "opening_fraction,pressure_ratio,dimensionless", "aggregate transfer map contract test",
            "two-stroke-0d-isentropic-nozzle", "synthetic"),
        [new(0, .05, cd), new(0, 1, cd), new(1, .05, cd), new(1, 1, cd)]);
}

static void TransferPressureChecks()
{
    var configuration = TwoStrokeConfiguration.RecoveryExample;
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double[] mix = [.. SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio), 0, 0];
    var paths = new TransferDuctSet([new(new DuctGeometry(.12,.035,.030,16),.4),
        new(new DuctGeometry(.19,.028,.037,24),.6)]);
    var mesh = new TransferDuctMeshSet(paths, gas, DuctScheme.Muscl, 0, configuration.Geometry, configuration.Transfer);
    var q = new double[mesh.Size];
    mesh.Initialize(q, mix, 100000, 320);
    for (int i=0; i<40; i++) gas.EncodeFace(q.AsSpan(i*gas.Size,gas.Size),mix,100000+1000*i,320,0,1);
    var original = q.ToArray();
    var profiles = mesh.ObservePressure(q);
    Check(q.SequenceEqual(original), "transfer pressure observer does not mutate state");
    Check(profiles.Count == 2 && profiles[0].Branch == 1 && profiles[1].Branch == 2, "transfer identities");
    Near(profiles[0].StepM,.12/16,1e-14,"transfer 1 cell spacing");
    Near(profiles[1].StepM,.19/24,1e-14,"transfer 2 cell spacing");
    Check(profiles[0].PressurePa.Length == 16 && profiles[1].PressurePa.Length == 24, "independent transfer cell counts");
    for (int i=0;i<16;i++) Near(profiles[0].PressurePa[i],100000+1000*i,.02,"transfer 1 pressure orientation");
    for (int i=0;i<24;i++) Near(profiles[1].PressurePa[i],116000+1000*i,.02,"transfer 2 pressure orientation");
    var withTransfers = configuration with { IndependentTransfers = paths };
    foreach (int scale in new[] {1,2,4})
    {
        var refined = TwoStrokeStudy.Refine(withTransfers,scale);
        Check(refined.IndependentTransfers!.Paths.Count==2 &&
            refined.IndependentTransfers.Paths[0].Geometry.Cells==16*scale &&
            refined.IndependentTransfers.Paths[1].Geometry.Cells==24*scale, "AC-04 refines each transfer");
        Near(refined.IndependentTransfers.Paths[0].Geometry.LengthM,.12,1e-15,"refinement preserves geometry");
        Near(refined.Numerics.MaximumStepDeg,withTransfers.Numerics.MaximumStepDeg/scale,1e-15,"angular refinement");
        refined.Validate();
    }
    Check(TwoStrokeStudy.VerificationRevision(withTransfers)!=withTransfers.Revision &&
        TwoStrokeStudy.VerificationRevision(configuration)==configuration.Revision, "historical transfer checks are distinguishable");
    Console.WriteLine("PASS independent transfer pressure profiles, coordinates, nonmutation and all-duct refinement");
}

static void TransferDuctConservationChecks()
{
    var configuration = TwoStrokeConfiguration.RecoveryExample;
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    var fresh = SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
    double[] extended = [.. fresh, 0, 0];
    var definitions = new TransferDuctSet([
        new(new DuctGeometry(.12, .035, .030, 16), .4),
        new(new DuctGeometry(.19, .028, .037, 24), .6)
    ]);
    var system = new TransferDuctMeshSet(definitions, gas, DuctScheme.Muscl, 0,
        TwoStrokeConfiguration.RecoveryExample.Geometry, TwoStrokeConfiguration.RecoveryExample.Transfer);
    var state = new double[system.Size];
    system.Initialize(state, extended, 100000, 320);
    var rates = new double[state.Length];
    var caseFlux = new double[gas.Size];
    var cylinderFlux = new double[gas.Size];
    var caseValues = new double[gas.Size];
    var cylinderValues = new double[gas.Size];
    var crankcase = gas.EncodeFace(caseValues, extended, 140000, 330, 0, 1);
    var cylinderFractions = (double[])extended.Clone();
    var cylinder = gas.EncodeFace(cylinderValues, cylinderFractions, 90000, 300, 0, .4);
    double stable = system.Rates(state, rates, 180, caseValues, crankcase, cylinderValues, cylinder,
        caseFlux, cylinderFlux);
    Check(stable > 0 && caseFlux.Take(gas.SpeciesCount).Sum() < 0 &&
        cylinderFlux.Take(gas.SpeciesCount).Sum() > 0,
        "parallel transfer runners resolve independent bidirectional ports-v4 interfaces");
    for (int k = 0; k < gas.SpeciesCount; k++)
    {
        double tubeRate = 0;
        for (int cell = 0; cell < system.Cells; cell++)
            tubeRate += rates[cell * gas.Size + k] * system.CellVolume(cell);
        Near(caseFlux[k] + cylinderFlux[k] + tubeRate, 0,
            1e-10 * Math.Max(1, Math.Abs(caseFlux[k]) + Math.Abs(cylinderFlux[k])),
            $"transfer species {k} is conservative across both volumes and all path cells");
    }
    double energyRate = 0;
    for (int cell = 0; cell < system.Cells; cell++)
        energyRate += rates[cell * gas.Size + gas.Energy] * system.CellVolume(cell);
    Near(caseFlux[gas.Energy] + cylinderFlux[gas.Energy] + energyRate, 0,
        1e-10 * Math.Max(1, Math.Abs(caseFlux[gas.Energy]) + Math.Abs(cylinderFlux[gas.Energy])),
        "transfer total energy is conservative across both ports and distributed storage");
    double markerRate = 0;
    for (int cell = 0; cell < system.Cells; cell++)
        markerRate += rates[cell * gas.Size + gas.Tag] * system.CellVolume(cell);
    Near(caseFlux[gas.Tag] + cylinderFlux[gas.Tag] + markerRate, 0, 1e-12,
        "fresh-charge marker is conservative through parallel transfer runners");

    var wallDefinitions = new TransferDuctSet(definitions.Paths.Select(path =>
        path with { Geometry = path.Geometry with { Wall = new DuctWall(0, 350) } }).ToArray());
    var wallSystem = new TransferDuctMeshSet(wallDefinitions, gas, DuctScheme.Muscl, 0,
        TwoStrokeConfiguration.RecoveryExample.Geometry, TwoStrokeConfiguration.RecoveryExample.Transfer);
    var wallState = new double[wallSystem.Size];
    wallSystem.Initialize(wallState, extended, 100000, 320);
    var wallRates = new double[wallState.Length];
    var wallCaseFlux = new double[gas.Size];
    var wallCylinderFlux = new double[gas.Size];
    double wallCfl = wallSystem.Rates(wallState, wallRates, 180, caseValues, crankcase,
        cylinderValues, cylinder, wallCaseFlux, wallCylinderFlux, out double transferWallHeat);
    double wallEnergyRate = 0;
    for (int cell = 0; cell < wallSystem.Cells; cell++)
        wallEnergyRate += wallRates[cell * gas.Size + gas.Energy] * wallSystem.CellVolume(cell);
    Check(wallCfl > 0 && transferWallHeat > 0, "transfer-runner wall heat is accumulated in SI energy units");
    Near(wallCaseFlux[gas.Energy] + wallCylinderFlux[gas.Energy] + wallEnergyRate, transferWallHeat,
        1e-9 * Math.Max(1, Math.Abs(transferWallHeat)),
        "thermal transfer-runner energy closes against both ports and the wall source");

    var wave = new TransferDuctMeshSet(new TransferDuctSet([
        new(new DuctGeometry(.12, .030, .030, 48), 1)
    ]), gas, DuctScheme.Muscl, 0, TwoStrokeConfiguration.RecoveryExample.Geometry,
        TwoStrokeConfiguration.RecoveryExample.Transfer);
    var waveState = new double[wave.Size];
    wave.Initialize(waveState, extended, 100000, 320);
    var slopeValues = new double[gas.Size];
    var slopeDonor = gas.EncodeFace(slopeValues, extended, 110000, 320, 0, 1);
    var waveCylinderValues = new double[gas.Size];
    var waveCylinder = gas.EncodeFace(waveCylinderValues, extended, 100000, 320, 0, 1);
    var k1 = new double[waveState.Length];
    var k2 = new double[waveState.Length];
    var predictor = new double[waveState.Length];
    var waveCase = new double[gas.Size];
    var waveOutlet = new double[gas.Size];
    double time = 0;
    while (time < .00032)
    {
        double stableStep = wave.Rates(waveState, k1, 180, slopeValues, slopeDonor,
            waveCylinderValues, waveCylinder, waveCase, waveOutlet);
        double dt = Math.Min(.35 * stableStep, .00032 - time);
        for (int i = 0; i < waveState.Length; i++) predictor[i] = waveState[i] + dt * k1[i];
        wave.Rates(predictor, k2, 180, slopeValues, slopeDonor, waveCylinderValues, waveCylinder, waveCase, waveOutlet);
        for (int i = 0; i < waveState.Length; i++) waveState[i] += dt * .5 * (k1[i] + k2[i]);
        time += dt;
    }
    double midpointPressure = gas.Decode(waveState.AsSpan(24 * gas.Size, gas.Size)).Pressure;
    Check(midpointPressure > 100100,
        $"a transfer pressure disturbance propagates to the duct midpoint ({midpointPressure:F1} Pa)");
    Console.WriteLine("PASS transfer ducts: independent waves and two-path ports-v4 species/energy/tag balance");
}

static void ScavengingMergeIsolationChecks()
{
    const int species = SpeciesThermodynamics.ExtendedCount, offset = 17;
    var state = Enumerable.Range(0, offset + 2 * species + 1 + 24).Select(i => 1000.0 + i).ToArray();
    var sentinels = state.ToArray();
    TwoStrokeSimulator.ClearJetState(state, offset, species);
    for (int i = 0; i < state.Length; i++)
        Near(state[i], i >= offset && i <= offset + 2 * species ? 0 : sentinels[i], 0,
            $"jet merge clears only its {2 * species + 1} owned states (index {i})");
    var rate = (double[])sentinels.Clone();
    TwoStrokeSimulator.ClearJetState(rate, offset, species);
    for (int i = 0; i < rate.Length; i++)
        Near(rate[i], i >= offset && i <= offset + 2 * species ? 0 : sentinels[i], 0,
            $"jet rate reset preserves all non-jet derivatives (index {i})");
    Console.WriteLine("PASS jet SOC merge preserves acoustic memory, Cd exposure, and all non-jet state");
}

static void CycleAndersonChecks()
{
    var memory = new CycleAnderson([1, 1, 0], depth: 4);
    double[] state = [.2, .15, 5];
    const double steadyFirst = .3, steadySecond = .05;
    for (int i = 0; i < 5; i++)
    {
        double[] next = [steadyFirst + .99 * (state[0] - steadyFirst),
            steadySecond + .965 * (state[1] - steadySecond), state[2] + 5];
        memory.Add(state, next);
        state = next;
    }
    Check(memory.TryExtrapolate(out var proposal), "Anderson resolves two distinct slow modes");
    Near(proposal[0], steadyFirst, 5e-10, "first slow mode Anderson fixed point");
    Near(proposal[1], steadySecond, 5e-10, "second slow mode Anderson fixed point");
    Near(proposal[2], state[2], 0, "cycle ledgers do not enter the shooting state");
    Console.WriteLine("PASS Anderson resolves two slow modes and excludes the integration ledger");
}

static void RadiationLoadChecks()
{
    const double radius = .02, sound = 343;
    const int stepsPerPeriod = 512;
    foreach (bool flanged in new[] { false, true })
    foreach (double ka in new[] { .05, .15, .25 })
    {
        var load = new LowFrequencyRadiationLoad(radius, 1.2, sound, flanged);
        var state = new RadiationState();
        var incident = System.Numerics.Complex.Zero;
        var reflected = System.Numerics.Complex.Zero;
        double energy = 0, residual = 0;
        double omega = ka * sound / radius;
        double dt = 2 * Math.PI / (stepsPerPeriod * omega);
        for (int i = 0; i < 8 * stepsPerPeriod; i++)
        {
            double phase = (i + .5) * 2 * Math.PI / stepsPerPeriod;
            double pressure = 5 * Math.Cos(phase);
            var step = load.Advance(pressure, state, dt);
            state = step.State;
            Check(step.RadiatedEnergyJ >= 0 && step.ReflectedEnergyJ >= 0, "radiation load is passive");
            residual += Math.Abs(step.EnergyResidualJ);
            energy += step.IncidentEnergyJ;
            if (i < 7 * stepsPerPeriod) continue;
            var basis = System.Numerics.Complex.FromPolarCoordinates(1, -phase);
            incident += pressure * basis;
            reflected += step.MeanReflectedPressurePa * basis;
        }
        var measured = reflected / incident;
        var reference = AcousticModels.PressureReflectionCoefficient(AcousticModels.LowFrequencyRadiationImpedance(ka, flanged));
        double phaseError = Math.Abs((measured / reference).Phase * 180 / Math.PI);
        Near(measured.Magnitude / reference.Magnitude, 1, .01, "radiation reflection amplitude");
        Check(phaseError <= 1 && residual / energy <= 1e-8, "radiation phase and acoustic energy budget");
        Console.WriteLine($"RADIATION flanged={flanged}; ka={ka:F2}; amplitude_ratio={measured.Magnitude / reference.Magnitude:F7}; " +
            $"phase_error_deg={phaseError:F6}; relative_energy_residual={residual / energy:E3}");
    }
}

static void RadiatingDuctChecks()
{
    ReactiveRadiationFaceCheck();
    HotRadiatingPulseCheck();
    const double speed = 343, length = .24, radius = .02, density = 1.2;
    const double ka = .15;
    double omega = ka * speed / radius;
    foreach (int cells in new[] { 12, 24, 48 })
    {
        var line = new LinearRadiatingDuct(length, cells, radius, density, speed, flanged: false);
        double dt = line.StepSeconds;
        double incident = 0, returned = 0, radiated = 0, stored = 0, balance = 0;
        double arrival = double.NaN;
        for (int i = 0; i < 150 * cells; i++)
        {
            double time = i * dt;
            double phase = omega * time;
            double pressure = phase < 4 * Math.PI ? 20 * Math.Pow(Math.Sin(phase / 4), 2) * Math.Sin(phase) : 0;
            var step = line.Advance(pressure);
            if (i <= 2 * cells) Near(step.ReturnedPressurePa, 0, 0, "causality before round-trip");
            if (double.IsNaN(arrival) && step.ReturnedPressurePa != 0) arrival = time;
            incident += step.InjectedEnergyJ;
            returned += step.ReturnedEnergyJ;
            radiated += step.RadiatedEnergyJ;
            stored += step.LineStorageChangeJ + step.LoadStorageChangeJ;
            balance += Math.Abs(step.EnergyResidualJ);
        }
        Near(arrival, (2 * cells + 1) * dt, 1e-14, "first reflected packet after two duct transits");
        Check(incident > 0 && returned > 0 && radiated > 0 && balance / incident < 1e-12 &&
            Math.Abs(stored) / incident < 1e-12, "two-port pulse energy and relaxation");
        Console.WriteLine($"RADIATING_DUCT cells={cells}; transit_s={length / speed:R}; return_s={arrival:R}; " +
            $"radiated_fraction={radiated / incident:E8}; relative_residual={balance / incident:E3}");
    }
}

static void HotRadiatingPulseCheck()
{
    const double pressure = 100_000, temperature = 550, diameter = .06, length = .4;
    const double pulseCenter = .22, pulseWidth = .035, pulseAmplitude = 15;
    const int cells = 96, probeCell = 19;
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    var mixture = TwoStrokeDuct.TailMixture(TwoStrokeConfiguration.Example);
    double[] baseCell = new double[gas.Size];
    var basis = gas.Encode(baseCell, mixture, pressure, temperature, 0, 0);
    var geometry = new DuctGeometry(length, diameter, diameter, cells) { Wall = new(2e-5, temperature) };
    var mesh = new DuctMesh(geometry, gas, DuctScheme.Muscl, boundedPassiveTag: true);
    double area = Math.PI * diameter * diameter / 4;
    var manifold = new ManifoldVolume(mesh, .003, gas, new(pressure, temperature), mixture, 0,
        area, 1, 1, ExteriorBoundary.PressureReservoir, radiating: true);
    double[] state = new double[manifold.Dimension], trial = new double[state.Length];
    double[] k1 = new double[state.Length], k2 = new double[state.Length];
    manifold.Initialize(state);
    for (int i = 0; i < cells; i++)
    {
        double p = Pulse((i + .5) * length / cells);
        gas.EncodeFace(state.AsSpan((i + 1) * gas.Size, gas.Size), mixture, pressure + p,
            temperature + p * (basis.Gamma - 1) * temperature / (basis.Gamma * pressure),
            -p / (basis.Density * basis.SoundSpeed), 0);
    }
    double probe = (probeCell + .5) * length / cells;
    double dt = .28 * length / cells / basis.SoundSpeed;
    double delay = probe / basis.SoundSpeed;
    double energy = 0, moment = 0, exactEnergy = 0, exactMoment = 0;
    var load = new LowFrequencyRadiationLoad(diameter / 2, basis.Density, basis.SoundSpeed, false);
    var memory = new RadiationState();
    for (double t = 0; t < .56 / basis.SoundSpeed; t += dt)
    {
        manifold.Evaluate(state, k1);
        for (int i = 0; i < state.Length; i++) trial[i] = state[i] + dt * k1[i];
        manifold.Evaluate(trial, k2);
        for (int i = 0; i < state.Length; i++) state[i] += .5 * dt * (k1[i] + k2[i]);
        var probeGas = gas.Decode(state.AsSpan((probeCell + 1) * gas.Size, gas.Size));
        double reflected = .5 * (probeGas.Pressure - pressure + basis.Density * basis.SoundSpeed * probeGas.Velocity);
        energy += dt * reflected * reflected;
        moment += dt * reflected * reflected * (t + dt);
        if (t < delay) continue;
        var reference = load.Advance(Pulse((t + .5 * dt - delay) * basis.SoundSpeed), memory, dt);
        memory = reference.State;
        double b = reference.MeanReflectedPressurePa;
        exactEnergy += dt * b * b;
        exactMoment += dt * b * b * (t + .5 * dt);
    }
    double measured = moment / energy, expected = exactMoment / exactEnergy;
    Console.WriteLine($"HOT_RADIATING_PULSE cells={cells}; return_s={measured:R}; reference_s={expected:R}; reflected_energy_ratio={energy / exactEnergy:R}");
    Check(Math.Abs(measured / expected - 1) <= .01 && energy / exactEnergy is > .9 and < 1.05,
        "production hot pulse returns within one percent of the reference including load phase");

    static double Pulse(double position) => pulseAmplitude *
        Math.Exp(-.5 * Math.Pow((position - pulseCenter) / pulseWidth, 2));
}

static void ReactiveRadiationFaceCheck()
{
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double[] mixture = [0, .75, .23, .01, .01, 0, 0];
    double[] baseState = new double[gas.Size], interiorVector = new double[gas.Size], flux = new double[gas.Size];
    var basis = gas.Encode(baseState, mixture, 100_000, 900, 0, 0);
    gas.EncodeFace(interiorVector, mixture, 100_010, 900, 0, 0);
    var interior = gas.Decode(interiorVector);
    var boundary = new ReactiveRadiationBoundary(gas, .04, mixture, 100_000, 900,
        basis.Density, basis.SoundSpeed, flanged: false);
    var face = boundary.Flux(interiorVector, interior, flux, 0);
    var load = new LowFrequencyRadiationLoad(Math.Sqrt(.04 / Math.PI), basis.Density, basis.SoundSpeed, false);
    double reflected = face.BoundaryPressurePa - 100_000 - face.IncidentPressurePa;
    double faceVolumeFlow = (face.IncidentPressurePa - reflected) / load.CharacteristicImpedance;
    double pressure = face.BoundaryPressurePa - 100_000;
    Check(double.IsFinite(flux.Sum()) && face.StateRateM3PerS2 > 0 && face.RadiatedPowerW > 0,
        "reactive duct face uses one causal conservative flux and radiates an outgoing pulse");
    Check(Math.Abs(face.AcousticPowerOutW - pressure * faceVolumeFlow) < 1e-10,
        "reactive face power equals pressure times volume flow");
    Check(Math.Abs(face.AcousticPowerOutW - face.RadiatedPowerW) < 1e-10,
        "reactive face closes its instantaneous radiation balance at zero memory");
    const double outwardSpeed = .25, opening = .04;
    gas.EncodeFace(interiorVector, mixture, 100_000, 900, -outwardSpeed, .4);
    var moving = boundary.Flux(interiorVector, gas.Decode(interiorVector), flux, 0);
    double expectedIncident = basis.Density * basis.SoundSpeed * outwardSpeed / 2;
    double movingMassFlux = flux.AsSpan(0, gas.SpeciesCount).ToArray().Sum();
    Check(Math.Abs(moving.IncidentPressurePa - expectedIncident) < 1e-9 &&
        Math.Abs(moving.AcousticPowerOutW - (moving.BoundaryPressurePa - 100_000) *
            opening * moving.OutwardVelocityMPerS) < 1e-10 &&
        Math.Abs(flux[gas.Tag] - .4 * movingMassFlux) < 1e-12 &&
        Math.Abs(flux[gas.Momentum] - (moving.BoundaryPressurePa - movingMassFlux * moving.OutwardVelocityMPerS)) < 1e-9,
        "moving radiation face uses volume impedance and one pressure, flow and outflow donor");
    bool rejected = false;
    gas.EncodeFace(interiorVector, mixture, 101_500, 900, 0, 0);
    try { boundary.Flux(interiorVector, gas.Decode(interiorVector), flux, 0); }
    catch (ModelDomainException) { rejected = true; }
    Check(rejected, "reactive face rejects a pulse outside its one-percent declared base");

    var configuration = TwoStrokeConfiguration.Example with
    {
        Tail = new(100_000, 550),
        Expansion = TwoStrokeConfiguration.Example.Expansion with
        { Wall = new DuctWall(2e-5, 400) { ThermalCapacity = new(.5, 100) } },
        Numerics = TwoStrokeConfiguration.Example.Numerics with { RadiatingExhaust = true }
    };
    configuration.Validate();
    var duct = TwoStrokeDuct.Exhaust(configuration, new GasEquation(SpeciesThermodynamics.ExtendedCount), null);
    var ductGas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double[] tube = new double[duct.Size], rates = new double[duct.Size], edgeFlux = new double[ductGas.Size];
    double[] innerFlux = new double[ductGas.Size], gasState = new double[ductGas.Size];
    var baseGas = ductGas.Encode(gasState, TwoStrokeDuct.TailMixture(configuration), 100_000, 550, 0, 0);
    duct.Initialize(tube);
    for (int i = 0; i < duct.Cells; i++) gasState.CopyTo(tube.AsSpan(i * ductGas.Size, ductGas.Size));
    ductGas.EncodeFace(tube, TwoStrokeDuct.TailMixture(configuration), 100_010, 550, 0, 0);
    double stable = duct.Rates(tube, rates, baseGas, gasState, 0, null, edgeFlux, innerFlux,
        out _, out double hotWallHeat, out _, 0, out double memoryRate, out double radiatedPower, out double acousticPower, out _);
    double wallRateMagnitude = rates.Skip(duct.GasSize).Sum(Math.Abs);
    Check(double.IsFinite(stable) && memoryRate > 0 && radiatedPower > 0 && edgeFlux.All(double.IsFinite) &&
        double.IsFinite(hotWallHeat) && wallRateMagnitude > 0,
        "hot-wall production exhaust couples the acoustic state, wall exchange and conservative face flux");
    Check(Math.Abs(acousticPower - radiatedPower) < 1e-10,
        "production acoustic flux separates stored load power from the positive radiative loss");

    var network = MultiTwoStrokeConfiguration.Example(2);
    var mesh = TwoStrokeDuct.ExpansionMesh(network.Cylinder.Expansion, ductGas, network.Cylinder.Numerics.Scheme, dynamicWall: true);
    var manifold = new ManifoldVolume(mesh, network.SharedExhaust!.JunctionVolumeM3, ductGas,
        network.Cylinder.Tail, TwoStrokeDuct.TailMixture(network.Cylinder), 0,
        Math.PI * Math.Pow(network.SharedExhaust.Primary.ReservoirDiameterM, 2) / 4, 2, 24_000,
        ExteriorBoundary.PressureReservoir, radiating: true);
    double[] manifoldState = new double[manifold.Dimension], manifoldRates = new double[manifold.Dimension];
    manifold.Initialize(manifoldState);
    ductGas.EncodeFace(manifoldState.AsSpan(ductGas.Size, ductGas.Size), TwoStrokeDuct.TailMixture(network.Cylinder),
        network.Cylinder.Tail.PressurePa + 400, network.Cylinder.Tail.TemperatureK, 0, 0);
    double maxTime = manifold.Evaluate(manifoldState, manifoldRates);
    double hdeg = Math.Min(.02, 24_000 * maxTime * .2);
    double[] stage = new double[manifold.Dimension], secondRate = new double[manifold.Dimension];
    for (int i = 0; i < stage.Length; i++) stage[i] = manifoldState[i] + hdeg * manifoldRates[i];
    manifold.Evaluate(stage, secondRate);
    double[] final = new double[manifold.Dimension];
    for (int i = 0; i < final.Length; i++) final[i] = manifoldState[i] + .5 * hdeg * (manifoldRates[i] + secondRate[i]);
    manifold.CorrectRadiationEnergy(manifoldState, final);
    double[] residual = new double[ductGas.Size];
    manifold.AccumulateResidual(manifoldState, final, residual);
    Check(Math.Abs(manifold.MomentumBalance(manifoldState, final, 0).Residual) < 1e-12,
        "shared radiation plane and support close the duct momentum balance");
    double acousticBudget = Math.Max(1e-30, Math.Abs(final[manifold.RadiationFluxEnergyOffset]) +
        final[manifold.RadiationEnergyOffset]);
    Check(Math.Abs(residual[ductGas.Energy]) <= 1e-8 * acousticBudget,
        $"shared gas, acoustic storage, radiation and port close energy to 1e-8 (relative={Math.Abs(residual[ductGas.Energy] / acousticBudget):E3}, residual={residual[ductGas.Energy]:E8}, port={final[manifold.RadiationFluxEnergyOffset]:E8}, radiated={final[manifold.RadiationEnergyOffset]:E8})");
    Check(manifold.RadiationStateOffset >= 0 && manifoldRates[manifold.RadiationStateOffset] > 0 &&
        manifoldRates[manifold.RadiationEnergyOffset] > 0,
        "shared exhaust network has one radiative state at the exterior geometric plane");
    manifoldState[manifold.RadiationStateOffset] = 1e-8;
    manifoldState[manifold.RadiationEnergyOffset] = 2;
    manifold.StartCycle(manifoldState);
    Check(manifoldState[manifold.RadiationStateOffset] == 1e-8 && manifoldState[manifold.RadiationEnergyOffset] == 0,
        "shared acoustic memory persists across cycles while the radiation ledger resets");
}

static void CellWallEnergyChecks()
{
    var gas = new GasEquation(1);
    var wall = new DuctWall(0, 310) { ThermalCapacity = new(6, 2) };
    var geometry = new DuctGeometry(.1, .03, .03, 8) { Wall = wall };
    foreach (DuctScheme scheme in Enum.GetValues<DuctScheme>())
    {
        var mesh = new DuctMesh(geometry, gas, scheme, dynamicWall: true);
        var state = new double[mesh.Size];
        var rate = new double[mesh.Size];
        var edge = new double[gas.Size];
        for (int i = 0; i < mesh.Cells; i++)
            gas.Encode(state.AsSpan(i * gas.Size, gas.Size), [1], 100000, 400, 0, 0);
        mesh.InitializeWall(state);
        state[mesh.GasSize + 2] = 360;
        mesh.Prepare(state);
        var boundary = mesh.BoundaryState(state, true, edge);
        Near(boundary.Temperature, 400, 1e-9, "wall state does not displace the last gas cell");
        var flux = new double[gas.Size];
        flux[gas.Momentum] = 100000 * mesh.ValveArea;
        double step = mesh.Rates(state, rate, flux, flux, out _, out double ambient);
        double gasPower = 0, wallPower = 0;
        for (int i = 0; i < mesh.Cells; i++)
        {
            gasPower += rate[i * gas.Size + gas.Energy] * mesh.Volume(i);
            wallPower += rate[mesh.GasSize + i] * wall.ThermalCapacity!.HeatCapacityJPerMK * mesh.Dx;
        }
        Check(step > 0 && gasPower < 0 && wallPower > 0 && ambient < 0,
            "hot gas heats the local wall while the ambient removes energy");
        Near(gasPower + wallPower, ambient, 1e-12, "gas and wall exchanges cancel in the integrated energy");
        Near(ambient, -50 * wall.ThermalCapacity!.AmbientConductanceWPerMK * mesh.Dx, 1e-12,
            "ambient exchange uses local wall temperature and cell length");
    }
    Console.WriteLine("PASS cell-wall thermal storage and ambient balance in first-order and MUSCL ducts");
}

static void DistributedReedWorkChecks()
{
    var gas = new GasEquation(1);
    foreach (int cells in new[] { 12, 24, 48 })
    {
        var mesh = new DuctMesh(new(.14, .029, .033, cells), gas);
        var rate = new double[mesh.Size];
        mesh.AddValvePower(rate, -3.7, .020);
        int nonzero = 0;
        double integrated = 0;
        for (int cell = 0; cell < cells; cell++)
        {
            double powerDensity = rate[cell * gas.Size + gas.Energy];
            if (powerDensity != 0) nonzero++;
            integrated += powerDensity * mesh.Volume(cell);
        }
        Near(integrated, -3.7, 1e-14, "fixed work support conserves port power");
        Check(nonzero == (int)Math.Ceiling(.020 / mesh.Dx), "work occupies the same physical end interval");
    }
    Console.WriteLine("PASS compact reed work preserves power over a fixed physical length across three meshes");
}

static void ScavengingZonesChecks()
{
    Near(TwoStrokeSimulator.ExhaustJetShare(0, .2, .8), 0, 0, "zero jet access");
    Near(TwoStrokeSimulator.ExhaustJetShare(1, 0, .8), 0, 0, "empty jet cannot supply exhaust");
    Near(TwoStrokeSimulator.ExhaustJetShare(1, .2, .8), .2, 1e-15, "equal specific access gives inventory weighting");
    Near(TwoStrokeSimulator.ExhaustJetShare(4, .2, .8), .5, 1e-15, "weighted access matches equal contributions");
    var fresh = SpeciesThermodynamics.FreshMixture(14.7);
    var residual = SpeciesThermodynamics.ExhaustMixture(20);
    double[] jetSpecies = new double[SpeciesThermodynamics.ExtendedCount];
    double[] bulkSpecies = new double[SpeciesThermodynamics.ExtendedCount];
    for (int i = 0; i < SpeciesThermodynamics.Count; i++)
    {
        jetSpecies[i] = fresh[i] * .00008;
        bulkSpecies[i] = residual[i] * .00012;
    }
    var jet = new ScavengingZoneState(jetSpecies, SpeciesThermodynamics.Energy(jetSpecies, 700), .000075);
    var bulk = new ScavengingZoneState(bulkSpecies, SpeciesThermodynamics.Energy(bulkSpecies, 1100), .000005);
    var mixed = ScavengingZones.Mix(jet, bulk, .015, .02);
    for (int i = 0; i < jetSpecies.Length; i++)
        Near(mixed.Jet.SpeciesKg[i] + mixed.Bulk.SpeciesKg[i], jet.SpeciesKg[i] + bulk.SpeciesKg[i],
            1e-15, $"two-zone exchange species {i} conservation");
    Near(mixed.Jet.InternalEnergyJ + mixed.Bulk.InternalEnergyJ, jet.InternalEnergyJ + bulk.InternalEnergyJ,
        1e-12, "two-zone exchange internal-energy conservation");
    Near(mixed.Jet.FreshTracerKg + mixed.Bulk.FreshTracerKg, jet.FreshTracerKg + bulk.FreshTracerKg,
        1e-15, "two-zone fresh-tracer conservation");
    Check(Math.Abs(mixed.Jet.SpeciesKg[0] / mixed.Jet.MassKg - mixed.Bulk.SpeciesKg[0] / mixed.Bulk.MassKg) <
        Math.Abs(jet.SpeciesKg[0] / jet.MassKg - bulk.SpeciesKg[0] / bulk.MassKg),
        "finite two-zone exchange reduces the jet/bulk composition difference");
    double initialDifference = jet.SpeciesKg[0] / jet.MassKg - bulk.SpeciesKg[0] / bulk.MassKg;
    double finalDifference = mixed.Jet.SpeciesKg[0] / mixed.Jet.MassKg - mixed.Bulk.SpeciesKg[0] / mixed.Bulk.MassKg;
    double exactDifference = initialDifference * Math.Exp(-.015 * (1 / jet.MassKg + 1 / bulk.MassKg) * .02);
    Near(finalDifference, exactDifference, 2e-14,
        "two-zone exchange reproduces the analytical exponential concentration-relaxation solution");
    var closure = ScavengingZones.ClosePressure(mixed.Jet, mixed.Bulk, .0001);
    Near(closure.JetVolumeM3 + closure.BulkVolumeM3, .0001, 1e-16, "two-zone volume closure");
    Near(closure.PressurePa * closure.JetVolumeM3,
        mixed.Jet.MassKg * SpeciesThermodynamics.GasConstant(mixed.Jet.SpeciesKg) * closure.JetTemperatureK,
        1e-10, "two-zone common-pressure ideal-gas closure");
    var empty = new ScavengingZoneState(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);
    var emptyClosure = ScavengingZones.ClosePressure(empty, mixed.Bulk, .0001);
    Near(emptyClosure.JetVolumeM3, 0, 0, "empty-zone activation limit");
    Near(emptyClosure.BulkVolumeM3, .0001, 1e-16, "single-active-zone volume limit");
    var zero = new double[SpeciesThermodynamics.ExtendedCount];
    var zeroRate = new ScavengingZoneRate(zero, 0, 0);
    var compression = ScavengingZones.CloseRates(mixed.Jet, mixed.Bulk, zeroRate, zeroRate,
        .0001, -.0002);
    Near(compression.JetVolumeM3PerS + compression.BulkVolumeM3PerS, -.0002, 1e-16,
        "15C coupled mechanical rates close the piston volume derivative");
    Near(compression.JetInternalEnergyJPerS + compression.BulkInternalEnergyJPerS,
        closure.PressurePa * .0002, 1e-10, "15C zone p dV work sums to piston work");
    const double h = 1e-7;
    var compressedJet = mixed.Jet with { InternalEnergyJ = mixed.Jet.InternalEnergyJ + compression.JetInternalEnergyJPerS * h };
    var compressedBulk = mixed.Bulk with { InternalEnergyJ = mixed.Bulk.InternalEnergyJ + compression.BulkInternalEnergyJPerS * h };
    double finiteDifferencePressureRate = (ScavengingZones.ClosePressure(compressedJet, compressedBulk,
        .0001 - .0002 * h).PressurePa - closure.PressurePa) / h;
    Near(finiteDifferencePressureRate, compression.PressurePaPerS,
        Math.Abs(compression.PressurePaPerS) * 2e-4,
        "15C pressure-work RHS matches finite-difference variable-cp compression");
    var packetMasses = new double[SpeciesThermodynamics.ExtendedCount];
    for (int i = 0; i < SpeciesThermodynamics.Count; i++) packetMasses[i] = fresh[i] * 1e-15;
    const double packetTemperature = 550, packetPressure = 100000;
    double packetEnthalpy = Enumerable.Range(0, packetMasses.Length)
        .Sum(i => packetMasses[i] * SpeciesThermodynamics.H(i, packetTemperature));
    var born = ScavengingZones.FromInflow(packetMasses, packetEnthalpy, 0.8e-15, packetPressure);
    Near(SpeciesThermodynamics.Temperature(born.SpeciesKg.Select(x => x / born.MassKg).ToArray(),
        born.InternalEnergyJ / born.MassKg), packetTemperature, 1e-7,
        "15C empty-zone birth recovers inflow temperature through Hâˆ’pÎ”V down to 1eâˆ’15 kg");
    Check(ScavengingZones.ClosePressure(born, mixed.Bulk, .0001).JetVolumeM3 > 0,
        "15C every positive jet inventory has its thermodynamic pressure volume");
    foreach (double scale in new[] { 1e-15, 1e-13, 1e-11, 1e-9, 1e-7 })
    {
        var scaledSpecies = packetMasses.Select(m => m * scale / 1e-15).ToArray();
        var scaledBirth = ScavengingZones.FromInflow(scaledSpecies,
            Enumerable.Range(0, scaledSpecies.Length).Sum(i => scaledSpecies[i] * SpeciesThermodynamics.H(i, packetTemperature)),
            .8 * scale, packetPressure);
        double birthPressure = ScavengingZones.ClosePressure(scaledBirth, mixed.Bulk, .0001).PressurePa;
        double expectedPressure = (mixed.Bulk.MassKg * SpeciesThermodynamics.GasConstant(mixed.Bulk.SpeciesKg) *
            SpeciesThermodynamics.Temperature(mixed.Bulk.SpeciesKg, mixed.Bulk.InternalEnergyJ) +
            scaledBirth.MassKg * SpeciesThermodynamics.GasConstant(scaledBirth.SpeciesKg) * packetTemperature) / .0001;
        Near(birthPressure, expectedPressure, Math.Abs(expectedPressure) * 1e-12,
            $"15C pressure-volume closure across mass decade {scale:E1}");
        Near(SpeciesThermodynamics.Temperature(scaledBirth.SpeciesKg.Select(x => x / scaledBirth.MassKg).ToArray(),
            scaledBirth.InternalEnergyJ / scaledBirth.MassKg), packetTemperature, 1e-7,
            $"15C temperature recovery across mass decade {scale:E1}");
    }
    var belowActivation = new ScavengingZoneState(packetMasses.Select(m => m * .9e5).ToArray(),
        SpeciesThermodynamics.Energy(packetMasses.Select(m => m * .9e5).ToArray(), packetTemperature), 0);
    var aboveActivation = new ScavengingZoneState(packetMasses.Select(m => m * 1.1e5).ToArray(),
        SpeciesThermodynamics.Energy(packetMasses.Select(m => m * 1.1e5).ToArray(), packetTemperature), 0);
    double pBelowActivation = ScavengingZones.ClosePressure(belowActivation, mixed.Bulk, .0001).PressurePa;
    double pAboveActivation = ScavengingZones.ClosePressure(aboveActivation, mixed.Bulk, .0001).PressurePa;
    double expectedActivationDelta = (aboveActivation.MassKg - belowActivation.MassKg) *
        SpeciesThermodynamics.GasConstant(packetMasses) * packetTemperature / .0001;
    Near(pAboveActivation - pBelowActivation, expectedActivationDelta, 1e-8,
        "15C pressure follows the smooth ideal-gas slope through the former 1e-10 kg activation threshold");
    var jetSourceSpecies = new double[SpeciesThermodynamics.ExtendedCount];
    var bulkSourceSpecies = new double[SpeciesThermodynamics.ExtendedCount];
    double transferRate = 1e-5;
    for (int i = 0; i < jetSourceSpecies.Length; i++)
    {
        jetSourceSpecies[i] = -transferRate * mixed.Jet.SpeciesKg[i] / mixed.Jet.MassKg;
        bulkSourceSpecies[i] = -jetSourceSpecies[i];
    }
    double donorEnthalpyRate = -transferRate * SpeciesThermodynamics.Enthalpy(mixed.Jet.SpeciesKg,
        closure.JetTemperatureK);
    var jetExchange = new ScavengingZoneRate(jetSourceSpecies, donorEnthalpyRate, -transferRate *
        mixed.Jet.FreshTracerKg / mixed.Jet.MassKg);
    var bulkExchange = new ScavengingZoneRate(bulkSourceSpecies, -donorEnthalpyRate, -jetExchange.FreshTracerKgPerS);
    Near(jetSourceSpecies.Sum() + bulkSourceSpecies.Sum(), 0, 1e-18,
        "15C finite interzone transfer applies one mass source with opposite signs");
    Near(jetExchange.FreshTracerKgPerS + bulkExchange.FreshTracerKgPerS, 0, 0,
        "15C finite interzone transfer applies the identical tracer source at both zones");
    var exchanged = ScavengingZones.CloseRates(mixed.Jet, mixed.Bulk, jetExchange, bulkExchange, .0001, 0);
    Near(exchanged.JetVolumeM3PerS + exchanged.BulkVolumeM3PerS, 0, 1e-15,
        "15C finite interzone transfer maintains fixed total volume");
    Near(exchanged.JetInternalEnergyJPerS + exchanged.BulkInternalEnergyJPerS, 0, 1e-10,
        "15C finite interzone transfer conserves energy including common-pressure work");
    Console.WriteLine($"PASS 15C two-zone exchange: mass={jet.MassKg + bulk.MassKg:E3} kg, " +
        $"energy={jet.InternalEnergyJ + bulk.InternalEnergyJ:E6} J, common_pressure={closure.PressurePa:F1} Pa, " +
        $"compression_dpdt={compression.PressurePaPerS:E6} Pa/s, activation_T=550 K, " +
        $"jet_volume={closure.JetVolumeM3:E3} m3");
}

static void TwoStrokeStateLabelChecks()
{
    var basis = TwoStrokeConfiguration.RecoveryExample;
    var configuration = basis with
    {
        IndependentTransfers = new TransferDuctSet([
            new(new DuctGeometry(.12, .030, .026, 12), .5),
            new(new DuctGeometry(.22, .026, .033, 20), .5)]),
        Numerics = basis.Numerics with { Exterior = ExteriorBoundary.PressureReservoir }
    };
    configuration.Validate();
    int width = SpeciesThermodynamics.ExtendedCount + 3;
    int intakeOffset = 4 * SpeciesThermodynamics.ExtendedCount + 14;
    int outletOffset = intakeOffset + configuration.IntakeDuct.Cells * width;
    int transferOffset = outletOffset + configuration.Expansion.Cells * width;
    string exhaust = TwoStrokeSimulator.DescribeStateComponent(configuration, 5000,
        outletOffset + SpeciesThermodynamics.ExtendedCount + 1);
    string secondTransfer = TwoStrokeSimulator.DescribeStateComponent(configuration, 5000,
        transferOffset + 12 * width + SpeciesThermodynamics.ExtendedCount + 1);
    Check(exhaust == "escape · celda 1 · energía",
        $"2T periodicity dominant maps exhaust indices inside the exhaust mesh (actual='{exhaust}', N={SpeciesThermodynamics.ExtendedCount}, intakeOffset={intakeOffset}, outletOffset={outletOffset})");
    Check(secondTransfer == "transfer rama 2 · celda 1 · energía",
        "2T periodicity dominant identifies transfer runner rather than mislabeling it as exhaust");
    Console.WriteLine("PASS 2T state labels: exhaust and independent transfer branches are mapped to their actual meshes");
}

static void TransferOpposingBranchChecks()
{
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double[] Pad(double[] composition) => [.. composition, 0, 0];
    var fresh = Pad(SpeciesThermodynamics.FreshMixture(14.7));
    var exhaust = Pad(SpeciesThermodynamics.ExhaustMixture(20));
    var definitions = new[]
    {
        new TransferDuctPath(new DuctGeometry(.12, .030, .030, 24), .5),
        new TransferDuctPath(new DuctGeometry(.12, .030, .030, 24), .5)
    };
    double NetAtBothEnds(TransferDuctPath definition, double ductPressure, double[] ductMix,
        double[] caseMix, double[] cylinderMix)
    {
        var system = new TransferDuctMeshSet(new TransferDuctSet([definition]), gas, DuctScheme.Muscl, 0,
            TwoStrokeConfiguration.RecoveryExample.Geometry, TwoStrokeConfiguration.RecoveryExample.Transfer);
        var state = new double[system.Size];
        for (int cell = 0; cell < definition.Geometry.Cells; cell++)
            gas.Encode(state.AsSpan(cell * gas.Size, gas.Size), ductMix, ductPressure, 500, 0, ductMix == fresh ? 1 : 0);
        var rate = new double[system.Size]; var caseFlux = new double[gas.Size]; var cylinderFlux = new double[gas.Size];
        var caseValues = new double[gas.Size]; var cylinderValues = new double[gas.Size];
        var caseState = gas.Encode(caseValues, caseMix, 100000, 320, 0, 1);
        var cylinderState = gas.Encode(cylinderValues, cylinderMix, 100000, 320, 0, 0);
        system.Rates(state, rate, 180, caseValues, caseState, cylinderValues, cylinderState,
            caseFlux, cylinderFlux);
        return SpeciesThermodynamics.TotalMass(caseFlux.AsSpan(0, gas.SpeciesCount)) +
            SpeciesThermodynamics.TotalMass(cylinderFlux.AsSpan(0, gas.SpeciesCount));
    }

    double fromHighBranch = NetAtBothEnds(definitions[0], 130000, fresh, fresh, exhaust);
    double toLowBranch = NetAtBothEnds(definitions[1], 80000, exhaust, fresh, exhaust);
    Check(fromHighBranch > 0 && toLowBranch < 0,
        $"parallel transfers carry opposing branch flows with different donor compositions ({fromHighBranch:E3}, {toLowBranch:E3} kg/s)");
    double low = 80000, high = 100000;
    for (int iteration = 0; iteration < 36; iteration++)
    {
        double middle = .5 * (low + high);
        if (fromHighBranch + NetAtBothEnds(definitions[1], middle, exhaust, fresh, exhaust) < 0) low = middle;
        else high = middle;
    }
    double balancedReturn = NetAtBothEnds(definitions[1], .5 * (low + high), exhaust, fresh, exhaust);
    Check(Math.Abs(fromHighBranch + balancedReturn) < 1e-7,
        "counterflow branches with different species close to zero net mass while retaining nonzero gross exchange");
    double unbalancedNet = fromHighBranch + toLowBranch;
    Check(Math.Abs(unbalancedNet) > 1e-4,
        "counterflow branches retain the signed nonzero net-flow case as well as gross delivery and return");
    Console.WriteLine($"PASS transfer branch directions: delivered={fromHighBranch:E4} kg/s returned={-toLowBranch:E4} kg/s " +
        $"net={unbalancedNet:E4} kg/s; balanced_return_p={.5 * (low + high):F1} Pa");
}

static void TransferFaceContractChecks()
{
    var basis = TwoStrokeConfiguration.RecoveryExample;
    var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
    double[] fresh = [.. SpeciesThermodynamics.FreshMixture(14.7), 0, 0];
    double[] exhaust = [.. SpeciesThermodynamics.ExhaustMixture(20), 0, 0];
    var closed = new PistonPort(.05, .004, .02, .0004, .8);
    var open = new PistonPort(0, .02, .02, .0004, .8);
    var first = new TransferDuctPath(new DuctGeometry(.12, .030, .030, 16), 1)
    { CrankcaseFace = closed, CylinderFace = open, CylinderPhaseDeg = 0, Jet = new("synthetic-1", 40, 15, 20, .012) };
    var system = new TransferDuctMeshSet(new TransferDuctSet([first]), gas, DuctScheme.Muscl, 0,
        basis.Geometry, basis.Transfer);
    var state = new double[system.Size];
    system.Initialize(state, fresh, 100000, 320);
    var rate = new double[system.Size]; var caseFlux = new double[gas.Size]; var cylinderFlux = new double[gas.Size];
    var caseValues = new double[gas.Size]; var cylinderValues = new double[gas.Size];
    var caseState = gas.Encode(caseValues, fresh, 100000, 320, 0, 1);
    var cylinderState = gas.Encode(cylinderValues, exhaust, 140000, 700, 0, 0);
    system.Rates(state, rate, 120, caseValues, caseState, cylinderValues, cylinderState, caseFlux, cylinderFlux);
    Check(caseFlux.Take(gas.SpeciesCount).All(x => x == 0) &&
        SpeciesThermodynamics.TotalMass(cylinderFlux.AsSpan(0, gas.SpeciesCount)) < 0,
        "a closed crankcase face and independently open cylinder face admit cylinder-to-duct reflux only");
    var jet = system.ObserveJets()!.Single();
    Check(jet.Geometry.Id == "synthetic-1" && jet.VelocityMps < 0 && jet.DensityKgPerM3 > 0 &&
        jet.MomentumFluxN?.InwardRadial < 0, "TransferJet reverse donor and signed momentum");
    Near(jet.MassKgPerS, SpeciesThermodynamics.TotalMass(cylinderFlux.AsSpan(0, gas.SpeciesCount)), 0,
        "TransferJet observes the accepted face");
    Near(jet.EnthalpyW, cylinderFlux[gas.Energy], 0, "TransferJet observes accepted enthalpy");
    var areas = system.ObserveAreas().Single();
    Check(areas.Branch == 1 && areas.CrankcaseEffectiveM2 == 0 && areas.CylinderEffectiveM2 > 0,
        "closed crankcase and open cylinder face effective areas are independent");
    double constantFaceFlow = Math.Abs(SpeciesThermodynamics.TotalMass(cylinderFlux.AsSpan(0, gas.SpeciesCount)));
    for (int k = 0; k < gas.SpeciesCount; k++)
    {
        double storage = 0;
        for (int cell = 0; cell < system.Cells; cell++) storage += rate[cell * gas.Size + k] * system.CellVolume(cell);
        Near(caseFlux[k] + cylinderFlux[k] + storage, 0,
            1e-10 * Math.Max(1, Math.Abs(cylinderFlux[k])), $"independent-face species conservation {k}");
    }

    var profiled = open with
    {
        WidthProfile = [new(0, .004), new(.01, .008), new(.02, .012)],
        WidthProfileSource = "synthetic-transfer-face",
        WidthProfileSha256 = new string('a', 64)
    };
    var mapMetadata = new DischargeMapMetadata("port_open_area", "upstream_stagnation_to_downstream_static",
        "both", "opening_fraction,pressure_ratio,dimensionless", "synthetic 15B transfer-face capacity map",
        "ports-v4-equivalent-capacity-v1", "stage15-transfer-face-test");
    var lowCdMap = new DischargeMap(mapMetadata,
    [new(0,.2,.3), new(0,1,.3), new(1,.2,.3), new(1,1,.3)]);
    var mappedSystem = new TransferDuctMeshSet(new TransferDuctSet([first with
    {
        CylinderFace = open with { PortsV4DischargeMap = lowCdMap }
    }]), gas, DuctScheme.Muscl, 0, basis.Geometry, basis.Transfer);
    var mappedState = new double[mappedSystem.Size];
    mappedSystem.Initialize(mappedState, fresh, 100000, 320);
    var mappedRate = new double[mappedState.Length];
    var mappedCaseFlux = new double[gas.Size]; var mappedCylinderFlux = new double[gas.Size];
    mappedSystem.Rates(mappedState, mappedRate, 120, caseValues, caseState, cylinderValues, cylinderState,
        mappedCaseFlux, mappedCylinderFlux);
    var mappedArea = mappedSystem.ObserveAreas().Single();
    Check(mappedArea.CylinderEffectiveM2 > 0 && mappedArea.CylinderEffectiveM2 < areas.CylinderEffectiveM2 &&
        mappedArea.CylinderEffectiveM2 == mappedSystem.LastMapDiagnostics.Single().EffectiveAreaM2,
        "mapped face reports solver equivalent capacity rather than nominal geometric area");
    double mappedFaceFlow = Math.Abs(SpeciesThermodynamics.TotalMass(mappedCylinderFlux.AsSpan(0, gas.SpeciesCount)));
    Check(mappedFaceFlow > 0 && mappedFaceFlow < constantFaceFlow,
        "ports-v4 transfer-face Cd map modifies the accepted flux through its implicit equivalent capacity");
    var mappedLeft = new TransferDuctMeshSet(new TransferDuctSet([first with
    {
        CrankcaseFace = open with { PortsV4DischargeMap = lowCdMap }, CylinderFace = closed
    }]), gas, DuctScheme.Muscl, 0, basis.Geometry, basis.Transfer);
    foreach (double pressure in new[] { 120000d, 80000d })
    {
        var caseDonor = gas.EncodeFace(caseValues, fresh, pressure, 330, 0, 1);
        mappedLeft.Rates(mappedState, mappedRate, 120, caseValues, caseDonor, cylinderValues, cylinderState,
            mappedCaseFlux, mappedCylinderFlux);
        double caseMassRate = mappedCaseFlux.Take(gas.SpeciesCount).Sum();
        Check(Math.Sign(caseMassRate) == Math.Sign(100000 - pressure) &&
            mappedCylinderFlux.Take(gas.SpeciesCount).All(x => x == 0),
            "mapped crankcase face uses the left-face mass sign in delivery and reversal");
        for (int k = 0; k < gas.SpeciesCount; k++)
        {
            double storage = 0;
            for (int cell = 0; cell < mappedLeft.Cells; cell++)
                storage += mappedRate[cell * gas.Size + k] * mappedLeft.CellVolume(cell);
            Near(storage + mappedCaseFlux[k], 0, 1e-12, "mapped left face conserves each species");
        }
    }
    var pathSet = new TransferDuctSet([
        first with { AreaFraction = .4, CylinderFace = profiled, CylinderPhaseDeg = 3 },
        new TransferDuctPath(new DuctGeometry(.18, .026, .034, 20), .6)
        { CrankcaseFace = closed, CylinderFace = profiled, CrankcasePhaseDeg = -2, CylinderPhaseDeg = -2 }
    ]);
    var faceConfiguration = basis with { IndependentTransfers = pathSet };
    faceConfiguration.Validate();
    var legacyMetadata = new DischargeMapMetadata("port_open_area", "upstream_stagnation_to_downstream_static",
        "both", "opening_fraction,pressure_ratio,dimensionless", "legacy map must not be ignored by 1D transfers",
        "two-stroke-0d-isentropic-nozzle", "legacy-contract-test");
    var ignoredLegacyMap = new DischargeMap(legacyMetadata,
        [new(0,.2,.7), new(0,1,.7), new(1,.2,.7), new(1,1,.7)]);
    bool legacyMapRejected = false;
    try
    {
        (faceConfiguration with { Transfer = basis.Transfer with { DischargeMap = ignoredLegacyMap } }).Validate();
    }
    catch (ArgumentException) { legacyMapRejected = true; }
    Check(legacyMapRejected, "independent 1D transfers reject aggregate legacy maps instead of silently ignoring them");
    string path = Path.Combine(AppContext.BaseDirectory, $"transfer-faces-{Guid.NewGuid():N}.json");
    try
    {
        TwoStrokeFiles.Save(path, new(faceConfiguration, null));
        Check(TwoStrokeFiles.Load(path).Current == faceConfiguration,
            "independent transfer faces, phase and profile provenance survive project round trip");
    }
    finally { File.Delete(path); }
    Console.WriteLine("PASS transfer face contracts: independent openings, reflux donor and width-profile provenance");
}

static void TransferTimingChecks()
{
    var c = TwoStrokeConfiguration.RecoveryExample;
    var path = new TransferDuctPath(new DuctGeometry(.12,.03,.03,16),1);
    var nominal = c with { IndependentTransfers = new TransferDuctSet([path with { CylinderPhaseDeg=5 }]) };
    nominal.Validate();
    nominal.ValidateOperatingPoint(5000);
    var (open,close) = TwoStrokeConfiguration.TransferFaceWindow(c.Geometry,c.Transfer,5);
    Near(open,c.Transfer.Opening(c.Geometry)-5,1e-12,"inherited face opening is phased");
    Near(close,360-c.Transfer.Opening(c.Geometry)-5,1e-12,"inherited face closing is phased");
    foreach (double phase in new[]{-180d,180d})
    {
        var bad = nominal with { IndependentTransfers = new TransferDuctSet([path with { CylinderPhaseDeg=phase }]),
            Speeds=new(5000,5000,1) };
        bad.Validate();
        var run = TwoStrokeSimulator.Sweep(bad,false).Runs.Single();
        Check(run.Status==TwoStrokeRunStatus.OutsideDomain && run.Failure!.Contains("transfer 1"),
            "combustion overlapping independent cylinder transfer is rejected before integration");
    }
    foreach(int rpm in new[]{2000,4000,6000})
    {
        var time = PrescribedBurnTiming.From(20,0,.002,null,2,rpm);
        var angle = PrescribedBurnTiming.From(20,0,.002,36,2,rpm);
        Near(time.DurationDeg,6*rpm*.002,1e-12,"time law angular duration");
        Near(angle.DurationDeg,36,1e-12,"angular law");
        foreach(var x in new[]{time,angle})
            Near(HeatRelease.Fraction((x.Ca50Deg-x.StartDeg)/x.DurationDeg,2),.5,1e-12,"CA50 inverse");
    }
    Console.WriteLine("PASS inherited transfer events, combustion window guard and prescribed phase conversion");
}

static void Galindo2011CombustionChecks()
{
    var baseline = Galindo2011Combustion.Estimate(1.2, 17, 20, .05);
    Check(baseline.DurationDeg > 5 && baseline.DurationDeg < 120 && baseline.WiebeExponent > 0,
        "Galindo global correlation returns a positive duration and shape");
    var denser = Galindo2011Combustion.Estimate(1.8, 17, 20, .05);
    var moreResidual = Galindo2011Combustion.Estimate(1.2, 17, 20, .15);
    Check(denser.DurationDeg < baseline.DurationDeg, "higher spark density shortens the published burn angle");
    Check(moreResidual.DurationDeg > baseline.DurationDeg && moreResidual.WiebeExponent > baseline.WiebeExponent,
        "higher residual fraction lengthens the published burn and changes its form factor");
    bool invalidRejected = false;
    try { Galindo2011Combustion.Estimate(1.2, 17, 20, .5); }
    catch (Dino2.Core.FourStroke.ModelDomainException) { invalidRejected = true; }
    Check(invalidRejected, "Galindo correlation rejects the residual fraction singularity without clipping");

    var highResidual = TwoStrokeConfiguration.Example with
    {
        Speeds = new(5000, 5000, 1),
        Combustion = TwoStrokeConfiguration.Example.Combustion with
        { Correlation = TwoStrokeCombustionCorrelation.Galindo2011Global }
    };
    var highResidualRun = TwoStrokeSimulator.Sweep(highResidual, trace: false).Runs.Single();
    Check(highResidualRun.Status == TwoStrokeRunStatus.OutsideDomain && highResidualRun.Failure!.Contains("x_r="),
        "high residual cycle reports the correlation domain boundary as OutsideDomain");

    var cartwrightPath = Path.Combine("evidence", "2t-physical-domain-discharge-development", "runs", "cartwright-A.json");
    var cartwrightBase = TwoStrokeFiles.Load(cartwrightPath).Current;
    var source = cartwrightBase with
    {
        CrankcaseMinimumM3 = TwoStrokeConfiguration.Example.CrankcaseMinimumM3,
        Intake = new(145000, 320),
        Transfer = TwoStrokeConfiguration.Example.Transfer with { RoofM = .030, HeightM = .020, ThroatM2 = .001, Cd = .85 },
        Combustion = cartwrightBase.Combustion with
        { Correlation = TwoStrokeCombustionCorrelation.Galindo2011Global, DurationDeg = null, Wiebe = null,
            PartialOxidation = null, AirFuelRatio = SpeciesThermodynamics.StoichiometricAfr }
    };
    source.Validate();
    var run = TwoStrokeSimulator.Simulate(source, source.Speeds.Start, trace: true);
    var reference = TwoStrokeSimulator.Simulate(source with
    { Combustion = source.Combustion with { Correlation = null } }, source.Speeds.Start, trace: false);
    Check(run.PeriodicError < source.Numerics.PeriodicTolerance && run.CombustionPhases is not null,
        "Galindo residual-dependent duration integrates to a periodic cycle with ordered burn phases");
    var phases = run.CombustionPhases!;
    var correlation = run.CombustionCorrelation!;
    Check(phases.Ca10DegAtdc < phases.Ca50DegAtdc && phases.Ca50DegAtdc < phases.Ca90DegAtdc,
        "Galindo burn phases are ordered");
    Check(correlation.ResidualFraction < 1 / 2.06 &&
        correlation.DurationDeg > 5 && correlation.WiebeExponent > 0 && correlation.Reference == Galindo2011Combustion.Reference,
        "periodic point records the actual correlation inputs, output and literature provenance");
    Check(run.Balance.MassKg is > -1e-12 and < 1e-12 && Math.Abs(run.Balance.EnergyJ) < 1e-7,
        "Galindo correlation preserves existing cycle mass and energy closure");
    Check(reference.PeriodicError < source.Numerics.PeriodicTolerance &&
        Math.Abs(reference.Balance.MassKg) < 1e-12 && Math.Abs(reference.Balance.EnergyJ) < 1e-7,
        "Dino2 1.9 prescribed-Wiebe reference remains periodic and conservative");
    var fineNumerics = source with { Numerics = source.Numerics with { MaximumStepDeg = .25 } };
    var fine = TwoStrokeSimulator.Simulate(fineNumerics, fineNumerics.Speeds.Start, trace: true);
    Check(fine.CombustionCorrelation is { } fineCorrelation &&
        Math.Abs(fineCorrelation.DurationDeg - correlation.DurationDeg) < .05 &&
        fine.CombustionPhases is { } finePhases && Math.Abs(finePhases.Ca50DegAtdc - phases.Ca50DegAtdc) < .5 &&
        Math.Abs(fine.ShaftPowerW - run.ShaftPowerW) / Math.Max(1, Math.Abs(fine.ShaftPowerW)) < .01,
        "Galindo cycle and dynamic combustion endpoint converge under temporal refinement");
    var roundTrip = JsonSerializer.Deserialize<TwoStrokeConfiguration>(JsonSerializer.Serialize(source))!;
    Check(roundTrip.Combustion.Correlation == TwoStrokeCombustionCorrelation.Galindo2011Global,
        "Galindo model selection survives project JSON persistence");
    var csvPath = Path.Combine("evidence", "dino2-2.0", $".galindo-{Guid.NewGuid():N}.csv");
    try
    {
        var sweep = new TwoStrokeSweep(source, [new TwoStrokeRun(run.Rpm, run, null, TwoStrokeRunStatus.Periodic)], source.Revision);
        TwoStrokeFiles.Export(csvPath, sweep);
        using var parser = new Microsoft.VisualBasic.FileIO.TextFieldParser(csvPath);
        parser.SetDelimiters(",");
        var header = parser.ReadFields()!;
        var fields = parser.ReadFields()!;
        Check(header.Length == fields.Length &&
            fields[Array.IndexOf(header, "combustion_correlation_json")].Contains("Galindo2011Global"),
            "2T CSV export keeps the computed combustion correlation diagnostics aligned");
    }
    finally { if (File.Exists(csvPath)) File.Delete(csvPath); }
    Console.WriteLine(FormattableString.Invariant(
        $"PASS Galindo 2011 global correlation: analytic duration={baseline.DurationDeg:F3} deg, m={baseline.WiebeExponent:F4}, integrated duration={correlation.DurationDeg:F3} deg, x_r={correlation.ResidualFraction:F4}, periodic={run.PeriodicError:E3}, mass={run.Balance.MassKg:E3} kg, energy={run.Balance.EnergyJ:E3} J, refined delta power={(fine.ShaftPowerW-run.ShaftPowerW)/run.ShaftPowerW:P3}"));
    Console.WriteLine(FormattableString.Invariant(
        $"SYNTHETIC-1.9 rpm={reference.Rpm} power={reference.ShaftPowerW:F3} W torque={reference.ShaftTorqueNm:F4} Nm imep={reference.ImepPa:F1} Pa peakP={reference.PeakPressurePa:F1} Pa fresh={reference.FreshTrappedKg:E6} kg residual={reference.ResidualMassKg:E6} kg scavEff={reference.ScavengingEfficiency:F5} periodic={reference.PeriodicError:E3} mass={reference.Balance.MassKg:E3} kg energy={reference.Balance.EnergyJ:E3} J"));
    Console.WriteLine(FormattableString.Invariant(
        $"SYNTHETIC-2.0 rpm={run.Rpm} power={run.ShaftPowerW:F3} W torque={run.ShaftTorqueNm:F4} Nm imep={run.ImepPa:F1} Pa peakP={run.PeakPressurePa:F1} Pa fresh={run.FreshTrappedKg:E6} kg residual={run.ResidualMassKg:E6} kg scavEff={run.ScavengingEfficiency:F5} periodic={run.PeriodicError:E3} mass={run.Balance.MassKg:E3} kg energy={run.Balance.EnergyJ:E3} J"));
}

static void AcousticModelsChecks()
{
    const double ka = .01;
    var unflanged = AcousticModels.LowFrequencyRadiationImpedance(ka, false);
    var flanged = AcousticModels.LowFrequencyRadiationImpedance(ka, true);
    var apertureDc = AcousticModels.PassiveApertureImpedance(0, 2e5, 4e8);
    var apertureAc = AcousticModels.PassiveApertureImpedance(200, 2e5, 4e8);
    Near(apertureDc.Real, 4e8, 0, "incremental aperture impedance preserves its declared DC resistance");
    Near(apertureAc.Imaginary, 4e7, 0, "compact aperture inertance has the exp(iÏ‰t) positive phase sign");
    Check(apertureDc.Real >= 0 && apertureAc.Real >= 0, "incremental acoustic impedance is passive across DC and AC");
    Near(unflanged.Real, ka * ka / 4, 1e-15, "unflanged radiation resistance low-ka reference");
    Near(unflanged.Imaginary, .6133 * ka, 1e-15, "unflanged radiation inertance low-ka reference");
    Near(flanged.Real, ka * ka / 2, 1e-15, "flanged radiation resistance low-ka reference");
    Near(flanged.Imaginary, .8216 * ka, 1e-15, "flanged radiation inertance low-ka reference");
    foreach (var load in new[] { unflanged, flanged, new System.Numerics.Complex(1, 0), new System.Numerics.Complex(0, 10) })
        Check(AcousticModels.PowerTransmission(load) is >= 0 and <= 1,
            "passive radiation impedance has bounded pressure reflection and power transmission");
    bool activeRejected = false;
    try { AcousticModels.PowerTransmission(new(-.1, 0)); }
    catch (ArgumentOutOfRangeException) { activeRejected = true; }
    Check(activeRejected, "active acoustic termination is rejected by passive reference model");

    const double pressure = 1000, inertance = 2e5, resistance = 4e8, duration = 2e-4;
    var state = AcousticModels.AdvancePassiveAperture(pressure, inertance, resistance, new(0, 0), duration);
    double tau = inertance / resistance;
    double volume = pressure / resistance * (duration - tau * (1 - Math.Exp(-duration / tau)));
    double inputWork = pressure * volume;
    double dissipated = pressure * pressure / resistance * (duration - 2 * tau * (1 - Math.Exp(-duration / tau)) +
        tau * .5 * (1 - Math.Exp(-2 * duration / tau)));
    Near(inputWork, state.StoredEnergyJ + dissipated, inputWork * 1e-12,
        "causal passive aperture obeys acoustic input-work storage-dissipation identity");
    Check(state.VolumeFlowM3PerS >= 0 && state.StoredEnergyJ >= 0,
        "passive aperture state remains causal and nonnegative in stored energy");
    var wall = WallThermalModel.Advance(800, 300, 12, 3, 80, new(350), 2);
    Check(wall.State.TemperatureK > 350 && wall.State.TemperatureK < 800 && wall.GasToWallJ > 0 &&
        wall.EnvironmentToWallJ < 0, "wall thermal state responds causally to gas heating and environment loss");
    Near(wall.EnergyResidualJ, 0, 5e-12, "wall gas/environment/storage energy closes exactly for a constant-boundary step");
    foreach (double frequency in new[] { .3, 1d, 3d })
    {
        const double gasMean = 800, gasAmplitude = 5, ambient = 300, gasConductance = 12,
            environmentConductance = 3, wallCapacity = 80;
        int samplesPerCycle = 1200, warmupCycles = 12;
        double omega = 2 * Math.PI * frequency, dt = 1 / frequency / samplesPerCycle;
        double equilibrium = (gasConductance * gasMean + environmentConductance * ambient) /
            (gasConductance + environmentConductance);
        var wallState = new WallThermalState(equilibrium);
        double cosine = 0, sine = 0;
        for (int sample = 0; sample < samplesPerCycle * (warmupCycles + 1); sample++)
        {
            double tMid = (sample + .5) * dt;
            double gasBoundary = gasMean + gasAmplitude * Math.Cos(omega * tMid);
            var thermalStep = WallThermalModel.Advance(gasBoundary, ambient, gasConductance,
                environmentConductance, wallCapacity, wallState, dt);
            wallState = thermalStep.State;
            if (sample >= samplesPerCycle * warmupCycles)
            {
                double t = (sample + 1) * dt;
                cosine += (wallState.TemperatureK - equilibrium) * Math.Cos(omega * t);
                sine += (wallState.TemperatureK - equilibrium) * Math.Sin(omega * t);
            }
        }
        double measuredCos = 2 * cosine / samplesPerCycle, measuredSin = 2 * sine / samplesPerCycle;
        double measuredMagnitude = Math.Sqrt(measuredCos * measuredCos + measuredSin * measuredSin) / gasAmplitude;
        double measuredPhase = Math.Atan2(-measuredSin, measuredCos);
        double expectedMagnitude = gasConductance / Math.Sqrt(Math.Pow(gasConductance + environmentConductance, 2) +
            Math.Pow(omega * wallCapacity, 2));
        double expectedPhase = -Math.Atan2(omega * wallCapacity, gasConductance + environmentConductance);
        Near(measuredMagnitude, expectedMagnitude, 2e-5,
            $"pulsating wall thermal amplitude response at {frequency} Hz");
        Near(measuredPhase, expectedPhase, 2e-5,
            $"pulsating wall thermal phase response at {frequency} Hz");
        Console.WriteLine($"15D wall harmonic f={frequency:F1} Hz measured_gain={measuredMagnitude:F8} " +
            $"reference_gain={expectedMagnitude:F8} measured_phase_deg={measuredPhase * 180 / Math.PI:F6} " +
            $"reference_phase_deg={expectedPhase * 180 / Math.PI:F6}");
    }
    Console.WriteLine($"PASS 15D acoustic references: |R|={AcousticModels.PressureReflectionCoefficient(unflanged).Magnitude:F6}; " +
        $"input={inputWork:E4} J stored={state.StoredEnergyJ:E4} J dissipated={dissipated:E4} J; " +
        $"wall_T={wall.State.TemperatureK:F2} K wall_residual={wall.EnergyResidualJ:E3} J");
}

static void ExpansionReflection()
{
    const double length = 1.2, pressure = 100000, temperature = 300, amplitude = 300;
    double sound = Math.Sqrt(1.4 * 287 * temperature), density = pressure / (287 * temperature);
    double Diameter(double x) => .04 + .04 * Math.Clamp((x - .65) / .03, 0, 1);
    var gas = new GasEquation(1);
    foreach (int cells in new[] { 96, 192 })
    {
        var mesh = new DuctMesh(new(length, .04, .08, cells), gas, DuctScheme.Muscl, Diameter, [.65, .68]);
        var u = new double[mesh.Size];
        var a = new double[mesh.Size];
        var b = new double[mesh.Size];
        var star = new double[mesh.Size];
        var xl = new double[gas.Size];
        var xr = new double[gas.Size];
        for (int i = 0; i < cells; i++)
        {
            double x = (i + .5) * mesh.Dx;
            double pulse = amplitude * Math.Exp(-.5 * Math.Pow((x - .25) / .038, 2));
            double p = pressure + pulse;
            gas.Encode(u.AsSpan(i * gas.Size, gas.Size), [1], p, temperature * Math.Pow(p / pressure, 2.0 / 7),
                pulse / (density * sound), 0);
        }

        double Apply(double[] values, double[] rate)
        {
            mesh.Prepare(values);
            xl[gas.Momentum] = gas.WallPressure(mesh.BoundaryState(values, false, xl), false) * mesh.ReservoirArea;
            xr[gas.Momentum] = gas.WallPressure(mesh.BoundaryState(values, true, xr), true) * mesh.ValveArea;
            // BoundaryState loads a conservative face into its buffer. Only its pressure force crosses a wall.
            for (int i = 0; i < gas.Size; i++)
                if (i != gas.Momentum) xl[i] = xr[i] = 0;
            return mesh.Rates(values, rate, xl, xr);
        }

        double time = 0, incident = 0, reflected = 0, turnaround = 0;
        int probe = (int)(.45 / mesh.Dx);
        while (time < .0022)
        {
            double dt = .37 * Apply(u, a);
            for (int i = 0; i < u.Length; i++) star[i] = u[i] + dt * a[i];
            Apply(star, b);
            for (int i = 0; i < u.Length; i++) u[i] += dt * .5 * (a[i] + b[i]);
            time += dt;
            double dp = gas.Decode(u.AsSpan(probe * gas.Size, gas.Size)).Pressure - pressure;
            if (time < .001) incident = Math.Max(incident, dp);
            if (time > .0013 && dp < reflected) { reflected = dp; turnaround = time; }
        }
        double ratio = reflected / incident;
        // A step in area would give R=(A1-A2)/(A1+A2)=-0.6. A finite transition and the pulse bandwidth
        // allow a lower magnitude, with the returning rarefaction timed by the round trip to the diffuser.
        Check(incident > .8 * amplitude && ratio is < -.42 and > -.68, "expansion reflects a rarefaction of the expected order");
        Check(turnaround is > .00155 and < .00195, "expansion return time");
        Console.WriteLine($"2T segmented wave: {cells} cells, R={ratio:F4}, return={turnaround:E4} s.");
    }
}

static void Balance(TwoStrokePoint point)
{
    var b = point.Balance;
    Near(b.MassKg, 0, 2e-14, "mass");
    Near(b.CarbonKg, 0, 2e-14, "carbon");
    Near(b.HydrogenKg, 0, 2e-14, "hydrogen");
    Near(b.OxygenKg, 0, 2e-14, "oxygen");
    Near(b.NitrogenKg, 0, 2e-14, "nitrogen");
    Near(b.EnergyJ, 0, 1e-8, "energy");
    Near(b.FreshMarkerKg, 0, 2e-14, "tag");
    var s = b.SpeciesKg;
    Check(new[] { s.FuelKg, s.OxygenKg, s.NitrogenKg, s.CarbonDioxideKg, s.WaterKg,
        s.CarbonMonoxideKg, s.HydrogenKg }.All(x => Math.Abs(x) < 2e-14), "species stoichiometry");
}

static void ScientificCompatibilityChecks()
{
    var basis = TwoStrokeConfiguration.RecoveryExample;
    var map = new DischargeMap(new("port_open_area", "upstream_stagnation_to_downstream_static", "both",
        "opening_fraction,pressure_ratio,dimensionless", "compatibility regression", "two-stroke-0d-isentropic-nozzle", "test"),
        [new(0, .005, .1), new(0, 1, .1), new(1, .005, .1), new(1, 1, .1)]);
    var config = basis with { Transfer = basis.Transfer with { DischargeMap = map } };
    var current = ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, config.Revision);
    var rebuilt = current with { Build = "different-build+commit", SourceTree = "clean" };
    Check(ScientificCompatibility.Evaluate(rebuilt, TwoStrokeConfiguration.ModelId, config.Revision,
        config.Revision, 1).IsCompatible, "a build-only change preserves compatible scientific results");
    var historical = current with { NumericalRevision = config.Revision.Replace("-transfer-map-aggregate-v2", "") };
    Check(!ScientificCompatibility.Evaluate(historical, TwoStrokeConfiguration.ModelId, config.Revision,
        config.Revision, 1).IsCompatible, "old aggregate transfer-map revision is excluded after the Cd operator correction");
    Check(!ScientificCompatibility.Evaluate(null, TwoStrokeConfiguration.ModelId, config.Revision,
        config.Revision, 0).IsCompatible, "results without provenance are conservatively historical");
    Check(!ScientificCompatibility.Evaluate(current, TwoStrokeConfiguration.ModelId, config.Revision,
        config.Revision, 2).IsCompatible, "incompatible result persistence format is excluded");
    Check(!ScientificCompatibility.Evaluate(current, TwoStrokeConfiguration.ModelId, config.Revision,
        config.Revision, 1, stateCompatible: false).IsCompatible, "incompatible restart state is excluded");
    Check(config.Revision.Contains("-transfer-map-aggregate-v2", StringComparison.Ordinal) &&
        config.Stage15BRevision.Contains("ports-v4", StringComparison.Ordinal),
        "only aggregate transfer-map results advance revision for the Cd operator correction");

    string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "ports-v4-transfer-historical-project.json");
    var archived = TwoStrokeFiles.Load(fixture);
    var oldCurve = archived.CurrentResult ?? throw new Exception("Historical compatibility fixture has no result.");
    Check(archived.Current.Transfer.DischargeMap?.Points.Count == 4 &&
        Math.Abs(oldCurve.Runs.Single().Point!.ShaftPowerW - 5064.68711367464) < 1e-8,
        "historical aggregate transfer-map project opens with inputs and original cached power intact");
    Check(!TwoStrokeFiles.IsScientificallyCurrent(oldCurve),
        "historical aggregate transfer-map curve remains inspectable but cannot serve as a current result");
    var gridAConfiguration = archived.Current with { Speeds = new(5000, 5000, 1) };
    var gridBConfiguration = archived.Current with { Speeds = new(5000, 5000, 1000) };
    var gridA = TwoStrokeSimulator.Sweep(gridAConfiguration, false);
    var gridB = TwoStrokeSimulator.Sweep(gridBConfiguration, false);
    Check(TwoStrokeFiles.CanCompare(gridA, gridB) &&
        gridA.Runs.Single().Point!.ShaftPowerW == gridB.Runs.Single().Point!.ShaftPowerW,
        "recalculation with a one-point grid step change preserves the exact physical result");
    string roundTrip = Path.Combine(Path.GetTempPath(), "dino2-historical-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        TwoStrokeFiles.Save(roundTrip, archived);
        var reopened = TwoStrokeFiles.Load(roundTrip);
        Check(reopened.CurrentResult?.Provenance?.NumericalRevision == oldCurve.Provenance?.NumericalRevision &&
            reopened.CurrentResult?.Runs.Single().Point?.ShaftPowerW == oldCurve.Runs.Single().Point?.ShaftPowerW,
            "historical result provenance and values survive save/reopen unchanged");
        string comparison = roundTrip + ".current.ab.csv";
        TwoStrokeFiles.ExportComparison(comparison, gridA, gridB);
        string data = File.ReadLines(comparison).Single(line => line.StartsWith("5000,", StringComparison.Ordinal));
        Check(double.Parse(data.Split(',')[3], CultureInfo.InvariantCulture) == 0,
            "current recalculated A/B export reports zero delta after changing only a one-point RPM step");
        bool rejected = false;
        try { TwoStrokeFiles.ExportComparison(roundTrip + ".ab.csv", oldCurve, oldCurve); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "historical curve is rejected from A/B export");
    }
    finally { if (File.Exists(roundTrip)) File.Delete(roundTrip); }
}

static void BudgetCounterExportChecks()
{
    var configuration = MultiTwoStrokeConfiguration.Example(2);
    var diagnostic = new TwoStrokeConvergence(216, .0002, null, "shared exhaust", 246499, 30816);
    var checkpoint = new MultiTwoStrokeRestartState(MultiTwoStrokeConfiguration.RestartFingerprint(configuration),
        4000, configuration.Phases.Values(), 216, 280000, 246499, 33501, new double[2]);
    var run = new MultiTwoStrokeRun(4000, TwoStrokeRunStatus.WorkBudgetExceeded, null, "budget", diagnostic, 0)
        { RestartState = checkpoint };
    var sweep = new MultiTwoStrokeSweep(configuration, [run])
        { Provenance = ResultProvenance.Capture(MultiTwoStrokeConfiguration.ModelId, configuration.Revision) };
    string path = Path.Combine(Path.GetTempPath(), "dino2-budget-" + Guid.NewGuid().ToString("N") + ".csv");
    try
    {
        TwoStrokeFiles.ExportMulti(path, sweep);
        string[] lines = File.ReadAllLines(path);
        Check(lines.Single(line => line.StartsWith("rpm,status", StringComparison.Ordinal))
                .Contains("diagnostic_rejected_steps_through_last_cycle", StringComparison.Ordinal) &&
            lines[^1].EndsWith(",246499,30816,277315,280000,246499,33501", StringComparison.Ordinal),
            "CSV distinguishes completed-cycle diagnostic counters from accumulated restart checkpoint work");
    }
    finally { if (File.Exists(path)) File.Delete(path); }
}

static void BlairThermodynamicReversalChecks()
{
    static double[] Extended(double[] baseComposition) => [.. baseComposition, 0, 0];
    var fresh = Extended(SpeciesThermodynamics.FreshMixture(12.5));
    var residual = Extended([0, 0, .77, .15, .08]);
    var partialReturn = fresh.Select((x, i) => .25 * x + .75 * residual[i]).ToArray();
    const double pressure = 100000, temperature = 500, volume = .0001, dt = .01;
    double r = SpeciesThermodynamics.GasConstant(residual);
    double mass = pressure * volume / (r * temperature);
    var mixing = new BlairBankZone(residual.Select(x => x * mass).ToArray(),
        SpeciesThermodynamics.Energy(residual.Select(x => x * mass).ToArray(), temperature), 0);
    var empty = new BlairBankZone(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);
    var state = Blair1990ThermodynamicModel.Start(
        BlairThermodynamicBank.Create(empty, mixing, volume), Blair1990Scavenging.Scre, 320);
    state = Blair1990ThermodynamicModel.Advance(state, .02, dt, fresh, 320, volume).State;

    double returnedMass = 5e-9;
    double[] transferFractions = state.Bank.Displacement.SpeciesKg
        .Select(x => x / state.Bank.Displacement.MassKg).ToArray();
    double transferTracerFraction = state.Bank.Displacement.FreshTracerKg /
        state.Bank.Displacement.MassKg;
    var beforeReturn = BlairThermodynamicBank.Snapshot(state.Bank);
    double transferTemperature = beforeReturn.Displacement.TemperatureK;
    double expectedReturnDelta = -returnedMass *
        SpeciesThermodynamics.GasConstant(transferFractions) * transferTemperature /
        beforeReturn.PressurePa / state.ReferenceVolumeM3;
    var backToTransfer = Blair1990ThermodynamicModel.ApplyAuxiliaryFlows(state, volume, dt,
        [new(returnedMass / dt, BlairBankZoneId.Displacement, null,
            CountsTowardScavengeRatio: true)]);
    Near(backToTransfer.ScavengeRatioDelta, expectedReturnDelta, 1e-15,
        "transfer return reduces SR by its actual donor equivalent volume");
    Check(backToTransfer.State.ScavengeRatio > 0 && backToTransfer.State.ScavengeRatio < state.ScavengeRatio,
        "signed transfer backflow reduces accumulated SR without resetting it");
    Near(backToTransfer.ThermodynamicStep.Balance.FreshTracerOutKg,
        returnedMass * transferTracerFraction, 1e-15, "transfer return carries the actual zone tracer fraction");

    var reversed = Blair1990ThermodynamicModel.ApplyAuxiliaryFlows(backToTransfer.State, volume, dt,
        [new(returnedMass / dt, null, BlairBankZoneId.Displacement, transferFractions,
            transferTemperature, transferTracerFraction, CountsTowardScavengeRatio: true)]);
    Check(reversed.ScavengeRatioDelta > 0 && reversed.State.ScavengeRatio > backToTransfer.State.ScavengeRatio,
        "opposite transfer direction increases accumulated SR by its actual donor equivalent volume");
    Near(reversed.ThermodynamicStep.Balance.FreshTracerInKg,
        returnedMass * transferTracerFraction, 1e-15, "reverse transfer inflow retains its own tracer");
    Near(reversed.ThermodynamicStep.Balance.EnergyResidualJ, 0, 1e-8,
        "transfer reversal transports donor enthalpy and closes the first law");

    double partialMass = 2e-9;
    var exhaustReturn = Blair1990ThermodynamicModel.ApplyAuxiliaryFlows(reversed.State, volume, dt,
        [new(partialMass / dt, null, BlairBankZoneId.Mixing, partialReturn, 460, .25)]);
    Near(exhaustReturn.State.ScavengeRatio, reversed.State.ScavengeRatio, 0,
        "exhaust return does not alter transfer SR or reset its history");
    Near(exhaustReturn.ThermodynamicStep.Balance.FreshTracerInKg, partialMass * .25, 1e-15,
        "exhaust return preserves its quarter-fresh tracer share");
    Near(exhaustReturn.ThermodynamicStep.Balance.EnergyInJ,
        partialMass * SpeciesThermodynamics.Enthalpy(partialReturn, 460), 1e-12,
        "exhaust return carries its own composition and temperature enthalpy");

    double transferInMass = 1e-9;
    double freshShare = .6;
    double beforeTransferPressure = BlairThermodynamicBank.Snapshot(exhaustReturn.State.Bank).PressurePa;
    double expectedTransferDelta = transferInMass * SpeciesThermodynamics.GasConstant(partialReturn) * 700 /
        beforeTransferPressure / exhaustReturn.State.ReferenceVolumeM3;
    var partialTransfer = Blair1990ThermodynamicModel.ApplyAuxiliaryFlows(exhaustReturn.State, volume * .99, dt,
        [new(transferInMass / dt, null, BlairBankZoneId.Mixing, partialReturn, 700, freshShare,
            CountsTowardScavengeRatio: true)]);
    Near(partialTransfer.ScavengeRatioDelta, expectedTransferDelta, 1e-15,
        "partly fresh transfer adds current-pressure equivalent volume, independent of tracer fraction");
    Near(partialTransfer.ThermodynamicStep.Balance.FreshTracerInKg, transferInMass * freshShare, 1e-15,
        "partly fresh hot transfer retains its marker proportion");
    Check(partialTransfer.ThermodynamicStep.Snapshot.PressurePa > 0,
        "reverse-flow step closes changed cylinder volume at common pressure");
    Near(partialTransfer.ThermodynamicStep.Snapshot.Displacement.VolumeM3 +
        partialTransfer.ThermodynamicStep.Snapshot.Mixing.VolumeM3, volume * .99, 1e-18,
        "reverse-flow zones close the externally imposed volume");
    Near(partialTransfer.ThermodynamicStep.Balance.EnergyResidualJ, 0, 1e-8,
        "hot partial-fresh inflow plus piston work closes energy");
    Near(partialTransfer.ThermodynamicStep.Balance.MaximumSpeciesResidualKg, 0, 1e-15,
        "all reverse-flow species balances remain conservative");
    Near(partialTransfer.ThermodynamicStep.Balance.FreshTracerResidualKg, 0, 1e-15,
        "all reverse-flow tracer balances remain conservative");
    Near(partialTransfer.ThermodynamicStep.Balance.DisplacementPressureWorkJ +
        partialTransfer.ThermodynamicStep.Balance.MixingPressureWorkJ,
        partialTransfer.ThermodynamicStep.Balance.PistonWorkJ, 1e-10,
        "two zonal pressure-work contributions sum to piston boundary work");
    var bypassAccounting = BlairThermodynamicBank.Advance(partialTransfer.State.Bank, volume * .99, dt,
        [new(1e-9 / dt, null, null, partialReturn, 700, .6,
            CountsTowardScavengeRatio: true)]);
    Check(bypassAccounting.Balance.SignedTransferEquivalentVolumeM3 > 0,
        "direct short-circuit delivery counts toward transfer-volume progress without entering a zone");
    double customReferenceVolume = volume * .7;
    var customReference = Blair1990ThermodynamicModel.Start(partialTransfer.State.Bank,
        Blair1990Scavenging.Scre, 300, customReferenceVolume);
    Near(customReference.ReferenceVolumeM3, customReferenceVolume, 0,
        "SR progress uses an explicit fixed reference volume distinct from instantaneous cylinder volume");
    Console.WriteLine($"REVERSAL,final_sr={partialTransfer.State.ScavengeRatio:F9},pressure_pa={partialTransfer.ThermodynamicStep.Snapshot.PressurePa:F6},signed_dsr={partialTransfer.ScavengeRatioDelta:E6},mass_rel={partialTransfer.ThermodynamicStep.Balance.MassRelativeResidual:E6},energy_rel={partialTransfer.ThermodynamicStep.Balance.EnergyRelativeResidual:E6},tracer_rel={partialTransfer.ThermodynamicStep.Balance.FreshTracerRelativeResidual:E6}");
}

static void BlairThermodynamicMechanismChecks()
{
    static double[] Extended(double[] baseComposition) => [.. baseComposition, 0, 0];
    var curveRows = new List<string>
    {
        "profile,sr,reference_se,bank_se,reference_te,bank_te,reference_exhaust_fresh_purity,bank_exhaust_fresh_purity,pressure_pa"
    };
    foreach (var (name, parameters) in new[]
    {
        ("SCRE", Blair1990Scavenging.Scre), ("YAM6", Blair1990Scavenging.Yamaha6)
    })
    {
        const double pressure = 100000, temperature = 500, volume = .0001, increment = .001, dt = .01;
        double[] composition = Extended(SpeciesThermodynamics.FreshMixture(12.5));
        double r = SpeciesThermodynamics.GasConstant(composition);
        double mass = pressure * volume / (r * temperature);
        var residual = new BlairBankZone(composition.Select(x => mass * x).ToArray(),
            SpeciesThermodynamics.Energy(composition.Select(x => mass * x).ToArray(), temperature), 0);
        var empty = new BlairBankZone(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);
        var bank = BlairThermodynamicBank.Create(empty, residual, volume);
        var state = Blair1990ThermodynamicModel.Start(bank, parameters, temperature);
        var reference = Blair1990Scavenging.Integrate(parameters, increment, 1.4);
        double maxSeError = 0, maxTeError = 0, maxPiError = 0, maxPressureError = 0;
        for (int i = 0; i < reference.Count; i++)
        {
            var output = Blair1990ThermodynamicModel.Advance(state, increment, dt, composition,
                temperature, volume);
            state = output.State;
            maxSeError = Math.Max(maxSeError, Math.Abs(output.ScavengingEfficiencyVolume - reference[i].ScavengingEfficiency));
            maxTeError = Math.Max(maxTeError, Math.Abs(output.TrappingEfficiencyVolume - reference[i].TrappingEfficiency));
            maxPiError = Math.Max(maxPiError, Math.Abs(output.ExhaustFreshPurityVolume - reference[i].ExhaustFreshPurity));
            maxPressureError = Math.Max(maxPressureError, Math.Abs(output.ThermodynamicStep.Snapshot.PressurePa - pressure));
            Near(output.ThermodynamicStep.Balance.MassResidualKg, 0, 1e-15, $"{name} incremental bank mass balance");
            Near(output.ThermodynamicStep.Balance.MaximumSpeciesResidualKg, 0, 1e-15, $"{name} incremental bank species balance");
            Near(output.ThermodynamicStep.Balance.FreshTracerResidualKg, 0, 1e-15, $"{name} incremental bank tracer balance");
            Near(output.ThermodynamicStep.Balance.EnergyResidualJ, 0, 1e-9, $"{name} incremental bank energy balance");
            Near(output.ThermodynamicStep.Snapshot.Displacement.TemperatureK, temperature, 1e-7,
                $"{name} displacement-zone isothermal limit");
            Near(output.ThermodynamicStep.Snapshot.Mixing.TemperatureK, temperature, 1e-7,
                $"{name} mixing-zone isothermal limit");
            curveRows.Add(string.Join(",", new[] { name, output.State.ScavengeRatio.ToString("R", CultureInfo.InvariantCulture),
                reference[i].ScavengingEfficiency.ToString("R", CultureInfo.InvariantCulture),
                output.ScavengingEfficiencyVolume.ToString("R", CultureInfo.InvariantCulture),
                reference[i].TrappingEfficiency.ToString("R", CultureInfo.InvariantCulture),
                output.TrappingEfficiencyVolume.ToString("R", CultureInfo.InvariantCulture),
                reference[i].ExhaustFreshPurity.ToString("R", CultureInfo.InvariantCulture),
                output.ExhaustFreshPurityVolume.ToString("R", CultureInfo.InvariantCulture),
                output.ThermodynamicStep.Snapshot.PressurePa.ToString("R", CultureInfo.InvariantCulture) }));
        }
        Check(maxSeError < 2e-12 && maxTeError < 2e-12 && maxPiError < 2e-12 && maxPressureError < 1e-6,
            $"{name} thermodynamic mechanism recovers the fixed-volume Blair bank");
        Near(state.ScavengeRatio, 1.4, 1e-12, $"{name} cumulative supply ratio is independent of cylinder volume");
        Near(state.CumulativeBypassEquivalentVolumeM3 / volume,
            reference[^1].CumulativeShortCircuit, 2e-12, $"{name} direct bypass recovers the published mechanism");
        var freshDonorState = BlairThermodynamicModelStart(parameters, composition, pressure, temperature, volume);
        const double hotDonorTemperature = 650, freshEquivalentIncrement = .01;
        double hotFreshMass = pressure / (r * hotDonorTemperature) * volume * freshEquivalentIncrement;
        var massDriven = Blair1990ThermodynamicModel.AdvanceForFreshMass(freshDonorState,
            hotFreshMass, dt, composition, hotDonorTemperature, volume);
        Near(massDriven.State.ScavengeRatio, freshEquivalentIncrement, 1e-14,
            $"{name} transfer mass maps to equivalent volume at actual donor temperature");
        Near(massDriven.FreshSuppliedEquivalentVolumeM3, freshEquivalentIncrement * volume, 1e-16,
            $"{name} equivalent supplied volume remains distinct from instantaneous cylinder volume");
        Near(massDriven.ThermodynamicStep.Balance.MassInKg, hotFreshMass, 1e-15,
            $"{name} mass-driven mechanism uses the measured transfer mass");
        Console.WriteLine($"BLAIR_MECHANISM,{name},max_se_abs={maxSeError:E6},max_te_abs={maxTeError:E6},max_pi_abs={maxPiError:E6},max_pressure_abs_pa={maxPressureError:E6},final_se={reference[^1].ScavengingEfficiency:F9},final_te={reference[^1].TrappingEfficiency:F9}");
    }
    string repositoryRoot = AppContext.BaseDirectory;
    while (!File.Exists(Path.Combine(repositoryRoot, "global.json")) &&
           Directory.GetParent(repositoryRoot) is { } parent) repositoryRoot = parent.FullName;
    string evidenceDirectory = Path.Combine(repositoryRoot, "evidence", "blair1990-thermodynamic-bank");
    Directory.CreateDirectory(evidenceDirectory);
    File.WriteAllLines(Path.Combine(evidenceDirectory, "fixed-volume-recovery.csv"), curveRows);

    static Blair1990ThermodynamicState BlairThermodynamicModelStart(Blair1990Scavenging.Parameters parameters,
        double[] composition, double pressure, double temperature, double volume)
    {
        double r = SpeciesThermodynamics.GasConstant(composition);
        double mass = pressure * volume / (r * temperature);
        var residual = new BlairBankZone(composition.Select(x => mass * x).ToArray(),
            SpeciesThermodynamics.Energy(composition.Select(x => mass * x).ToArray(), temperature), 0);
        var empty = new BlairBankZone(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);
        return Blair1990ThermodynamicModel.Start(BlairThermodynamicBank.Create(empty, residual, volume),
            parameters, temperature);
    }
}

static void BlairThermodynamicBankChecks()
{
    static double[] Extended(params double[] values)
    {
        var result = new double[SpeciesThermodynamics.ExtendedCount];
        values.CopyTo(result, 0);
        return result;
    }
    static BlairBankZone Zone(double mass, double[] fractions, double temperature, double freshFraction)
    {
        var species = fractions.Select(x => x * mass).ToArray();
        return new(species, SpeciesThermodynamics.Energy(species, temperature), mass * freshFraction);
    }
    static BlairBankState TwoZone(double pressure)
    {
        var residual = Extended(0, .04, .72, .14, .10);
        var fresh = Extended(0, .21, .79, 0, 0);
        var displacement = Zone(.00018, residual, 780, 0);
        var mixing = Zone(.00012, fresh, 340, 1);
        double volume = displacement.MassKg * SpeciesThermodynamics.GasConstant(displacement.SpeciesKg) * 780 / pressure +
                        mixing.MassKg * SpeciesThermodynamics.GasConstant(mixing.SpeciesKg) * 340 / pressure;
        return BlairThermodynamicBank.Create(displacement, mixing, volume);
    }

    var initial = TwoZone(115000);
    var initialSnapshot = BlairThermodynamicBank.Snapshot(initial);
    Near(initialSnapshot.Displacement.VolumeM3 + initialSnapshot.Mixing.VolumeM3,
        initial.TotalVolumeM3, 1e-18, "two-zone pressure closure sums to imposed cylinder volume");
    Near(initialSnapshot.Displacement.DensityKgPerM3,
        initial.Displacement.MassKg / initialSnapshot.Displacement.VolumeM3, 1e-12,
        "zone density derives from extensive mass and closed volume");
    Near(initialSnapshot.Displacement.MassKg * SpeciesThermodynamics.GasConstant(initial.Displacement.SpeciesKg) *
        initialSnapshot.Displacement.TemperatureK / initialSnapshot.Displacement.VolumeM3,
        initialSnapshot.PressurePa, 1e-7, "displacement zone pressure follows its conservative EOS state");
    Near(initialSnapshot.Mixing.MassKg * SpeciesThermodynamics.GasConstant(initial.Mixing.SpeciesKg) *
        initialSnapshot.Mixing.TemperatureK / initialSnapshot.Mixing.VolumeM3,
        initialSnapshot.PressurePa, 1e-7, "mixing zone pressure matches displacement zone pressure");
    Check(Math.Abs(initialSnapshot.Displacement.TemperatureK - initialSnapshot.Mixing.TemperatureK) > 100,
        "two zones retain different temperatures under common pressure");
    double[] originalSpecies = Enumerable.Range(0, SpeciesThermodynamics.ExtendedCount)
        .Select(i => initial.Displacement.SpeciesKg[i] + initial.Mixing.SpeciesKg[i]).ToArray();

    var compressed = BlairThermodynamicBank.Advance(initial, initial.TotalVolumeM3 * .72, .01, []);
    Check(compressed.State.Displacement.SpeciesKg.Concat(compressed.State.Mixing.SpeciesKg).All(x => x >= 0),
        "closed compression preserves species positivity");
    Near(compressed.Balance.MassResidualKg, 0, 1e-16, "closed compression mass balance");
    Near(compressed.Balance.EnergyResidualJ, 0, 1e-9, "closed compression first-law balance");
    Near(compressed.Balance.FreshTracerResidualKg, 0, 1e-16, "closed compression tracer balance");
    Check(compressed.Snapshot.PressurePa > initialSnapshot.PressurePa,
        "adiabatic compression raises pressure from the conservative state");
    var expanded = BlairThermodynamicBank.Advance(compressed.State, initial.TotalVolumeM3, .01, []);
    Near(expanded.Balance.EnergyResidualJ, 0, 1e-9, "closed expansion first-law balance");
    Check(expanded.Snapshot.PressurePa > 0 && expanded.Snapshot.Displacement.TemperatureK > 200,
        "adiabatic expansion remains thermodynamically realizable");

    var fresh = Extended(0, .21, .79, 0, 0);
    var simultaneous = BlairThermodynamicBank.Advance(initial, initial.TotalVolumeM3, .02,
    [
        new(1.5e-5, null, BlairBankZoneId.Mixing, fresh, 500, 1),
        new(1.5e-5, BlairBankZoneId.Mixing, null)
    ]);
    Near(simultaneous.Balance.MassResidualKg, 0, 1e-15, "simultaneous inlet and outlet conserve mass");
    Near(simultaneous.Balance.MaximumSpeciesResidualKg, 0, 1e-15, "simultaneous inlet and outlet conserve every species");
    Near(simultaneous.Balance.FreshTracerResidualKg, 0, 1e-15, "simultaneous inlet and outlet conserve fresh tracer");
    Near(simultaneous.Balance.EnergyResidualJ, 0, 1e-8, "simultaneous inlet and outlet conserve enthalpy and internal energy");
    Check(simultaneous.State.Mixing.SpeciesKg.All(x => x >= 0), "simultaneous flow leaves positive donor inventory");

    var exchange = BlairThermodynamicBank.Advance(initial, initial.TotalVolumeM3, .01,
        [new(8e-6, BlairBankZoneId.Displacement, BlairBankZoneId.Mixing)]);
    Near(exchange.Balance.MassResidualKg, 0, 1e-16, "interzone exchange conserves total mass");
    Near(exchange.Balance.MaximumSpeciesResidualKg, 0, 1e-15, "interzone exchange conserves species");
    Near(exchange.Balance.EnergyResidualJ, 0, 1e-8, "interzone exchange conserves total energy");
    Near(exchange.Balance.FreshTracerResidualKg, 0, 1e-16, "interzone exchange conserves tracer");
    Check(exchange.State.Mixing.FreshTracerKg == initial.Mixing.FreshTracerKg &&
        exchange.State.Mixing.SpeciesKg[3] > initial.Mixing.SpeciesKg[3],
        "interzone exchange carries residual donor species without adding fresh tracer");

    var direct = BlairThermodynamicBank.Advance(initial, initial.TotalVolumeM3, .01,
        [new(2e-5, null, null, fresh, 320, 1)]);
    Near(direct.Balance.MassInKg, direct.Balance.MassOutKg, 1e-16, "direct bypass is balanced at external boundaries");
    Near(direct.Balance.FreshTracerInKg, direct.Balance.FreshTracerOutKg, 1e-16, "direct bypass carries fresh tracer directly");
    Near(direct.Balance.EnergyInJ, direct.Balance.EnergyOutJ, 1e-12, "direct bypass carries its own enthalpy");
    Check(direct.State.Displacement.SpeciesKg.SequenceEqual(initial.Displacement.SpeciesKg) &&
        direct.State.Mixing.SpeciesKg.SequenceEqual(initial.Mixing.SpeciesKg),
        "direct bypass does not create a storage zone");

    var residualFractions = initial.Displacement.SpeciesKg.Select(x => x / initial.Displacement.MassKg).ToArray();
    var returnedMixture = fresh.Select((x, i) => .3 * x + .7 * residualFractions[i]).ToArray();
    var returned = BlairThermodynamicBank.Advance(initial, initial.TotalVolumeM3, .005,
    [
        new(4e-6, BlairBankZoneId.Displacement, BlairBankZoneId.Mixing),
        new(3e-6, null, BlairBankZoneId.Displacement, residualFractions, 700, 0),
        new(2e-6, null, BlairBankZoneId.Mixing, returnedMixture, 450, .3)
    ]);
    Near(returned.Balance.MassResidualKg, 0, 1e-15, "prescribed reverse transfers conserve mass");
    Near(returned.Balance.MaximumSpeciesResidualKg, 0, 1e-15, "prescribed reverse transfers conserve species");
    Near(returned.Balance.FreshTracerResidualKg, 0, 1e-15, "returned gas retains its supplied tracer fraction");
    Near(returned.Balance.EnergyResidualJ, 0, 1e-8, "different-temperature returns carry donor enthalpy");

    var emptyDisplacement = BlairThermodynamicBank.Create(
        new(new double[SpeciesThermodynamics.ExtendedCount], 0, 0), initial.Mixing, initial.TotalVolumeM3);
    var reborn = BlairThermodynamicBank.Advance(emptyDisplacement, initial.TotalVolumeM3, .001,
        [new(1e-5, null, BlairBankZoneId.Displacement, fresh, 520, 1)]);
    Check(reborn.State.Displacement.MassKg > 0 && reborn.Snapshot.Displacement.VolumeM3 > 0,
        "empty zone reappears from an enthalpy-bearing inflow at common pressure");
    Near(reborn.Snapshot.Displacement.VolumeM3 + reborn.Snapshot.Mixing.VolumeM3,
        initial.TotalVolumeM3, 1e-18, "zone reappearance preserves imposed total volume");
    Near(reborn.Balance.EnergyResidualJ, 0, 1e-8, "zone reappearance closes inflow enthalpy and internal work");

    double[] singleFractions = Extended(0, .21, .79, 0, 0);
    var singleZone = Zone(.0003, singleFractions, 700, 0);
    double v0 = singleZone.MassKg * SpeciesThermodynamics.GasConstant(singleZone.SpeciesKg) * 700 / 100000;
    var oneZone = BlairThermodynamicBank.Create(
        new(new double[SpeciesThermodynamics.ExtendedCount], 0, 0), singleZone, v0);
    var coarse = BlairThermodynamicBank.Advance(oneZone, v0 * .5, .02, [], .01);
    var fine = BlairThermodynamicBank.Advance(oneZone, v0 * .5, .02, [], .001);
    double coarseEntropy = SpeciesThermodynamics.FrozenEntropy(singleFractions,
        coarse.Snapshot.Mixing.TemperatureK, coarse.Snapshot.PressurePa);
    double fineEntropy = SpeciesThermodynamics.FrozenEntropy(singleFractions,
        fine.Snapshot.Mixing.TemperatureK, fine.Snapshot.PressurePa);
    double initialEntropy = SpeciesThermodynamics.FrozenEntropy(singleFractions, 700, 100000);
    Check(Math.Abs(fineEntropy - initialEntropy) < Math.Abs(coarseEntropy - initialEntropy),
        "adiabatic compression converges toward the isentrope under temporal refinement");
    Near(fine.Balance.EnergyResidualJ, 0, 1e-9, "refined compression energy conservation");
    Console.WriteLine($"REFINEMENT,coarse_substeps={coarse.Balance.Substeps},coarse_abs_entropy_J_kgK={Math.Abs(coarseEntropy - initialEntropy):E6},fine_substeps={fine.Balance.Substeps},fine_abs_entropy_J_kgK={Math.Abs(fineEntropy - initialEntropy):E6},ratio={Math.Abs(fineEntropy - initialEntropy) / Math.Abs(coarseEntropy - initialEntropy):E6}");

    var smallDisplacement = Zone(.00002, Extended(0, .04, .72, .14, .10), 780, 0);
    var largeMixing = Zone(.00028, fresh, 340, 1);
    double depletionVolume = smallDisplacement.MassKg * SpeciesThermodynamics.GasConstant(smallDisplacement.SpeciesKg) * 780 / 115000 +
        largeMixing.MassKg * SpeciesThermodynamics.GasConstant(largeMixing.SpeciesKg) * 340 / 115000;
    var depletionState = BlairThermodynamicBank.Create(smallDisplacement, largeMixing, depletionVolume);
    var depleted = BlairThermodynamicBank.Advance(depletionState, depletionVolume, .01,
        [new(smallDisplacement.MassKg / .01, BlairBankZoneId.Displacement, null)], .01, .0001);
    Near(depleted.State.Displacement.MassKg, 0, 1e-16, "outflow depletion is handled as an explicit endpoint event");
    Check(depleted.State.Mixing.MassKg > 0 && depleted.Snapshot.PressurePa > 0,
        "fully depleted zone disappears without negative inventory while remaining zone closes pressure");
    Near(depleted.Balance.EnergyResidualJ, 0, 2e-5, "zone depletion first-law balance at the resolved event step");
    bool overdrawRejected = false;
    try
    {
        _ = BlairThermodynamicBank.Advance(depletionState, depletionVolume, .01,
            [new(2 * smallDisplacement.MassKg / .01, BlairBankZoneId.Displacement, null)]);
    }
    catch (InvalidOperationException) { overdrawRejected = true; }
    Check(overdrawRejected, "prescribed flow beyond zone inventory stops at depletion instead of clipping the flow");

    foreach (var (name, result) in new[]
    {
        ("compress", compressed), ("expand", expanded), ("simultaneous", simultaneous),
        ("exchange", exchange), ("bypass", direct), ("reverse_return", returned),
        ("zone_birth", reborn), ("zone_depletion", depleted)
    })
        Console.WriteLine($"BANK,{name},substeps={result.Balance.Substeps},mass_abs_kg={Math.Abs(result.Balance.MassResidualKg):E6},mass_rel={result.Balance.MassRelativeResidual:E6},species_max_abs_kg={result.Balance.MaximumSpeciesResidualKg:E6},species_max_rel={result.Balance.MaximumSpeciesRelativeResidual:E6},tracer_abs_kg={Math.Abs(result.Balance.FreshTracerResidualKg):E6},tracer_rel={result.Balance.FreshTracerRelativeResidual:E6},energy_abs_J={Math.Abs(result.Balance.EnergyResidualJ):E6},energy_rel={result.Balance.EnergyRelativeResidual:E6},pressure_Pa={result.Snapshot.PressurePa:F6}");
}

static void Check(bool condition, string check)
{
    if (!condition) throw new Exception(check);
}

static (double Slope, double Intercept) FitBlair1990(IReadOnlyList<Blair1990Scavenging.State> states)
{
    var points = states.Where(s => Math.Abs(s.ScavengeRatio * 10 - Math.Round(s.ScavengeRatio * 10)) < 1e-8 &&
                                   s.ScavengeRatio is >= .3 and <= 1.4)
        .Select(s => (X: s.ScavengeRatio, Y: Math.Log(1 - s.ScavengingEfficiency))).ToArray();
    double sx = points.Sum(p => p.X), sy = points.Sum(p => p.Y);
    double sxx = points.Sum(p => p.X * p.X), sxy = points.Sum(p => p.X * p.Y);
    double slope = (points.Length * sxy - sx * sy) / (points.Length * sxx - sx * sx);
    return (slope, (sy - slope * sx) / points.Length);
}

static void Near(double value, double expected, double tolerance, string name) =>
    Check(Math.Abs(value - expected) <= tolerance, $"{name}: {value:R} vs {expected:R}");

sealed class Immediate<T>(Action<T> action) : IProgress<T>
{
    public void Report(T value) => action(value);
}
