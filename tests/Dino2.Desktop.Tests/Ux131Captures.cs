using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dino2.Desktop.Tests;

/// <summary>Capturas offscreen (RenderTargetBitmap) de la revisión UX 1.3.1 para evidencia.
/// Solo presentación: no forma parte del portable ni altera el Desktop.</summary>
internal static class Ux131Captures
{
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var grandchild in Descendants(child)) yield return grandchild;
        }
    }

    private static T? Find<T>(DependencyObject root, Func<T, bool> pred) where T : DependencyObject =>
        Descendants(root).OfType<T>().FirstOrDefault(pred);

    private static Button? ButtonByAutoName(DependencyObject root, string name) =>
        Find<Button>(root, b => AutomationProperties.GetName(b) == name || b.Name == name);

    private static TextBox? TextBoxByAutoName(DependencyObject root, string name) =>
        Find<TextBox>(root, b => AutomationProperties.GetName(b) == name);

    private static async Task Pump(int ms = 600)
    {
        var until = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < until)
        {
            await Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            await Task.Delay(40);
        }
    }

    private static void Render(Window window, string output, string file)
    {
        window.UpdateLayout();
        int w = (int)Math.Ceiling(window.ActualWidth), h = (int)Math.Ceiling(window.ActualHeight);
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(output, file));
        encoder.Save(stream);
        Console.WriteLine($"CAPTURE {file} {w}x{h}");
    }

    private static void Click(Button? button) =>
        button?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    internal static async Task Run(string output)
    {
        var shell = new ShellWindow(() => true) { Name = "Ux131Shell" };
        shell.Width = 1440; shell.Height = 900;
        shell.Show();
        await Pump(1800);
        Click((Button)shell.FindName("HomeButton"));
        await Pump(1000);
        Render(shell, output, "01-bienvenida.png");

        var nav = (ListBox)shell.FindName("EngineNav");
        nav.SelectedIndex = 1; // Motor 2T
        await Pump(2000);
        Render(shell, output, "02-2t-basico.png");

        var root = (DependencyObject)shell.Content;
        var status = Find<TextBlock>(root, b => b.Name == "Status")!;
        // Misma provocación combinada que en el escenario A de la auditoría (CR, RPM, admisión, colector, AFR, Cd).
        ComboBox? groupBox = null;
        async Task SetField(string autoName, string value, string group)
        {
            groupBox ??= Find<ComboBox>(root, c => c.Name == "ParametersGroup");
            if (groupBox is not null && Equals(groupBox.SelectedItem?.ToString(), group) == false)
            {
                groupBox.SelectedItem = group;
                await Pump(500);
            }
            var box = TextBoxByAutoName(root, autoName);
            if (box is not null) box.Text = value;
            else Console.WriteLine("UX131 FIELD-NOT-FOUND: " + autoName);
        }
        await SetField("Compresión geométrica [1]", "12", "Motor y regímenes");
        await SetField("RPM fin", "8000", "Motor y regímenes");
        await SetField("Longitud de admisión [mm]", "150", "Cárter, láminas y admisión");
        await SetField("Diámetro del colector [mm]", "33", "Escape de expansión");
        await SetField("Relación aire/combustible [kg/kg]", "13", "Combustión y pérdidas");
        await SetField("Cd de transfers", "0,72", "Lumbreras y transfers");
        await Pump(700);
        Click(ButtonByAutoName(root, "Simular"));
        for (int i = 0; i < 60; i++)
        {
            await Pump(500);
            if (status.Text.Contains("0/5 regímenes") || status.Text.Contains("Fuera de dominio")) break;
            if (status.Text.Contains("regímenes", StringComparison.OrdinalIgnoreCase)) break;
        }
        Console.WriteLine("UX131 STATUS-AFR13: " + status.Text);
        Render(shell, output, "03-2t-dominio-afr.png");
        var afr = TextBoxByAutoName(root, "Relación aire/combustible [kg/kg]");

        var fieldBtn = Descendants(root).OfType<Button>().FirstOrDefault(b => b.Name == "DomainFieldButton");
        if (fieldBtn is { Visibility: Visibility.Visible })
        {
            Click(fieldBtn);
            await Pump(800);
            Console.WriteLine("UX131 DOMAIN-FIELD focused AFR: " + (System.Windows.Input.Keyboard.FocusedElement == afr));
            Render(shell, output, "04-2t-ir-al-campo.png");
        }

        // Recuperación: revertir la provocación a los valores de plantilla y re-simular.
        await SetField("Compresión geométrica [1]", "11", "Motor y regímenes");
        await SetField("RPM fin", "6000", "Motor y regímenes");
        await SetField("Longitud de admisión [mm]", "140", "Cárter, láminas y admisión");
        await SetField("Diámetro del colector [mm]", "35", "Escape de expansión");
        await SetField("Relación aire/combustible [kg/kg]", "15.03344072", "Combustión y pérdidas");
        await SetField("Cd de transfers", "0,73", "Lumbreras y transfers");
        await Pump(600);
        Click(ButtonByAutoName(root, "Simular"));
        for (int i = 0; i < 180; i++)
        {
            await Pump(1000);
            if (status.Text.Contains("3/3 regímenes periódicos")) break;
        }
        Console.WriteLine("UX131 STATUS-RECOVERED: " + status.Text);
        Render(shell, output, "05-2t-curvas-ok.png");

        Click((Button)shell.FindName("ShowVerifyButton"));
        await Pump(1200);
        Render(shell, output, "06-verificar-2t.png");
        Click((Button)shell.FindName("ShowEditorButton"));
        await Pump(800);

        try
        {
            var tools = new DesignToolsWindow(null, null) { Width = 1240, Height = 780 };
            tools.Show();
            await Pump(1500);
            Render(tools, output, "07-herramientas-lumbreras.png");
            var tabs = Descendants(tools).OfType<TabControl>().FirstOrDefault(t => t.Items.Count >= 5);
            if (tabs is not null)
            {
                tabs.SelectedIndex = 4;
                await Pump(1000);
                Render(tools, output, "08-herramientas-escape-avanzado.png");
                tabs.SelectedIndex = 1;
                await Pump(1000);
                Render(tools, output, "09-herramientas-areas-tiempo.png");
            }
            tools.Close();
        }
        catch (Exception error) { Console.WriteLine("UX131 TOOLS-FAIL: " + error.Message); }

        nav.SelectedIndex = 0; // Motor 4T
        await Pump(2200);
        Render(shell, output, "10-4t-basico.png");
        Click((Button)shell.FindName("ShowVerifyButton"));
        await Pump(1200);
        Render(shell, output, "11-verificar-4t.png");
        Click((Button)shell.FindName("ShowEditorButton"));
        await Pump(600);

        nav.SelectedIndex = 4; // Otto
        await Pump(1800);
        Render(shell, output, "12-otto.png");

        nav.SelectedIndex = 2; // Multicilíndrico 4T
        await Pump(2200);
        var mroot = (DependencyObject)shell.Content;
        var count = Find<ComboBox>(mroot, c => c.Name == "MultiCylinderCount");
        if (count is not null) { count.SelectedItem = 3; await Pump(900); }
        var p2 = Find<TextBox>(mroot, b => b.Name == "MultiPhase2")!;
        var p3 = Find<TextBox>(mroot, b => b.Name == "MultiPhase3")!;
        p3.Text = p2.Text;
        await Pump(1000);
        Render(shell, output, "13-multi4t-inputproblem.png");

        Console.WriteLine("UX131 CAPTURES DONE");
        shell.Close();
    }
}
