using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Dino2.Core;
using Dino2.Core.Calibration;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

if (args is ["--stage13-final", var finalOutDir]) { Stage13Evidence.FinalRuns(finalOutDir); return 0; }
if (args is ["--stage13-geometry", var geometryOutDir])
{
    Directory.CreateDirectory(geometryOutDir);
    Stage13Evidence.ScavengingSolver(geometryOutDir);
    Stage13Evidence.X30Comparative(geometryOutDir);
    return 0;
}
if (args is ["--stage13-evidence", var stage13OutDir]) { Stage13Evidence.Run(stage13OutDir); return 0; }
if (args is ["--output-paths"])
{
    OutputPathGuardChecks.Run();
    return 0;
}
if (args is ["--hold-output-lease", var leasePath, var signalPath])
{
    using IDisposable lease = OutputPathGuard.AcquireOutputLease([leasePath]);
    File.WriteAllText(signalPath, "acquired");
    Thread.Sleep(TimeSpan.FromSeconds(30));
    return 0;
}

var checks = new List<(string Name, Action Check)>();
var example = OttoConfiguration.Example;
var baseline = OttoCycle.Calculate(example);
var temporary = Path.Combine(Path.GetTempPath(), "Dino2-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temporary);

void Check(string name, Action test) => checks.Add((name, test));
void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
void Near(double actual, double expected, double relative = 1e-11, double absolute = 1e-10)
{
    Assert(double.IsFinite(actual) && Math.Abs(actual - expected) <= absolute + relative * Math.Abs(expected),
        $"Expected {expected:R}, actual {actual:R}");
}
void Reject(Action operation)
{
    try { operation(); }
    catch (Exception e) when (e is ArgumentException or JsonException or InvalidDataException) { return; }
    throw new Exception("Invalid input was accepted");
}

Check("Independent numerical reference (80 x 80 mm, r=10)", () =>
{
    Near(baseline.DisplacementM3, 0.00040212385965949355);
    Near(baseline.MassKg, 0.0005189364558775243);
    Near(baseline.WorkJ, 249.8753053848507);
    Near(baseline.Efficiency, 0.6018928294465028);
    Near(baseline.ImepPa, 621388.9063843106);
    Near(baseline.States[1].TemperatureK, 753.565929452874);
    Near(baseline.States[2].TemperatureK, 1868.5485078500865);
    Near(baseline.States[3].TemperatureK, 743.8825595021572);
    Near(baseline.States[2].PressurePa, 6228495.026166956);
});
Check("Energy conservation over 150 deterministic configurations", () =>
{
    var random = new Random(734);
    for (int i = 0; i < 150; i++)
    {
        var c = example with { BoreM = .03 + random.NextDouble() * .12,
            StrokeM = .03 + random.NextDouble() * .12,
            CompressionRatio = 2 + random.NextDouble() * 18,
            Gamma = 1.15 + random.NextDouble() * .4,
            InitialPressurePa = 50_000 + random.NextDouble() * 250_000,
            InitialTemperatureK = 250 + random.NextDouble() * 200,
            HeatInputJPerKg = random.NextDouble() * 1_500_000 };
        var result = OttoCycle.Calculate(c);
        Near(result.HeatInJ - result.HeatOutJ, result.WorkJ);
        foreach (var state in result.States)
            Near(state.PressurePa * state.VolumeM3,
                result.MassKg * c.GasConstantJPerKgK * state.TemperatureK);
        Assert(result.Efficiency > 0 && result.Efficiency < 1, "Efficiency outside [0,1]");
        Assert(result.States[2].TemperatureK >= result.States[1].TemperatureK, "Heat addition cooled gas");
    }
});
Check("Net work equals independent numerical integral of p dV", () =>
{
    var s = baseline.States;
    double Integrate(CycleState start, double endVolume)
    {
        const int n = 50_000;
        double dv = (endVolume - start.VolumeM3) / n;
        double integral = 0;
        for (int i = 0; i < n; i++)
        {
            double v = start.VolumeM3 + (i + .5) * dv;
            integral += start.PressurePa * Math.Pow(start.VolumeM3 / v, example.Gamma) * dv;
        }
        return integral;
    }
    Near(Integrate(s[0], s[1].VolumeM3) + Integrate(s[2], s[3].VolumeM3), baseline.WorkJ, 1e-7);
});
Check("Four-stroke cycle frequency and torque-power identity at every RPM", () =>
{
    foreach (var p in baseline.Points)
    {
        Near(p.IndicatedPowerW, baseline.WorkJ * p.Rpm / 120);
        Near(p.IndicatedPowerW, p.IndicatedTorqueNm * 2 * Math.PI * p.Rpm / 60);
        Near(p.IndicatedTorqueNm * 4 * Math.PI, baseline.WorkJ);
    }
    Near(baseline.Points[0].IndicatedPowerW, 2082.2942115404226);
    Near(baseline.Points[^1].IndicatedPowerW, 12493.765269242534);
});
Check("RPM sweep endpoints, non-divisible interval and single point", () =>
{
    Assert(baseline.Points.Count == 11 && baseline.Points[^1].Rpm == 6000, "Endpoint missing");
    var odd = OttoCycle.Calculate(example with { RpmStart = 1000, RpmEnd = 2100, RpmStep = 500 });
    Assert(odd.Points.Select(p => p.Rpm).SequenceEqual([1000, 1500, 2000]), "Unexpected grid");
    Assert(OttoCycle.Calculate(example with { RpmEnd = 1000 }).Points.Count == 1, "Single RPM failed");
});
Check("Zero heat yields zero work, power and torque", () =>
{
    var result = OttoCycle.Calculate(example with { HeatInputJPerKg = 0 });
    Near(result.WorkJ, 0);
    Near(result.HeatOutJ, 0);
    foreach (var p in result.Points) { Near(p.IndicatedPowerW, 0); Near(p.IndicatedTorqueNm, 0); }
});
Check("Geometry, heat and pressure scaling", () =>
{
    Near(OttoCycle.Calculate(example with { StrokeM = example.StrokeM * 2 }).WorkJ, baseline.WorkJ * 2);
    Near(OttoCycle.Calculate(example with { HeatInputJPerKg = example.HeatInputJPerKg * 2 }).WorkJ, baseline.WorkJ * 2);
    Near(OttoCycle.Calculate(example with { InitialPressurePa = example.InitialPressurePa * 2 }).WorkJ, baseline.WorkJ * 2);
    Assert(OttoCycle.Calculate(example with { CompressionRatio = 12 }).Efficiency > baseline.Efficiency, "r does not increase efficiency");
});
Check("Invalid physical inputs and nonfinite numbers rejected", () =>
{
    OttoConfiguration[] invalid = [example with { BoreM = 0 }, example with { StrokeM = -1 },
        example with { CompressionRatio = 1 }, example with { Gamma = 1 },
        example with { InitialPressurePa = -1 }, example with { InitialTemperatureK = 0 },
        example with { HeatInputJPerKg = -1 }, example with { GasConstantJPerKgK = 0 },
        example with { BoreM = double.NaN }, example with { HeatInputJPerKg = double.PositiveInfinity },
        example with { Gamma = double.NegativeInfinity }];
    foreach (var c in invalid) Reject(() => OttoCycle.Calculate(c));
});
Check("Invalid and excessive RPM sweeps rejected without looping", () =>
{
    OttoConfiguration[] invalid = [example with { RpmStart = 0 }, example with { RpmEnd = 999 },
        example with { RpmEnd = 30001 }, example with { RpmStep = 0 },
        example with { RpmStep = int.MaxValue }, example with { RpmStart = 1, RpmEnd = 30000, RpmStep = 1 }];
    foreach (var c in invalid) Reject(() => OttoCycle.Calculate(c));
});
Check("Engineering envelope corner cases remain finite", () =>
{
    foreach (double ratio in new[] { 1.01, 30.0 })
    foreach (double gamma in new[] { 1.05, 1.67 })
    {
        var result = OttoCycle.Calculate(example with { CompressionRatio = ratio, Gamma = gamma,
            BoreM = 1, StrokeM = 1, InitialPressurePa = 1e6, InitialTemperatureK = 150, HeatInputJPerKg = 3e6 });
        Assert(double.IsFinite(result.WorkJ), "Nonfinite work");
        Near(result.HeatInJ - result.HeatOutJ, result.WorkJ);
    }
});
Check("Configuration persistence and deterministic recalculation", () =>
{
    var path = Path.Combine(temporary, "motor.json");
    ConfigurationFile.Save(path, example);
    var loaded = ConfigurationFile.Load(path);
    Assert(loaded == example, "Configuration changed on disk");
    Near(OttoCycle.Calculate(loaded).WorkJ, baseline.WorkJ, 0, 0);
    ConfigurationFile.Save(path, example with { BoreM = .09 });
    Near(ConfigurationFile.Load(path).BoreM, .09);
    Reject(() => ConfigurationFile.Save(path, example with { Gamma = 0 }));
    Near(ConfigurationFile.Load(path).BoreM, .09);
    Assert(!Directory.EnumerateFiles(temporary, "*.tmp").Any(), "Temporary file leaked");
});
Check("Malformed, incomplete, incompatible and unknown JSON rejected", () =>
{
    var goodPath = Path.Combine(temporary, "good.json");
    ConfigurationFile.Save(goodPath, example);
    string good = File.ReadAllText(goodPath);
    string[] invalid = ["{", "null", "{}", good.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2"),
        good.Replace(OttoCycle.ModelId, "other-model"),
        good.Replace("\"boreM\": 0.08,", ""), good.Replace("\"gamma\": 1.4", "\"gamma\": 0"),
        good.Replace("\"boreM\"", "\"unknown\""),
        "{\"schemaVersion\":1,\"model\":\"otto-air-standard-v1\",\"configuration\":null}"];
    var path = Path.Combine(temporary, "invalid.json");
    foreach (var text in invalid) { File.WriteAllText(path, text); Reject(() => ConfigurationFile.Load(path)); }
});
Check("CSV round trip numbers and traceability across decimal cultures", () =>
{
    var previous = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-UY");
        var path = Path.Combine(temporary, "results.csv");
        ResultCsv.Save(path, baseline);
        var lines = File.ReadAllLines(path);
        Assert(lines.Any(l => l.Contains(OttoCycle.ModelId)), "Missing model");
        Assert(lines.Any(l => l.StartsWith("# configuration_SI=")), "Missing input snapshot");
        var data = lines.Where(l => !l.StartsWith('#')).Skip(1).ToArray();
        Assert(data.Length == baseline.Points.Count, "CSV point count changed");
        var values = data[^1].Split(',');
        Near(double.Parse(values[2], CultureInfo.InvariantCulture), baseline.Points[^1].IndicatedPowerW, 0, 0);
    }
    finally { CultureInfo.CurrentCulture = previous; }
});
Check("Experimental covariance blocks whiten correlated residuals and preserve diagonal weighting", () =>
{
    var parameter = new CalibrationParameter("gain", 1, 0, 3);
    var observations = new[]
    {
        new CalibrationObservation("rpm:1", "power", 1.1, 1, new Dictionary<string, double> { ["gain"] = 1 }),
        new CalibrationObservation("rpm:2", "power", 3.7, 2, new Dictionary<string, double> { ["gain"] = 2 })
    };
    var diagonal = new CalibrationCovarianceBlock("independent", [new("rpm:1", "power"), new("rpm:2", "power")],
        new double[][] { [1, 0], [0, 4] });
    var independent = CalibrationEngine.Run(new("independent", "linear-feature", [parameter], observations, "synthetic", ""),
        seed: 1, starts: 1, maximumEvaluations: 200);
    var blockedDiagonal = CalibrationEngine.Run(new("blocked-diagonal", "linear-feature", [parameter], observations, "synthetic", "", null, [diagonal]),
        seed: 1, starts: 1, maximumEvaluations: 200);
    Near(blockedDiagonal.Parameters[0].Value, independent.Parameters[0].Value, 1e-8, 1e-8);
    Near(blockedDiagonal.WeightedObjective, independent.WeightedObjective, 1e-8, 1e-8);

    var correlated = new CalibrationCovarianceBlock("shared-sensor", [new("rpm:1", "power"), new("rpm:2", "power")],
        new double[][] { [1, 1], [1, 4] });
    var fit = CalibrationEngine.Run(new("correlated", "linear-feature", [parameter], observations, "synthetic", "", null, [correlated]),
        seed: 1, starts: 1, maximumEvaluations: 200);
    var r = fit.Residuals.OrderBy(x => x.Condition, StringComparer.Ordinal).ToArray();
    Near(r[0].WhitenedResidual, r[0].Residual, 1e-7, 1e-7);
    Near(r[1].WhitenedResidual, (r[1].Residual - r[0].Residual) / Math.Sqrt(3), 1e-7, 1e-7);
    Near(fit.WeightedObjective, fit.Residuals.Sum(x => x.WhitenedResidual * x.WhitenedResidual), 1e-8, 1e-8);
});
Check("Singular covariance projects residuals onto an independently checked resolvable subspace", () =>
{
    var factor = CovarianceSubspace.Factor(new double[,] { { 1, 1 }, { 1, 1 } });
    Assert(factor.Rank == 1 && factor.Dimension == 2, "Rank-one common-error covariance was not resolved at rank one.");
    Near(factor.Whiten([2, 2])[0], 2, 1e-12, 1e-12);
    Near(factor.NullspaceNorm([2, 2]), 0, 0, 1e-12);
    Near(factor.Whiten([1, -1]).Sum(v => v * v), 0, 0, 1e-12);
    Near(factor.NullspaceNorm([1, -1]), Math.Sqrt(2), 1e-12, 1e-12);
    Assert(CovarianceSubspace.Factor(new double[,] { { 1, 1 }, { 1, 1 + 1e-12 } }).Rank == 1,
        "A numerical eigenmode below the documented relative threshold was retained.");
    Assert(CovarianceSubspace.Factor(new double[,] { { 1, 1 }, { 1, 1 + 1e-8 } }).Rank == 2,
        "A covariance eigenmode above the documented relative threshold was discarded.");

    var parameter = new CalibrationParameter("gain", 1, 0, 3);
    var observations = new[]
    {
        new CalibrationObservation("a", "power", 1, 1, new Dictionary<string, double> { ["gain"] = 1 }),
        new CalibrationObservation("b", "power", 3, 1, new Dictionary<string, double> { ["gain"] = 1 })
    };
    var block = new CalibrationCovarianceBlock("shared-common-mode", [new("a", "power"), new("b", "power")],
        new double[][] { [1, 1], [1, 1] });
    var problem = new CalibrationProblem("singular-supported-fit", "linear-feature", [parameter], observations,
        "synthetic", "", null, [block]);
    try
    {
        _ = CalibrationEngine.Run(problem, seed: 1, starts: 1, maximumEvaluations: 20);
        throw new Exception("An incompatible null-space residual was silently discarded.");
    }
    catch (CalibrationEvaluationException ex) when (ex.State == "NoValidEvaluation") { }
    var supported = problem with { Observations = [observations[0], observations[1] with { Measured = 1 }] };
    var fit = CalibrationEngine.Run(supported, seed: 1, starts: 1, maximumEvaluations: 80);
    Near(fit.Parameters[0].Value, 1, 0, 0);
    Near(fit.WeightedObjective, 0, 0, 1e-12);
    Assert(fit.CovarianceDiagnostics.Single().ResolvedRank == 1, "Resolved rank was not persisted.");

    const double small = 1e-12;
    var scaledProblem = problem with {
        Parameters = [parameter with { IsFixed = true }],
        Observations = [observations[0] with { Measured = 2 }, observations[1] with
            { Measured = 2 * small, StandardUncertainty = small, Features = new Dictionary<string, double> { ["gain"] = small } }],
        CovarianceBlocks = [block with { Covariance = new double[][] { [1, 0], [0, small * small] } }]
    };
    var scaled = CalibrationEngine.Run(scaledProblem, starts: 1);
    Near(scaled.WeightedObjective, 2, 1e-12, 1e-12);
    Assert(scaled.CovarianceDiagnostics.Single().ResolvedRank == 2, "Unit scaling discarded an independent mode.");
});
Check("Physical observation contracts reject unsupported planes and never alias transfer pressure", () =>
{
    var source = Path.GetFullPath("examples/physical-2t-adapter-design.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, design.Campaign.ConfigurationFile));
    var wrongPlane = design with { Campaign = design.Campaign with { ConfigurationFile = config,
        Observations = [design.Campaign.Observations[0] with { Plane = "plano-fisicamente-incompatible" }] } };
    string wrongPlanePath = Path.Combine(temporary, "wrong-plane.json");
    File.WriteAllText(wrongPlanePath, JsonSerializer.Serialize(wrongPlane, options));
    try { PhysicalCalibrationService.GenerateSynthetic(wrongPlanePath, Path.Combine(temporary, "wrong.json")); }
    catch (InvalidDataException ex) when (ex.Message.Contains("plane", StringComparison.OrdinalIgnoreCase)) { goto planeRejected; }
    throw new Exception("An arbitrary sensor plane was accepted.");
planeRejected:
    var independentRpm = design.Campaign.Observations[0] with { Id = "independent-rpm", Rpm = 6000,
        ConditionId = "steady-6000-rpm" };
    var transfer = design with { Campaign = design.Campaign with { ConfigurationFile = config, MaximumParallelConditions = 2,
        Observations = [design.Campaign.Observations[0] with { Observable = "transfer_pressure_pa", Unit = "Pa", AngleDeg = 140,
            Branch = "transfer-branch-1", Face = "cylinder", Direction = "into-cylinder" }, independentRpm] } };
    string transferPath = Path.Combine(temporary, "transfer.json");
    File.WriteAllText(transferPath, JsonSerializer.Serialize(transfer, options));
    try { PhysicalCalibrationService.GenerateSynthetic(transferPath, Path.Combine(temporary, "transfer-campaign.json")); }
    catch (CalibrationEvaluationBatchException ex) when (ex.Failures.Any(failure => failure.State == "ObservableUnavailable"))
    {
        Assert(ex.CompletedRuns.Any(run => run.Rpm == 6000 && run.State == "Periodic"),
            "A valid parallel condition was discarded when a different channel failed.");
        Assert(ex.Failures.Any(failure => failure.Run?.State == "Periodic" && failure.Run.Rpm == 5000),
            "The failed observation did not retain its completed solver run.");
        return;
    }
    throw new Exception("Missing transfer taps were replaced by another pressure or returned a synthetic measurement.");
});
Check("Experimental chamber pressure observer applies the registered sensor plane and transient response", () =>
{
    var source = Path.GetFullPath("examples/physical-4t-friction-design.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, design.Campaign.ConfigurationFile));
    var baseObservation = design.Campaign.Observations[0] with { Observable = "cylinder_pressure_pa", Unit = "Pa", AngleDeg = 360,
        Channel = "cylinder-pressure-transducer", Plane = "combustion-chamber-flush", OperatorId = "cylinder-pressure-transducer-v1:four-stroke",
        Route = "four-stroke", Component = "cylinder", PositionM = 0, SensorResponse = new InstrumentResponse(1.02, .00015, .00008),
        ClockReference = "crank-angle-encoder-v1", PmsReference = "measured-compression-TDC" };
    var instrumentedDesign = design with { Campaign = design.Campaign with { ConfigurationFile = config, Observations = [baseObservation] } };
    string instrumentedPath = Path.Combine(temporary, "instrumented-pressure-design.json");
    File.WriteAllText(instrumentedPath, JsonSerializer.Serialize(instrumentedDesign, options));
    var instrumented = PhysicalCalibrationService.GenerateSynthetic(instrumentedPath, Path.Combine(temporary, "instrumented-pressure-campaign.json"));
    var directDesign = design with { Campaign = design.Campaign with { ConfigurationFile = config,
        Observations = [baseObservation with { Plane = "solver-derived", OperatorId = null, Route = null, Component = null,
            PositionM = null, SensorResponse = null }] } };
    string directPath = Path.Combine(temporary, "direct-pressure-design.json");
    File.WriteAllText(directPath, JsonSerializer.Serialize(directDesign, options));
    var direct = PhysicalCalibrationService.GenerateSynthetic(directPath, Path.Combine(temporary, "direct-pressure-campaign.json"));
    Assert(Math.Abs(instrumented.SolverPredictions[baseObservation.Id] - direct.SolverPredictions[baseObservation.Id]) > 1,
        "Registered sensor response was not applied to the predicted pressure trace.");
    var invalid = instrumentedDesign with { Campaign = instrumentedDesign.Campaign with { Observations = [baseObservation with { Route = "multi-four-stroke" }] } };
    string invalidPath = Path.Combine(temporary, "instrumented-pressure-invalid.json");
    File.WriteAllText(invalidPath, JsonSerializer.Serialize(invalid, options));
    Reject(() => PhysicalCalibrationService.GenerateSynthetic(invalidPath, Path.Combine(temporary, "bad-pressure.json")));
});
Check("Mono 2T phase observers wrap an EVO-origin trace to the requested PMS angle", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    string designPath = Path.GetFullPath("examples/physical-2t-adapter-design.json");
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(designPath), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(designPath)!, design.Campaign.ConfigurationFile));
    var template = design.Campaign.Observations[0] with { Observable = "cylinder_pressure_pa", Unit = "Pa" };
    var experiment = template with
    {
        Id = "transducer-10", AngleDeg = 10, Route = "two-stroke", Component = "cylinder", PositionM = 0,
        Plane = "combustion-chamber-flush", OperatorId = "cylinder-pressure-transducer-v1:two-stroke",
        SensorResponse = new InstrumentResponse(1, 0, 0)
    };
    var observations = new[] { template with { Id = "pms-0", AngleDeg = 0 }, template with { Id = "pms-360", AngleDeg = 360 },
        template with { Id = "direct-10", AngleDeg = 10 }, experiment };
    string input = Path.Combine(temporary, "phase-wrap-design.json");
    File.WriteAllText(input, JsonSerializer.Serialize(design with { Campaign = design.Campaign with
        { ConfigurationFile = config, Observations = observations } }, options));
    var truth = PhysicalCalibrationService.GenerateSynthetic(input, Path.Combine(temporary, "phase-wrap-campaign.json"));
    var predictions = truth.SolverPredictions;
    Near(predictions["pms-0"], predictions["pms-360"], 0, 1e-7);
    Near(predictions["direct-10"], predictions["transducer-10"], 0, 1e-8);
    Assert(predictions.Values.All(value => value is > 10000 and < 20_000_000),
        "A pre-EVO phase observation extrapolated beyond the physical periodic trace.");
});
Check("Network wall heat comes from integrated cylinder traces", () =>
{
    var source = Path.GetFullPath("examples/physical-multi-4t-adapter-design.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, design.Campaign.ConfigurationFile));
    var campaign = design.Campaign with { ConfigurationFile = config,
        Observations = [design.Campaign.Observations[0] with { Id = "wall-heat", Observable = "wall_heat_j", Unit = "J", Cylinder = 1 }] };
    string designPath = Path.Combine(temporary, "multi-wall-heat.json");
    File.WriteAllText(designPath, JsonSerializer.Serialize(design with { Campaign = campaign }, options));
    var truth = PhysicalCalibrationService.GenerateSynthetic(designPath, Path.Combine(temporary, "wall-heat-campaign.json"),
        Path.Combine(temporary, "wall-heat-truth.json"));
    Assert(truth.SolverPredictions.TryGetValue("wall-heat", out double heat) && Math.Abs(heat) > 1e-6,
        "Integrated multicylinder wall heat was zero or unavailable.");
});
Check("Physical 4T combustion observes phased heat and separates the work balance", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var reference = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(
        File.ReadAllText("examples/physical-4t-friction-campaign.json"), options)!;
    var measurement = reference.Observations[0];
    PhysicalObservation Channel(string id, string observable, double? angle = null) => measurement with
    { Id = id, Observable = observable, Channel = observable, Unit = "J", AngleDeg = angle, StandardUncertainty = 1 };
    string basePath = Path.GetFullPath("examples/4t-400cc.json");
    double initial = FourStrokeFiles.Load(basePath).Current.Combustion.HeatReleaseEfficiency;
    const double target = .9;
    var campaign = reference with
    {
        Name = "synthetic-phased-combustion", ConfigurationFile = basePath, MaximumEvaluations = 5,
        Parameters = [new("release", initial, .8, 1)],
        Bindings = [new("release", "C", "1", "combustion.heatReleaseEfficiency")],
        Observations = [Channel("mid", "heat_released_j", 370), Channel("end", "heat_released_j"),
            Channel("pumping", "pumping_work_j"), Channel("gross", "gross_work_j"),
            Channel("net", "net_work_j"), Channel("friction", "friction_work_j")]
    };
    string designPath = Path.Combine(temporary, "phased-combustion-design.json");
    string campaignPath = Path.Combine(temporary, "phased-combustion-campaign.json");
    File.WriteAllText(designPath, JsonSerializer.Serialize(new PhysicalSyntheticDesign(campaign,
        new Dictionary<string, double> { ["release"] = target }), options));
    var truth = PhysicalCalibrationService.GenerateSynthetic(designPath, campaignPath);
    var y = truth.SolverPredictions;
    Assert(y["mid"] > 0 && y["mid"] < y["end"], "Phased heat must come from the combustion trace.");
    Near(y["net"], y["gross"] + y["pumping"], 1e-10, 1e-10);
    var fit = PhysicalCalibrationService.Run(campaignPath, Path.Combine(temporary, "phased-combustion-fit.json"));
    Near(fit.Optimization.Parameters.Single().Value, target, 1e-10, 1e-10);
    Near(fit.Optimization.WeightedObjective, 0, 0, 1e-10);
});
Check("Cd propagation follows covariance modes and conditions correlated held coefficients", () =>
{
    var conditional = CdDifferentialPropagation.Condition(new double[,] { { 4, 3 }, { 3, 9 } }, [1], [0]);
    Near(conditional.Covariance[0, 0], 6.75, 1e-12, 1e-12);
    Near(conditional.Means([10], [2])[0], 11.5, 1e-12, 1e-12);
    var singular = CdDifferentialPropagation.Condition(new double[,] { { 1, 2 }, { 2, 4 } }, [1], [0]);
    Near(singular.Covariance[0, 0], 0, 0, 1e-12);
    Near(singular.Means([2], [1])[0], 4, 1e-12, 1e-12);

    var propagated = CdDifferentialPropagation.Evaluate([10, 20], new double[,] { { 1, 2 }, { 2, 4 } },
        x => [2*x[0] + x[1], x[0] - x[1]]);
    Assert(propagated.Modes.Count == 1 && propagated.Status == "StableAcrossPerturbationSteps", "Rank-one mode failed.");
    Near(propagated.Covariance[0][0], 16, 1e-12, 1e-12);
    Near(propagated.Covariance[0][1], -4, 1e-12, 1e-12);
    var nonlinear = CdDifferentialPropagation.Evaluate([0], new double[,] { { 1 } }, x => [Math.Pow(x[0], 3)]);
    Assert(nonlinear.Status == "PerturbationSensitive", "Unstable finite differences were accepted.");
});
Check("Scaled simplex fits correlated bounded parameters and resumes its pending transition", () =>
{
    var parameters = new[] { new CalibrationParameter("shift", -1, -2, 2),
        new CalibrationParameter("duration", .0009, .0005, .0015) };
    var rows = new[] { new CalibrationObservation("cycle", "pressure", 0, 1, new Dictionary<string, double>()),
        new CalibrationObservation("cycle", "wall", 0, 1, new Dictionary<string, double>()) };
    var problem = new CalibrationProblem("solver valley", "physical-solver", parameters, rows, "synthetic", "");
    double Predict(double[] x, CalibrationObservation o)
    {
        double shift = x[0] - .5;
        double duration = (x[1] - .0011) * 1000;
        return o.Observable == "pressure" ? 100 * (shift + 8 * duration) : Math.Abs(duration);
    }
    var referenceSteps = new List<double>();
    var reference = CalibrationEngine.Run(problem, Predict, starts: 1, maximumEvaluations: 160,
        searchMethod: "simplex", progress: step => referenceSteps.Add(step.Objective), verifySensitivitySteps: true);
    Assert(reference.WeightedObjective < 1e-8, "Scaled simplex did not resolve the bounded valley.");
    Assert(reference.SensitivityStepChecks.Count == 2 && reference.SensitivityStepChecks.All(check => check.FineStep == check.CoarseStep / 2),
        "Expected a second sensitivity step for every free parameter.");
    var options = new JsonSerializerOptions { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    string? durable = null;
    using var cancellation = new CancellationTokenSource();
    try
    {
        _ = CalibrationEngine.Run(problem, Predict, starts: 1, maximumEvaluations: 160,
            searchMethod: "simplex", cancellation: cancellation.Token,
            checkpoint: state =>
            {
                if (state.Evaluations == 13)
                {
                    durable = JsonSerializer.Serialize(state, options);
                    cancellation.Cancel();
                }
            });
    }
    catch (OperationCanceledException) { }
    var resume = JsonSerializer.Deserialize<CalibrationSearchState>(durable!, options)!;
    Assert(resume.Pending is not null && resume.Simplex is not null, "Pending simplex state was not stored.");
    var repeated = new List<double>();
    var continued = CalibrationEngine.Run(problem, Predict, starts: 1, maximumEvaluations: 160, searchMethod: "simplex",
        continuation: resume, progress: step => repeated.Add(step.Objective));
    Assert(repeated.SequenceEqual(referenceSteps.Skip(13)), "Continuation repeated or skipped a committed simplex proposal.");
    Near(continued.WeightedObjective, reference.WeightedObjective, 0, 0);
});
Check("Likelihood profile counts competing minima and preserves inadmissible grid points", () =>
{
    var parameters = new[] { new CalibrationParameter("a", 0, -2, 2), new CalibrationParameter("b", 0, -2, 2) };
    var observations = new[] { new CalibrationObservation("cycle", "magnitude", 1, .15, new Dictionary<string, double>()),
        new CalibrationObservation("cycle", "sum", 0, 1, new Dictionary<string, double>()) };
    var problem = new CalibrationProblem("two modes", "physical-solver", parameters, observations, "synthetic", "");
    double Predict(double[] x, CalibrationObservation observation)
    {
        if (x[0] == 0) throw new CalibrationEvaluationException("OutsideDomain", "Synthetic exclusion.");
        return observation.Observable == "magnitude" ? Math.Abs(x[0]) : x[0] + x[1];
    }
    var profile = LikelihoodProfiles.Calculate(problem, Predict, "a", [-2, -1.1, -1, -.9, 0, .9, 1, 1.1, 2],
        startsPerPoint: 1, maximumEvaluationsPerPoint: 40);
    Assert(profile.CompetingModes.Select(mode => mode["a"]).SequenceEqual([-1.0, 1.0]),
        "Confidence-region samples were mistaken for distinct modes.");
    Assert(!profile.ProfileOpenAtLowerBound && !profile.ProfileOpenAtUpperBound, "Profile unexpectedly open at a grid edge.");
    var invalid = profile.Points.Single(point => point.FixedValue == 0);
    Assert(double.IsPositiveInfinity(invalid.Objective) && invalid.ObjectiveEvaluations == invalid.InvalidEvaluationsByState["OutsideDomain"],
        "Inadmissible profile point lost evaluation accounting.");
    Assert(JsonSerializer.Serialize(profile).Contains("\"Infinity\"", StringComparison.Ordinal),
        "Profile containing inadmissible points cannot be exported.");
});
Check("Mouth reflections recover complex Fourier components and reject out-of-band harmonics", () =>
{
    var config = MultiTwoStrokeConfiguration.Example(exterior: ExteriorBoundary.PressureReservoir);
    config = config with { Cylinder = config.Cylinder with
        { Numerics = config.Cylinder.Numerics with { RadiatingExhaust = true } } };
    const int rpm = 4000, order = 2;
    const double real = -.95, imaginary = .13, amplitude = 50;
    var samples = Enumerable.Range(0, 360).Select(angle =>
    {
        double phase = order * angle * Math.PI / 180;
        double incident = amplitude * Math.Cos(phase);
        double reflected = amplitude * (real * Math.Cos(phase) - imaginary * Math.Sin(phase));
        return new MultiTwoStrokeSample(angle, null, null, null, null, 0)
        {
            IncidentAcousticPressurePa = incident,
            ExhaustMouthPressurePa = config.Cylinder.Tail.PressurePa + incident + reflected
        };
    }).ToArray();
    var point = new MultiTwoStrokePoint(rpm, 0, 0, 0, 0, 0, 0, null, [], samples, null!, 0, 0, 0);
    var observation = new PhysicalObservation("reflection", rpm, "reflection_real", "1", 0, .001,
        Plane: "mouth", Reduction: "reflected-over-incident-exp-iwt", OperatorId: "pressure-wave-ratio-v1",
        Route: "multi-two-stroke", Component: "shared-exhaust", PositionM: 0, SensorResponse: new(1, 0, 0))
        { HarmonicOrder = order };
    AcousticMouthObservation.Validate(observation, "multi-two-stroke");
    Near(AcousticMouthObservation.Predict(observation, config, point), real, 1e-10, 1e-10);
    Near(AcousticMouthObservation.Predict(observation with { Observable = "reflection_imag" }, config, point),
        imaginary, 1e-10, 1e-10);
    const double distance = .04, attenuation = 2.8, beta = 2.3;
    var lossy = observation with { Plane = "uniform-reciprocal-lossy-stinger-probe", PositionM = distance,
        AcousticPropagation = new(attenuation, beta) };
    AcousticMouthObservation.Validate(lossy, "multi-two-stroke");
    // Independent normalized pressure and volume-velocity transfer matrix, NIST TN 1994 Appendix B.
    Complex mouthPressure = Complex.One + new Complex(real, imaginary);
    Complex mouthVelocity = Complex.One - new Complex(real, imaginary);
    var length = new Complex(attenuation, beta) * distance;
    Complex probePressure = Complex.Cosh(length) * mouthPressure + Complex.Sinh(length) * mouthVelocity;
    Complex probeVelocity = Complex.Sinh(length) * mouthPressure + Complex.Cosh(length) * mouthVelocity;
    Complex reference = (probePressure - probeVelocity) / (probePressure + probeVelocity);
    Near(AcousticMouthObservation.Predict(lossy, config, point), reference.Real, 1e-10, 1e-10);
    Near(AcousticMouthObservation.Predict(lossy with { Observable = "reflection_imag" }, config, point),
        reference.Imaginary, 1e-10, 1e-10);
    Assert(reference.Magnitude < new Complex(real, imaginary).Magnitude, "The lossy line amplified the reflected pressure ratio.");
    Reject(() => AcousticMouthObservation.Validate(lossy with { AcousticPropagation = new(-1, beta) }, "multi-two-stroke"));
    Reject(() => AcousticMouthObservation.Validate(lossy with { Plane = "tapered-stinger" }, "multi-two-stroke"));
    try { _ = AcousticMouthObservation.Predict(observation with { HarmonicOrder = 200 }, config, point); }
    catch (CalibrationEvaluationException ex) when (ex.State == "AcousticBandExceeded") { return; }
    throw new Exception("An out-of-band harmonic reached the acoustic objective.");
});
Check("Cd refinement gates global numerical inference independently of absolute agreement", () =>
{
    var accepted = new PhysicalRefinementCategoryResult("joint", "Evaluated", null, null, [])
        { CdDifferentials = [new("power", .067, .043, "AgreesWithBaseline")] };
    var unresolved = accepted with { CdDifferentials = [new("power", .036, .599, "NumericallyUnresolved")] };
    Assert(PhysicalRefinementResult.Assess([accepted], false) == "WithinNumericalBudget", "Stable Cd contrast was rejected.");
    Assert(PhysicalRefinementResult.Assess([unresolved], false) == "NumericallyUnresolved", "Absolute agreement hid unresolved Cd.");
    Assert(PhysicalRefinementResult.Assess([accepted], true) == "LimitedByNumericalSpread", "Absolute budget was disregarded.");
    var parameters = new[] { new CalibrationParameter("cd", .8, .2, 1) };
    var observations = new[] { new CalibrationObservation("cycle", "power", .8, .01, new Dictionary<string, double>()) };
    var problem = new CalibrationProblem("tested", "physical-solver", parameters, observations, "synthetic", "");
    var fit = CalibrationEngine.Run(problem, (x, _) => x[0], starts: 1, maximumEvaluations: 40);
    var physical = new PhysicalCalibrationResult("tested", "two-stroke", "", "", "", fit, [], "", 0, "", "synthetic");
    var audited = physical.WithNumericalAssessment("NumericallyUnresolved");
    Assert(audited.Optimization.JointCovariance is null && audited.Optimization.Parameters[0].StandardUncertainty95 is null &&
        audited.Optimization.Parameters[0].Status == ParameterStatus.Indeterminate &&
        audited.Optimization.Parameters[0].Value == fit.Parameters[0].Value, "An unresolved audit published fit precision.");
});
Check("Integrated reed and local duct cycle ledgers distinguish absent hardware from zero impulse", () =>
{
    var seat = new PhysicalObservation("seat", 5000, "reed_cycle_seat_impulse_ns", "N*s", 0, .001,
        Cylinder: 1, Plane: "component-cycle-ledger", Reduction: "complete-cycle-integral", OperatorId: "cycle-ledger-v1",
        Route: "multi-two-stroke", Component: "reed");
    PhysicalTraceObservations.Validate(seat, "multi-two-stroke");
    Reject(() => PhysicalTraceObservations.Validate(seat with { Cylinder = null }, "multi-two-stroke"));
    Reject(() => PhysicalTraceObservations.Validate(seat with { AngleDeg = 20 }, "multi-two-stroke"));
    var balance = new TwoStrokeBalance(0, default, 0, 0, 0, 0, 0, 0)
        { ReedSeatImpulseNs = .004, ReedImpactDissipationJ = .007, DuctWallHeatJ = 3 };
    Near(PhysicalTraceObservations.CycleLedger(seat.Observable, balance, true), .004, 0, 0);
    Near(PhysicalTraceObservations.CycleLedger("reed_cycle_stop_impulse_ns", balance, true), 0, 0, 0);
    Near(PhysicalTraceObservations.CycleLedger("reed_cycle_impact_loss_j", balance, true), .007, 0, 0);
    Near(PhysicalTraceObservations.CycleLedger("local_duct_cycle_heat_j", balance, false), 3, 0, 0);
    try { _ = PhysicalTraceObservations.CycleLedger(seat.Observable, balance, false); }
    catch (CalibrationEvaluationException ex) when (ex.State == "ObservableUnavailable") { return; }
    throw new Exception("The static reed returned a dynamic impact measurement.");
});
Check("Transfer branch operators preserve the selected face, signed flux and missing wall limits", () =>
{
    var samples = new TwoStrokeSample
    {
        TransferBranches = [new(101000, 114000, .03, .04, .02, .01, null),
            new(120000, 125000, .1, .09, .04, .03, 400)]
    };
    var pressure = new PhysicalObservation("tap", 5000, "transfer_branch_pressure_pa", "Pa", 0, 1, AngleDeg: 100,
        Plane: "transfer-duct-interface", Branch: "2", Face: "cylinder", OperatorId: "transfer-interface-v1",
        Route: "two-stroke", Component: "transfer", PositionM: 0, SensorResponse: new(1, 0, 0));
    PhysicalTraceObservations.Validate(pressure, "two-stroke");
    Near(PhysicalTraceObservations.Branch(pressure, samples), 125000, 0, 0);
    var flux = pressure with { Observable = "transfer_branch_fresh_flow_kg_s", Unit = "kg/s", Direction = "reverse" };
    Near(PhysicalTraceObservations.Branch(flux, samples), -.03, 0, 0);
    Assert(double.IsNaN(PhysicalTraceObservations.Branch(pressure with { Branch = "3" }, samples)),
        "A missing transfer branch must remain unavailable.");
    Assert(double.IsNaN(PhysicalTraceObservations.Branch(pressure with { Branch = "1", Observable = "transfer_branch_wall_mean_temperature_k" }, samples)),
        "A nonexistent wall state must remain unavailable.");
    Near(PhysicalTraceObservations.Species("cylinder_o2_mole_fraction", new(0,
        SpeciesThermodynamics.MolecularWeight(1), SpeciesThermodynamics.MolecularWeight(2) * 3, 0, 0)), .25, 0, 1e-15);
});
Check("Checkpoint refuses changed measurement uncertainty before resuming", () =>
{
    var source = Path.GetFullPath("examples/physical-2t-adapter-design.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, design.Campaign.ConfigurationFile));
    string campaignPath = Path.Combine(temporary, "checkpoint-campaign.json");
    string resultPath = Path.Combine(temporary, "checkpoint-result.json");
    var campaign = design.Campaign with { ConfigurationFile = config, ResumeFrom = null };
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(campaign, options));
    using (var cancelled = new CancellationTokenSource())
    {
        cancelled.Cancel();
        try { PhysicalCalibrationService.Run(campaignPath, resultPath, cancelled.Token); }
        catch (OperationCanceledException) { }
    }
    string checkpoint = resultPath + ".checkpoint.json";
    Assert(File.Exists(checkpoint), "Atomic checkpoint was not created before cancellation.");
    var changed = campaign with { ResumeFrom = Path.GetFileName(checkpoint),
        Observations = [campaign.Observations[0] with { StandardUncertainty = campaign.Observations[0].StandardUncertainty * 2 }] };
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(changed, options));
    try { PhysicalCalibrationService.Run(campaignPath, resultPath); }
    catch (InvalidDataException ex) when (ex.Message.Contains("observations/sigmas", StringComparison.Ordinal)) { return; }
    throw new Exception("Checkpoint resumed after its measurement uncertainty had changed.");
});
Check("Physical checkpoint atomically retries a temporarily locked replacement", () =>
{
    var source = Path.GetFullPath("examples/physical-4t-friction-campaign.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, campaign.ConfigurationFile));
    campaign = campaign with { ConfigurationFile = config, Starts = 1, MaximumEvaluations = 8, ResumeFrom = null };
    string campaignPath = Path.Combine(temporary, "locked-checkpoint-campaign.json");
    string resultPath = Path.Combine(temporary, "locked-checkpoint-result.json");
    string checkpointPath = resultPath + ".checkpoint.json";
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(campaign, options));
    File.WriteAllBytes(checkpointPath, []);
    using var lockedDestination = new FileStream(checkpointPath, FileMode.Open, FileAccess.Read, FileShare.Read);
    Task<PhysicalCalibrationResult> running = Task.Run(() => PhysicalCalibrationService.Run(campaignPath, resultPath));
    string directory = Path.GetDirectoryName(checkpointPath)!;
    string pattern = Path.GetFileName(checkpointPath) + ".*.tmp";
    DateTime deadline = DateTime.UtcNow.AddSeconds(15);
    while (!Directory.EnumerateFiles(directory, pattern).Any() && DateTime.UtcNow < deadline)
        Thread.Sleep(5);
    Assert(Directory.EnumerateFiles(directory, pattern).Any(), "Checkpoint writer did not stage an atomic replacement.");
    Thread.Sleep(75);
    lockedDestination.Dispose();
    var result = running.GetAwaiter().GetResult();
    Assert(result.Optimization.Evaluations > 0 && File.Exists(checkpointPath) && File.Exists(resultPath),
        "Checkpoint replacement did not complete after the temporary file lock was released.");
});
Check("Checkpoint continuation preserves sequence and solver counts, with exact replay still available", () =>
{
    var source = Path.GetFullPath("examples/physical-4t-friction-campaign.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, campaign.ConfigurationFile));
    campaign = campaign with { ConfigurationFile = config, Starts = 3, MaximumEvaluations = 16, ResumeFrom = null, ResumeMode = "approximate-restart" };
    string uninterruptedPath = Path.Combine(temporary, "exact-reference-campaign.json");
    string interruptedPath = Path.Combine(temporary, "exact-interrupted-campaign.json");
    string uninterruptedResult = Path.Combine(temporary, "exact-reference-result.json");
    string interruptedResult = Path.Combine(temporary, "exact-interrupted-result.json");
    File.WriteAllText(uninterruptedPath, JsonSerializer.Serialize(campaign, options));
    var proposals = new List<(int Index, double Objective)>();
    var reference = PhysicalCalibrationService.Run(uninterruptedPath, uninterruptedResult,
        progress: p => proposals.Add((p.Evaluations, p.Objective)));
    File.WriteAllText(interruptedPath, JsonSerializer.Serialize(campaign, options));
    using (var cancellation = new CancellationTokenSource())
    {
        try { PhysicalCalibrationService.Run(interruptedPath, interruptedResult, cancellation.Token, p => { if (p.Evaluations == 3) cancellation.Cancel(); }); }
        catch (OperationCanceledException) { }
    }
    string checkpoint = interruptedResult + ".checkpoint.json";
    Assert(File.Exists(checkpoint), "Interrupted execution did not checkpoint the optimizer state.");
    var remaining = new List<(int Index, double Objective)>();
    var continued = PhysicalCalibrationService.Run(interruptedPath, interruptedResult + ".continued",
        progress: p => remaining.Add((p.Evaluations, p.Objective)), continuationCheckpoint: checkpoint);
    Assert(remaining.SequenceEqual(proposals.Skip(3)), "Continuation evaluated a different proposal or replayed the committed prefix.");
    Assert(continued.SolverEvaluations == reference.SolverEvaluations, "Continuation changed solver work accounting.");
    CheckFit(continued.Optimization);
    File.WriteAllText(interruptedPath, JsonSerializer.Serialize(campaign with { ResumeFrom = Path.GetFileName(checkpoint), ResumeMode = "exact-replay" }, options));
    CheckFit(PhysicalCalibrationService.Run(interruptedPath, interruptedResult + ".replayed").Optimization);

    void CheckFit(CalibrationResult resumed)
    {
        Near(resumed.WeightedObjective, reference.Optimization.WeightedObjective, 0, 0);
        Assert(resumed.Evaluations == reference.Optimization.Evaluations &&
            resumed.Parameters.Select(p => p.Value).SequenceEqual(reference.Optimization.Parameters.Select(p => p.Value)),
            "Resumed run did not reproduce the uninterrupted evaluation count and parameter vector.");
    }
});
Check("Continuation checkpoint persists cursor, PRNG initializations, cache and reservations, and rejects tampered or rebudgeted resumes", () =>
{
    var source = Path.GetFullPath("examples/physical-4t-friction-campaign.json");
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, campaign.ConfigurationFile));
    campaign = campaign with { ConfigurationFile = config, Starts = 3, MaximumEvaluations = 16, ResumeFrom = null, ResumeMode = "approximate-restart" };
    string campaignPath = Path.Combine(temporary, "continuation-persistence-campaign.json");
    string resultPath = Path.Combine(temporary, "continuation-persistence-result.json");
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(campaign, options));
    using (var cancellation = new CancellationTokenSource())
    {
        try { PhysicalCalibrationService.Run(campaignPath, resultPath, cancellation.Token, p => { if (p.Evaluations == 3) cancellation.Cancel(); }); }
        catch (OperationCanceledException) { }
    }
    string checkpointPath = resultPath + ".checkpoint.json";
    Assert(File.Exists(checkpointPath), "Interrupted continuation run did not persist a checkpoint.");
    var checkpoint = JsonSerializer.Deserialize<PhysicalCheckpoint>(File.ReadAllText(checkpointPath), options)!;
    Assert(checkpoint.Version == 4 && checkpoint.ResumeSemantics == "optimizer-continuation-capable" &&
        checkpoint.ContinuationState is not null && !string.IsNullOrEmpty(checkpoint.ContinuationSha256),
        "Checkpoint does not carry an intact optimizer continuation payload.");
    var payload = checkpoint.ContinuationState!.Value;
    Assert(checkpoint.CompletedEvaluations == 3 && checkpoint.MaximumEvaluationsAtCheckpoint == 16 && checkpoint.Seed == campaign.Seed,
        "Checkpoint lost the completed evaluation count, objective budget or seed required by continuation.");
    var search = payload.GetProperty("search");
    Assert(search.GetProperty("evaluations").GetInt32() == 3 &&
        search.GetProperty("initializations").GetArrayLength() == 3 &&
        search.GetProperty("pending").ValueKind != JsonValueKind.Null &&
        search.GetProperty("reservation").GetInt32() >= 1 &&
        search.GetProperty("cursor").GetInt32() >= 0,
        "Checkpoint search state lost the cursor, reservation, pending proposal or PRNG-derived initializations.");
    Assert(payload.GetProperty("evaluations").GetArrayLength() == 3,
        "Checkpoint did not persist the evaluated-vector cache.");
    var resumed = new List<int>();
    var continued = PhysicalCalibrationService.Run(campaignPath, resultPath + ".continued",
        progress: p => resumed.Add(p.Evaluations), continuationCheckpoint: checkpointPath);
    Assert(resumed.Count > 0 && resumed[0] == checkpoint.CompletedEvaluations + 1 &&
        resumed.SequenceEqual(Enumerable.Range(resumed[0], resumed.Count)),
        "Continuation did not resume from the next proposal.");
    Assert(continued.Optimization.Evaluations == checkpoint.CompletedEvaluations + resumed.Count,
        "Continued run lost the persisted evaluation count.");

    var tampered = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(checkpointPath))!.AsObject();
    tampered["continuationState"]!["search"]!["cursor"] = 99;
    string tamperedPath = Path.Combine(temporary, "continuation-persistence-tampered.json");
    File.WriteAllText(tamperedPath, tampered.ToJsonString());
    bool rejectedTampered = false;
    try { PhysicalCalibrationService.Run(campaignPath, resultPath + ".tampered", continuationCheckpoint: tamperedPath); }
    catch (InvalidDataException ex) when (ex.Message.Contains("intact optimizer snapshot", StringComparison.Ordinal)) { rejectedTampered = true; }
    Assert(rejectedTampered, "A tampered continuation payload was accepted.");

    var rebudgeted = campaign with { ResumeFrom = Path.GetFileName(checkpointPath), ResumeMode = "continue", MaximumEvaluations = 15 };
    string rebudgetedPath = Path.Combine(temporary, "continuation-persistence-rebudgeted.json");
    File.WriteAllText(rebudgetedPath, JsonSerializer.Serialize(rebudgeted, options));
    try { PhysicalCalibrationService.Run(rebudgetedPath, resultPath + ".rebudgeted"); }
    catch (InvalidDataException ex) when (ex.Message.Contains("original objective budget", StringComparison.Ordinal)) { return; }
    throw new Exception("Continuation accepted a changed objective budget.");
});
Check("Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    var sourceDesignPath = Path.GetFullPath("examples/physical-2t-adapter-design.json");
    var sourceDesign = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(sourceDesignPath), options)!;

    PhysicalCalibrationResult Recover(bool portsV4)
    {
        var stageClock = System.Diagnostics.Stopwatch.StartNew();
        void Stage(string stage)
        {
            Console.WriteLine($"CALIBRATION { (portsV4 ? "ports-v4" : "0d") }: {stage} elapsed={stageClock.Elapsed}");
            Console.Out.Flush();
            stageClock.Restart();
        }
        void SearchProgress(string operation, CalibrationProgress progress)
        {
            Console.WriteLine($"CALIBRATION { (portsV4 ? "ports-v4" : "0d") }: {operation} evaluation={progress.Evaluations} objective={progress.Objective:G9} best={progress.BestObjective:G9} elapsed={stageClock.Elapsed}");
            Console.Out.Flush();
        }
        Stage("prepare configuration");
        string baseConfigPath = Path.GetFullPath(portsV4 ? "examples/2t-transfer-faces.json" : "examples/2t-125cc.json");
        string fitPath = Path.Combine(temporary, portsV4 ? "ports-v4-cd-fit.json" : "aggregate-0d-cd-fit.json");
        string face = portsV4 ? "crankcase" : "transfer";
        var cdObservations = new List<CdMapCalibrationObservation>();
        foreach (string direction in new[] { "forward", "reverse" })
        foreach (double aperture in new[] { .001, .003 }) foreach (double ratio in new[] { .05, 1.0 })
        {
            double cd = .52 + .1 * aperture / .003 + .05 * (1 - ratio) + (direction == "reverse" ? -.04 : 0);
            cdObservations.Add(new($"{face}-{direction}-{aperture:R}-{ratio:R}", aperture, ratio, direction, face, cd, .01));
        }
        const string sourceHash = "65D35B9D4C133770A7E7B685D2C30A19B009CC3E67685837E8BE0DDDF6AF92B2";
        var cdFit = CdMapCalibrator.Fit(new CdMapCalibrationRequest(cdObservations, sourceHash, "synthetic", MaximumEvaluations: 400,
            SolverOpeningTransform: [new(.001, 0), new(.003, 1)]));
        File.WriteAllText(fitPath, JsonSerializer.Serialize(cdFit, options));
        string configPath = Path.Combine(temporary, portsV4 ? "effective-ports-v4.json" : "effective-0d.json");
        string target = portsV4 ? "ports-v4-crankcase" : "aggregate-transfer-0d";
        var forward = CdMapCalibrationInstaller.Install(fitPath, baseConfigPath, configPath, target, face, "forward");
        Assert(forward.GridNodes == 4 && forward.ObservedCoverageFraction == 1 && forward.SourceSha256 == sourceHash,
            "Cd calibrator output was not installed with source coverage into the effective solver configuration.");
        _ = CdMapCalibrationInstaller.Install(fitPath, configPath, configPath, target, face, "reverse");
        TwoStrokeProject project = TwoStrokeFiles.Load(configPath);
        var fastMesh = project.Current with
        {
            IntakeDuct = project.Current.IntakeDuct with { Cells = 8 },
            Expansion = project.Current.Expansion with { Cells = 12 }
        };
        if (portsV4)
        {
            var paths = fastMesh.IndependentTransfers!.Paths.Select(p => p with { Geometry = p.Geometry with { Cells = 8 } }).ToArray();
            fastMesh = fastMesh with { IndependentTransfers = new TransferDuctSet(paths) };
        }
        TwoStrokeFiles.Save(configPath, project with { Current = fastMesh });
        string bindingPath;
        double initialCd;
        if (portsV4)
        {
            var transfer = fastMesh.IndependentTransfers ?? throw new Exception("Fixture has no independent transfer faces.");
            bindingPath = "independentTransfers.paths[0].crankcaseFace.portsV4DischargeMap.points[3].cd";
            initialCd = transfer.Paths[0].CrankcaseFace!.PortsV4DischargeMap!.Points[3].Cd;
        }
        else
        {
            bindingPath = "transfer.dischargeMap.points[3].cd";
            initialCd = fastMesh.Transfer.DischargeMap!.Points[3].Cd;
        }
        const string parameter = "effective_map_node_3";
        var observations = new[] { 5000 }.Select(rpm => sourceDesign.Campaign.Observations[0] with
        {
            Id = $"map-power-{rpm}", Rpm = rpm, ConditionId = $"steady-{rpm}-rpm", Observable = "indicated_power_w",
            Unit = "W", StandardUncertainty = 100, Plane = "solver-derived", OperatorId = null
        }).ToArray();
        var campaign = sourceDesign.Campaign with
        {
            Name = portsV4 ? "physical-ports-v4-map-fit" : "physical-0d-map-fit", ConfigurationFile = configPath,
            Parameters = [new CalibrationParameter(parameter, initialCd, .2, .9)],
            Bindings = [new PhysicalParameterBinding(parameter, "D", "1", bindingPath)],
            Observations = observations, Starts = 1, MaximumEvaluations = 3, MaximumParallelConditions = 1
        };
        var known = new Dictionary<string, double>(StringComparer.Ordinal) { [parameter] = .795 };
        var design = sourceDesign with { Campaign = campaign, KnownParameters = known, NoiseStandardDeviations = 0 };
        string designPath = Path.Combine(temporary, portsV4 ? "ports-v4-map-design.json" : "0d-map-design.json");
        File.WriteAllText(designPath, JsonSerializer.Serialize(design, options));
        string generatedCampaignPath = Path.Combine(temporary, portsV4 ? "ports-v4-map-campaign.json" : "0d-map-campaign.json");
        PhysicalSyntheticTruth truth;
        Stage("GenerateSynthetic start");
        try { truth = PhysicalCalibrationService.GenerateSynthetic(designPath, generatedCampaignPath); }
        catch (CalibrationEvaluationBatchException ex)
        {
            throw new Exception(string.Join(" | ", ex.Failures.Select(f => $"{f.State}: {f.Message}; run={f.Run?.Detail}")), ex);
        }
        Stage($"GenerateSynthetic complete runs={truth.SolverRuns.Count}");
        Assert(truth.SolverRuns.All(run => run.State == "Periodic"), "Map source campaign did not pass through a periodic solver state.");
        Stage("fit start");
        var fit = PhysicalCalibrationService.Run(generatedCampaignPath,
            Path.Combine(temporary, portsV4 ? "ports-v4-map-fit.json" : "0d-map-fit.json"),
            progress: progress => SearchProgress("fit", progress));
        Stage($"fit complete evaluations={fit.Optimization.Evaluations}");
        if (!portsV4)
        {
            const string mapPath = "transfer.dischargeMap";
            string mappedCampaignPath = Path.Combine(temporary, "0d-marginalized-cd-campaign.json");
            var generated = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(generatedCampaignPath), options)!;
            File.WriteAllText(mappedCampaignPath, JsonSerializer.Serialize(generated with { MarginalizedCdMaps = [mapPath] }, options));
            Stage("0d marginal run start");
            var marginal = PhysicalCalibrationService.Run(mappedCampaignPath,
                Path.Combine(temporary, "0d-cd-marginal-result.json"), progress: progress => SearchProgress("0d marginal", progress));
            Stage($"0d marginal run complete evaluations={marginal.Optimization.Evaluations}");
            var propagation = marginal.InputUncertaintyPropagation ?? throw new Exception("Cd input covariance was not propagated.");
            Assert(propagation.InputNames.Count == 3 && !propagation.InputNames.Contains(bindingPath),
                "The adjustable Cd node entered the input covariance or a fixed node was omitted.");
            double variance = observations[0].StandardUncertainty * observations[0].StandardUncertainty +
                propagation.PredictedObservableCovariance[0][0];
            double residual = marginal.Optimization.Residuals.Single().Residual;
            Near(marginal.Optimization.WeightedObjective, residual * residual / variance + Math.Log(variance), 1e-9, 1e-9);
            Assert(variance > 10000 && Math.Abs(marginal.CalibratedMapNodes.Single().Cd - .795) < .001,
                "The installed fixed-node covariance must reach the observable while recovering the free node in this campaign.");
        }
        if (portsV4)
        {
            const string mapPath = "independentTransfers.paths[0].crankcaseFace.portsV4DischargeMap";
            string mappedCampaignPath = Path.Combine(temporary, "ports-v4-marginalized-cd-campaign.json");
            var generated = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(generatedCampaignPath), options)!;
            File.WriteAllText(mappedCampaignPath, JsonSerializer.Serialize(generated with { MarginalizedCdMaps = [mapPath] }, options));
            Stage("ports-v4 marginal run start");
            var marginal = PhysicalCalibrationService.Run(mappedCampaignPath,
                Path.Combine(temporary, "ports-v4-cd-marginal-result.json"), progress: progress => SearchProgress("ports-v4 marginal", progress));
            Stage($"ports-v4 marginal run complete evaluations={marginal.Optimization.Evaluations}");
            var propagation = marginal.InputUncertaintyPropagation ?? throw new Exception("ports-v4 Cd input covariance was not propagated.");
            Assert(propagation.InputNames.Count == 3 && !propagation.InputNames.Contains(bindingPath),
                "The adjustable ports-v4 Cd node entered the input covariance or a fixed node was omitted.");
            Assert(propagation.InputRank >= 1, "The ports-v4 fixed-node covariance did not resolve any PSD propagation mode.");
            double variance = observations[0].StandardUncertainty * observations[0].StandardUncertainty +
                propagation.PredictedObservableCovariance[0][0];
            double residual = marginal.Optimization.Residuals.Single().Residual;
            Near(marginal.Optimization.WeightedObjective, residual * residual / variance + Math.Log(variance), 1e-9, 1e-9);
            Assert(variance > 10000 && Math.Abs(marginal.CalibratedMapNodes.Single().Cd - .795) < .001,
                "The installed ports-v4 fixed-node covariance must reach the observable while recovering the free node in this campaign.");
            Assert(marginal.FinalRuns.All(run => run.State == "Periodic"),
                "The marginalized ports-v4 run did not retain a periodic solver state.");
            Assert(marginal.CalibratedMapNodes.Single().Direction == "forward" &&
                marginal.CalibratedMapNodes.Single().SourceSha256 == sourceHash &&
                marginal.CalibratedMapNodes.Single().CompatibleModel == DischargeMap.EquivalentCapacityModel,
                "The marginalized ports-v4 fit lost map direction or provenance.");
        }
        Assert(fit.Optimization.WeightedObjective < 1e-8,
            $"Physical solver did not recover the known Cd node (J={fit.Optimization.WeightedObjective:R}, Cd={fit.Optimization.Parameters.Single().Value:R}).");
        Assert(fit.CalibratedMapNodes.Count == 1 && fit.CalibratedMapNodes[0].PointIndex == 3,
            "Calibrated configuration did not persist the optimized map-node identity.");
        Near(fit.CalibratedMapNodes[0].Cd, .795, 1e-5, 1e-7);
        Assert(fit.CalibratedMapNodes[0].Direction == "forward" && fit.CalibratedMapNodes[0].SourceSha256 == sourceHash,
            "Map direction or provenance was lost during physical calibration.");
        Assert(fit.CalibratedMapNodes[0].StandardUncertainty95 is > 0 &&
            fit.CalibratedMapNodes[0].CompatibleModel == (portsV4 ? DischargeMap.EquivalentCapacityModel : "two-stroke-0d-isentropic-nozzle"),
            "Physical map node uncertainty or active solver contract was lost after optimization.");
        Assert(File.Exists(fit.CalibratedConfigurationPath) && File.Exists(Path.Combine(temporary,
            Path.GetFileName(portsV4 ? "ports-v4-map-fit.json" : "0d-map-fit.json") + ".checkpoint.json")),
            "Physical map campaign did not persist its configuration and checkpoint.");
        return fit;
    }

    var zeroD = Recover(false);
    var ports = Recover(true);
    Assert(zeroD.FinalRuns.All(r => r.State == "Periodic"), "The 0D map run did not retain a periodic solver result.");
    Assert(ports.ConfigurationRevision.Contains("ports-v4", StringComparison.Ordinal),
        "The mapped ports-v4 solver revision was not retained.");
});
Check("Directional Cd maps preserve face/direction, uncertainty, coverage and closed area", () =>
{
    var nodes = new List<CdMapNode>();
    foreach (string direction in new[] { "forward", "reverse" })
    foreach (string face in new[] { "upstream", "downstream" })
    foreach (double aperture in new[] { .001, .003 })
    foreach (double ratio in new[] { .6, .9 })
        nodes.Add(new(aperture, ratio, direction, face,
            (direction == "forward" ? .6 : .4) + (face == "upstream" ? 0 : .1) + aperture * 10 + (1 - ratio) * .1, .01));
    var map = new DirectionalCdMap(nodes);
    var forward = map.Evaluate(.002, .75, "forward", "upstream");
    var reverse = map.Evaluate(.002, .75, "reverse", "upstream");
    Assert(forward.Cd > reverse.Cd && forward.StandardUncertainty > 0 && forward.Covered, "Map lost directional convention or node uncertainty.");
    Near(map.Evaluate(0, .75, "forward", "upstream").Cd, 0);
    Assert(map.CoverageFraction("upstream", "forward") == 1, "Observed-node coverage is wrong.");
    try { map.Evaluate(.004, .75, "forward", "upstream"); } catch (ObservationDomainException) { goto outsideRejected; }
    throw new Exception("Cd map extrapolated outside coverage.");
outsideRejected:
    var hole = new DirectionalCdMap(nodes.Select((n, i) => i == 0 ? n with { Observed = false } : n).ToArray());
    try { hole.Evaluate(.002, .6, "forward", "upstream"); } catch (ObservationDomainException) { return; }
    throw new Exception("Cd interpolation crossed an unobserved node.");
});
Check("Instrument transfer response deconvolves amplitude and phase", () =>
{
    var response = new InstrumentResponse(2, .001, .0002, .03);
    Complex source = new(10, -4);
    Complex measured = response.Apply(100, source);
    Complex recovered = response.Deconvolve(100, measured);
    Near(recovered.Real, source.Real, 1e-12, 1e-12); Near(recovered.Imaginary, source.Imaginary, 1e-12, 1e-12);
});
Check("Geometry covariance agrees between linearization and seeded Monte Carlo", () =>
{
    double[,] covariance = { { 1e-8, 2e-9 }, { 2e-9, 4e-8 } };
    var inputs = new[] { new GeometryMeasurement("bore", .08, "m"), new GeometryMeasurement("stroke", .07, "m") };
    double[] Area(double[] x) => [Math.PI * x[0] * x[1] / 4, Math.PI * x[0] * x[0] / 4];
    var linear = GeometryUncertaintyPropagation.Linearize(inputs, covariance, Area, ["swept", "bore"]);
    var sampled = GeometryUncertaintyPropagation.MonteCarlo(inputs, covariance, Area, ["swept", "bore"], 12000, 16016);
    Assert(linear.Covariance[0][1] > 0, "Shared geometry covariance did not propagate.");
    Near(sampled.Means[0], linear.Means[0], 2e-4, 1e-6);
    Near(sampled.Covariance[0][0], linear.Covariance[0][0], .04, 1e-10);
    var sharedSensors = GeometryUncertaintyPropagation.Linearize(inputs, covariance, x => [x[0] + x[1], x[0] - x[1]], ["sum", "difference"]);
    Assert(Math.Abs(sharedSensors.Covariance[0][1]) > 0, "Shared sensor/geometry covariance was dropped.");
});
Check("Measured geometry is propagated through the physical solver into joint campaign covariance", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    string source = Path.GetFullPath("examples/physical-4t-friction-design.json");
    var design = JsonSerializer.Deserialize<PhysicalSyntheticDesign>(File.ReadAllText(source), options)!;
    string configuration = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, design.Campaign.ConfigurationFile));
    var project = FourStrokeFiles.Load(configuration);
    double bore = project.Current.Geometry.BoreM;
    var campaign = design.Campaign with
    {
        ConfigurationFile = configuration,
        Starts = 1,
        MaximumEvaluations = 3,
        MeasuredInputs = [new PhysicalMeasuredInput("measured_bore", "m", "geometry.boreM", bore)],
        MeasuredInputCovariance = [[Math.Pow(bore * 1e-3, 2)]]
    };
    string designPath = Path.Combine(temporary, "geometry-physical-design.json");
    string campaignPath = Path.Combine(temporary, "geometry-physical-campaign.json");
    string truthPath = Path.Combine(temporary, "geometry-physical-truth.json");
    File.WriteAllText(designPath, JsonSerializer.Serialize(design with { Campaign = campaign }, options));
    _ = PhysicalCalibrationService.GenerateSynthetic(designPath, campaignPath, truthPath);
    var result = PhysicalCalibrationService.Run(campaignPath, Path.Combine(temporary, "geometry-physical-fit.json"));
    var propagated = result.InputUncertaintyPropagation ?? throw new Exception("Physical fit did not persist measured-geometry propagation.");
    Assert(propagated.InputNames.SequenceEqual(["measured_bore"]) && propagated.ObservationIds.SequenceEqual(["brake-3000"]) &&
        propagated.InputRank == 1 && propagated.Sensitivity.Count == 1 && propagated.PredictedObservableCovariance[0][0] > 0,
        "Geometry uncertainty did not reach the solver observable with traceable rank and covariance.");
    var block = result.Optimization.CovarianceDiagnostics.Single(d => d.Name == "physical-observation-plus-measured-inputs");
    Assert(block.ResolvedRank == 1 && Math.Abs(block.ResolvedEigenvalues[0] -
        (1 + propagated.PredictedObservableCovariance[0][0] / Math.Pow(block.StandardizationScales[0], 2))) < 1e-7,
        "Instrument and propagated geometry covariance were not combined once in the physical objective.");

    var doubleBound = campaign with { Parameters = [campaign.Parameters[0] with { Initial = bore, Lower = bore * .99, Upper = bore * 1.01 }],
        Bindings = [new PhysicalParameterBinding(campaign.Parameters[0].Name, "G", "m", "geometry.boreM")] };
    File.WriteAllText(designPath, JsonSerializer.Serialize(design with { Campaign = doubleBound }, options));
    try { PhysicalCalibrationService.GenerateSynthetic(designPath, campaignPath, truthPath); }
    catch (InvalidDataException ex) when (ex.Message.Contains("measured geometry", StringComparison.OrdinalIgnoreCase)) { return; }
    throw new Exception("A measured geometry input was simultaneously treated as an adjustable parameter.");
});
Check("Lumped thermal bank closes energy and exposes stationary rank deficiency", () =>
{
    var truth = new ThermalParameters(30, 18, 280);
    double steady = LumpedThermalOperator.SteadyWallTemperature(500, 300, truth);
    var other = new ThermalParameters(60, 36, 999);
    Near(LumpedThermalOperator.SteadyWallTemperature(500, 300, truth), LumpedThermalOperator.SteadyWallTemperature(500, 300, other));
    var heating = LumpedThermalOperator.Predict(300, truth, [new(8, 500, 300)]);
    var cooled = LumpedThermalOperator.Predict(heating.WallTemperaturesK[^1], truth, [new(8, 300, 300)]);
    Assert(heating.WallTemperaturesK[0] > 300 && heating.WallTemperaturesK[0] < steady &&
        cooled.WallTemperaturesK[0] < heating.WallTemperaturesK[0], "Transient thermal response has the wrong direction.");
    Assert(Math.Abs(heating.EnergyResidualJ) < 1e-10 && Math.Abs(cooled.EnergyResidualJ) < 1e-10, "Thermal energy balance did not close.");
    Assert(Math.Abs(heating.GasHeatJ[0] - cooled.GasHeatJ[0]) > 1, "Heating and cooling branches lost their signed heat distinction.");
});
Check("Acoustic single-pole operator obeys reflection identity, passivity and certified band", () =>
{
    var z = SinglePoleAcousticOperator.Evaluate(1.2, 343, .01, .25, .6465, .2733);
    Complex expected = (z.LoadImpedance - z.ReferenceImpedance) / (z.LoadImpedance + z.ReferenceImpedance);
    Near((z.ReflectionCoefficient - expected).Magnitude, 0, 0, 1e-14);
    Assert(z.Passive && z.ReflectionCoefficient.Magnitude <= 1 + 1e-12, "Acoustic load violates passivity.");
    try { SinglePoleAcousticOperator.Evaluate(1.2, 343, .01, .25001, .6465, .2733); } catch (ObservationDomainException) { return; }
    throw new Exception("Acoustic operator exceeded the certified ka guard.");
});
Check("Likelihood profiles reoptimize nuisance parameters and expose open intervals", () =>
{
    var parameters = new[] { new CalibrationParameter("gain", 1, 0, 3), new CalibrationParameter("offset", 0, -3, 3) };
    var obs = Enumerable.Range(0, 5).Select(i => new CalibrationObservation($"x{i}", "y", 2 * (.5 * i) + .2, .05,
        new Dictionary<string, double> { ["gain"] = .5 * i, ["offset"] = 1 })).ToArray();
    var problem = new CalibrationProblem("profile", "linear-feature", parameters, obs, "synthetic", "");
    double Predict(double[] x, CalibrationObservation o) => x[0] * o.Features["gain"] + x[1];
    var fit = CalibrationEngine.Run(problem, Predict, seed: 2, starts: 3, maximumEvaluations: 500);
    var profile = LikelihoodProfiles.Calculate(problem, Predict, "gain", [0, 1, 2, 2.5, 3], 3, 2, 300);
    Near(profile.BestValue, fit.Parameters[0].Value, .02, .02);
    Assert(profile.Points.Any(p => p.DeltaObjective > 3.84) && !profile.ProfileOpenAtLowerBound && !profile.ProfileOpenAtUpperBound,
        "Profile did not resolve a bounded interval around the optimum.");
    Assert(profile.Points.All(p => Math.Abs(p.ReoptimizedParameters["offset"] - (2.2 - p.FixedValue)) < .05), "Nuisance offset was not reoptimized at the profile points.");
});
Check("Parameter-dependent covariance contributes Gaussian log determinant", () =>
{
    var parameter = new CalibrationParameter("gain", 1, .6, 3);
    var obs = new[] { new CalibrationObservation("one", "y", 1.25, 1, new Dictionary<string, double> { ["gain"] = 1 }) };
    var problem = new CalibrationProblem("dynamic-covariance", "linear-feature", [parameter], obs, "synthetic", "");
    double Predict(double[] x, CalibrationObservation o) => x[0];
    var fixedCovariance = CalibrationEngine.Run(problem, Predict, seed: 1, starts: 1, maximumEvaluations: 200);
    var model = new CalibrationCovarianceModel("state-dependent", [new("one", "y")], new double[][] { [1] },
        new Dictionary<string, IReadOnlyList<IReadOnlyList<double>>> { ["gain"] = new double[][] { [.5] } },
        new Dictionary<string, double> { ["gain"] = 1 });
    var dynamic = CalibrationEngine.Run(problem with { CovarianceModels = [model] }, Predict,
        seed: 1, starts: 1, maximumEvaluations: 250, verifySensitivitySteps: true);
    Assert(dynamic.Parameters[0].Value < fixedCovariance.Parameters[0].Value - .05,
        "State-dependent covariance was omitted from the Gaussian objective.");
    double estimate = dynamic.Parameters[0].Value, variance = 1 + .5 * (estimate - 1);
    Near(dynamic.WeightedObjective, (estimate - 1.25) * (estimate - 1.25) / variance + Math.Log(variance), 1e-6, 1e-6);
    Near(dynamic.CovarianceLogDeterminant, Math.Log(variance), 1e-7, 1e-7);
    Near(dynamic.Residuals[0].WhitenedResidual, (estimate - 1.25) / Math.Sqrt(variance), 1e-7, 1e-7);
    Near(dynamic.JointCovariance![0][0], 1 / (1 / variance + .5 * Math.Pow(.5 / variance, 2)), 1e-8, 1e-8);
    Near(dynamic.SensitivityStepChecks.Single().CovarianceRelativeDisagreement!.Value, 0, 0, 1e-8);
    Assert(dynamic.JointCovariance is not null && fixedCovariance.JointCovariance is not null &&
        dynamic.JointCovariance[0][0] < fixedCovariance.JointCovariance[0][0] &&
        dynamic.UncertaintyMethod.Contains("covariance derivatives", StringComparison.Ordinal),
        "Parameter-dependent covariance derivatives were not included in the reported Fisher information.");
});
Check("Archived Eindhoven auxiliary bank reproduces independent acoustic estimate", () =>
{
    string csv = Path.GetFullPath("examples/acoustic-eindhoven-digitized.csv");
    var lines = File.ReadAllLines(csv); var head = lines[0].Split(',');
    int ix(string n) => Array.IndexOf(head, n);
    double number(string[] c, string n) => double.Parse(c[ix(n)], CultureInfo.InvariantCulture);
    var rows = lines.Skip(1).Select((line, i) => (Cells: line.Split(','), Index: i)).Select(x =>
        new AcousticCalibrationObservation($"point:{x.Index:D4}", number(x.Cells, "ka"), number(x.Cells, "modulo_R"),
            number(x.Cells, "delta_sobre_a"), Math.Sqrt(Math.Pow(number(x.Cells, "ka") < .1 ? .001 : .003, 2) + Math.Pow(number(x.Cells, "sigma_digit_modulo"), 2)),
            Math.Sqrt(.02 * .02 + Math.Pow(number(x.Cells, "sigma_digit_delta_a"), 2))))
        .Where(x => x.Ka is >= .03 and <= .25).ToArray();
    string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(csv)));
    var fit = SinglePoleAcousticCalibrator.Fit(rows, hash, maximumKa: .25, commonCorrelation: .5);
    Near(fit.Fit.Parameters.Single(p => p.Name == "beta").Value, .2732782992332958, 5e-6, 1e-6);
    Near(fit.Fit.Parameters.Single(p => p.Name == "delta").Value, .6464590529119372, 5e-6, 1e-6);
    Near(fit.Fit.WeightedObjective, 49.186067413913676, 2e-6, 1e-6);
    Assert(fit.DataClass == "experimental-digitized" && fit.SourceSha256 == hash, "Auxiliary data provenance was lost.");
});
Check("Cd map calibrator recovers a directional 2x2 experimental grid and node uncertainty", () =>
{
    double Truth(double a, double r, string d, string f) => .5 + .1 * a / .003 + .05 * (1 - r) + (d == "reverse" ? -.08 : 0) + (f == "out" ? .04 : 0);
    var data = new List<CdMapCalibrationObservation>();
    foreach (string d in new[] { "forward", "reverse" }) foreach (string f in new[] { "in", "out" })
    foreach (double a in new[] { .001, .003 }) foreach (double r in new[] { .6, .9 })
        data.Add(new($"{d}-{f}-{a}-{r}", a, r, d, f, Truth(a, r, d, f), .005));
    const string hash = "C1C9F2E328927B9BBBE7C3D6B733CBB9FEEB0CC9E4FCB50A597711A0EC6AE84D";
    var request = new CdMapCalibrationRequest(data, hash, "synthetic", MaximumEvaluations: 3000,
        SolverOpeningTransform: [new(.001, .2), new(.003, 1)]);
    var result = CdMapCalibrator.Fit(request);
    Near(result.Map.Evaluate(.002, .75, "forward", "in").Cd,
        Math.Pow(Truth(.001, .6, "forward", "in") * Truth(.003, .6, "forward", "in") * Truth(.001, .9, "forward", "in") * Truth(.003, .9, "forward", "in"), .25), 1e-8, 1e-8);
    Assert(result.Map.Nodes.All(n => n.StandardUncertainty > 0) && result.CoverageByFaceDirection.Values.All(v => v == 1), "Node uncertainty or measured directional coverage is absent.");
    Assert(result.DataClass == "synthetic" && result.SourceSha256 == hash, "Map source classification was lost.");
    var solverMap = result.Map.ToSolverMap(result, "in", "forward", "port_open_area", DischargeMap.NozzlePressureConvention,
        DischargeMap.EquivalentCapacityModel, "stage16-cd-calibration");
    Assert(solverMap.SupportsPortContract("port_open_area") && solverMap.Metadata.ObservedCoverageFraction == 1 &&
        solverMap.Metadata.NodeDiagnosticsJson?.Contains("covariance", StringComparison.Ordinal) == true && solverMap.Metadata.DataSha256 == hash,
        "Solver-native map lost observed coverage, node covariance, or source hash.");
    var roundTrip = JsonSerializer.Deserialize<DischargeMap>(JsonSerializer.Serialize(solverMap))!;
    Assert(roundTrip.Metadata.NodeDiagnosticsJson == solverMap.Metadata.NodeDiagnosticsJson && roundTrip.Points.SequenceEqual(solverMap.Points),
        "Solver-native map persistence discarded uncertainty/correlation metadata or node order.");
});
Check("Lumped thermal calibrator recovers conductances and heat capacity from heating/cooling", () =>
{
    var truth = new ThermalParameters(30, 18, 280); var steps = new List<ThermalStep>();
    for (int i = 0; i < 8; i++) steps.Add(new(2, 500, 300));
    for (int i = 0; i < 8; i++) steps.Add(new(2, 300, 300));
    var generated = LumpedThermalOperator.Predict(300, truth, steps);
    var measured = steps.Select((s, i) => s with { MeasuredHeatJ = generated.GasHeatJ[i] }).ToArray();
    var request = new ThermalCalibrationRequest("thermal-step-bank", 300, measured, .05, .1,
        new(24, 24, 350), new(5, 5, 50), new(100, 100, 1000), 16016, 4, 5000,
        MeasuredWallTemperaturesK: generated.WallTemperaturesK);
    var result = LumpedThermalCalibrator.Fit(request);
    Near(result.Fit.Parameters.Single(p => p.Name == "gasConductanceWPerK").Value, 30, .001, .002);
    Near(result.Fit.Parameters.Single(p => p.Name == "ambientConductanceWPerK").Value, 18, .001, .002);
    Near(result.Fit.Parameters.Single(p => p.Name == "wallCapacityJPerK").Value, 280, .001, .005);
    Assert(Math.Abs(result.AtFit.EnergyResidualJ) < 1e-9, "Thermal fitted state does not conserve energy.");
});
Check("Refinement budget keeps numerical error separate from measurement uncertainty", () =>
{
    var runs = new[] { new RefinementRun("coarse", "24", ".2", "1e-4", new Dictionary<string, double> { ["pressure"] = 101000 }),
        new RefinementRun("fine", "48", ".1", "1e-6", new Dictionary<string, double> { ["pressure"] = 100990 }) };
    var result = RefinementCampaigns.Compare(runs, new Dictionary<string, double> { ["pressure"] = 100 });
    Assert(result.Observables.Single().MaximumPairwiseNumericalDifference == 10 && result.Observables.Single().ExperimentalStandardUncertainty == 100,
        "Numerical and measurement uncertainties were conflated.");
    Near(result.Observables.Single().NumericalToExperimentalRatio, .1);
});
Check("Reed modal bank reports structural frequency, damping and contact guard", () =>
{
    const double mass = .0000944, stiffness = 1250, zeta = .04;
    var response = ReedModalOperator.Harmonic(mass, stiffness, zeta, 579.15, 1e-3, 1, .01);
    Near(response.NaturalFrequencyHz, Math.Sqrt(stiffness / mass) / (2 * Math.PI), 1e-12, 1e-12);
    Assert(response.DampedFrequencyHz < response.NaturalFrequencyHz && response.DissipatedEnergyJ > 0 && response.ContactFree,
        "Modal response lost damping or its contact-free state.");
    try { ReedModalOperator.Harmonic(mass, stiffness, zeta, 579.15, .2, 1, .001); } catch (ObservationDomainException) { return; }
    throw new Exception("Linear modal operator continued through seat contact.");
});

