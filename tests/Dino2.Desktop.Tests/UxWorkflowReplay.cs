using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class UxWorkflowReplay
{
    internal static async Task Run(string directory)
    {
        using var output = File.CreateText(Path.Combine(directory, "repeticion-t02-t03-t07-t08.csv"));
        output.AutoFlush = true;
        output.WriteLine("flujo,alcance,interacciones_automatizadas,calculo_ms,estado,detalle");
        var two = TwoStrokeConfiguration.RecoveryExample;
        two = two with
        {
            Speeds = new(6000, 10000, 1000),
            Expansion = two.Expansion with { BellyDiameterM = .09, ConeM = .22 }
        };
        string project = Path.Combine(directory, "t02-2t.json");
        TwoStrokeFiles.Save(project, new(two, null));
        var editor = new TwoStrokeWindow();
        editor.Show();
        try
        {
            await editor.LoadProjectAsync(project);
            var clock = Stopwatch.StartNew();
            ((Button)editor.FindName("CalculateButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var cancel = (Button)editor.FindName("CancelButton");
            while (cancel.IsEnabled && clock.Elapsed < TimeSpan.FromMinutes(5)) await Task.Delay(100);
            var rows = ((DataGrid)editor.FindName("ResultGrid")).Items.Count;
            string status = ((TextBlock)editor.FindName("Status")).Text;
            output.WriteLine(FormattableString.Invariant($"T2,2T 6000–10000 RPM y cámara 90/220 mm,2,{clock.Elapsed.TotalMilliseconds:F2},{(rows == 5 && status.Contains("5/5") ? "completado" : "parcial")},{Quote(status)}"));
            // Reload the saved input before closing so that the scope leaves no dirty test document.
            await editor.LoadProjectAsync(project);
        }
        finally { editor.Close(); }

        var multi = MultiConfiguration.Example(4, ExteriorBoundary.PressureReservoir);
        multi = multi with { Cylinder = multi.Cylinder with { Speeds = new(6000, 10000, 2000) } };
        var multiWindow = new MulticylinderWindow(() => true);
        multiWindow.Show();
        try
        {
            multiWindow.Restore(new(multi));
            var clock = Stopwatch.StartNew();
            await multiWindow.RunEditor();
            var result = multiWindow.Snapshot().CurrentResult;
            string detail = result is null ? "Sin resultado" : string.Join(" / ", result.Points.Select(p =>
                FormattableString.Invariant($"{p.Rpm}: {p.Status} {p.Metrics?.BrakePowerW:F2} W")));
            output.WriteLine(FormattableString.Invariant($"T3,4 cilindros en línea a 6000/8000/10000 RPM,2,{clock.Elapsed.TotalMilliseconds:F2},{(result?.Points.Count == 3 ? "ejecutado" : "parcial")},{Quote(detail)}"));
        }
        finally { multiWindow.Close(); }

        var plan = TwoStrokeStudy.Create(new(two,
            [new(TwoStrokeParameter.TransferRoof, 41, 45, 1), new(TwoStrokeParameter.TransferHeight, 9, 13, 2)],
            new StudyObjective(ObjectiveKind.PeakPower)));
        int refused = plan.Variants.Count(v => !TwoStrokeStudy.Admissible(v.Configuration));
        var studyClock = Stopwatch.StartNew();
        var study = await Task.Run(() => plan.Run(4));
        output.WriteLine(FormattableString.Invariant($"T7,techo/altura de transfers con barrido 6000–10000,,{studyClock.Elapsed.TotalMilliseconds:F2},ejecutado,Evaluadas {study.Evaluations.Count}/{plan.Variants.Count}; inadmisibles detectadas antes de simular {refused}"));
        var baseline = study.Evaluations.FirstOrDefault(e => e.Id == 0)?.Sweep;
        var ranked = study.Evaluations.Select(e => (e.Id, Score: plan.Score(e, baseline).Score)).Where(e => e.Score.HasValue)
            .OrderByDescending(e => e.Score).ToArray();
        if (ranked.Length > 0)
        {
            var best = ranked[0];
            output.WriteLine(FormattableString.Invariant($"T8,ránking de potencia del estudio T7,,,ejecutado,Candidato {best.Id}; {best.Score:F3} W; máximo del barrido"));
        }
        TwoStrokeFiles.SaveStudy(Path.Combine(directory, "t07-estudio-2t.json"), study);
    }

    internal static async Task VerifyRetry(string directory)
    {
        var config = ThermochemicalOptions.EquilibriumExample with { Ducts = null, Speeds = new(3000, 3000, 1) };
        var project = EngineeringProject.Import(new(config, null));
        var reference = project.Find(project.Reference);
        var other = reference with
        {
            Id = Guid.NewGuid(), Name = "Compresión más alta", Color = 1,
            Configuration = config with { Geometry = config.Geometry with { CompressionRatio = 11 } }
        };
        project = project with { Variants = [reference, other], Active = other.Id };
        string path = Path.Combine(directory, "t13-recuperacion.dino2");
        EngineeringProjectFiles.Save(path, project);
        var window = new FourStrokeWindow(() => true);
        window.Show();
        try
        {
            window.LoadFrom(path);
            var cancel = (Button)window.FindName("CancelButton");
            async Task Queue()
            {
                window.RecalculateWorkspace();
                var deadline = Stopwatch.StartNew();
                while (cancel.IsEnabled && deadline.Elapsed < TimeSpan.FromSeconds(40)) await Task.Delay(25);
                if (cancel.IsEnabled) throw new InvalidOperationException("La cola no terminó.");
                window.SaveTo(path);
            }
            await Queue();
            var before = EngineeringProjectFiles.Load(path);
            if (before.Variants.Count(v => before.CurrentResult(v)?.Complete == true) != 2)
                throw new InvalidOperationException("La primera cola no generó sus dos curvas.");
            var cycles = (TextBox)window.FindName("Field_Cycles");
            cycles.Text = "2";
            if (((Button)window.FindName("CalculateButton")).IsEnabled)
                throw new InvalidOperationException("Una numérica inválida permite calcular.");
            cycles.Text = "150";
            var invoked = new TaskCompletionSource();
            var automation = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            automation.Tick += (_, _) =>
            {
                nint dialog = FindWindow(null, "Numérica del proyecto");
                if (dialog == 0) return;
                automation.Stop();
                nint yes = GetDlgItem(dialog, 6);
                PostMessage(yes, 0x00F5, 0, 0);
                invoked.TrySetResult();
            };
            automation.Start();
            window.ShareCurrentNumerics();
            automation.Stop();
            await invoked.Task.WaitAsync(TimeSpan.FromSeconds(5));
            var stopwatch = Stopwatch.StartNew();
            await Queue();
            stopwatch.Stop();
            var after = EngineeringProjectFiles.Load(path);
            if (after.Reference != before.Reference || after.Numerics.Solver.MaximumCycles != 150 ||
                after.Variants.Count(v => after.CurrentResult(v)?.Complete == true) != 2 ||
                after.Variants.Any(v => v.Result?.InputSha256 == before.Find(v.Id).Result?.InputSha256))
                throw new InvalidOperationException("La corrección compartida no volvió a calcular ambas variantes.");
            File.WriteAllLines(Path.Combine(directory, "t13-cola.csv"), [
                "flujo,alcance,interacciones_automatizadas,calculo_ms,estado,detalle",
                FormattableString.Invariant($"T13,corrección de ciclos máximos y recálculo de dos variantes 4T,4,{stopwatch.Elapsed.TotalMilliseconds:F2},completado,La referencia conserva su identidad y se actualizan las dos huellas")
            ]);
            Console.WriteLine("PASS T13 · recálculo real de ambas variantes con nueva numérica compartida");
        }
        finally { window.Close(); }
    }

    internal static async Task VerifyWizard(string directory)
    {
        var window = new FourStrokeWindow(() => true);
        window.Show();
        try
        {
            var interaction = new TaskCompletionSource();
            _ = window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var dialog = Application.Current.Windows.OfType<Window>().Single(w => w.Title == "Nuevo motor 4T");
                try
                {
                    var layout = (StackPanel)dialog.Content;
                    var inputs = layout.Children.OfType<TextBox>().ToArray();
                    string[] values = ["96", "62,1", "12,5", "4000", "10000", "1000"];
                    for (int i = 0; i < inputs.Length; i++) inputs[i].Text = values[i];
                    layout.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().First()
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    interaction.TrySetResult();
                }
                catch (Exception error) { interaction.TrySetException(error); dialog.Close(); }
            }));
            window.CreateWorkshopProject();
            await interaction.Task;
            string path = Path.Combine(directory, "t01-desde-asistente.dino2");
            window.SaveTo(path);
            var project = EngineeringProjectFiles.Load(path);
            var variant = project.Find(project.Active);
            var config = project.Effective(variant);
            if (config.Geometry is not { BoreM: .096, StrokeM: .0621, CompressionRatio: 12.5 } ||
                !config.Speeds.Values().SequenceEqual(Enumerable.Range(4, 7).Select(k => k * 1000)))
                throw new InvalidOperationException("El asistente no persistió la geometría y el barrido pedidos.");
            ((TextBox)window.FindName("Field_Bore")).Text = "97";
            var shortcut = window.Shortcuts.Single(b => b.Key == System.Windows.Input.Key.S &&
                b.Modifiers == System.Windows.Input.ModifierKeys.Control);
            ((System.Windows.Input.RoutedCommand)shortcut.Command).Execute(null, window);
            project = EngineeringProjectFiles.Load(path);
            if (project.Effective(project.Find(project.Active)).Geometry.BoreM != .097)
                throw new InvalidOperationException("Ctrl+S no actualizó el mismo proyecto.");
            File.WriteAllText(Path.Combine(directory, "t01-asistente-cmd.txt"),
                "PASS T1 · asistente 4T con seis entradas y Ctrl+S al mismo archivo; el intervalo 4000–10000 se guardó sin redondeo.");
            Console.WriteLine("PASS T1 · asistente y guardado rápido");
        }
        finally { window.Close(); }
    }

    internal static async Task ExportFixtureReport(string directory)
    {
        string source = Path.Combine(directory, "final-smoke", "comparacion-escapes.dino2");
        var project = EngineeringProjectFiles.Load(source);
        var window = new FourStrokeWindow(() => true);
        window.Show();
        try
        {
            window.LoadFrom(source);
            ((TabControl)window.FindName("AnalysisTabs")).SelectedItem = window.FindName("WorkshopTab");
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
            var render = typeof(FourStrokeWindow).GetMethod("RenderWorkshopCurves",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (render?.Invoke(window, null) is not byte[] { Length: > 0 } png)
                throw new InvalidOperationException("La curva no pudo exportarse al informe.");
            string output = Path.Combine(directory, "informe-motor-autocontenido.html");
            EngineeringReport.Export(output, project, png);
            string contents = File.ReadAllText(output);
            if (!contents.Contains("data:image/png;base64,") || !contents.Contains("Escape largo"))
                throw new InvalidOperationException("Informe sin curva o sin variantes.");
            Console.WriteLine("PASS T12 · informe con curva PNG autocontenida, configuraciones y diagnósticos");
        }
        finally { window.Close(); }
    }

    internal static async Task VerifyLongReopen(string directory, string legacyPath)
    {
        var window = new FourStrokeWindow(() => true);
        window.Show();
        try
        {
            window.LoadFrom(legacyPath);
            await window.SimulateAsync();
            var first = window.CurrentResult;
            if (first?.Complete != true || first.Points.Count != 7)
                throw new InvalidOperationException("El barrido histórico no publicó los siete regímenes esperados.");
            string archive = Path.Combine(directory, "t01-450cc-con-curvas.dino2");
            window.SaveTo(archive);
            var stopwatch = Stopwatch.StartNew();
            window.LoadFrom(archive);
            stopwatch.Stop();
            var repeat = window.CurrentResult;
            if (repeat?.Points.Select(p => (p.Rpm, p.BrakePowerW, p.PeakPressurePa))
                .SequenceEqual(first.Points.Select(p => (p.Rpm, p.BrakePowerW, p.PeakPressurePa))) != true)
                throw new InvalidOperationException("La reapertura cambió regímenes o resultados físicos.");
            File.WriteAllLines(Path.Combine(directory, "t11-reapertura-450cc.csv"), [
                "regimenes,archivo_bytes,calculo_ms,reapertura_ms,paridad",
                FormattableString.Invariant($"7,{new FileInfo(archive).Length},{first.ElapsedMilliseconds:F3},{stopwatch.Elapsed.TotalMilliseconds:F3},exacta")
            ]);
            Console.WriteLine("PASS T11 · barrido histórico de siete regímenes reabierto con potencia y presión idénticas");
        }
        finally { window.Close(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint FindWindow(string? className, string title);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetDlgItem(nint dialog, int id);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessage(nint handle, uint message, nint wParam, nint lParam);

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"").ReplaceLineEndings(" ") + "\"";
}
