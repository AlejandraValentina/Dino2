using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args is not [var mode, var output] || mode is not ("4t" or "2t" or "multi" or "bench" or "bench-fixed" or "history" or "mouths" or "transfers" or "convergence-4t" or "entrance" or "entropy" or "darmstadt" or "finite-wave" or "entrance-time" or "mouth-projects" or "2t-phase" or "pressure-archives" or "radial" or "oxidation" or "radial-bench" or "geometry12" or "stage12-projects" or "radial-geometry" or "real-duct"))
    throw new ArgumentException("Uso: Audit modo directorio_salida");
Directory.CreateDirectory(output);
if (mode == "stage12-projects")
{
    var rich = (FourStrokeConfiguration)OxidationCases().Single(x => x.Family == "4T_1D" && x.Variant == "both").Configuration;
    var mouth = (TwoStrokeConfiguration)RadialCases().Single(x => x.Variant == "physical-pressure-radial").Configuration;
    FourStrokeFiles.Save(Path.Combine(output, "4t-oxidacion.json"), new(rich, null));
    TwoStrokeFiles.Save(Path.Combine(output, "2t-boca-radial.json"), new(mouth, null));
    return;
}
if (mode == "real-duct")
{
    RealDuctBench.Run(output);
    return;
}
if (mode == "radial-bench")
{
    RadialBench.Run(output);
    return;
}
if (mode is "bench" or "bench-fixed")
{
    Bench.Run(output, fixedProbes: mode == "bench-fixed");
    return;
}
if (mode == "history")
{
    WritePeriodicHistory(output);
    return;
}
if (mode == "entrance")
{
    MouthBench.Run(output);
    return;
}
if (mode == "entropy")
{
    WriteEntropy(output);
    return;
}
if (mode == "darmstadt")
{
    DarmstadtBench.Run(output);
    return;
}
if (mode == "finite-wave")
{
    FiniteWaveBench.Run(output);
    return;
}
if (mode == "mouth-projects")
{
    WriteMouthProjects(output);
    return;
}
if (mode == "pressure-archives")
{
    foreach (string file in new[] { "2t.pressure.json", "4t.pressure.json" })
    {
        var field = PressureFieldFiles.Load(Path.Combine(output, file));
        Console.WriteLine($"{file}: {field.Rpm} RPM, {field.PeriodDeg}°, {field.Frames.Count} marcos, " +
            $"{field.Frames[0].Transfers?.Count ?? 0} ramales, {field.Provenance?.Build ?? "sin build"}");
    }
    return;
}

using var csv = new StreamWriter(Path.Combine(output, mode + "-runs.csv"), false, new UTF8Encoding(false));
AuditRow.WriteHeader(csv);
var cases = (mode switch
{
    "4t" => Four(),
    "2t" => Two(),
    "mouths" => Mouths(output),
    "radial" => RadialCases(),
    "radial-geometry" => RadialGeometry(),
    "oxidation" => OxidationCases(),
    "geometry12" => GeometryCases(),
    "transfers" => Two().Where(item => item.Family is "transfer_1d" or "transfer_time"),
    "convergence-4t" => Four().Where(item => item.Family is "time" or "entrance" || item.Family == "mesh" && item.Variant == "base"),
    "entrance-time" => EntranceTime(),
    "2t-phase" => TwoStrokePhasing(),
    _ => Multi()
}).ToArray();
var gate = new object();
Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = 3 }, item =>
{
    var timer = Stopwatch.StartNew();
    AuditRow row;
    try
    {
        row = item.Run();
    }
    catch (ArgumentException error) { row = new() { Status = "InputRejected", Detail = error.Message }; }
    catch (ArithmeticException error) { row = new() { Status = error.GetType().Name, Detail = error.Message }; }

    lock (gate)
    {
        row.Write(csv, item, timer.Elapsed.TotalSeconds);
        csv.Flush();
        Console.WriteLine($"{mode} {item.Family}/{item.Variant}/{item.Level} {item.Rpm}: {row.Status} {row.BrakePowerW:R} W");
    }
});

static void WritePeriodicHistory(string output)
{
    const int rpm = 5000;
    var c = TwoStrokeConfiguration.RecoveryExample with { Speeds = new(rpm, rpm, 1) };
    var scenarios = new (string Name, TwoStrokeNumerics Settings)[]
    {
        ("base", c.Numerics),
        ("solo_10_ciclos", c.Numerics with { MaximumCycles = 10 }),
        ("tolerancia_dividida_10", c.Numerics with { PeriodicTolerance = c.Numerics.PeriodicTolerance / 10, MaximumCycles = 150 })
    };
    var results = scenarios.AsParallel().AsOrdered().Select(scenario =>
    {
        var configuration = c with { Numerics = scenario.Settings };
        var run = TwoStrokeSimulator.Sweep(configuration, trace: false).Runs.Single();
        return (scenario.Name, scenario.Settings, Run: run);
    }).ToArray();
    using var file = File.CreateText(Path.Combine(output, "periodic_history.csv"));
    file.WriteLine("scenario,rpm,maximum_cycles,target_residual,status,cycle,residual,period_two_residual,dominant,escape_energy_delta_J,energy_residual_J,cumulative_energy_residual_J,cumulative_absolute_energy_residual_J,brake_power_W");
    foreach (var (name, settings, run) in results)
    {
        double energy = 0, absoluteEnergy = 0;
        foreach (var cycle in run.Convergence?.History ?? throw new InvalidOperationException(run.Failure))
        {
            energy += cycle.WholeSystemEnergyResidualJ;
            absoluteEnergy += Math.Abs(cycle.WholeSystemEnergyResidualJ);
            file.WriteLine(string.Join(",", new object?[] { name, rpm, settings.MaximumCycles, settings.PeriodicTolerance,
                run.Status, cycle.Cycle, cycle.Residual, cycle.PeriodTwoResidual, cycle.Dominant, cycle.EscapeEnergyStateDeltaJ,
                cycle.WholeSystemEnergyResidualJ, energy, absoluteEnergy, run.Point?.ShaftPowerW }.Select(AuditRow.Cell)));
        }
        Console.WriteLine($"{name}: {run.Status}, {run.Convergence.Cycles} ciclos, residual {run.Convergence.Residual:R}");
    }
}