Check("INT-04 solver-derived friction and combustion operators accept the solver contract and reject wrong channels", () =>
{
    var registry = Dino2ExperimentalObservationOperators.CreateSolverDerivedRegistry();
    Assert(Dino2ExperimentalObservationOperators.SolverDerivedOperatorFor("friction_work_j") == Dino2ExperimentalObservationOperators.FrictionWork &&
        Dino2ExperimentalObservationOperators.SolverDerivedOperatorFor("heat_released_j") == Dino2ExperimentalObservationOperators.CombustionHeatRelease &&
        Dino2ExperimentalObservationOperators.SolverDerivedOperatorFor("cylinder_pressure_pa") is null,
        "Solver-derived operator mapping does not match the registered channels.");
    var friction = registry.Resolve(new(Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        "four-stroke", "engine", "solver-derived", 0, 0, "J"));
    Assert(friction.OutputUnit == "J" && friction.RequiresPhase == false, "Friction operator lost its cycle-scalar contract.");
    var release = registry.Resolve(new(Dino2ExperimentalObservationOperators.CombustionHeatRelease + ":heat_released_j",
        "multi-four-stroke", "cylinder", "solver-derived", 0, 0, "J"));
    Assert(release.Route == "multi-four-stroke", "Combustion operator lost its network route.");
    Reject(() => registry.Resolve(new(Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        "two-stroke", "engine", "solver-derived", 0, 0, "J")));
    Reject(() => registry.Resolve(new(Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        "four-stroke", "engine", "solver-derived", 0, 0, "Pa")));
    Reject(() => registry.Resolve(new(Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        "four-stroke", "cylinder", "solver-derived", 0, 0, "J")));
    Reject(() => registry.Resolve(new(Dino2ExperimentalObservationOperators.CombustionHeatRelease + ":heat_released_j",
        "two-stroke", "cylinder", "solver-derived", 0, 0, "J")));
    Reject(() => registry.Resolve(new("friction-work-v1:heat_released_j", "four-stroke", "engine", "solver-derived", 0, 0, "J")));
    Reject(() => registry.Resolve(new(Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        "four-stroke", "engine", "solver-derived", -1, 0, "J")));
});

