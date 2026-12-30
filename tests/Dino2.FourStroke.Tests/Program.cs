using System.Diagnostics;
using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;
using Dino2.Core.Numerics;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;

if (args is ["--fuel-mass-balance"])
{
    var fuelMassConfiguration = FourStrokeConfiguration.Example with { Speeds = new(3000, 3000, 1) };
    var point = FourStrokeSimulator.Simulate(fuelMassConfiguration, 3000);
    var intakeClose = point.Trace.Single(sample => Math.Abs(sample.AngleDeg - fuelMassConfiguration.IntakeValve.ClosesDeg) < 1e-9);
    double expectedFuelMassKg = intakeClose.FreshMassKg / fuelMassConfiguration.Combustion.AirFuelRatio;
    if (Math.Abs(point.FuelMassKg - expectedFuelMassKg) > 1e-12 * Math.Max(expectedFuelMassKg, 1e-12))
        throw new Exception($"Fuel mass must equal trapped fresh air divided by AFR: expected {expectedFuelMassKg:R} kg, got {point.FuelMassKg:R} kg.");
    Console.WriteLine(FormattableString.Invariant($"PASS 4T air/fuel mass balance: air={intakeClose.FreshMassKg:R} kg fuel={point.FuelMassKg:R} kg AFR={fuelMassConfiguration.Combustion.AirFuelRatio:R} netWork={point.NetWorkJ:R} brakePower={point.BrakePowerW:R} volumetricEfficiency={point.VolumetricEfficiency:R}"));
    return 0;
}

if (args is ["--supercharging-4t"])
{
    static void Require4(bool valid, string label) { if (!valid) throw new Exception(label); }
    var basis = FourStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
    var atmospheric = EngineSimulation.Run(basis).Points.Single();
    Console.WriteLine(FormattableString.Invariant(
        $"4T-ATM brakeW={atmospheric.BrakePowerW:G9} bmep={atmospheric.BmepPa:G9} volEff={atmospheric.VolumetricEfficiency:G7} massRes={atmospheric.MassResidualKg:E3} energyRes={atmospheric.EnergyResidualJ:E3}"));
    // Roots sized for the 400 cc cylinder at 4000 RPM (demand ~0.02 kg/s at boost).
    var rootsChain = new EngineSupercharging(
        new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
        { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = 2.2e-4, EffectiveLeakageAreaM2 = 4e-6, Provenance = "genérico de prueba" },
        new GasLinkComponent(GasLinkComponentKind.Intercooler)
        { Effectiveness = .7, CoolantTemperatureK = 300, FaceAreaM2 = .02, PressureLossCoefficient = 2 });
    var boosted = EngineSimulation.Run(basis with { Supercharging = rootsChain }).Points.Single();
    var sum = boosted.Supercharging!;
    Console.WriteLine(FormattableString.Invariant(
        $"4T-ROOTS-IC outletPa={sum.OutletPressurePa:F0} outletK={sum.OutletTemperatureK:F2} mdotMean={sum.MeanMassFlowKgPerS:G9} shaftCompW={sum.ShaftPowerW:G9} coupled={sum.CouplingConverged} iters={sum.Iterations} brakeW={boosted.BrakePowerW:G9} atmBrakeW={atmospheric.BrakePowerW:G9} bmep={boosted.BmepPa:G9} volEff={boosted.VolumetricEfficiency:G7}"));
    Require4(sum.OutletPressurePa > 120000, "4T Roots: sobrepresión acoplada");
    Require4(sum.ShaftPowerW > 0 && boosted.BrakePowerW > atmospheric.BrakePowerW, "4T Roots: neto supera al atmosférico tras restar el compresor una vez");
    Require4(Math.Abs(boosted.MassResidualKg) < 1e-9 && Math.Abs(boosted.EnergyResidualJ) < 1e-4, "4T Roots: balances internos");
    // Centrifugal on the labelled synthetic map (reactive/duct-free path with thermochemistry).
    var reactiveBasis = ThermochemicalOptions.Example with
    {
        Speeds = new(4000, 4000, 1),
        Supercharging = new EngineSupercharging(
            new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
            { DriveRatio = 20, MechanicalEfficiency = .97, Map = SyntheticCompressorMap.Generate(140000, .05, 1.9, .72), MaximumShaftSpeedRpm = 150000, Provenance = "mapa sintético de prueba" })
    };
    var cent = EngineSimulation.Run(reactiveBasis).Points.Single();
    var centSum = cent.Supercharging!;
    Console.WriteLine(FormattableString.Invariant(
        $"4T-CENT outletPa={centSum.OutletPressurePa:F0} outletK={centSum.OutletTemperatureK:F2} mdotMean={centSum.MeanMassFlowKgPerS:G9} shaftCompW={centSum.ShaftPowerW:G9} coupled={centSum.CouplingConverged} status={centSum.DomainStatus} brakeW={cent.BrakePowerW:G9}"));
    Require4(centSum.OutletPressurePa > 115000 && cent.BrakePowerW > 0, "4T centrífugo: punto de mapa acoplado");
    Console.WriteLine("PASS 4T monocilíndrico sobrealimentado: Roots+IC y centrífugo por mapa (acoplamiento medio).");
    return 0;
}
if (args is ["--boundary-notices"])
{
    CouplingChecks.Serialization();
    Console.WriteLine("PASS boundary notices and historical JSON contracts");
    return 0;
}
if (args is ["--recovery"])
{
    ReservoirChecks.Run();
    return 0;
}
if (args is ["--campaign", var mode])
{
    Stage11Campaign.Run(mode);
    return 0;
}
if (args is ["--stage12", var mode12])
{
    CouplingChecks.RunCampaign(mode12);
    return 0;
}
if (args is ["--stage14b"])
{
    Interface14BChecks.Run();
    Console.WriteLine("PASS C13-01, C13-02, C13-03");
    return 0;
}
if (args is ["--stage14c"] or ["--stage14c", _])
{
    Interface14CChecks.Run(args.Length == 2 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 140301);
    return 0;
}
if (args is ["--stage13", var mode13, var path13])
{
    switch (mode13)
    {
        case "bench": Stage13Bench.Run(path13, false); break;
        case "thermal": Stage13Bench.Run(path13, true); break;
        case "micro": Stage13Bench.Micro(path13); break;
        default: throw new ArgumentException("Usá bench, thermal o micro.");
    }
    return 0;
}

var tests = new List<(string, Action)>();
void Test(string name, Action action) => tests.Add((name, action));
Test("Physical reservoir boundaries, quarter-wave and distributed wall sources", ReservoirChecks.Run);
Test("Compact aperture choking, shock and dynamic plenum acoustics", CouplingChecks.Run);
Test("Variable-property jumps, local transfer and port domain (C13-01 to C13-03)", Interface14BChecks.Run);
Test("Certified port closure, regimes, predictor and generated states", () => Interface14CChecks.Run());
Test("Cd map resolves against the accepted ports-v4 mixed state", () => Interface15BChecks.Run());
void Assert(bool value, string message) { if (!value) throw new Exception(message); }
void Near(double value, double expected, double tolerance = 1e-8) =>
    Assert(double.IsFinite(value) && Math.Abs(value - expected) <= tolerance, $"Expected {expected:R}, got {value:R}");
