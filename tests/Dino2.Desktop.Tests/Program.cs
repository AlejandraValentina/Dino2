using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--product-1.0", var productOutput]) return RunWpf(productOutput, ProductReleaseSmoke.Run);
        if (args is ["--design-tools-1.1", var designOutput]) return RunWpf(designOutput, DesignToolsSmoke.Run);
        if (args is ["--portable-1.3", var portableOutput]) return RunWpf(portableOutput, async output =>
        {
            await DesignToolsSmoke.Run(output);
            await DesignToolsSmoke.SimulatePortable(output);
        });
        if (args is ["--ux-phase2", var workspace2]) return RunWpf(workspace2, Phase2Smoke.Run);
        if (args is ["--generalized-multicylinder", var generalizedOutput]) return RunWpf(generalizedOutput, GeneralizedMulticylinderSmoke.Run);
        if (args is ["--supercharging-desktop", var superOutput]) return RunWpf(superOutput, SuperchargingDesktopSmoke.Run);
        if (args is ["--turbo-desktop", var turboOutput]) return RunWpf(turboOutput, SuperchargingDesktopSmoke.RunTurbo);
        if (args is ["--2t-optimizer", var optimizerOutput]) return RunWpf(optimizerOutput, TwoStrokeOptimizerSmoke.Run);
        if (args is ["--2t-optimizer-artifacts", var artifactOutput, var checkpoint]) return RunWpf(artifactOutput, output => TwoStrokeOptimizerSmoke.Artifacts(output, Path.GetFullPath(checkpoint)));
        if (args is ["--ux-heat-map", var heatOutput, var heatStudy])
            return RunWpf(heatOutput, output => Phase2Smoke.VerifyHeatMap(output, heatStudy));
        if (args is ["--ux-original-study", var originalOutput, var originalStudy])
            return RunWpf(originalOutput, output => Phase2Smoke.VerifyOriginalStudy(output, originalStudy));
        if (args is ["--display-units"]) return DisplayUnitsSmoke.Run();
        if (args is ["--options-rejection"]) { ScientificOptionsRejectionSmoke.Run(); return 0; }
        if (args is ["--ui-polish", var polishOutput]) return RunWpf(polishOutput, output => { UiPolishSmoke.Run(output); return Task.CompletedTask; });
        if (args is ["--shell-smoke", var smokeOutput]) return RunWpf(smokeOutput, ShellSmoke.Run);
        if (args is ["--calibration-smoke", var calibrationOutput]) return RunWpf(calibrationOutput, CalibrationSmoke.Run);
        if (args is ["--ux-phase0", var uxOutput]) return RunWpf(uxOutput, UxPhase0Smoke.Run);
        if (args is ["--ux-phase1", var workspaceOutput]) return RunWpf(workspaceOutput, UxPhase1Smoke.Run);
        if (args is ["--ux-replay", var replayOutput]) return RunWpf(replayOutput, UxWorkflowReplay.Run);
        if (args is ["--ux-retry", var retryOutput]) return RunWpf(retryOutput, UxWorkflowReplay.VerifyRetry);
        if (args is ["--ux-wizard", var wizardOutput]) return RunWpf(wizardOutput, UxWorkflowReplay.VerifyWizard);
        if (args is ["--wizard-smoke", var wizardSmokeOutput]) return RunWpf(wizardSmokeOutput, output => { WizardSmoke.Run(output); return Task.CompletedTask; });
        if (args is ["--ux-report", var reportOutput]) return RunWpf(reportOutput, UxWorkflowReplay.ExportFixtureReport);
        if (args is ["--ux-long-reopen", var longOutput, var legacy4t])
            return RunWpf(longOutput, output => UxWorkflowReplay.VerifyLongReopen(output, legacy4t));
        if (args is ["--capture-4t", var captureOutput]) return CaptureFourStroke(captureOutput);
        if (args is ["--four-stroke-smoke", var fourStrokeOutput])
            return RunWpf(fourStrokeOutput, output => FourStrokeSmoke.Run(output));
        if (args is ["--reference-smoke", var referenceOutput]) return FourStrokeReferenceSmoke.Run(referenceOutput);
        if (args is ["--4t-design-smoke", var fourStrokeDesignOutput]) return RunWpf(fourStrokeDesignOutput, FourStrokeSmoke.PhysicalDefaults);
        if (args is ["--cycle-smoke", var cycleOutput]) return CycleVisualizationSmoke.Run(cycleOutput);
        if (args is ["--historical-stage13", var fixtures]) return HistoricalStage13.Run(fixtures);
        if (args is ["--ux131-captures", var ux131Output]) return RunWpf(ux131Output, Ux131Captures.Run);
        if (args is ["--ux131-accept", var uxAccOutput]) return RunWpf(uxAccOutput, Ux131Captures.Acceptance);
        string output = Path.GetFullPath(args.Length > 0 ? args[0] : "artifacts/verification");
        Directory.CreateDirectory(output);
        int exit = 1;
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Dino2.Desktop;component/Styles.xaml", UriKind.Relative)
        });
        var window = new MainWindow();
        void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            Console.WriteLine("PASS " + message);
        }
        TextBox Input(int index) => (TextBox)window.FindName("Input" + index);
        Button calculate = (Button)window.FindName("CalculateButton");
        void Calculate() => calculate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Screenshot(string name)
        {
            window.UpdateLayout();
            var content = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
                dc.DrawRectangle(window.Background, null, bounds);
                dc.DrawRectangle(new VisualBrush(content), null, bounds);
            }
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(output, name));
            encoder.Save(stream);
        }
        window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
        {
            try
            {
                Calculate();
                Assert(window.Result?.Points.Count == 11, "Window calculates default RPM sweep");
                Assert(((DataGrid)window.FindName("ResultsTable")).Items.Count == 11, "RPM grid receives results");
                Screenshot("desktop-default.png");
                var tabs = (TabControl)window.FindName("ResultTabs");
                tabs.SelectedIndex = 1;
                Screenshot("desktop-rpm-table.png");
                tabs.SelectedIndex = 2;
                Screenshot("desktop-states.png");
                tabs.SelectedIndex = 0;
                double original = window.Result!.WorkJ;
                Input(0).Text = "90,0";
                Assert(window.Result is null && !((Button)window.FindName("ExportButton")).IsEnabled,
                    "Editing removes previous results and disables export");
                Calculate();
                Assert(window.Result!.WorkJ > original, "Decimal comma and geometry affect the physical calculation");
                string path = Path.Combine(output, "ui-roundtrip.json");
                window.SaveTo(path);
                double expected = window.Result.WorkJ;
                Input(0).Text = "70";
                window.LoadFrom(path);
                Assert(window.Result is null, "Opening configuration requests recalculation");
                Calculate();
                Assert(Math.Abs(window.Result!.WorkJ - expected) < 1e-10, "Save/open reproduces result");
                Input(8).Text = "1000.5";
                Calculate();
                Assert(window.Result is null && ((TextBlock)window.FindName("Status")).Text.StartsWith("No se completó"),
                    "Fractional RPM rejected visibly without crashing");
                window.LoadFrom(path);
                Input(0).Text = "NaN";
                Calculate();
                Assert(window.Result is null, "Nonfinite editor input rejected");
                window.LoadFrom(path);
                File.WriteAllText(Path.Combine(output, "bad.json"), "{}");
                try { window.LoadFrom(Path.Combine(output, "bad.json")); }
                catch (System.Text.Json.JsonException) { }
                Calculate();
                Assert(Math.Abs(window.Result!.WorkJ - expected) < 1e-10, "Failed load preserves current configuration");
                window.Width = 960;
                window.Height = 680;
                Screenshot("desktop-minimum.png");
                window.Width = 1200;
                window.Height = 850;
                Input(5).Text = "0";
                Input(9).Text = "1000";
                Calculate();
                Assert(window.Result!.Points.Count == 1 && window.Result.WorkJ == 0, "Zero heat and single RPM render safely");
                Screenshot("desktop-zero-single.png");
                window.LoadFrom(path);
                Calculate();
                ResultCsv.Save(Path.Combine(output, "ui-results.csv"), window.Result!);
                window.SaveTo(path); // clean state avoids a close prompt
                await FourStrokeSmoke.Run(output);
                await FourStrokeSmoke.PhysicalDefaults(output);
                await StudySmoke.Run(output);
                await DesktopAuditSmoke.Run(output);
                await MultiDesktopSmoke.Run(output);
                await MultiTwoStrokeSmoke.Run(output);
                await CalibrationSmoke.Run(output);
                await ShellSmoke.Run(output);
                UiPolishSmoke.Run(output);
                ScientificOptionsRejectionSmoke.Run();
                Console.WriteLine("Desktop smoke checks passed; images in " + output);
                exit = 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); }
            finally { app.Shutdown(); }
        }));
        app.Run(window);
        return exit;
    }

    private static int RunWpf(string output, Func<string, Task> run)
    {
        Directory.CreateDirectory(Path.GetFullPath(output));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Dino2.Desktop;component/Styles.xaml", UriKind.Relative)
        });
        int exit = 1;
        app.Startup += async (_, _) =>
        {
            try
            {
                await run(Path.GetFullPath(output));
                exit = 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); }
            finally { app.Shutdown(); }
        };
        app.Run();
        return exit;
    }

    private static int CaptureFourStroke(string output)
    {
        Directory.CreateDirectory(Path.GetFullPath(output));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/Dino2.Desktop;component/Styles.xaml", UriKind.Relative)
        });
        int exit = 1;
        app.Startup += (_, _) =>
        {
            var window = new FourStrokeWindow(() => true);
            window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
            {
                try
                {
                    Capture(window, output, "4t-default.png");
                    var tabs = (TabControl)window.FindName("ParameterTabs");
                    tabs.SelectedItem = window.FindName("AdvancedModelTab");
                    Capture(window, output, "4t-advanced-settings.png");
                    window.Width = 810; window.Height = 520;
                    tabs.SelectedIndex = 0;
                    Capture(window, output, "4t-compact.png");
                    window.Width = 1350; window.Height = 900;
                    ((Button)window.FindName("ExampleButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    ((TextBox)window.FindName("Field_RpmStart")).Text = "2000";
                    ((TextBox)window.FindName("Field_RpmEnd")).Text = "4000";
                    ((TextBox)window.FindName("Field_RpmStep")).Text = "1000";
                    await window.SimulateAsync();
                    window.KeepOriginal();
                    Capture(window, output, "4t-reference-a-active.png");
                    Console.WriteLine("Captured 4T default, advanced settings, compact layout and active A reference in " + Path.GetFullPath(output));
                    exit = 0;
                }
                catch (Exception e) { Console.Error.WriteLine(e); }
                finally { window.Close(); app.Shutdown(); }
            }));
            app.MainWindow = window;
            window.Show();
        };
        app.Run();
        return exit;

        static void Capture(Window window, string directory, string name)
        {
            window.UpdateLayout();
            var content = (FrameworkElement)window.Content;
            var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
                dc.DrawRectangle(window.Background, null, bounds);
                dc.DrawRectangle(new VisualBrush(content), null, bounds);
            }
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(directory, name)); encoder.Save(stream);
        }
    }
}
