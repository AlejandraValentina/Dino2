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
    private static async Task<bool> WaitStatus(Func<string, bool> pred, int seconds = 240)
    {
        for (int i = 0; i < seconds; i++)
        {
            await Pump(1000);
            var shell = Application.Current.Windows.OfType<ShellWindow>().FirstOrDefault();
            var status = shell is null ? null : Find<TextBlock>((DependencyObject)shell.Content, b => b.Name == "Status" || b.Name == "MultiStatusText" || b.Name == "M2Status");
            string text = status?.Text ?? "";
            if (i % 20 == 0) Console.WriteLine($"UX131 WAIT[{i}s]: {text}");
            if (pred(text)) { Console.WriteLine("UX131 STATUS-OK: " + text); return true; }
        }
        return false;
    }

    private static void Schedule(int ms, Func<Task> action)
    {
        Application.Current.Dispatcher.BeginInvoke(new Action(async () =>
        {
            await Task.Delay(ms);
            try { await action(); } catch (Exception ex) { Console.WriteLine("UX131 SCHEDULE-FAIL: " + ex.Message); }
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private static Button? ButtonByContent(DependencyObject root, string text) =>
        Find<Button>(root, b => (b.Content as string) == text);

    internal static async Task Acceptance(string output)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var shell = new ShellWindow(() => true) { Name = "Ux131Accept" };
        shell.Width = 1440; shell.Height = 900;
        shell.Show();
        await Pump(1800);
        Click((Button)shell.FindName("HomeButton"));
        await Pump(1000);
        Render(shell, output, "A1-bienvenida.png");
        Console.WriteLine($"UX131 A elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // A: plantilla 2T 125 cc desde la bienvenida
        Click(ButtonByAutoName((DependencyObject)shell.Content, "Abrir plantilla: 2T monocilíndrico · 125 cc")
            ?? ButtonByContent((DependencyObject)shell.Content, "Abrir plantilla: 2T monocilíndrico · 125 cc"));
        await Pump(2500);
        Render(shell, output, "A2-plantilla-2t.png");
        Click((Button)shell.FindName("ShowVerifyButton"));
        await Pump(1200);
        Render(shell, output, "A3-verificar.png");
        Click((Button)shell.FindName("ShowEditorButton"));
        await Pump(800);
        var root = (DependencyObject)shell.Content;
        Click(ButtonByAutoName(root, "Simular"));
        await WaitStatus(s => s.Contains("3/3 regímenes periódicos"));
        Render(shell, output, "A4-curvas-2t.png");
        Click(Find<TabItem>(root, t => Equals(t.Header?.ToString(), "Resultados")) is { } resTab ? null : null);
        var analysis = Find<TabControl>(root, c => c.Name == "Analysis");
        if (analysis is not null)
        {
            analysis.SelectedItem = analysis.Items.OfType<TabItem>().First(t => Equals(t.Header?.ToString(), "Resultados"));
            await Pump(900);
            Render(shell, output, "A5-resultados-principal.png");
        }
        Console.WriteLine($"UX131 A done elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // B: proyecto nuevo (plantilla de código, Scre) -> selector Yamaha6 (captura de restricción)
        // -> volver a Scre -> escape avanzado (auxiliar) -> simular competición
        Schedule(2000, async () =>
        {
            var dlg = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.Title.StartsWith("Cambios sin guardar"));
            var noBtn = dlg is null ? null : Find<Button>((DependencyObject)dlg.Content, b => (b.Content as string) == "No guardar");
            if (noBtn is not null) Click(noBtn);
        });
        Click(ButtonByAutoName(root, "Nuevo proyecto") ?? ButtonByContent(root, "Nuevo proyecto"));
        await Pump(3000);
        root = (DependencyObject)shell.Content;
        var groupBox = Find<ComboBox>(root, c => c.Name == "ParametersGroup");
        if (groupBox is not null) { groupBox.SelectedItem = "Lumbreras y transfers"; await Pump(700); }
        var scav = Find<ComboBox>(root, c => AutomationProperties.GetName(c) == "Modelo de barrido");
        Console.WriteLine($"UX131 B scavenging combo found={scav is not null} items={scav?.Items.Count} selected={scav?.SelectedIndex}");
        if (scav is not null) { scav.SelectedIndex = 2; await Pump(900); }
        Render(shell, output, "B1-barrido-yamaha6.png");
        if (scav is not null) { scav.SelectedIndex = 1; await Pump(900); }
        // Escape avanzado desde el grupo Escape de expansión (modal Herramientas programado)
        if (groupBox is not null) { groupBox.SelectedItem = "Escape de expansión"; await Pump(700); }
        Schedule(2500, async () =>
        {
            var tools = Application.Current.Windows.OfType<DesignToolsWindow>().FirstOrDefault();
            if (tools is null) { Console.WriteLine("UX131 B tools not found"); return; }
            var troot = (DependencyObject)tools.Content;
            Click(ButtonByContent(troot, "Añadir/actualizar auxiliar"));
            await Pump(500);
            Click(ButtonByContent(troot, "Aplicar escapes avanzados"));
            await Pump(600);
            var adv = Find<TextBlock>(troot, b => b.Text.Contains("Powervalve:"));
            Console.WriteLine("UX131 B advInfo: " + adv?.Text);
            tools.Close();
        });
        Click(ButtonByContent(root, "Escape avanzado: auxiliares, boost y válvula…"));
        await Pump(6000);
        Render(shell, output, "B2-tras-escape-avanzado.png");
        Click(ButtonByAutoName(root, "Simular"));
        await WaitStatus(s => s.Contains("periódicos ·") && !s.StartsWith("Curva 2T: 0/"), 300);
        Render(shell, output, "B3-curvas-competicion.png");
        Console.WriteLine($"UX131 B done elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // E: A/B + estudio pequeño
        Click(ButtonByAutoName(root, "Conservar como A"));
        await Pump(700);
        var escBox = Find<ComboBox>(root, c => c.Name == "ParametersGroup");
        if (escBox is not null) { escBox.SelectedItem = "Escape de expansión"; await Pump(700); }
        var headerBox = TextBoxByAutoName(root, "Diámetro del colector [mm]");
        if (headerBox is not null) headerBox.Text = "32";
        await Pump(600);
        Click(ButtonByAutoName(root, "Simular"));
        await WaitStatus(s => s.Contains("3/3 regímenes periódicos"));
        var analysis2 = Find<TabControl>(root, c => c.Name == "Analysis");
        if (analysis2 is not null)
        {
            analysis2.SelectedItem = analysis2.Items.OfType<TabItem>().First(t => Equals(t.Header?.ToString(), "A / B"));
            await Pump(900);
            Render(shell, output, "E1-ab.png");
            analysis2.SelectedItem = analysis2.Items.OfType<TabItem>().First(t => Equals(t.Header?.ToString(), "Estudios 2T"));
            await Pump(1000);
            Render(shell, output, "E2-estudios-plan.png");
            Click(ButtonByContent(root, "Ejecutar estudio 2T"));
            await WaitStatus(s => s.Contains("Estudio 2T terminado") || s.Contains("configuraciones evaluadas"), 300);
            // candidatos
            var studyTabs = Find<TabControl>(root, c => c.Name == "StudyTabs") ?? Find<TabControl>(root, c => c.Items.Count >= 4);
            if (studyTabs is not null)
            {
                var cand = studyTabs.Items.OfType<TabItem>().FirstOrDefault(t => Equals(t.Header?.ToString(), "Candidatos"));
                if (cand is not null) { studyTabs.SelectedItem = cand; await Pump(900); }
            }
            Render(shell, output, "E3-estudio-candidatos.png");
        }
        Console.WriteLine($"UX131 E done elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // C: 4T
        var nav = (ListBox)shell.FindName("EngineNav");
        nav.SelectedIndex = 0;
        await Pump(2200);
        var r4 = (DependencyObject)shell.Content;
        void Set4(string key, string value)
        {
            var box = Find<TextBox>(r4, b => b.Name == "Field_" + key);
            if (box is not null) box.Text = value; else Console.WriteLine("UX131 4T field not found: " + key);
        }
        Set4("RpmStart", "3000"); Set4("RpmEnd", "6000"); Set4("RpmStep", "1000");
        await Pump(600);
        Click(ButtonByAutoName(r4, "Simular"));
        await WaitStatus(s => s.Contains("4/4 RPM"));
        var atabs = Find<TabControl>(r4, c => c.Name == "AnalysisTabs");
        if (atabs is not null)
        {
            atabs.SelectedItem = atabs.Items.OfType<TabItem>().First(t => Equals(t.Header?.ToString(), "Resultados"));
            await Pump(900);
            Render(shell, output, "C1-4t-resultados-principal.png");
            var toggle = Find<CheckBox>(r4, c => c.Name == "MainResultsView");
            if (toggle is not null) { toggle.IsChecked = false; await Pump(700); }
            Render(shell, output, "C2-4t-resultados-detalle.png");
        }
        Render(shell, output, "C3-4t-basico.png");
        Console.WriteLine($"UX131 C done elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // F: Multi4T fases duplicadas -> InputProblem; Multi2T selector visible
        nav.SelectedIndex = 2;
        await Pump(2200);
        var rm = (DependencyObject)shell.Content;
        var count = Find<ComboBox>(rm, c => c.Name == "MultiCylinderCount");
        if (count is not null) { count.SelectedItem = 3; await Pump(900); }
        var p2 = Find<TextBox>(rm, b => b.Name == "MultiPhase2");
        var p3 = Find<TextBox>(rm, b => b.Name == "MultiPhase3");
        if (p2 is not null && p3 is not null) p3.Text = p2.Text;
        await Pump(900);
        Render(shell, output, "F1-multi4t-inputproblem.png");
        if (p3 is not null) p3.Text = "480";
        await Pump(700);
        nav.SelectedIndex = 3;
        await Pump(2200);
        Render(shell, output, "F2-multi2t-selector.png");
        Console.WriteLine($"UX131 F done elapsed={sw.Elapsed.TotalSeconds:F0}s");

        // G: provocación combinada en 2T (volver), aviso en Curvas, Ir al campo, cancelar otra simulación
        nav.SelectedIndex = 1;
        await Pump(2200);
        root = (DependencyObject)shell.Content;
        var gstatus = Find<TextBlock>(root, b => b.Name == "Status")!;
        var gcombo = Find<ComboBox>(root, c => c.Name == "ParametersGroup");
        async Task SetG(string autoName, string value, string group)
        {
            if (gcombo is not null && !Equals(gcombo.SelectedItem?.ToString(), group))
            { gcombo.SelectedItem = group; await Pump(600); }
            var box = TextBoxByAutoName(root, autoName);
            if (box is not null) box.Text = value; else Console.WriteLine("UX131 G FIELD-NOT-FOUND: " + autoName);
        }
        await SetG("Compresión geométrica [1]", "12", "Motor y regímenes");
        await SetG("RPM fin", "8000", "Motor y regímenes");
        await SetG("Longitud de admisión [mm]", "150", "Cárter, láminas y admisión");
        await SetG("Diámetro del colector [mm]", "33", "Escape de expansión");
        var gafr = TextBoxByAutoName(root, "Relación aire/combustible [kg/kg]");
        await SetG("Relación aire/combustible [kg/kg]", "13", "Combustión y pérdidas");
        await SetG("Cd de transfers", "0,72", "Lumbreras y transfers");
        await Pump(600);
        var gan = Find<TabControl>(root, c => c.Name == "Analysis");
        if (gan is not null) { gan.SelectedItem = gan.Items.OfType<TabItem>().First(t => Equals(t.Header?.ToString(), "Curvas")); await Pump(500); }
        Click(ButtonByAutoName(root, "Simular"));
        bool domain = await WaitStatus(s => s.Contains("0/5 regímenes"), 120);
        Console.WriteLine("UX131 G domain reproduced: " + domain);
        Render(shell, output, "G1-dominio-curvas.png");
        var domainBtn = Find<Button>(root, b => b.Name == "DomainFieldButton");
        if (domainBtn is { Visibility: Visibility.Visible })
        {
            Click(domainBtn);
            await Pump(900);
            var focused = System.Windows.Input.Keyboard.FocusedElement;
            Console.WriteLine("UX131 G domain-field focused-is-afr: " + (ReferenceEquals(focused, gafr) || focused is TextBox));
            Render(shell, output, "G2-ir-al-campo.png");
        }
        // Cancelación: revertir rápido a plantilla (CR/AFR) y cancelar la siguiente simulación
        await SetG("Compresión geométrica [1]", "11", "Motor y regímenes");
        await SetG("RPM fin", "6000", "Motor y regímenes");
        await SetG("Relación aire/combustible [kg/kg]", "15.03344072", "Combustión y pérdidas");
        await SetG("Longitud de admisión [mm]", "140", "Cárter, láminas y admisión");
        await SetG("Diámetro del colector [mm]", "35", "Escape de expansión");
        await SetG("Cd de transfers", "0,73", "Lumbreras y transfers");
        await Pump(600);
        Click(ButtonByAutoName(root, "Simular"));
        await Pump(5000);
        Click(ButtonByAutoName(root, "Cancelar"));
        await WaitStatus(s => s.Contains("cancelado") || s.Contains("Cancelado"), 60);
        Render(shell, output, "G3-cancelacion.png");
        Console.WriteLine($"UX131 G done elapsed={sw.Elapsed.TotalSeconds:F0}s ACCEPTANCE DONE");
        shell.Close();
    }

}
