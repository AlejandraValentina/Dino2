using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;

namespace Dino2.Desktop.Tests;

internal static class TwoStrokeOptimizerSmoke
{
    internal static async Task Artifacts(string output, string checkpointPath)
    {
        Directory.CreateDirectory(Path.GetFullPath(output));
        var window = new TwoStrokeWindow() { Width = 1380, Height = 920 };
        window.Show();
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        try
        {
            var panel = (TwoStrokeStudyPanel)((ContentControl)window.FindName("StudyHost")).Content;
            ((TabControl)window.FindName("Analysis")).SelectedItem = window.FindName("TwoStrokeStudyTab");
            panel.Children.OfType<TabControl>().Single().SelectedIndex = 5;
            var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
            Capture(window, Path.Combine(output, "optimizador-2t-plan.png"));
            var axes = new[] { new TwoStrokeAxis(TwoStrokeParameter.StingerLength, 120, 140, 20) };
            var objectives = new[] { new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.PeakPower), new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass) };
            await panel.ResumeParetoForTest(basis, axes, objectives, checkpointPath);
            panel.ExportParetoTo(Path.Combine(output, "pareto-2t.csv"));
            Capture(window, Path.Combine(output, "optimizador-2t-frente.png"));
            panel.SelectParetoCandidateForTest(1);
            panel.ApplyForTest();
            var expected = TwoStrokeStudy.Create(new(basis, axes, new(ObjectiveKind.PeakPower))).Variants[1].Configuration;
            if (window.WorkspaceSnapshot().Original != basis || window.WorkspaceSnapshot().Current != expected)
                throw new Exception("Aplicación del checkpoint restaurado no preservó A o no cambió B.");
            Capture(window, Path.Combine(output, "optimizador-2t-variante-b.png"));
            Console.WriteLine("2T_PARETO_ARTIFACTS=PASS reopened-checkpoint=1 csv=1 screenshot=1");
        }
        finally { window.Close(); }
    }

    internal static async Task Run(string output)
    {
        Directory.CreateDirectory(Path.GetFullPath(output));
        var window = new TwoStrokeWindow() { Width = 1380, Height = 920 };
        window.Show();
        await window.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        try
        {
            var panel = (TwoStrokeStudyPanel)((ContentControl)window.FindName("StudyHost")).Content;
            var tabs = panel.Children.OfType<TabControl>().Single();
            if (!tabs.Items.Cast<TabItem>().Any(tab => Equals(tab.Header, "Optimizador Pareto")) ||
                !tabs.Items.Cast<TabItem>().Any(tab => Equals(tab.Header, "Frente Pareto")))
                throw new Exception("El optimizador Pareto no está integrado en Estudios 2T.");
            ((TabControl)window.FindName("Analysis")).SelectedItem = window.FindName("TwoStrokeStudyTab");
            Capture(window, Path.Combine(output, "optimizador-2t-plan.png"));
            var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
            var checkpoint = Path.Combine(output, "desktop-pareto-checkpoint.json");
            await panel.RunParetoForTest(basis, [new(TwoStrokeParameter.StingerLength, 120, 140, 20)],
                [new(TwoStrokeDesignObjectiveKind.PeakPower), new(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass)], checkpoint);
            if (!File.Exists(checkpoint)) throw new Exception("La búsqueda Desktop no guardó checkpoint.");
            panel.SelectParetoCandidateForTest(1);
            await panel.VerifyForTest();
            panel.ApplyForTest();
            var expected = TwoStrokeStudy.Create(new(basis, [new(TwoStrokeParameter.StingerLength, 120, 140, 20)], new(ObjectiveKind.PeakPower))).Variants[1].Configuration;
            if (window.WorkspaceSnapshot().Original != basis || window.WorkspaceSnapshot().Current != expected)
                throw new Exception("Aplicación de candidato Desktop no preservó A o no modificó B.");
            Capture(window, Path.Combine(output, "optimizador-2t-variante-b.png"));
            Console.WriteLine("2T_PARETO_DESKTOP=PASS campaign=run,checkpoint,compare,apply-as-B");
        }
        finally { window.Close(); }
    }

    private static void Capture(FrameworkElement target, string path)
    {
        target.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)target.ActualWidth, (int)target.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(target);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
}
