using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;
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
            var opened = window.Dispatcher.BeginInvoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Click(buttonName);
            await opened;
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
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
            var mode = Single<ComboBox>(editor, c => c.Items.Count == 5, "modo");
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
            mode = Single<ComboBox>(editor, c => c.Items.Count == 5, "modo centrífugo");
            mode.SelectedIndex = 4;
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
            Check(centPoint.Status == MultiStatus.Converged &&
                centProject.Current.PhysicalNetwork!.Links.Any(l => l.Component?.Kind == GasLinkComponentKind.CompressorCentrifugal &&
                    l.Component.Map?.Metadata.DataKind == CompressorMapDataKind.Synthetic),
                "centrífugo con mapa sintético identificado converge y persiste");
            Console.WriteLine($"RESULT Desktop V8 centrífugo: brakeW={centPoint.Metrics!.BrakePowerW:G9} compW={centPoint.Metrics.CompressorPowerW:G9} worst={centPoint.Supercharging!.WorstDomainStatus}");
            Find<TabControl>("Pages").SelectedIndex = 2;
            Find<ComboBox>("SignalBox").SelectedIndex = 23;
            Check(Find<TextBlock>("PlotStatus").Text.Contains("Mapa", StringComparison.Ordinal), "mapa del compresor con punto de funcionamiento");
            Capture(window, Path.Combine(output, "supercharging-map-1366x768.png"));
            // Reopen the Roots project: results and components recovered.
            window.OpenProjectFromPath(rootsPath);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 8 &&
                Find<TextBlock>("TotalsText").Text.Contains("Compresor:", StringComparison.Ordinal),
                "reapertura Roots recupera componentes y resultados");
            Console.WriteLine("Capturas y proyectos de sobrealimentación en " + output);
        }
        finally { window.Close(); }
    }
}
