using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class UxPhase0Smoke
{
    internal static async Task Run(string output)
    {
        using var log = File.CreateText(Path.Combine(output, "t04-replay.csv"));
        log.WriteLine("iteration,rpm_count,elapsed_ms,rows,baseline");
        var shell = new ShellWindow(() => true);
        shell.Show();
        try
        {
            var four = (FourStrokeWindow)shell.Select(0);
            var alternate = (TwoStrokeWindow)shell.Select(1);
            var configuration = ThermochemicalOptions.EquilibriumExample with { Ducts = null, Speeds = new(3000, 3000, 1) };
            var grid = Find<DataGrid>(four, "ResultGrid");
            var comparisons = Find<DataGrid>(four, "ComparisonGrid");
            var columns = grid.Columns.ToArray();
            string example = Path.Combine(output, "stress-4t.json");
            var firstClock = Stopwatch.StartNew();
            for (int i = 0; i < 24; i++)
            {
                var scenario = configuration with { Speeds = i % 2 == 0 ? new(3000, 3000, 1) : new(2000, 4000, 1000) };
                FourStrokeFiles.Save(example, new(scenario, null));
                four.LoadFrom(example);
                var invalid = Find<TextBox>(four, "Field_RpmEnd");
                string previous = invalid.Text;
                invalid.Text = "12000";
                Check(!Find<Button>(four, "CalculateButton").IsEnabled && FieldValidation.GetIsInvalid(invalid), "RPM invalid detected on edit");
                invalid.Text = previous;
                shell.Select(0);
                Find<TabControl>(four, "AnalysisTabs").SelectedIndex = 1 + i % 2;
                var clock = Stopwatch.StartNew();
                Task calculation = four.SimulateAsync();
                shell.Select(i % 2 == 0 ? 1 : 3);
                DisplayPreferences.Current.SetPowerUnit(i % 2 == 0, persist: false);
                await calculation;
                shell.Select(0);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Check(four.CurrentResult?.Complete == true, "Complete 4T calculation");
                Check(grid.Columns.SequenceEqual(columns) && grid.Items.Count == scenario.Speeds.Values().Count(), "Stable columns and correct result rows");
                Check(Find<TextBlock>(four, "PresentationProblem").Visibility == Visibility.Collapsed, "No presentation exception");
                Check(ReferenceEquals(shell.Select(1), alternate), "Other document survives");
                shell.Select(0);
                four.KeepOriginal();
                if (i == 0 || i == 23) Capture(shell, Path.Combine(output, $"T04-resultados-{i}.png"), i == 0 ? 96 : 144);
                log.WriteLine(FormattableString.Invariant($"{i},{scenario.Speeds.Values().Count()},{clock.Elapsed.TotalMilliseconds:F3},{grid.Items.Count},{comparisons.Items.Count}"));
            }
            Console.WriteLine($"PASS T04 · 24 cálculos, cambios de documentos, malla de resultados y unidad · {firstClock.Elapsed.TotalSeconds:F1} s");
            var items = DependencyPropertyDescriptor.FromProperty(ItemsControl.ItemsSourceProperty, typeof(DataGrid));
            var resultBeforeFault = four.CurrentResult;
            EventHandler injected = (_, _) => throw new InvalidOperationException("Fallo de presentación inducido durante la publicación.");
            items.AddValueChanged(grid, injected);
            try
            {
                four.KeepOriginal();
                Check(Find<TextBlock>(four, "PresentationProblem").Visibility == Visibility.Visible &&
                    ReferenceEquals(four.CurrentResult, resultBeforeFault), "Presentation failure is visible and leaves the calculated result intact");
                Check(ReferenceEquals(shell.Select(1), alternate), "Presentation failure leaves the other document intact");
            }
            finally { items.RemoveValueChanged(grid, injected); }
            shell.Select(0);
            four.KeepOriginal();
            Check(Find<TextBlock>(four, "PresentationProblem").Visibility == Visibility.Collapsed, "Result view can render again after a presentation error");
            string save = Path.Combine(output, "draft.json");
            RecoveryStore.Write(save, new[] { "12000", "valor en edición" });
            Check(RecoveryStore.Read<string[]>(save).SequenceEqual(new[] { "12000", "valor en edición" }), "Draft preserves invalid editor text");
            byte[] prior = File.ReadAllBytes(save);
            try { RecoveryStore.Write(save, new Action(() => { })); }
            catch (NotSupportedException) { }
            Check(prior.SequenceEqual(File.ReadAllBytes(save)), "Failed autosave preserves prior checkpoint");
            var two = TwoStrokeConfiguration.RecoveryExample;
            var path = new TransferDuctPath(new DuctGeometry(.15, .03, .028, 16), 1);
            two = two with { IndependentTransfers = new TransferDuctSet([path]), Speeds = new(5000, 5000, 1) };
            var plan = TwoStrokeStudy.Create(new(two, [new(TwoStrokeParameter.TransferLength1, 150, 165, 15)],
                new(Dino2.Core.Studies.ObjectiveKind.PeakPower)));
            Check(plan.Variants.Last().Configuration.IndependentTransfers!.Paths[0].Geometry is { LengthM: .165, Cells: 18 },
                "Transfer length axis adjusts spacing while preserving topology");
            Console.WriteLine("PASS borrador atómico y eje de longitud de transfer 1D");
        }
        finally
        {
            DisplayPreferences.Current.SetPowerUnit(false, persist: false);
            shell.Close();
        }
    }

    private static T Find<T>(EngineDocument document, string name) => (T)document.FindName(name);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Capture(Window window, string path, int dpi)
    {
        window.UpdateLayout();
        var source = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)(source.ActualWidth * dpi / 96), (int)(source.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(source);
        var output = new PngBitmapEncoder();
        output.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        output.Save(stream);
    }
}
