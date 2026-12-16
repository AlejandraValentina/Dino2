using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

internal sealed class SharedCrankcaseWindow : MahApps.Metro.Controls.MetroWindow
{
    private readonly ComboBox template = new() { Width = 305, Margin = new(4) };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(8) };
    private readonly ScientificPlot plot = new() { Caption = "Caudal de transfers [kg/s]", XLabel = "Ángulo de cigüeñal [°]" };
    private readonly Button run = new() { Content = "Simular", Margin = new(4) };
    private CancellationTokenSource? cancellation;
    internal Task? CurrentRun { get; private set; }

    internal SharedCrankcaseWindow()
    {
        Title = "Multicilíndrico 2T generalizado";
        SetResourceReference(StyleProperty, "Dino2.Window");
        Width = 920;
        Height = 610;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var layout = new DockPanel { Margin = new(12) };
        var controls = new WrapPanel();
        DockPanel.SetDock(controls, Dock.Top);
        layout.Children.Add(controls);
        template.ItemsSource = new[] { "L2 · cárter común · en fase", "L2 · cárter común · 30°",
            "L2 · cárter común · 90°", "L2 · cárter común · 180°", "V4 · encendido simultáneo · cárteres separados" };
        template.SelectedIndex = 1;
        NameScope.SetNameScope(this, new NameScope());
        template.Name = "SharedCaseTemplate";
        run.Name = "SharedCaseRun";
        status.Name = "SharedCaseStatus";
        RegisterName(template.Name, template);
        RegisterName(run.Name, run);
        RegisterName(status.Name, status);
        controls.Children.Add(template);
        controls.Children.Add(run);
        DockPanel.SetDock(status, Dock.Bottom);
        status.Text = "Plantillas a 5000 RPM. El caso a 180° tiene poco bombeo geométrico y no alcanzó periodicidad en la prueba de referencia.";
        layout.Children.Add(status);
        layout.Children.Add(plot);
        Content = layout;
        run.Click += (_, _) => CurrentRun = Simulate();
        Closed += (_, _) => cancellation?.Cancel();
    }

    private async Task Simulate()
    {
        int index = template.SelectedIndex;
        bool common = index < 4;
        double phase = index switch { 1 => 30, 2 => 90, 3 => 180, _ => 0 };
        var cylinder = MultiTwoStrokeConfiguration.Example(2).Cylinder with { Speeds = new(5000, 5000, 1) };
        var geometry = cylinder.Geometry;
        var architecture = common
            ? GeneralizedTemplates.Inline(2, 360, geometry.BoreM, geometry.StrokeM, geometry.RodLengthM)
                .WithCylinder(1, c => c with { CyclePhaseDeg = phase, CrankPhaseDeg = (360 - phase) % 360 })
            : GeneralizedTemplates.Vee(4, 90, PinMode.Shared, 360, geometry.BoreM, geometry.StrokeM,
                geometry.RodLengthM, .25, pinPhasesDeg: [0, 90]);
        using var requested = new CancellationTokenSource();
        cancellation = requested;
        template.IsEnabled = run.IsEnabled = false;
        plot.SetLines([]);
        status.Text = "Simulación en curso…";
        try
        {
            var config = GeneralizedTwoStrokeConfiguration.Template(architecture, cylinder,
                sharedCrankcase: common, sharedCrankcaseMinimumM3: common ? cylinder.CrankcaseMinimumM3 : 0);
            var result = await Task.Run(() => TwoStrokeSimulator.Sweep(config, cancellation: requested.Token), requested.Token);
            var point = result.Runs.Single();
            if (point.Point is not { } solved)
            {
                status.Text = $"Estado {point.Status} · {point.Failure}";
                return;
            }
            Brush[] colors = [Brushes.RoyalBlue, Brushes.DarkOrange, Brushes.SeaGreen, Brushes.DarkMagenta];
            plot.SetLines(solved.Cylinders.Select((c, i) => new PlotLine(architecture.Cylinders[i].Id,
                c.Point.Trace.Select(t => new Point(t.AngleDeg, t.TransferKgPerS)).ToArray(), colors[i])).ToArray());
            string firing = string.Join(" / ", architecture.FiringEventsDeg().Select(angle => $"{angle:G5}°"));
            status.Text = $"Periódico · {point.Convergence?.Cycles} ciclos · {solved.ShaftPowerW / 1000:F2} kW al eje · " +
                $"error {point.Convergence?.Residual:G4} · encendidos {firing}.";
        }
        catch (OperationCanceledException) when (requested.IsCancellationRequested) { }
        catch (Exception error) { status.Text = error.Message; }
        finally
        {
            cancellation = null;
            template.IsEnabled = run.IsEnabled = true;
        }
    }
}
