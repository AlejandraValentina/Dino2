using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Text.Json;
using Dino2.Core.Calibration;
using Dino2.Desktop;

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
        mapFace.Text = "transfer";
        Console.WriteLine("PASS calibration Desktop exposes refinement exploration and validates Cd map installation inputs");
        window.Close();
        Console.WriteLine("PASS calibration Desktop loads a physical campaign, displays classification/diagnostics and persists outputs");
    }
}
