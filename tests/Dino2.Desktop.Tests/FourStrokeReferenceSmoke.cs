using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shape = System.Windows.Shapes.Shape;
using System.Windows.Threading;
using Dino2.Desktop;
using Dino2.Core.FourStroke;

namespace Dino2.Desktop.Tests;

internal static class FourStrokeReferenceSmoke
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
            var shell = new ShellWindow(() => true) { Width = 1360, Height = 850 };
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
        var window = (FourStrokeWindow)shell.Active!;
        var tabs = (TabControl)window.FindName("ParameterTabs");
        var column = ((Grid)tabs.Parent).ColumnDefinitions[0];
        var cases = new[]
        {
            ("Válvulas", "valvulas", "Ivo", "-20", "Cruce nominal 30°", "-61"),
            ("Combustión", "combustion", "Delay", "0,5", "retraso 0.5 ms", "-1"),
            ("Ley escalada", "combustion-avanzada", "Turbulence", ".5", "turbulenta 4 m/s", "3"),
            ("Conductos", "conductos", "IntakeCells", "28", "Δx 12.5 mm", "7"),
            ("Contornos", "contornos", "IntakeTemperature", "350", "350 K", "0"),
            ("Fricción", "friccion", "FrictionC", "10000", "C·Up 26.67", "-1"),
            ("RPM / cálculo", "rpm-calculo", "RpmStep", "600", "9 puntos", "0")
        };
        Assert(window.PhysicsModelIndex == 8, "modelo predeterminado MUSCL con Wiebe escalada");
        foreach (var (tab, file, key, edited, derivation, invalid) in cases)
        {
            var reference = await Select(tab);
            var field = Field(key);
            string initial = field.Text;
            Assert(Descendants(reference).OfType<Canvas>().Any(canvas => canvas.ActualWidth > 0), tab + " renderiza el dibujo");
            var target = Target(reference, key);
            var peer = new ButtonAutomationPeer(target);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await Idle();
            Assert(field.IsKeyboardFocused && ParameterReference.GetIsActive(target) &&
                Descendants(reference).OfType<Shape>().Any(ParameterReference.GetIsActive), tab + " vincula campo, botón y dibujo");
            field.Text = edited;
            await Idle();
            Assert(Contains(reference, derivation) && window.CurrentResult is null, tab + " actualiza " + derivation);
            field.Text = "-";
            await Idle();
            Assert(Contains(reference, "Valores derivados no disponibles") && !Contains(reference, derivation),
                tab + " elimina valores obsoletos cuando falta el número");
            field.Text = invalid;
            await Idle();
            Assert(Contains(reference, "Valores derivados no disponibles") && !Contains(reference, derivation),
                tab + " respeta límites físicos/numéricos");
            field.Text = initial;
            await Idle();
            Assert(!Contains(reference, "Valores derivados no disponibles"), tab + " se recupera al corregir");

            shell.Width = 1360; shell.Height = 850; column.Width = new GridLength(620);
            await Idle();
            Assert(Grid.GetColumn(reference) == 1, tab + " abre dos columnas en panel ampliado");
            ScrollTop();
            Capture(shell, output, file + "-ampliada-96dpi.png", 96);
            shell.Width = 960; shell.Height = 540; column.Width = new GridLength(column.MinWidth);
            await Idle();
            Assert(Grid.GetColumn(reference) == 0, tab + " apila el esquema en panel compacto");
            ScrollTop();
            Capture(shell, output, file + "-compacta-144dpi.png", 144);
            Capture(reference, output, file + "-referencia-144dpi.png", 144);
            reference.IsExpanded = false;
            await Idle();
            Assert(field.IsVisible, tab + " permite plegar el esquema para editar");
            reference.IsExpanded = true;
        }

        Assert(FourStrokeReferenceFigures.CycleIntervals(FourStrokeConfiguration.Example.IntakeValve)
            .OrderBy(arc => arc.Start).SequenceEqual(new[] { (0d, 220d), (710d, 720d) }),
            "eventos de admisión negativos se dibujan también antes de 720°");
        var rpmView = await Select("RPM / cálculo");
        ((IInvokeProvider)new ButtonAutomationPeer(Target(rpmView, "Courant")).GetPattern(PatternInterface.Invoke)).Invoke();
        await Idle();
        Assert(Field("Courant").IsKeyboardFocused && Equals(((TabItem)tabs.SelectedItem).Header, "Conductos"), "CFL navega al editor de Conductos");
        shell.Width = 1360; shell.Height = 850; column.Width = new GridLength(620);
        var burnView = await Select("Combustión");
        Assert(Contains(burnView, "requieren simulación") && !Contains(burnView, "CA10 "), "Wiebe escalada muestra fase, sin CA angulares previos");
        window.PhysicsModelIndex = 4;
        await Idle();
        Assert(Contains(burnView, "CA10 ") && Contains(burnView, "ley prescrita"), "Wiebe prescrita permite CA analíticos");
        var ductView = await Select("Conductos");
        Assert(Contains(ductView, "se aplican con modelos 1D"), "referencia de conductos respeta modo 0D");
        var scaledView = await Select("Ley escalada");
        Assert(Contains(scaledView, "se activa en Avanzada"), "referencia avanzada respeta la ley prescrita");
        window.PhysicsModelIndex = 3;
        Field("RpmStart").Text = "2000"; Field("RpmEnd").Text = "2000";
        await Select("Combustión");
        await window.SimulateAsync();
        await Idle();
        var point = window.CurrentResult?.Points.Single();
        Assert(point?.Chemistry is not null && Contains(burnView, "simulación actual") && Contains(burnView, "Duración calculada"),
            "Wiebe escalada muestra CA y duración del estado calculado");
        Assert(Contains(burnView, point!.Chemistry!.Ca50Deg.ToString("0.##", CultureInfo.InvariantCulture)), "CA50 coincide con el núcleo");
        ScrollTop();
        Capture(shell, output, "combustion-calculada-96dpi.png", 96);
        var frictionView = await Select("Fricción");
        Assert(Contains(frictionView, "p máx. calculada"), "pico y suma de fricción provienen del resultado actual");
        Field("FrictionA").Text = "55";
        await Idle();
        Assert(!Contains(frictionView, "p máx. calculada"), "la edición retira los resultados obsoletos");
        window.LoadFrom("examples/4t-ducts-muscl-ab.json");
        ductView = await Select("Conductos");
        Assert(window.HasReferenceAForDisplay && Contains(ductView, "ausente en archivo histórico"),
            "el proyecto MUSCL histórico conserva A y la ausencia de contorno");
        Console.WriteLine("Referencias 4T verificadas.");

        TextBox Field(string key) => (TextBox)window.FindName("Field_" + key);
        void ScrollTop()
        {
            ((ScrollViewer)((TabItem)tabs.SelectedItem).Content).ScrollToTop();
            shell.UpdateLayout();
        }
        async Task<TechnicalReference> Select(string label)
        {
            tabs.SelectedItem = tabs.Items.OfType<TabItem>().Single(item => Equals(item.Header, label));
            await Idle();
            return Descendants((ScrollViewer)((TabItem)tabs.SelectedItem).Content).OfType<TechnicalReference>().Single();
        }
    }

    private static Button Target(TechnicalReference reference, string key) =>
        Descendants(reference).OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == reference.Name + "_" + key);

    private static bool Contains(TechnicalReference reference, string text) =>
        Descendants(reference).OfType<TextBlock>().Any(value => value.Text.Contains(text, StringComparison.Ordinal));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject visual)
    {
        yield return visual;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(visual); i++)
            foreach (var item in Descendants(VisualTreeHelper.GetChild(visual, i))) yield return item;
    }

    private static async Task Idle() => await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }

    private static void Capture(FrameworkElement element, string output, string name, int dpi)
    {
        element.UpdateLayout();
        double w = element.ActualWidth, h = element.ActualHeight;
        var pixels = new RenderTargetBitmap((int)Math.Ceiling(w * dpi / 96), (int)Math.Ceiling(h * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        var surface = new DrawingVisual();
        using (var drawing = surface.RenderOpen())
        {
            var bounds = new Rect(0, 0, w, h);
            drawing.DrawRectangle(Brushes.White, null, bounds);
            drawing.DrawRectangle(new VisualBrush(element), null, bounds);
        }
        pixels.Render(surface);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        using var stream = File.Create(Path.Combine(output, name));
        encoder.Save(stream);
    }
}
