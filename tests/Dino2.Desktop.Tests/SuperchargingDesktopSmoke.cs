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
    internal static async Task RunTurbo(string output)
    {
        var window = new GeneralizedMulticylinderWindow { Width = 1366, Height = 768 };
        window.Show();
        T Find<T>(string name) where T : class => (T)window.FindName(name);
        void Group(ComboBox group, string tag) => group.SelectedItem = group.Items.OfType<ComboBoxItem>().Single(c => (string)c.Tag == tag);
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        static IEnumerable<DependencyObject> Children(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (var descendant in Children(child)) yield return descendant;
            }
        }
        void Set(DependencyObject root, string prefix, string value) => Children(root).OfType<TextBox>().Single(t =>
            System.Windows.Automation.AutomationProperties.GetName(t).StartsWith(prefix, StringComparison.Ordinal)).Text = value;
        static void Check(bool result, string label)
        {
            if (!result) throw new Exception(label);
            Console.WriteLine("PASS turbo Desktop " + label);
        }
        void Capture(Window view, string label, int width, int height)
        {
            view.Width = width; view.Height = height;
            view.UpdateLayout();
            FrameworkElement surface = view;
            bool constrained = Math.Abs(view.ActualWidth - width) > .5 || Math.Abs(view.ActualHeight - height) > .5;
            if (constrained)
            {
                // Native windows may be capped by the host monitor. Lay out their live WPF visual tree
                // at the target viewport before rendering so the capture verifies layout at that size.
                surface = (FrameworkElement)VisualTreeHelper.GetChild(view, 0);
                surface.Measure(new(width, height));
                surface.Arrange(new Rect(0, 0, width, height));
            }
            try
            {
                Check(Math.Abs(surface.ActualWidth - width) <= .5 && Math.Abs(surface.ActualHeight - height) <= .5,
                    $"{label} área de diseño {width}x{height}");
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen()) dc.DrawRectangle(new VisualBrush(surface), null, new Rect(0, 0, width, height));
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(Path.Combine(output, $"{label}-{width}x{height}.png"));
                encoder.Save(stream);
            }
            finally
            {
                if (constrained)
                {
                    surface.InvalidateMeasure();
                    view.UpdateLayout();
                }
            }
        }
        async Task<T> OpenEditor<T>(string name) where T : Window
        {
            _ = window.Dispatcher.BeginInvoke(() => Click(Find<Button>(name)));
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            return window.OwnedWindows.OfType<T>().Single();
        }

        try
        {
            string compressorPath = Path.Combine(output, "synthetic-l4-compressor.csv");
            File.WriteAllText(compressorPath, SyntheticCompressorMap.Generate(150000, .12, 2.3, .78).ToCsv());
            string turbinePath = Path.Combine(output, "synthetic-l4-turbine.json");
            double[] ratios = [1.00001, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 3, 4];
            var map = new TurbineMap(new("Sintético Dino2", "L4 acoplado", "Fixture numérico", "2026",
                TurbineMapDataKind.Synthetic, 101325, 288.15, TurbineMapOutletConvention.TotalPressure, "Sin datos medidos"),
                new[] { 1000.0, 40000, 80000, 150000 }.Select(n => new TurbineSpeedLine(n,
                    ratios.Select(r => new TurbineMapPoint(r, .043 * Math.Sqrt(Math.Min(1, (r - 1) / .85)), .74)).ToArray())).ToArray());
            File.WriteAllText(turbinePath, map.ToJson());
            foreach (var (name, grouping, topology, shafts, groupSize) in new[]
            { ("L4", "Common", 0, 1, 4), ("V8", "ByBank", 2, 2, 4), ("W12", "ByRow", 3, 4, 3) })
            {
                Group(Find<ComboBox>("TemplateBox"), name);
                Group(Find<ComboBox>("IntakeGroupingBox"), grouping);
                Group(Find<ComboBox>("ExhaustGroupingBox"), grouping);
                Click(Find<Button>("CreateTemplateButton"));
                var editor = await OpenEditor<SuperchargingEditor>("EditSuperchargingButton");
                Children(editor).OfType<ComboBox>().Single(c => c.Items.Count == 8).SelectedIndex = name == "L4" ? 7 : 5;
                var topologyBox = Children(editor).OfType<ComboBox>().Single(c => c.Items.Count == 4);
                topologyBox.SelectedIndex = topology;
                Children(editor).OfType<CheckBox>().Single(c => (c.Content as string)?.StartsWith("Intercooler") == true).IsChecked = true;
                Children(editor).OfType<CheckBox>().Single(c => (c.Content as string)?.StartsWith("Wastegate") == true).IsChecked = true;
                if (name == "L4")
                {
                    editor.LoadCompressorMap(compressorPath);
                    editor.LoadTurbineMap(turbinePath);
                    Set(editor, "Rendimiento mecánico", ".96");
                    Set(editor, "Inercia polar", ".00003");
                    Set(editor, "Régimen inicial del turbo", "120000");
                    Set(editor, "Régimen máximo del turbo", "150000");
                    Set(editor, "Área efectiva de paso", "20");
                    Set(editor, "Área de wastegate", "4");
                    Set(editor, "Presión de apertura proporcional", "160");
                }
                else
                {
                    string F(double v) => v.ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                    Set(editor, "Cilindrada del compresor", F(.02 * groupSize));
                    Set(editor, "Área equivalente de fuga", F(2.5 * groupSize));
                    Set(editor, "Inercia polar", F(.00002 * groupSize));
                    Set(editor, "Par de pérdida de cojinetes", F(.00025 * groupSize));
                    Set(editor, "Régimen inicial del turbo", "53000");
                    Set(editor, "Área efectiva de turbina", F(.5 * groupSize));
                    Set(editor, "Área efectiva de paso", F(7 * groupSize));
                    Set(editor, "Área de wastegate", F(2 * groupSize));
                }
                Click(Children(editor).OfType<Button>().Single(b => b.Content as string == "Aplicar sobrealimentación"));
                Check(!editor.IsVisible, $"{name} configurado desde el asistente");
                await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (name == "V8")
                {
                    editor = await OpenEditor<SuperchargingEditor>("EditSuperchargingButton");
                    Children(editor).OfType<ComboBox>().Single(c => c.Items.Count == 2).SelectedIndex = 1;
                    Set(editor, "Área efectiva de turbina", "1.76");
                    Set(editor, "Cilindrada del compresor", ".091");
                    Click(Children(editor).OfType<Button>().Single(b => b.Content as string == "Aplicar sobrealimentación"));
                    Check(!editor.IsVisible, "V8 sustituye el segundo turbo");
                    await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                }
                string setup = Path.Combine(output, $"{name.ToLowerInvariant()}-turbo-setup.d4m");
                window.SaveProjectToPath(setup);
                var configured = GeneralizedFourStrokeFiles.Load(setup);
                Check(configured.Current.TurboShafts.Count == shafts, $"{name} configuración guardada antes de simular");
                Find<TextBox>("MaximumCyclesBox").Text = "200";
                Find<TextBox>("PeriodicToleranceBox").Text = "0.00001";
                Click(Find<Button>("RunButton"));
                await window.CurrentRunTask!;
                string project = Path.Combine(output, $"{name.ToLowerInvariant()}-turbo.d4m");
                window.SaveProjectToPath(project);
                var saved = GeneralizedFourStrokeFiles.Load(project);
                GeneralizedFourStrokeFiles.Save(setup, new(saved.Current));
                var point = saved.LastResult!.Points.Single();
                Console.WriteLine($"Desktop {name} status={point.Status}, detail={point.Detail}, cycles={point.Cycles}, error={point.PeriodicError:G6}");
                Check(point.Status == MultiStatus.Converged && point.Supercharging?.TurboShafts.Count == shafts, $"{name} dentro de dominio");
                Find<TabControl>("Pages").SelectedItem = Find<TabItem>("TurboResultsTab");
                Check(Find<TextBlock>("TurboResultBalance").Text.Contains("residuo medio"), $"{name} balance visible");
                Capture(window, name + "-balance", 1366, 768);
                Capture(window, name + "-balance", 1920, 1080);
                Find<TabControl>("Pages").SelectedIndex = 2;
                Find<ComboBox>("PlotTargetBox").SelectedIndex = Find<ComboBox>("PlotTargetBox").Items.Count - 1;
                Find<ComboBox>("SignalBox").SelectedIndex = name == "L4" ? 24 : 26;
                Check(!Find<TextBlock>("PlotStatus").Text.StartsWith("Sin datos"), $"{name} gráfica desde resultado");
                Capture(window, name + "-plot", 1366, 768);
                if (name == "L4")
                {
                    Find<ComboBox>("SignalBox").SelectedIndex = 23;
                    Check(Find<TextBlock>("PlotStatus").Text.Contains("Mapa"), "L4 mapa del compresor");
                    Capture(window, name + "-compressor", 1920, 1080);
                }
                var schematic = await OpenEditor<PhysicalGasEditor>("EditNetworkButton");
                Capture(schematic, name + "-red", 1150, 680);
                schematic.Close();
                window.OpenProjectFromPath(project);
                Check(Find<TextBlock>("TurboResultBalance").Text.Contains("residuo medio"), $"{name} reabierto con balance");
                string archive = Path.Combine(output, name + "-trazas.zip");
                GeneralizedTraceCsv.Save(archive, saved.LastResult);
                using var zip = ZipFile.OpenRead(archive);
                Check(zip.GetEntry("turbo-shafts.csv")?.Length > 0 && zip.GetEntry("turbo-components.csv")?.Length > 0, $"{name} exportado");
            }

            var two = new TwoStrokeWindow { Width = 1366, Height = 768 };
            two.Show();
            try
            {
                string baseline = Path.Combine(output, "2t-atmosferico-setup.d2t");
                TwoStrokeFiles.Save(baseline, new(TwoStrokeConfiguration.Example, null));
                await two.LoadProjectAsync(baseline);
                var group = (ComboBox)two.FindName("ParametersGroup");
                void Field(string section, string label, string value)
                {
                    group.SelectedItem = section;
                    two.UpdateLayout();
                    Set((DependencyObject)two.FindName("ParametersContent"), label, value);
                }
                Field("Motor y regímenes", "RPM inicio", "6000");
                Field("Motor y regímenes", "RPM fin", "6000");
                Field("Motor y regímenes", "RPM paso", "1");
                Field("Sobrealimentación", "Tipo de compresor", "4");
                Click((Button)two.FindName("CalculateButton"));
                var status = (TextBlock)two.FindName("Status");
                for (int attempt = 0; attempt < 1800 && (!status.Text.StartsWith("Curva 2T:") ||
                    !((Button)two.FindName("CalculateButton")).IsEnabled); attempt++) await Task.Delay(100);
                var project = two.WorkspaceSnapshot();
                Check(project.CurrentResult?.Runs.Single().Point?.Turbocharging is not null, "2T medio simulado desde Desktop");
                var resultTab = Children(two).OfType<TabItem>().FirstOrDefault(t => t.Header is string header && header == "Resultados");
                if (resultTab?.Parent is TabControl tabs) tabs.SelectedItem = resultTab;
                ((CheckBox)two.FindName("MainResultsView")).IsChecked = false;
                Check(((TextBlock)two.FindName("TwoStrokeTurboBalance")).Text.Contains("residuo"), "2T balance medio visible");
                Capture(two, "2t-turbo", 1366, 768);
                Capture(two, "2t-turbo", 1920, 1080);
                var traceTab = (TabItem)two.FindName("TwoStrokeTraceTab");
                if (traceTab.Parent is TabControl traceTabs) traceTabs.SelectedItem = traceTab;
                Check(project.CurrentResult!.Runs.Single().Point!.Trace.Count > 0, "2T traza de ciclo calculada");
                Capture(two, "2t-turbo-ciclo", 1366, 768);
                string path = Path.Combine(output, "turbo-2t.d2t");
                TwoStrokeFiles.Save(path, project);
                await two.LoadProjectAsync(path);
                var loaded = two.WorkspaceSnapshot().CurrentResult!;
                Check(loaded.Runs.Single().Point!.Turbocharging is not null, "2T reabierto con balance");
                string csv = Path.Combine(output, "turbo-2t.csv");
                TwoStrokeFiles.Export(csv, loaded, includeConfiguration: true);
                Check(File.ReadLines(csv).First().Contains("turbo_cycle_mean_json"), "2T exportado con balance");
            }
            finally { two.Close(); }
        }
        finally { window.Close(); }
    }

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
                bool validBoost = twoRun?.Status == TwoStrokeRunStatus.Periodic && twoRun.Point?.Supercharging is { CouplingConverged: true } s2t &&
                    s2t.ShaftPowerW > 0 && s2t.HeatExtractedW > 0;
                if (!validBoost)
                    Console.Error.WriteLine($"Desktop 2T Roots+intercooler diagnostic: ui={status2T.Text}; run={twoRun?.Status}; failure={twoRun?.Failure}; boost={twoRun?.Point?.Supercharging}");
                Check(validBoost,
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
