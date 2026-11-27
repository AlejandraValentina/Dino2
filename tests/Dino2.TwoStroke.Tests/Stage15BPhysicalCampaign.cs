using System.Diagnostics;
using System.Text.Json;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

internal static class Stage15BPhysicalCampaign
{
    public static void RunNetworkShooting(bool conventional, int scale, bool offsetPhase, int rpm, int cycles,
        bool steel, bool coupled, string? saveProject, double jetAccess, bool thermal, double densityFactor,
        double tolerance, bool distributedWork)
    {
        var network = MultiTwoStrokeConfiguration.Example(2, ExteriorBoundary.PressureReservoir);
        var basis = network.Cylinder;
        // The polymer dimensions and modulus are the archived 15B dynamic case.
        var leaf = steel ? new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4)
            : new ReedLeaf(.020, .020, .001, 1000, 2e9, .9, .002, 2e-4);
        var wall = new DuctWall(0, 320) { ThermalCapacity = new(.22, 18) };
        var cylinder = basis with
        {
            Speeds = new(rpm, rpm, 1),
            Reed = basis.Reed with { DynamicLeaf = leaf },
            ReedWorkLengthM = distributedWork ? leaf.LengthM : 0,
            IntakeDuct = basis.IntakeDuct with { Cells = scale * basis.IntakeDuct.Cells, Wall = coupled && thermal ? wall : null },
            Expansion = basis.Expansion with { Cells = scale * basis.Expansion.Cells, Wall = coupled && thermal ? wall with { TemperatureK = 520 } : null },
            IndependentTransfers = coupled ? new TransferDuctSet([
                new(new(.12, .030, .026, 12 * scale), .5), new(new(.22, .026, .033, 20 * scale), .5)]) : null,
            Scavenging = coupled ? new(.00035) { ExhaustJetAccess = jetAccess } : null,
            FreshExtractionRatio = 1,
            Numerics = basis.Numerics with { MaximumCycles = cycles, PeriodicTolerance = tolerance,
                MaximumStepDeg = basis.Numerics.MaximumStepDeg / scale }
        };
        network = network with
        {
            Cylinder = cylinder,
            Phases = offsetPhase ? new FiringPhases(150) : network.Phases,
            SharedIntake = network.SharedIntake! with { Trunk = network.SharedIntake.Trunk with { Cells = scale * network.SharedIntake.Trunk.Cells } },
            SharedExhaust = network.SharedExhaust! with { Primary = network.SharedExhaust.Primary with { Cells = scale * network.SharedExhaust.Primary.Cells } },
            AcceleratePeriodicity = !conventional,
            PeriodicVerificationCycles = 5
        };
        if (saveProject is not null) TwoStrokeFiles.SaveMulti(saveProject, new(network, null));
        long allocation = GC.GetTotalAllocatedBytes(true);
        var run = (densityFactor == 1 ? TwoStrokeSimulator.Sweep(network) :
            TwoStrokeSimulator.SweepFromDensitySeed(network, densityFactor)).Runs.Single();
        allocation = GC.GetTotalAllocatedBytes(true) - allocation;
        using var process = Process.GetCurrentProcess();
        var diagnostic = run.Convergence;
        Console.WriteLine($"status={run.Status}; rpm={rpm}; steel={steel}; coupled={coupled}; " +
            $"mesh={scale}; phase2_deg={network.Phases.Cylinder2Deg}; jet_access={jetAccess:R}; thermal={thermal}; " +
            $"density_factor={densityFactor:R}; reed_work_length_m={cylinder.ReedWorkLengthM:R}; " +
            $"cycles={diagnostic?.Cycles}; tolerance={tolerance:R}; verification={network.PeriodicVerificationCycles}; shooting={diagnostic?.Shooting}; " +
            $"n1={diagnostic?.Residual:E8}; n2={diagnostic?.PeriodTwoResidual:E8}; dominant={diagnostic?.Dominant}; " +
            $"elapsed_ms={run.Milliseconds:F1}; allocated_bytes={allocation}; peak_rss_bytes={process.PeakWorkingSet64}; " +
            $"accepted_steps={diagnostic?.AcceptedSteps}; rejected_steps={diagnostic?.RejectedSteps}; cell_evaluations={run.Point?.CellEvaluations}; " +
            $"power_w={run.Point?.ShaftPowerW:R}; balance_j={run.Point?.Balance.EnergyJ:E8}; " +
            $"mass_kg={run.Point?.Balance.MassKg:E8}; failure={run.Failure}");
        if (run.Point is { } point)
            foreach (var member in point.Cylinders)
                Console.WriteLine($"cylinder={member.Number}; lift_m={member.Point.Trace.Max(s => s.ReedLiftM):E8}; " +
                    $"pressure_pa={member.Point.PeakPressurePa:E8}; fresh_kg={member.Point.FreshTrappedKg:E8}; " +
                    $"jet_to_exhaust_peak_kg_s={member.Point.Trace.Max(s => s.JetFreshExhaustKgPerS):E8}");
    }

    public static void RunCellWall(bool zoned, bool refine, string? configurationOutput, int spatialScale, double mixingTimeMs)
    {
        var basis = TwoStrokeConfiguration.RecoveryExample;
        var wall = new DuctWall(0, 320) { ThermalCapacity = new(.22, 18) };
        var configuration = basis with
        {
            IntakeDuct = basis.IntakeDuct with { Wall = wall, Cells = basis.IntakeDuct.Cells * spatialScale },
            Expansion = basis.Expansion with { Wall = wall with { TemperatureK = 520 }, Cells = basis.Expansion.Cells * spatialScale },
            IndependentTransfers = new TransferDuctSet([
                new(new DuctGeometry(.12, .030, .026, 12 * spatialScale) { Wall = wall }, .5),
                new(new DuctGeometry(.22, .026, .033, 20 * spatialScale) { Wall = wall }, .5)]),
            Speeds = new(4000, 4000, 1),
            FreshExtractionRatio = zoned ? 1 : basis.FreshExtractionRatio,
            Scavenging = zoned ? new TwoStrokeScavenging(mixingTimeMs / 1000) : null,
            Numerics = basis.Numerics with { MaximumCycles = 120, PeriodicTolerance = 1e-5,
                MaximumStepDeg = refine ? basis.Numerics.MaximumStepDeg / 2 : basis.Numerics.MaximumStepDeg,
                Courant = refine ? basis.Numerics.Courant / 2 : basis.Numerics.Courant }
        };
        if (configurationOutput is not null)
        {
            var original = zoned ? configuration with { Scavenging = null } : null;
            TwoStrokeFiles.Save(configurationOutput, new(configuration, original));
        }
        var path = Path.Combine(Path.GetTempPath(), $"dino2-wall-{Guid.NewGuid():N}.json");
        try
        {
            TwoStrokeFiles.Save(path, new(configuration, null));
            if (TwoStrokeFiles.Load(path).Current != configuration)
                throw new InvalidOperationException("Cell wall configuration changed after project round-trip.");
        }
        finally { File.Delete(path); }
        var timer = Stopwatch.StartNew();
        var run = TwoStrokeSimulator.Sweep(configuration, true).Runs.Single();
        Console.WriteLine($"INTEGRATED single zoned={zoned}; refined={refine}; mesh_scale={spatialScale}; mix_ms={configuration.Scavenging?.JetMixingTimeS * 1000:R}; " +
            $"elapsed_ms={timer.Elapsed.TotalMilliseconds:F1}; status={run.Status}; cycles={run.Convergence?.Cycles}; " +
            $"residual={run.Convergence?.Residual:E7}; energy={run.Point?.Balance.EnergyJ:E7}; " +
            $"marker={run.Point?.Balance.FreshMarkerKg:E7}; ambient={run.Point?.Balance.DuctWallHeatJ:E7}; failure={run.Failure}");
        if (run.Point is null || Math.Abs(run.Point.Balance.EnergyJ) >= 1e-8 ||
            Math.Abs(run.Point.Balance.FreshMarkerKg) >= 1e-11)
            throw new InvalidOperationException("The single engine cell-wall test did not close.");
        if (zoned)
        {
            if (!run.Point.Trace.Any(s => s.JetMassKg > 1e-8 && s.JetTemperatureK > 200))
                throw new InvalidOperationException("The jet zone did not receive and store resolved transfer inflow.");
            var control = TwoStrokeSimulator.Sweep(configuration with { Scavenging = null }, true).Runs.Single().Point ??
                throw new InvalidOperationException("Homogeneous control did not reach periodicity.");
            Console.WriteLine($"SCAVENGING jet_peak_kg={run.Point.Trace.Max(s => s.JetMassKg):E7}; " +
                $"jet_peak_K={run.Point.Trace.Max(s => s.JetTemperatureK):F3}; " +
                $"shaft_w={run.Point.ShaftPowerW:F6}; control_w={control.ShaftPowerW:F6}; " +
                $"fresh_kg={run.Point.FreshTrappedKg:E7}; control_fresh_kg={control.FreshTrappedKg:E7}; " +
                $"peak_pa={run.Point.PeakPressurePa:F2}; control_peak_pa={control.PeakPressurePa:F2}");
        }

        var network = MultiTwoStrokeConfiguration.Example(2, ExteriorBoundary.PressureReservoir);
        var cylinder = network.Cylinder;
        network = network with
        {
            SharedIntake = network.SharedIntake! with { Trunk = network.SharedIntake.Trunk with { Wall = wall } },
            Cylinder = cylinder with
            {
                Speeds = configuration.Speeds,
                IntakeDuct = configuration.IntakeDuct,
                Expansion = cylinder.Expansion with { Wall = wall with { TemperatureK = 520 }, Cells = cylinder.Expansion.Cells * spatialScale },
                IndependentTransfers = configuration.IndependentTransfers,
                FreshExtractionRatio = configuration.FreshExtractionRatio,
                Scavenging = configuration.Scavenging,
                Numerics = cylinder.Numerics with { MaximumStepDeg = configuration.Numerics.MaximumStepDeg,
                    Courant = configuration.Numerics.Courant }
            }
        };
        var joint = TwoStrokeSimulator.Sweep(network, true).Runs.Single();
        Console.WriteLine($"INTEGRATED multi zoned={zoned}; status={joint.Status}; cycles={joint.Convergence?.Cycles}; " +
            $"residual={joint.Convergence?.Residual:E7}; energy={joint.Point?.Balance.EnergyJ:E7}; " +
            $"marker={joint.Point?.Balance.FreshMarkerKg:E7}; ambient={joint.Point?.Balance.DuctWallHeatJ:E7}; failure={joint.Failure}");
        if (joint.Point is null || Math.Abs(joint.Point.Balance.EnergyJ) >= 1e-8)
            throw new InvalidOperationException("The multicylinder cell-wall test did not close.");
    }

    public static void RunPeriodicExperiment(string snapshotPath, int cycles, bool conventional,
        bool cold, bool refine, string? output, int verificationCycles, bool perturbCrankcase, bool doubleMesh)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        var snapshot = JsonSerializer.Deserialize<Stage15StateSnapshot>(File.ReadAllText(snapshotPath), options)!;
        var configuration = snapshot.Configuration with { Numerics = snapshot.Configuration.Numerics with
            {
                MaximumCycles = cycles,
                Courant = refine ? snapshot.Configuration.Numerics.Courant / 2 : snapshot.Configuration.Numerics.Courant,
                MaximumStepDeg = refine ? snapshot.Configuration.Numerics.MaximumStepDeg / 2 :
                    snapshot.Configuration.Numerics.MaximumStepDeg
            } };
        long allocated = GC.GetTotalAllocatedBytes(true);
        var timer = Stopwatch.StartNew();
        if (perturbCrankcase && !cold)
        {
            // Temperature perturbation at fixed crankcase composition and volume.
            int energyIndex = 3 * Dino2.Core.Thermochemistry.SpeciesThermodynamics.ExtendedCount + 1;
            snapshot.State[energyIndex] += 1e-4;
        }
        double[] seed = snapshot.State;
        if (doubleMesh) (configuration, seed) = TwoStrokeSimulator.RefineCycleSeed(configuration, snapshot.Rpm, seed);
        var result = TwoStrokeSimulator.ExplorePeriodicAcceleration(configuration, snapshot.Rpm,
            cold ? null : seed, !conventional, verificationCycles: verificationCycles);
        timer.Stop();
        using var process = Process.GetCurrentProcess();
        long allocation = GC.GetTotalAllocatedBytes(true) - allocated;
        Console.WriteLine($"PERIODIC_EXPERIMENT method={(conventional ? "conventional" : "anderson")}; " +
            $"start={(cold ? "cold" : snapshot.CompletedCycles)}; refined={refine}; mesh_scale={(doubleMesh ? 2 : 1)}; perturb_case={perturbCrankcase}; " +
            $"tolerance={configuration.Numerics.PeriodicTolerance:R}; verification_cycles={verificationCycles}; " +
            $"evaluations={result.Evaluations}; accepted_restarts={result.AcceptedRestarts}; " +
            $"rejected_restarts={result.RejectedRestarts}; invalid_proposals={result.InvalidProposals}; " +
            $"period_two={result.PeriodTwoObserved}; periodic={result.Point is not null}; " +
            $"milliseconds={timer.Elapsed.TotalMilliseconds:F1}; allocated_bytes={allocation}; peak_rss_bytes={process.PeakWorkingSet64}; " +
            $"runtime={Environment.Version}; logical_cpu={Environment.ProcessorCount}; failure={result.Failure}");
        foreach (var block in result.Blocks)
        {
            var last = block.Cycles.LastOrDefault();
            Console.WriteLine($"BLOCK evaluation={block.Evaluations}; restart={block.Restart}; retained={block.Retained}; " +
                $"n1={last?.Residual:E8}; n2={last?.PeriodTwoResidual:E8}; component={last?.Dominant}; " +
                $"max_balance_j={block.Cycles.Select(c => Math.Abs(c.WholeSystemEnergyResidualJ)).DefaultIfEmpty().Max():E6}");
        }
        if (result.Point is { } p)
            Console.WriteLine($"POINT shaft_w={p.ShaftPowerW:R}; pressure_pa={p.PeakPressurePa:R}; " +
                $"lift_m={p.Trace.Max(s => s.ReedLiftM):R}; mass_kg={p.Balance.MassKg:R}; " +
                $"energy_j={p.Balance.EnergyJ:R}; marker_kg={p.Balance.FreshMarkerKg:R}; trapped={p.TrappedCompositionKg}");
        if (output is not null)
            File.WriteAllText(output, JsonSerializer.Serialize(new
            {
                configuration, snapshot.Rpm, initialCycles = cold ? 0 : snapshot.CompletedCycles,
                refined = refine, doubleMesh, conventional, verificationCycles, perturbCrankcase, elapsedMs = timer.Elapsed.TotalMilliseconds,
                allocatedBytes = allocation, peakRssBytes = process.PeakWorkingSet64, result
            }, options));
    }

    public static void RunTransferFaceEngine()
    {
        var basis = TwoStrokeConfiguration.RecoveryExample;
        var configuration = basis with
        {
            IndependentTransfers = new TransferDuctSet([
                new TransferDuctPath(new DuctGeometry(.12, .030, .026, 12), .4)
                {
                    CrankcaseFace = new PistonPort(.042, .009, .011, .00020, .73),
                    CylinderFace = new PistonPort(.043, .009, .011, .00018, .74),
                    CrankcasePhaseDeg = .5, CylinderPhaseDeg = -.5
                },
                new TransferDuctPath(new DuctGeometry(.22, .026, .033, 20), .6)
                {
                    CrankcaseFace = new PistonPort(.043, .009, .010, .00016, .75),
                    CylinderFace = new PistonPort(.042, .010, .011, .00020, .73),
                    CrankcasePhaseDeg = -.5, CylinderPhaseDeg = .5
                }
            ]),
            Speeds = new(5000, 5000, 1),
            Numerics = basis.Numerics with { MaximumCycles = 160, PeriodicTolerance = 1e-6, Courant = .25, MaximumStepDeg = .35 }
        };
        configuration.Validate();
        var timer = Stopwatch.StartNew();
        var result = TwoStrokeSimulator.Sweep(configuration, true).Runs.Single();
        timer.Stop();
        Console.WriteLine($"TRANSFER_FACES status={result.Status}; cycles={result.Convergence?.Cycles}; " +
            $"residual={result.Convergence?.Residual:E6}; dominant={result.Convergence?.Dominant}; " +
            $"revision={configuration.Revision}; wall_ms={timer.Elapsed.TotalMilliseconds:F1}; failure={result.Failure}");
        if (result.Point is not { } point)
            throw new InvalidOperationException("Independent transfer-face engine case did not reach a periodic state.");
        if (!(Math.Abs(point.Balance.MassKg) < 1e-12 && Math.Abs(point.Balance.EnergyJ) < 1e-8 &&
            point.PeriodicError < configuration.Numerics.PeriodicTolerance))
            throw new InvalidOperationException("Independent transfer-face engine failed its mass/energy/periodicity checks.");
        Console.WriteLine($"TRANSFER_FACES_RESULT shaft_W={point.ShaftPowerW:F4}; mass_residual={point.Balance.MassKg:E3}; " +
            $"energy_residual={point.Balance.EnergyJ:E3}; fresh_residual={point.Balance.FreshMarkerKg:E3}");
    }

    public static void Run(TwoStrokeIntegrator integrator = TwoStrokeIntegrator.Heun, bool refined = false,
        bool warmStart = false, bool shortRun = false, bool dynamicOnly = false, bool longRun = false,
        string? seedStatePath = null, string? saveStatePath = null)
    {
        var baseConfiguration = TwoStrokeConfiguration.RecoveryExample with
        {
            IndependentTransfers = new TransferDuctSet([
                new(new DuctGeometry(.12, .030, .026, 12), .5),
                new(new DuctGeometry(.22, .026, .033, 20), .5)]),
            Reed = TwoStrokeConfiguration.RecoveryExample.Reed with
            {
                DynamicLeaf = new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4)
            },
            Speeds = new(5000, 5000, 1),
            Numerics = TwoStrokeConfiguration.RecoveryExample.Numerics with
            {
                MaximumCycles = longRun ? 500 : shortRun ? 80 : 200,
                PeriodicTolerance = 1e-6,
                Courant = refined ? .125 : .25,
                MaximumStepDeg = refined ? .175 : .35,
                Integrator = integrator
            }
        };
        var mappedConfiguration = baseConfiguration with
        {
            Reed = baseConfiguration.Reed with
            {
                DynamicLeaf = null,
                DischargeMap = SyntheticMap("reed_open_area", .15)
            },
            Exhaust = baseConfiguration.Exhaust with
            {
                DischargeMap = SyntheticMap("port_open_area", .17)
            }
        };

        string configurationFile = Path.Combine(AppContext.BaseDirectory, $"dino2-stage15-{Guid.NewGuid():N}.json");
        try
        {
            TwoStrokeFiles.Save(configurationFile, new(baseConfiguration, null));
            var restored = TwoStrokeFiles.Load(configurationFile).Current;
            Check(restored == baseConfiguration && restored.IndependentTransfers?.Paths.Count == 2,
                "independent transfer topology survives project save and reload");
        }
        finally { File.Delete(configurationFile); }

        var staticControlConfiguration = baseConfiguration with { Reed = baseConfiguration.Reed with { DynamicLeaf = null } };
        var staticTimer = Stopwatch.StartNew();
        var staticRun = TwoStrokeSimulator.Solve(staticControlConfiguration, 5000, true, default, null, out var staticState);
        staticTimer.Stop();
        if (staticRun.Point is null)
            throw new InvalidOperationException("The quasi-static control did not provide a certified periodic state.");
        var staticControl = (Name: "quasi-static reed control", Point: staticRun.Point, Milliseconds: staticTimer.Elapsed.TotalMilliseconds);
        Console.WriteLine($"CONTROL quasi_static_cycles={staticRun.Point.Cycles}; " +
            $"periodic={staticRun.Point.PeriodicError:E6}; energy={staticRun.Point.Balance.EnergyJ:E3} J");
        var dynamicTimer = Stopwatch.StartNew();
        Stage15StateSnapshot? seedSnapshot = seedStatePath is null ? null : ReadState(seedStatePath, baseConfiguration, 5000);
        double[]? dynamicSeed = seedSnapshot?.State ?? (warmStart && staticState is not null
            ? MakeDynamicSeed(baseConfiguration, staticState, staticRun.Point.Trace, 5000) : null);
        int cycleOffset = seedSnapshot?.CompletedCycles ?? 0;
        var dynamicRun = TwoStrokeSimulator.Solve(baseConfiguration, 5000, true, default, dynamicSeed, out var terminalState);
        dynamicTimer.Stop();
        Console.WriteLine($"DYNAMIC_STATUS={dynamicRun.Status}; cycles={dynamicRun.Convergence?.Cycles}; " +
            $"periodic={dynamicRun.Convergence?.Residual:E6}; period_two={dynamicRun.Convergence?.PeriodTwoResidual:E6}; " +
            $"dominant={dynamicRun.Convergence?.Dominant}; period_two_component={dynamicRun.Convergence?.PeriodTwoDominant}; " +
            $"failure={dynamicRun.Failure}");
        Console.WriteLine($"INTEGRATOR={integrator}; Courant={baseConfiguration.Numerics.Courant}; " +
            $"maximum_step_deg={baseConfiguration.Numerics.MaximumStepDeg}; start={(seedSnapshot is not null ? $"continued-from-cycle-{cycleOffset}" : warmStart ? "quasi-static-cycle" : "cold")}; " +
            $"wall_ms={dynamicTimer.Elapsed.TotalMilliseconds:F1}");
        if (saveStatePath is not null && terminalState is not null)
        {
            string fullStatePath = Path.GetFullPath(saveStatePath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullStatePath)!);
            File.WriteAllText(fullStatePath, JsonSerializer.Serialize(new Stage15StateSnapshot(
                baseConfiguration, 5000, cycleOffset + (dynamicRun.Convergence?.Cycles ?? 0), terminalState),
                new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            Console.WriteLine($"CYCLE_BOUNDARY_STATE={fullStatePath}; completed_cycles={cycleOffset + dynamicRun.Convergence?.Cycles}");
        }
        if (dynamicRun.Convergence is { } dynamicDiagnostic)
        {
            string historyPath = Path.GetFullPath(Path.Combine("artifacts", "verification", "stage15b",
                $"dynamic-history-{integrator}-{baseConfiguration.Numerics.MaximumCycles}-" +
                $"{(refined ? "refined" : "base")}-{(seedSnapshot is not null ? $"from-{cycleOffset}" : warmStart ? "warm" : "cold")}.csv"));
            Directory.CreateDirectory(Path.GetDirectoryName(historyPath)!);
            File.WriteAllLines(historyPath, new[]
            {
                "cycle,period1_residual,period2_residual,dominant,escape_energy_delta_j,escape_max_cell_relative,escape_worst_cell,escape_mass_delta_kg,escape_mean_temperature_delta_k,escape_mean_pressure_delta_pa,reed_stored_energy_delta_j,reed_viscous_loss_j,reed_impact_loss_j,reed_correction_abs_j,reed_correction_signed_j,external_energy_j,duct_wall_heat_j,system_energy_residual_raw_j,system_energy_residual_corrected_j"
            }.Concat(dynamicDiagnostic.History.Select(row => FormattableString.Invariant(
                $"{cycleOffset + row.Cycle},{row.Residual:R},{row.PeriodTwoResidual:R},{row.Dominant},{row.EscapeEnergyStateDeltaJ:R},{row.MaximumEscapeEnergyRelativeDelta:R},{row.EscapeEnergyWorstCell},{row.EscapeMassStateDeltaKg:R},{row.EscapeMeanTemperatureDeltaK:R},{row.EscapeMeanPressureDeltaPa:R},{row.ReedStoredEnergyDeltaJ:R},{row.ReedViscousDissipationJ:R},{row.ReedImpactDissipationJ:R},{row.ReedEnergyProjectionJ:R},{row.ReedEnergyProjectionSignedJ:R},{row.ExternalEnergyTransferJ:R},{row.DuctWallHeatJ:R},{row.WholeSystemEnergyResidualUncorrectedJ:R},{row.WholeSystemEnergyResidualJ:R}"))));
            Console.WriteLine($"CYCLE_HISTORY_CSV={historyPath}");
            foreach (var row in dynamicDiagnostic.History.Where(row => row.Cycle % 20 == 0 ||
                         row.Cycle >= dynamicDiagnostic.Cycles - 3))
                Console.WriteLine($"CYCLE c={cycleOffset + row.Cycle}; residual={row.Residual:E6}; period_two={row.PeriodTwoResidual:E6}; " +
                    $"escape_energy_delta_J={row.EscapeEnergyStateDeltaJ:E6}; " +
                    $"escape_max_cell_rel={row.MaximumEscapeEnergyRelativeDelta:E6}@{row.EscapeEnergyWorstCell}; " +
                    $"reed_dU_J={row.ReedStoredEnergyDeltaJ:E6}; viscous_J={row.ReedViscousDissipationJ:E6}; " +
                    $"impact_J={row.ReedImpactDissipationJ:E6}; correction_abs_J={row.ReedEnergyProjectionJ:E6}; " +
                    $"correction_signed_J={row.ReedEnergyProjectionSignedJ:E6}; " +
                    $"system_energy_raw_residual_J={row.WholeSystemEnergyResidualUncorrectedJ:E6}; " +
                    $"system_energy_residual_J={row.WholeSystemEnergyResidualJ:E6}; dominant={row.Dominant}");
        }
        if (dynamicOnly) return;
        var baseline = staticControl;
        var mapped = RunOne("mapped reed + mapped exhaust + quasi-static reed + two independent transfer ducts", mappedConfiguration);
        var exhaustOnlyConfiguration = TwoStrokeConfiguration.RecoveryExample with
        {
            Exhaust = TwoStrokeConfiguration.RecoveryExample.Exhaust with
            {
                DischargeMap = SyntheticMap("port_open_area", .17)
            },
            Numerics = TwoStrokeConfiguration.RecoveryExample.Numerics with
            {
                MaximumCycles = 80,
                PeriodicTolerance = 1e-5
            }
        };
        var exhaustOnly = RunOne("mapped exhaust full engine", exhaustOnlyConfiguration, 1000);
        var faceGeometryConfiguration = staticControlConfiguration with
        {
            IndependentTransfers = new TransferDuctSet([
                baseConfiguration.IndependentTransfers!.Paths[0] with
                {
                    CrankcaseFace = new PistonPort(.042, .009, .011, .00020, .73),
                    CylinderFace = new PistonPort(.043, .009, .011, .00018, .74),
                    CrankcasePhaseDeg = .5, CylinderPhaseDeg = -.5
                },
                baseConfiguration.IndependentTransfers.Paths[1] with
                {
                    CrankcaseFace = new PistonPort(.043, .009, .010, .00016, .75),
                    CylinderFace = new PistonPort(.042, .010, .011, .00020, .73),
                    CrankcasePhaseDeg = -.5, CylinderPhaseDeg = .5
                }
            ])
        };
        var faceGeometry = RunOne("independent transfer face windows + phases", faceGeometryConfiguration);
        Check(baseline.Point.Balance.EnergyJ is var e0 && Math.Abs(e0) < 1e-8,
            "constant Cd engine closes cycle energy");
        Check(mapped.Point.Balance.EnergyJ is var e1 && Math.Abs(e1) < 1e-8,
            "combined mapped engine closes cycle energy");
        Check(Math.Abs(mapped.Point.Balance.MassKg) < 1e-12,
            "combined mapped engine closes cycle mass");
        Check(mapped.Point.PeriodicError < 1e-6,
            "combined mapped engine converges periodically");
        Console.WriteLine($"MAP_TRACE count={mapped.Point.Trace.Count(sample => sample.ReedMapCd is not null)} " +
            $"lift_max_m={mapped.Point.Trace.Max(sample => sample.ReedLiftM):E4} " +
            $"residual_max_kg_s={mapped.Point.Trace.Where(sample => sample.ReedMapMassResidualKgPerS is not null)
                .Select(sample => Math.Abs(sample.ReedMapMassResidualKgPerS!.Value)).DefaultIfEmpty(0).Max():E4}");
        Check(mapped.Point.Trace.Any(sample => sample.ReedMapCd is not null) &&
            mapped.Point.Trace.Where(sample => sample.ReedMapMassResidualKgPerS is not null)
                .All(sample => Math.Abs(sample.ReedMapMassResidualKgPerS!.Value) <=
                    Math.Max(1e-9, 1e-7 * Math.Abs(sample.ReedKgPerS))),
            "mapped reed Cd and accepted-flow residual are retained in the engine trace");
        Check(mapped.Point.Trace.Any(sample => sample.ExhaustMapCd is not null),
            "mapped exhaust Cd is retained in the combined engine trace");
        Check(mapped.Point.Trace.All(sample => !sample.ExhaustMapCapacityLimited),
            "combined motor exhaust map resolves without capacity saturation");
        Check(exhaustOnly.Point.PeriodicError < 1e-5 &&
            Math.Abs(exhaustOnly.Point.Balance.EnergyJ) < 1e-8 &&
            Math.Abs(exhaustOnly.Point.Balance.MassKg) < 1e-12,
            "mapped exhaust-only full engine converges and closes mass and energy");
        Check(exhaustOnly.Point.Trace.Any(sample => sample.ExhaustMapCapacityLimited) &&
            exhaustOnly.Point.Trace.Where(sample => sample.ExhaustMapCapacityLimited)
                .All(sample => sample.ExhaustMapMassResidualKgPerS < 0),
            "exhaust capacity clipping is explicit and signed in the full-engine trace");
        Check(Math.Abs(faceGeometry.Point.Balance.MassKg) < 1e-12 &&
            Math.Abs(faceGeometry.Point.Balance.EnergyJ) < 1e-8 && faceGeometry.Point.PeriodicError < 1e-6,
            "independent transfer face openings and phase retain mass, energy and periodic closure");
        Check(dynamicRun.Convergence is { } observed && observed.History.Count == observed.Cycles &&
            observed.History.All(row => double.IsFinite(row.WholeSystemEnergyResidualJ) &&
                double.IsFinite(row.EscapeEnergyStateDeltaJ)),
            "nonconverged structural run retains finite cycle-by-cycle energy and exhaust-state diagnostics");

        Console.WriteLine($"SYNTHETIC_REFERENCE=RecoveryExample; speed=5000 rpm; 2 transfer branches (12+20 cells); " +
            $"dynamic experiment leaf L=.020 m W=.020 m t=.002 m rho=7800 kg/m3 E=2e11 Pa zeta=.9 Aeff=2e-4 m2; reed Cd=.15");
        Print(staticControl);
        Print(baseline);
        Print(mapped);
        Print(exhaustOnly);
        Print(faceGeometry);

        static (string Name, TwoStrokePoint Point, double Milliseconds) RunOne(string name,
            TwoStrokeConfiguration configuration, int rpm = 5000)
        {
            var timer = Stopwatch.StartNew();
            var point = TwoStrokeSimulator.Simulate(configuration, rpm, trace: true);
            timer.Stop();
            return (name, point, timer.Elapsed.TotalMilliseconds);
        }

        static void Print((string Name, TwoStrokePoint Point, double Milliseconds) result)
        {
            var p = result.Point;
            Console.WriteLine($"ENGINE {result.Name}: cycles={p.Cycles}; periodic={p.PeriodicError:E6}; " +
                $"accepted_steps={p.TotalAcceptedSteps}; rejected_steps={p.TotalRejectedSteps}; " +
                $"shaft_W={p.ShaftPowerW:F3}; mass_balance_kg={p.Balance.MassKg:E3}; " +
                $"energy_balance_J={p.Balance.EnergyJ:E3}; reed_dissipation_J={p.Balance.ReedDissipatedEnergyJ:E6}; " +
                $"reed_viscous_J={p.Balance.ReedViscousDissipationJ:E6}; reed_impact_J={p.Balance.ReedImpactDissipationJ:E6}; " +
                $"reed_projection_J={p.Balance.ReedEnergyProjectionJ:E6}; " +
                $"reed_map_limited={p.Trace.Count(sample => sample.ReedMapCapacityLimited)}; " +
                $"exhaust_map_limited={p.Trace.Count(sample => sample.ExhaustMapCapacityLimited)}; " +
                $"max_exhaust_map_residual_kg_s={p.Trace.Where(sample => sample.ExhaustMapMassResidualKgPerS is not null)
                    .Select(sample => Math.Abs(sample.ExhaustMapMassResidualKgPerS!.Value)).DefaultIfEmpty(0).Max():E3}; " +
                $"wall_ms={result.Milliseconds:F1}");
        }

        static double[] MakeDynamicSeed(TwoStrokeConfiguration configuration, double[] staticState,
            IReadOnlyList<TwoStrokeSample> trace, int rpm)
        {
            var seed = new double[staticState.Length + 5];
            staticState.CopyTo(seed, 0);
            var leaf = configuration.Reed.DynamicLeaf ?? throw new InvalidOperationException("Dynamic reed is not configured.");
            double dps = 6 * rpm;
            double displacement(TwoStrokeSample sample) => Math.Clamp(((sample.IntakeValvePressurePa -
                sample.CrankcasePressurePa) * leaf.EffectivePressureAreaM2 -
                configuration.Reed.OpeningPressurePa * configuration.Reed.ThroatM2) /
                leaf.TipStiffnessNPerM, 0, leaf.LimitM);
            int at = 0;
            for (int i = 0; i < trace.Count; i++)
                if (trace[i].AngleDeg >= trace[0].AngleDeg) { at = i; break; }
            int before = Math.Max(0, at - 1), after = Math.Min(trace.Count - 1, at + 1);
            double q = displacement(trace[at]);
            double angleDelta = Math.Max(1e-9, trace[after].AngleDeg - trace[before].AngleDeg);
            double velocity = (displacement(trace[after]) - displacement(trace[before])) * dps / angleDelta;
            seed[^6] = q;
            seed[^5] = Math.Clamp(velocity, -2 * Math.PI * leaf.NaturalFrequencyHz * leaf.LimitM,
                2 * Math.PI * leaf.NaturalFrequencyHz * leaf.LimitM);
            return seed;
        }

        static DischargeMap SyntheticMap(string area, double cd)
        {
            var metadata = new DischargeMapMetadata(area,
                "upstream_stagnation_to_downstream_static", "both",
                "opening_fraction,pressure_ratio,dimensionless",
                "synthetic constant-Cd reference for stage 15B full-engine verification",
                "ports-v4-equivalent-capacity-v1", "synthetic-stage15b-engine");
            return new(metadata,
            [
                new(0, .01, cd), new(0, 1, cd),
                new(.5, .01, cd), new(.5, 1, cd),
                new(1, .01, cd), new(1, 1, cd)
            ]);
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"Stage 15B: {message}.");
        }
    }

    private sealed record Stage15StateSnapshot(TwoStrokeConfiguration Configuration, int Rpm,
        int CompletedCycles, double[] State);

    private static Stage15StateSnapshot ReadState(string path, TwoStrokeConfiguration configuration, int rpm)
    {
        var snapshot = JsonSerializer.Deserialize<Stage15StateSnapshot>(File.ReadAllText(path),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ??
            throw new InvalidDataException("El estado terminal Stage15B está vacío.");
        if (snapshot.Configuration is null) throw new InvalidDataException("Falta la configuración del estado terminal.");
        // An alternate integration scheme may start from the exact same accepted cycle-boundary
        // state for a controlled, paired method comparison. Mesh, physics, boundary treatment,
        // tolerances, speed, and all model inputs remain immutable.
        var comparable = snapshot.Configuration with
        { Numerics = snapshot.Configuration.Numerics with
            {
                MaximumCycles = configuration.Numerics.MaximumCycles,
                Integrator = configuration.Numerics.Integrator,
                Courant = configuration.Numerics.Courant,
                MaximumStepDeg = configuration.Numerics.MaximumStepDeg
            } };
        if (comparable != configuration || snapshot.Rpm != rpm || snapshot.CompletedCycles < 1 ||
            snapshot.State is null || snapshot.State.Length < 1 || snapshot.State.Any(x => !double.IsFinite(x)))
            throw new InvalidDataException("El estado terminal no corresponde a esta configuración 2T, RPM o revisión.");
        return snapshot;
    }
}