static void WriteMouthProjects(string output)
{
    var two = TwoStrokeFiles.LoadMulti(Path.Combine("examples", "multi-2t-physical-stage12.json")).Current;
    var four = MultiFiles.Load(Path.Combine("examples", "multi-4t-physical-stage12.json")).Current;
    two = two with { Cylinder = two.Cylinder with { Speeds = new(5000, 5000, 1) } };
    four = four with { Cylinder = four.Cylinder with { Speeds = new(3000, 3000, 1) } };
    foreach (double? area in new double?[] { null, .6 })
    {
        string name = area.HasValue ? "contraction" : "pressure";
        var cylinder2 = two.Cylinder with
        {
            Numerics = two.Cylinder.Numerics with { IntakeEntranceAreaRatio = area, ExhaustEntranceAreaRatio = area }
        };
        var cylinder4 = four.Cylinder with
        {
            Ducts = four.Cylinder.Ducts! with { IntakeEntranceAreaRatio = area, ExhaustEntranceAreaRatio = area }
        };
        TwoStrokeFiles.SaveMulti(Path.Combine(output, "multi-2t-" + name + ".json"), new(two with { Cylinder = cylinder2 }));
        MultiFiles.Save(Path.Combine(output, "multi-4t-" + name + ".json"), new(four with { Cylinder = cylinder4 }));
    }
}

static IEnumerable<AuditCase> EntranceTime()
{
    foreach (var b in Four().Where(item => item.Family == "time"))
    {
        var c = (FourStrokeConfiguration)b.Configuration;
        yield return b with { Family = "4T", Variant = "pressure" };
        var modified = c with { Ducts = c.Ducts! with { IntakeEntranceAreaRatio = .6, ExhaustEntranceAreaRatio = .6 } };
        yield return new("4T", "contraction", b.Level, b.Rpm, modified, () => FourRow(modified, b.Rpm));
    }
    foreach (var b in Two().Where(item => item.Family == "time"))
    {
        var c = (TwoStrokeConfiguration)b.Configuration;
        yield return b with { Family = "2T", Variant = "pressure" };
        var modified = c with { Numerics = c.Numerics with { IntakeEntranceAreaRatio = .6, ExhaustEntranceAreaRatio = .6 } };
        yield return new("2T", "contraction", b.Level, b.Rpm, modified, () => TwoRow(modified));
    }
}

static IEnumerable<AuditCase> TwoStrokePhasing()
{
    var b = TwoStrokeConfiguration.RecoveryExample;
    double referenceDuration = b.Combustion.CrankDuration(5000);
    foreach (int rpm in new[] { 4000, 5000, 6000 })
    foreach (bool crank in new[] { false, true })
    {
        var c = b with
        {
            Speeds = new(rpm, rpm, 1),
            Combustion = b.Combustion with { DurationDeg = crank ? referenceDuration : null }
        };
        yield return new("prescribed", crank ? "crank" : "time", 1, rpm, c, () => TwoRow(c));
    }
}

static void WriteEntropy(string output)
{
    const int rpm = 3000;
    var baseline = ThermochemicalOptions.EquilibriumExample with { Speeds = new(rpm, rpm, 1), Ducts = null };
    using var csv = File.CreateText(Path.Combine(output, "entropy-cycle-4t.csv"));
    csv.WriteLine("case,max_step_deg,relative_tolerance,trace_samples,deltaS_J_K,intake_J_K,exhaust_J_K,wall_to_gas_J_K,thermal_generation_J_K,closed_internal_J_K,exchange_internal_J_K,total_generation_J_K,mass_quadrature_kg,energy_residual_J,gross_work_J,pumping_signed_J,net_work_J,friction_J,brake_work_J,CA10_deg,CA50_deg,CA90_deg");
    foreach (bool insulated in new[] { false, true })
    foreach (double step in new[] { .5, .25, .125 })
    {
        var c = baseline with
        {
            Solver = baseline.Solver with { MaximumStepDeg = step, RelativeTolerance = 2e-8 },
            Thermal = insulated ? baseline.Thermal with { HohenbergMultiplier = 0 } : baseline.Thermal
        };
        var p = ReactiveSimulator.Simulate(c, rpm);
        var s = OpenCycleEntropy.FromReservoirCycle(c, p);
        var chemistry = p.Chemistry!;
        csv.WriteLine(string.Join(",", new object?[] { insulated ? "adiabatic" : "wall", step, c.Solver.RelativeTolerance,
            p.Trace.Count, s.StorageChangeJPerK, s.IntakeNetJPerK, s.ExhaustNetJPerK, s.WallToGasJPerK,
            s.HeatTransferProductionJPerK, s.ClosedInternalProductionJPerK, s.GasExchangeInternalProductionJPerK,
            s.TotalProductionJPerK, s.MassQuadratureResidualKg, p.EnergyResidualJ, p.GrossWorkJ, p.PumpingWorkJ,
            p.NetWorkJ, p.FrictionWorkJ, p.NetWorkJ - p.FrictionWorkJ, chemistry.Ca10Deg, chemistry.Ca50Deg, chemistry.Ca90Deg }
            .Select(AuditRow.Cell)));
        if (s.TotalProductionJPerK <= 0 || s.ClosedInternalProductionJPerK <= 0 ||
            Math.Abs(s.TotalProductionJPerK - s.ClosedInternalProductionJPerK - s.GasExchangeInternalProductionJPerK -
                s.HeatTransferProductionJPerK) > 1e-10 || insulated && s.HeatTransferProductionJPerK != 0)
            throw new InvalidOperationException("Open-cycle entropy identities failed.");
    }
}

