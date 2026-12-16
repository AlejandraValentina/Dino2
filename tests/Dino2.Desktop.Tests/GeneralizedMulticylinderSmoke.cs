using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class GeneralizedMulticylinderSmoke
{
    internal static async Task Run(string output)
    {
        Directory.CreateDirectory(output);
        var window = new GeneralizedMulticylinderWindow { Width = 1366, Height = 768 };
        T Find<T>(string name) where T : class => (T)window.FindName(name);
        void Click(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Find<Button>(name)));
        void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("Generalized multicylinder Desktop: " + label);
            Console.WriteLine("PASS generalized multicylinder Desktop " + label);
        }
        window.Show();
        try
        {
            UxPreferences.Current.SetAdvancedMode(true);
            Find<ComboBox>("TemplateBox").SelectedIndex = 4;
            Click("CreateTemplateButton");
            Click("VerifyButton");
            Check(Find<TextBlock>("StatusText").Text.StartsWith("Modelo válido", StringComparison.Ordinal), "verifica la arquitectura y las conexiones antes de simular");
            Find<ComboBox>("ScopeBox").SelectedIndex = 1;
            Find<ComboBox>("TargetBox").SelectedItem = "B1";
            Find<TextBox>("BoreBox").Text = "82";
            Click("ApplyGeometryButton");
            Find<ComboBox>("CylinderSelector").SelectedIndex = 0;
            Find<ComboBox>("ExhaustAssignmentBox").SelectedItem = "exhaust-B2";
            Click("ApplyConnectionsButton");
            var v12Path = Path.Combine(output, "desktop-v12.d4m");
            Find<Button>("RunButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Find<Button>("RunButton")));
            await window.CurrentRunTask!;
            await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Find<TabControl>("Pages").SelectedIndex = 0;
            Capture(window, Path.Combine(output, "generalized-v12-1366x768.png"));
            var v12SavedResult = Find<DataGrid>("ResultGrid").Items.Count;
            window.SaveProjectToPath(v12Path);
            Check(File.Exists(v12Path) && v12SavedResult == 12, "crea y simula V12 desde la ventana con resultados individuales");
            var v12Project = GeneralizedFourStrokeFiles.Load(v12Path);
            var v12Point = v12Project.LastResult!.Points.Single();
            Console.WriteLine($"RESULT Desktop V12: status={v12Point.Status}; cycles={v12Point.Cycles}; periodic={v12Point.PeriodicError:G9}; powerW={v12Point.Metrics?.BrakePowerW:G9}; torqueNm={v12Point.Metrics?.BrakeTorqueNm:G9}; cells={v12Point.CellEvaluations}; steps={v12Point.AcceptedSteps}/{v12Point.RejectedSteps}; ms={v12Point.ElapsedMilliseconds:F0}");
            Check(v12Project.Current.Architecture.Count == 12 && v12Project.Current.Architecture.Layout == Dino2.Core.Multicylinder.GeneralizedLayout.Vee &&
                v12Project.Current.Architecture.Cylinders.Where(c => c.BankId == "B1").All(c => Math.Abs(c.BoreM - .082) < 1e-12) &&
                v12Project.LastResult is { } savedV12 && savedV12.Points.Single().Status == Dino2.Core.Multicylinder.MultiStatus.Converged &&
                savedV12.Points.Single().Cycle.Count > 100 && savedV12.Points.Single().Cylinders.All(c => c.Trace.Count > 100),
                "proyecto V12 guarda geometría editada, red y resultados convergidos");
            window.OpenProjectFromPath(v12Path);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 12 && Find<DataGrid>("CylinderGrid").Items.Count == 12,
                "reabre V12 con arquitectura y resultados individuales");

            window.Width = 1920; window.Height = 1080;
            Find<ComboBox>("TemplateBox").SelectedIndex = 6;
            Click("CreateTemplateButton");
            Find<Button>("RunButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent, Find<Button>("RunButton")));
            await window.CurrentRunTask!;
            Find<TabControl>("Pages").SelectedIndex = 0;
            Capture(window, Path.Combine(output, "generalized-w12-1920x1080.png"));
            Find<TabControl>("Pages").SelectedIndex = 1;
            Capture(window, Path.Combine(output, "generalized-w12-results-1920x1080.png"));
            var w12Path = Path.Combine(output, "desktop-w12.d4m");
            window.SaveProjectToPath(w12Path);
            var w12Project = GeneralizedFourStrokeFiles.Load(w12Path);
            var w12Point = w12Project.LastResult!.Points.Single();
            Console.WriteLine($"RESULT Desktop W12: status={w12Point.Status}; cycles={w12Point.Cycles}; periodic={w12Point.PeriodicError:G9}; powerW={w12Point.Metrics?.BrakePowerW:G9}; torqueNm={w12Point.Metrics?.BrakeTorqueNm:G9}; cells={w12Point.CellEvaluations}; steps={w12Point.AcceptedSteps}/{w12Point.RejectedSteps}; ms={w12Point.ElapsedMilliseconds:F0}");
            Check(w12Project.Current.Architecture.Count == 12 && w12Project.Current.Architecture.Layout == Dino2.Core.Multicylinder.GeneralizedLayout.W &&
                w12Project.LastResult?.Points.Single().Status == Dino2.Core.Multicylinder.MultiStatus.Converged,
                "crea, simula y guarda W12 de cuatro filas");
            window.OpenProjectFromPath(w12Path);
            Check(Find<DataGrid>("ResultGrid").Items.Count == 12 && Find<DataGrid>("CylinderGrid").Items.Count == 12,
                "reabre W12 con resultados individuales");

            Find<ComboBox>("TemplateBox").SelectedIndex = 7;
            Click("CreateTemplateButton");
            Check(Find<DataGrid>("CrankPinGrid").Items.Count == 6, "presenta los seis tiros split-pin y doce cilindros asociados");
            Find<TextBox>("SplitAngleBox").Text = "10";
            Find<TextBox>("SplitAxialBox").Text = "24";
            Click("ApplyCrankGeometryButton");
            var splitPath = Path.Combine(output, "desktop-w12-split-config.d4m");
            window.SaveProjectToPath(splitPath);
            var splitProject = GeneralizedFourStrokeFiles.Load(splitPath);
            Check(Math.Abs(splitProject.Current.Architecture.SplitPinOffsetDeg - 10) < 1e-10 &&
                splitProject.Current.Architecture.CrankPins.All(p =>
                    Math.Abs(Math.Abs(p.Journals[1].AngularOffsetDeg - p.Journals[0].AngularOffsetDeg) - 10) < 1e-10 &&
                    Math.Abs(Math.Abs(p.Journals[1].AxialOffsetM - p.Journals[0].AxialOffsetM) - .024) < 1e-12),
                "edita y persiste split angular y estación axial de todos los tiros");
            Find<TabControl>("Pages").SelectedIndex = 2;
            Capture(window, Path.Combine(output, "generalized-w12-split-advanced-1920x1080.png"));
            Console.WriteLine("Capturas y proyectos reales guardados en " + output);
        }
        finally { window.Close(); }
    }

    private static void Capture(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)element.ActualWidth, (int)element.ActualHeight,
            96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
}
