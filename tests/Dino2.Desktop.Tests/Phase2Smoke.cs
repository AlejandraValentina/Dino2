using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dino2.Core.Calibration;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

internal static class Phase2Smoke
{
    internal static async Task Run(string directory)
    {
        var m = MultiConfiguration.Example();
        var mt = MultiTwoStrokeConfiguration.Example();
        var two = TwoStrokeConfiguration.RecoveryExample with { Speeds = new(5000,5000,1) };
        var options = TwoStrokeScientificOptions.From(two) with
        {
            IntakeSections = [new DuctSection(two.IntakeDuct.LengthM / 2, two.IntakeDuct.ReservoirDiameterM)]
        };
        var segmented = options.Apply(two);
        var highSpeed = options.Apply(two) with { Speeds = new(11500, 11500, 1),
            Numerics = two.Numerics with { ResearchHighSpeed = true } };
        var definition = new TwoStrokeStudyDefinition(highSpeed,
            [new(TwoStrokeParameter.Compression, highSpeed.Geometry.CompressionRatio, highSpeed.Geometry.CompressionRatio, 1)],
            new(ObjectiveKind.PeakPower));
        if (TwoStrokeStudy.Create(definition).OperatingPoints != 1)
            throw new InvalidOperationException("El estudio 2T perdió el régimen de investigación.");
        string segmentedPath = Path.Combine(directory, "segmented-two-stroke.json");
        var segmentedResult = new TwoStrokeSweep(segmented, []);
        TwoStrokeFiles.Save(segmentedPath, new(segmented, null, segmentedResult));
        if (TwoStrokeFiles.Load(segmentedPath).Current != segmented)
            throw new InvalidOperationException("El proyecto 2T perdió las estaciones interiores.");
        Console.WriteLine("PASS estaciones interiores con resultado persistido y estudio 2T a 11500 RPM");
        var curve = await Task.Run(() => TwoStrokeSimulator.Sweep(two));
        RoundTrip(new TwoStrokeProject(two,null,curve), p => p.CurrentResult?.Runs.Single().Point?.ShaftPowerW);
        var fit = await Task.Run(() => MultiSimulator.Run(m with { Cylinder = m.Cylinder with { Speeds = new(4000,4000,1) } }));
        RoundTrip(new MultiProject(fit.Configuration, CurrentResult: fit), p => p.CurrentResult?.Points.Single().Metrics?.BrakePowerW);
        var network = await Task.Run(() => TwoStrokeSimulator.Sweep(mt with { Cylinder = mt.Cylinder with { Speeds = new(5000,5000,1) } }));
        RoundTrip(new MultiTwoStrokeProject(network.Configuration, Curve: network), p => p.Curve?.Runs.Single().Point?.ShaftPowerW);

        void RoundTrip<T>(T snapshot, Func<T,double?> watts) where T : class
        {
            var a = new EngineVariant<T>(Guid.NewGuid(),"Base",0,snapshot);
            var b = a with { Id = Guid.NewGuid(), Name = "Variante", Color = 1 };
            var c = a with { Id = Guid.NewGuid(), Name = "Tercera", Color = 2, Archived = true };
            string path = Path.Combine(directory,typeof(T).Name + ".dino2");
            EngineWorkspaceFiles.Save(path,new EngineWorkspace<T>(2,EngineWorkspaceFiles.Model<T>(),a.Id,b.Id,[a,b,c],[],new()));
            var restored = EngineWorkspaceFiles.Load<T>(path);
            if (restored.Variants.Count != 3 || restored.Active != b.Id || !restored.Find(c.Id).Archived ||
                watts(snapshot) is not { } power || watts(restored.Find(b.Id).Snapshot) != power)
                throw new InvalidOperationException("Proyecto o resultado sin paridad " + typeof(T).Name);
            Console.WriteLine($"PASS {typeof(T).Name} · tres variantes, resultado exacto {power:G8} W");
        }

        var unitPrefs = DisplayPreferences.Current;
        var originalUnits = unitPrefs.Magnitudes;
        try
        {
            unitPrefs.SetMagnitudes("kPa","°C","lbf·ft",persist:false);
            var pressure = unitPrefs.PlotUnits("Presión [bar abs]",true);
            var temperature = unitPrefs.PlotUnits("Temperatura [K]",true);
            var torque = unitPrefs.PlotUnits("Par [N·m]",true);
            if (pressure != ("Presión [kPa abs]",100d,0d) || temperature.Offset != -273.15 ||
                Math.Abs(torque.Scale * 1.3558179483314 - 1) > 1e-12)
                throw new InvalidOperationException("Magnitudes de gráfico incorrectas.");
        }
        finally { unitPrefs.SetMagnitudes(originalUnits.Pressure,originalUnits.Temperature,originalUnits.Torque,persist:false); }
        Console.WriteLine("PASS visualización de presión, temperatura y par");

        var shell = new ShellWindow(() => true);
        shell.Show();
        try
        {
            for (int i=0; i<4; i++)
            {
                var editor = shell.Select(i);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                ((Button)shell.FindName("ShowTopologyButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var integrated = (ContentControl)shell.FindName("IntegratedWorkspace");
                if (integrated.Content is not WorkspaceTopologyView schematic || editor.DescribeTopology() is not { } topology ||
                    topology.Flow.Count != (i is 1 or 3 ? 5 : 3))
                    throw new InvalidOperationException("Esquema incompatible con la familia activa.");
                var first = ((StackPanel)schematic.Content).Children.OfType<WrapPanel>().First().Children.OfType<Button>().First();
                first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (integrated.Visibility == Visibility.Visible)
                    throw new InvalidOperationException("El esquema no abre el editor del componente.");
                ((Button)shell.FindName("ShowProjectButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (i != 0 && ((ContentControl)shell.FindName("IntegratedWorkspace")).Visibility != Visibility.Visible)
                    throw new InvalidOperationException("Proyecto inaccesible en el shell.");
                if (((TreeView)shell.FindName("ProjectTree")).Items.Count != 1)
                    throw new InvalidOperationException("No hay árbol del motor.");
            }
            Console.WriteLine("PASS topología y navegación de proyecto en cuatro motores");

            string configurations = Path.Combine("evidence", "real-engines", "configurations");
            var rotary = TwoStrokeFiles.Load(Path.Combine(configurations, "RSA125-disco-radial.json"));
            var twoEditor = (TwoStrokeWindow)shell.Select(1);
            twoEditor.RestoreProject(rotary);
            if (twoEditor.WorkspaceSnapshot().Current != rotary.Current)
                throw new InvalidOperationException("El editor 2T alteró las opciones del disco o de la boca radial al abrir.");
            var lj = MultiFiles.Load(Path.Combine(configurations, "LJ465Q-segmentos.json"));
            var multiEditor = (MulticylinderWindow)shell.Select(2);
            multiEditor.Restore(lj);
            if (multiEditor.Snapshot().Current != lj.Current)
                throw new InvalidOperationException("El editor 4T multicilíndrico alteró la admisión segmentada al abrir.");
            Console.WriteLine("PASS Desktop conserva disco rotativo, boca radial y admisión segmentada al recuperar proyectos");
        }
        finally { shell.Close(); }

        string csv = Path.Combine(directory,"mediciones.csv");
        File.WriteAllLines(csv, [
            "id,rpm,observable,unit,measured,standardUncertainty,channel,plane,specimenId,installationId,sessionId,conditionId,clockReference,pmsReference,cycle,reduction,partition",
            "fit,3000,brake_power_w,W,10000,50,brake_power_w,solver-derived,fixture,testbench,fit-1,steady-3000,solver-clock,solver-PMS,periodic,mean,calibration",
            "hold,4000,brake_power_w,W,11000,50,brake_power_w,solver-derived,fixture,testbench,hold-1,steady-4000,solver-clock,solver-PMS,periodic,mean,validation"
        ]);
        var (cal,reserved) = CampaignCsv.Read(csv);
        string configPath = Path.GetFullPath("examples/4t-400cc.json");
        var config = FourStrokeFiles.Load(configPath).Current;
        var run = new PhysicalCalibrationCampaign("Ensayo", "four-stroke",configPath,
            [new("friction_constant",config.Friction.ConstantPa,10000,90000)],
            [new("friction_constant","F","Pa","friction.constantPa")],cal,"synthetic");
        PhysicalCalibrationService.Review(run,directory);
        PhysicalCalibrationService.Review(run with { Observations = reserved },directory);
        if (cal.Length != 1 || reserved.Length != 1) throw new InvalidOperationException("Particiones mezcladas.");
        Console.WriteLine("PASS importación CSV, contrato físico y sesiones independientes");
    }
    internal static async Task VerifyHeatMap(string directory, string studyPath)
    {
        var window = new TwoStrokeWindow();
        window.Show();
        try
        {
            var panel = (TwoStrokeStudyPanel)((ContentControl)window.FindName("StudyHost")).Content;
            panel.LoadStudy(studyPath);
            var analysis = (TabControl)window.FindName("Analysis");
            analysis.SelectedItem = window.FindName("TwoStrokeStudyTab");
            var display = panel.Children.OfType<TabControl>().Single();
            var heat = display.Items.OfType<TabItem>().Single(t => Equals(t.Header,"Mapa 2D"));
            display.SelectedItem = heat;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var grid = (Grid)((ScrollViewer)heat.Content).Content;
            var candidates = grid.Children.OfType<Button>().ToArray();
            if (candidates.Length != 15 || candidates.Count(b => Equals(b.Content,"Inadmisible")) != 6)
                throw new InvalidOperationException("El mapa no conservó la clasificación de las 15 combinaciones.");
            candidates.First(b => b.IsEnabled).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!Equals(((TabItem)display.SelectedItem).Header,"Curva seleccionada"))
                throw new InvalidOperationException("La celda no llevó a la curva del candidato.");
            display.SelectedItem = heat;
            window.UpdateLayout();
            var content = (FrameworkElement)window.Content;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,
                96,96,System.Windows.Media.PixelFormats.Pbgra32);
            var visual = new System.Windows.Media.DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bounds = new Rect(content.RenderSize);
                dc.DrawRectangle(window.Background,null,bounds);
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(content),null,bounds);
            }
            bitmap.Render(visual);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(directory,"mapa-2t.png"));
            png.Save(file);
            Console.WriteLine("PASS mapa 2D · 15 combinaciones, seis inadmisibles y navegación a la curva");
        }
        finally { window.Close(); }
    }

    internal static async Task VerifyOriginalStudy(string directory, string studyPath)
    {
        var original = TwoStrokeFiles.LoadStudy(studyPath);
        var study = TwoStrokeStudy.Create(original.Definition);
        var result = await Task.Run(() => study.Verify(original,3,
            progress: new Progress<string>(Console.WriteLine)));
        File.WriteAllText(Path.Combine(directory,"t09-original.json"),
            System.Text.Json.JsonSerializer.Serialize(result,new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"T9 original · {result.Verdict} · banda {result.ObservedBand?.ToString("R") ?? "sin banda"}");
    }

}
