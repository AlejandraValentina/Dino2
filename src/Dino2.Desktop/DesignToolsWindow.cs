using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Dino2.Core.DesignTools;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

/// <summary>Herramientas de diseño 1.1: lumbreras, áreas-tiempo y escapes.
/// No modifica las ecuaciones del solver: reutiliza `PistonPort`,
/// la cinemática del Core y exporta geometrías compatibles avisando de
/// cualquier pérdida de representación (sin conversiones silenciosas).</summary>
internal sealed class DesignToolsWindow : Window
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly Func<TwoStrokeConfiguration?>? getConfig;
    private readonly Action<TwoStrokeConfiguration>? applyConfig;
    private readonly ObservableCollection<PortDesign> ports = [];
    private readonly ListBox portList = new();
    private readonly Canvas portCanvas = new() { Background = Brushes.White };
    private readonly Canvas chartCanvas = new() { Background = Brushes.White };
    private readonly Canvas escapeCanvas = new() { Background = Brushes.White };
    private readonly Slider pistonSlider = new() { Minimum = 0, Maximum = 360, Value = 180, TickFrequency = 10 };
    private readonly TextBlock portInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock areaInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock escapeInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Dictionary<string, FrameworkElement> f = new();
    private CylinderGeometry Geom() => new(
        Parse("bore", 54) / 1000, Parse("stroke", 54.5) / 1000, Parse("rod", 110) / 1000, Parse("cr", 14));
    private double Parse(string k, double def) => f.TryGetValue(k, out var t) && t is TextBox tb && double.TryParse(tb.Text, NumberStyles.Float, Inv, out var v) ? v : def;
    private string TextOf(string k) => f.TryGetValue(k, out var t) && t is TextBox tb ? tb.Text : "";
    private UIElement Field(string key, string label, string init, double width = 78)
    {
        var t = new TextBox { Text = init, Width = width, Margin = new Thickness(2) };
        t.TextChanged += (_, _) => RefreshAll();
        f[key] = t;
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = label, Margin = new Thickness(6, 3, 2, 3) }, t } }.Wrap();
    }

    public DesignToolsWindow(Func<TwoStrokeConfiguration?>? getConfig = null, Action<TwoStrokeConfiguration>? applyConfig = null)
    {
        this.getConfig = getConfig; this.applyConfig = applyConfig;
        Title = "Herramientas de diseño"; Width = 1240; Height = 780; MinWidth = 980; MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = Brushes.White;
        // demostración V4 54 x 54,5 x 110 (sin modificar la ingeniería del V4)
        ports.Add(new("Escape principal", PortKind.ExhaustMain, 0.027, 0.0274, 0.046, CenterAngleDeg: 90, CornerRadiusM: 0.002, ThroatM2: 0.0012, Cd: 0.74, AzimuthDeg: 90, ElevationDeg: 0));
        ports.Add(new("Escape auxiliar", PortKind.ExhaustAuxiliary, 0.032, 0.014, 0.020, CenterAngleDeg: 55, ThroatM2: 0.0003, Cd: 0.72));
        ports.Add(new("Transfer principal", PortKind.TransferMain, 0.044, 0.0104, 0.060, CenterAngleDeg: 270, CornerRadiusM: 0.001, ThroatM2: 0.0008, Cd: 0.73, AzimuthDeg: 250, ElevationDeg: 55));
        ports.Add(new("Transfer secundario", PortKind.TransferSecondary, 0.046, 0.009, 0.045, CenterAngleDeg: 215, ThroatM2: 0.0006, Cd: 0.73, AzimuthDeg: 205, ElevationDeg: 55));
        ports.Add(new("Boost", PortKind.Boost, 0.040, 0.008, 0.016, CenterAngleDeg: 90, ThroatM2: 0.00013, Cd: 0.70));
        portList.ItemsSource = ports; portList.DisplayMemberPath = nameof(PortDesign.Id);
        portList.SelectionChanged += (_, _) => { LoadEditor(); RefreshAll(); };

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Lumbreras", Content = BuildPortsTab() });
        tabs.Items.Add(new TabItem { Header = "Áreas-tiempo", Content = BuildAreaTab() });
        tabs.Items.Add(new TabItem { Header = "Cámaras de expansión", Content = BuildEscapeTab() });
        Content = tabs;
        portList.SelectedIndex = 0;
        portCanvas.SizeChanged += (_, _) => RefreshAll();
        chartCanvas.SizeChanged += (_, _) => RefreshAll();
        escapeCanvas.SizeChanged += (_, _) => RefreshAll();
        tabs.SelectionChanged += (_, _) => RefreshAll();
        Loaded += (_, _) => RefreshAll();
        SizeChanged += (_, _) => RefreshAll();
        pistonSlider.ValueChanged += (_, _) => RefreshAll();
        LoadEditor(); RefreshAll();
    }

    private PortDesign? Selected => portList.SelectedItem as PortDesign;

    private UIElement BuildPortsTab()
    {
        var editor = new StackPanel();
        editor.Children.Add(Field("bore", "Ø mm", "54")); editor.Children.Add(Field("stroke", "Carrera mm", "54.5"));
        editor.Children.Add(Field("rod", "Biela mm", "110")); editor.Children.Add(Field("cr", "CR geom.", "14"));
        editor.Children.Add(portList);
        foreach (var (k, label, init) in new[] {
            ("pid", "Id", ""), ("pkind", "Tipo (0=esc,1=aux,2=tr.ppal,3=tr.sec,4=boost,5=adm)", "0"),
            ("proof", "Techo desde PMS mm", "27"), ("ph", "Altura mm", "27.4"), ("pw", "Anchura desarrollada mm", "46"),
            ("pcenter", "Centro °", "90"), ("pcorner", "Radio esquina mm", "2"), ("pthroat", "Garganta mm²", "1200"),
            ("pcd", "Cd", "0.74"), ("paz", "Azimut conducto °", "90"), ("pel", "Elevación conducto °", "0"), ("pyaw", "Yaw °", "0") })
            editor.Children.Add(Field(k, label, init, 92));
        var btns = new WrapPanel();
        btns.Children.Add(Btn("Añadir/actualizar", ApplyEditor));
        btns.Children.Add(Btn("Eliminar", () => { if (Selected is { } s) { ports.Remove(s); RefreshAll(); } }));
        btns.Children.Add(Btn("Aplicar escape principal", () => ApplyPort(PortKind.ExhaustMain, true)));
        btns.Children.Add(Btn("Aplicar transfer principal", () => ApplyPort(PortKind.TransferMain, false)));
        btns.Children.Add(Btn("Exportar SVG", () => ExportText(PortDesigner.ExportSvg(Geom(), ports.ToList(), pistonSlider.Value), ".svg", "desarrollo.svg")));
        btns.Children.Add(Btn("Exportar PNG", ExportPng));
        btns.Children.Add(Btn("Exportar CSV", () => ExportText(PortDesigner.ExportCsv(Geom(), ports.ToList()), ".csv", "lumbreras.csv")));
        editor.Children.Add(btns);
        editor.Children.Add(portInfo);
        var right = new ScrollViewer { Content = editor, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Width = 430 };
        var left = new DockPanel();
        DockPanel.SetDock(pistonSlider, Dock.Bottom);
        var sliderLabel = new TextBlock { Text = "Ángulo del pistón (° tras PMS):" }; DockPanel.SetDock(sliderLabel, Dock.Bottom);
        left.Children.Add(pistonSlider); left.Children.Add(sliderLabel); left.Children.Add(portCanvas);
        return new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } },
            Children = { left, right } }.Also(g => Grid.SetColumn(right, 1));
    }

    private UIElement BuildAreaTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(Field("rpm", "Régimen rpm", "12000", 96));
        panel.Children.Add(Field("rpm2", "Régimen 2 rpm (comparar)", "15000", 96));
        var cdBox = new CheckBox { Content = "Cd escalar conocido (área efectiva determinada)", IsChecked = true };
        cdBox.Checked += (_, _) => RefreshAll(); cdBox.Unchecked += (_, _) => RefreshAll(); f["cdknown"] = cdBox;
        panel.Children.Add(cdBox);
        panel.Children.Add(new TextBlock { Text = "Izquierda: área (azul) y acumulada (verde) vs ángulo de la lumbrera seleccionada en Lumbreras.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) });
        panel.Children.Add(areaInfo);
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(430) } } };
        grid.Children.Add(chartCanvas);
        Grid.SetColumn(panel, 1); panel.Width = 430; grid.Children.Add(panel);
        return grid;
    }

    private ExpansionDesignInput EscapeInput() => new(
        Parse("evo", 81), 360 - Parse("evo", 81), (int)Parse("rpmT", 13000), Parse("tgases", 900),
        Parse("dhead", 42) / 1000, Parse("lhead", 147) / 1000, Parse("dbelly", 75) / 1000, Parse("dsting", 18) / 1000,
        Parse("halfD", 7), Parse("halfR", 12));

    private UIElement BuildEscapeTab()
    {
        var panel = new StackPanel();
        foreach (var (k, label, init) in new[] {
            ("evo", "EVO ° tras PMS", "81"), ("rpmT", "Régimen objetivo rpm", "13000"), ("tgases", "T gases K", "900"),
            ("dhead", "Ø colector mm", "42"), ("lhead", "Colector mm", "147"), ("dbelly", "Ø cámara mm", "75"),
            ("dsting", "Ø stinger mm", "18"), ("halfD", "Semiángulo difusor °", "7"), ("halfR", "Semiángulo contracono °", "12") })
            panel.Children.Add(Field(k, label, init, 88));
        var btns = new WrapPanel();
        btns.Children.Add(Btn("Aplicar al proyecto abierto", ApplyEscape));
        btns.Children.Add(Btn("Exportar dimensiones CSV", ExportEscapeCsv));
        btns.Children.Add(Btn("Desarrollo difusor SVG", () => { var i = EscapeInput(); var d = ExpansionDesigner.Generate(i); ExportText(ExpansionDesigner.DevelopmentSvg(i.HeaderDiameterM, i.BellyDiameterM, d.DiffuserLengthM, "Difusor"), ".svg", "difusor.svg"); }));
        btns.Children.Add(Btn("Desarrollo difusor DXF", () => { var i = EscapeInput(); var d = ExpansionDesigner.Generate(i); ExportText(ExpansionDesigner.DevelopmentDxf(i.HeaderDiameterM, i.BellyDiameterM, d.DiffuserLengthM), ".dxf", "difusor.dxf"); }));
        btns.Children.Add(Btn("Guardar A / comparar B", CompareEscape));
        panel.Children.Add(btns);
        panel.Children.Add(escapeInfo);
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(430) } } };
        grid.Children.Add(escapeCanvas); Grid.SetColumn(panel, 1); panel.Width = 430; grid.Children.Add(panel);
        return grid;
    }

    private string? escapeA;
    private void CompareEscape()
    {
        var i = EscapeInput(); var d = ExpansionDesigner.Generate(i);
        string txt = $"Ltot={d.TotalLengthM*1000:0}mm V={d.TotalVolumeM3*1e6:0}cc Nres≈{d.ResonanceRpmEstimate:0}rpm (header {d.HeaderLengthM*1000:0}, dif {d.DiffuserLengthM*1000:0}, belly {d.BellyLengthM*1000:0}, cono {d.RearConeLengthM*1000:0})";
        if (escapeA is null) { escapeA = txt; escapeInfo.Text = "A guardada: " + txt; }
        else escapeInfo.Text = $"A: {escapeA}\nB: {txt}";
    }

    private void ApplyPort(PortKind kind, bool isExhaust)
    {
        var p = ports.FirstOrDefault(x => x.Kind == kind);
        var cfg = getConfig?.Invoke();
        if (p is null || cfg is null || applyConfig is null)
        { portInfo.Text = cfg is null ? "Sin proyecto 2T abierto: abra o cree un documento 2T para aplicar la geometría." : $"No hay lumbrera de tipo {kind} para aplicar."; return; }
        var (port, perdidas) = p.ToPistonPort();
        var nuevo = isExhaust ? cfg with { Exhaust = port } : cfg with { Transfer = port };
        applyConfig(nuevo);
        portInfo.Text = $"{p.Id} aplicada al proyecto." + (perdidas.Count > 0 ? " Avisos: " + string.Join("; ", perdidas) : "")
            + " Los demás tipos (auxiliares, boost, admisión por pistón) no se transfieren: el solver 1.0 no los representa como lumbreras agregadas.";
    }

    private void ApplyEscape()
    {
        var cfg = getConfig?.Invoke();
        if (cfg is null || applyConfig is null) { escapeInfo.Text = "Sin proyecto 2T abierto."; return; }
        var i = EscapeInput(); var d = ExpansionDesigner.Generate(i);
        applyConfig(cfg with { Expansion = ExpansionDesigner.ToExpansionChamber(d, i) });
        escapeInfo.Text = $"Escape aplicado: total {d.TotalLengthM*1000:0} mm, volumen {d.TotalVolumeM3*1e6:0} cc. " + string.Join(" ", d.Avisos);
    }

    private void ApplyEditor()
    {
        try
        {
            var np = new PortDesign(TextOf("pid"),
                (PortKind)(int)Parse("pkind", 0), Parse("proof", 27) / 1000, Parse("ph", 20) / 1000, Parse("pw", 40) / 1000,
                Parse("pcenter", 0), Parse("pcorner", 0) / 1000, Parse("pthroat", 0) / 1e6, Parse("pcd", 0.7),
                Parse("paz", 0), Parse("pel", 0), Parse("pyaw", 0));
            np.Validate();
            int idx = Selected is null ? -1 : ports.IndexOf(Selected);
            if (idx >= 0) ports[idx] = np; else ports.Add(np);
            portList.SelectedItem = np;
        }
        catch (Exception ex) { portInfo.Text = "Error: " + ex.Message; }
        RefreshAll();
    }

    private void LoadEditor()
    {
        if (Selected is not { } p) return;
        void Set(string k, double v) { if (f.TryGetValue(k, out var t) && t is TextBox tb) tb.Text = v.ToString("0.###", Inv); }
        if (f.TryGetValue("pid", out var pidEl) && pidEl is TextBox pidTb) pidTb.Text = p.Id;
        Set("pkind", (int)p.Kind); Set("proof", p.RoofM * 1000); Set("ph", p.HeightM * 1000);
        Set("pw", p.WidthM * 1000); Set("pcenter", p.CenterAngleDeg); Set("pcorner", p.CornerRadiusM * 1000);
        Set("pthroat", p.ThroatM2 * 1e6); Set("pcd", p.Cd); Set("paz", p.AzimuthDeg ?? 0); Set("pel", p.ElevationDeg ?? 0); Set("pyaw", p.YawDeg ?? 0);
    }

    private void RefreshAll()
    {
        try { RefreshPorts(); RefreshAreas(); RefreshEscape(); }
        catch (Exception ex) { portInfo.Text = "Error: " + ex.Message; }
    }

    private void RefreshPorts()
    {
        var g = Geom();
        portCanvas.Children.Clear();
        if (portCanvas.ActualWidth < 50) return;
        double W = portCanvas.ActualWidth, H = portCanvas.ActualHeight;
        double yMax = g.StrokeM * 1.12;
        double X(double ang) => W * (((ang % 360) + 360) % 360) / 360;
        double Y(double dist) => H * dist / yMax; // 0 (PMS) arriba, PMI abajo
        var cols = new[] { Brushes.Tomato, Brushes.SteelBlue, Brushes.SeaGreen, Brushes.Goldenrod, Brushes.MediumPurple, Brushes.Gray };
        int i = 0;
        foreach (var p in ports)
        {
            double half = PortDesigner.Evaluate(g, p).AngularHalfWidthDeg;
            double x0 = X(p.CenterAngleDeg - half), x1 = X(p.CenterAngleDeg + half);
            var rects = x1 >= x0 ? new[] { (x0, x1) } : new[] { (x0, W), (0.0, x1) };
            foreach (var (rx0, rx1) in rects)
            {
                var r = new Rectangle { Fill = cols[i++ % cols.Length], Opacity = 0.55, Stroke = Brushes.Black,
                    Width = Math.Max(1, rx1 - rx0), Height = Math.Max(1, Y(p.RoofM + p.HeightM) - Y(p.RoofM)) };
                Canvas.SetLeft(r, rx0); Canvas.SetTop(r, Y(p.RoofM)); portCanvas.Children.Add(r);
            }
            var tb = new TextBlock { Text = p.Id, FontSize = 11 };
            Canvas.SetLeft(tb, Math.Min(x0 > x1 ? 0 : x0, W - 90)); Canvas.SetTop(tb, Math.Max(0, Y(p.RoofM) - 16));
            portCanvas.Children.Add(tb);
        }
        double pistY = Y(DesignKinematics.TravelFromTdc(g, pistonSlider.Value));
        var line = new Line { X1 = 0, X2 = W, Y1 = pistY, Y2 = pistY, Stroke = Brushes.Red, StrokeThickness = 2 };
        portCanvas.Children.Add(line);
        var sb = new System.Text.StringBuilder();
        foreach (var p in ports)
        {
            var d = PortDesigner.Evaluate(g, p);
            sb.AppendLine($"{p.Id}: abre {d.OpeningDeg:0.#}°, cierra {d.ClosingDeg:0.#}°, duración {d.DurationDeg:0.#}°, "
                + $"área máx {d.MaxGeometricAreaM2*1e4:0.00} cm², anchura desarrollada {d.DevelopedWidthM*1000:0} mm / cuerda {d.ChordWidthM*1000:0.0} mm (Ø {d.WidthBoreRatio:0.00})");
        }
        var ex = ports.FirstOrDefault(p => p.Kind == PortKind.ExhaustMain);
        var tr = ports.FirstOrDefault(p => p.Kind == PortKind.TransferMain);
        if (ex is not null && tr is not null)
            sb.AppendLine($"Blowdown EVO→TPO: {PortDesigner.BlowdownDeg(g, ex, tr):0.#}° · CR atrapada: {PortDesigner.TrappedCompressionRatio(g, ex):0.00}");
        foreach (var (a, b, ov) in PortDesigner.DetectOverlaps(g, ports.ToList()))
            sb.AppendLine($"⚠ Solape {a}–{b}: {ov:0.#}° circunferenciales (orientativo, no certificación mecánica).");
        portInfo.Text = sb.ToString();
    }

    private void RefreshAreas()
    {
        chartCanvas.Children.Clear();
        if (Selected is not { } p || chartCanvas.ActualWidth < 50) { areaInfo.Text = "Seleccione una lumbrera en la pestaña Lumbreras."; return; }
        var g = Geom();
        int rpm = (int)Parse("rpm", 12000);
        bool cdKnown = f.TryGetValue("cdknown", out var cb) ? cb is CheckBox { IsChecked: true } : true;
        var r = AreaTimeCalculator.Compute(g, p, rpm, cdConocido: cdKnown);
        double W = chartCanvas.ActualWidth, H = chartCanvas.ActualHeight;
        double maxA = r.Samples.Max(s => s.AreaM2);
        var pts = new PointCollection(); var cum = new PointCollection(); double acc = 0;
        foreach (var (ang, a) in r.Samples)
        {
            pts.Add(new Point(W * ang / 360, H - (maxA > 0 ? a / maxA : 0) * (H - 30) - 10));
            acc += a * 0.25; cum.Add(new Point(W * ang / 360, H - (r.AreaAngleM2Deg > 0 ? acc / r.AreaAngleM2Deg : 0) * (H - 30) - 10));
        }
        chartCanvas.Children.Add(new Polyline { Points = pts, Stroke = Brushes.SteelBlue, StrokeThickness = 2 });
        chartCanvas.Children.Add(new Polyline { Points = cum, Stroke = Brushes.SeaGreen, StrokeThickness = 2 });
        int rpm2 = (int)Parse("rpm2", 15000);
        var r2 = AreaTimeCalculator.Compute(g, p, rpm2, cdConocido: cdKnown);
        areaInfo.Text = $"{p.Id} a {rpm} rpm: área-ángulo {r.AreaAngleM2Deg*1e4:0.0} cm²·° · área-tiempo {r.AreaTimeM2S*1e4:0.000} cm²·s · "
            + $"específica {r.SpecificTimeAreaSM:0.000} s/m · efectiva {(r.EffectiveAreaTimeM2S is { } e ? (e*1e4).ToString("0.000", Inv) + " cm²·s" : "no determinada (Cd dependiente de presiones no conocido)")}. "
            + $"A {rpm2} rpm el área-tiempo es {r2.AreaTimeM2S/r.AreaTimeM2S:0.000}× (inversa del régimen, misma geometría). "
            + $"Convenciones: dt=dθ/(6N); específica = área-tiempo/V_barrida.";
    }

    private void RefreshEscape()
    {
        escapeCanvas.Children.Clear();
        var i = EscapeInput(); var d = ExpansionDesigner.Generate(i);
        if (escapeCanvas.ActualWidth < 50) { escapeInfo.Text = EscapeText(d); return; }
        double W = escapeCanvas.ActualWidth, H = escapeCanvas.ActualHeight;
        double total = Math.Max(d.TotalLengthM, 0.01);
        double scaleX = (W - 40) / total, scaleR = (H / 2 - 30) / Math.Max(i.BellyDiameterM, 0.01);
        double x = 20;
        void Seg(double len, double d0, double d1, Brush fill)
        {
            var pts = new PointCollection {
                new(x, H/2 - d0/2*scaleR), new(x + len*scaleX, H/2 - d1/2*scaleR),
                new(x + len*scaleX, H/2 + d1/2*scaleR), new(x, H/2 + d0/2*scaleR) };
            escapeCanvas.Children.Add(new Polygon { Points = pts, Fill = fill, Stroke = Brushes.Black });
            x += len * scaleX;
        }
        Seg(d.HeaderLengthM, i.HeaderDiameterM, i.HeaderDiameterM, Brushes.LightBlue);
        Seg(d.DiffuserLengthM, i.HeaderDiameterM, i.BellyDiameterM, Brushes.LightSteelBlue);
        Seg(d.BellyLengthM, i.BellyDiameterM, i.BellyDiameterM, Brushes.LightBlue);
        Seg(d.RearConeLengthM, i.BellyDiameterM, i.StingerDiameterM, Brushes.Tan);
        Seg(d.StingerLengthM, i.StingerDiameterM, i.StingerDiameterM, Brushes.Gray);
        escapeInfo.Text = EscapeText(d);
    }

    private string EscapeText(ExpansionDesign d) =>
        $"Colector {d.HeaderLengthM*1000:0} mm · difusor {d.DiffuserLengthM*1000:0} mm · cámara {d.BellyLengthM*1000:0} mm · "
        + $"contracono {d.RearConeLengthM*1000:0} mm · stinger {d.StingerLengthM*1000:0} mm\n"
        + $"Total {d.TotalLengthM*1000:0} mm · vértice al puerto {d.ApexLengthM*1000:0} mm · volumen {d.TotalVolumeM3*1e6:0} cc · "
        + $"resonancia estimada ≈{d.ResonanceRpmEstimate:0} rpm (método de tiempos de onda, no escape óptimo validado)\n"
        + string.Join("\n", d.Avisos.Select(a => "⚠ " + a));

    private void ExportEscapeCsv()
    {
        var i = EscapeInput(); var d = ExpansionDesigner.Generate(i);
        ExportText($"tramo,longitud_mm,diametro_entrada_mm,diametro_salida_mm\ncolector,{d.HeaderLengthM*1000:0.0},{i.HeaderDiameterM*1000:0.0},{i.HeaderDiameterM*1000:0.0}\ndifusor,{d.DiffuserLengthM*1000:0.0},{i.HeaderDiameterM*1000:0.0},{i.BellyDiameterM*1000:0.0}\ncamara,{d.BellyLengthM*1000:0.0},{i.BellyDiameterM*1000:0.0},{i.BellyDiameterM*1000:0.0}\ncontracono,{d.RearConeLengthM*1000:0.0},{i.BellyDiameterM*1000:0.0},{i.StingerDiameterM*1000:0.0}\nstinger,{d.StingerLengthM*1000:0.0},{i.StingerDiameterM*1000:0.0},{i.StingerDiameterM*1000:0.0}\n", ".csv", "escape.csv");
    }

    private Button Btn(string texto, Action act)
    {
        var b = new Button { Content = texto, Margin = new Thickness(3), Padding = new Thickness(8, 4, 8, 4) };
        b.Click += (_, _) => act();
        return b;
    }

    private void ExportText(string contenido, string filtro, string nombre)
    {
        var dlg = new SaveFileDialog { Filter = filtro, FileName = nombre };
        if (dlg.ShowDialog() == true) File.WriteAllText(dlg.FileName, contenido, System.Text.Encoding.UTF8);
    }

    private void ExportPng()
    {
        var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = "desarrollo.png" };
        if (dlg.ShowDialog() != true) return;
        double W = Math.Max(portCanvas.ActualWidth, 600), H = Math.Max(portCanvas.ActualHeight, 400);
        var bmp = new RenderTargetBitmap((int)W, (int)H, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(portCanvas);
        using var s = File.Create(dlg.FileName);
        new PngBitmapEncoder().SaveWith(bmp, s);
    }
}

internal static class DesignToolsUiHelpers
{
    public static T Also<T>(this T v, Action<T> f) { f(v); return v; }
    public static UIElement Wrap(this StackPanel p) => p;
}

internal static class PngBitmapEncoderExtensions
{
    public static void SaveWith(this PngBitmapEncoder enc, System.Windows.Media.Imaging.BitmapSource src, Stream s)
    { enc.Frames.Add(BitmapFrame.Create(src)); enc.Save(s); }
}
