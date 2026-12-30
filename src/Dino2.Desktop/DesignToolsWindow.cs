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
using Dino2.Core.GasDynamics;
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
    private TabControl? designTabs;

    internal void SelectSection(int index)
    {
        if (designTabs is not null && index >= 0 && index < designTabs.Items.Count)
            designTabs.SelectedIndex = index;
        RefreshAll();
    }
    private CylinderGeometry Geom() => new(
        Parse("bore", 54) / 1000, Parse("stroke", 54.5) / 1000, Parse("rod", 110) / 1000, Parse("cr", 14));
    private double Parse(string k, double def)
    {
        if (!f.TryGetValue(k, out var t)) return def;
        if (t is ComboBox cb) return cb.SelectedIndex >= 0 ? cb.SelectedIndex : def;
        if (t is TextBox tb && double.TryParse(tb.Text, NumberStyles.Float, Inv, out var v) && double.IsFinite(v)) return v;
        throw new FormatException($"El campo '{k}' debe contener un número finito. Use punto como separador decimal.");
    }

    private UIElement ComboField(string key, string label, params string[] options)
    {
        var combo = new ComboBox { Width = 210, Margin = new Thickness(2), SelectedIndex = 0 };
        foreach (string option in options) combo.Items.Add(option);
        combo.SelectionChanged += (_, _) => RefreshAll();
        f[key] = combo;
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = label, Margin = new Thickness(6, 3, 2, 3) }, combo } }.Wrap();
    }

    private void SetFieldValue(string key, double value)
    {
        if (!f.TryGetValue(key, out var t)) return;
        if (t is TextBox tb) tb.Text = value.ToString("0.###", Inv);
        else if (t is ComboBox cb) cb.SelectedIndex = Math.Clamp((int)value, 0, Math.Max(0, cb.Items.Count - 1));
    }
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
        designTabs = tabs;
        tabs.Items.Add(new TabItem { Header = "Lumbreras", Content = BuildPortsTab() });
        tabs.Items.Add(new TabItem { Header = "Áreas-tiempo", Content = BuildAreaTab() });
        tabs.Items.Add(new TabItem { Header = "Cámaras de expansión", Content = BuildEscapeTab() });
        tabs.Items.Add(new TabItem { Header = "Admisión y combustión", Content = BuildAdmissionTab() });
        tabs.Items.Add(new TabItem { Header = "Escape avanzado 1.3", Content = BuildAdvancedTab() });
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
        editor.Children.Add(new TextBlock { Text = "Geometría de demostración (54 × 54,5 mm): ajustala y aplicala al proyecto 2T abierto con los botones de abajo.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 2, 6, 6), FontWeight = FontWeights.SemiBold });
        editor.Children.Add(Field("bore", "Ø mm", "54")); editor.Children.Add(Field("stroke", "Carrera mm", "54.5"));
        editor.Children.Add(Field("rod", "Biela mm", "110")); editor.Children.Add(Field("cr", "CR geom.", "14"));
        editor.Children.Add(portList);
        foreach (var (k, label, init) in new[] {
            ("pid", "Id", ""),
            ("proof", "Techo desde PMS mm", "27"), ("ph", "Altura mm", "27.4"), ("pw", "Anchura desarrollada mm", "46"),
            ("pcenter", "Centro °", "90"), ("pcorner", "Radio esquina mm", "2"), ("pthroat", "Garganta mm²", "1200"),
            ("pcd", "Cd", "0.74"), ("paz", "Azimut conducto °", "90"), ("pel", "Elevación conducto °", "0"), ("pyaw", "Yaw °", "0") })
            editor.Children.Add(Field(k, label, init, 92));
        editor.Children.Add(ComboField("pkind", "Tipo de lumbrera", "Escape principal", "Escape auxiliar", "Transfer principal", "Transfer secundario", "Boost", "Admisión"));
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
        var right = new ScrollViewer { Content = editor, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Width = 340 };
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
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(340) } } };
        grid.Children.Add(chartCanvas);
        Grid.SetColumn(panel, 1); panel.Width = 340; grid.Children.Add(panel);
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
        var grid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(340) } } };
        grid.Children.Add(escapeCanvas); Grid.SetColumn(panel, 1); panel.Width = 340; grid.Children.Add(panel);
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
        void Set(string k, double v) => SetFieldValue(k, v);
        if (f.TryGetValue("pid", out var pidEl) && pidEl is TextBox pidTb) pidTb.Text = p.Id;
        Set("pkind", (int)p.Kind); Set("proof", p.RoofM * 1000); Set("ph", p.HeightM * 1000);
        Set("pw", p.WidthM * 1000); Set("pcenter", p.CenterAngleDeg); Set("pcorner", p.CornerRadiusM * 1000);
        Set("pthroat", p.ThroatM2 * 1e6); Set("pcd", p.Cd); Set("paz", p.AzimuthDeg ?? 0); Set("pel", p.ElevationDeg ?? 0); Set("pyaw", p.YawDeg ?? 0);
    }

    private readonly TextBlock admInfo = new() { TextWrapping = TextWrapping.Wrap };

    private UIElement BuildAdmissionTab()
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = "Sistema de admisión (aplicar al proyecto 2T abierto; sin híbridos):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 4) });
        var btns = new WrapPanel();
        btns.Children.Add(Btn("Láminas estáticas", () => ApplyAdmission(c => c with { RotaryIntake = null, PistonIntake = null, Reed = c.Reed with { DynamicLeaf = null } })));
        btns.Children.Add(Btn("Láminas dinámicas (editor abajo)", ApplyDynamicReed));
        btns.Children.Add(Btn("Disco rotativo", ApplyRotary));
        btns.Children.Add(Btn("Admisión por pistón", ApplyPiston));
        panel.Children.Add(btns);
        panel.Children.Add(new TextBlock { Text = "Admisión por pistón (ventana sobre la falda; centrada en PMS):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
        foreach (var (k, label, init) in new[] {
            ("a_roof", "Techo desde PMS mm", "48"), ("a_h", "Altura mm", "10"), ("a_w", "Anchura mm", "28"),
            ("a_skirt", "Falda mm", "30"), ("a_throat", "Garganta mm²", "280"), ("a_cd", "Cd directo", "0.72"), ("a_cdr", "Cd inverso", "0.65") })
            panel.Children.Add(Field(k, label, init, 84));
        panel.Children.Add(new TextBlock { Text = "Disco rotativo:", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
        foreach (var (k, label, init) in new[] {
            ("d_open", "Apertura °", "300"), ("d_close", "Cierre °", "120"), ("d_ri", "Radio int. mm", "12"),
            ("d_ro", "Radio ext. mm", "34"), ("d_win", "Ventana °", "70"), ("d_cdf", "Cd directo", "0.70"), ("d_cdr", "Cd inverso", "0.65") })
            panel.Children.Add(Field(k, label, init, 84));
        panel.Children.Add(new TextBlock { Text = "Lámina dinámica (viga en voladizo, 1er modo):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
        foreach (var (k, label, init) in new[] {
            ("r_len", "Longitud mm", "38"), ("r_wid", "Anchura mm", "22.7"), ("r_thk", "Espesor mm", "0.42"),
            ("r_mod", "Módulo GPa", "21.5"), ("r_rho", "Densidad kg/m³", "1850"), ("r_zeta", "Amortiguamiento ζ", "0.05"),
            ("r_stop", "Tope mm", "6"), ("r_petals", "Pétalos", "6"), ("r_dp", "Δp de referencia Pa", "5000") })
            panel.Children.Add(Field(k, label, init, 84));
        panel.Children.Add(new TextBlock { Text = "Combustión:", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) });
        panel.Children.Add(Field("c_turb", "C_turb (u′/c_m, experimental)", "1.5", 84));
        var cbtns = new WrapPanel();
        cbtns.Children.Add(Btn("Usar Wiebe (predeterminada)", () => ApplyAdmission(c => c with { TurbulentCombustion = null })));
        cbtns.Children.Add(Btn("Usar turbulenta experimental", () => ApplyAdmission(c => c with { TurbulentCombustion = new TwoStrokeTurbulentCombustion(Parse("c_turb", 1.5)) })));
        panel.Children.Add(cbtns);
        panel.Children.Add(admInfo);
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void ApplyAdmission(Func<TwoStrokeConfiguration, TwoStrokeConfiguration> cambio, TextBlock? feedback = null)
    {
        feedback ??= admInfo;
        var cfg = getConfig?.Invoke();
        if (cfg is null || applyConfig is null) { feedback.Text = "Abra un proyecto 2T para aplicar los cambios."; return; }
        try
        {
            var updated = cambio(cfg);
            updated.Validate();
            applyConfig(updated);
            RefreshAdmission();
            RefreshAdvancedInfo();
        }
        catch (Exception ex) { feedback.Text = "Rechazado. " + ex.Message; }
    }

    private void ApplyPiston() => ApplyAdmission(c => c with
    {
        RotaryIntake = null,
        Reed = c.Reed with { DynamicLeaf = null, DischargeMap = null, ReverseDischargeMap = null },
        PistonIntake = new PistonIntake(
            new PistonPort(Parse("a_roof", 48) / 1000, Parse("a_h", 10) / 1000, Parse("a_w", 28) / 1000,
                Parse("a_throat", 280) / 1e6, Parse("a_cd", 0.72)),
            Parse("a_skirt", 30) / 1000, Parse("a_cdr", 0.65))
    });

    private void ApplyRotary() => ApplyAdmission(c => c with
    {
        PistonIntake = null,
        RotaryIntake = new RotaryIntake(Parse("d_open", 300), Parse("d_close", 120),
            Parse("d_ri", 12) / 1000, Parse("d_ro", 34) / 1000, Parse("d_win", 70),
            Parse("d_cdf", 0.7), Parse("d_cdr", 0.65))
    });

    private ReedLeaf LeafFromFields(double aModal)
    {
        double len = Parse("r_len", 38) / 1000, wid = Parse("r_wid", 22.7) / 1000, thk = Parse("r_thk", 0.42) / 1000;
        var probe = new ReedLeaf(len, wid, thk, Parse("r_rho", 1850), Parse("r_mod", 21.5) * 1e9,
            Parse("r_zeta", 0.05), Parse("r_stop", 6) / 1000, aModal > 0 ? aModal : 0.00025)
        { PetalCount = Math.Max(1, (int)Parse("r_petals", 6)) };
        return probe;
    }

    private void ApplyDynamicReed()
    {
        var probe = LeafFromFields(0);
        double aModal = probe.ModalEffectivePressureAreaM2(0.004, Math.Max(0.001, probe.LengthM - 0.004), probe.WidthM);
        var leaf = LeafFromFields(aModal);
        ApplyAdmission(c => c with { RotaryIntake = null, PistonIntake = null, Reed = c.Reed with { DynamicLeaf = leaf } });
    }

    private void RefreshAdmission()
    {
        var cfg = getConfig?.Invoke();
        string sistema = cfg?.PistonIntake is not null ? "pistón" : cfg?.RotaryIntake is not null ? "disco rotativo"
            : cfg?.Reed.DynamicLeaf is not null ? "láminas dinámicas" : "láminas estáticas";
        var leaf = LeafFromFields(0);
        double aModal = 0;
        try { aModal = leaf.ModalEffectivePressureAreaM2(0.004, Math.Max(0.001, leaf.LengthM - 0.004), leaf.WidthM); } catch (Exception ex) { admInfo.Text = "Error lámina: " + ex.Message; return; }
        double dp = Parse("r_dp", 5000);
        double liftEst = Math.Min(leaf.LimitM, dp * aModal / leaf.TipStiffnessNPerM);
        var disk = new RotaryIntake(Parse("d_open", 300), Parse("d_close", 120), Parse("d_ri", 12) / 1000,
            Parse("d_ro", 34) / 1000, Parse("d_win", 70), 0.7, 0.65);
        admInfo.Text =
            $"Sistema en el proyecto abierto: {sistema}. Combustión: {(cfg?.TurbulentCombustion is null ? "Wiebe (predeterminada)" : "turbulenta EXPERIMENTAL")}.\n"
            +             $"Lámina: masa {leaf.TotalMassKg*1000:0.0} g, modal {leaf.ModalMassKg*1000:0.00} g, rigidez punta {leaf.TipStiffnessNPerM:0} N/m, "
            + $"frecuencia natural {leaf.NaturalFrequencyHz:0} Hz, área modal {aModal*1e4:0.0} cm², alzada estática a {dp:0} Pa ≈ {liftEst*1000:0.0} mm (primer modo; sin segundo modo).\n"
            + $"Disco: duración {disk.DurationDeg:0}°, área a {pistonSlider.Value:0}° = {disk.GeometricAreaM2(pistonSlider.Value)*1e4:0.00} cm² (deslizador de Lumbreras).";
    }

    private void RefreshAll()
    {
        try { RefreshPorts(); RefreshAreas(); RefreshEscape(); RefreshAdmission(); RefreshAdvancedInfo(); }
        catch (Exception ex)
        {
            TextBlock status = designTabs?.SelectedIndex switch
            {
                1 => areaInfo,
                2 => escapeInfo,
                3 => admInfo,
                4 => advInfo,
                _ => portInfo
            };
            status.Text = "Error: " + ex.Message;
        }
    }

    private readonly ObservableCollection<AuxiliaryExhaustPort> auxPorts = [];
    private readonly ObservableCollection<BoostPortDefinition> boostDefs = [];
    private readonly ListBox auxList = new();
    private readonly ListBox boostList = new();
    private readonly TextBlock advInfo = new() { TextWrapping = TextWrapping.Wrap };

    private UIElement BuildAdvancedTab()
    {
        var panel = new StackPanel();
        TextBlock Head(string text) => new() { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 2) };
        panel.Children.Add(new TextBlock { Text = "Escape avanzado y modelos 1.3 (aplicar al proyecto 2T abierto):", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 4) });
        panel.Children.Add(Head("Powervalve (ley de apertura por régimen):"));
        foreach (var (k, label, init) in new[] {
            ("pv_open", "Abre desde rpm", "4000"), ("pv_full", "Abierta desde rpm", "8000"),
            ("pv_closed", "Fracción cubierta cerrada", "0.45") })
            panel.Children.Add(Field(k, label, init, 84));
        panel.Children.Add(ComboField("pv_mode", "Modo de apertura", "Desplazar el techo", "Escalar la altura"));
        panel.Children.Add(ComboField("pv_aux", "También en auxiliares", "No", "Sí"));
        var pvBtns = new WrapPanel();
        pvBtns.Children.Add(Btn("Aplicar/utilizar ley", ApplyPowervalve));
        pvBtns.Children.Add(Btn("Fija abierta", () => ApplyAdmission(c => c with { Powervalve = (c.Powervalve ?? new Powervalve(Parse("pv_open", 4000), Parse("pv_full", 8000), Parse("pv_closed", .45))) with { FixedOpenFraction = 1 } })));
        pvBtns.Children.Add(Btn("Fija cerrada", () => ApplyAdmission(c => c with { Powervalve = (c.Powervalve ?? new Powervalve(Parse("pv_open", 4000), Parse("pv_full", 8000), Parse("pv_closed", .45))) with { FixedOpenFraction = 0 } })));
        pvBtns.Children.Add(Btn("Quitar válvula", () => ApplyAdmission(c => c with { Powervalve = null })));
        panel.Children.Add(pvBtns);
        panel.Children.Add(Head("Escapes auxiliares y colector común:"));
        auxList.ItemsSource = auxPorts; auxList.DisplayMemberPath = nameof(AuxiliaryExhaustPort.Id);
        panel.Children.Add(auxList);
        foreach (var (k, label, init) in new[] {
            ("aux_id", "Id auxiliar", "aux-der"), ("aux_roof", "Techo desde PMS mm", "34"), ("aux_h", "Altura mm", "16"),
            ("aux_w", "Anchura mm", "20"), ("aux_throat", "Garganta mm²", "300"), ("aux_cd", "Cd", "0.72"),
            ("br_len", "Conducto propio: longitud mm (0=directo)", "0"), ("br_diam", "Conducto propio: Ø mm", "30"),
            ("br_cells", "Conducto propio: celdas", "12") })
            panel.Children.Add(Field(k, label, init, 84));
        panel.Children.Add(Field("junc_vol", "Volumen de unión L", "1.2", 84));
        foreach (var (k, label, init) in new[] {
            ("mb_len", "Conducto principal: longitud mm (0=directo)", "0"), ("mb_diam", "Conducto principal: Ø mm", "35"),
            ("mb_cells", "Conducto principal: celdas", "12") })
            panel.Children.Add(Field(k, label, init, 84));
        var auxBtns = new WrapPanel();
        auxBtns.Children.Add(Btn("Añadir/actualizar auxiliar", () =>
        {
            try
            {
                var aux = AuxFromFields();
                int idx = auxPorts.ToList().FindIndex(a => a.Id == aux.Id);
                if (idx >= 0) auxPorts[idx] = aux; else auxPorts.Add(aux);
                auxList.SelectedItem = aux;
            }
            catch (Exception ex) { advInfo.Text = "Error: " + ex.Message; }
        }));
        auxBtns.Children.Add(Btn("Eliminar auxiliar", () => { if (auxList.SelectedItem is AuxiliaryExhaustPort a) auxPorts.Remove(a); }));
        auxBtns.Children.Add(Btn("Aplicar escapes avanzados", ApplyAdvanced));
        auxBtns.Children.Add(Btn("Quitar avanzados", () => ApplyAdmission(c => c with { AdvancedExhaust = null })));
        panel.Children.Add(auxBtns);
        panel.Children.Add(Head("Boost ports (cárter→cilindro):"));
        boostList.ItemsSource = boostDefs; boostList.DisplayMemberPath = nameof(BoostPortDefinition.Id);
        panel.Children.Add(boostList);
        foreach (var (k, label, init) in new[] {
            ("b_id", "Id boost", "boost"), ("b_roof", "Techo desde PMS mm", "48"), ("b_h", "Altura mm", "4"),
            ("b_w", "Anchura mm", "30"), ("b_throat", "Garganta mm²", "200"), ("b_cd", "Cd", "0.70") })
            panel.Children.Add(Field(k, label, init, 84));
        var bBtns = new WrapPanel();
        bBtns.Children.Add(Btn("Añadir/actualizar boost", () =>
        {
            try
            {
                var boost = new BoostPortDefinition(TextOf("b_id"), PortFrom("b"));
                int idx = boostDefs.ToList().FindIndex(b => b.Id == boost.Id);
                if (idx >= 0) boostDefs[idx] = boost; else boostDefs.Add(boost);
                boostList.SelectedItem = boost;
            }
            catch (Exception ex) { advInfo.Text = "Error: " + ex.Message; }
        }));
        bBtns.Children.Add(Btn("Eliminar boost", () => { if (boostList.SelectedItem is BoostPortDefinition b) boostDefs.Remove(b); }));
        bBtns.Children.Add(Btn("Aplicar boosts", () => ApplyAdmission(c => c with { BoostPorts = boostDefs.Count > 0 ? boostDefs.ToList() : null })));
        bBtns.Children.Add(Btn("Quitar boosts", () => ApplyAdmission(c => c with { BoostPorts = null })));
        panel.Children.Add(bBtns);
        panel.Children.Add(Head("Barrido geométrico experimental"));
        panel.Children.Add(Field("geo_t", "Tiempo de penetración (ms)", "1.2", 84));
        panel.Children.Add(Field("geo_speed", "Velocidad del chorro (m/s)", "30", 84));
        panel.Children.Add(Field("geo_momentum", "Flujo de impulso de referencia (N)", "2", 84));
        panel.Children.Add(Field("geo_rho", "Densidad del entorno (kg/m³)", "1.1", 84));
        panel.Children.Add(Btn("Generar perfil desde transfers con geometría de chorro", ApplyGeometricProfile));
        panel.Children.Add(Head("Detonación (indicador experimental)"));
        panel.Children.Add(Field("knock_on", "ON de la correlación (PRF 80–100)", "95", 84));
        var kBtns = new WrapPanel();
        kBtns.Children.Add(Btn("Activar indicador knock", () => ApplyAdmission(c => c with { Knock = new TwoStrokeKnockOptions(Parse("knock_on", 95)) })));
        kBtns.Children.Add(Btn("Quitar knock", () => ApplyAdmission(c => c with { Knock = null })));
        kBtns.Children.Add(Btn("Volver a Wiebe", () => ApplyAdmission(c => c with { EntrainmentCombustion = null, TurbulentCombustion = null })));
        panel.Children.Add(kBtns);
        panel.Children.Add(Btn("Cargar estado del proyecto abierto", LoadAdvanced));
        panel.Children.Add(advInfo);
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private PistonPort PortFrom(string prefix) => new(
        Parse(prefix + "_roof", 30) / 1000, Parse(prefix + "_h", 10) / 1000, Parse(prefix + "_w", 20) / 1000,
        Parse(prefix + "_throat", 300) / 1e6, Parse(prefix + "_cd", .7));

    private AuxiliaryExhaustPort AuxFromFields()
    {
        double len = Parse("br_len", 0);
        return new(TextOf("aux_id"), PortFrom("aux"),
            len > 0 ? new DuctGeometry(len / 1000, Parse("br_diam", 30) / 1000, Parse("br_diam", 30) / 1000,
                Math.Max(3, (int)Parse("br_cells", 12))) : null);
    }

    private void ApplyGeometricProfile() => ApplyAdmission(c =>
    {
        if (c.IndependentTransfers is not { } transfers || transfers.Paths.Any(path => path.Jet is null))
            throw new ArgumentException("Declare TransferJet en cada transfer independiente desde el editor de Configuración avanzada.");
        var jets = transfers.Paths.Select(path =>
        {
            var face = path.CylinderFace ?? c.Transfer;
            var jet = path.Jet!;
            double azimuth = ((jet.AzimuthDeg + 180) % 360 + 360) % 360 - 180;
            return new ScavengingJetInput(azimuth, face.RoofM + face.HeightM / 2,
                path.AreaFraction, jet.ElevationDeg, jet.YawDeg);
        }).ToArray();
        var profile = GeometricScavenging2T.BuildProfile("geometrico", c.Geometry, c.EffectiveExhaustPort(c.Speeds.Start),
            jets, Parse("geo_t", 1.2) / 1000, Parse("geo_speed", 30), Parse("geo_momentum", 2), Parse("geo_rho", 1.1));
        return c with { CustomBlairProfile = profile, Blair1990Scavenging = null, Scavenging = null, FreshExtractionRatio = 1 };
    }, advInfo);

    private void ApplyPowervalve() => ApplyAdmission(c => c with
    {
        Powervalve = new Powervalve(Parse("pv_open", 4000), Parse("pv_full", 8000), Parse("pv_closed", .45),
            (int)Parse("pv_mode", 0) == 1 ? PowervalveMode.HeightScale : PowervalveMode.RoofShift)
        { AppliesToAuxiliary = Parse("pv_aux", 0) >= .5 }
    });

    private void ApplyAdvanced() => ApplyAdmission(c => c with
    {
        AdvancedExhaust = auxPorts.Count == 0 && Parse("mb_len", 0) <= 0 ? null : new AdvancedExhaust(
            Parse("junc_vol", 1.2) / 1000, auxPorts.ToList(),
            Parse("mb_len", 0) > 0 ? new DuctGeometry(Parse("mb_len", 0) / 1000, Parse("mb_diam", 35) / 1000,
                Parse("mb_diam", 35) / 1000, Math.Max(3, (int)Parse("mb_cells", 12))) : null)
    });

    private void LoadAdvanced()
    {
        var cfg = getConfig?.Invoke();
        auxPorts.Clear(); boostDefs.Clear();
        if (cfg?.AdvancedExhaust is { } advanced)
        {
            foreach (var aux in advanced.Auxiliary) auxPorts.Add(aux);
            void Set(string k, double v) { if (f.TryGetValue(k, out var t) && t is TextBox tb) tb.Text = v.ToString("0.###", Inv); }
            Set("junc_vol", advanced.JunctionVolumeM3 * 1000);
        }
        if (cfg?.BoostPorts is { } boosts) foreach (var b in boosts) boostDefs.Add(b);
        void SetT(string k, double v) => SetFieldValue(k, v);
        if (cfg?.Powervalve is { } valve)
        {
            SetT("pv_open", valve.OpensAtRpm); SetT("pv_full", valve.FullyOpenAtRpm);
            SetT("pv_closed", valve.ClosedFraction); SetT("pv_mode", valve.Mode == PowervalveMode.HeightScale ? 1 : 0);
            SetT("pv_aux", valve.AppliesToAuxiliary ? 1 : 0);
        }
        if (cfg?.Knock is { } knock) SetT("knock_on", knock.OctaneNumber);
        RefreshAdvancedInfo();
    }

    private void RefreshAdvancedInfo()
    {
        var cfg = getConfig?.Invoke();
        if (cfg is null) { advInfo.Text = "Sin proyecto 2T abierto: abra un documento 2T para aplicar las opciones 1.3."; return; }
        advInfo.Text =
            $"Proyecto abierto — Powervalve: {(cfg.Powervalve is null ? "no" : "sí")}; escapes auxiliares: {cfg.AdvancedExhaust?.Auxiliary.Count ?? 0}; " +
            $"boosts: {cfg.BoostPorts?.Count ?? 0}; knock: {(cfg.Knock is null ? "no" : $"ON {cfg.Knock.OctaneNumber:0} ({(cfg.Knock.OctaneNumber is < 80 or > 100 ? "extrapolado" : "experimental")})")};" +
            $" combustión: {(cfg.EntrainmentCombustion is not null ? "entrainment de investigación (simulación bloqueada)" : cfg.TurbulentCombustion is not null ? "turbulenta MK experimental" : "Wiebe (predeterminada)")}.\n" +
            "Lista en edición — auxiliares: " + (auxPorts.Count == 0 ? "ninguno" : string.Join(", ", auxPorts.Select(a => a.Id))) +
            "; boosts: " + (boostDefs.Count == 0 ? "ninguno" : string.Join(", ", boostDefs.Select(b => b.Id))) + ".";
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
                var brush = cols[i++ % cols.Length];
                if (p.WidthProfile is { Count: > 0 } profile && p.WidthM > 0)
                {
                    // Contorno variable punto a punto (Dino2 1.3): polígono del perfil de ancho.
                    double cx = (rx0 + rx1) / 2, halfTotal = (rx1 - rx0) / 2;
                    var points = new PointCollection();
                    foreach (var pt in profile)
                        points.Add(new(cx - halfTotal * Math.Clamp(pt.WidthM / p.WidthM, 0, 1), Y(p.RoofM + pt.HeightM)));
                    for (int k = profile.Count - 1; k >= 0; k--)
                        points.Add(new(cx + halfTotal * Math.Clamp(profile[k].WidthM / p.WidthM, 0, 1), Y(p.RoofM + profile[k].HeightM)));
                    portCanvas.Children.Add(new Polygon { Points = points, Fill = brush, Opacity = 0.55, Stroke = Brushes.Black });
                }
                else
                {
                    var r = new Rectangle { Fill = brush, Opacity = 0.55, Stroke = Brushes.Black,
                        Width = Math.Max(1, rx1 - rx0), Height = Math.Max(1, Y(p.RoofM + p.HeightM) - Y(p.RoofM)) };
                    Canvas.SetLeft(r, rx0); Canvas.SetTop(r, Y(p.RoofM)); portCanvas.Children.Add(r);
                }
            }
            var tb = new TextBlock { Text = p.Id, FontSize = 11 };
            Canvas.SetLeft(tb, Math.Min(x0 > x1 ? 0 : x0, W - 90)); Canvas.SetTop(tb, Math.Max(0, Y(p.RoofM) - 16));
            portCanvas.Children.Add(tb);
        }
        double pistY = Y(DesignKinematics.TravelFromTdc(g, pistonSlider.Value));
        var line = new Line { X1 = 0, X2 = W, Y1 = pistY, Y2 = pistY, Stroke = Brushes.DarkSlateGray, StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 7, 3 } };
        portCanvas.Children.Add(line);
        var pistonLabel = new TextBlock { Text = $"Pistón ({pistonSlider.Value:0}°)", FontSize = 11, Foreground = Brushes.DarkSlateGray };
        Canvas.SetLeft(pistonLabel, Math.Max(0, W - 130)); Canvas.SetTop(pistonLabel, Math.Max(0, pistY - 18));
        portCanvas.Children.Add(pistonLabel);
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
        var axisPen = new Pen(Brushes.Gray, 1);
        chartCanvas.Children.Add(new Line { X1 = 0, Y1 = H - 10, X2 = W, Y2 = H - 10, Stroke = Brushes.Gray, StrokeThickness = 1 });
        chartCanvas.Children.Add(new Line { X1 = 0, Y1 = 10, X2 = 0, Y2 = H - 10, Stroke = Brushes.Gray, StrokeThickness = 1 });
        void ChartText(string text, double x, double y, double size = 11)
        {
            var tb = new TextBlock { Text = text, FontSize = size, Foreground = Brushes.DimGray };
            Canvas.SetLeft(tb, x); Canvas.SetTop(tb, y); chartCanvas.Children.Add(tb);
        }
        ChartText("0°", 2, H - 26); ChartText("360°", Math.Max(0, W - 42), H - 26);
        ChartText("Ángulo de lumbrera [°]", W / 2 - 70, Math.Max(0, H - 24));
        ChartText("1 (máx.)", 4, 12); ChartText("0", 4, H - 34);
        ChartText("— Área instantánea (azul)", 12, 24); ChartText("— Acumulada normalizada (verde)", 12, 42);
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
        ExportText(ExpansionDesigner.GeometryCsv(i, d), ".csv", "escape.csv");
    }

    private Button Btn(string texto, Action act)
    {
        var b = new Button { Content = texto, Margin = new Thickness(3), Padding = new Thickness(8, 4, 8, 4) };
        b.Click += (_, _) =>
        {
            try { act(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"No se completó la acción.\n{ex.Message}", texto,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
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