var c = FourStrokeConfiguration.Example;
var single = c with { Speeds = new(3000, 3000, 1) };
FourStrokePoint? baseline = null;
Test("Slider-crank endpoints, analytic derivative and displacement", () =>
{
    var g = c.Geometry;
    Near(SliderCrank.At(g, 0).VolumeM3, g.DisplacementM3 / 9, 1e-15);
    Near(SliderCrank.At(g, 180).VolumeM3 - SliderCrank.At(g, 0).VolumeM3, g.DisplacementM3, 1e-15);
    for (double a = 10; a < 720; a += 17)
        Near(SliderCrank.At(g, a).VolumeDerivativeM3PerDeg,
            (SliderCrank.At(g, a + .0001).VolumeM3 - SliderCrank.At(g, a - .0001).VolumeM3) / .0002, 1e-12);
});
Test("NASA sensible energy derivative, inversion and continuity", () =>
{
    foreach (double t in new[] { 250.0, 300, 700, 999, 1000, 1001, 1800, 3500, 5900 })
    {
        Near(AirProperties.Temperature(AirProperties.InternalEnergy(t)), t, 1e-7);
        if (t != 1000) Near((AirProperties.InternalEnergy(t + .001) - AirProperties.InternalEnergy(t - .001)) / .002,
            AirProperties.Cp(t) - AirProperties.R, 2e-6);
        Assert(AirProperties.Gamma(t) > 1 && AirProperties.Gamma(t) < 1.5, "Invalid gamma");
    }
    Near(AirProperties.InternalEnergy(1000 + 1e-7), AirProperties.InternalEnergy(1000 - 1e-7), .001);
    Assert(AirProperties.Cp(1800) > AirProperties.Cp(300), "cp is not temperature dependent");
});
Test("Valve lift periodicity and curtain/throat geometry", () =>
{
    var v = c.IntakeValve;
    Near(ValveFlow.Lift(v, v.OpensDeg), 0);
    Near(ValveFlow.Lift(v, v.ClosesDeg), 0);
    Near(ValveFlow.Lift(v, (v.OpensDeg + v.ClosesDeg) / 2), v.MaximumLiftM);
    Near(ValveFlow.Lift(v, 0), ValveFlow.Lift(v, 720));
    Assert(ValveFlow.EffectiveArea(v, 100) <= v.DischargeCoefficient * v.Count * Math.PI * v.DiameterM * v.DiameterM / 4, "Throat exceeded");
});
Test("Discharge map bilinear reference, bounded domain, valve coupling and CSV metadata", () =>
{
    var metadata = new DischargeMapMetadata("curtain_area", "upstream_stagnation_to_downstream_static", "both",
        "opening_fraction,pressure_ratio,dimensionless", "synthetic analytic fixture", "four-stroke-0d-isentropic-nozzle", "synthetic");
    var map = new DischargeMap(metadata, new DischargeMapPoint[]
    {
        new(0, .5, .2), new(0, 1, .4), new(1, .5, .6), new(1, 1, .8)
    });
    Near(map.Evaluate(0, .5), .2); Near(map.Evaluate(1, 1), .8);
    Near(map.Evaluate(.5, .75), .5);
    var constant = new DischargeMap(metadata, new DischargeMapPoint[]
    { new(0,.2,.73), new(0,1,.73), new(1,.2,.73), new(1,1,.73) });
    var historicalArea = ValveFlow.EffectiveArea(c.IntakeValve, 100);
    var mappedValve = c.IntakeValve with { DischargeMap = constant };
    double mappedArea = ValveFlow.EffectiveArea(mappedValve, 100, 100000, 40000);
    Near(mappedArea, historicalArea * .73 / c.IntakeValve.DischargeCoefficient, Math.Abs(mappedArea) * 1e-12);
    Near(ValveFlow.MassRate(mappedArea, 100000, 300, 40000, 300),
        ValveFlow.MassRate(historicalArea * .73 / c.IntakeValve.DischargeCoefficient, 100000, 300, 40000, 300), 1e-15);
    var v = c.IntakeValve with { DischargeMap = map };
    Near(ValveFlow.EffectiveArea(v, (v.OpensDeg + v.ClosesDeg) / 2, 100000, 75000),
        .7 * v.Count * Math.Min(Math.PI * v.DiameterM * v.MaximumLiftM, Math.PI * v.DiameterM * v.DiameterM / 4));
    Assert(v == v with { DischargeMap = new DischargeMap(metadata, map.Points) }, "Map structural equality failed");
    try { map.Evaluate(1.01, .75); throw new Exception("Opening extrapolation accepted"); }
    catch (ArgumentOutOfRangeException) { }
    try { map.Evaluate(.5, .49); throw new Exception("Pressure-ratio extrapolation accepted"); }
    catch (ArgumentOutOfRangeException) { }
    try { _ = new DischargeMap(metadata, new DischargeMapPoint[] { new(0,.5,.2), new(1,.5,.6), new(1,1,.8) });
        throw new Exception("Incomplete grid accepted"); }
    catch (ArgumentException) { }
    try { _ = new DischargeMap(metadata, new DischargeMapPoint[]
        { new(0,.5,.2), new(0,.5,.3), new(1,.5,.6), new(1,1,.8) });
        throw new Exception("Duplicate map coordinate accepted"); }
    catch (ArgumentException) { }
    string csv = Path.Combine(Path.GetTempPath(), "dino2-cd-" + Guid.NewGuid().ToString("N") + ".csv");
    try
    {
        File.WriteAllText(csv, "# reference_area=curtain_area\n# pressure_convention=upstream_stagnation_to_downstream_static\n# direction=both\n# units=opening_fraction,pressure_ratio,dimensionless\n# source=synthetic analytic fixture\n# compatible_model=four-stroke-0d-isentropic-nozzle\n# data_kind=synthetic\nopening_fraction,pressure_ratio,cd\n0,.5,.2\n0,1,.4\n1,.5,.6\n1,1,.8\n");
        var imported = DischargeMapFile.Load(csv);
        Near(imported.Map.Evaluate(.5,.75), .5);
        Assert(imported.Sha256.Length == 64 && imported.Map.Metadata.DataKind == "synthetic", "CSV provenance missing");
        var restored = System.Text.Json.JsonSerializer.Deserialize<DischargeMap>(System.Text.Json.JsonSerializer.Serialize(imported.Map))!;
        Near(restored.Evaluate(.5,.75), .5);
        Assert(restored.Metadata.DataSha256 == imported.Sha256, "map persistence lost source hash");
    }
    finally { File.Delete(csv); }
});
Test("Measured crank-angle lift profile interpolation, periodicity and geometric area", () =>
{
    var v = c.IntakeValve with { OpensDeg = 0, ClosesDeg = 200, LiftProfile = new ValveLiftPoint[]
    {
        new(0, 0), new(80, 0), new(100, .001), new(130, .008), new(170, .004), new(200, 0), new(720, 0)
    }, LiftProfileSource = "independent-test.csv", LiftProfileSha256 = new string('a', 64) };
    Near(ValveFlow.Lift(v, 115), .0045);
    Near(ValveFlow.Lift(v, 115 - 720), .0045);
    Near(ValveFlow.Lift(v, 720), 0);
    Near(ValveFlow.Lift(v, 250), 0);
    Assert(ValveFlow.EffectiveArea(v, 130) <= v.DischargeCoefficient * v.Count * Math.PI * v.DiameterM * v.DiameterM / 4,
        "Measured lift exceeded the valve throat");
    string csv = Path.Combine(Path.GetTempPath(), "dino2-lift-" + Guid.NewGuid().ToString("N") + ".csv");
    try
    {
        File.WriteAllText(csv, "crank_angle_deg,lift_mm\n0,0\n80,0\n100,1\n130,8\n170,4\n200,0\n720,0\n");
        var imported = ValveLiftProfileFile.Load(csv, v.MaximumLiftM);
        Assert(imported.Points.SequenceEqual(v.LiftProfile!) && imported.Sha256.Length == 64 && imported.Source.EndsWith(".csv"),
            "CSV lift profile import or provenance failed");
    }
    finally { File.Delete(csv); }
    try
    {
        (c with { IntakeValve = v with { LiftProfile = [new(0, 0), new(400, .009), new(720, 0)] } }).Validate(false);
        throw new Exception("Profile above maximum valve lift was accepted");
    }
    catch (ArgumentException ex) when (ex.Message.Contains("perfil", StringComparison.OrdinalIgnoreCase)) { }
});
Test("Cam motion families, crank/cam conversion, rocker geometry and solver-coupled area", () =>
{
    var basis = FourStrokeConfiguration.Example with { Speeds = new(3000, 3000, 1) };
    CamLobeDesign Make(CamMotionLaw law) => new()
    {
        MotionLaw = law, Mechanism = ValveMechanism.DirectActing, Follower = FollowerKind.Roller,
        BaseCircleRadiusM = .014, RollerRadiusM = .006, MaximumValveLiftM = .008,
        ValveClearanceM = .0002, DurationCrankDeg = 240, CenterCrankDeg = 100
    };
    foreach (CamMotionLaw law in Enum.GetValues<CamMotionLaw>())
    {
        var lobe = Make(law);
        if (law == CamMotionLaw.ClampedSpline)
            lobe = lobe with { ControlPoints = [new(0, 0), new(.1, .08), new(.25, .5), new(.4, .9), new(.5, 1)] };
        lobe.Validate();
        Assert(lobe.ContinuityOrder == law switch
        {
            CamMotionLaw.Cycloidal or CamMotionLaw.Polynomial345 => CamContinuityOrder.C2,
            CamMotionLaw.Polynomial4567 => CamContinuityOrder.C3,
            _ => CamContinuityOrder.C1
        }, $"{law}: derivative continuity contract changed.");
        Near(lobe.ValveLiftAtCrankDeg(lobe.OpeningCrankDeg), 0, 1e-12);
        Near(lobe.ValveLiftAtCrankDeg(lobe.CenterCrankDeg), .008, 1e-12);
        Near(lobe.ValveLiftAtCrankDeg(lobe.ClosingCrankDeg), 0, 1e-12);
        double h = 1e-3;
        double edgeVelocity = (lobe.ValveLiftAtCrankDeg(lobe.OpeningCrankDeg + h) -
            lobe.ValveLiftAtCrankDeg(lobe.OpeningCrankDeg - h)) / (2 * h);
        Assert(Math.Abs(edgeVelocity) < 1e-4, $"{law} did not preserve zero endpoint velocity: {edgeVelocity:R} m/degree");
        var generated = lobe.ApplyTo(basis.IntakeValve);
        (basis with { IntakeValve = generated }).Validate(false);
        Assert(generated.LiftProfile!.Count >= 1441 && generated.LiftProfile[0].LiftM == generated.LiftProfile[^1].LiftM &&
            generated.LiftProfileSource!.StartsWith("generated-cam:") && generated.LiftProfileSha256!.Length == 64,
            $"{law}: generated profile lost periodicity or provenance");
    }
    Assert(Math.Abs(Make(CamMotionLaw.Harmonic).ValveLiftAtCrankDeg(40) -
        Make(CamMotionLaw.Sinusoidal).ValveLiftAtCrankDeg(40)) > 1e-5, "Harmonic family collapsed to the sinusoidal law.");
    var rocker = Make(CamMotionLaw.Polynomial4567) with
    {
        Mechanism = ValveMechanism.RockerArm, CamSideArmM = .028, ValveSideArmM = .035,
        RockerInitialAngleDeg = 5, RockerInputSign = -1, RockerOutputSign = -1
    };
    rocker.Validate();
    Near(rocker.ValveLiftAtCrankDeg(rocker.CenterCrankDeg), .008, 1e-11);
    var intake = Make(CamMotionLaw.Polynomial345);
    var exhaust = Make(CamMotionLaw.Cycloidal) with { CenterCrankDeg = 600, MaximumValveLiftM = .007, DurationCrankDeg = 240 };
    var analysis = CamKinematics.Analyze(intake, exhaust, 6000, .5);
    Near(analysis.LobeSeparationCamDeg, 110, 1e-12);
    Assert(analysis.PeakAccelerationMPerS2 > 0 && analysis.PeakJerkMPerS3 > 0 &&
        analysis.DurationAt050MmCrankDeg is > 0 && analysis.DurationAt100MmCrankDeg is > 0,
        "Cam kinematic output is incomplete.");
    var contact = CamContactGeometry.Analyze(intake);
    Assert(contact.Samples.Count == 1441 && contact.MaximumPressureAngleDeg > 0 &&
        contact.Samples[0].CamAngleDeg == 0 && contact.Samples[^1].CamAngleDeg == 360,
        "Cam contact geometry/closure is invalid.");
    string csvPath = Path.Combine(Path.GetTempPath(), "dino2-cam-" + Guid.NewGuid().ToString("N") + ".csv");
    string dxfPath = Path.Combine(Path.GetTempPath(), "dino2-cam-" + Guid.NewGuid().ToString("N") + ".dxf");
    try
    {
        FourStrokeDesignFiles.ExportValveLiftCsv(csvPath, intake, .5);
        FourStrokeDesignFiles.ExportCamProfileDxf(dxfPath, intake, 720);
        var importedValve = FourStrokeDesignFiles.ImportValveLiftCsv(csvPath, FourStrokeConfiguration.Example.IntakeValve);
        var imported = importedValve.LiftProfile!;
        string dxf = File.ReadAllText(dxfPath);
        var expectedProfile = intake.CreateValveLiftProfile(.5);
        bool csvOk = imported.Count == expectedProfile.Count && importedValve.LiftProfileSha256?.Length == 64 &&
            imported.Zip(expectedProfile).All(pair => pair.First.CrankAngleDeg == pair.Second.CrankAngleDeg &&
                Math.Abs(pair.First.LiftM - pair.Second.LiftM) <= 1e-14);
        bool unitsOk = dxf.Contains("$INSUNITS\r\n70\r\n4\r\n", StringComparison.Ordinal);
        bool polylineOk = dxf.Contains("LWPOLYLINE", StringComparison.Ordinal) &&
            dxf.Contains("\r\n90\r\n720\r\n", StringComparison.Ordinal) && dxf.Split("\r\n10\r\n").Length - 1 == 720;
        Assert(csvOk && unitsOk && polylineOk,
            $"CSV/DXF export did not preserve units/count/profile: csv={csvOk}, units={unitsOk}, polyline={polylineOk}.");
        // Independent minimal group-code reader checks the dimensions that CAD receives.
        var dxfLines = dxf.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var pairs = new List<(int Code, string Value)>();
        for (int i = 0; i < dxfLines.Length; i += 2)
            pairs.Add((int.Parse(dxfLines[i], CultureInfo.InvariantCulture), dxfLines[i + 1]));
        var vertexX = new List<double>(); var vertexY = new List<double>();
        int flags = -1, count = -1;
        bool readingCam = false;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i] == (0, "LWPOLYLINE")) { readingCam = true; continue; }
            if (!readingCam || pairs[i].Code == 0) continue;
            if (pairs[i].Code == 70) flags = int.Parse(pairs[i].Value, CultureInfo.InvariantCulture);
            if (pairs[i].Code == 90) count = int.Parse(pairs[i].Value, CultureInfo.InvariantCulture);
            if (pairs[i].Code == 10)
            {
                vertexX.Add(double.Parse(pairs[i].Value, CultureInfo.InvariantCulture));
                if (i + 1 >= pairs.Count || pairs[i + 1].Code != 20)
                    throw new Exception("Independent DXF reader found an X vertex without the following Y vertex.");
                vertexY.Add(double.Parse(pairs[++i].Value, CultureInfo.InvariantCulture));
            }
        }
        Assert(flags == 1 && count == 720 && vertexX.Count == count && vertexY.Count == count,
            "Independent DXF reader found a closed 720-vertex millimetre profile.");
        Assert(vertexX.All(double.IsFinite) && vertexY.All(double.IsFinite), "DXF profile contains non-finite coordinates.");
        Near(Math.Sqrt(vertexX[360] * vertexX[360] + vertexY[360] * vertexY[360]), intake.BaseCircleRadiusM * 1000, 1e-11);
        int centerVertex = (int)Math.Round(intake.CenterCrankDeg);
        double centerRadius = Math.Sqrt(vertexX[centerVertex] * vertexX[centerVertex] + vertexY[centerVertex] * vertexY[centerVertex]);
        Near(centerRadius, (intake.BaseCircleRadiusM + intake.CrankLiftAtCamDeg(intake.CenterCrankDeg)) * 1000, 1e-10);
        var expectedClosedSegment = CamContactGeometry.Analyze(intake, 720).Samples;
        double closure = Math.Sqrt(Math.Pow(vertexX[^1] - vertexX[0], 2) + Math.Pow(vertexY[^1] - vertexY[0], 2));
        double expectedClosure = Math.Sqrt(Math.Pow((expectedClosedSegment[^2].XMetres - expectedClosedSegment[^1].XMetres) * 1000, 2) +
            Math.Pow((expectedClosedSegment[^2].YMetres - expectedClosedSegment[^1].YMetres) * 1000, 2));
        Assert(closure > 0 && Math.Abs(closure - expectedClosure) <= 1e-9,
            "DXF closed flag must close the exact final solver-geometry segment.");
    }
    finally { File.Delete(csvPath); File.Delete(dxfPath); }
    var flatContact = CamContactGeometry.Analyze(intake with { Follower = FollowerKind.FlatTappet }, 720);
    Assert(flatContact.Samples.Count == 721 && flatContact.Samples.All(p => double.IsFinite(p.XMetres) && double.IsFinite(p.YMetres)),
        "Flat tappet envelope produced a non-finite or unclosed profile.");
    try
    {
        CamContactGeometry.Analyze(intake with { Mechanism = ValveMechanism.RockerArm });
        throw new Exception("Unsupported rocker CAD geometry was silently accepted.");
    }
    catch (NotSupportedException ex) when (ex.Message.Contains("pivote", StringComparison.OrdinalIgnoreCase)) { }
    var baseline = FourStrokeSimulator.Simulate(basis, 3000);
    var generatedIntake = intake.ApplyTo(basis.IntakeValve);
    var cammedConfiguration = basis with { IntakeValve = generatedIntake };
    var cammed = FourStrokeSimulator.Simulate(cammedConfiguration, 3000);
    var baselineTrapped = baseline.Trace.Single(p => Math.Abs(p.AngleDeg - basis.IntakeValve.ClosesDeg) < 1e-9).FreshMassKg;
    var cammedTrapped = cammed.Trace.Single(p => Math.Abs(p.AngleDeg - basis.IntakeValve.ClosesDeg) < 1e-9).FreshMassKg;
    Assert(Math.Abs(cammed.IndicatedTorqueNm - baseline.IndicatedTorqueNm) > 1e-5 &&
        Math.Abs(cammedTrapped - baselineTrapped) > 1e-9 &&
        Math.Abs(cammed.PumpingWorkJ - baseline.PumpingWorkJ) > 1e-5,
        "Generated cam was not coupled into gas exchange, trapped mass and pumping work.");
    var persistentHead = FourStrokeHeadDesign.Editable125CcConcept with
    {
        Cylinder = basis.Geometry,
        Intake = new HeadValveGeometry(basis.IntakeValve.Count, basis.IntakeValve.DiameterM,
            basis.IntakeValve.DiameterM * .92, basis.IntakeValve.DiameterM * .85,
            basis.IntakeValve.MaximumLiftM, 45, 0, .014),
        Exhaust = new HeadValveGeometry(basis.ExhaustValve.Count, basis.ExhaustValve.DiameterM,
            basis.ExhaustValve.DiameterM * .92, basis.ExhaustValve.DiameterM * .85,
            basis.ExhaustValve.MaximumLiftM, 45, 0, .014),
        BowlVolumeM3 = basis.Geometry.DisplacementM3 / (basis.Geometry.CompressionRatio - 1),
        Provenance = "synthetic 4T persistence fixture"
    };
    string projectPath = Path.Combine(Path.GetTempPath(), "dino2-designed-head-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        var persistent = cammedConfiguration with { HeadDesign = persistentHead };
        FourStrokeFiles.Save(projectPath, new(persistent, null));
        var restored = FourStrokeFiles.Load(projectPath).Current;
        Assert(restored.IntakeValve == generatedIntake && restored.HeadDesign == persistentHead,
            "Generated cam/head design did not survive project save/reopen.");
    }
    finally { File.Delete(projectPath); }
    Console.WriteLine(FormattableString.Invariant($"CAM-DESIGN 6000 rpm LSA={analysis.LobeSeparationCamDeg:F3}°cam peak={analysis.PeakLiftM * 1000:F3} mm alpha={contact.MaximumPressureAngleDeg:F3}° Tind ref={baseline.IndicatedTorqueNm:F6} Nm cam={cammed.IndicatedTorqueNm:F6} Nm · synthetic numerical verification"));
});
Test("Valve spring preliminary force balance and 125 cc editable head geometry", () =>
{
    var intake = new CamLobeDesign { MaximumValveLiftM = .008, CenterCrankDeg = 100, DurationCrankDeg = 240 };
    var exhaust = intake with { MaximumValveLiftM = .007, CenterCrankDeg = 600 };
    var spring = new ValveSpringDesign(.035, .012, .008, 30000, 180, .050, .030, 12, 0);
    var dynamic = ValveSpringModel.Evaluate(intake, spring, 6000, .5);
    Assert(dynamic.NaturalFrequencyHz > 0 && dynamic.MaximumContactForceN > dynamic.MinimumContactForceN &&
        dynamic.MinimumBlockMarginM > 0 && !dynamic.SpringBlockPredicted,
        "Preliminary spring force/frequency/coil-bind calculation failed.");
    var outside = ValveSpringModel.Evaluate(intake, spring with { ValveMassKg = 1, StiffnessNPerM = 1000,
        PreloadN = 0, SolidHeightM = .047 }, 12000, .5);
    Assert(outside.ContactLossPredicted && outside.SpringBlockPredicted,
        "Insufficient preload/mass or coil-bind conditions were not surfaced as risk flags.");
    var leastContact = dynamic.Samples.MinBy(p => p.RequiredCamContactForceN)!;
    var head = FourStrokeHeadDesign.Editable125CcConcept;
    var report = head.Analyze(6000, .25, intake, exhaust);
    var geometryOnly = head.Analyze(3000);
    Assert(Math.Abs(report.DisplacementM3 * 1e6 - 124.75) < .3 &&
        Math.Abs(report.CompressionRatio - 10.5) < 1e-10 &&
        report.Intake.GoverningGeometricAreaM2 > 0 && report.Intake.GeometricAreaTimeM2S > 0 &&
        report.Intake.SpecificAreaTimeSM > 0 && report.ProjectedSeatBridgeM > 0,
        "125 cc editable head geometry/flow metrics invalid.");
    Assert(geometryOnly.Intake.GeometricAreaTimeM2S is null &&
        Math.Abs(report.Intake.GeometricAreaTimeM2S!.Value / head.Analyze(3000, .25, intake, exhaust).Intake.GeometricAreaTimeM2S!.Value - .5) < 1e-12,
        "Head area-time requires a selected cam profile and scales inversely with RPM.");
    Console.WriteLine(FormattableString.Invariant($"VALVE-DYNAMICS 6000 rpm fn={dynamic.NaturalFrequencyHz:F2} Hz ratio={dynamic.FrequencyRatio:F3} Fcontact=[{dynamic.MinimumContactForceN:F2},{dynamic.MaximumContactForceN:F2}] N min@{leastContact.CrankAngleDeg:F2}° inertia={leastContact.InertialForceN:F2} N block={dynamic.MinimumBlockMarginM * 1000:F2} mm; HEAD Vd={report.DisplacementM3 * 1e6:F3} cc CR={report.CompressionRatio:F3} At,eff={report.Intake.GoverningGeometricAreaM2 * 1e4:F3} cm² At/Vd={report.Intake.SpecificAreaTimeSM:F4} s/m · synthetic generic concept"));
});
Test("Cam multiobjective campaign evaluates complete 4T solver candidates and builds an eligible Pareto front", () =>
{
    var speeds = new RpmRange(3000, 6000, 3000);
    var intake = new CamLobeDesign { MaximumValveLiftM = .008, CenterCrankDeg = 100, DurationCrankDeg = 240 };
    var exhaust = intake with { MaximumValveLiftM = .007, CenterCrankDeg = 600 };
    var spring = new ValveSpringDesign(.045, .012, .018, 24000, 35, .035, .020, .7, 0);
    var basis = FourStrokeConfiguration.Example with
    {
        Speeds = speeds,
        IntakeValve = intake.ApplyTo(FourStrokeConfiguration.Example.IntakeValve),
        ExhaustValve = exhaust.ApplyTo(FourStrokeConfiguration.Example.ExhaustValve),
        IntakeValveSpring = spring,
        ExhaustValveSpring = spring
    };
    var parameters = new DesignParameterSpec[]
    {
        CamDesignParameters.IntakeLiftMm(intake, 7.5, 8.5, .5),
        CamDesignParameters.IntakeDurationDeg(intake, 220, 260, 20)
    };
    var objectives = new StudyObjective[]
    {
        new(ObjectiveKind.PeakPower, new RpmBand(3000, 6000)),
        new(ObjectiveKind.MeanTorque, new RpmBand(3000, 6000)),
        new(ObjectiveKind.MinimumValveDynamicLoad, new RpmBand(3000, 6000))
    };
    var campaign = FourStrokeCamCampaign.Create("synthetic-cam-pareto-smoke", basis, parameters, objectives,
        [new DesignConstraint("pressure-headroom", DesignConstraintKind.MaxPeakPressurePa, 20e6, true)],
        seed: 251024, sampleSize: 2, maximumEvaluations: 4, adaptiveProbe: false);
    var run = DesignEngine.Run(campaign, new FourStrokeDesignEvaluator(campaign));
    string candidateStates = string.Join(" | ", run.Evaluations.Select(e => $"{e.CandidateId}:{e.Status}/{e.Feasibility.Feasible}/scores={string.Join(',', e.Scores)}:{e.Error}"));
    Assert(!run.Cancelled && !run.BudgetExhausted && run.Evaluations.Count == 3 && run.ParetoFront.Count > 0 &&
        run.Evaluations.All(e => e.Status == Dino2.Core.Studies.StudyStatus.Completed && e.Eligible &&
            e.Scores.Count == 3 && e.Scores[2] is > 0 && double.IsFinite(e.Scores[2]!.Value)),
        $"Cam Pareto campaign did not evaluate finite, feasible, solver-complete candidates: {candidateStates}; front={string.Join(',', run.ParetoFront)}");
    Assert(run.Evaluations.All(e => e.Points.Count == 2 && e.Points.All(p => p.Rpm is 3000 or 6000)),
        "Pareto candidate did not run all configured RPM points.");
    Console.WriteLine(FormattableString.Invariant($"CAM-PARETO candidates={run.Evaluations.Count} front=[{string.Join(",", run.ParetoFront)}] objectives=peak-power,mean-torque seed={campaign.Seed} · synthetic model optimization, no experimental guarantee"));
});
Test("Stable 4T design parameter catalog rebuilds cam traces and validates coupled study dimensions", () =>
{
    var basis = FourStrokeConfiguration.Example;
    var intake = new CamLobeDesign { MaximumValveLiftM = basis.IntakeValve.MaximumLiftM,
        DurationCrankDeg = basis.IntakeValve.ClosesDeg - basis.IntakeValve.OpensDeg,
        CenterCrankDeg = (basis.IntakeValve.ClosesDeg + basis.IntakeValve.OpensDeg) / 2 };
    var exhaust = new CamLobeDesign { MaximumValveLiftM = basis.ExhaustValve.MaximumLiftM,
        DurationCrankDeg = basis.ExhaustValve.ClosesDeg - basis.ExhaustValve.OpensDeg,
        CenterCrankDeg = (basis.ExhaustValve.ClosesDeg + basis.ExhaustValve.OpensDeg) / 2 };
    var cam = FourStrokeDesignParameters.Create(FourStrokeDesignParameters.IntakeLift, basis, intake, exhaust, 7, 9, .25);
    var camCandidate = cam.Write(basis, 8.5);
    Assert(Math.Abs(camCandidate.IntakeValve.MaximumLiftM - .0085) < 1e-12 &&
        camCandidate.IntakeValve.LiftProfile is { Count: > 1000 } &&
        camCandidate.IntakeValve.CamDesign?.MaximumValveLiftM == .0085,
        "Cam parameter must update the exact periodic lift trace and valve metadata consumed by the solver.");
    var geometry = FourStrokeDesignParameters.Create(FourStrokeDesignParameters.StudyPrefix + StudyParameter.Compression,
        basis, intake, exhaust, 9, 12, .5).Write(basis, 11);
    Assert(geometry.Geometry.CompressionRatio == 11, "Study-backed compression parameter must write the candidate configuration.");
    try
    {
        FourStrokeDesignParameters.Create(FourStrokeDesignParameters.StudyPrefix + StudyParameter.IntakeLength,
            basis, intake, exhaust, 100, 120, 5);
        throw new Exception("Duct design parameter was accepted without an active 1D gas path.");
    }
    catch (ArgumentException) { }
});
Test("Cam profile changes the 4T valve-flow cycle while retaining a reference baseline", () =>
{
    var historical = FourStrokeSimulator.Simulate(single, 3000);
    var profile = new ValveLiftPoint[] { new(0, .001), new(80, .006), new(120, .008), new(180, .004),
        new(220, 0), new(400, 0), new(570, 0), new(710, 0), new(720, .001) };
    var valve = c.IntakeValve with { LiftProfile = profile, LiftProfileSource = "synthetic-test-trace.csv",
        LiftProfileSha256 = new string('b', 64) };
    var configuration = single with { IntakeValve = valve };
    var measured = FourStrokeSimulator.Simulate(configuration, 3000);
    string projectPath = Path.Combine(Path.GetTempPath(), "dino2-cam-project-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        FourStrokeFiles.Save(projectPath, new(configuration, null));
        var restored = FourStrokeFiles.Load(projectPath).Current.IntakeValve;
        Assert(restored.LiftProfile!.SequenceEqual(profile) && restored.LiftProfileSource == valve.LiftProfileSource &&
            restored.LiftProfileSha256 == valve.LiftProfileSha256, "Cam profile did not survive project save/reopen");
    }
    finally { File.Delete(projectPath); }
    Assert(double.IsFinite(measured.IndicatedTorqueNm) && Math.Abs(measured.IndicatedTorqueNm - historical.IndicatedTorqueNm) > 1e-5,
        "Changing the lift trace did not alter the simulated gas exchange");
    Console.WriteLine($"CAM 4T {measured.Rpm} RPM reference={historical.IndicatedTorqueNm:F6} N·m profile={measured.IndicatedTorqueNm:F6} N·m · synthetic verification, not experiment");
});
Test("Independent sonic mass flux, choking and reverse flow", () =>
{
    const double p = 200000, t = 320, a = .0001;
    double gamma = AirProperties.Gamma(t);
    double sonicT = t * 2 / (gamma + 1);
    double sonicP = p * Math.Pow(2 / (gamma + 1), gamma / (gamma - 1));
    double expected = sonicP / (AirProperties.R * sonicT) * Math.Sqrt(gamma * AirProperties.R * sonicT) * a;
    Near(ValveFlow.MassRate(a, p, t, 50000, t), expected, 1e-12);
    Near(ValveFlow.MassRate(a, p, t, 10000, t), expected, 1e-12);
    Near(ValveFlow.MassRate(a, 50000, t, p, t), -expected, 1e-12);
    Near(ValveFlow.MassRate(a, p, t, p, t), 0);
    Near(ValveFlow.MassRate(0, p, t, 10000, t), 0);
});
Test("Normalized finite Wiebe heat integrates to supplied energy", () =>
{
    double sum = 0;
    const int n = 100000;
    for (int i = 0; i < n; i++) sum += HeatRelease.RatePerDegree(340 + (i + .5) * 40 / n, 340, 40, 2) * 40 / n;
    Near(sum, 1, 1e-9);
    Near(HeatRelease.Fraction(-1, 2), 0);
    Near(HeatRelease.Fraction(1, 2), 1);
});
Test("RK4 independent exponential solution and fourth-order refinement", () =>
{
    double Error(int n)
    {
        double[] y = [1.0], result = new double[1], workspace = new double[5];
        for (int i = 0; i < n; i++)
        {
            RungeKutta.Step((x, s, d) => d[0] = s[0], (double)i / n, y, 1.0 / n, result, workspace);
            y[0] = result[0];
        }
        return Math.Abs(y[0] - Math.E);
    }
    double ratio = Error(10) / Error(20);
    Assert(ratio > 14 && ratio < 18, "RK4 does not converge at fourth order");
});
Test("Closed adiabatic cylinder conservation and independent reversible compression", () =>
{
    var noFlow = single with { IntakeValve = c.IntakeValve with { MaximumLiftM = 0 },
        ExhaustValve = c.ExhaustValve with { MaximumLiftM = 0 }, Thermal = new(450, 0) };
    var equations = new CylinderEquations(noFlow, 3000);
    double[] y = new double[10], next = new double[10], work = new double[50];
    y[0] = .0005; y[1] = y[0] * AirProperties.InternalEnergy(320);
    double initialU = y[1];
    for (int i = 0; i < 3600; i++)
    {
        double angle = 180 + i * .05;
        RungeKutta.Step(equations.Evaluate, angle, y, .05, next, work);
        Array.Copy(next, y, 10);
    }
    Near(y[0], .0005, 1e-15);
    Near(y[1] - initialU + y[3], 0, 1e-9);
    // Entropy integral: ∫cv(T)/T dT = R ln(Vstart/Vend).
    double tf = AirProperties.Temperature(y[1] / y[0]);
    const int steps = 100000;
    double ds = 0, dt = (tf - 320) / steps;
    for (int i = 0; i < steps; i++)
    {
        double t = 320 + (i + .5) * dt;
        ds += (AirProperties.Cp(t) - AirProperties.R) / t * dt;
    }
    Near(ds, AirProperties.R * Math.Log(10), 2e-5);
});
Test("Hohenberg pressure units and friction coefficient units", () =>
{
    Near(LossModels.HeatTransferCoefficient(.0004, 1e5, 400, 8),
        130 * Math.Pow(.0004, -.06) * Math.Pow(400, -.4) * Math.Pow(9.4, .8), 1e-10);
    Near(LossModels.FrictionMep(c.Friction, 5e6, 8), 50000 + .006 * 5e6 + 9000 * 8 + 45 * 64);
});
Test("Periodic firing cycle, mass/energy closure and work decomposition", () =>
{
    baseline = FourStrokeSimulator.Simulate(single, 3000);
    var p = baseline;
    var intakeClose = p.Trace.Single(sample => Math.Abs(sample.AngleDeg - single.IntakeValve.ClosesDeg) < 1e-9);
    Near(p.FuelMassKg, intakeClose.FreshMassKg / single.Combustion.AirFuelRatio, 1e-12);
    Near(p.NetWorkJ, 488.6931277436648, .001);
    Near(p.BrakePowerW, 10481.7780361615, .1);
    Near(p.VolumetricEfficiency, .9323430520365105, 1e-5);
    Near(p.MassResidualKg, 0, 1e-12);
    Near(p.EnergyResidualJ, 0, 1e-7);
    Near(p.GrossWorkJ + p.PumpingWorkJ, p.NetWorkJ, 1e-10);
    Near(p.HeatReleasedJ, p.FuelMassKg * c.Combustion.LowerHeatingValueJPerKg * c.Combustion.HeatReleaseEfficiency, .01);
    Assert(p.PeriodicError < single.Solver.PeriodicTolerance && p.Cycles >= 4, "Periodicity not reached");
    Assert(p.VolumetricEfficiency > .2 && p.VolumetricEfficiency < 1.2, "Implausible reference filling");
    Assert(p.PumpingWorkJ < 0 && p.FrictionWorkJ > 0 && p.BrakePowerW < p.IndicatedPowerW, "Loss signs wrong");
    Assert(p.Trace.All(s => s.MassKg > 0 && s.FreshMassKg >= -1e-10 && s.FreshMassKg <= s.MassKg + 1e-10), "Mass fraction outside physical interval");
});
Test("Grid/time refinement and independent trace work quadrature", () =>
{
    var a = FourStrokeSimulator.Simulate(single with { Solver = c.Solver with { MaximumStepDeg = 1 } }, 3000);
    var b = baseline ?? FourStrokeSimulator.Simulate(single, 3000);
    var fine = FourStrokeSimulator.Simulate(single with { Solver = c.Solver with { MaximumStepDeg = .25, RelativeTolerance = 2e-8 } }, 3000);
    double e1 = Math.Abs(a.NetWorkJ - fine.NetWorkJ), e2 = Math.Abs(b.NetWorkJ - fine.NetWorkJ);
    Console.WriteLine($"Grid W[1,.5,.25]={a.NetWorkJ:R},{b.NetWorkJ:R},{fine.NetWorkJ:R}; errors={e1:E3},{e2:E3}");
    Assert(e2 < .003 * Math.Abs(fine.NetWorkJ), "Work not grid-converged within 0.3%");
    double integrated = 0;
    for (int i = 1; i < fine.Trace.Count; i++) integrated += (fine.Trace[i].PressurePa + fine.Trace[i - 1].PressurePa) / 2 * (fine.Trace[i].VolumeM3 - fine.Trace[i - 1].VolumeM3);
    Near(integrated, fine.NetWorkJ, .03);
});
Test("Reproducibility, RPM response, valve lift and spark sensitivity", () =>
{
    var p = baseline ?? FourStrokeSimulator.Simulate(single, 3000);
    Near(FourStrokeSimulator.Simulate(single, 3000).NetWorkJ, p.NetWorkJ, 0);
    var lift = FourStrokeSimulator.Simulate(single with { IntakeValve = c.IntakeValve with { MaximumLiftM = .004 } }, 3000);
    var spark = FourStrokeSimulator.Simulate(single with { Combustion = c.Combustion with { SparkAdvanceDeg = 5 } }, 3000);
    Assert(Math.Abs(lift.BrakePowerW - p.BrakePowerW) > 20, "Lift has no physical effect");
    Assert(Math.Abs(spark.BrakePowerW - p.BrakePowerW) > 20, "Spark has no physical effect");
    var fast = FourStrokeSimulator.Simulate(c with { Speeds = new(6000, 6000, 1) }, 6000);
    Assert(Math.Abs(fast.IndicatedTorqueNm - p.IndicatedTorqueNm) > .1, "Torque independent of RPM");
    Console.WriteLine($"Sensitivity: base={p.BrakePowerW:F3}W lift4mm={lift.BrakePowerW:F3}W spark5deg={spark.BrakePowerW:F3}W torque6000={fast.BrakeTorqueNm:F4}Nm");
});
Test("Cancellation and explicit nonconvergence failures", () =>
{
    using var cancel = new CancellationTokenSource(); cancel.Cancel();
    try { FourStrokeSimulator.Run(single, cancel.Token); throw new Exception("Cancellation ignored"); }
    catch (OperationCanceledException) { }
    var failed = FourStrokeSimulator.Run(single with { Solver = c.Solver with { MaximumCycles = 3 } });
    Assert(failed.Points.Count == 0 && failed.Failures.Single().Kind == FourStrokeFailureKind.NonConverged,
        "Nonconvergence must retain operating status.");
});
Test("Motoring, limiting RPM and valve timing regression", () =>
{
    var motored = FourStrokeSimulator.Simulate(single with { Combustion = c.Combustion with { LowerHeatingValueJPerKg = 0 } }, 3000);
    Assert(motored.BrakePowerW < 0 && double.IsNaN(motored.BrakeEfficiency), "Motoring was clamped or efficiency invented");
    foreach (int rpm in new[] { 500, 10000 })
    {
        var point = FourStrokeSimulator.Simulate(c with { Speeds = new(rpm, rpm, 1) }, rpm);
        Assert(double.IsFinite(point.BrakePowerW) && point.PeriodicError < c.Solver.PeriodicTolerance, "Limiting RPM failed");
        Near(point.MassResidualKg, 0, 1e-12); Near(point.EnergyResidualJ, 0, 1e-7);
    }
    var late = FourStrokeSimulator.Simulate(single with { IntakeValve = c.IntakeValve with { ClosesDeg = 260 } }, 3000);
    Assert(Math.Abs(late.NetWorkJ - baseline!.NetWorkJ) > 1, "Valve distribution has no effect");
});
Test("4T projects retain A/B, reject missing or incompatible data, and export traceability", () =>
{
    string directory = Path.Combine(Path.GetTempPath(), "Dino2-4T-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(directory);
    try
    {
        string path = Path.Combine(directory, "project.json");
        var b = single with { Geometry = c.Geometry with { CompressionRatio = 11 } };
        FourStrokeFiles.Save(path, new(b, single));
        var loaded = FourStrokeFiles.Load(path);
        Assert(loaded.Current == b && loaded.Original == single, "A or B changed on disk");
        string good = File.ReadAllText(path);
        foreach (var bad in new[] { "{}", "null", "{", good.Replace("\"maximumLiftM\": 0.008,", ""),
            good.Replace("four-stroke-0d-air-v1", "otto-air-standard-v1"), good.Replace("\"boreM\": 0.08", "\"boreM\": -1"),
            good.Replace("\"maximumLiftM\"", "\"unknownLift\"") })
        {
            File.WriteAllText(path, bad);
            bool rejected = false;
            try { FourStrokeFiles.Load(path); }
            catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException) { rejected = true; }
            Assert(rejected, "Bad JSON was accepted");
        }
        FourStrokeFiles.Save(path, new(single, null));
        try { FourStrokeFiles.Save(path, new(single with { Geometry = c.Geometry with { BoreM = 0 } }, null)); }
        catch (ArgumentException) { }
        Assert(FourStrokeFiles.Load(path).Current == single, "Failed save damaged original");
        var result = new FourStrokeResult(single, [baseline!], 0);
        FourStrokeFiles.Export(Path.Combine(directory, "curve.csv"), result);
        FourStrokeFiles.ExportTrace(Path.Combine(directory, "trace.csv"), result, 3000);
        FourStrokeFiles.ExportComparison(Path.Combine(directory, "ab.csv"), result, result);
        Assert(File.ReadAllText(Path.Combine(directory, "curve.csv")).Contains("configuration_SI="), "Missing input provenance");
        Assert(EngineComparison.Compare(result, result).All(p => p.PowerDifferenceW == 0), "Identity A/B does not vanish");
        Assert(!Directory.EnumerateFiles(directory, "*.tmp").Any(), "Temp files leaked");
    }
    finally { Directory.Delete(directory, true); }
});
Test("Measured full sweep and reusable numerical artifacts", () =>
{
    string output = "artifacts/4t-validation"; Directory.CreateDirectory(output);
    FourStrokeSimulator.Run(c); // tier/JIT warmup before measurements
    var elapsed = new List<double>(); var allocations = new List<long>();
    FourStrokeResult? result = null;
    for (int i = 0; i < 3; i++)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        result = FourStrokeSimulator.Run(c);
        elapsed.Add(result.ElapsedMilliseconds);
        allocations.Add(GC.GetAllocatedBytesForCurrentThread() - before);
    }
    FourStrokeFiles.Export(Path.Combine(output, "baseline.csv"), result!);
    FourStrokeFiles.ExportTrace(Path.Combine(output, "baseline-3000.trace.csv"), result!, 3000);
    var lift = FourStrokeSimulator.Run(c with { IntakeValve = c.IntakeValve with { MaximumLiftM = .004 } });
    var spark = FourStrokeSimulator.Run(c with { Combustion = c.Combustion with { SparkAdvanceDeg = 5 } });
    FourStrokeFiles.Export(Path.Combine(output, "lift-4mm.csv"), lift);
    FourStrokeFiles.Export(Path.Combine(output, "spark-5deg.csv"), spark);
    FourStrokeFiles.ExportComparison(Path.Combine(output, "lift-4mm.comparison.csv"), result!, lift);
    FourStrokeFiles.ExportComparison(Path.Combine(output, "spark-5deg.comparison.csv"), result!, spark);
    var study = new List<object>();
    var mediumGrid = new Dictionary<int, FourStrokePoint>();
    var fineGrid = new Dictionary<int, FourStrokePoint>();
    foreach (double h in new[] { 2.0, 1, .5, .25, .125 })
    foreach (int rpm in new[] { 1000, 3000, 6000 })
    {
        var point = FourStrokeSimulator.Simulate(c with { Speeds = new(rpm, rpm, 1), Solver = c.Solver with { MaximumStepDeg = h, RelativeTolerance = 2e-8 } }, rpm);
        study.Add(new { h, rpm, point.NetWorkJ, point.PeakPressurePa, point.VolumetricEfficiency, point.PeriodicError, point.AcceptedSteps });
        if (h == .5) mediumGrid[rpm] = point;
        if (h == .125) fineGrid[rpm] = point;
    }
    foreach (int rpm in fineGrid.Keys)
    {
        var medium = mediumGrid[rpm]; var fine = fineGrid[rpm];
        Assert(Math.Abs(medium.NetWorkJ - fine.NetWorkJ) < .003 * Math.Abs(fine.NetWorkJ), "Work sensitivity exceeds 0.3%");
        Assert(Math.Abs(medium.PeakPressurePa - fine.PeakPressurePa) < .005 * fine.PeakPressurePa, "Peak-pressure sensitivity exceeds 0.5%");
        Assert(Math.Abs(medium.VolumetricEfficiency - fine.VolumetricEfficiency) < .001, "Filling sensitive to discretization");
    }
    var periodicStudy = new List<object>();
    foreach (double tolerance in new[] { 1e-4, 1e-6, 1e-8 })
    {
        var point = FourStrokeSimulator.Simulate(single with { Solver = c.Solver with { PeriodicTolerance = tolerance } }, 3000);
        periodicStudy.Add(new { tolerance, point.Cycles, point.PeriodicError, point.NetWorkJ });
    }
    var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
    File.WriteAllText(Path.Combine(output, "numerical-study.json"), System.Text.Json.JsonSerializer.Serialize(new { grid = study, periodic = periodicStudy }, options));
    var benchmark = new { runtime = Environment.Version.ToString(), logicalProcessors = Environment.ProcessorCount,
        elapsedMs = elapsed, medianMs = elapsed.Order().ElementAt(1), allocatedBytes = allocations,
        rpmPoints = result!.Points.Count, acceptedSteps = result.Points.Sum(p => p.AcceptedSteps), rejectedSteps = result.Points.Sum(p => p.RejectedSteps),
        rhsEvaluations = result.Points.Sum(p => p.RhsEvaluations) };
    File.WriteAllText(Path.Combine(output, "benchmark.json"), System.Text.Json.JsonSerializer.Serialize(benchmark, options));
    Console.WriteLine("BENCHMARK " + System.Text.Json.JsonSerializer.Serialize(benchmark));
    var kernels = new Dictionary<string, double>();
    const int iterations = 200000;
    double sink = 0;
    void Measure(string name, Action<int> action)
    {
        for (int i = 0; i < 10000; i++) action(i);
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++) action(i);
        kernels[name] = timer.Elapsed.TotalMilliseconds;
    }
    Measure("energy_inversion", i => sink += AirProperties.Temperature(AirProperties.InternalEnergy(300 + i % 2800)));
    Measure("compressible_flow", i => sink += ValveFlow.MassRate(.0001, 100000, 320, 30000 + i % 60000, 700));
    Measure("slider_crank", i => sink += SliderCrank.At(c.Geometry, i % 720).VolumeM3);
    var equations = new CylinderEquations(c, 3000);
    double[] state = new double[10], rates = new double[10]; state[0] = .0004; state[1] = state[0] * AirProperties.InternalEnergy(400);
    Measure("whole_rhs_at_intake", i => { equations.Evaluate(100, state, rates); sink += rates[1]; });
    File.WriteAllText(Path.Combine(output, "kernel-benchmark.json"), System.Text.Json.JsonSerializer.Serialize(new { iterations, milliseconds = kernels, sink }, options));
});

if (args is ["--muscl-only"]) { DuctChecks.VerifyMuscl(); Console.WriteLine("PASS MUSCL waves"); return 0; }
if (args is ["--duct-only"]) { DuctChecks.Run(); Console.WriteLine("PASS independent duct benchmarks"); return 0; }
tests.Add(("Independent duct Sod, rigid reflection, variable area balance and temporal order", DuctChecks.Run));
tests.Add(("MUSCL wave propagation and reflection, strong shock, area and refinement", DuctChecks.VerifyMuscl));
int failures = 0;
foreach (var (name, action) in tests)
{
    var timer = Stopwatch.StartNew();
    try { action(); Console.WriteLine($"PASS {name} ({timer.Elapsed.TotalMilliseconds:F1} ms)"); }
    catch (Exception e) { failures++; Console.Error.WriteLine("FAIL " + name + ": " + e); }
}
Console.WriteLine($"{tests.Count - failures}/{tests.Count} 4T test groups passed.");
return failures == 0 ? 0 : 1;
