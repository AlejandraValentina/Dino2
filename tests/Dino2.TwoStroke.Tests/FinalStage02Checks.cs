using System.Security.Cryptography;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.VisualBasic.FileIO;

internal static class FinalStage02Checks
{
    internal static void Run(string root, string templatePath)
    {
        string historicalPath = Path.Combine(root, "examples", "2t-physical-stage12.json");
        Require(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(historicalPath))) ==
            "374BF0CAF8FC7E9B58573551688898CF0E004537AF9EE107FE3D178E08B24962", "historical bytes");
        var historical = TwoStrokeFiles.Load(historicalPath);
        Require(historical.Current.Blair1990Scavenging is null && historical.Current.BlairExtraction is null &&
            historical.Current.CylinderHeatTransfer is null && historical.Current.Combustion.Wiebe is null &&
            historical.Current.FrictionModel == TwoStrokeFrictionModel.LegacyCoefficients, "historical model defaults");
        Require(historical.Current.ConfigurationNotices().Any(n => n.Contains("Wiebe histórica")), "historical combustion notice");
        var historicalSweep = TwoStrokeSimulator.Sweep(historical.Current, trace: false);
        // Exact doubles captured from a02df6f on Windows x64 before editing.
        double[] originalPower = [3076.9190380539408, 5064.687113674632, 4495.834836040337];
        Require(historicalSweep.Complete && historicalSweep.Runs.Select(r => BitConverter.DoubleToInt64Bits(r.Point!.ShaftPowerW))
            .SequenceEqual(originalPower.Select(BitConverter.DoubleToInt64Bits)), "historical power bits");

        var template = TwoStrokeFiles.Load(templatePath).Current;
        Require(template == TwoStrokeConfiguration.MotorcycleTemplate, "CLI template round trip");
        Require(template.Blair1990Scavenging == Blair1990ScavengingProfile.Scre &&
            template.Revision.Contains("-scavenging-blair-1990-thermodynamic-v1") && template.FreshExtractionRatio == 1 &&
            template.CylinderHeatTransfer is { SplitByZoneVolume: true, AnnandCoefficient: null } &&
            template.FrictionModel == TwoStrokeFrictionModel.Blair1996 && template.Combustion.Wiebe is null &&
            template.BlairExtraction is null && template.Reed.DynamicLeaf is null && template.RotaryIntake is null &&
            !template.Numerics.RadiatingExhaust && template.Numerics.IntakeRadialMouth is null &&
            template.Numerics.ExhaustRadialMouth is null && template.Numerics.Integrator == TwoStrokeIntegrator.Heun &&
            template.IntakeDuct.Cells == 24 && template.Expansion.Cells == 64 &&
            template.Numerics.MaximumStepDeg == .65 && template.Numerics.Courant == .44 &&
            template.Numerics.PeriodicTolerance == 5e-5,
            "new template chooses protected Blair, Hohenberg and motorcycle friction");
        var notices = template.ConfigurationNotices().ToArray();
        Require(notices.Any(n => n.Contains("prior genérico")) && notices.Any(n => n.Contains("Cd escalares")) &&
            notices.Any(n => n.Contains("±50 %")), "template provenance notices");
        CheckNotice(template with { BlairExtraction = new(ByVolume: true) }, "volumétrica");
        CheckNotice(template with { CylinderHeatTransfer = new(true, .26) }, "Annand experimental");
        CheckNotice(template with { Numerics = template.Numerics with { RadiatingExhaust = true } }, "radiativa experimental");
        CheckNotice(template with { Numerics = template.Numerics with { Exterior = ExteriorBoundary.UnspecifiedLegacy } },
            "contorno ausente");
        CheckNotice(template with { Reed = template.Reed with { DynamicLeaf = new(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4) } },
            "Lámina dinámica experimental");
        CheckNotice(template with { RotaryIntake = new(260, 70, .01, .03, 40, .7, .7) }, "disco rotativo experimental");
        CheckNotice(template with { Numerics = template.Numerics with { ExhaustRadialMouth = new() } }, "radial cuasi-1D experimental");
        CheckNotice(template with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha14 }, "dominio SR");
        string frozenInputs = Path.Combine(root, "evidence", "final-stage-02-physical-consolidation", "implementation", "entradas");
        string[] frozenProjects = Directory.GetFiles(frozenInputs, "*.json");
        Require(frozenProjects.Length == 10, "frozen 2T projects");
        foreach (string frozen in frozenProjects)
        {
            var c = TwoStrokeFiles.Load(frozen).Current;
            int intakeCells = Path.GetFileName(frozen).Contains("-24") ? 24 : 48;
            Require(c.IntakeDuct.Cells == intakeCells && c.Expansion.Cells == (intakeCells == 24 ? 64 : 128) &&
                c.Numerics.MaximumStepDeg == .65 && c.Numerics.Courant == .44 && c.Numerics.PeriodicTolerance == 5e-5 &&
                c.Numerics.Integrator == TwoStrokeIntegrator.Heun, $"frozen resolution: {frozen}");
        }

        var custom = TwoStrokeFiles.Load(Path.Combine(root, "examples", "2t-perfil-sintetico.json"));
        Require(custom.Current.CustomBlairProfile is { Source.Evidence: ScavengingEvidence.Estimated, MaximumSr: 3 } &&
            custom.Current.Blair1990Scavenging is null && custom.Current.Combustion.Wiebe is { A: 5.25, Normalize: false } &&
            custom.Current.CylinderHeatTransfer is { SplitByZoneVolume: true, AnnandCoefficient: null } &&
            custom.Current.FrictionModel == TwoStrokeFrictionModel.Blair1996, "declared synthetic characterization");
        string directory = Directory.CreateTempSubdirectory("dino2-stage02-").FullName;
        try
        {
            string projectPath = Path.Combine(directory, "project.json");
            var volume = template with { BlairExtraction = new(ByVolume: true) };
            TwoStrokeFiles.Save(projectPath, new(volume, historical.Current, OriginalResult: historicalSweep));
            var saved = TwoStrokeFiles.Load(projectPath);
            Require(saved.Current == volume && saved.Current.BlairExtraction?.ByVolume == true &&
                saved.Original == historical.Current && saved.OriginalResult!.Runs[0].Point!.ShaftPowerW == originalPower[0],
                "opt-in and historical project round trip");
            TwoStrokeFiles.Save(projectPath, custom);
            var reloaded = TwoStrokeFiles.Load(projectPath);
            Require(reloaded == custom, "synthetic parameters survive save and recovery");
            var sweep = TwoStrokeSimulator.Sweep(reloaded.Current, trace: false);
            Require(sweep.Complete, $"synthetic periodic point: {sweep.Runs.Single().Failure}");
            var point = sweep.Runs.Single().Point!;
            double frictionPower = reloaded.Current.FrictionMepPa(point.PeakPressurePa,
                2 * reloaded.Current.Geometry.StrokeM * point.Rpm / 60, point.Rpm) *
                reloaded.Current.Geometry.DisplacementM3 * point.Rpm / 60;
            Require(Math.Abs(point.IndicatedPowerW - point.ShaftPowerW - frictionPower) < 1e-9,
                "Blair friction accounts for indicated minus shaft");
            TwoStrokeFiles.Save(projectPath, reloaded with { CurrentResult = sweep });
            var storedSweep = TwoStrokeFiles.Load(projectPath).CurrentResult!;
            Require(storedSweep.Runs.Single().Point!.ChargeIndicators == point.ChargeIndicators, "charge persistence");
            CheckCsv(Path.Combine(directory, "curve.csv"), storedSweep);
            Console.WriteLine(FormattableString.Invariant(
                $"Ejemplo sintético: {point.Rpm} RPM, {point.ShaftPowerW:R} W, {point.Cycles} ciclos."));
        }
        finally { Directory.Delete(directory, true); }
        Console.WriteLine("FINAL_STAGE_02_CONTRACTS=PASS");
    }

    private static void CheckNotice(TwoStrokeConfiguration configuration, string phrase) =>
        Require(configuration.ConfigurationNotices().Any(n => n.Contains(phrase)), $"notice: {phrase}");

    private static void CheckCsv(string path, TwoStrokeSweep sweep)
    {
        TwoStrokeFiles.Export(path, sweep);
        using var reader = new TextFieldParser(path);
        reader.SetDelimiters(",");
        var columns = reader.ReadFields()!;
        var row = reader.ReadFields()!;
        Require(columns.Length == row.Length, "CSV columns align");
        string Value(string column) => row[Array.IndexOf(columns, column)];
        foreach (string metric in new[] { "te_gross_transfer", "te_net_supply", "te_including_exhaust_return", "te_metered" })
        {
            double denominator = double.Parse(Value(metric + "_denominator_kg"));
            double trapped = double.Parse(Value("fresh_trapped_kg"));
            Require(double.Parse(Value(metric)) == trapped / denominator, $"CSV denominator for {metric}");
        }
        Require(double.Parse(Value("ce_blair")) > 0 && Value("cd_domain_json") == "null", "CSV charging and unmapped domain");
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }
}
