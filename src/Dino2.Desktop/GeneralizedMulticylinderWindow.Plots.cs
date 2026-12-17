using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;
using Dino2.Storage;

namespace Dino2.Desktop;

public partial class GeneralizedMulticylinderWindow
{
    private sealed record Signal(string Name, string Unit, string Axis);
    private sealed record PlotTarget(string Name, int[] Cylinders, string? NetworkId = null, bool Intake = false);
    private static readonly Brush[] PlotColors = [Brushes.RoyalBlue, Brushes.DarkOrange, Brushes.SeaGreen,
        Brushes.DarkMagenta, Brushes.Firebrick, Brushes.DarkCyan, Brushes.SaddleBrown, Brushes.SlateGray];
    private const string AngleAxis = "Ángulo de cigüeñal [°]";
    private static readonly Signal[] Signals =
    [
        new("Potencia al eje", "kW", "RPM"), new("Par al eje", "N·m", "RPM"),
        new("BMEP", "bar", "RPM"), new("Consumo específico", "g/kWh", "RPM"),
        new("Presión de cámara", "bar", AngleAxis), new("Temperatura de cámara", "K", AngleAxis),
        new("Diagrama presión–volumen", "bar", "Volumen [cm³]"), new("Masa en cámara", "mg", AngleAxis),
        new("Caudal en válvulas", "kg/s", AngleAxis), new("Presión en puertos", "bar", AngleAxis),
        new("Presión de red", "bar", AngleAxis), new("Temperatura de red", "K", AngleAxis),
        new("Caudal en conducto", "kg/s", AngleAxis), new("Fuerza de inercia axial", "N", AngleAxis),
        new("Fuerza resultante de inercia", "N", AngleAxis), new("Momento de balanceo de inercia", "N·m", AngleAxis),
        new("Par instantáneo indicado", "N·m", AngleAxis), new("Par de inercia", "N·m", AngleAxis),
        new("Encendidos", "Cilindro", AngleAxis), new("Armónicos de fuerza de inercia", "N", "Orden"),
        new("Potencia absorbida por compresor", "kW", "RPM"), new("Presión media de admisión", "bar", "RPM"),
        new("Temperatura media de admisión", "K", "RPM"), new("Mapa del compresor centrífugo", "PR [-]", "Caudal corregido [kg/s]")
    ];

    private void InitializePlots()
    {
        SignalBox.DisplayMemberPath = nameof(Signal.Name);
        PlotTargetBox.DisplayMemberPath = nameof(PlotTarget.Name);
        SignalBox.ItemsSource = Signals;
        SignalBox.SelectedIndex = 0;
    }

    private void PopulatePlotSelectors()
    {
        if (configuration is null) return;
        int? rpm = PlotRpmBox.SelectedItem as int?;
        string? target = (PlotTargetBox.SelectedItem as PlotTarget)?.Name;
        var cylinders = configuration.Architecture.Cylinders;
        var targets = new List<PlotTarget> { new("Motor completo", Enumerable.Range(0, cylinders.Count).ToArray()) };
        targets.AddRange(cylinders.Select((c, i) => new PlotTarget(c.Id, [i])));
        targets.AddRange(cylinders.Select((c, i) => (c, i)).GroupBy(x => x.c.BankId)
            .Select(g => new PlotTarget($"Bancada {g.Key}", g.Select(x => x.i).ToArray())));
        targets.AddRange(cylinders.Select((c, i) => (c, i)).GroupBy(x => x.c.RowId)
            .Select(g => new PlotTarget($"Fila {g.Key}", g.Select(x => x.i).ToArray())));
        if (configuration.PhysicalNetwork is { } network)
            targets.AddRange(network.Nodes.Select(n => new PlotTarget(n.Id, [], n.Id)));
        targets.AddRange(configuration.IntakeGroups.Select(g => new PlotTarget(g.Id, [], g.Id, true)));
        targets.AddRange(configuration.ExhaustGroups.Select(g => new PlotTarget(g.Id, [], g.Id)));
        populating = true;
        PlotTargetBox.ItemsSource = targets;
        PlotTargetBox.SelectedItem = targets.FirstOrDefault(t => t.Name == target) ?? targets[0];
        int[] speeds = lastResult?.Points.Select(p => p.Rpm).ToArray() ?? [];
        PlotRpmBox.ItemsSource = speeds;
        if (rpm is int prior && speeds.Contains(prior)) PlotRpmBox.SelectedItem = prior;
        else PlotRpmBox.SelectedIndex = speeds.Length - 1;
        populating = false;
        RefreshPlot();
    }

