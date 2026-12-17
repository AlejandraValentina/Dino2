using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;

namespace Dino2.Desktop;

/// <summary>
/// Generalized 4T editor for mechanical and turbo-driven supercharging, with map import/export.
/// </summary>
internal sealed class SuperchargingEditor : MahApps.Metro.Controls.MetroWindow
{
    private readonly GeneralizedFourStrokeConfiguration configuration;
    private readonly ComboBox modeBox = new();
    private readonly ComboBox topologyBox = new(), shaftBox = new();
    private readonly CheckBox independentCoolers = new() { Content = "Un intercooler por turbo" };
    private readonly TextBox prescribedPressure = new(), prescribedTemperature = new();
    private readonly TextBox driveRatio = new(), displacement = new(), leakage = new(), volumeRatio = new(), mechEfficiency = new();
    private readonly CheckBox intercoolerBox = new() { Content = "Intercooler tras el compresor" };
    private readonly TextBox effectiveness = new(), coolantTemperature = new(), coolerArea = new();
    private readonly CheckBox bypassBox = new() { Content = "Bypass regulado por presión (aguas arriba)" };
    private readonly TextBox bypassTarget = new();
    private readonly StackPanel turboPanel = new();
    private readonly TextBox shaftInertia = new(), bearingTorque = new(), initialTurboSpeed = new(), maximumTurboSpeed = new();
    private readonly TextBox turbineArea = new(), turbineEfficiency = new(), turbineMechanicalEfficiency = new();
    private readonly CheckBox wastegateBox = new() { Content = "Wastegate paralela con apertura proporcional a presión" };
    private readonly TextBox wastegateArea = new(), wastegateTarget = new();
    private readonly TextBlock turbineMapInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock mapInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock currentInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(6) };
    private CompressorMap? map;
    private TurbineMap? turbineMap;

    internal GeneralizedFourStrokeConfiguration? Result { get; private set; }

    internal SuperchargingEditor(GeneralizedFourStrokeConfiguration configuration)
    {
        this.configuration = configuration;
        Title = "Sobrealimentación y turbocompresores";
        Width = 640;
        Height = 760;
        MinWidth = 520;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(StyleProperty, "Dino2.Window");
        var graph = PhysicalGasNetwork.FromGroups(configuration);
        var components = graph.Links.Where(l => l.Component is not null).ToArray();
        var firstCompressor = components.Select(l => l.Component!)
            .FirstOrDefault(c => c.Kind is GasLinkComponentKind.CompressorRoots
                or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal);
        modeBox.ItemsSource = new[] { "Atmosférico", "Admisión prescrita", "Compresor Roots", "Compresor de tornillo", "Compresor centrífugo (mapa)",
            "Turbo Roots", "Turbo de tornillo", "Turbo centrífugo (mapa)" };
        modeBox.SelectedIndex = configuration.PrescribedBoost is not null ? 1
            : firstCompressor is { DriveSource: CompressorDriveSource.TurboShaft } ? firstCompressor.Kind switch
            {
                GasLinkComponentKind.CompressorRoots => 5,
                GasLinkComponentKind.CompressorScrew => 6,
                GasLinkComponentKind.CompressorCentrifugal => 7,
                _ => 0
            }
            : firstCompressor?.Kind switch
            {
                GasLinkComponentKind.CompressorRoots => 2,
                GasLinkComponentKind.CompressorScrew => 3,
                GasLinkComponentKind.CompressorCentrifugal => 4,
                _ => 0
            };
        if (configuration.PrescribedBoost is { } prescribed)
        {
            prescribedPressure.Text = Fmt(prescribed.PressurePa / 1000);
            prescribedTemperature.Text = Fmt(prescribed.TemperatureK);
        }
        else { prescribedPressure.Text = "180"; prescribedTemperature.Text = "320"; }
        driveRatio.Text = Fmt(firstCompressor?.DriveRatio ?? 2);
        bool driveRatioEdited = false, updatingDriveRatio = false;
        driveRatio.TextChanged += (_, _) => { if (!updatingDriveRatio) driveRatioEdited = true; };
        modeBox.SelectionChanged += (_, _) =>
        {
            UpdateTurboFields();
            if (driveRatioEdited) return;
            updatingDriveRatio = true;
            driveRatio.Text = modeBox.SelectedIndex is 4 or 7 ? "20" : modeBox.SelectedIndex >= 5 ? "1" : "2";
            updatingDriveRatio = false;
        };
        wastegateBox.Checked += (_, _) => UpdateTurboFields();
        wastegateBox.Unchecked += (_, _) => UpdateTurboFields();
        displacement.Text = Fmt((firstCompressor?.DisplacementM3PerRev ?? 6.5e-4) * 1000);
        leakage.Text = Fmt((firstCompressor?.EffectiveLeakageAreaM2 ?? 1e-5) * 1e6);
        volumeRatio.Text = Fmt(firstCompressor?.BuiltInVolumeRatio is > 0 ? firstCompressor.BuiltInVolumeRatio : 2.6);
        mechEfficiency.Text = Fmt(firstCompressor?.MechanicalEfficiency ?? .95);
        var ic = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.Intercooler);
        intercoolerBox.IsChecked = ic is not null || firstCompressor is not null;
        effectiveness.Text = Fmt(ic?.Effectiveness is > 0 ? ic.Effectiveness : .75);
        coolantTemperature.Text = Fmt(ic?.CoolantTemperatureK is > 0 ? ic.CoolantTemperatureK : 300);
        coolerArea.Text = Fmt((ic?.FaceAreaM2 ?? .06) * 10000);
        var bypass = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.BypassRecirculation);
        bypassBox.IsChecked = bypass is not null;
        bypassTarget.Text = Fmt((bypass?.TargetPressurePa ?? 200000) / 1000);
        var turbine = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.Turbine);
        var shaft = configuration.TurboShafts.FirstOrDefault();
        shaftInertia.Text = Fmt(shaft?.PolarInertiaKgM2 ?? .0003);
        bearingTorque.Text = Fmt(shaft?.BearingLossTorqueNm ?? .001);
        initialTurboSpeed.Text = Fmt(shaft?.InitialSpeedRpm ?? 30000);
        maximumTurboSpeed.Text = Fmt(shaft?.MaximumSpeedRpm ?? 220000);
        turbineArea.Text = Fmt((turbine?.TurbineEffectiveAreaM2 ?? .0002) * 10000);
        turbineEfficiency.Text = Fmt(turbine?.TurbineTotalToTotalEfficiency ?? .7);
        turbineMechanicalEfficiency.Text = Fmt(turbine?.TurbineMechanicalEfficiency ?? .95);
        turbineMap = turbine?.TurbineMap;
        UpdateTurbineMapInfo();
        var wastegate = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.Wastegate);
        wastegateBox.IsChecked = wastegate is not null;
        wastegateArea.Text = Fmt((wastegate?.GeometricAreaM2 ?? .0008) * 10000);
        wastegateTarget.Text = Fmt((wastegate?.TargetPressurePa ?? 150000) / 1000);
        map = firstCompressor?.Map;
        UpdateMapInfo();
        currentInfo.Text = configuration.PrescribedBoost is { } pb
            ? $"Modo actual: admisión prescrita a {pb.PressurePa / 1000:F1} kPa abs ({pb.GaugePressurePa / 1000:F2} bar manométricos), {pb.TemperatureK:F0} K. Sin trabajo de compresor contabilizado."
            : components.Length == 0 ? "Modo actual: atmosférico."
            : "Componentes actuales:\n" + string.Join("\n", components.Select(l =>
                $"· {l.Id}: {l.Component!.Kind} (transmisión ×{l.Component.DriveRatio:G4}, ηmec {l.Component.MechanicalEfficiency:G4})"));
        var panel = new StackPanel { Margin = new(12) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = "Sobrealimentación", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new(4) });
        panel.Children.Add(new TextBlock { Text = "Modo", Margin = new(4, 8, 4, 2) });
        panel.Children.Add(modeBox);
        topologyBox.ItemsSource = new[] { "Turbo único (grupo común)", "Biturbo paralelo (grupo común)", "Turbo por bancada", "Turbo por grupo compatible" };
        topologyBox.SelectedIndex = 0;
        var topologyPanel = new StackPanel();
        topologyPanel.Children.Add(new TextBlock { Text = "Topología", Margin = new(4, 8, 4, 2) });
        topologyPanel.Children.Add(topologyBox);
        topologyPanel.Children.Add(independentCoolers);
        if (configuration.TurboShafts.Count > 0)
        {
            topologyBox.IsEnabled = false;
            independentCoolers.IsEnabled = false;
            var shaftIds = configuration.TurboShafts.Select(s => s.Id).ToArray();
            shaftBox.ItemsSource = shaftIds;
            shaftBox.SelectedIndex = 0;
            topologyPanel.Children.Add(new TextBlock { Text = "Turbo a editar", Margin = new(4, 8, 4, 2) });
            topologyPanel.Children.Add(shaftBox);
            shaftBox.SelectionChanged += (_, _) => LoadSelectedTurbo();
            LoadSelectedTurbo();
        }
        panel.Children.Add(topologyPanel);
        void UpdateTopology() => topologyPanel.Visibility = modeBox.SelectedIndex >= 5 ? Visibility.Visible : Visibility.Collapsed;
        modeBox.SelectionChanged += (_, _) => UpdateTopology();
        UpdateTopology();
        panel.Children.Add(new TextBlock
        {
            Text = "La admisión prescrita es una condición de borde de referencia: no contabiliza el trabajo del compresor y la potencia neta no es realista. La sobrealimentación física se acopla en la red gaseosa por grupo de admisión/bancada.",
            TextWrapping = TextWrapping.Wrap, Margin = new(4, 2, 4, 2)
        });
        void Field(string label, TextBox box, string hint)
        {
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            panel.Children.Add(new TextBlock { Text = label, Margin = new(4, 6, 4, 1) });
            panel.Children.Add(box);
            if (hint.Length > 0) panel.Children.Add(new TextBlock { Text = hint, Margin = new(4, 0, 4, 2), Opacity = .75 });
        }
        Field("Presión prescrita [kPa absolutos]", prescribedPressure, "Solo modo prescrito. El ambiente de referencia es 101,325 kPa.");
        Field("Temperatura prescrita [K]", prescribedTemperature, "");
        Field("Relación de transmisión (eje/cigüeñal)", driveRatio, "×N del motor = régimen del compresor.");
        Field("Cilindrada del compresor por grupo [L/rev]", displacement, "Roots/tornillo: desplazamiento por revolución y por grupo de admisión (bancada).");
        Field("Área equivalente de fuga [mm²]", leakage, "Cd·A de la tobera de fuga descarga→admisión (0 = ideal).");
        Field("Relación volumétrica interna Vi (tornillo)", volumeRatio, "Πi = Vi^γ; sub/sobrecompresión según PR.");
        Field("Rendimiento mecánico", mechEfficiency, "");
        panel.Children.Add(intercoolerBox);
        Field("Efectividad del intercooler [0–1]", effectiveness, "Nivel básico: efectividad prescrita, Tsalida ≥ Trefrigerante.");
        Field("Temperatura del refrigerante [K]", coolantTemperature, "");
        Field("Área efectiva de paso del intercooler [cm²]", coolerArea, "");
        panel.Children.Add(bypassBox);
        Field("Presión objetivo del bypass [kPa]", bypassTarget, "Apertura proporcional sobre el área física (ganancia 3·10⁻⁶ /Pa); la presión emerge de la red.");
        var turboHeading = new TextBlock { Text = "Eje y turbina", FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new(4, 12, 4, 2) };
        turboPanel.Children.Add(turboHeading);
        void TurboField(string label, TextBox box, string hint = "")
        {
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            turboPanel.Children.Add(new TextBlock { Text = label, Margin = new(4, 6, 4, 1) });
            turboPanel.Children.Add(box);
            if (hint.Length > 0) turboPanel.Children.Add(new TextBlock { Text = hint, Margin = new(4, 0, 4, 2), Opacity = .75 });
        }
        TurboField("Inercia polar del eje [kg·m²]", shaftInertia);
        TurboField("Par de pérdida de cojinetes [N·m]", bearingTorque);
        TurboField("Régimen inicial del turbo [rpm]", initialTurboSpeed);
        TurboField("Régimen máximo del turbo [rpm]", maximumTurboSpeed);
        TurboField("Área efectiva de turbina [cm²]", turbineArea, "Aproximación genérica de orificio, salvo que se cargue un mapa de turbina en el editor de red.");
        TurboField("Eficiencia total-total de turbina [0–1]", turbineEfficiency);
        TurboField("Eficiencia mecánica de turbina [0–1]", turbineMechanicalEfficiency);
        turboPanel.Children.Add(new TextBlock { Text = "Mapa de turbina", Margin = new(4, 8, 4, 2) });
        turboPanel.Children.Add(turbineMapInfo);
        var loadTurbineMap = new Button { Content = "Importar mapa de turbina CSV/JSON…", Margin = new(3) };
        loadTurbineMap.Click += (_, _) => ImportTurbineMap();
        turboPanel.Children.Add(loadTurbineMap);
        turboPanel.Children.Add(wastegateBox);
        TurboField("Área de wastegate [cm²]", wastegateArea);
        TurboField("Presión de apertura proporcional [kPa abs]", wastegateTarget, "La presión emerge de la red; este umbral gobierna la apertura, no fija el colector.");
        panel.Children.Add(turboPanel);
        UpdateTurboFields();
        panel.Children.Add(new TextBlock { Text = "Mapa centrífugo", Margin = new(4, 10, 4, 2) });
        panel.Children.Add(mapInfo);
        var mapButtons = new WrapPanel { Margin = new(3) };
        panel.Children.Add(mapButtons);
        Button MapButton(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new(3) };
            button.Click += (_, _) => action();
            mapButtons.Children.Add(button);
            return button;
        }
        MapButton("Importar mapa CSV…", ImportMap);
        MapButton("Exportar mapa CSV…", ExportMap);
        MapButton("Generar mapa sintético", () =>
        {
            map = SyntheticCompressorMap.Generate(120000, .18, 2.8, .74);
            UpdateMapInfo();
            status.Text = "Mapa sintético generado (identificado como tal; no son datos de fabricante).";
        });
        panel.Children.Add(new TextBlock { Text = "Estado actual", Margin = new(4, 10, 4, 2) });
        panel.Children.Add(currentInfo);
        panel.Children.Add(status);
        var buttons = new WrapPanel { Margin = new(3) };
        panel.Children.Add(buttons);
        var apply = new Button { Content = "Aplicar sobrealimentación", Margin = new(3), IsDefault = true };
        apply.Click += (_, _) => Apply();
        buttons.Children.Add(apply);
        var cancel = new Button { Content = "Cancelar", Margin = new(3), IsCancel = true };
        cancel.Click += (_, _) => Close();
        buttons.Children.Add(cancel);
    }

    private void UpdateMapInfo() =>
        mapInfo.Text = map is null ? "Sin mapa cargado (el modo centrífugo requiere uno o el sintético)."
            : $"Mapa: {map.Metadata.Manufacturer} · {map.Metadata.Model} · {map.Metadata.DataKind} · ref {map.Metadata.ReferencePressurePa / 1000:F2} kPa / {map.Metadata.ReferenceTemperatureK:F1} K · {map.Lines.Count} líneas · fuente: {map.Metadata.Source}";

    private void UpdateTurbineMapInfo() => turbineMapInfo.Text = turbineMap is null
        ? "Sin mapa cargado: se usa el modelo genérico de área y eficiencia."
        : $"Mapa: {turbineMap.Metadata.Manufacturer} · {turbineMap.Metadata.Model} · {turbineMap.Metadata.DataKind} · {turbineMap.Lines.Count} líneas · fuente: {turbineMap.Metadata.Source}";

    private void ImportTurbineMap()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Mapa de turbina (*.csv;*.json)|*.csv;*.json|Todos (*.*)|*.*" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            LoadTurbineMap(dialog.FileName);
            status.Text = "Mapa de turbina importado y validado con su procedencia.";
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or System.Text.Json.JsonException)
        { status.Text = error.Message; }
    }

    internal void LoadTurbineMap(string path)
    {
        string text = File.ReadAllText(path);
        turbineMap = Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase)
            ? TurbineMap.FromJson(text) : TurbineMap.FromCsv(text);
        UpdateTurbineMapInfo();
    }

    private void UpdateTurboFields()
    {
        bool turbo = modeBox.SelectedIndex >= 5;
        turboPanel.Visibility = turbo ? Visibility.Visible : Visibility.Collapsed;
        driveRatio.IsEnabled = !turbo;
        wastegateArea.IsEnabled = wastegateBox.IsChecked == true;
        wastegateTarget.IsEnabled = wastegateBox.IsChecked == true;
    }

    private void ImportMap()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Mapa CSV (*.csv)|*.csv|Todos (*.*)|*.*" };
        if (dialog.ShowDialog() != true) return;
        try { LoadCompressorMap(dialog.FileName); status.Text = "Mapa importado y validado."; }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException) { status.Text = error.Message; }
    }

    internal void LoadCompressorMap(string path)
    {
        map = CompressorMap.FromCsv(File.ReadAllText(path));
        UpdateMapInfo();
    }

    private void ExportMap()
    {
        if (map is null) { status.Text = "No hay mapa cargado para exportar."; return; }
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Mapa CSV (*.csv)|*.csv", FileName = "mapa-compresor.csv" };
        if (dialog.ShowDialog() != true) return;
        try { File.WriteAllText(dialog.FileName, map.ToCsv()); status.Text = "Mapa exportado con su procedencia."; }
        catch (IOException error) { status.Text = error.Message; }
    }

    private static double Number(TextBox box, string label)
    {
        if ((!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) &&
             !double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) || !double.IsFinite(value))
            throw new FormatException($"{label}: valor no válido («{box.Text}»).");
        return value;
    }

    private static string Fmt(double value) => value.ToString("G", CultureInfo.InvariantCulture);

    private void LoadSelectedTurbo()
    {
        if (shaftBox.SelectedItem is not string id || configuration.PhysicalNetwork is not { } graph) return;
        var shaft = configuration.TurboShafts.Single(s => s.Id == id);
        var compressor = graph.Links.Single(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft } c && c.TurboShaftId == id);
        var turbine = graph.Links.Single(l => l.Component is { Kind: GasLinkComponentKind.Turbine } c && c.TurboShaftId == id);
        var cooler = graph.Links.FirstOrDefault(l => l.From == compressor.To && l.Component?.Kind == GasLinkComponentKind.Intercooler)?.Component;
        var gate = TurbocompressorNetworkBuilder.FindWastegate(graph, turbine)?.Component;
        var c = compressor.Component!;
        var t = turbine.Component!;
        modeBox.SelectedIndex = c.Kind switch { GasLinkComponentKind.CompressorRoots => 5, GasLinkComponentKind.CompressorScrew => 6, _ => 7 };
        driveRatio.Text = Fmt(c.DriveRatio);
        displacement.Text = Fmt(c.DisplacementM3PerRev * 1000);
        leakage.Text = Fmt(c.EffectiveLeakageAreaM2 * 1e6);
        volumeRatio.Text = Fmt(c.BuiltInVolumeRatio > 0 ? c.BuiltInVolumeRatio : 2.6);
        mechEfficiency.Text = Fmt(c.MechanicalEfficiency);
        map = c.Map;
        shaftInertia.Text = Fmt(shaft.PolarInertiaKgM2);
        bearingTorque.Text = Fmt(shaft.BearingLossTorqueNm);
        initialTurboSpeed.Text = Fmt(shaft.InitialSpeedRpm);
        maximumTurboSpeed.Text = Fmt(shaft.MaximumSpeedRpm);
        turbineArea.Text = Fmt(t.TurbineEffectiveAreaM2 * 10000);
        turbineEfficiency.Text = Fmt(t.TurbineTotalToTotalEfficiency);
        turbineMechanicalEfficiency.Text = Fmt(t.TurbineMechanicalEfficiency);
        turbineMap = t.TurbineMap;
        wastegateBox.IsChecked = gate is not null;
        wastegateArea.Text = Fmt((gate?.GeometricAreaM2 ?? .0008) * 10000);
        wastegateTarget.Text = Fmt((gate?.TargetPressurePa ?? 150000) / 1000);
        intercoolerBox.IsChecked = cooler is not null;
        intercoolerBox.IsEnabled = false;
        bypassBox.IsEnabled = false;
        effectiveness.Text = Fmt(cooler?.Effectiveness ?? .75);
        coolantTemperature.Text = Fmt(cooler?.CoolantTemperatureK ?? 300);
        coolerArea.Text = Fmt((cooler?.FaceAreaM2 ?? .06) * 10000);
        UpdateMapInfo();
        UpdateTurbineMapInfo();
    }

    private void Apply()
    {
        try
        {
            if (modeBox.SelectedIndex >= 5)
            {
                var turboPreset = PhysicalPreset(modeBox.SelectedIndex - 3);
                var selectedShaft = shaftBox.SelectedItem as string;
                var shaft = new TurboShaftConfiguration(selectedShaft ?? "turbo-1",
                    Number(shaftInertia, "Inercia polar"), Number(bearingTorque, "Pérdida de cojinetes"),
                    Number(initialTurboSpeed, "Régimen inicial"), Number(maximumTurboSpeed, "Régimen máximo"));
                var graph = configuration.PhysicalNetwork;
                var oldTurbine = graph?.Links.FirstOrDefault(l => l.Component is { Kind: GasLinkComponentKind.Turbine } c && c.TurboShaftId == selectedShaft);
                var turbine = (oldTurbine?.Component ?? new GasLinkComponent(GasLinkComponentKind.Turbine)) with
                {
                    TurbineEffectiveAreaM2 = Number(turbineArea, "Área efectiva de turbina") / 10000,
                    TurbineTotalToTotalEfficiency = Number(turbineEfficiency, "Eficiencia total-total"),
                    TurbineMechanicalEfficiency = Number(turbineMechanicalEfficiency, "Eficiencia mecánica de turbina"),
                    TurbineMap = turbineMap,
                    Provenance = turbineMap?.Metadata.Source ?? oldTurbine?.Component?.Provenance ?? "Turbina genérica de orificio"
                };
                var oldGate = oldTurbine is null ? null : TurbocompressorNetworkBuilder.FindWastegate(graph!, oldTurbine)?.Component;
                GasLinkComponent? wastegate = wastegateBox.IsChecked == true
                    ? (oldGate ?? new GasLinkComponent(GasLinkComponentKind.Wastegate)
                    {
                        OpeningMode = BypassOpeningMode.PressureProportional,
                        DischargeCoefficient = .75,
                        PressureGainPerPa = 1e-5
                    }) with { GeometricAreaM2 = Number(wastegateArea, "Área de wastegate") / 10000,
                        TargetPressurePa = Number(wastegateTarget, "Apertura de wastegate") * 1000 } : null;
                var compressor = turboPreset.Compressor! with { DriveRatio = selectedShaft is null ? 1 : turboPreset.Compressor!.DriveRatio };
                var cooler = turboPreset.IntercoolerComponent;
                if (selectedShaft is not null)
                {
                    var oldCompressor = graph!.Links.Single(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft } c && c.TurboShaftId == selectedShaft);
                    compressor = compressor with { MaximumShaftSpeedRpm = oldCompressor.Component!.MaximumShaftSpeedRpm };
                    var oldCooler = graph.Links.FirstOrDefault(l => l.From == oldCompressor.To && l.Component?.Kind == GasLinkComponentKind.Intercooler)?.Component;
                    if (oldCooler is not null && cooler is not null)
                        cooler = oldCooler with { CoolantTemperatureK = cooler.CoolantTemperatureK, Effectiveness = cooler.Effectiveness, FaceAreaM2 = cooler.FaceAreaM2 };
                    Result = TurbocompressorNetworkBuilder.ReplaceTurbo(configuration, new(shaft, compressor, turbine, wastegate, cooler));
                }
                else
                {
                    var baseMotor = TurboBaseConfiguration();
                    if (topologyBox.SelectedIndex == 0)
                        Result = TurbocompressorNetworkBuilder.ApplySingleTurbo(baseMotor, shaft, compressor, turbine, cooler, turboPreset.BypassComponent, wastegate);
                    else
                    {
                        if (turboPreset.BypassComponent is not null)
                            throw new ArgumentException("El bypass de admisión se configura en el editor de red para redes multiturbo.");
                        bool parallel = topologyBox.SelectedIndex == 1;
                        bool separateCoolers = !parallel || independentCoolers.IsChecked == true;
                        int count = parallel ? 2 : PhysicalGasNetwork.FromGroups(baseMotor).Nodes.Count(n => n.Kind == GasNodeKind.Plenum);
                        var pairs = Enumerable.Range(1, count).Select(i => new TurbochargerPair(shaft with { Id = $"turbo-{i}" },
                            compressor, turbine, wastegate, separateCoolers ? cooler : null)).ToArray();
                        Result = parallel ? TurbocompressorNetworkBuilder.ApplyParallelTurbos(baseMotor, pairs, separateCoolers ? null : cooler)
                            : TurbocompressorNetworkBuilder.ApplyGroupedTurbos(baseMotor, pairs);
                    }
                }
                DialogResult = true;
                return;
            }
            SuperchargingPreset preset = modeBox.SelectedIndex switch
            {
                0 => new(SuperchargingPresetMode.Atmospheric),
                1 => new(SuperchargingPresetMode.Prescribed,
                    Prescribed: new PrescribedBoost(Number(prescribedPressure, "Presión prescrita") * 1000,
                        Number(prescribedTemperature, "Temperatura prescrita"))),
                2 or 3 or 4 => PhysicalPreset(modeBox.SelectedIndex),
                _ => throw new InvalidOperationException("Modo no reconocido.")
            };
            Result = SuperchargingNetworkBuilder.ApplyPreset(configuration, preset);
            DialogResult = true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or FormatException or InvalidOperationException)
        {
            status.Text = error.Message;
        }
    }

    private GeneralizedFourStrokeConfiguration TurboBaseConfiguration()
    {
        if (configuration.PhysicalNetwork is not null || topologyBox.SelectedIndex == 3) return configuration;
        bool byBank = topologyBox.SelectedIndex == 2;
        int expected = byBank ? configuration.Architecture.Cylinders.Select(c => c.BankId).Distinct().Count() : 1;
        if (configuration.IntakeGroups.Count == expected && configuration.ExhaustGroups.Count == expected && !byBank)
            return configuration;
        var grouping = byBank ? GasGrouping.ByBank : GasGrouping.Common;
        var grouped = GeneralizedFourStrokeConfiguration.Template(configuration.Architecture, configuration.TemplateCylinder, grouping, grouping,
            configuration.IntakeGroups.FirstOrDefault()?.Side, configuration.ExhaustGroups.FirstOrDefault()?.Side);
        if (configuration.IntakeGroups.Select(g => g.Id).SequenceEqual(grouped.IntakeGroups.Select(g => g.Id)) &&
            configuration.ExhaustGroups.Select(g => g.Id).SequenceEqual(grouped.ExhaustGroups.Select(g => g.Id)) &&
            configuration.Assignments.SequenceEqual(grouped.Assignments)) return configuration;
        return grouped with { Cylinders = configuration.Cylinders };
    }

    private SuperchargingPreset PhysicalPreset(int modeIndex)
    {
        double drive = Number(driveRatio, "Relación de transmisión");
        double etaMech = Number(mechEfficiency, "Rendimiento mecánico");
        GasLinkComponent compressor = modeIndex switch
        {
            2 => new GasLinkComponent(GasLinkComponentKind.CompressorRoots)
            {
                DriveRatio = drive, MechanicalEfficiency = etaMech,
                DisplacementM3PerRev = Number(displacement, "Cilindrada") / 1000,
                EffectiveLeakageAreaM2 = Number(leakage, "Fuga") / 1e6,
                Provenance = "Editado en Desktop (modelo genérico Roots, forma de Cole)"
            },
            3 => new GasLinkComponent(GasLinkComponentKind.CompressorScrew)
            {
                DriveRatio = drive, MechanicalEfficiency = etaMech,
                DisplacementM3PerRev = Number(displacement, "Cilindrada") / 1000,
                EffectiveLeakageAreaM2 = Number(leakage, "Fuga") / 1e6,
                BuiltInVolumeRatio = Number(volumeRatio, "Vi"),
                Provenance = "Editado en Desktop (modelo genérico de tornillo seco)"
            },
            _ => new GasLinkComponent(GasLinkComponentKind.CompressorCentrifugal)
            {
                DriveRatio = drive, MechanicalEfficiency = etaMech,
                Map = map ?? throw new ArgumentException("El modo centrífugo requiere un mapa: importá un CSV o generá el sintético identificado."),
                Provenance = "Editado en Desktop (mapa declarado en el componente)"
            }
        };
        GasLinkComponent? intercooler = intercoolerBox.IsChecked == true
            ? new GasLinkComponent(GasLinkComponentKind.Intercooler)
            {
                IntercoolerKind = IntercoolerModelKind.Effectiveness,
                Effectiveness = Number(effectiveness, "Efectividad"),
                CoolantTemperatureK = Number(coolantTemperature, "Temperatura del refrigerante"),
                FaceAreaM2 = Number(coolerArea, "Área de paso del intercooler") / 10000, PressureLossCoefficient = 1.5,
                Provenance = "Editado en Desktop (nivel básico)"
            } : null;
        GasLinkComponent? bypass = bypassBox.IsChecked == true
            ? new GasLinkComponent(GasLinkComponentKind.BypassRecirculation)
            {
                OpeningMode = BypassOpeningMode.PressureProportional,
                GeometricAreaM2 = .0004, DischargeCoefficient = .7,
                TargetPressurePa = Number(bypassTarget, "Presión objetivo del bypass") * 1000,
                PressureGainPerPa = 3e-6, BaseFraction = 0,
                Provenance = "Editado en Desktop"
            } : null;
        return new(modeIndex == 2 ? SuperchargingPresetMode.Roots
                : modeIndex == 3 ? SuperchargingPresetMode.Screw : SuperchargingPresetMode.Centrifugal,
            compressor, intercoolerBox.IsChecked == true, intercooler,
            bypassBox.IsChecked == true, bypass);
    }
}
