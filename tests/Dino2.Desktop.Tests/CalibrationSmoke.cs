using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Text.Json;
using Dino2.Core.Calibration;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class CalibrationSmoke
{
    public static async Task Run(string output)
    {
        string campaignPath = Path.GetFullPath("examples/physical-2t-adapter-campaign.json");
        var window = new CalibrationWindow();
        window.LoadPhysicalCampaign(campaignPath);
        var run = (Button)window.FindName("RunButton");
        var export = (Button)window.FindName("ExportButton");
        var profile = (Button)window.FindName("ProfileButton");
        var acoustic = (Button)window.FindName("AcousticAuxButton");
        var thermal = (Button)window.FindName("ThermalAuxButton");
        var cdMap = (Button)window.FindName("CdMapAuxButton");
        var refine = (Button)window.FindName("RefineButton");
        var info = (TextBlock)window.FindName("CampaignInfo");
        if (!run.IsEnabled || export.IsEnabled || profile.IsEnabled || !acoustic.IsEnabled || !thermal.IsEnabled || !cdMap.IsEnabled ||
            refine.IsEnabled || !info.Text.Contains("synthetic", StringComparison.Ordinal))
            throw new Exception("Campaign metadata or initial command states are not visible.");
        string resultPath = Path.Combine(output, "calibration-physical-ui.json");
        var result = window.RunPhysicalCampaign(resultPath);
        if (result.Classification != "synthetic-solver-verification-only" ||
            !File.Exists(resultPath) || !File.Exists(result.CalibratedConfigurationPath) || !export.IsEnabled || !profile.IsEnabled || !refine.IsEnabled)
            throw new Exception("Physical calibration UI did not retain its classification and outputs.");
        var diagnostics = (DataGrid)window.FindName("Parameters");
        if (diagnostics.Items.Count == 0) throw new Exception("Physical parameter diagnostics are not shown.");

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
        var campaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(campaignPath), options)!;
        string sourceDirectory = Path.GetDirectoryName(campaignPath)!;
        string longCampaignPath = Path.Combine(output, "calibration-cancel-campaign.json");
        var longCampaign = campaign with { ConfigurationFile = Path.GetFullPath(Path.Combine(sourceDirectory, campaign.ConfigurationFile)),
            Starts = 8, MaximumEvaluations = 2000 };
        File.WriteAllText(longCampaignPath, JsonSerializer.Serialize(longCampaign, options));
        window.LoadPhysicalCampaign(longCampaignPath);
        string cancelledResult = Path.Combine(output, "calibration-cancel-result.json");
        Task<PhysicalCalibrationResult?> runTask = window.StartPhysicalCampaignAsync(cancelledResult);
        await Task.Delay(100);
        ((Button)window.FindName("CancelButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var cancelled = await runTask;
        if (cancelled is not null || !File.Exists(cancelledResult + ".checkpoint.json") ||
            !((TextBlock)window.FindName("Status")).Text.Contains("cancelada", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Desktop cancellation did not preserve a checkpoint and a visible cancelled state.");
        Console.WriteLine("PASS calibration Desktop cancels a running physical campaign and retains its checkpoint");
        window.LoadPhysicalCampaign(campaignPath);
        var continuation = (Button)window.FindName("ContinueButton");
        if (!continuation.IsEnabled) throw new Exception("Desktop did not enable continuation for the loaded physical campaign.");
        string continuedPath = Path.Combine(output, "calibration-continued-result.json");
        var continued = await window.StartPhysicalCampaignAsync(continuedPath, resultPath + ".checkpoint.json");
        if (continued is null || !File.Exists(continuedPath) || continued.Optimization.WeightedObjective != result.Optimization.WeightedObjective ||
            continued.SolverEvaluations != result.SolverEvaluations)
            throw new Exception("Desktop did not restore the completed search and reproduce its diagnostic tail.");
        Console.WriteLine("PASS calibration Desktop restores a persisted physical search and publishes diagnostics");
        var mapFace = (TextBox)window.FindName("MapFace");
        var mapTarget = (ComboBox)window.FindName("MapTarget");
        var mapIndex = (TextBox)window.FindName("MapPathIndex");
        var install = (Button)window.FindName("InstallCdMapButton");
        var status = (TextBlock)window.FindName("Status");
        if (mapTarget.Items.Count == 0 || mapIndex.IsEnabled)
            throw new Exception("Cd map installation panel lost its target grid or route index state.");
        mapFace.Text = "";
        install.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!status.Text.Contains("cara declarada", StringComparison.Ordinal))
            throw new Exception("Cd map installation accepted a missing declared face.");
        var cdObservations = new List<CdMapCalibrationObservation>();
        foreach (string direction in new[] { "forward", "reverse" })
            foreach (double aperture in new[] { .001, .003 })
                foreach (double ratio in new[] { .05, 1.0 })
                {
                    double cd = .52 + .1 * aperture / .003 + .05 * (1 - ratio) + (direction == "reverse" ? -.04 : 0);
                    cdObservations.Add(new($"transfer-{direction}-{aperture:R}-{ratio:R}", aperture, ratio, direction, "transfer", cd, .01));
                }
        const string sourceHash = "65D35B9D4C133770A7E7B685D2C30A19B009CC3E67685837E8BE0DDDF6AF92B2";
        var cdFit = CdMapCalibrator.Fit(new CdMapCalibrationRequest(cdObservations, sourceHash, "synthetic", MaximumEvaluations: 400,
            SolverOpeningTransform: [new(.001, 0), new(.003, 1)]));
        string fitPath = Path.Combine(output, "calibration-cd-map-fit.json");
        File.WriteAllText(fitPath, JsonSerializer.Serialize(cdFit, options));
        string projectPath = Path.GetFullPath("examples/2t-125cc.json");
        string installedPath = Path.Combine(output, "calibration-installed-2t.json");
        try
        {
            window.InstallCdMap(fitPath, projectPath, installedPath);
            throw new Exception("Cd map installation accepted a missing declared face through the internal entry point.");
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("cara declarada", StringComparison.Ordinal)) { }
        mapFace.Text = "transfer";
        var installed = window.InstallCdMap(fitPath, projectPath, installedPath);
        var reloaded = TwoStrokeFiles.Load(installedPath);
        if (installed.Target != "aggregate-transfer-0d" || installed.Face != "transfer" || installed.Direction != "forward" ||
            installed.GridNodes != 4 || installed.ObservedCoverageFraction != 1 || installed.SourceSha256 != sourceHash ||
            !File.Exists(installedPath) || reloaded.Current.Transfer.DischargeMap is null ||
            !status.Text.Contains("instalado", StringComparison.Ordinal))
            throw new Exception("Cd map installation did not publish an installed, reloadable 2T project.");
        Console.WriteLine("PASS calibration Desktop installs a Cd map into a reloadable 2T project and rejects a missing declared face");
        string refinePath = Path.Combine(output, "calibration-refinement.json");
        var refinement = await window.RefinePhysicalAsync(refinePath);
        if (!File.Exists(refinePath) || !status.Text.Contains("Refinamiento físico", StringComparison.Ordinal))
            throw new Exception("Desktop refinement exploration did not publish its artifact and state.");
        ValidateRefinementEvidence(refinement);
        var persistedRefinement = JsonSerializer.Deserialize<PhysicalRefinementResult>(File.ReadAllText(refinePath), options)!;
        ValidateRefinementEvidence(persistedRefinement);
        Console.WriteLine("PASS calibration Desktop exercises solver-in-the-loop refinement exploration and records Evaluated variants in its artifact");
        var allFailed = new PhysicalRefinementResult(refinement.CampaignName, refinement.ConfigurationSha256,
            refinement.SolverKind, refinement.ParameterVectorSha256,
            [new("spatial", "Failed", "controlled all-variant failure", null, []),
             new("temporal", "Failed", "controlled all-variant failure", null, []),
             new("periodic", "Failed", "controlled all-variant failure", null, []),
             new("joint", "Failed", "controlled all-variant failure", null, [])],
            refinement.Method, refinement.Classification)
        { SolverEvaluations = 3 };
        try
        {
            ValidateRefinementEvidence(allFailed);
            throw new Exception("Refinement smoke accepted an exploration where all variants failed.");
        }
        catch (Exception ex) when (ex.Message.Contains("no complete Evaluated variant evidence", StringComparison.Ordinal)) { }
        Console.WriteLine("PASS calibration Desktop refinement smoke rejects an exploration where all variants failed");
        window.Close();
        Console.WriteLine("PASS calibration Desktop loads a physical campaign, displays classification/diagnostics and persists outputs");
    }

    /// <summary>Acceptance condition of the refinement smoke: this configuration has spatial, temporal and periodic
    /// refinable controls, so the four expected categories must be Evaluated, each with solver evaluations attributable
    /// to its own variant and a comparison result. Baseline runs alone (counted in SolverEvaluations) are not enough.</summary>
    internal static void ValidateRefinementEvidence(PhysicalRefinementResult refinement)
    {
        if (refinement.Categories.Count != 4)
            throw new Exception("Refinement exploration must produce the four expected categories.");
        if (refinement.Categories.Any(category => category.Status != "Evaluated"))
            throw new Exception("Refinement exploration has no complete Evaluated variant evidence; Failed, NotApplicable or AtControlLimit categories cannot be accepted as refinement.");
        foreach (var category in refinement.Categories)
        {
            if (category.AdditionalNominalSolverRuns < 1)
                throw new Exception($"Refinement category {category.Category} has no solver evaluation attributable to its variant.");
            if (category.ErrorBudget is null)
                throw new Exception($"Refinement category {category.Category} has no comparison result against the baseline.");
        }
    }
}
