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
    private sealed record PlotTarget(string Name, int[] Cylinders, string? NetworkId = null, bool Intake = false, string? ShaftId = null);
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
        new("Temperatura media de admisión", "K", "RPM"), new("Mapa del compresor centrífugo", "PR [-]", "Caudal corregido [kg/s]"),
        new("Mapa de turbina", "Caudal corregido [kg/s]", "Relación de expansión"),
        new("Rendimiento de turbina", "η [-]", "Relación de expansión"), new("Régimen del turbo", "RPM", "RPM"),
        new("Contrapresión media", "bar", "RPM"), new("Potencia de turbina", "kW", "RPM"),
        new("Balance del eje turbo", "W", "RPM")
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
        targets.AddRange(configuration.TurboShafts.Select(s => new PlotTarget($"Turbo {s.Id}", [], ShaftId: s.Id)));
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
        var shaftId = target.ShaftId ?? (configuration.TurboShafts.Count == 1 ? configuration.TurboShafts[0].Id : null);
        if (metric is 23 or 24 or 25 && configuration.PhysicalNetwork is { } network)
        {
            var kind = metric == 23 ? GasLinkComponentKind.CompressorCentrifugal : GasLinkComponentKind.Turbine;
            var link = network.Links.FirstOrDefault(l => l.Component?.Kind == kind && l.Component.TurboShaftId == shaftId);
            if (link?.Component?.Map is { } compressorMap)
            {
                foreach (var line in compressorMap.Lines)
                    Add($"{line.CorrectedSpeedRpm / 1000:F0} krpm corr.",
                        line.Points.Select(pt => new Point(pt.CorrectedFlowKgPerS, pt.PressureRatio)));
                Add("Surge", compressorMap.Lines.Select(l => new Point(l.Points[0].CorrectedFlowKgPerS, l.Points[0].PressureRatio)));
                Add("Choke", compressorMap.Lines.Select(l => new Point(l.Points[^1].CorrectedFlowKgPerS, l.Points[^1].PressureRatio)));
                PlotStatus.Text = $"Mapa {compressorMap.Metadata.Manufacturer} {compressorMap.Metadata.Model} ({compressorMap.Metadata.DataKind}). Punto al final del ciclo.";
            }
            else if (link?.Component?.TurbineMap is { } turbineMap)
            {
                foreach (var line in turbineMap.Lines)
                    Add($"{line.CorrectedSpeedRpm / 1000:F0} krpm corr.", line.Points.Select(pt => new Point(pt.ExpansionRatio,
                        metric == 24 ? pt.CorrectedMassFlowKgPerS : pt.IsentropicEfficiency)));
                PlotStatus.Text = $"Mapa {turbineMap.Metadata.Manufacturer} {turbineMap.Metadata.Model} ({turbineMap.Metadata.DataKind}). Punto al final del ciclo.";
            }
            else PlotStatus.Text = "Seleccione un turbo con mapa desde el selector de componente.";
            if (link is not null && lines.Count > 0)
                foreach (var operatingPoint in lastResult?.Points ?? [])
                {
                    var summary = operatingPoint.Supercharging?.Links.FirstOrDefault(l => l.LinkId == link.Id);
                    if (metric == 23 && shaftId is null && summary is { EndOfCycle: null } &&
                        link.Component?.Map is { } archivedMap && operatingPoint.Cycle.FirstOrDefault()?.NetworkNodes is { } nodes &&
                        nodes.ContainsKey(link.From.NodeId) && nodes.ContainsKey(link.To.NodeId))
                    {
                        var samples = operatingPoint.Cycle;
                        double inletPa = samples.Average(s => s.NetworkNodes![link.From.NodeId].PressurePa);
                        double inletK = samples.Average(s => s.NetworkNodes![link.From.NodeId].TemperatureK);
                        double outletPa = samples.Average(s => s.NetworkNodes![link.To.NodeId].PressurePa);
                        double correctedFlow = summary.AverageMassFlowKgPerS * Math.Sqrt(inletK / archivedMap.Metadata.ReferenceTemperatureK)
                            / (inletPa / archivedMap.Metadata.ReferencePressurePa);
                        Add($"{operatingPoint.Rpm} RPM media ({summary.DomainStatus})", [new Point(correctedFlow, outletPa / inletPa)], true);
                    }
                    if (summary?.EndOfCycle is not { PressureRatio: { } ratio, CorrectedMassFlowKgPerS: { } flow } sample) continue;
                    double? ordinate = metric == 25 ? sample.IsentropicEfficiency : flow;
                    if (ordinate is { } y)
                        Add($"{operatingPoint.Rpm} RPM ({summary.DomainStatus})",
                            [metric == 23 ? new Point(flow, ratio) : new Point(ratio, y)], markers: true);
                }
            GeneralizedPlot.SetLines(lines);
            return;
        }
        if ((metric is >= 26 and <= 29 || metric is >= 20 and <= 22 && target.ShaftId is not null) &&
            lastResult is not null && shaftId is not null)
        {
            var links = configuration.PhysicalNetwork?.Links;
            string? Node(GasLinkComponentKind kind) => links?.FirstOrDefault(l =>
                l.Component?.Kind == kind && l.Component.TurboShaftId == shaftId)?.From.NodeId;
            string? intake = links?.FirstOrDefault(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft } c &&
                c.TurboShaftId == shaftId)?.To.NodeId;
            intake = links?.FirstOrDefault(l => l.From.NodeId == intake && l.Component?.Kind == GasLinkComponentKind.Intercooler)?.To.NodeId
                ?? intake;
            string? exhaust = Node(GasLinkComponentKind.Turbine);
            Add($"Turbo {shaftId}", lastResult.Points.Select(p =>
            {
                var rotor = p.Supercharging?.TurboShafts.FirstOrDefault(s => s.Id == shaftId);
                var components = p.Supercharging?.Links.Where(l => l.TurboShaftId == shaftId);
                double Mean(string? id, Func<GasNodeSample, double> value) => id is not null &&
                    p.Cycle.FirstOrDefault()?.NetworkNodes?.ContainsKey(id) == true
                    ? p.Cycle.Average(s => value(s.NetworkNodes![id])) : double.NaN;
                return new Point(p.Rpm, metric switch
                {
                    20 => components?.Sum(l => l.ShaftWorkJPerCycle) * p.Rpm / 120000 ?? double.NaN,
                    21 => Mean(intake, n => n.PressurePa / 1e5),
                    22 => Mean(intake, n => n.TemperatureK),
                    26 => rotor?.SpeedRpm ?? double.NaN,
                    27 => Mean(exhaust, n => n.PressurePa / 1e5),
                    28 => components?.Sum(l => l.TurbineShaftWorkJPerCycle) * p.Rpm / 120000 ?? double.NaN,
                    _ => rotor?.CycleMeanNetPowerW ?? double.NaN
                });
            }));
        }
        else if (metric is >= 20 and <= 22 && lastResult is not null && whole)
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
