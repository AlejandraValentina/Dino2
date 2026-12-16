using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class GeneralizedMulticylinderSmoke
{
    internal static async Task Run(string output)
    {
        Directory.CreateDirectory(output);
        var window = new GeneralizedMulticylinderWindow { Width = 1366, Height = 768 };
        T Find<T>(string name) where T : class => (T)window.FindName(name);
        void Click(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Find<Button>(name)));
        void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("Generalized multicylinder Desktop: " + label);
            Console.WriteLine("PASS generalized multicylinder Desktop " + label);
        }
        async Task Simulate()
        {
            Click("RunButton");
            await window.CurrentRunTask!;
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        void OpenGraph(int signal, string? target = null)
        {
            Find<TabControl>("Pages").SelectedIndex = 2;
            Find<ComboBox>("SignalBox").SelectedIndex = signal;
            if (target is not null)
            {
                var selector = Find<ComboBox>("PlotTargetBox");
                selector.SelectedItem = selector.Items.Cast<object>().Single(
                    item => item.GetType().GetProperty("Name")!.GetValue(item) as string == target);
            }
            Check(!Find<TextBlock>("PlotStatus").Text.StartsWith("Sin datos", StringComparison.Ordinal),
                $"muestra gráfica {signal} con datos");
        }
        window.Show();
        try
        {
            UxPreferences.Current.SetAdvancedMode(true);
            Find<ComboBox>("TemplateBox").SelectedIndex = 4;
            Click("CreateTemplateButton");
            Click("VerifyButton");
            Check(Find<TextBlock>("StatusText").Text.StartsWith("Modelo válido", StringComparison.Ordinal), "verifica la arquitectura y las conexiones antes de simular");
            Find<ComboBox>("ScopeBox").SelectedIndex = 1;
            Find<ComboBox>("TargetBox").SelectedItem = "B1";
            Find<TextBox>("BoreBox").Text = "82";
            Click("ApplyGeometryButton");
            Find<ComboBox>("CylinderSelector").SelectedIndex = 0;
            Find<ComboBox>("ExhaustAssignmentBox").SelectedItem = "exhaust-B2";
            Click("ApplyConnectionsButton");
            Find<ComboBox>("ScopeBox").SelectedIndex = 3;
            Find<ComboBox>("TargetBox").SelectedItem = "C01";
            Find<TextBox>("BoreBox").Text = "83";
            Click("ApplyGeometryButton");
            Find<TextBox>("FinalRpmBox").Text = "4250";
            Find<TextBox>("RpmStepBox").Text = "250";
            var v12Path = Path.Combine(output, "desktop-v12.d4m");
            await Simulate();
            Find<TabControl>("Pages").SelectedIndex = 0;
            Capture(window, Path.Combine(output, "generalized-v12-1366x768.png"));
            var v12SavedResult = Find<DataGrid>("ResultGrid").Items.Count;
            window.SaveProjectToPath(v12Path);
            Check(File.Exists(v12Path) && v12SavedResult == 12, "crea y simula V12 desde la ventana con resultados individuales");
            var v12Project = GeneralizedFourStrokeFiles.Load(v12Path);
            var v12Point = v12Project.LastResult!.Points.First();
            Console.WriteLine($"RESULT Desktop V12: status={v12Point.Status}; cycles={v12Point.Cycles}; periodic={v12Point.PeriodicError:G9}; powerW={v12Point.Metrics?.BrakePowerW:G9}; torqueNm={v12Point.Metrics?.BrakeTorqueNm:G9}; cells={v12Point.CellEvaluations}; steps={v12Point.AcceptedSteps}/{v12Point.RejectedSteps}; ms={v12Point.ElapsedMilliseconds:F0}");
            Check(v12Project.Current.Architecture.Count == 12 && v12Project.Current.Architecture.Layout == Dino2.Core.Multicylinder.GeneralizedLayout.Vee &&
                v12Project.Current.Architecture.Cylinders.Where(c => c.BankId == "B1").All(c =>
                    Math.Abs(c.BoreM - (c.Id == "C01" ? .083 : .082)) < 1e-12) &&
                v12Project.LastResult is { } savedV12 && savedV12.Points.Count == 2 &&
                savedV12.Points.All(p => p.Status == Dino2.Core.Multicylinder.MultiStatus.Converged &&
                    p.Cycle.Count > 100 && p.Cylinders.All(c => c.Trace.Count > 100)),
                "proyecto V12 guarda geometría editada, red y resultados convergidos");
            window.OpenProjectFromPath(v12Path);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 12 && Find<DataGrid>("CylinderGrid").Items.Count == 12,
                "reabre V12 con arquitectura y resultados individuales");
            OpenGraph(0);
            Capture(window, Path.Combine(output, "v12-potencia-1366x768.png"));

            window.Width = 1920; window.Height = 1080;
            Find<ComboBox>("TemplateBox").SelectedIndex = 6;
            Click("CreateTemplateButton");
            Find<ComboBox>("IntakeGroupingBox").SelectedIndex = 3;
            Find<ComboBox>("ExhaustGroupingBox").SelectedIndex = 3;
            var applyNetwork = window.Dispatcher.BeginInvoke(() =>
            {
                var editor = window.OwnedWindows.OfType<Window>().Single(w => w.Title == "Editor de red gaseosa 4T");
                Capture(editor, Path.Combine(output, "w12-esquema-red.png"));
                var root = (DockPanel)editor.Content;
                var apply = ((WrapPanel)root.Children[0]).Children.OfType<Button>().Single(b => b.IsDefault);
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, apply));
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Click("EditNetworkButton");
            await applyNetwork;
            await Simulate();
            Find<TabControl>("Pages").SelectedIndex = 0;
            Capture(window, Path.Combine(output, "generalized-w12-1920x1080.png"));
            Find<TabControl>("Pages").SelectedIndex = 1;
            Capture(window, Path.Combine(output, "generalized-w12-results-1920x1080.png"));
            var w12Path = Path.Combine(output, "desktop-w12.d4m");
            window.SaveProjectToPath(w12Path);
            var w12Project = GeneralizedFourStrokeFiles.Load(w12Path);
            var w12Point = w12Project.LastResult!.Points.Single();
            Console.WriteLine($"RESULT Desktop W12: status={w12Point.Status}; cycles={w12Point.Cycles}; periodic={w12Point.PeriodicError:G9}; powerW={w12Point.Metrics?.BrakePowerW:G9}; torqueNm={w12Point.Metrics?.BrakeTorqueNm:G9}; cells={w12Point.CellEvaluations}; steps={w12Point.AcceptedSteps}/{w12Point.RejectedSteps}; ms={w12Point.ElapsedMilliseconds:F0}");
            Check(w12Project.Current.Architecture.Count == 12 && w12Project.Current.Architecture.Layout == Dino2.Core.Multicylinder.GeneralizedLayout.W &&
                w12Project.Current.PhysicalNetwork?.Nodes.Count == 24 &&
                w12Project.LastResult?.Points.Single().Status == Dino2.Core.Multicylinder.MultiStatus.Converged,
                "crea, simula y guarda W12 de cuatro filas");
            window.OpenProjectFromPath(w12Path);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 12 && Find<DataGrid>("CylinderGrid").Items.Count == 12,
                "reabre W12 con resultados individuales");
            string exhaustDuct = w12Project.Current.PhysicalNetwork!.Nodes.First(n =>
                n.Kind == Dino2.Core.Multicylinder.GasNodeKind.Duct &&
                n.Side == Dino2.Core.Multicylinder.GasNetworkSide.Exhaust).Id;
            OpenGraph(10, exhaustDuct);
            OpenGraph(12, exhaustDuct);
            Capture(window, Path.Combine(output, "w12-caudal-1920x1080.png"));
            OpenGraph(14, "Motor completo");
            OpenGraph(15, "Motor completo");
            Capture(window, Path.Combine(output, "w12-momento-1920x1080.png"));

            Find<ComboBox>("TemplateBox").SelectedIndex = 7;
            Click("CreateTemplateButton");
            Check(Find<DataGrid>("CrankPinGrid").Items.Count == 6, "presenta los seis tiros split-pin y doce cilindros asociados");
            Find<TextBox>("SplitAngleBox").Text = "10";
            Find<TextBox>("SplitAxialBox").Text = "24";
            Click("ApplyCrankGeometryButton");
            await Simulate();
            var splitPath = Path.Combine(output, "desktop-w12-split-config.d4m");
            window.SaveProjectToPath(splitPath);
            var splitProject = GeneralizedFourStrokeFiles.Load(splitPath);
            Check(Math.Abs(splitProject.Current.Architecture.SplitPinOffsetDeg - 10) < 1e-10 &&
                splitProject.Current.Architecture.CrankPins.All(p =>
                    Math.Abs(Math.Abs(p.Journals[1].AngularOffsetDeg - p.Journals[0].AngularOffsetDeg) - 10) < 1e-10 &&
                    Math.Abs(Math.Abs(p.Journals[1].AxialOffsetM - p.Journals[0].AxialOffsetM) - .024) < 1e-12),
                "edita y persiste split angular y estación axial de todos los tiros");
            Check(splitProject.LastResult?.Points.Single().Metrics is not null, "simula W12 split-pin editado");
            window.OpenProjectFromPath(splitPath);
            Find<TabControl>("Pages").SelectedIndex = 3;
            Capture(window, Path.Combine(output, "generalized-w12-split-advanced-1920x1080.png"));
            foreach (var (index, name) in new[] { (5, "v16"), (8, "w16") })
            {
                Find<ComboBox>("TemplateBox").SelectedIndex = index;
                Click("CreateTemplateButton");
                await Simulate();
                string path = Path.Combine(output, $"desktop-{name}.d4m");
                window.SaveProjectToPath(path);
                window.OpenProjectFromPath(path);
                Check(Find<DataGrid>("ResultGrid").Items.Count == 16 && Find<DataGrid>("CylinderGrid").Items.Count == 16,
                    $"crea, simula y reabre {name.ToUpperInvariant()} con 16 resultados");
            }
            string export = Path.Combine(output, "w12-trazas-csv.zip");
            GeneralizedTraceCsv.Save(export, w12Project.LastResult!);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(export))
                Check(zip.Entries.Count == 3 && zip.Entries.All(entry => entry.Length > 50),
                    "exporta barrido y trazas completas a CSV");

            var shared = new SharedCrankcaseWindow { Owner = window };
            shared.Show();
            try
            {
                var selector = (ComboBox)shared.FindName("SharedCaseTemplate");
                var simulate = (Button)shared.FindName("SharedCaseRun");
                var label = (TextBlock)shared.FindName("SharedCaseStatus");
                foreach (int choice in new[] { 1, 4 })
                {
                    selector.SelectedIndex = choice;
                    simulate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, simulate));
                    await shared.CurrentRun!;
                    Check(label.Text.StartsWith("Periódico", StringComparison.Ordinal),
                        choice == 1 ? "simula L2 con cárter compartido a 30°" : "simula V4 2T con encendidos simultáneos");
                }
                Capture(shared, Path.Combine(output, "v4-2t-simultaneo.png"));
            }
            finally { shared.Close(); }
            Console.WriteLine("Capturas y proyectos reales guardados en " + output);
        }
        finally { window.Close(); }
    }

    private static void Capture(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight,
            96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
}