static IEnumerable<AuditCase> Four()
{
    var path = GasPath.RecoveryExample;
    var b = ThermochemicalOptions.EquilibriumExample with
    {
        Ducts = path with { Courant = .4, Intake = path.Intake with { Cells = 12 }, Exhaust = path.Exhaust with { Cells = 16 } },
        Solver = new(.30, 2e-7, 1e-6, 100)
    };
    const int rpm = 3000;
    AuditCase Case(string family, string variant, int level, int speed, FourStrokeConfiguration c)
    {
        c = c with { Speeds = new(speed, speed, 1) };
        return new(family, variant, level, speed, c, () => FourRow(c, speed));
    }
    FourStrokeConfiguration Mesh(FourStrokeConfiguration c, int scale) => c with
    {
        Ducts = c.Ducts! with
        {
            Intake = c.Ducts.Intake with { Cells = c.Ducts.Intake.Cells * scale },
            Exhaust = c.Ducts.Exhaust with { Cells = c.Ducts.Exhaust.Cells * scale }
        }
    };
    var variants = new Dictionary<string, FourStrokeConfiguration>
    {
        ["base"] = b,
        ["adm_largo_+20%"] = b with { Ducts = b.Ducts! with { Intake = b.Ducts.Intake with { LengthM = b.Ducts.Intake.LengthM * 1.2 } } },
        ["adm_diametro_+10%"] = b with { Ducts = b.Ducts! with { Intake = b.Ducts.Intake with { ValveDiameterM = b.Ducts.Intake.ValveDiameterM * 1.1 } } },
        ["esc_largo_+20%"] = b with { Ducts = b.Ducts! with { Exhaust = b.Ducts.Exhaust with { LengthM = b.Ducts.Exhaust.LengthM * 1.2 } } },
        ["cierre_adm_+10deg"] = b with { IntakeValve = b.IntakeValve with { ClosesDeg = b.IntakeValve.ClosesDeg + 10 } },
        ["cruce_+10deg"] = b with { IntakeValve = b.IntakeValve with { OpensDeg = b.IntakeValve.OpensDeg - 10 } },
        ["compresion_+1"] = b with { Geometry = b.Geometry with { CompressionRatio = b.Geometry.CompressionRatio + 1 } },
        ["avance_+5deg"] = b with { Combustion = b.Combustion with { SparkAdvanceDeg = b.Combustion.SparkAdvanceDeg + 5 } }
    };
    foreach (var (name, configuration) in variants)
        foreach (int scale in new[] { 1, 2, 4 })
            yield return Case("mesh", name, scale, rpm, Mesh(configuration, scale));
    foreach (int factor in new[] { 1, 2, 4 })
    {
        var fixedMesh = Mesh(b, 2);
        yield return Case("time", "base", factor, rpm, fixedMesh with
        {
            Ducts = fixedMesh.Ducts! with { Courant = b.Ducts!.Courant / factor },
            Solver = b.Solver with { MaximumStepDeg = b.Solver.MaximumStepDeg / factor }
        });
    }
    foreach (int scale in new[] { 1, 2, 4 })
    {
        var resolved = Mesh(b, scale);
        yield return Case("entrance", "intake-exhaust-0.6", scale, rpm, resolved with
        {
            Ducts = resolved.Ducts! with { IntakeEntranceAreaRatio = .6, ExhaustEntranceAreaRatio = .6 }
        });
    }
    foreach (int speed in new[] { 1500, 4500, 6000 })
        yield return Case("rpm", "base", 2, speed, Mesh(b, 2));
    yield return Case("domain", "rica_phi_1.05", 1, rpm,
        b with { Combustion = b.Combustion with { AirFuelRatio = SpeciesThermodynamics.StoichiometricAfr / 1.05 } });
    yield return Case("domain", "cruce_alto_presion_escape_+45kPa", 1, rpm,
        b with { IntakeValve = b.IntakeValve with { OpensDeg = -50 }, ExhaustValve = b.ExhaustValve with { ClosesDeg = 760 },
            Exhaust = b.Exhaust with { PressurePa = b.Exhaust.PressurePa + 45000 } });
    yield return Case("physics", "sin_pared_cilindro", 2, rpm, Mesh(b, 2) with { Thermal = b.Thermal with { HohenbergMultiplier = 0 } });
    yield return Case("physics", "sin_friccion", 2, rpm, Mesh(b, 2) with { Friction = new(0, 0, 0, 0) });
    var zero = b with { Ducts = null };
    yield return Case("model", "0D_con_equilibrio", 1, rpm, zero);
    yield return Case("model", "0D_productos_congelados", 1, rpm,
        zero with { Thermochemistry = zero.Thermochemistry! with { Products = ProductChemistry.Frozen } });
    foreach (int speed in new[] { 2000, 4000, 6000 })
    {
        var fixedBase = zero with { Thermochemistry = zero.Thermochemistry! with { BurnLaw = BurnLaw.PrescribedWiebe } };
        yield return Case("wiebe", "ms_prescritos", 1, speed, fixedBase);
        yield return Case("wiebe", "grados_prescritos", 1, speed, fixedBase with { Combustion = fixedBase.Combustion with { DurationDeg = 36 } });
    }
}

