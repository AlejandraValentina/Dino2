using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class ProductReleaseSmoke
{
    internal static async Task Run(string output)
    {
        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            Console.WriteLine("PASS 1.0 " + label);
        }

        var shell = new ShellWindow(() => true) { Width = 1250, Height = 840 };
        shell.Show();
        try
        {
            await Capture(shell, output, "inicio-4t.png");
            var two = (TwoStrokeWindow)shell.Select(1);
            var fresh = two.CurrentConfiguration();
            Check(fresh == TwoStrokeConfiguration.MotorcycleTemplate && fresh.Reed.DynamicLeaf is null,
                "plantilla 2T y selección física explícita");
            Check(((TextBlock)two.FindName("TwoStrokeModelStatus")).Text.Contains("SCRE genérico"),
                "prior visible en configuración básica");
            var preset = TwoStrokeDesktopOptions.ApplyPreset(fresh, 12);
            var other = TwoStrokeDesktopOptions.ApplyPreset(fresh, 48);
            Check(preset.IntakeDuct.Cells == 12 && preset.Expansion.Cells == 32 &&
                other.IntakeDuct.Cells == 48 && other.Expansion.Cells == 128 &&
                other.Numerics is { Courant: .44, MaximumStepDeg: .65, Integrator: TwoStrokeIntegrator.Heun },
                "correspondencias de presets y valores numéricos");
            var faces = new TransferFaceEditorWindow(preset).BuildCandidate();
            var refined = TwoStrokeDesktopOptions.ApplyPreset(preset with { IndependentTransfers = faces }, 24);
            Check(refined.IndependentTransfers!.Paths.All(path => path.Geometry.Cells == 24),
                "preset conserva la topología y ajusta cada rama");

            var tableProfile = new TwoStrokeBlairProfile("demo-tabla", new("Prueba sintética", ScavengingEvidence.Estimated, .06),
                3, Curve: [new(0, 0), new(.5, .4), new(1, .7), new(3, .96)]);
            var source = TwoStrokeFiles.Load("examples/2t-perfil-sintetico.json").Current.CustomBlairProfile!;
            var options = TwoStrokeScientificOptions.From(preset) with
            {
                Blair1990Scavenging = null, CustomBlairProfile = source, Wiebe = new(5.25, Normalize: false)
            };
            var custom = options.Apply(preset) with { Speeds = new(4000, 4000, 1),
                Numerics = preset.Numerics with { MaximumStepAttempts = 8000 } };
            string tablePath = Path.Combine(output, "1.0-perfil-tabla.json");
            var tableConfig = custom with { CustomBlairProfile = tableProfile };
            var tableResult = await Task.Run(() => TwoStrokeSimulator.Sweep(tableConfig));
            TwoStrokeFiles.Save(tablePath, new(tableConfig, null, tableResult));
            var tableReloaded = TwoStrokeFiles.Load(tablePath);
            Check(tableReloaded.Current.CustomBlairProfile?.Curve?.SequenceEqual(tableProfile.Curve!) == true &&
                tableReloaded.CurrentResult?.Runs.Single().Status == tableResult.Runs.Single().Status,
                "perfil tabulado y estado de su resultado conservados con sello de integridad");

            string project = Path.Combine(output, "1.0-perfil-incremental.json");
            TwoStrokeFiles.Save(project, new(custom, null));
            await two.LoadProjectAsync(project);
            var runButton = (Button)two.FindName("CalculateButton");
            runButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((Button)two.FindName("CancelButton")).IsEnabled, "cálculo 2T en segundo plano");
            await Wait(two);
            Check(two.WorkspaceSnapshot().CurrentResult?.Runs.Single().RestartState is not null,
                "presupuesto agotado conserva un reinicio EVO");
            TwoStrokeFiles.Save(project, two.WorkspaceSnapshot());
            await two.LoadProjectAsync(project);
            Check(((Button)two.FindName("ResumeButton")).IsEnabled, "guardado y reapertura del reinicio");
            for (int retry = 0; retry < 4 && two.WorkspaceSnapshot().CurrentResult?.Complete != true; retry++)
                await two.ResumeEditorAsync();
            var complete = two.WorkspaceSnapshot();
            Check(complete.CurrentResult?.Complete == true && complete.Current.Combustion.Wiebe?.Normalize == false,
                "reenlace EVO hasta régimen periódico con Wiebe explícita");
            TwoStrokeFiles.Save(project, complete);
            var loaded = TwoStrokeFiles.Load(project);
            Check(loaded.Current.CustomBlairProfile == source && loaded.CurrentResult?.Complete == true,
                "perfil incremental conserva parámetros y resultado periódico");
            string csv = Path.Combine(output, "1.0-perfil-incremental.csv");
            TwoStrokeFiles.Export(csv, loaded.CurrentResult!, includeConfiguration: true);
            Check(File.ReadLines(csv).Any(line => line.StartsWith("# configuration_SI=", StringComparison.Ordinal)),
                "CSV con entrada SI reproducible");
            await two.LoadProjectAsync(project);
            await Capture(shell, output, "motor-2t-curvas.png");
            ((TabControl)two.FindName("Analysis")).SelectedIndex = 1;
            await Capture(shell, output, "motor-2t-resultados-144dpi.png", 144);
            await two.LoadProjectAsync("examples/2t-physical-stage12.json");
            Check(two.CurrentConfiguration().Blair1990Scavenging is null &&
                two.CurrentConfiguration().FrictionModel == TwoStrokeFrictionModel.LegacyCoefficients,
                "proyecto histórico conserva ley y fricción originales");

            var multi = (MultiTwoStrokeWindow)shell.Select(3);
            var network = multi.Snapshot().Current;
            Check(network.Cylinder.FrictionModel == TwoStrokeFrictionModel.Blair1996 &&
                network.Cylinder.Blair1990Scavenging == Blair1990ScavengingProfile.Scre,
                "plantilla multicilíndrica 2T coordinada");
            var networkProfile = source with { Incremental = Blair1990Scavenging.Scre };
            var customNetwork = network with
            {
                BlairProfilesByCylinder = [networkProfile, networkProfile],
                Cylinder = network.Cylinder with { Speeds = new(4000, 4000, 1) }
            };
            multi.Restore(new(customNetwork));
            Check(multi.Snapshot().Current.BlairProfilesByCylinder?.Count == 2,
                "editor multicilíndrico mantiene perfiles por cilindro");
            await multi.RunEditor();
            var networkResult = multi.Snapshot();
            Check(networkResult.Curve?.Complete == true, "red 2T nueva alcanza punto periódico");
            string multiPath = Path.Combine(output, "1.0-multi-2t.json");
            TwoStrokeFiles.SaveMulti(multiPath, networkResult);
            await multi.LoadProjectAsync(multiPath);
            Check(multi.Snapshot().Curve?.Complete == true, "proyecto multicilíndrico con perfiles reabre resultados");
            await Capture(shell, output, "multicilindrico-2t.png");

            Check(shell.Select(2) is MulticylinderWindow, "creación de documento multicilíndrico 4T");
            await Capture(shell, output, "multicilindrico-4t.png");
            Check(shell.Select(0) is FourStrokeWindow, "creación de documento 4T");
            shell.Select(6);
            await Capture(shell, output, "dictamen-experimental.png");
        }
        finally
        {
            if (shell.Entries[1].Document is TwoStrokeWindow two && two.Title.EndsWith('*'))
                await two.LoadProjectAsync("examples/2t-physical-stage12.json");
            shell.Close();
        }
    }

    private static async Task Wait(TwoStrokeWindow window)
    {
        var cancel = (Button)window.FindName("CancelButton");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        while (cancel.IsEnabled) await Task.Delay(50, timeout.Token);
    }

    private static async Task Capture(Window window, string output, string name, double dpi = 96)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        double ratio = dpi / 96;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * ratio),
            (int)Math.Ceiling(window.ActualHeight * ratio), dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(output, name));
        png.Save(stream);
    }
}
