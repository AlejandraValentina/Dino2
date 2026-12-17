using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class SuperchargingDesktopSmoke
{
    internal static async Task Run(string output)
    {
        Directory.CreateDirectory(output);
        var window = new GeneralizedMulticylinderWindow { Width = 1366, Height = 768 };
        T Find<T>(string name) where T : class => (T)window.FindName(name);
        void Click(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Find<Button>(name)));
        void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("Supercharging Desktop: " + label);
            Console.WriteLine("PASS supercharging Desktop " + label);
        }
        async Task Simulate()
        {
            Click("RunButton");
            await window.CurrentRunTask!;
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        IEnumerable<DependencyObject> Children(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (var descendant in Children(child)) yield return descendant;
            }
        }
        T Single<T>(DependencyObject root, Func<T, bool> predicate, string label) where T : DependencyObject =>
            Children(root).OfType<T>().Single(predicate);
        void ButtonClick(DependencyObject root, string content)
        {
            var button = Single<Button>(root, b => b.Content as string == content, content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        }
        async Task<Window> OpenEditorAsync(string buttonName)
        {
            // ShowDialog runs a nested dispatcher loop. Queue the click before yielding
            // so the smoke can observe and drive the modal editor instead of blocking
            // the test delegate on the calling thread.
            _ = window.Dispatcher.BeginInvoke(() => Click(buttonName), System.Windows.Threading.DispatcherPriority.Normal);
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            return window.OwnedWindows.OfType<Window>().Single(w => w.Title.Contains("Sobrealimentación"));
        }
        void Capture(FrameworkElement element, string path)
        {
            element.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                dc.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path); encoder.Save(stream);
        }
        window.Show();
        try
        {
            UxPreferences.Current.SetAdvancedMode(true);
            Find<ComboBox>("TemplateBox").SelectedIndex = 2; // V8 90°
            Click("CreateTemplateButton");
            // Atmospheric baseline at a single regime.
            Find<TextBox>("FinalRpmBox").Text = "";
            Find<TextBox>("RpmBox").Text = "4000";
            await Simulate();
            string baselineTotals = Find<TextBlock>("TotalsText").Text;
            Check(Find<DataGrid>("ResultGrid").Items.Count == 8, "V8 atmosférico simulado desde la ventana");
            // Roots preset with intercooler through the real editor dialog.
            var editor = await OpenEditorAsync("EditSuperchargingButton");
            var mode = Single<ComboBox>(editor, c => c.Items.Count == 8, "modo");
            mode.SelectedIndex = 2;
            var intercooler = Single<CheckBox>(editor, c => (c.Content as string)?.Contains("Intercooler") == true, "intercooler");
            intercooler.IsChecked = true;
            Capture(editor, Path.Combine(output, "supercharging-editor-1366x768.png"));
            ButtonClick(editor, "Aplicar sobrealimentación");
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(Find<TextBlock>("StatusText").Text.Contains("Sobrealimentación aplicada", StringComparison.Ordinal),
                "Roots aplicado desde el editor");
            Check(Find<TextBlock>("SummaryText").Text.Contains("Sobrealimentación:", StringComparison.Ordinal),
                "resumen permanente muestra el compresor");
            await Simulate();
            string totals = Find<TextBlock>("TotalsText").Text;
            Check(totals.Contains("Compresor:", StringComparison.Ordinal) && Find<DataGrid>("ResultGrid").Items.Count == 8,
                "V8 Roots+intercooler simulado con potencia absorbida visible");
            var rootsPath = Path.Combine(output, "desktop-v8-roots.d4m");
            window.SaveProjectToPath(rootsPath);
            var rootsProject = GeneralizedFourStrokeFiles.Load(rootsPath);
            var rootsPoint = rootsProject.LastResult!.Points.Single();
            Check(rootsProject.Current.HasSupercharging &&
                rootsProject.Current.PhysicalNetwork!.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.CompressorRoots) &&
                rootsProject.Current.PhysicalNetwork.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.Intercooler) &&
                rootsPoint.Status == MultiStatus.Converged &&
                rootsPoint.Metrics!.CompressorPowerW > 0 &&
                rootsPoint.Supercharging!.Links.Count(l => l.Kind == GasLinkComponentKind.CompressorRoots) == 2,
                "proyecto Roots persiste componentes, resultados y trabajo por bancada");
            Console.WriteLine($"RESULT Desktop V8 Roots: brakeW={rootsPoint.Metrics!.BrakePowerW:G9} compW={rootsPoint.Metrics.CompressorPowerW:G9} status={rootsPoint.Status}");
            var exportPath = Path.Combine(output, "desktop-v8-roots-export.zip");
            GeneralizedTraceCsv.Save(exportPath, rootsProject.LastResult!);
            using (var exported = ZipFile.OpenRead(exportPath))
                Check(exported.Entries.Count > 0 && exported.Entries.Any(e => e.FullName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)),
                    "exportación ZIP recupera CSV de resultados y trazas");
            // Boost / absorbed-power plots (signals 20/21) and screenshots at both resolutions.
            Find<TabControl>("Pages").SelectedIndex = 2;
            Find<ComboBox>("SignalBox").SelectedIndex = 20;
            Check(!Find<TextBlock>("PlotStatus").Text.StartsWith("Sin datos", StringComparison.Ordinal), "gráfica de potencia absorbida con datos");
            Find<ComboBox>("SignalBox").SelectedIndex = 21;
            Check(!Find<TextBlock>("PlotStatus").Text.StartsWith("Sin datos", StringComparison.Ordinal), "gráfica de presión de admisión con datos");
            Capture(window, Path.Combine(output, "supercharging-v8-1366x768.png"));
            window.Width = 1920; window.Height = 1080;
            Capture(window, Path.Combine(output, "supercharging-v8-1920x1080.png"));
            window.Width = 1366; window.Height = 768;
            // Centrifugal preset with the labelled synthetic map (editor dialog again).
            editor = await OpenEditorAsync("EditSuperchargingButton");
            mode = Single<ComboBox>(editor, c => c.Items.Count == 8, "modo centrífugo");
            mode.SelectedIndex = 4;
            Single<TextBox>(editor, t => t.Text == "20", "relación de transmisión centrífuga").Text = "25";
            ButtonClick(editor, "Generar mapa sintético");
            ButtonClick(editor, "Aplicar sobrealimentación");
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(Find<TextBlock>("StatusText").Text.Contains("Sobrealimentación aplicada", StringComparison.Ordinal),
                "centrífugo aplicado desde el editor");
            await Simulate();
            var centPath = Path.Combine(output, "desktop-v8-centrifugal.d4m");
            window.SaveProjectToPath(centPath);
            var centProject = GeneralizedFourStrokeFiles.Load(centPath);
            var centPoint = centProject.LastResult!.Points.Single();
            Check(centPoint.Status == MultiStatus.Converged && centPoint.Supercharging!.WorstDomainStatus == CompressorDomainStatus.Inside &&
                centProject.Current.PhysicalNetwork!.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.CompressorCentrifugal &&
                    l.Component.Map?.Metadata.DataKind == CompressorMapDataKind.Synthetic),
                "centrífugo sintético converge dentro del mapa y la procedencia se persiste");
            Console.WriteLine($"RESULT Desktop V8 centrífugo: status={centPoint.Status} brakeW={centPoint.Metrics!.BrakePowerW:G9} compW={centPoint.Metrics.CompressorPowerW:G9} worst={centPoint.Supercharging!.WorstDomainStatus}");
            Find<TabControl>("Pages").SelectedIndex = 2;
            Find<ComboBox>("SignalBox").SelectedIndex = 23;
            Check(Find<TextBlock>("PlotStatus").Text.Contains("Mapa", StringComparison.Ordinal), "mapa del compresor con punto de funcionamiento");
            Capture(window, Path.Combine(output, "supercharging-map-1366x768.png"));
            // A common-manifold V4 fits the current single-turbo desktop topology.
            Find<ComboBox>("TemplateBox").SelectedIndex = 0;
            foreach (var groupingName in new[] { "IntakeGroupingBox", "ExhaustGroupingBox" })
            {
                var grouping = Find<ComboBox>(groupingName);
                grouping.SelectedItem = grouping.Items.OfType<ComboBoxItem>()
                    .Single(item => item.Tag?.ToString() == "Common");
            }
            Click("CreateTemplateButton");
            Find<TextBox>("FinalRpmBox").Text = "";
            Find<TextBox>("RpmBox").Text = "4000";
            editor = await OpenEditorAsync("EditSuperchargingButton");
            mode = Single<ComboBox>(editor, c => c.Items.Count == 8, "modo turbo");
            mode.SelectedIndex = 5;
            var wastegate = Single<CheckBox>(editor, c => (c.Content as string)?.Contains("Wastegate") == true, "wastegate");
            wastegate.IsChecked = true;
            ButtonClick(editor, "Aplicar sobrealimentación");
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Check(Find<TextBlock>("StatusText").Text.Contains("turbocompresor", StringComparison.Ordinal),
                "turbo Roots con wastegate aplicado desde el editor");
            await Simulate();
            var turboPath = Path.Combine(output, "desktop-v4-turbo.d4m");
            window.SaveProjectToPath(turboPath);
            var turboProject = GeneralizedFourStrokeFiles.Load(turboPath);
            var turboPoint = turboProject.LastResult!.Points.Single();
            Check(turboPoint.Status == MultiStatus.Converged && turboPoint.Supercharging!.TurboShafts.Count == 1 &&
                turboProject.Current.TurboShafts.Count == 1 &&
                turboProject.Current.PhysicalNetwork!.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.Turbine) &&
                turboProject.Current.PhysicalNetwork.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.Wastegate) &&
                Find<TextBlock>("TotalsText").Text.Contains("residuo medio", StringComparison.Ordinal),
                "turbo ejecutado, balance de eje visible y proyecto persiste turbina, wastegate y régimen");
            window.OpenProjectFromPath(turboPath);
            Check(Find<TextBlock>("TotalsText").Text.Contains("Turbo:", StringComparison.Ordinal),
                "reapertura del proyecto conserva resumen de régimen y balance turbo");
            // Reopen the Roots project: results and components recovered.
            window.OpenProjectFromPath(rootsPath);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 8 &&
                Find<TextBlock>("TotalsText").Text.Contains("Compresor:", StringComparison.Ordinal),
                "reapertura Roots recupera componentes y resultados");
            // Configure and run a 2T roots + intercooler case through its ordinary Desktop field editor.
            var two = new TwoStrokeWindow { Width = 1366, Height = 768 };
            two.Show();
            void SetTwoStrokeField(string group, string label, string value)
            {
                ((ComboBox)two.FindName("ParametersGroup")).SelectedItem = group;
                two.UpdateLayout();
                Single<TextBox>((DependencyObject)two.FindName("ParametersContent"),
                    t => System.Windows.Automation.AutomationProperties.GetName(t).StartsWith(label, StringComparison.Ordinal),
                    "campo 2T " + label).Text = value;
            }
            SetTwoStrokeField("Motor y regímenes", "RPM inicio", "6000");
            SetTwoStrokeField("Motor y regímenes", "RPM fin", "6000");
            SetTwoStrokeField("Motor y regímenes", "RPM paso", "1");
            SetTwoStrokeField("Sobrealimentación", "Tipo de compresor", "1");
            SetTwoStrokeField("Sobrealimentación", "Efectividad del intercooler", ".65");
            try
            {
                var calculate2T = (Button)two.FindName("CalculateButton");
                calculate2T.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, calculate2T));
                var status2T = (TextBlock)two.FindName("Status");
                for (int wait = 0; wait < 600 && !status2T.Text.StartsWith("Curva 2T:", StringComparison.Ordinal); wait++)
                    await Task.Delay(100);
                var twoProject = two.WorkspaceSnapshot();
                var twoRun = twoProject.CurrentResult?.Runs.Single();
                Check(twoRun?.Status == TwoStrokeRunStatus.Periodic && twoRun.Point?.Supercharging is { CouplingConverged: true } s2t &&
                    s2t.ShaftPowerW > 0 && s2t.HeatExtractedW > 0,
                    "Desktop 2T Roots+intercooler calcula, descuenta eje y conserva diagnóstico");
                Capture(two, Path.Combine(output, "supercharging-2t-1366x768.png"));
                var twoPath = Path.Combine(output, "desktop-2t-roots-intercooler.d2t");
                TwoStrokeFiles.Save(twoPath, twoProject);
                await two.LoadProjectAsync(twoPath);
                Check(two.WorkspaceSnapshot().CurrentResult?.Runs.Single().Point?.Supercharging is { CouplingConverged: true },
                    "Desktop 2T guarda y reabre componentes y resultado acoplado");
                var twoExport = Path.Combine(output, "desktop-2t-roots-export.csv");
                TwoStrokeFiles.Export(twoExport, two.WorkspaceSnapshot().CurrentResult!, includeConfiguration: true);
                Check(File.Exists(twoExport) && new FileInfo(twoExport).Length > 0,
                    "Desktop 2T exporta resultados con configuración");
            }
            finally { two.Close(); }
            Console.WriteLine("Capturas y proyectos de sobrealimentación en " + output);
        }
        finally { window.Close(); }
    }
}
