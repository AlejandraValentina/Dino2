using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Dino2.Core.Calibration;
using Dino2.Core.Multicylinder;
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
                shell.Select(i);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                ((Button)shell.FindName("ShowProjectButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (i != 0 && ((ContentControl)shell.FindName("IntegratedWorkspace")).Visibility != Visibility.Visible)
                    throw new InvalidOperationException("Proyecto inaccesible en el shell.");
                if (((TreeView)shell.FindName("ProjectTree")).Items.Count != 1)
                    throw new InvalidOperationException("No hay árbol del motor.");
            }
            Console.WriteLine("PASS navegación de proyecto en cuatro motores");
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
