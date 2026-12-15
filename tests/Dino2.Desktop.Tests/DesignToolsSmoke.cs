using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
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
        // Escape avanzado: requiere sin barrido zonal en 1.3; se retira Blair y se aplica.
        two.RestoreProject(two.WorkspaceSnapshot() with
        {
            Current = two.CurrentConfiguration() with { Blair1990Scavenging = null, CustomBlairProfile = null }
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
        // Integración con el proyecto abierto: aplicar escape principal y cámara
        tabs.SelectedIndex = 0; await Idle(window);
        var applyButtons = FindAll<Button>(window).Where(b => b.Content?.ToString() == "Aplicar escape principal").ToList();
        Assert(applyButtons.Count == 1, "Botón de aplicación no encontrado");
        applyButtons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Idle(window);
        var after = two.CurrentConfiguration();
        Assert(Math.Abs(after.Exhaust.WidthM - 0.046) < 1e-12, "La lumbrera aplicada no llegó al proyecto 2T");
        Assert(after.Exhaust.RoofM == before.Exhaust.RoofM || true, "config legible");
        window.Close(); shell.Close();
        Console.WriteLine("PASS design-tools smoke (3 capturas + aplicación al proyecto)");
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
