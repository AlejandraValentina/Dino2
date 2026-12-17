using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;

namespace Dino2.Desktop;

/// <summary>
/// Basic supercharging editor for the generalized 4T multicylinder: atmospheric /
/// prescribed / Roots / screw / centrifugal presets applied per intake group through
/// SuperchargingNetworkBuilder, plus map import/export. Advanced link-level parameters
/// live on GasLinkComponent and are preserved by the gas network editor.
/// </summary>
internal sealed class SuperchargingEditor : MahApps.Metro.Controls.MetroWindow
{
    private readonly GeneralizedFourStrokeConfiguration configuration;
    private readonly ComboBox modeBox = new();
    private readonly TextBox prescribedPressure = new(), prescribedTemperature = new();
    private readonly TextBox driveRatio = new(), displacement = new(), leakage = new(), volumeRatio = new(), mechEfficiency = new();
    private readonly CheckBox intercoolerBox = new() { Content = "Intercooler tras el compresor" };
    private readonly TextBox effectiveness = new(), coolantTemperature = new();
    private readonly CheckBox bypassBox = new() { Content = "Bypass regulado por presión (aguas arriba)" };
    private readonly TextBox bypassTarget = new();
    private readonly TextBlock mapInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock currentInfo = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new(6) };
    private CompressorMap? map;

    internal GeneralizedFourStrokeConfiguration? Result { get; private set; }

    internal SuperchargingEditor(GeneralizedFourStrokeConfiguration configuration)
    {
        this.configuration = configuration;
        Title = "Sobrealimentación mecánica";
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
        modeBox.ItemsSource = new[] { "Atmosférico", "Admisión prescrita", "Compresor Roots", "Compresor de tornillo", "Compresor centrífugo (mapa)" };
        modeBox.SelectedIndex = configuration.PrescribedBoost is not null ? 1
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
            if (driveRatioEdited) return;
            updatingDriveRatio = true;
            driveRatio.Text = modeBox.SelectedIndex == 4 ? "20" : "2";
            updatingDriveRatio = false;
        };
        displacement.Text = Fmt((firstCompressor?.DisplacementM3PerRev ?? 6.5e-4) * 1000);
        leakage.Text = Fmt((firstCompressor?.EffectiveLeakageAreaM2 ?? 1e-5) * 1e6);
        volumeRatio.Text = Fmt(firstCompressor?.BuiltInVolumeRatio is > 0 ? firstCompressor.BuiltInVolumeRatio : 2.6);
        mechEfficiency.Text = Fmt(firstCompressor?.MechanicalEfficiency ?? .95);
        var ic = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.Intercooler);
        intercoolerBox.IsChecked = ic is not null || firstCompressor is not null;
        effectiveness.Text = Fmt(ic?.Effectiveness is > 0 ? ic.Effectiveness : .75);
        coolantTemperature.Text = Fmt(ic?.CoolantTemperatureK is > 0 ? ic.CoolantTemperatureK : 300);
        var bypass = components.Select(l => l.Component!).FirstOrDefault(c => c.Kind == GasLinkComponentKind.BypassRecirculation);
        bypassBox.IsChecked = bypass is not null;
        bypassTarget.Text = Fmt((bypass?.TargetPressurePa ?? 200000) / 1000);
        map = firstCompressor?.Map;
        UpdateMapInfo();
        currentInfo.Text = configuration.PrescribedBoost is { } pb
            ? $"Modo actual: admisión prescrita a {pb.PressurePa / 1000:F1} kPa abs ({pb.GaugePressurePa / 1000:F2} bar manométricos), {pb.TemperatureK:F0} K. Sin trabajo de compresor contabilizado."
            : components.Length == 0 ? "Modo actual: atmosférico."
            : "Componentes actuales:\n" + string.Join("\n", components.Select(l =>
                $"· {l.Id}: {l.Component!.Kind} (transmisión ×{l.Component.DriveRatio:G4}, ηmec {l.Component.MechanicalEfficiency:G4})"));
        var panel = new StackPanel { Margin = new(12) };
        Content = panel;
        panel.Children.Add(new TextBlock { Text = "Sobrealimentación", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new(4) });
        panel.Children.Add(new TextBlock { Text = "Modo", Margin = new(4, 8, 4, 2) });
        panel.Children.Add(modeBox);
        panel.Children.Add(new TextBlock
        {
            Text = "La admisión prescrita es una condición de borde de referencia: no contabiliza el trabajo del compresor y la potencia neta no es realista. La sobrealimentación física se acopla en la red gaseosa por grupo de admisión/bancada.",
            TextWrapping = TextWrapping.Wrap, Margin = new(4, 2, 4, 2)
        });
        void Field(string label, TextBox box, string hint)
        {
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
        panel.Children.Add(bypassBox);
        Field("Presión objetivo del bypass [kPa]", bypassTarget, "Apertura proporcional sobre el área física (ganancia 3·10⁻⁶ /Pa); la presión emerge de la red.");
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

    private void ImportMap()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Mapa CSV (*.csv)|*.csv|Todos (*.*)|*.*" };
        if (dialog.ShowDialog() != true) return;
        try { map = CompressorMap.FromCsv(File.ReadAllText(dialog.FileName)); UpdateMapInfo(); status.Text = "Mapa importado y validado."; }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException) { status.Text = error.Message; }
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

    private static string Fmt(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private void Apply()
    {
        try
        {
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
                FaceAreaM2 = .06, PressureLossCoefficient = 1.5,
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
