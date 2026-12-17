using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;

namespace Dino2.Desktop;

internal sealed class PhysicalGasEditor : MahApps.Metro.Controls.MetroWindow
{
    private readonly GeneralizedFourStrokeConfiguration configuration;
    private readonly ObservableCollection<NodeRow> nodes = [];
    private readonly ObservableCollection<LinkRow> links = [];
    private readonly ObservableCollection<RunnerRow> runners = [];
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(6) };
    private readonly Canvas drawing = new();
    private readonly DataGrid nodeGrid, linkGrid, runnerGrid;
    internal GeneralizedFourStrokeConfiguration? Result { get; private set; }

    internal PhysicalGasEditor(GeneralizedFourStrokeConfiguration configuration)
    {
        this.configuration = configuration;
        Title = "Editor de red gaseosa 4T";
        Width = 1150;
        Height = 680;
        MinWidth = 800;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(StyleProperty, "Dino2.Window");
        var graph = PhysicalGasNetwork.FromGroups(configuration);
        foreach (var node in graph.Nodes) nodes.Add(new(node));
        foreach (var link in graph.Links) links.Add(new(link));
        foreach (var runner in graph.Runners) runners.Add(new(runner));
        var root = new DockPanel { Margin = new(10) };
        Content = root;
        var buttons = new WrapPanel();
        DockPanel.SetDock(buttons, Dock.Top);
        root.Children.Add(buttons);
        Button Action(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new(3) };
            button.Click += (_, _) => action();
            buttons.Children.Add(button);
            return button;
        }
        Action("Actualizar esquema", () => { Commit(); Draw(); });
        Action("Verificar y aplicar", Apply).IsDefault = true;
        Action("Cancelar", () => Close()).IsCancel = true;
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);
        var pages = new TabControl();
        root.Children.Add(pages);
        pages.Items.Add(new TabItem { Header = "Esquema", Content = new ScrollViewer
            { Content = drawing, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        nodeGrid = Grid(pages, "Componentes", nodes,
            ("ID", nameof(NodeRow.Id)), ("Lado", nameof(NodeRow.Side)), ("Tipo", nameof(NodeRow.Kind)),
            ("Volumen [L]", nameof(NodeRow.Liters)), ("Longitud [m]", nameof(NodeRow.Length)),
            ("Ø Start [mm]", nameof(NodeRow.StartMm)), ("Ø End [mm]", nameof(NodeRow.EndMm)),
            ("Celdas", nameof(NodeRow.Cells)), ("Frontera [bar]", nameof(NodeRow.Bar)),
            ("Frontera [K]", nameof(NodeRow.Kelvin)));
        linkGrid = Grid(pages, "Conexiones", links,
            ("ID", nameof(LinkRow.Id)), ("Nodo origen", nameof(LinkRow.From)), ("Puerto origen", nameof(LinkRow.FromPort)),
            ("Nodo destino", nameof(LinkRow.To)), ("Puerto destino", nameof(LinkRow.ToPort)), ("Componente", nameof(LinkRow.ComponentLabel)));
        runnerGrid = Grid(pages, "Ramales de cilindro", runners, ("ID", nameof(RunnerRow.Id)),
            ("Cilindro", nameof(RunnerRow.Cylinder)), ("Lado", nameof(RunnerRow.Side)), ("Volumen", nameof(RunnerRow.Volume)));
        status.Text = "Editá las filas para añadir o quitar elementos. Start y End son extremos de conducto. Mixed recibe ramales y conductos. Los enlaces con componente (compresor, turbina, wastegate, intercooler, bypass) conservan su componente; parametrizalos desde Sobrealimentación.";
        Draw();
    }

    private static DataGrid Grid<T>(TabControl pages, string title, ObservableCollection<T> rows,
        params (string Header, string Property)[] columns)
    {
        var grid = new DataGrid { ItemsSource = rows, AutoGenerateColumns = false, CanUserAddRows = true,
            CanUserDeleteRows = true, SelectionUnit = DataGridSelectionUnit.FullRow };
        foreach (var (header, property) in columns)
        {
            if (typeof(T).GetProperty(property)?.PropertyType is { IsEnum: true } enumType)
                grid.Columns.Add(new DataGridComboBoxColumn { Header = header, ItemsSource = Enum.GetValues(enumType),
                    SelectedItemBinding = new Binding(property) });
            else grid.Columns.Add(new DataGridTextColumn { Header = header, Binding = new Binding(property)
                { ValidatesOnExceptions = true } });
        }
        var panel = new DockPanel();
        var remove = new Button { Content = "Quitar fila seleccionada", HorizontalAlignment = HorizontalAlignment.Left, Margin = new(4) };
        remove.Click += (_, _) =>
        {
            if (grid.SelectedItem is T item)
            {
                grid.CancelEdit(DataGridEditingUnit.Row);
                rows.Remove(item);
            }
        };
        DockPanel.SetDock(remove, Dock.Top);
        panel.Children.Add(remove);
        panel.Children.Add(grid);
        pages.Items.Add(new TabItem { Header = title, Content = panel });
        return grid;
    }

    private bool Commit()
    {
        foreach (var grid in new[] { nodeGrid, linkGrid, runnerGrid })
            if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true))
            {
                status.Text = "Corregí el dato marcado antes de aplicar.";
                return false;
            }
        return true;
    }

    private void Apply()
    {
        if (!Commit()) return;
        try
        {
            var graph = new PhysicalGasNetwork(nodes.Select(n => n.Build()).ToArray(), links.Select(l => l.Build()).ToArray(),
                runners.Select(r => r.Build()).ToArray());
            Result = graph.Attach(configuration);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            status.Text = ex.Message;
            Draw();
        }
    }

    private void Draw()
    {
        drawing.Children.Clear();
        var shown = nodes.Where(n => !string.IsNullOrWhiteSpace(n.Id))
            .GroupBy(n => n.Id, StringComparer.Ordinal).Select(g => g.First()).ToArray();
        var positions = new Dictionary<string, Point>(StringComparer.Ordinal);
        double top = 18;
        foreach (var side in Enum.GetValues<GasNetworkSide>())
        {
            var group = shown.Where(n => n.Side == side).ToArray();
            var nominalLinks = links.Select(l => side == GasNetworkSide.Intake ? (l.From, l.To) : (l.To, l.From)).ToArray();
            var levels = new Dictionary<string, int>(StringComparer.Ordinal);
            var pending = new Queue<string>();
            foreach (var seed in group.Where(n => side == GasNetworkSide.Intake
                ? n.Kind == GasNodeKind.Boundary : runners.Any(r => r.Volume == n.Id && r.Side == side)))
                if (levels.TryAdd(seed.Id, 0)) pending.Enqueue(seed.Id);
            while (pending.TryDequeue(out var id))
                foreach (var (_, to) in nominalLinks.Where(l => l.Item1 == id && group.Any(n => n.Id == l.Item2)))
                    if (levels.TryAdd(to, levels[id] + 1)) pending.Enqueue(to);
            int disconnectedLayer = levels.Values.DefaultIfEmpty(0).Max() + 1;
            var columns = group.GroupBy(n => levels.GetValueOrDefault(n.Id, disconnectedLayer)).ToArray();
            foreach (var column in columns)
            {
                int row = 0;
                foreach (var node in column.OrderBy(n => n.Id, StringComparer.Ordinal))
                    positions[node.Id] = new(25 + 330 * column.Key, top + 78 * row++);
            }
            top += 100 + 78 * columns.Select(c => c.Count()).DefaultIfEmpty(0).Max();
        }
        var componentLabels = new List<(LinkRow Link, Point Position)>();
        foreach (var link in links)
        {
            if (!positions.TryGetValue(link.From, out var from) || !positions.TryGetValue(link.To, out var to)) continue;
            bool exhaust = shown.First(n => n.Id == link.From).Side == GasNetworkSide.Exhaust;
            bool isComponent = link.Component is not null;
            if (exhaust && !isComponent) (from, to) = (to, from);
            double offset = link.Component?.Kind == GasLinkComponentKind.Wastegate ? 40 : 20;
            bool leftToRight = from.X <= to.X;
            Point a = new(from.X + (leftToRight ? 180 : 0), from.Y + offset),
                b = new(to.X + (leftToRight ? 0 : 180), to.Y + offset);
            drawing.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y,
                Stroke = isComponent ? Brushes.DarkOrange : Brushes.SlateGray, StrokeThickness = isComponent ? 2.5 : 1.5 });
            Vector arrow = a - b;
            if (arrow.Length == 0) continue;
            arrow.Normalize();
            Vector normal = new(-arrow.Y, arrow.X);
            drawing.Children.Add(new Polygon { Fill = Brushes.SlateGray, Points = [b, b + 9 * arrow + 4 * normal, b + 9 * arrow - 4 * normal] });
            if (isComponent) componentLabels.Add((link, new((a.X + b.X) / 2, (a.Y + b.Y) / 2)));
        }
        var shafts = componentLabels.Where(c => c.Link.Component?.TurboShaftId is not null)
            .GroupBy(c => c.Link.Component!.TurboShaftId).ToArray();
        Brush[] shaftColors = [Brushes.SteelBlue, Brushes.SeaGreen, Brushes.DarkMagenta, Brushes.Firebrick];
        for (int i = 0; i < shafts.Length; i++)
        {
            var shaft = shafts[i];
            var ends = shaft.Select(c => c.Position).ToArray();
            if (ends.Length != 2) continue;
            Point a = ends.MinBy(p => p.Y), b = ends.MaxBy(p => p.Y);
            double laneOffset = (i - (shafts.Length - 1) / 2.0) * Math.Min(18, 100.0 / shafts.Length);
            var brush = shaftColors[i % shaftColors.Length];
            drawing.Children.Add(new Polyline { Points = [a, new(a.X + laneOffset, a.Y + 16), new(b.X + laneOffset, b.Y - 16), b],
                Stroke = brush, StrokeDashArray = [5, 3], StrokeThickness = 1.5 });
            AddLabel($"Eje {shaft.Key}", new((a.X + b.X) / 2 + laneOffset, (a.Y + b.Y) / 2), brush);
        }
        foreach (var (link, position) in componentLabels)
        {
            string name = link.Component!.Kind switch
            {
                GasLinkComponentKind.CompressorRoots => "Roots",
                GasLinkComponentKind.CompressorScrew => "Compresor de tornillo",
                GasLinkComponentKind.CompressorCentrifugal => "Centrífugo",
                GasLinkComponentKind.Turbine => "Turbina",
                GasLinkComponentKind.BypassRecirculation => "Recirculación",
                _ => link.ComponentLabel
            };
            AddLabel(name, position, Brushes.SaddleBrown, link.Id);
        }
        void AddLabel(string text, Point p, Brush foreground, string? tooltip = null)
        {
            var label = new TextBlock { Text = text, Foreground = foreground, Background = Brushes.WhiteSmoke, ToolTip = tooltip };
            label.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(label, p.X - label.DesiredSize.Width / 2);
            Canvas.SetTop(label, p.Y - label.DesiredSize.Height / 2);
            drawing.Children.Add(label);
        }
        foreach (var node in shown)
        {
            Point p = positions[node.Id];
            var members = runners.Where(r => r.Volume == node.Id).Select(r => r.Cylinder).ToArray();
            var banks = configuration.Architecture.Cylinders.Where(c => members.Contains(c.Id)).Select(c => c.BankId).Distinct();
            string detail = members.Length > 0 ? $"Bancada {string.Join("/", banks)} · {string.Join(", ", members)}"
                : node.Side == GasNetworkSide.Intake ? "Admisión" : "Escape";
            var label = new Button { Content = $"{node.Id}\n{node.Kind} · {detail}", Width = 180, Height = 53,
                ToolTip = node.Id };
            label.Click += (_, _) =>
            {
                if (nodeGrid.Parent is DockPanel { Parent: TabItem page } && page.Parent is TabControl tabs)
                    tabs.SelectedItem = page;
                nodeGrid.SelectedItem = node;
                nodeGrid.ScrollIntoView(node);
            };
            Canvas.SetLeft(label, p.X);
            Canvas.SetTop(label, p.Y);
            drawing.Children.Add(label);
        }
        drawing.Width = positions.Values.Select(p => p.X + 200).DefaultIfEmpty(300).Max();
        drawing.Height = top;
    }

    public sealed class NodeRow
    {
        private readonly GasNode? original;
        public string Id { get; set; } = "";
        public GasNetworkSide Side { get; set; }
        public GasNodeKind Kind { get; set; }
        public double Liters { get; set; } = 1;
        public double Length { get; set; } = .3;
        public double StartMm { get; set; } = 45;
        public double EndMm { get; set; } = 45;
        public int Cells { get; set; } = 8;
        public double Bar { get; set; } = 1.01325;
        public double Kelvin { get; set; } = 300;
        public NodeRow() { }
        internal NodeRow(GasNode node)
        {
            original = node;
            (Id, Side, Kind, Liters) = (node.Id, node.Side, node.Kind, node.VolumeM3 * 1000);
            if (node.Duct is { } d) (Length, StartMm, EndMm, Cells) =
                (d.LengthM, d.ReservoirDiameterM * 1000, d.ValveDiameterM * 1000, d.Cells);
            if (node.Reservoir is { } r) (Bar, Kelvin) = (r.PressurePa / 1e5, r.TemperatureK);
        }
        internal GasNode Build()
        {
            DuctGeometry? duct = Kind == GasNodeKind.Duct
                ? (original?.Duct ?? new(Length, StartMm / 1000, EndMm / 1000, Cells)) with
                { LengthM = Length, ReservoirDiameterM = StartMm / 1000, ValveDiameterM = EndMm / 1000, Cells = Cells }
                : null;
            Reservoir? reservoir = Kind == GasNodeKind.Boundary ? new(Bar * 1e5, Kelvin) : null;
            double volume = Kind is GasNodeKind.Duct or GasNodeKind.Boundary ? 0 : Liters / 1000;
            return new(Id.Trim(), Side, Kind, volume, duct, reservoir,
                original?.BoundaryMode ?? ExteriorBoundary.HistoricalRiemann,
                Kind == GasNodeKind.Boundary ? original?.EntranceAreaRatio : null,
                Kind == GasNodeKind.Boundary ? original?.BoundaryAirFuelRatio : null);
        }
    }

    public sealed class LinkRow
    {
        private readonly GasLinkComponent? component;
        public string Id { get; set; } = "";
        public string From { get; set; } = "";
        public GasNodePort FromPort { get; set; }
        public string To { get; set; } = "";
        public GasNodePort ToPort { get; set; }
        public string ComponentLabel => component?.Kind.ToString() ?? "—";
        internal GasLinkComponent? Component => component;
        public LinkRow() { }
        internal LinkRow(GasLink link)
        {
            (Id, From, FromPort, To, ToPort) =
                (link.Id, link.From.NodeId, link.From.Port, link.To.NodeId, link.To.Port);
            component = link.Component;
        }
        internal GasLink Build() => new(Id.Trim(), new(From.Trim(), FromPort), new(To.Trim(), ToPort)) { Component = component };
    }

    public sealed class RunnerRow
    {
        public string Id { get; set; } = "";
        public string Cylinder { get; set; } = "";
        public GasNetworkSide Side { get; set; }
        public string Volume { get; set; } = "";
        public RunnerRow() { }
        internal RunnerRow(GasRunnerLink r) => (Id, Cylinder, Side, Volume) = (r.Id, r.CylinderId, r.Side, r.VolumeId);
        internal GasRunnerLink Build() => new(Id.Trim(), Cylinder.Trim(), Side, Volume.Trim());
    }
}