Check("INT-04 campaign validation binds solver-derived operators to route, component and observable", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    string source = Path.GetFullPath("examples/physical-4t-friction-campaign.json");
    var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, campaign.ConfigurationFile));
    string campaignPath = Path.Combine(temporary, "int-04-friction-operator.json");
    string resultPath = Path.Combine(temporary, "int-04-friction-operator-result.json");
    PhysicalObservation friction = campaign.Observations[0] with
    {
        Id = "friction-bound", Observable = "friction_work_j", Unit = "J", Measured = 500, StandardUncertainty = 50,
        OperatorId = Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        Route = "four-stroke", Component = "engine", PositionM = 0
    };
    void RejectCampaign(PhysicalObservation observation, string fragment)
    {
        string path = Path.Combine(temporary, "int-04-reject-" + observation.Id + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(campaign with { ConfigurationFile = config, Observations = [observation] }, options));
        try { PhysicalCalibrationService.Run(path, resultPath + observation.Id); }
        catch (InvalidDataException ex) when (ex.Message.Contains(fragment, StringComparison.Ordinal)) { return; }
        throw new Exception($"Campaign accepted an invalid solver-derived binding for {observation.Id}.");
    }
    RejectCampaign(friction with { Id = "wrong-family", OperatorId = Dino2ExperimentalObservationOperators.FrictionWork + ":friction_work_j",
        Observable = "brake_power_w", Unit = "W" }, "has no solver-derived observation operator");
    RejectCampaign(friction with { Id = "wrong-route", Route = "two-stroke" }, "declares route two-stroke");
    RejectCampaign(friction with { Id = "wrong-route-permutation", Route = "multi-four-stroke" }, "declares route multi-four-stroke");
    RejectCampaign(friction with { Id = "phased-scalar", AngleDeg = 100 }, "do not accept a crank phase");
    RejectCampaign(friction with { Id = "wrong-unit", Unit = "Pa" }, "requires units J, not Pa");
    RejectCampaign(friction with { Id = "missing-position", PositionM = null }, "requires its registered route");
    var accepted = campaign with { ConfigurationFile = config, Observations = [friction], Starts = 1, MaximumEvaluations = 2 };
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(accepted, options));
    var result = PhysicalCalibrationService.Run(campaignPath, resultPath);
    Assert(result.Classification == "synthetic-solver-verification-only" && result.SolverEvaluations >= 1,
        "The bound friction operator did not reach the 4T solver prediction path.");
    PhysicalObservation release = friction with
    {
        Id = "release-bound", Observable = "heat_released_j", Measured = 900,
        OperatorId = Dino2ExperimentalObservationOperators.CombustionHeatRelease + ":heat_released_j",
        Component = "cylinder"
    };
    var acceptedRelease = campaign with { ConfigurationFile = config, Observations = [release], Starts = 1, MaximumEvaluations = 2 };
    string releasePath = Path.Combine(temporary, "int-04-release-operator.json");
    File.WriteAllText(releasePath, JsonSerializer.Serialize(acceptedRelease, options));
    var releaseResult = PhysicalCalibrationService.Run(releasePath, resultPath + "release");
    Assert(releaseResult.Classification == "synthetic-solver-verification-only" && releaseResult.SolverEvaluations >= 1,
        "The bound combustion heat release operator did not reach the 4T solver prediction path.");
});

