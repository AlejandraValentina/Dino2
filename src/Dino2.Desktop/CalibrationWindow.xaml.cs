using System.IO;
using System.Text.Json;
using System.Windows;
using Dino2.Core.Calibration;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class CalibrationWindow : Window
{
    private CalibrationProblem? problem;
    private CalibrationResult? result;
    private PhysicalCalibrationCampaign? physicalCampaign;
    private PhysicalCalibrationResult? physicalResult;
    private string? physicalCampaignPath;
    private CancellationTokenSource? physicalCancellation;

    public CalibrationWindow() => InitializeComponent();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = Path.GetFullPath(dialog.FileName);
            problem = JsonSerializer.Deserialize<CalibrationProblem>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("El JSON no contiene una campaña.");
            problem = problem with { Source = path };
            problem.Validate();
            physicalCampaign = null; physicalResult = null; physicalCampaignPath = null;
            result = null;
            Parameters.ItemsSource = null;
            ExportButton.IsEnabled = false;
            RunButton.IsEnabled = true;
            CampaignInfo.Text = $"{problem.Name} · datos: {problem.DataClass} · observaciones: {problem.Observations.Count} · parámetros: {problem.Parameters.Count} · fuente: {problem.Source}";
            Status.Text = "Campaña validada. Revise procedencia, unidades, incertidumbres y parámetros antes del ajuste.";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo abrir la campaña", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OpenPhysical_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña física Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try { LoadPhysicalCampaign(dialog.FileName); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo abrir la campaña física", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal void LoadPhysicalCampaign(string path)
    {
        physicalCampaignPath = Path.GetFullPath(path);
        physicalCampaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(physicalCampaignPath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("El JSON no contiene una campaña física.");
        physicalResult = null; problem = null; result = null; Parameters.ItemsSource = null;
        ExportButton.IsEnabled = false; RunButton.IsEnabled = true;
        CampaignInfo.Text = $"{physicalCampaign.Name} · solver: {physicalCampaign.SolverKind} · clase: {physicalCampaign.DataClass} · observaciones: {physicalCampaign.Observations.Count} · parámetros: {physicalCampaign.Parameters.Count} · fuente: {physicalCampaignPath}";
        Status.Text = "Campaña física cargada. El solver validará el proyecto, los bindings y los dominios al ejecutar.";
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaign is not null && physicalCampaignPath is not null)
        {
            var save = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
            if (save.ShowDialog(this) != true) return;
            try { await StartPhysicalCampaignAsync(save.FileName); return; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló la calibración física", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        }
        if (problem is null) return;
        try
        {
            result = CalibrationEngine.Run(problem);
            Parameters.ItemsSource = result.Parameters.Select(p => new ParameterRow(p.Name, p.Value, p.StandardUncertainty95, p.InputClass,
                p.BoundaryActive ? "Indeterminado · cota activa" : p.Status switch { ParameterStatus.Fixed => "Fijado", ParameterStatus.Identified => "Estimado · identificado", ParameterStatus.PartiallyIdentified => "Parcialmente identificado", _ => "Indeterminado" },
                string.Join("; ", p.Correlations.Select(c => $"{c.Key}: {c.Value:+0.000;-0.000}")))).ToArray();
            ExportButton.IsEnabled = true;
            Status.Text = $"Ajuste {result.Name} · objetivo ponderado {result.WeightedObjective:G6} · {result.Evaluations} evaluaciones · {result.Starts} arranques · {(result.BudgetExhausted ? "presupuesto agotado" : "completado")}. Los intervalos son aproximaciones locales lineales; consulte residuos y valores singulares en el JSON.";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló la calibración", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal PhysicalCalibrationResult RunPhysicalCampaign(string resultPath)
    {
        if (physicalCampaign is null || physicalCampaignPath is null)
            throw new InvalidOperationException("Abra una campaña física antes de ejecutar.");
        Status.Text = "Ejecutando el solver físico…";
        physicalResult = PhysicalCalibrationService.Run(physicalCampaignPath, resultPath);
        DisplayPhysicalResult(physicalResult);
        return physicalResult;
    }

    internal async Task<PhysicalCalibrationResult?> StartPhysicalCampaignAsync(string resultPath)
    {
        if (physicalCampaign is null || physicalCampaignPath is null)
            throw new InvalidOperationException("Abra una campaña física antes de ejecutar.");
        physicalCancellation = new CancellationTokenSource();
        RunButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ExportButton.IsEnabled = false;
        Status.Text = "Ejecutando el solver físico…";
        try
        {
            physicalResult = await Task.Run(() => PhysicalCalibrationService.Run(physicalCampaignPath, resultPath,
                physicalCancellation.Token, progress => Dispatcher.BeginInvoke(() =>
                    Status.Text = $"Evaluación {progress.Evaluations} · objetivo {progress.Objective:G6} · mejor {progress.BestObjective:G6}")));
            DisplayPhysicalResult(physicalResult);
            return physicalResult;
        }
        catch (OperationCanceledException)
        {
            Status.Text = "Calibración cancelada; se conserva el último checkpoint atómico disponible.";
            return null;
        }
        finally
        {
            physicalCancellation.Dispose();
            physicalCancellation = null;
            RunButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => physicalCancellation?.Cancel();

    private void DisplayPhysicalResult(PhysicalCalibrationResult value)
    {
        physicalResult = value;
        var fit = value.Optimization;
        Parameters.ItemsSource = fit.Parameters.Select(p => new ParameterRow(p.Name, p.Value, p.StandardUncertainty95, p.InputClass,
            p.BoundaryActive ? "Indeterminado · cota activa" : p.Status switch { ParameterStatus.Fixed => "Fijado", ParameterStatus.Identified => "Estimado · identificado", ParameterStatus.PartiallyIdentified => "Parcialmente identificado", _ => "Indeterminado" },
            string.Join("; ", p.Correlations.Select(c => $"{c.Key}: {c.Value:+0.000;-0.000}")))).ToArray();
        ExportButton.IsEnabled = true;
        Status.Text = $"Solver {value.SolverKind} · clase {value.Classification} · objetivo {fit.WeightedObjective:G6} · evaluaciones {fit.Evaluations} · ejecuciones físicas {value.SolverEvaluations}. Configuración: {value.CalibratedConfigurationPath}. Intervalos locales: aproximación gaussiana.";
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (physicalResult is not null)
        {
            var physicalDialog = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
            if (physicalDialog.ShowDialog(this) != true) return;
            string calibratedCopy = Path.GetFullPath(physicalDialog.FileName) + ".calibrated.json";
            File.Copy(physicalResult.CalibratedConfigurationPath, calibratedCopy, true);
            var exported = physicalResult with { CalibratedConfigurationPath = calibratedCopy };
            File.WriteAllText(physicalDialog.FileName, JsonSerializer.Serialize(exported, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            Status.Text = "Diagnóstico y configuración calibrada exportados: " + physicalDialog.FileName;
            return;
        }
        if (result is null) return;
        var dialog = new SaveFileDialog { Filter = "Diagnóstico de calibración (*.json)|*.json", FileName = "calibration-result.json" };
        if (dialog.ShowDialog(this) != true) return;
        CalibrationEngine.SaveResult(dialog.FileName, result);
        Status.Text = "Diagnóstico exportado: " + dialog.FileName;
    }

    private sealed record ParameterRow(string Name, double Value, double? StandardUncertainty95, string InputClass, string Status, string CorrelationText);
}