static IEnumerable<AuditCase> Two()
{
    var b = TwoStrokeConfiguration.RecoveryExample;
    const int rpm = 5000;
    AuditCase Case(string family, string variant, int level, int speed, TwoStrokeConfiguration c)
    {
        c = c with { Speeds = new(speed, speed, 1) };
        return new(family, variant, level, speed, c, () => TwoRow(c));
    }
    TwoStrokeConfiguration Mesh(TwoStrokeConfiguration c, int scale) => c with
    {
        IntakeDuct = c.IntakeDuct with { Cells = c.IntakeDuct.Cells * scale },
        Expansion = c.Expansion with { Cells = c.Expansion.Cells * scale },
        IndependentTransfers = c.IndependentTransfers is { } ducts ?
            new TransferDuctSet(ducts.Paths.Select(p => p with { Geometry = p.Geometry with { Cells = p.Geometry.Cells * scale } }).ToArray()) : null
    };
    var split = TwoStrokeFiles.Load(Path.Combine("examples", "2t-transfer-faces.json")).Current.IndependentTransfers!;
    var variants = new Dictionary<string, TwoStrokeConfiguration>
    {
        ["base"] = b,
        ["adm_largo_+10%"] = b with { IntakeDuct = b.IntakeDuct with { LengthM = 1.1 * b.IntakeDuct.LengthM } },
        ["esc_colector_+10mm"] = b with { Expansion = b.Expansion with { HeaderM = b.Expansion.HeaderM + .010 } },
        ["esc_camara_diam_+10%"] = b with { Expansion = b.Expansion with { BellyDiameterM = b.Expansion.BellyDiameterM * 1.1 } },
        ["esc_difusor_+15%"] = b with { Expansion = b.Expansion with { DiffuserM = b.Expansion.DiffuserM * 1.15 } },
        ["esc_contracono_+15%"] = b with { Expansion = b.Expansion with { ConeM = b.Expansion.ConeM * 1.15 } },
        ["esc_salida_diam_+10%"] = b with { Expansion = b.Expansion with { StingerDiameterM = b.Expansion.StingerDiameterM * 1.1 } },
        ["lumbrera_esc_techo_-1mm"] = b with { Exhaust = b.Exhaust with { RoofM = b.Exhaust.RoofM - .001 } },
        ["lumbrera_esc_ancho_+10%"] = b with { Exhaust = b.Exhaust with { WidthM = b.Exhaust.WidthM * 1.1 } },
        ["transfer_ancho_+10%"] = b with { Transfer = b.Transfer with { WidthM = b.Transfer.WidthM * 1.1 } },
        ["carter_min_-10%"] = b with { CrankcaseMinimumM3 = b.CrankcaseMinimumM3 * .9 },
        ["lamina_rigidez_+20%"] = b with { Reed = b.Reed with { StiffnessNPerM = b.Reed.StiffnessNPerM * 1.2 } },
        ["avance_+5deg"] = b with { Combustion = b.Combustion with { AdvanceDeg = b.Combustion.AdvanceDeg + 5 } },
    };
    foreach (var (name, configuration) in variants)
        foreach (int scale in new[] { 1, 2, 4 })
            yield return Case("mesh", name, scale, rpm, Mesh(configuration, scale));
    foreach (int factor in new[] { 1, 2, 4 })
    {
        var fixedMesh = Mesh(b, 2);
        yield return Case("time", "base", factor, rpm, fixedMesh with
        { Numerics = b.Numerics with { MaximumStepDeg = b.Numerics.MaximumStepDeg / factor, Courant = b.Numerics.Courant / factor } });
    }
    foreach (int speed in new[] { 4000, 6000 })
        yield return Case("rpm", "base", 2, speed, Mesh(b, 2));
    var portCase = b with { IndependentTransfers = split };
    var longer = portCase with { IndependentTransfers = new TransferDuctSet(split.Paths.Select(p => p with
        { Geometry = p.Geometry with { LengthM = p.Geometry.LengthM * 1.15 } }).ToArray()) };
    foreach (int scale in new[] { 1, 2, 4 })
    {
        yield return Case("transfer_1d", "base", scale, rpm, Mesh(portCase, scale));
        yield return Case("transfer_1d", "ramales_+15%", scale, rpm, Mesh(longer, scale));
    }
    foreach (int factor in new[] { 1, 2, 4 })
    {
        var n = b.Numerics with { MaximumStepDeg = b.Numerics.MaximumStepDeg / factor, Courant = b.Numerics.Courant / factor };
        yield return Case("transfer_time", "base", factor, rpm, Mesh(portCase, 2) with { Numerics = n });
        yield return Case("transfer_time", "ramales_+15%", factor, rpm, Mesh(longer, 2) with { Numerics = n });
    }
    yield return Case("domain", "rica_phi_1.05", 1, rpm,
        b with { Combustion = b.Combustion with { AirFuelRatio = SpeciesThermodynamics.StoichiometricAfr / 1.05 } });
    yield return Case("physics", "sin_pared_cilindro", 2, rpm, Mesh(b, 2) with { Thermal = b.Thermal with { HohenbergMultiplier = 0 } });
    yield return Case("physics", "sin_friccion", 2, rpm, Mesh(b, 2) with { Friction = new(0, 0, 0, 0) });
    yield return Case("boundary", "historico", 2, rpm, Mesh(b, 2) with
        { Numerics = b.Numerics with { Exterior = ExteriorBoundary.HistoricalRiemann } });
    yield return Case("boundary", "radiacion_optativa", 1, rpm, b with
        { Numerics = b.Numerics with { RadiatingExhaust = true } });
    foreach (int speed in new[] { 4000, 6000 })
    {
        var c = b with { Speeds = new(speed, speed, 1) };
        yield return new("initial", "semilla_5000", 1, speed, c, () =>
        {
            var initial = TwoStrokeSimulator.Solve(b, rpm, false, default, null, out var seed);
            return initial.Point is null || seed is null
                ? new() { Status = initial.Status.ToString(), Detail = initial.Failure }
                : ToRow(TwoStrokeSimulator.Solve(c, speed, true, default, seed, out _), c);
        });
    }
    yield return Case("initial", "frio", 1, 4000, b);
    yield return Case("initial", "frio", 1, 6000, b);
}

