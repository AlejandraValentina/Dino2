using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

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
            var pages = panel.Children.OfType<TabControl>().Single();
            var next = panel.Children.OfType<WrapPanel>().SelectMany(wrap => wrap.Children.OfType<Button>())
                .Single(button => AutomationProperties.GetName(button) == "Siguiente paso del asistente de optimización");
            var previous = panel.Children.OfType<WrapPanel>().SelectMany(wrap => wrap.Children.OfType<Button>())
                .Single(button => AutomationProperties.GetName(button) == "Paso anterior del asistente de optimización");
            var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
            for (int step = 1; step <= 4; step++) next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (pages.SelectedIndex != 5) throw new Exception("El asistente no navega desde motor a ejecución.");
            Capture(window, Path.Combine(output, "optimizador-2t-plan.png"));
            int[] expectedPages = [6, 1, 5];
            foreach (int expectedPage in expectedPages)
            {
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (pages.SelectedIndex != expectedPage) throw new Exception("El asistente no navega por comparación, aplicación e informe.");
            }
            previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (pages.SelectedIndex != 1) throw new Exception("El asistente no vuelve al paso de aplicación.");
            next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (pages.SelectedIndex != 5) throw new Exception("El asistente no regresa al informe.");
            var axes = new[] { new TwoStrokeAxis(TwoStrokeParameter.StingerLength, 120, 140, 20) };
            var objectives = new[] { new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.PeakPower), new TwoStrokeDesignObjective(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass) };
            await panel.ResumeParetoForTest(basis, axes, objectives, checkpointPath);
            var fingerprint = TwoStrokeParetoDesign.Fingerprint(basis, axes, objectives);
            if (TwoStrokeFiles.LoadParetoCheckpoint(checkpointPath, fingerprint).Study.Cancelled)
                throw new Exception("El checkpoint final marca como cancelada una bÃºsqueda ya terminada.");
            if (panel.FilterParetoForTest("140") != 1) throw new Exception("El filtro de candidatos Pareto no reduce el resultado.");
            panel.FilterParetoForTest("");
            panel.SelectParetoCandidateForTest(1);
            bool unverifiedRejected = false;
            try { panel.ApplyForTest(); } catch (ArgumentException) { unverifiedRejected = true; }
            if (!unverifiedRejected) throw new Exception("El candidato se pudo aplicar sin revalidación.");
            var csvPath = Path.Combine(output, "pareto-2t.csv");
            panel.ExportParetoTo(csvPath);
            var csv = File.ReadAllText(csvPath);
            if (!csv.Contains("PeakPower [W]", StringComparison.Ordinal) ||
                !csv.Contains("FreshShortCircuitMass [kg/cycle]", StringComparison.Ordinal))
                throw new Exception("La exportación no etiqueta objetivos y unidades.");
            Capture(window, Path.Combine(output, "optimizador-2t-frente.png"));
            Console.WriteLine("2T_PARETO_ARTIFACTS=PASS wizard=8-steps checkpoint=reopened filter=1 csv=1 screenshot=1");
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
            var wizardNames = panel.Children.OfType<WrapPanel>().SelectMany(wrap => wrap.Children.OfType<Button>())
                .Select(button => AutomationProperties.GetName(button)).ToArray();
            if (!wizardNames.Contains("Siguiente paso del asistente de optimización") ||
                !wizardNames.Contains("Paso anterior del asistente de optimización"))
                throw new Exception("Falta navegación del asistente de optimización.");
            ((TabControl)window.FindName("Analysis")).SelectedItem = window.FindName("TwoStrokeStudyTab");
            Capture(window, Path.Combine(output, "optimizador-2t-plan.png"));
            var basis = TwoStrokeConfiguration.Example with { Speeds = new(4000, 4000, 1) };
            var checkpoint = Path.Combine(output, "desktop-pareto-checkpoint.json");
            await panel.RunParetoForTest(basis, [new(TwoStrokeParameter.StingerLength, 120, 140, 20)],
                [new(TwoStrokeDesignObjectiveKind.PeakPower), new(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass)], checkpoint);
            if (!File.Exists(checkpoint)) throw new Exception("La búsqueda Desktop no guardó checkpoint.");
            await panel.SelectAndVerifyForTest(1);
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
