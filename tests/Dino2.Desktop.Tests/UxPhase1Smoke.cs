using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class UxPhase1Smoke
{
    internal static async Task Run(string output)
    {
        using var trace = File.CreateText(Path.Combine(output, "flujos-verificados.csv"));
        trace.AutoFlush = true;
        trace.WriteLine("flujo,alcance,interacciones_automatizadas,calculo_ms,restauracion_ms,estado,detalle");
        var window = new FourStrokeWindow(() => true) { Width = 1350, Height = 880 };
        window.Show();
        try
        {
            var basis = ThermochemicalOptions.EquilibriumExample with
            {
                Speeds = new(3000, 3000, 1),
                Ducts = GasPath.RecoveryExample,
                Solver = new(.3, 2e-7, 1e-6, 100)
            };
            var source = EngineeringProject.Import(new(basis, null));
            string path = Path.Combine(output, "comparacion-escapes.dino2");
            EngineeringProjectFiles.Save(path, source);
            window.LoadFrom(path);
            var baseId = source.Active;
            await window.SimulateAsync();
            Check(window.CurrentResult?.Complete == true, "reference 3000 RPM");
            double calculation = window.CurrentResult!.ElapsedMilliseconds;
            var first = window.CurrentResult;
            var wavePoint = first.Points.Single();
            string field = Path.Combine(output, "campo-3000.json");
            PressureFieldFiles.Save(field, PressureFieldFiles.Create(first.Configuration, wavePoint, first.Provenance));
            window.SaveTo(path);
            var combinations = EngineeringProjectFiles.Load(path);
            Check(combinations.CurrentResult(combinations.Find(baseId)) is { Complete: true }, "base result persists with provenance");

            foreach (var (name, length) in new[] { ("Escape corto", 800), ("Escape largo", 900) })
            {
                await InvokeDialogAsync(window, "Duplicar variante", () => window.DuplicateVariant(baseId), name);
                ((TextBox)window.FindName("Field_ExhaustDuctLength")).Text = length.ToString(CultureInfo.CurrentCulture);
                await window.SimulateAsync();
                Check(window.CurrentResult?.Complete == true, name);
                calculation += window.CurrentResult!.ElapsedMilliseconds;
                window.SaveTo(path);
            }
            var saved = EngineeringProjectFiles.Load(path);
            Check(saved.Variants.Count == 3 && saved.Variants.Select(v => v.Color).Distinct().Count() == 3 &&
                saved.Variants.All(v => saved.CurrentResult(v)?.Complete == true), "three active variants and three exactly linked curves");
            Check(saved.CurrentResult(saved.Find(baseId))!.Points[0].BrakePowerW == first.Points[0].BrakePowerW,
                "workspace round trip preserves exact power");
            trace.WriteLine(FormattableString.Invariant($"T5,tres escapes 4T a 3000 RPM,9,{calculation:F3},,completado,Curvas y diferencias de tres variantes"));
            var attached = EngineeringAttachment.From(field, EngineeringAttachmentKind.PressureField, baseId,
                EngineeringProjectFiles.Fingerprint(basis));
            saved = saved with { Attachments = [attached], Display = saved.Display with { SelectedRpm = 3000, SelectedAngle = 120 } };
            EngineeringProjectFiles.Save(path, saved);

            var timer = Stopwatch.StartNew();
            window.LoadFrom(path);
            timer.Stop();
            Check(window.CurrentResult?.Complete == true && Equals(((ComboBox)window.FindName("TraceRpm")).SelectedItem, 3000),
                "reopens without recalculation, retaining selected RPM");
            trace.WriteLine(FormattableString.Invariant($"T11,reapertura del contenedor con resultados,2,0,{timer.Elapsed.TotalMilliseconds:F3},completado,Sin nueva simulación"));
            var archive = PressureFieldFiles.Load(field);
            Check(archive.Frames.Count == wavePoint.DuctPressure!.Count && archive.Rpm == 3000, "linked pressure archive is exact");
            window.OpenWorkshopPressure(attached);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var view = (DuctPressureView)window.FindName("DuctPressure");
            Check(view.FrameCount >= 2, "opens linked wave field inside the 4T module");
            Capture(window, Path.Combine(output, "T10-ondas-vinculadas.png"), 96);
            trace.WriteLine("T10,apertura del campo vinculado 4T a 3000 RPM,1,0,,completado,Campo de último ciclo");

            ((TabControl)window.FindName("AnalysisTabs")).SelectedItem = window.FindName("WorkshopTab");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Capture(window, Path.Combine(output, "T05-tres-variantes-96dpi.png"), 96);
            window.Width = 900;
            window.Height = 620;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Capture(window, Path.Combine(output, "T05-tres-variantes-144dpi.png"), 144);
            string report = Path.Combine(output, "informe-motor.html");
            EngineeringReport.Export(report, saved, null);
            Check(File.ReadAllText(report).Contains("Escape largo") && File.ReadAllText(report).Contains("Balance masa"),
                "engineering report includes configuration, provenance and diagnostics");
            trace.WriteLine("T12,informe reproducible HTML desde el proyecto,1,0,,automatizado,Incluye configuraciones y diferencias");

            var before = Stopwatch.StartNew();
            await window.CheckResolutionAsync(3000);
            before.Stop();
            if (window.Resolution is { } check)
            {
                bool shows = check.BrakePowerW.AboveObservedVariation;
                trace.WriteLine(FormattableString.Invariant($"T9,contraste 4T de los escapes a 3000 RPM,1,{before.Elapsed.TotalMilliseconds:F3},,completado,banda={check.BrakePowerW.ObservedEnvelope:F6} W supera={shows}"));
            }
            else
                trace.WriteLine(FormattableString.Invariant($"T9,contraste 4T de los escapes a 3000 RPM,1,{before.Elapsed.TotalMilliseconds:F3},,sin banda,{Q(((TextBlock)window.FindName("ResolutionText")).Text)}"));
            var variant = saved.Find(saved.Active);
            var newNumerics = saved.Numerics with { Solver = saved.Numerics.Solver with { MaximumCycles = 150 } };
            var updated = saved with { Numerics = newNumerics };
            Check(updated.Variants.All(v => updated.CurrentResult(v) is null && v.Result is not null), "numerical changes keep old results as history");
            var invalidRpm = (TextBox)window.FindName("Field_RpmEnd");
            invalidRpm.Text = "12000";
            Check(!((Button)window.FindName("CalculateButton")).IsEnabled && FieldValidation.GetIsInvalid(invalidRpm),
                "invalid RPM blocked without deleting A");
            Check(FieldValidation.GetMessage(invalidRpm) is not null &&
                FieldValidation.ErrorLabel(invalidRpm).Visibility == Visibility.Visible &&
                FieldValidation.ErrorLabel(invalidRpm).Text == FieldValidation.GetMessage(invalidRpm),
                "the blocking flow shows an inline actionable label on the field");
            invalidRpm.Text = "3000";
            Check(((Button)window.FindName("CalculateButton")).IsEnabled, "correction enables retry");
            Check(FieldValidation.ErrorLabel(invalidRpm).Visibility == Visibility.Collapsed,
                "correcting the field hides the inline label");
            Check(updated.Replace(variant with { NumericalOverride = true }).CurrentResult(variant with { NumericalOverride = true }) is not null,
                "explicit numerical override preserves equivalent result");
            trace.WriteLine("T13,RPM inválida y revisión de numérica común,4,0,,parcial,Preserva historial y permite reintento");

            string corrupted = Path.Combine(output, "corrupcion-controlada.dino2");
            File.Copy(path, corrupted, overwrite: true);
            using (var zip = ZipFile.Open(corrupted, ZipArchiveMode.Update))
            {
                zip.GetEntry("project.sha256")!.Delete();
                using var writer = new StreamWriter(zip.CreateEntry("project.sha256").Open());
                writer.Write(new string('0', 64));
            }
            var prior = window.CurrentResult;
            try { window.LoadFrom(corrupted); throw new InvalidOperationException("Corruption accepted"); }
            catch (InvalidDataException) { }
            Check(ReferenceEquals(window.CurrentResult, prior), "corrupted project does not replace current view");
            Console.WriteLine("PASS phase 1 · three variants, exact persistence, shared numerics, pressure archive and corruption rejection");
        }
        finally { window.Close(); }

        var two = TwoStrokeConfiguration.RecoveryExample with { Speeds = new(5000, 5000, 1) };
        using (var faces = new TransferEditorScope(two)) two = two with { IndependentTransfers = faces.Paths };
        var study = TwoStrokeStudy.Create(new(two, [new(TwoStrokeParameter.TransferLength1, 120, 130, 10)], new(ObjectiveKind.PeakPower)));
        var studyClock = Stopwatch.StartNew();
        var run = await Task.Run(() => study.Run(2));
        studyClock.Stop();
        string statuses = string.Join(" / ", run.Evaluations.Select(e => $"{e.Id}={e.Status}"));
        trace.WriteLine(FormattableString.Invariant($"T6,transfer 1D rama 1 de 120 a 130 mm,3,{studyClock.Elapsed.TotalMilliseconds:F3},,{(run.Evaluations.All(e => e.Status == StudyStatus.Completed) ? "completado" : "parcial")},{Q(statuses)}"));
        TwoStrokeFiles.SaveStudy(Path.Combine(output, "estudio-transfer-longitud.json"), run);
        Console.WriteLine("PASS T6 · estudio ejecutado · " + statuses);
    }

    private sealed class TransferEditorScope(TwoStrokeConfiguration c) : IDisposable
    {
        private readonly TransferFaceEditorWindow editor = new(c);
        public TransferDuctSet Paths => editor.BuildCandidate();
        public void Dispose() => editor.Close();
    }

    private static async Task InvokeDialogAsync(Window owner, string title, Action action, string name)
    {
        var invoked = new TaskCompletionSource();
        _ = owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            try
            {
                var dialog = Application.Current.Windows.OfType<Window>().Single(w => w.Title == title);
                var panel = (StackPanel)dialog.Content;
                panel.Children.OfType<TextBox>().Single().Text = name;
                var accept = panel.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().First();
                accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                invoked.SetResult();
            }
            catch (Exception error)
            {
                Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.Title == title)?.Close();
                invoked.SetException(error);
            }
        }));
        action();
        await invoked.Task;
    }

    private static void Capture(Window window, string path, int dpi)
    {
        window.UpdateLayout();
        var source = (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)(source.ActualWidth * dpi / 96), (int)(source.ActualHeight * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var graphics = visual.RenderOpen())
        {
            var area = new Rect(0, 0, source.ActualWidth, source.ActualHeight);
            graphics.DrawRectangle(window.Background ?? Brushes.White, null, area);
            graphics.DrawRectangle(new VisualBrush(source), null, area);
        }
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        png.Save(stream);
    }

    private static string Q(string text) => "\"" + text.Replace("\"", "\"\"").ReplaceLineEndings(" ") + "\"";
    private static void Check(bool passed, string detail)
    {
        if (!passed) throw new InvalidOperationException(detail);
    }
}