static IEnumerable<AuditCase> GeometryCases()
{
    foreach (var a in Four().Where(x => x.Family == "time" ||
        x.Family == "mesh" && x.Variant is ("base" or "adm_largo_+20%" or "cierre_adm_+10deg" or "compresion_+1")))
    {
        yield return a with { Family = $"4T_{a.Family}" };
        if (a.Family == "mesh" && a.Level == 2 && a.Variant is ("base" or "compresion_+1"))
            foreach (double shift in new[] { -.05, .05 })
            {
                var c = (FourStrokeConfiguration)a.Configuration;
                c = c with { IntakeValve = c.IntakeValve with { DischargeCoefficient = c.IntakeValve.DischargeCoefficient + shift } };
                yield return new("4T_parameter", a.Variant, shift < 0 ? 1 : 2, a.Rpm, c, () => FourRow(c, a.Rpm));
            }
    }
    foreach (var a in Two().Where(x => x.Family is ("time" or "transfer_1d" or "transfer_time") ||
        x.Family == "mesh" && x.Variant is ("base" or "esc_colector_+10mm" or "adm_largo_+10%")))
    {
        yield return a with { Family = $"2T_{a.Family}" };
        if (a.Family == "mesh" && a.Level == 2 && a.Variant is ("base" or "esc_colector_+10mm"))
            foreach (double shift in new[] { -.05, .05 })
            {
                var c = (TwoStrokeConfiguration)a.Configuration;
                c = c with { Exhaust = c.Exhaust with { Cd = c.Exhaust.Cd + shift } };
                yield return new("2T_parameter", a.Variant, shift < 0 ? 1 : 2, a.Rpm, c, () => TwoRow(c));
            }
    }
}

static IEnumerable<AuditCase> OxidationCases()
{
    const int rpmTwo = 5000, rpmFour = 3000;
    var two = TwoStrokeConfiguration.RecoveryExample with { Speeds = new(rpmTwo, rpmTwo, 1) };
    var four = ThermochemicalOptions.EquilibriumExample with { Speeds = new(rpmFour, rpmFour, 1), Ducts = null };
    four = four with { Thermochemistry = four.Thermochemistry! with { BurnLaw = BurnLaw.PrescribedWiebe } };
    var stoich = SpeciesThermodynamics.StoichiometricAfr;
    foreach (var (name, phi, egr, active) in new[]
    {
        ("r4", 1d, 0d, false), ("stoich", 1d, 0d, true), ("rich", 1.15, 0d, true),
        ("dilute", 1d, .10, true), ("both", 1.15, .10, true), ("domain", 1.15, .29, true)
    })
    {
        var b = two with { Combustion = two.Combustion with
            { AirFuelRatio = stoich / phi, PartialOxidation = active ? new(egr) : null } };
        yield return new("2T", name, 1, rpmTwo, b, () => TwoRow(b));
        var c = four with { Combustion = four.Combustion with { AirFuelRatio = stoich / phi },
            Thermochemistry = four.Thermochemistry! with { PartialOxidation = active ? new(egr) : null } };
        yield return new("4T", name, 1, rpmFour, c, () => FourRow(c, rpmFour));
        if (name is "r4" or "both")
        {
            var d = c with { Ducts = GasPath.RecoveryExample };
            yield return new("4T_1D", name, 1, rpmFour, d, () => FourRow(d, rpmFour));
        }
    }
}