    private void PlotSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!populating && PlotStatus is not null) RefreshPlot();
    }

    private GeneralizedPlotSelection? CapturePlotSelection() =>
        SignalBox.SelectedItem is Signal signal && PlotTargetBox.SelectedItem is PlotTarget target
            ? new(signal.Name, target.Name, PlotRpmBox.SelectedItem as int?) : null;

    private void RestorePlotSelection(GeneralizedPlotSelection? selection)
    {
        if (selection is null) return;
        populating = true;
        if (Signals.FirstOrDefault(s => s.Name == selection.Signal) is { } signal) SignalBox.SelectedItem = signal;
        if (PlotTargetBox.Items.OfType<PlotTarget>().FirstOrDefault(t => t.Name == selection.Target) is { } target)
            PlotTargetBox.SelectedItem = target;
        if (selection.Rpm is int rpm && PlotRpmBox.Items.Contains(rpm)) PlotRpmBox.SelectedItem = rpm;
        populating = false;
        RefreshPlot();
    }

    private void RefreshPlot()
    {
        if (SignalBox.SelectedItem is not Signal signal || PlotTargetBox.SelectedItem is not PlotTarget target ||
            configuration is null) return;
        GeneralizedPlot.XLabel = signal.Axis;
        GeneralizedPlot.Caption = $"{signal.Name} [{signal.Unit}]";
        var lines = new List<PlotLine>();
        void Add(string name, IEnumerable<Point> points, bool markers = false)
        {
            var values = points.ToArray();
            if (values.Any(p => double.IsFinite(p.Y)))
                lines.Add(new(name, values, PlotColors[lines.Count % PlotColors.Length], MarkersOnly: markers || values.Length == 1));
        }
        var architecture = configuration.Architecture;
        string Cylinder(int i) => architecture.Cylinders[i].Id;
        int[] indices = target.Cylinders;
        bool whole = indices.Length == architecture.Count;
        var point = lastResult?.Points.FirstOrDefault(p => p.Rpm == (PlotRpmBox.SelectedItem as int? ?? -1));
        int metric = SignalBox.SelectedIndex;
        if (metric is >= 20 and <= 22 && lastResult is not null && whole)
        {
            double MeanNode(GeneralizedMultiPoint point, Func<string, bool> filter, Func<GasNodeSample, double> select)
            {
                var ids = point.Cycle.FirstOrDefault()?.NetworkNodes?
                    .Where(kv => filter(kv.Key)).Select(kv => kv.Key).ToArray() ?? [];
                return ids.Length == 0 ? double.NaN
                    : point.Cycle.Average(s => ids.Average(id => select(s.NetworkNodes![id])));
            }
            Add(target.Name, lastResult.Points.Select(p => new Point(p.Rpm, metric switch
            {
                20 => p.Supercharging?.CompressorPowerW is { } cw ? cw / 1000 : double.NaN,
                21 => MeanNode(p, id => id.Contains("Intake") && !id.EndsWith("boundary") && !id.Contains("duct"),
                    n => n.PressurePa / 1e5),
                _ => MeanNode(p, id => id.Contains("Intake") && !id.EndsWith("boundary") && !id.Contains("duct"),
                    n => n.TemperatureK)
            })));
        }
        else if (metric == 23 && lastResult is not null && configuration.PhysicalNetwork is { } network)
        {
            var link = network.Links.FirstOrDefault(l => l.Component?.Kind == GasLinkComponentKind.CompressorCentrifugal);
            if (link?.Component?.Map is { } map)
            {
                foreach (var line in map.Lines)
                    Add($"{line.CorrectedSpeedRpm / 1000:F0} krpm corr.",
                        line.Points.Select(pt => new Point(pt.CorrectedFlowKgPerS, pt.PressureRatio)));
                Add("Surge", map.Lines.Select(l => new Point(l.Points[0].CorrectedFlowKgPerS, l.Points[0].PressureRatio)), markers: true);
                Add("Choke", map.Lines.Select(l => new Point(l.Points[^1].CorrectedFlowKgPerS, l.Points[^1].PressureRatio)), markers: true);
                foreach (var opPoint in lastResult.Points.Where(p => p.Supercharging is not null))
                {
                    var summary = opPoint.Supercharging!.Links.FirstOrDefault(
                        s => s.Kind == GasLinkComponentKind.CompressorCentrifugal);
                    if (summary is null || opPoint.Cycle.FirstOrDefault()?.NetworkNodes is not { } firstNodes) continue;
                    string boundaryId = firstNodes.Keys.FirstOrDefault(k => k.EndsWith("-boundary") && k.Contains("Intake")) ?? "";
                    string plenumId = firstNodes.Keys.FirstOrDefault(k => k.Contains("Intake") && !k.EndsWith("boundary") && !k.Contains("duct")) ?? "";
                    if (boundaryId.Length == 0 || plenumId.Length == 0) continue;
                    double pB = opPoint.Cycle.Average(s => s.NetworkNodes![boundaryId].PressurePa);
                    double tB = opPoint.Cycle.Average(s => s.NetworkNodes![boundaryId].TemperatureK);
                    double pP = opPoint.Cycle.Average(s => s.NetworkNodes![plenumId].PressurePa);
                    double mdotCorr = summary.AverageMassFlowKgPerS
                        * Math.Sqrt(tB / map.Metadata.ReferenceTemperatureK) / (pB / map.Metadata.ReferencePressurePa);
                    Add($"{opPoint.Rpm} RPM ({summary.DomainStatus})",
                        [new Point(mdotCorr, pP / pB)], markers: true);
                }
                PlotStatus.Text = $"Mapa {map.Metadata.Manufacturer} {map.Metadata.Model} ({map.Metadata.DataKind}); " +
                    "puntos de funcionamiento medios por régimen. Clic derecho para exportar datos.";
                GeneralizedPlot.SetLines(lines);
                return;
            }
        }
        else if (metric < 4 && lastResult is not null && indices.Length > 0 && (metric != 3 || whole))
        {
            Add(target.Name, lastResult.Points.Select(p =>
            {
                if (p.Metrics is not { } m) return new Point(p.Rpm, double.NaN);
                double power = indices.Sum(i => p.Cylinders[i].BrakePowerW);
                double volume = indices.Sum(i => architecture.Cylinders[i].DisplacementM3);
                double torque = power * 30 / (Math.PI * p.Rpm);
                double value = metric switch
                {
                    0 => power / 1000, 1 => torque, 2 => torque * 4 * Math.PI / volume / 1e5,
                    _ => power > 0 ? m.FuelKgPerCycle * p.Rpm / 120 * 3.6e9 / power : double.NaN
                };
                return new Point(p.Rpm, value);
            }));
        }
        else if (metric == 18 && indices.Length > 0)
        {
            Add("PMS de encendido", indices.Select(i => new Point(architecture.Cylinders[i].CyclePhaseDeg, i + 1)), true);
        }
        else if (point is { Metrics: not null })
        {
            if (metric is >= 4 and <= 9 && indices.Length > 0)
            {
                foreach (int i in whole ? indices.Take(1) : indices.AsEnumerable())
                {
                    var samples = point.Cylinders[i].Trace;
                    Point Project(CycleSample s) => new(metric == 6 ? s.VolumeM3 * 1e6 : s.AngleDeg, metric switch
                    {
                        4 or 6 => s.PressurePa / 1e5, 5 => s.TemperatureK, 7 => s.MassKg * 1e6,
                        8 => s.IntakeFlowKgPerS, _ => s.IntakePortPressurePa / 1e5
                    });
                    Add(metric >= 8 ? $"{Cylinder(i)} admisión" : Cylinder(i), samples.Select(Project));
                    if (metric >= 8)
                        Add($"{Cylinder(i)} escape", samples.Select(s => new Point(s.AngleDeg,
                            metric == 8 ? -s.ExhaustFlowKgPerS : s.ExhaustPortPressurePa / 1e5)));
                }
            }
            else if (metric is >= 10 and <= 12 && target.NetworkId is { } id)
            {
                Add(id, point.Cycle.Select(s =>
                {
                    double value = double.NaN;
                    if (s.NetworkNodes?.TryGetValue(id, out var node) == true)
                        value = metric switch { 10 => node.PressurePa / 1e5, 11 => node.TemperatureK, _ => node.MassFlowKgPerS ?? double.NaN };
                    else if (metric == 10 && (target.Intake ? s.IntakeByGroup : s.ExhaustByGroup).TryGetValue(id, out var p))
                        value = p.JunctionPa / 1e5;
                    return new Point(s.CrankAngleDeg, value);
                }));
            }
            else if (metric == 16 && whole)
                Add("Par indicado", point.Cycle.Select(s => new Point(s.CrankAngleDeg, s.IndicatedTorqueNm)));
            else if (metric is 13 or 14 or 15 or 17 && indices.Length > 0)
            {
                var steps = Enumerable.Range(0, 361).Select(i => (Angle: 2.0 * i,
                    State: architecture.At(2.0 * i, point.Rpm))).ToArray();
                if (metric == 13)
                    foreach (int i in whole ? indices.Take(1) : indices.AsEnumerable())
                        Add(Cylinder(i), steps.Select(s => new Point(s.Angle, s.State[i].InertiaForceAlongAxisN)));
                else
                    Add(target.Name, steps.Select(s =>
                    {
                        var selected = indices.Select(i => s.State[i]);
                        double Magnitude(double x, double y) => Math.Sqrt(x * x + y * y);
                        double value = metric switch
                        {
                            14 => Magnitude(selected.Sum(c => c.ForceX_N), selected.Sum(c => c.ForceY_N)),
                            15 => Magnitude(selected.Sum(c => c.MomentX_Nm), selected.Sum(c => c.MomentY_Nm)),
                            _ => selected.Sum(c => c.InertiaTorqueNm)
                        };
                        return new Point(s.Angle, value);
                    }));
            }
            else if (metric == 19 && whole)
            {
                var balance = architecture.Sweep(point.Rpm);
                Add("Motor completo", [new(1, balance.PrimaryMaxN), new(2, balance.SecondaryMaxN),
                    new(4, balance.FourthMaxN)], true);
            }
        }
        GeneralizedPlot.SetLines(lines);
        PlotStatus.Text = lines.Count == 0 ? "Sin datos para la magnitud, el elemento y el régimen elegidos." :
            metric == 12 ? "Caudal firmado en la celda central. El signo positivo sigue el eje del conducto." :
            $"{string.Join(" · ", lines.Select(l => l.Name))}   |   Clic derecho para exportar datos.";
    }
}
