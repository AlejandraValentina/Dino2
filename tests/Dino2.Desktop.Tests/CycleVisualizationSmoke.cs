using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class CycleVisualizationSmoke
{
    internal static int Run(string output)
    {
        Directory.CreateDirectory(output);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Dino2.Desktop;component/Styles.xaml", UriKind.Relative)
        });
        int exit = 1;
        app.Startup += async (_, _) =>
        {
            var shell = new ShellWindow(() => true) { Width = 1400, Height = 850 };
            try
            {
                shell.Show();
                await Verify(shell, output);
                exit = 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); }
            finally { shell.Close(); app.Shutdown(); }
        };
        app.Run();
        return exit;
    }

    private static async Task Verify(ShellWindow shell, string output)
    {
        await Idle();
        var four = (FourStrokeWindow)shell.Active!;
        var motion = (CycleExplorer)four.FindName("CycleMotion");
        var tabs = (TabControl)four.FindName("AnalysisTabs");
        tabs.SelectedItem = four.FindName("CycleMotionTab");
        await Idle();
        Check(motion.Model is { Period: 720, Readings.Count: 0 }, "4T sin datos inicia en modo esquemático");
        Check(motion.Model!.Events.Any(e => e.Name == "Admisión" && CyclePresentation.Applies(e, 715, 720)),
            "distribución 4T conserva el cruce 720°");
        await Playback(motion, 720);
        motion.Seek(80);
        Capture(shell, output, "4t-cinematica-96dpi.png", 96);
        foreach (var key in new[] { "RpmStart", "RpmEnd" })
            ((TextBox)four.FindName("Field_" + key)).Text = "3000";
        await four.SimulateAsync();
        await Idle();
        var result = four.CurrentResult ?? throw new InvalidOperationException("No hay resultado 4T");
        var point = result.Points.Single();
        var baseline = await Task.Run(() => EngineSimulation.Run(result.Configuration).Points.Single());
        EqualScientific(point, baseline, "4T");
        Check(point.DuctPressure is { Count: > 100 } && point.DuctPressure[^1].AngleDeg == 720 &&
            point.DuctPressure[0].ExhaustPa.All(p => p > 0), "4T registra centros de celdas y cierre angular");
        tabs.SelectedItem = four.FindName("CycleMotionTab");
        await Idle();
        motion.Seek(365);
        motion.SelectMetric("Area");
        var areaPlot = (ScientificPlot)motion.FindName("Plot");
        areaPlot.BringIntoView();
        await Idle();
        string plotFile = Path.Combine(output, "4t-area.csv");
        areaPlot.ExportCsv(plotFile);
        string png = Path.Combine(output, "4t-area.png");
        areaPlot.ExportPng(png);
        Check(new FileInfo(png).Length > 1000, "4T exporta el gráfico PNG");
        Check(File.ReadAllText(plotFile).Contains("Escape · efectiva"), "4T exporta área efectiva de interfaz");
        Capture(shell, output, "4t-ciclo-calculado-96dpi.png", 96);
        tabs.SelectedItem = four.FindName("DuctPressureTab");
        await Idle();
        Check(!motion.Playing, "la animación se pausa al ocultar la pestaña");
        var map4 = (DuctPressureView)four.FindName("DuctPressure");
        FieldMap(map4, "4t");
        CheckArchive(map4, "4t", point.Rpm, 720, point.DuctPressure!.Count, 0);

        var two = (TwoStrokeWindow)shell.Select(1);
        var groups = (ComboBox)two.FindName("ParametersGroup");
        var content = (ContentControl)two.FindName("ParametersContent");
        var panelColumn = ((Grid)((FrameworkElement)two.FindName("Editor")).Parent).ColumnDefinitions[0];
        var panelWidth = panelColumn.Width;
        foreach (string group in TwoStrokeReferenceFigures.Sections.Keys)
        {
            groups.SelectedItem = group;
            await Idle();
            var reference = Descendants(content).OfType<TechnicalReference>().Single();
            var target = Descendants(reference).OfType<Button>().First(button =>
                AutomationProperties.GetAutomationId(button).StartsWith(reference.Name + "_", StringComparison.Ordinal));
            ((IInvokeProvider)new ButtonAutomationPeer(target).GetPattern(PatternInterface.Invoke)).Invoke();
            await Idle();
            Check(ParameterReference.GetIsActive(target), $"{group}: enlace de dibujo y enfoque 2T");
            if (KeyboardField() is TextBox field)
            {
                string before = field.Text;
                field.Text = "-";
                await Idle();
                Check(Descendants(reference).OfType<TextBlock>().Any(block => block.Text.Contains("Valores derivados no disponibles")),
                    $"{group}: edición inválida elimina indicadores");
                field.Text = before;
            }
            panelColumn.Width = new GridLength(580);
            await Idle();
            Check(Grid.GetColumn(reference) == 1, $"{group}: panel ampliado");
            ((ScrollViewer)content.Content).ScrollToTop();
            Capture(shell, output, reference.Name + "-96dpi.png", 96);
            shell.Width = 960; shell.Height = 540;
            panelColumn.Width = new GridLength(panelColumn.MinWidth);
            await Idle();
            Check(Grid.GetColumn(reference) == 0, $"{group}: panel compacto");
            ((ScrollViewer)content.Content).ScrollToTop();
            Capture(reference, output, reference.Name + "-144dpi.png", 144);
            reference.IsExpanded = false;
            await Idle();
            Check(!reference.IsExpanded, $"{group}: plegado");
            reference.IsExpanded = true;
            shell.Width = 1400; shell.Height = 850; panelColumn.Width = panelWidth;
        }

        var twoTabs = (TabControl)two.FindName("Analysis");
        twoTabs.SelectedItem = two.FindName("CycleMotionTab");
        var twoMotion = (CycleExplorer)two.FindName("CycleMotion");
        await Idle();
        Check(twoMotion.Model is { Period: 360, Readings.Count: 0 }, "2T sin traza mantiene el esquema");
        await Playback(twoMotion, 360);
        var transferPaths = TwoStrokeFiles.Load(Path.Combine("examples", "2t-transfer-faces.json")).Current.IndependentTransfers!;
        var config = TwoStrokeConfiguration.RecoveryExample with
        {
            Speeds = new RpmRange(5000, 5000, 1000),
            IndependentTransfers = transferPaths
        };
        var sweep = await Task.Run(() => TwoStrokeSimulator.Sweep(config, observeDuctPressure: true));
        var run = sweep.Runs.Single();
        var p2 = run.Point ?? throw new InvalidOperationException(run.Failure);
        var baseline2 = await Task.Run(() => TwoStrokeSimulator.Sweep(config).Runs.Single().Point!);
        EqualScientific(p2, baseline2, "2T");
        Check(p2.DuctPressure is { Count: > 55 } && p2.DuctPressure.All(f => f.ExhaustPa.Length == config.Expansion.Cells),
            "2T registra posiciones del escape de expansión");
        two.RestoreProject(new TwoStrokeProject(config, null, sweep));
        twoTabs.SelectedItem = two.FindName("CycleMotionTab");
        await Idle();
        Check(twoMotion.Model?.Sample(0) is { Pressure: > 0 } && twoMotion.Model.Sample(360)?.Angle == twoMotion.Model.Sample(0)?.Angle,
            "2T inspecciona PMS a partir de una traza que comienza en apertura de escape");
        twoMotion.SelectMetric("Heat");
        twoMotion.Seek(348);
        var heatPlot = (ScientificPlot)twoMotion.FindName("Plot");
        heatPlot.ExportCsv(Path.Combine(output, "2t-liberacion.csv"));
        Check(p2.Trace.Any(s => s.HeatReleaseJPerDegree > 0) && File.ReadAllLines(Path.Combine(output, "2t-liberacion.csv")).Length > 2,
            "2T registra y exporta liberación química angular");
        Capture(shell, output, "2t-ciclo-calculado-96dpi.png", 96);
        shell.Width = 960; shell.Height = 590;
        await Idle();
        Capture(shell, output, "2t-ciclo-compacto-144dpi.png", 144);
        twoTabs.SelectedItem = two.FindName("DuctPressureTab");
        await Idle();
        var transferMap = (DuctPressureView)two.FindName("DuctPressure");
        FieldMap(transferMap, "2t");
        var selector = (ComboBox)transferMap.FindName("Side");
        Check(selector.Items.Count == transferPaths.Paths.Count + 2, "2T exposes each transfer runner");
        for (int i=0; i<transferPaths.Paths.Count; i++)
        {
            int branch = i;
            Check(p2.DuctPressure!.All(f => f.Transfers is not null &&
                f.Transfers.Count == transferPaths.Paths.Count &&
                f.Transfers[branch].PressurePa.Length == transferPaths.Paths[branch].Geometry.Cells &&
                f.Transfers[branch].PressurePa.All(p => float.IsFinite(p) && p > 0)), "2T transfer field has physical cell samples");
            selector.SelectedIndex = i + 2;
            await Idle();
            FieldMap(transferMap, $"2t-transfer-{i+1}");
            string export = Path.Combine(output, $"2t-transfer-{i+1}-presion-mapa.csv");
            Check(File.ReadLines(export).Skip(1).All(line => line.EndsWith($",transfer_{i+1}")), "CSV identifies transfer runner");
        }
        CheckArchive(transferMap, "2t", p2.Rpm, 360, p2.DuctPressure!.Count, transferPaths.Paths.Count);
        Check(p2.Trace.All(s => s.TransferFaceAreas?.Count == transferPaths.Paths.Count) &&
            p2.Trace.Any(s => s.TransferFaceAreas!.Any(f => f.CylinderEffectiveM2 > 0)) &&
            p2.Trace.Any(s => s.TransferFaceAreas!.Any(f => f.CylinderEffectiveM2 == 0)), "2T accepted trace contains independent face areas");
        twoTabs.SelectedItem = two.FindName("CycleMotionTab");
        await Idle();
        twoMotion.SelectMetric("Area");
        string areasFile = Path.Combine(output,"2t-transfer-areas.csv");
        ((ScientificPlot)twoMotion.FindName("Plot")).ExportCsv(areasFile);
        string areasCsv = File.ReadAllText(areasFile);
        for (int i=1; i<=transferPaths.Paths.Count; i++)
            Check(areasCsv.Contains($"Transfer {i} cárter · efectiva") && areasCsv.Contains($"Transfer {i} cilindro · efectiva"),
                "cycle area CSV identifies both effective faces of transfer " + i);
        Capture(shell,output,"2t-transfer-areas-96dpi.png",96);
        transferMap.Show(null, 360, "No trace");
        Check(selector.Items.Count == 2 && transferMap.FrameCount == 0, "Clearing trace removes transfer choices");
        await two.LoadProjectAsync(Path.Combine("examples", "2t-physical-stage12.json"));
        Console.WriteLine("CICLOS_Y_ONDAS=PASS");

        void CheckArchive(DuctPressureView map, string name, int rpm, int period, int frames, int branches)
        {
            string path = Path.Combine(output, name + ".pressure.json");
            map.ExportArchive(path);
            var archive = PressureFieldFiles.Load(path);
            Check(archive.Rpm == rpm && archive.PeriodDeg == period && archive.Frames.Count == frames &&
                archive.Frames.All(f => (f.Transfers?.Count ?? 0) == branches), name + ": archive round trip");
            var reopened = new DuctPressureView();
            reopened.ShowArchive(archive);
            string reopenedCsv = Path.Combine(output, name + "-reopened.csv");
            reopened.ExportCsv(reopenedCsv);
            Check(reopened.FrameCount > 55 && File.ReadLines(reopenedCsv).Skip(1).All(line =>
                line.StartsWith($"{rpm},", StringComparison.Ordinal)), name + ": Desktop reopens with archived RPM and map");
            var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            node["Sha256"] = new string('0',64);
            string corrupt = path + ".corrupt";
            File.WriteAllText(corrupt,node.ToJsonString());
            bool rejected = false;
            try { PressureFieldFiles.Load(corrupt); }
            catch (InvalidDataException) { rejected = true; }
            finally { File.Delete(corrupt); }
            Check(rejected,name + ": archive rejects invalid digest");
        }

        void FieldMap(DuctPressureView map, string name)
        {
            Check(map.FrameCount > 55, $"{name}: mapa recibe la traza del régimen seleccionado");
            string export = Path.Combine(output, name + "-presion-mapa.csv");
            map.ExportCsv(export);
            Check(File.ReadLines(export).Skip(1).Count() > 200, $"{name}: exporta coordenadas y presiones de celdas");
            Capture(shell, output, name + "-ondas-96dpi.png", 96);
            Capture(shell, output, name + "-ondas-144dpi.png", 144);
        }
    }

    private static Control? KeyboardField() => System.Windows.Input.Keyboard.FocusedElement as Control;
    private static async Task Playback(CycleExplorer motion, int period)
    {
        motion.Seek(period + 50);
        Check(motion.Angle == period, $"{period}°: límite superior del deslizador");
        motion.Seek(10);
        motion.TogglePlayback();
        await Task.Delay(170);
        Check(motion.Angle > 10 && motion.Playing, $"{period}°: reproducción avanza");
        motion.TogglePlayback();
        double paused = motion.Angle;
        await Task.Delay(90);
        Check(motion.Angle == paused && !motion.Playing, $"{period}°: pausa conserva el ángulo");
    }

    private static void EqualScientific<T>(T observed, T baseline, string name)
    {
        var options = new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
        JsonObject Write(T value)
        {
            var node = (JsonObject)JsonSerializer.SerializeToNode(value, options)!;
            node.Remove("ElapsedMilliseconds");
            return node;
        }
        Check(JsonNode.DeepEquals(Write(observed), Write(baseline)), $"{name}: observador conserva resultados, balance y trazas persistentes");
    }

    private static async Task Idle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject element)
    {
        yield return element;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(element, i))) yield return child;
    }

    private static void Capture(FrameworkElement element, string output, string name, int dpi)
    {
        element.UpdateLayout();
        var bounds = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        var pixels = new RenderTargetBitmap((int)Math.Ceiling(bounds.Width * dpi / 96),
            (int)Math.Ceiling(bounds.Height * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        var surface = new DrawingVisual();
        using (var dc = surface.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, bounds);
            dc.DrawRectangle(new VisualBrush(element), null, bounds);
        }
        pixels.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        using var stream = File.Create(Path.Combine(output, name));
        encoder.Save(stream);
    }
}