static IEnumerable<AuditCase> RadialCases()
{
    const int rpm = 5000;
    var b = TwoStrokeConfiguration.RecoveryExample;
    b = b with { Speeds = new(rpm, rpm, 1), IntakeDuct = b.IntakeDuct with { Cells = 2 * b.IntakeDuct.Cells },
        Expansion = b.Expansion with { Cells = 2 * b.Expansion.Cells } };
    foreach (bool legacy in new[] { false, true })
    foreach (bool intake in new[] { false, true })
    foreach (bool exhaust in new[] { false, true })
    {
        var c = b with { Numerics = b.Numerics with
        {
            Exterior = legacy ? ExteriorBoundary.HistoricalRiemann : ExteriorBoundary.PressureReservoir,
            IntakeMouth = legacy && !intake ? ExteriorBoundary.PressureReservoir : null,
            ExhaustMouth = legacy && !exhaust ? ExteriorBoundary.PressureReservoir : null,
            IntakeRadialMouth = intake ? new() : null, ExhaustRadialMouth = exhaust ? new() : null
        } };
        yield return new("factorial", $"{(legacy ? "legacy" : "physical")}-{(intake ? "radial" : "pressure")}-{(exhaust ? "radial" : "pressure")}",
            2, rpm, c, () => TwoRow(c));
    }
    foreach (int cells in new[] { 8, 24 })
    {
        var c = b with { Numerics = b.Numerics with { ExhaustRadialMouth = new(cells) } };
        yield return new("radial_mesh", "exhaust", cells, rpm, c, () => TwoRow(c));
    }
    foreach (double far in new[] { 4d, 16d })
    {
        var c = b with { Numerics = b.Numerics with { ExhaustRadialMouth = new(24, far) } };
        yield return new("far_radius", "exhaust", (int)far, rpm, c, () => TwoRow(c));
    }
}

static IEnumerable<AuditCase> RadialGeometry()
{
    foreach (var item in GeometryCases().Where(x => x.Family == "2T_mesh" && x.Level == 2 &&
        x.Variant == "esc_colector_+10mm"))
    {
        var b = (TwoStrokeConfiguration)item.Configuration;
        var c = b with { Numerics = b.Numerics with { ExhaustRadialMouth = new() } };
        yield return new("2T_formulation", item.Variant, item.Level, item.Rpm, c, () => TwoRow(c));
    }
}

static IEnumerable<AuditCase> Mouths(string output)
{
    const int rpm = 5000;
    var b = TwoStrokeConfiguration.RecoveryExample;
    b = b with { Speeds = new(rpm, rpm, 1), IntakeDuct = b.IntakeDuct with { Cells = 2 * b.IntakeDuct.Cells },
        Expansion = b.Expansion with { Cells = 2 * b.Expansion.Cells } };
    var modes = new[] { ExteriorBoundary.PressureReservoir, ExteriorBoundary.HistoricalRiemann };
    foreach (var ports in modes)
    foreach (var intake in modes)
    foreach (var exhaust in modes)
    {
        static string Name(ExteriorBoundary mode) => mode == ExteriorBoundary.PressureReservoir ? "pressure" : "legacy";
        string name = $"{Name(ports)}-{Name(intake)}-{Name(exhaust)}";
        var c = b with { Numerics = b.Numerics with
        {
            Exterior = ports, IntakeMouth = intake == ports ? null : intake, ExhaustMouth = exhaust == ports ? null : exhaust
        } };
        yield return new("factorial", name, 2, rpm, c, () =>
        {
            var run = TwoStrokeSimulator.Sweep(c, trace: true).Runs.Single();
            if (run.Point is { } p)
            {
                using var trace = File.CreateText(Path.Combine(output, name + ".trace.csv"));
                trace.WriteLine("angle_deg,cylinder_Pa,crankcase_Pa,intake_face_Pa,exhaust_face_Pa,reed_kg_s,transfer_kg_s,exhaust_out_kg_s,fresh_cylinder_kg,cylinder_volume_m3");
                foreach (var sample in p.Trace)
                    trace.WriteLine(FormattableString.Invariant($"{sample.AngleDeg:R},{sample.CylinderPressurePa:R},{sample.CrankcasePressurePa:R},{sample.IntakeValvePressurePa:R},{sample.ExhaustPortPressurePa:R},{sample.ReedKgPerS:R},{sample.TransferKgPerS:R},{sample.ExhaustOutKgPerS:R},{sample.FreshCylinderKg:R},{sample.CylinderVolumeM3:R}"));
            }
            return ToRow(run, c);
        });
    }
    foreach (int scale in new[] { 1, 2, 4 })
    {
        var mesh = b with { IntakeDuct = b.IntakeDuct with { Cells = b.IntakeDuct.Cells * scale / 2 },
            Expansion = b.Expansion with { Cells = b.Expansion.Cells * scale / 2 } };
        if (scale != 2)
            yield return new("entrance", "pressure", scale, rpm, mesh, () => TwoRow(mesh));
        foreach (double ratio in scale == 2 ? new[] { .55, .60, .65 } : new[] { .60 })
        {
            var c = mesh with
            {
                Numerics = mesh.Numerics with { IntakeEntranceAreaRatio = ratio, ExhaustEntranceAreaRatio = ratio }
            };
            yield return new("entrance", "intake-exhaust-" + ratio.ToString("0.00"), scale, rpm, c, () => TwoRow(c));
        }
    }
}

