using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

internal sealed class ExperimentalValidationWindow : EngineDocument
{
    private readonly ComboBox cases = new() { DisplayMemberPath = nameof(ExperimentalCase.Name), MinWidth = 250 };
    private readonly Button run = new() { Content = "Ejecutar comparación" };
    private readonly Button cancel = new() { Content = "Cancelar", IsEnabled = false };
    private readonly Button export = new() { Content = "Exportar JSON…", IsEnabled = false };
    private readonly TextBlock domain = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly ScientificPlot plot = new();
    private CancellationTokenSource? active;

    internal ExperimentalComparison? Comparison { get; private set; }

    public ExperimentalValidationWindow()
    {
        Title = "Validación experimental";
        AutomationProperties.SetName(cases, "Caso experimental");
        var buttons = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var control in new Control[] { cases, run, cancel, export })
        {
            control.Margin = new Thickness(0, 0, 8, 4);
            buttons.Children.Add(control);
        }
        var releaseVerdict = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
            Text = $"Dino2 {ProductVersion.FullVersion} · Capacidad comparativa condicionada. Etapa 3: 13 FAILED, 177 NOT VALIDATED, 0 VALIDATED. " +
                "Las reproducciones de esta pantalla son contrastes de referencia; consulte el dictamen incluido en la distribución." };
        var header = new StackPanel { Children = { releaseVerdict, buttons, domain, status } };
        var layout = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(plot);
        Content = layout;
        cases.SelectionChanged += (_, _) => ShowCase();
        cases.ItemsSource = ExperimentalValidation.Cases;
        cases.SelectedIndex = 0;
        run.Click += async (_, _) => await CompareAsync(AppContext.BaseDirectory);
        cancel.Click += (_, _) => active?.Cancel();
        export.Click += (_, _) => Export();
    }

    private void ShowCase()
    {
        var selected = (ExperimentalCase)cases.SelectedItem;
        Comparison = null;
        export.IsEnabled = false;
        plot.Caption = "Medición y simulación [" + selected.Unit + "]";
        plot.XLabel = selected.Axis;
        plot.SetLines([]);
        domain.Text = selected.Domain + " · " + selected.Role;
        status.Text = selected.Source;
    }

    internal async Task CompareAsync(string root)
    {
        if (active is not null) return;
        var selected = (ExperimentalCase)cases.SelectedItem;
        using var cancellation = new CancellationTokenSource();
        active = cancellation;
        ShowCase();
        cases.IsEnabled = run.IsEnabled = false;
        cancel.IsEnabled = true;
        status.Text = "Calculando…";
        try
        {
            var result = await Task.Run(() => ExperimentalValidation.Run(root, selected.Id, cancellation.Token));
            cancellation.Token.ThrowIfCancellationRequested();
            Comparison = result;
            Brush[] colors = [Brushes.DarkBlue, Brushes.DarkOrange, Brushes.DarkGreen];
            var curves = result.Case.Id == "tcc-iii" ? result.Series.Take(1) : result.Series;
            var lines = new List<PlotLine>();
            var metrics = new List<string>();
            int index = 0;
            foreach (var curve in curves)
            {
                var color = colors[index++];
                lines.Add(new(curve.Name + " · banco", curve.Samples.Select(p => new Point(p.Coordinate, p.Observed)).ToArray(), color));
                lines.Add(new(curve.Name + " · Dino2", curve.Samples.Select(p =>
                    new Point(p.Coordinate, p.Predicted ?? double.NaN)).ToArray(), color, Dashed: true,
                    MarkersOnly: result.Case.Id == "x30"));
                metrics.Add(string.Format(CultureInfo.CurrentCulture, "{0} · RMSE {1:F3} {2} · {3}/{4} puntos",
                    curve.Name, curve.Metrics.Rmse, selected.Unit, curve.Metrics.Common, curve.Samples.Count));
            }
            plot.SetLines(lines);
            status.Text = string.Join("  |  ", metrics) + Environment.NewLine + selected.Source;
            export.IsEnabled = true;
        }
        catch (OperationCanceledException) { status.Text = "Comparación cancelada."; }
        catch (Exception error) when (error is IOException or ArgumentException or ArithmeticException or JsonException or UnauthorizedAccessException)
        {
            status.Text = "No se pudo comparar. " + error.Message;
        }
        finally
        {
            active = null;
            cancel.IsEnabled = false;
            cases.IsEnabled = run.IsEnabled = true;
        }
    }

    internal override bool CanCloseDocument()
    {
        if (active is null) return true;
        active.Cancel();
        return false;
    }

    private void Export()
    {
        if (Comparison is not { } comparison) return;
        var picker = new SaveFileDialog { FileName = comparison.Case.Id, Filter = "Comparación JSON (*.json)|*.json" };
        if (picker.ShowDialog(DialogOwner) != true) return;
        try { File.WriteAllText(picker.FileName, JsonSerializer.Serialize(comparison, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            status.Text = "No se pudo exportar. " + error.Message;
        }
    }
}
