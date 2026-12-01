using System.IO;
using System.Text.Json;
using System.Windows;
using Dino2.Core.Calibration;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class CalibrationWindow : Window
{
    private CalibrationProblem? problem;
    private CalibrationResult? result;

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
            result = null;
            Parameters.ItemsSource = null;
            ExportButton.IsEnabled = false;
            RunButton.IsEnabled = true;
            CampaignInfo.Text = $"{problem.Name} · datos: {problem.DataClass} · observaciones: {problem.Observations.Count} · parámetros: {problem.Parameters.Count} · fuente: {problem.Source}";
            Status.Text = "Campaña validada. Revise procedencia, unidades, incertidumbres y parámetros antes del ajuste.";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo abrir la campaña", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void Run_Click(object sender, RoutedEventArgs e)
    {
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

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (result is null) return;
        var dialog = new SaveFileDialog { Filter = "Diagnóstico de calibración (*.json)|*.json", FileName = "calibration-result.json" };
        if (dialog.ShowDialog(this) != true) return;
        CalibrationEngine.SaveResult(dialog.FileName, result);
        Status.Text = "Diagnóstico exportado: " + dialog.FileName;
    }

    private sealed record ParameterRow(string Name, double Value, double? StandardUncertainty95, string InputClass, string Status, string CorrelationText);
}