static IEnumerable<AuditCase> Multi()
{
    var b = MultiConfiguration.Example(2, ExteriorBoundary.PressureReservoir);
    var cycle = b.Cylinder with { Speeds = new(3000, 3000, 1) };
    b = b with { Cylinder = cycle };
    foreach (int scale in new[] { 1, 2, 4 })
    {
        DuctGeometry Refine(DuctGeometry d) => d with { Cells = d.Cells * scale };
        var ducts = b.Cylinder.Ducts!;
        var common = b.Manifolds!;
        var c = b with
        {
            Cylinder = b.Cylinder with { Ducts = ducts with { Intake = Refine(ducts.Intake), Exhaust = Refine(ducts.Exhaust) } },
            Manifolds = new(common.Intake with { Trunk = Refine(common.Intake.Trunk) }, common.Exhaust with { Trunk = Refine(common.Exhaust.Trunk) })
        };
        foreach (var (name, configuration) in new[] { ("ramales_independientes", c with { Manifolds = null }), ("colectores_compartidos", c) })
            yield return new("mesh", name, scale, 3000, configuration, () =>
            {
                var q = MultiSimulator.Run(configuration).Points.Single();
                return new()
                {
                    Status = q.Status.ToString(), Detail = q.Detail, BrakePowerW = q.Metrics?.BrakePowerW,
                    IndicatedPowerW = q.Metrics?.IndicatedPowerW, TorqueNm = q.Metrics?.BrakeTorqueNm,
                    BmepPa = q.Metrics?.BmepPa, ImepPa = q.Metrics?.ImepPa,
                    Cycles = q.Cycles, Periodic = q.PeriodicError, Steps = q.AcceptedSteps, Rejected = q.RejectedSteps,
                    MassResidualKg = q.Balance?.MassKg, EnergyResidualJ = q.Balance?.TotalEnergyJ,
                    SpeciesResidualKg = q.Balance?.MaximumElementKg, Filling = q.Metrics?.VolumetricEfficiency,
                    PeakPressurePa = q.Cylinders.Count > 0 ? q.Cylinders.Max(x => x.PeakPressurePa) : null
                };
            });
    }
}

static AuditRow FourRow(FourStrokeConfiguration c, int rpm)
{
    const double period = 120;
    var result = EngineSimulation.Run(c);
    if (result.Points.FirstOrDefault() is not { } p)
    {
        var fail = result.Failures.Single();
        return new() { Status = fail.Kind.ToString(), Detail = fail.Message };
    }
    double fuelEnergy = p.FuelMassKg * c.Combustion.LowerHeatingValueJPerKg;
    return new()
    {
        Status = "Periodic", IndicatedPowerW = p.IndicatedPowerW, BrakePowerW = p.BrakePowerW, TorqueNm = p.BrakeTorqueNm,
        ImepPa = p.NetWorkJ / c.Geometry.DisplacementM3, BmepPa = p.BmepPa, FmepPa = p.FrictionWorkJ / c.Geometry.DisplacementM3,
        PeakPressurePa = p.PeakPressurePa, PeakT = p.PeakTemperatureK,
        FuelKg = p.FuelMassKg, Bsfc = p.BrakePowerW > 0 ? p.FuelMassKg * rpm / period / p.BrakePowerW * 3.6e9 : null,
        NetWorkJ = p.NetWorkJ, PumpingOrCaseWorkJ = p.PumpingWorkJ, TraceWorkJ = Work(p.Trace.Select(s => (s.PressurePa, s.VolumeM3))),
        HeatReleaseJ = p.HeatReleasedJ, WallHeatJ = p.WallHeatJ, Filling = p.VolumetricEfficiency,
        Efficiency = fuelEnergy > 0 ? p.BrakePowerW * period / rpm / fuelEnergy : null,
        ResidualFraction = p.Chemistry?.SocResidualFraction, SocT = p.Chemistry?.SocTemperatureK,
        BurnDurationDeg = p.Chemistry?.BurnDurationDeg, CorrelationExtrapolated = p.Chemistry?.FlameCorrelationExtrapolated,
        Ca10Deg = p.Chemistry?.Ca10Deg, Ca50Deg = p.Chemistry?.Ca50Deg, Ca90Deg = p.Chemistry?.Ca90Deg,
        FuelReactedKg = p.Chemistry?.FuelConsumedKg,
        Cycles = p.Cycles, Periodic = p.PeriodicError, Steps = p.AcceptedSteps, Rejected = p.RejectedSteps,
        MassResidualKg = p.MassResidualKg, EnergyResidualJ = p.EnergyResidualJ, SpeciesResidualKg = p.Chemistry?.MaximumSpeciesResidualKg,
        DuctMassResidualKg = p.GasDynamics?.MassResidualKg, DuctEnergyResidualJ = p.GasDynamics?.EnergyResidualJ
    };
}

static AuditRow TwoRow(TwoStrokeConfiguration c) => ToRow(TwoStrokeSimulator.Sweep(c).Runs.Single(), c);