Check("INT-04 combustion heat release reaches the multi-4T solver per cylinder and rejects foreign routes and phase", () =>
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
    string source = Path.GetFullPath("examples/physical-multi-4t-adapter-campaign.json");
    var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(source), options)!;
    string config = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, campaign.ConfigurationFile));
    PhysicalObservation release = campaign.Observations[0] with
    {
        Id = "multi-release", Observable = "heat_released_j", Unit = "J", Measured = 900, StandardUncertainty = 50,
        AngleDeg = null, Cylinder = 1,
        OperatorId = Dino2ExperimentalObservationOperators.CombustionHeatRelease + ":heat_released_j",
        Route = "multi-four-stroke", Component = "cylinder", PositionM = 0
    };
    void RejectCampaign(PhysicalObservation observation, string fragment)
    {
        string path = Path.Combine(temporary, "int-04-multi-reject-" + observation.Id + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(campaign with { ConfigurationFile = config, Observations = [observation] }, options));
        try { PhysicalCalibrationService.Run(path, path + ".result"); }
        catch (InvalidDataException ex) when (ex.Message.Contains(fragment, StringComparison.Ordinal)) { return; }
        throw new Exception($"Campaign accepted an invalid solver-derived binding for {observation.Id}.");
    }
    RejectCampaign(release with { Id = "foreign-route", Route = "four-stroke" }, "declares route four-stroke");
    RejectCampaign(release with { Id = "phased-scalar", AngleDeg = 100 }, "do not accept a crank phase");
    RejectCampaign(release with { Id = "missing-cylinder", Cylinder = null }, "requires an explicit cylinder selection");
    var accepted = campaign with { ConfigurationFile = config, Observations = [release], Starts = 1, MaximumEvaluations = 2 };
    string campaignPath = Path.Combine(temporary, "int-04-multi-release.json");
    File.WriteAllText(campaignPath, JsonSerializer.Serialize(accepted, options));
    var result = PhysicalCalibrationService.Run(campaignPath, campaignPath + ".result");
    Assert(result.Classification == "synthetic-solver-verification-only" && result.SolverEvaluations >= 1,
        "The bound combustion heat release operator did not reach the multi-4T per-cylinder prediction path.");
});

