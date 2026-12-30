using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

/// <summary>Ejercita las herramientas de diseño 1.1 sobre la ventana real y captura las tres pestañas.</summary>
internal static class DesignToolsSmoke
{
    public static async Task Run(string output)
    {
        Directory.CreateDirectory(output);
        var shell = new ShellWindow(() => true) { Width = 1250, Height = 840 };
        shell.Show();
        await Idle(shell);
        var two = (TwoStrokeWindow)shell.Select(1);
        await Idle(two);
        var before = two.CurrentConfiguration();
        var window = new DesignToolsWindow(
            () => two.CurrentConfiguration(),
            cfg => two.RestoreProject(two.WorkspaceSnapshot() with { Current = cfg }))
        { Owner = shell, Width = 1240, Height = 780 };
        window.Show();
        await Idle(window);
        void Assert(bool c, string m) { if (!c) throw new Exception(m); Console.WriteLine("PASS " + m); }
        Assert(window.Title.Contains("Herramientas"), "La ventana de herramientas no se abre");
        var tabs = Find<TabControl>(window);
        Assert(tabs is not null && tabs.Items.Count == 5, "La ventana no expone cinco pestañas");
        await Capture(window, output, "herramientas-lumbreras.png");
        tabs!.SelectedIndex = 1; await Idle(window);
        await Capture(window, output, "herramientas-areas-tiempo.png");
        tabs.SelectedIndex = 2; await Idle(window);
        await Capture(window, output, "herramientas-escape.png");
        var headerDiameter = FindAll<TextBox>(window).Single(tb => tb.Text == "42");
        headerDiameter.Text = "no-numérico";
        await Idle(window);
        Assert(FindAll<TextBlock>(window).Any(text => text.Text.Contains("El campo 'dhead'", StringComparison.Ordinal)),
            "Una entrada de diseño inválida se comunica en vez de sustituirse silenciosamente por el valor predeterminado");
        headerDiameter.Text = "42";
        await Idle(window);
        tabs.SelectedIndex = 3; await Idle(window);
        await Capture(window, output, "herramientas-admision.png");
        tabs.SelectedIndex = 4; await Idle(window);
        await Capture(window, output, "herramientas-avanzado-1.3.png");
        // Integración 1.3: powervalve aplicable con el barrido Blair predeterminado.
        var valveButtons = FindAll<Button>(window).Where(b => b.Content?.ToString() == "Aplicar/utilizar ley").ToList();
        Assert(valveButtons.Count == 1, "Botón de powervalve no encontrado");
        valveButtons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle(window);
        Assert(two.CurrentConfiguration().Powervalve is not null, "La powervalve aplicada no llegó al proyecto 2T");
        two.RestoreProject(two.WorkspaceSnapshot() with
        {
            Current = two.CurrentConfiguration() with
            {
                IndependentTransfers = new([
                    new(new DuctGeometry(.15, .08, .08, 10), .5) { Jet = new("A", 320, 35, 15) },
                    new(new DuctGeometry(.19, .07, .07, 12), .5) { Jet = new("B", 40, 35, -15) }])
            }
        });
        await Idle(window);
        var addAux = FindAll<Button>(window).Where(b => b.Content?.ToString() == "Añadir/actualizar auxiliar").ToList();
        Assert(addAux.Count == 1, "Botón de auxiliar no encontrado");
        addAux[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle(window);
        var applyAdv = FindAll<Button>(window).Where(b => b.Content?.ToString() == "Aplicar escapes avanzados").ToList();
        Assert(applyAdv.Count == 1, "Botón de escape avanzado no encontrado");
        applyAdv[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle(window);
        Assert(two.CurrentConfiguration().AdvancedExhaust is not null, "El escape avanzado aplicado no llegó al proyecto 2T");
        Button ButtonNamed(string label) => FindAll<Button>(window).Single(b => b.Content?.ToString() == label);
        void Click(string label) => ButtonNamed(label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click("Añadir/actualizar boost");
        Click("Aplicar boosts");
        Click("Activar indicador knock");
        string geometricLabel = "Generar perfil desde transfers con geometría de chorro";
        Click(geometricLabel);
        await Idle(window);
        var edited = two.CurrentConfiguration();
        Assert(edited.AdvancedExhaust is not null && edited.Powervalve is not null &&
            edited.BoostPorts is { Count: 1 } && edited.Knock is not null &&
            edited.CustomBlairProfile?.GeometricRouting is not null, "Configuración conjunta en el editor Desktop");
        string projectPath = Path.Combine(output, "desktop-blair-avanzado.json");
        TwoStrokeFiles.Save(projectPath, two.WorkspaceSnapshot());
        var reopened = TwoStrokeFiles.Load(projectPath);
        two.RestoreProject(reopened);
        Assert(two.CurrentConfiguration().CustomBlairProfile?.GeometricRouting == edited.CustomBlairProfile?.GeometricRouting &&
            two.CurrentConfiguration().AdvancedExhaust?.Auxiliary.Count == 1 &&
            two.CurrentConfiguration().IndependentTransfers?.Paths.Count == 2,
            "La reapertura conserva el perfil geométrico y las caras avanzadas");
        ButtonNamed(geometricLabel).BringIntoView();
        await Idle(window);
        await Capture(window, output, "herramientas-blair-geometrico.png");
        // Integración con el proyecto abierto: aplicar escape principal y cámara
        tabs.SelectedIndex = 0; await Idle(window);
        var applyButtons = FindAll<Button>(window).Where(b => b.Content?.ToString() == "Aplicar escape principal").ToList();
        Assert(applyButtons.Count == 1, "Botón de aplicación no encontrado");
        applyButtons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle(window);
        var after = two.CurrentConfiguration();
        Assert(Math.Abs(after.Exhaust.WidthM - 0.046) < 1e-12, "La lumbrera aplicada no llegó al proyecto 2T");
        Assert(after.Geometry == before.Geometry, "La edición de lumbrera preserva la geometría del cilindro");
        window.Close(); shell.Close();
        Console.WriteLine("PASS design-tools smoke con capturas, guardado y reapertura");
    }

    internal static async Task SimulatePortable(string output)
    {
        var window = new TwoStrokeWindow();
        window.Show();
        try
        {
            await window.LoadProjectAsync(Path.Combine(AppContext.BaseDirectory, "examples", "blair-aux-directo.json"));
            var calculate = (Button)window.FindName("CalculateButton");
            if (!calculate.IsEnabled) throw new InvalidOperationException("El caso Blair del portable no admite cálculo.");
            calculate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var deadline = DateTime.UtcNow.AddMinutes(4);
            while (window.WorkspaceSnapshot().CurrentResult is null && DateTime.UtcNow < deadline)
                await Task.Delay(200);
            var snapshot = window.WorkspaceSnapshot();
            var run = snapshot.CurrentResult?.Runs.SingleOrDefault();
            if (run is not { Status: TwoStrokeRunStatus.Periodic, Point: { } point })
                throw new InvalidOperationException($"No se obtuvo el ciclo periódico: {run?.Failure}");
            string saved = Path.Combine(output, "portable-resultado-blair.json");
            TwoStrokeFiles.Save(saved, snapshot);
            await window.LoadProjectAsync(saved);
            var reopened = window.WorkspaceSnapshot().CurrentResult?.Runs.Single().Point;
            if (reopened?.ShaftPowerW != point.ShaftPowerW)
                throw new InvalidOperationException("El resultado periódico guardado no se recuperó.");
            Console.WriteLine($"PASS portable Blair 5000 rpm · {point.ShaftPowerW:R} W · {point.Balance.EnergyJ:R} J residuo");
            await Capture(window, output, "portable-resultado-blair.png");
        }
        finally
        {
            window.RestoreProject(new(window.CurrentConfiguration(), null));
            window.Close();
        }
    }

    private static async Task Idle(Window w) =>
        await w.Dispatcher.InvokeAsync(w.UpdateLayout, DispatcherPriority.ApplicationIdle);

    private static async Task Capture(Window window, string output, string name)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        double ratio = 96.0 / VisualTreeHelper.GetDpi(window).DpiScaleX / 96.0 * 96.0 / 96.0;
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * ratio),
            (int)Math.Ceiling(window.ActualHeight * ratio), 96, 96, PixelFormats.Pbgra32);
        bmp.Render(window);
        using var stream = File.Create(Path.Combine(output, name));
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp)); png.Save(stream);
    }

    private static T? Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T hit) return hit;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Find<T>(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T hit) yield return hit;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var x in FindAll<T>(VisualTreeHelper.GetChild(root, i))) yield return x;
    }
}