static AuditRow ToRow(TwoStrokeRun run, TwoStrokeConfiguration c)
{
    if (run.Point is not { } p)
        return new() { Status = run.Status.ToString(), Detail = run.Failure, Cycles = run.Convergence?.Cycles,
            Periodic = run.Convergence?.Residual, Steps = run.Convergence?.AcceptedSteps, Rejected = run.Convergence?.RejectedSteps };
    var timing = PrescribedBurnTiming.From(c.Combustion.AdvanceDeg, c.Combustion.DelayS, c.Combustion.DurationS,
        c.Combustion.DurationDeg, c.Combustion.WiebeExponent, p.Rpm);
    return new()
    {
        Status = "Periodic", IndicatedPowerW = p.IndicatedPowerW, BrakePowerW = p.ShaftPowerW, TorqueNm = p.ShaftTorqueNm,
        ImepPa = p.ImepPa, BmepPa = p.BmepPa, FmepPa = p.ImepPa - p.BmepPa,
        PeakPressurePa = p.PeakPressurePa, PeakT = p.PeakTemperatureK,
        FuelKg = p.FuelMassKg, Bsfc = p.BsfcGPerKwh,
        NetWorkJ = p.CylinderWorkJ + p.CrankcaseWorkJ, PumpingOrCaseWorkJ = p.CrankcaseWorkJ,
        TraceWorkJ = Work(p.Trace.Select(s => (s.CylinderPressurePa, s.CylinderVolumeM3))),
        HeatReleaseJ = p.Oxidation?.SeedChemicalReleaseJ ?? p.FuelBurnedKg * SpeciesThermodynamics.LowerHeatingValue,
        FrozenChemicalReleaseJ = p.Oxidation?.FrozenChemicalReleaseJ, FuelReactedKg = p.FuelBurnedKg, WallHeatJ = p.WallHeatJ,
        Filling = p.ChargingEfficiency, Efficiency = p.FuelMassKg > 0 ? p.ShaftPowerW * 60 / p.Rpm / (p.FuelMassKg * SpeciesThermodynamics.LowerHeatingValue) : null,
        ResidualFraction = p.Oxidation?.SocResidualMassFraction ?? p.ResidualMassKg / (p.ResidualMassKg + p.FreshTrappedKg),
        BurnDurationDeg = c.Combustion.CrankDuration(p.Rpm),
        Ca10Deg = p.FuelBurnedKg > 0 ? timing.Ca10Deg : null,
        Ca50Deg = p.FuelBurnedKg > 0 ? timing.Ca50Deg : null,
        Ca90Deg = p.FuelBurnedKg > 0 ? timing.Ca90Deg : null,
        Cycles = p.Cycles, Periodic = p.PeriodicError, Steps = p.TotalAcceptedSteps, Rejected = p.TotalRejectedSteps,
        MassResidualKg = p.Balance.MassKg, EnergyResidualJ = p.Balance.EnergyJ, SpeciesResidualKg = p.Balance.SpeciesKg.ToArray(true).Max(Math.Abs),
        FreshTrappedKg = p.FreshTrappedKg, MarkerResidualKg = p.FreshAccountingResidualKg, Scavenging = p.ScavengingEfficiency,
        TrapEfficiency = p.TrappingEfficiency, FreshShortKg = p.NetFreshExhaustKg
    };
}

static double? Work(IEnumerable<(double P, double V)> values)
{
    var samples = values.ToArray();
    double integral = 0;
    for (int i = 1; i < samples.Length; i++)
        integral += .5 * (samples[i - 1].P + samples[i].P) * (samples[i].V - samples[i - 1].V);
    return samples.Length > 1 ? integral : null;
}

internal sealed record AuditCase(string Family, string Variant, int Level, int Rpm, object Configuration, Func<AuditRow> Run);

internal sealed class AuditRow
{
    internal string Status { get; init; } = "";
    internal string? Detail { get; init; }
    public double? BrakePowerW { get; init; }
    public double? IndicatedPowerW { get; init; }
    public double? TorqueNm { get; init; }
    public double? ImepPa { get; init; }
    public double? BmepPa { get; init; }
    public double? FmepPa { get; init; }
    public double? PeakPressurePa { get; init; }
    public double? PeakT { get; init; }
    public double? FuelKg { get; init; }
    public double? Bsfc { get; init; }
    public double? NetWorkJ { get; init; }
    public double? PumpingOrCaseWorkJ { get; init; }
    public double? TraceWorkJ { get; init; }
    public double? HeatReleaseJ { get; init; }
    public double? FrozenChemicalReleaseJ { get; init; }
    public double? FuelReactedKg { get; init; }
    public double? WallHeatJ { get; init; }
    public double? Filling { get; init; }
    public double? Efficiency { get; init; }
    public double? ResidualFraction { get; init; }
    public double? SocT { get; init; }
    public double? BurnDurationDeg { get; init; }
    public double? Ca10Deg { get; init; }
    public double? Ca50Deg { get; init; }
    public double? Ca90Deg { get; init; }
    public bool? CorrelationExtrapolated { get; init; }
    public double? Cycles { get; init; }
    public double? Periodic { get; init; }
    public double? Steps { get; init; }
    public double? Rejected { get; init; }
    public double? MassResidualKg { get; init; }
    public double? EnergyResidualJ { get; init; }
    public double? SpeciesResidualKg { get; init; }
    public double? DuctMassResidualKg { get; init; }
    public double? DuctEnergyResidualJ { get; init; }
    public double? FreshTrappedKg { get; init; }
    public double? MarkerResidualKg { get; init; }
    public double? Scavenging { get; init; }
    public double? TrapEfficiency { get; init; }
    public double? FreshShortKg { get; init; }

    private static readonly System.Reflection.PropertyInfo[] Measures = typeof(AuditRow).GetProperties();
    private static readonly JsonSerializerOptions Json = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    internal static void WriteHeader(TextWriter writer) => writer.WriteLine(
        "family,variant,level,rpm,status,detail,elapsed_s," + string.Join(",", Measures.Select(p => p.Name)) + ",configuration_json");
    internal void Write(TextWriter writer, AuditCase item, double seconds) =>
        writer.WriteLine(string.Join(",", new object?[] { item.Family, item.Variant, item.Level, item.Rpm, Status, Detail, seconds }
            .Concat(Measures.Select(p => p.GetValue(this))).Append(JsonSerializer.Serialize(item.Configuration, Json)).Select(Cell)));
    internal static string Cell(object? value) => value switch
    {
        null => "", double d when !double.IsFinite(d) => "",
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        string s => "\"" + s.Replace("\"", "\"\"") + "\"",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };
}