DesignToolsChecks.Register(Check);
Stage13Checks.Register(Check);
WizardChecks.Register(Check);
DesignEngineChecks.Register(Check);
Check("CLI output path guard rejects aliases and preserves inputs", OutputPathGuardChecks.Run);
if (args is ["--dino2-1.7-components"])
    checks.RemoveAll(test => test.Name != "1.7 entrainment components: confined sphere geometry and conservative two-step burn-up");
if (args is ["--design-core"])
    checks.RemoveAll(test => !test.Name.StartsWith("Design engine"));
if (args is ["--wizard"])
    checks.RemoveAll(test => !test.Name.StartsWith("Wizard"));
if (args is ["--int-04-operators"])
    checks.RemoveAll(test => !test.Name.StartsWith("INT-04"));
if (args is ["--int-04-campaign"])
    checks.RemoveAll(test => test.Name != "Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver");
if (args is ["--checkpoint-lock"])
    checks.RemoveAll(test => test.Name != "Physical checkpoint atomically retries a temporarily locked replacement");

int failures = 0;
try
{
    foreach (var (name, test) in checks)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew(); Console.WriteLine("START " + name); Console.Out.Flush(); try { test(); Console.WriteLine("PASS " + name + " elapsed=" + timer.Elapsed); Console.Out.Flush(); }
        catch (Exception e) { failures++; Console.Error.WriteLine("FAIL " + name + ": " + e); }
    }
    Console.WriteLine($"{checks.Count - failures}/{checks.Count} test groups passed.");
}
finally { Directory.Delete(temporary, recursive: true); }
return failures == 0 ? 0 : 1;
