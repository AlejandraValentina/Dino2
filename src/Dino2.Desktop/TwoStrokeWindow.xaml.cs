using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Studies;
using Dino2.Core.Supercharging;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class TwoStrokeWindow : EngineDocument
{
    private TwoStrokeConfiguration template = TwoStrokeConfiguration.MotorcycleTemplate;
    private TwoStrokeConfiguration? original;
    private TwoStrokeSweep? curve, baseline;
    private readonly List<TwoStrokeSweep> historicalResults = [];
    private TwoStrokeComparisonEvidence? comparisonEvidence;
    private CancellationTokenSource? operation;
    private bool populating, dirty;
    private string? projectPath;
    private (TwoStrokeConfiguration Configuration, TwoStrokeSweep? Result, TwoStrokeComparisonEvidence? Evidence)? removedReference;
    private Field? invalidField;
    private readonly Dictionary<Field, TextBox> inputs = [];
    private CheckBox equilibrium = null!;
    private CheckBox dynamicReed = null!;
    private readonly Dictionary<string, TextBox> reedLeafInputs = [];
    private ComboBox scheme = null!;
    private ComboBox scavengingModel = null!;
    private ComboBox combustionModel = null!;
    private ComboBox scavengingExtraction = null!;
    private TextBlock scavengingHelp = null!;
    internal static readonly string[] ScavengingCodes = ["historico", "scre", "yamaha6", "yamaha14", "jetmasa", "custom", "geometrico"];
    internal static readonly string[] ScavengingLabels =
    [
        "Histórico (sin modelo Blair)", "Blair SCRE · prior genérico", "Blair Yamaha6 · prior de familia",
        "Blair Yamaha14 · experimental", "Jet–masa por zonas · experimental",
        "Perfil personalizado (cargado)", "Perfil geométrico experimental (cargado)"
    ];
    internal static readonly string[] ExtractionCodes = ["zona", "volumen", "jetreach"];

    internal static string ScavengingCodeFor(TwoStrokeConfiguration c) =>
        c.CustomBlairProfile is { } profile ? (profile.Id == "geometrico" ? "geometrico" : "custom")
        : c.Blair1990Scavenging switch
        {
            Blair1990ScavengingProfile.Scre => "scre",
            Blair1990ScavengingProfile.Yamaha6 => "yamaha6",
            Blair1990ScavengingProfile.Yamaha14 => "yamaha14",
            _ => c.Scavenging is not null ? "jetmasa" : "historico"
        };

    internal void UpdateScavengingHelp()
    {
        if (scavengingHelp is null) return;
        string code = ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, ScavengingCodes.Length - 1)];
        string ex = ExtractionCodes[Math.Clamp(scavengingExtraction.SelectedIndex, 0, ExtractionCodes.Length - 1)];
        string model = code switch
        {
            "historico" => "Histórico · Predeterminado histórico: barrido por zonas sin modelo Blair. Compatible con escape avanzado y boost sin restricción Blair.",
            "scre" => "Blair SCRE · Predeterminado en la plantilla 2T. Prior genérico ajeno al cilindro: requiere caracterización propia. Exige ports-v4 si hay CFD/escapes avanzados.",
            "yamaha6" => "Blair Yamaha6 · Alternativo. Prior de familia Yamaha; requiere caracterización del cilindro objetivo. Con acoplamiento ports-v4 por caras; si la configuración no lo cumple, la validación lo indica al instante junto a Simular.",
            "yamaha14" => "Blair Yamaha14 · Experimental. Perfil derivado; dominio SR de 0 a 1,8. Misma restricción ports-v4 que Yamaha6.",
            "jetmasa" => "Jet–masa · Experimental: zonas con tiempo de mezcla (campo en Combustión y pérdidas). No combina con Blair ni con perfil personalizado.",
            "custom" => "Perfil personalizado cargado: definilo con datos propios en Opciones científicas/Herramientas. Su evidencia y dominio se muestran en el resumen.",
            _ => "Geométrico · Experimental: acceso por chorros (JetReach) con geometría de transfers; requiere TransferJet en cada runner (editor de transfers 1D)."
        };
        string extraction = ex switch
        {
            "volumen" => "Extracción por volumen.",
            "jetreach" => ex == "jetreach" ? "Extracción JetReach · Experimental multicara: requiere TransferJet por runner y escape con geometría relativa; si falta, Verificar lo marca bloqueante." : "",
            _ => "Extracción homogénea por zona (predeterminada)."
        };
        scavengingHelp.Text = model + " " + extraction;
    }

    private void OpenDesignTools(int section)
    {
        var window = new DesignToolsWindow(() => CurrentConfiguration(),
            cfg => RestoreProject(WorkspaceSnapshot() with { Current = cfg }))
        { Owner = DialogOwner };
        window.SelectSection(section);
        window.ShowDialog();
        ValidateInputs();
        Render();
    }
    private readonly TwoStrokeStudyPanel studies;
    private static readonly Brush Blue = Brushes.SteelBlue, Orange = Brushes.DarkOrange, Green = Brushes.SeaGreen;

    public TwoStrokeWindow()
    {
        InitializeComponent();
        DesktopLayout.Fit(this);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.F5, System.Windows.Input.ModifierKeys.None, CalculateButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.O, System.Windows.Input.ModifierKeys.Control, OpenTwoStroke);
         DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control, SaveTwoStroke);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift, SaveAsTwoStroke);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control, ExportButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.Escape, System.Windows.Input.ModifierKeys.None, CancelButton);
        DesktopLayout.FormatGrid(ResultGrid);
        StyleResultRows(ResultGrid);
        ResultGrid.AutoGeneratingColumn += (_, e) =>
        {
            if (e.PropertyName == "Diagnóstico") e.Column.DisplayIndex = Math.Min(7, ResultGrid.Columns.Count);
            if (e.PropertyName == "BMEP_bar") e.Column.DisplayIndex = 5;
            if (e.PropertyName == "BSFC_g_kWh") e.Column.DisplayIndex = 6;
        };
        DesktopLayout.FormatGrid(ComparisonGrid);
        CycleMotion.BindRpm(TraceRpm);
        DuctPressure.BindRpm(TraceRpm);
        DuctPressure.AngleRequested += CycleMotion.Seek;
        var angularPlots = new[] { PressurePlot, PortsPlot, TemperaturePlot, FlowPlot };
        foreach (var plot in angularPlots) plot.ReferenceRequested += CycleMotion.Seek;
        CycleMotion.InspectionChanged += (angle, sample) =>
        {
            foreach (var plot in angularPlots) plot.SetReference(angle);
            PvPlot.SetReference(null, sample is null ? null : new Point(sample.Volume * 1e6, PvPressure(sample.Pressure)));
            DuctPressure.Seek(angle);
        };
        BuildEditor();
        Populate(template);
        studies = new(this);
        StudyHost.Content = studies;
        ConfigureRecovery("2t", () => dirty && operation is null, SaveRecovery, RestoreRecovery, ShowStatus);
        Closing += (_, e) => { e.Cancel = !CanCloseDocument(); if (!e.Cancel) ClearRecovery(); };
    }

    internal override WorkspaceTopology DescribeTopology() => WorkspaceTopology.Two(CurrentConfiguration());

    internal override IEnumerable<WorkspaceProperty> WorkspaceProperties() =>
        inputs.Select(item =>
        {
            var field = item.Key;
            var spec = TwoStrokeParameters.All.FirstOrDefault(p => p.ToString() == field.Label);
            return new WorkspaceProperty(field.Group, ParameterControl.Label(field.Label), () =>
            {
                ParametersGroup.SelectedItem = field.Group;
                ParametersContent.UpdateLayout();
                ParameterReference.Focus(item.Value);
            }, spec is null ? null : () =>
            {
                Analysis.SelectedItem = TwoStrokeStudyTab;
                studies.AssignFirstAxis(spec);
            });
        });

    internal override bool CanCloseDocument()
    {
        if (operation is not null)
        {
            operation.Cancel();
            ShowStatus("Cancelando la operación 2T antes de cerrar.");
            return false;
        }
        return CanDiscard() && studies.ConfirmDiscard();
    }

    private bool CanDiscard() => !dirty || DesktopLayout.ConfirmChanges(DialogOwner, Title, () => SaveProject(saveAs: false));

    private void UpdateProjectTitle() => Title = "Dino2 · Motor 2T · " +
        (projectPath is null ? "Sin nombre" : Path.GetFileName(projectPath)) + (dirty ? " *" : "");

    private void ValidateInputs()
    {
        invalidField = null;
        string? message = null;
        foreach (var (field, input) in inputs)
        {
            string? format = FieldValidation.Flexible(input.Text);
            FieldValidation.SetIsInvalid(input, format is not null);
            FieldValidation.SetMessage(input, format);
        }
        try
        {
            var config = CurrentConfiguration();
            TwoStrokeModelStatus.Text = "Cárter 0D · " +
                (config.RotaryIntake is not null ? "disco rotativo" : config.Reed.DynamicLeaf is null ? "láminas cuasiestáticas" : "láminas modales") + " · " +
                (config.DryMotoring ? "arrastre sin combustión" : config.Combustion.ProductEquilibrium ?
                    "combustión prescrita con equilibrio UV" : "combustión prescrita con productos congelados") + " · " +
                (config.IndependentTransfers is null ? "transfer agregado" : $"{config.IndependentTransfers.Paths.Count} ramas de transfer 1D") +
                $" · {TwoStrokeDesktopOptions.Profile(config)}. Predicción absoluta sin validación experimental.";
            TwoStrokeModelStatus.ToolTip = TwoStrokeModelStatus.Text + "\n" + string.Join("\n", config.ConfigurationNotices());
        }
        catch (ArgumentException ex)
        {
            message = ex.Message;
            invalidField = inputs.Keys.FirstOrDefault(field => ex.Message.Contains(field.Label, StringComparison.CurrentCultureIgnoreCase))
                ?? inputs.Keys.FirstOrDefault(field => ex.Message.Contains(field.Label.Split('[')[0].Trim(), StringComparison.CurrentCultureIgnoreCase)
                    && field.Label.Split('[')[0].Trim().Length >= 8);
            if (invalidField is null && ex.Message.Contains("RPM", StringComparison.OrdinalIgnoreCase))
                invalidField = inputs.Keys.FirstOrDefault(field => field.Label.Contains("RPM fin", StringComparison.OrdinalIgnoreCase));
            if (invalidField is { } key)
            {
                FieldValidation.SetIsInvalid(inputs[key], true);
                if (FieldValidation.GetMessage(inputs[key]) is null) FieldValidation.SetMessage(inputs[key], message);
            }
        }
        CalculateButton.IsEnabled = message is null;
        InputProblem.Content = message is null ? null :
            "No se puede simular: " + message + (invalidField is null ? "" : "  (pulsá para ir al campo)");
        InputProblem.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void InputProblem_Click(object sender, RoutedEventArgs e)
    {
        if (invalidField is not { } field) return;
        ParametersGroup.SelectedItem = field.Group;
        ParametersContent.UpdateLayout();
        ParameterReference.Focus(inputs[field]);
    }

    internal bool IsEditorFieldEnabled(string label) => inputs.Single(item => item.Key.Label == label).Value.IsEnabled;

    internal TwoStrokeConfiguration CurrentConfiguration()
    {
        var configuration = template;
        foreach (var (field, input) in inputs)
        {
            double value = Parse(input.Text, field.Label);
            if (value != field.Read(configuration)) configuration = field.Set(configuration, value);
        }

        configuration = configuration with
        {
            Combustion = configuration.Combustion with
            {
                ProductEquilibrium = equilibrium.IsChecked == true,
                Correlation = combustionModel.SelectedIndex == 1 ? TwoStrokeCombustionCorrelation.Galindo2011Global : null
            },
            Numerics = configuration.Numerics with { Scheme = (Core.GasDynamics.DuctScheme)scheme.SelectedItem },
            Reed = configuration.Reed with { DynamicLeaf = dynamicReed.IsChecked == true ? ReadReedLeaf() : null }
        };
        {
            string code = ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, ScavengingCodes.Length - 1)];
            configuration = code switch
            {
                "historico" => configuration with { Blair1990Scavenging = null, CustomBlairProfile = null, Scavenging = null, BlairExtraction = null },
                "scre" => configuration with { Blair1990Scavenging = Blair1990ScavengingProfile.Scre, CustomBlairProfile = null, Scavenging = null },
                "yamaha6" => configuration with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha6, CustomBlairProfile = null, Scavenging = null },
                "yamaha14" => configuration with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha14, CustomBlairProfile = null, Scavenging = null },
                "jetmasa" => configuration with
                {
                    Blair1990Scavenging = null, CustomBlairProfile = null,
                    Scavenging = configuration.Scavenging ?? new TwoStrokeScavenging(0.001)
                },
                _ => configuration with { Blair1990Scavenging = null, Scavenging = null }
            };
            string ex = ExtractionCodes[Math.Clamp(scavengingExtraction.SelectedIndex, 0, ExtractionCodes.Length - 1)];
            configuration = ex switch
            {
                "volumen" => configuration with { BlairExtraction = new BlairZoneExtraction(ByVolume: true) },
                "jetreach" => configuration with
                {
                    BlairExtraction = new BlairZoneExtraction(false,
                        configuration.BlairExtraction?.JetReach ?? new BlairJetReach(0.12, 0, 3))
                },
                _ => configuration with { BlairExtraction = null }
            };
        }
        configuration.Validate();
        return configuration;
    }

    private ReedLeaf ReadReedLeaf()
    {
        double Read(string key) => Parse(reedLeafInputs[key].Text, key);
        return new(Read("Longitud modal [mm]") / 1000, Read("Ancho modal [mm]") / 1000,
            Read("Espesor modal [mm]") / 1000, Read("Densidad modal [kg/m³]"),
            Read("Módulo de Young [GPa]") * 1e9, Read("Amortiguamiento modal ζ"),
            Read("Tope de alzada [mm]") / 1000, Read("Área efectiva de presión [mm²]") / 1e6);
    }

    internal static double Parse(string input, string label)
    {
        if ((double.TryParse(input, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) ||
            double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
            double.TryParse(input.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) &&
            double.IsFinite(value)) return value;
        throw new ArgumentException($"Revisá el valor de {label}.");
    }

    internal void Apply(TwoStrokeVariant variant, TwoStrokeSweep? result, TwoStrokeSweep? studyBase)
    {
        if (original is null && studyBase is not null)
        {
            original = studyBase.Configuration;
            baseline = studyBase;
        }
        curve = result;
        Populate(variant.Configuration);
        dirty = true; UpdateProjectTitle();
        Analysis.SelectedIndex = 0;
        ShowStatus("Variante aplicada. Simulá para obtener la traza angular.");
    }

    private void Populate(TwoStrokeConfiguration configuration)
    {
        populating = true;
        template = configuration;
        foreach (var (field, input) in inputs)
        {
            input.Text = field.Read(configuration).ToString("R", CultureInfo.CurrentCulture);
            input.IsEnabled = field.Label switch
            {
                "Cd de transfers" => configuration.Transfer.DischargeMap is null && configuration.Transfer.ReverseDischargeMap is null,
                "Cd de escape" => configuration.Exhaust.DischargeMap is null && configuration.Exhaust.ReverseDischargeMap is null &&
                    configuration.Exhaust.BlairCdaMap is null && configuration.Exhaust.BlairCdaReverseMap is null,
                "Cd de láminas" => configuration.Reed.DischargeMap is null && configuration.Reed.ReverseDischargeMap is null,
                _ => !field.Label.StartsWith("FMEP ", StringComparison.Ordinal) ||
                    configuration.FrictionModel == TwoStrokeFrictionModel.LegacyCoefficients
            };
            input.ToolTip = input.IsEnabled ? HelpFor(field.Label) : field.Label switch
            {
                "Cd de transfers" or "Cd de escape" or "Cd de láminas" =>
                    "Deshabilitado porque hay un mapa Cd importado para esta abertura: el valor ya no se usa. Quitalo con «Cd constante».",
                _ when field.Label.StartsWith("FMEP ") =>
                    "Deshabilitado: estos coeficientes FMEP solo se usan con el modelo de fricción LegacyCoefficients. La configuración actual usa otro modelo de pérdidas.",
                _ => HelpFor(field.Label)
            };
        }
        equilibrium.IsChecked = configuration.Combustion.ProductEquilibrium;
        dynamicReed.IsChecked = configuration.Reed.DynamicLeaf is not null;
        var leaf = configuration.Reed.DynamicLeaf ?? new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4);
        var leafValues = new Dictionary<string, double>
        {
            ["Longitud modal [mm]"] = leaf.LengthM * 1000,
            ["Ancho modal [mm]"] = leaf.WidthM * 1000,
            ["Espesor modal [mm]"] = leaf.ThicknessM * 1000,
            ["Densidad modal [kg/m³]"] = leaf.DensityKgM3,
            ["Módulo de Young [GPa]"] = leaf.YoungModulusPa / 1e9,
            ["Amortiguamiento modal ζ"] = leaf.DampingRatio,
            ["Tope de alzada [mm]"] = leaf.LimitM * 1000,
            ["Área efectiva de presión [mm²]"] = leaf.EffectivePressureAreaM2 * 1e6
        };
        foreach (var (label, input) in reedLeafInputs) input.Text = leafValues[label].ToString("R", CultureInfo.CurrentCulture);
        scheme.SelectedItem = configuration.Numerics.Scheme;
        combustionModel.SelectedIndex = configuration.Combustion.Correlation == TwoStrokeCombustionCorrelation.Galindo2011Global ? 1 : 0;
        scavengingModel.SelectedIndex = Array.IndexOf(ScavengingCodes, ScavengingCodeFor(configuration));
        scavengingExtraction.SelectedIndex = configuration.BlairExtraction switch
        {
            { JetReach: not null } => 2,
            { ByVolume: true } => 1,
            _ => 0
        };
        UpdateScavengingHelp();
        string Contour(PistonPort port) => port.WidthProfile is null
            ? "rectangular constante"
            : $"CSV {port.WidthProfileSource} · {port.WidthProfile.Count} puntos · SHA-256 {port.WidthProfileSha256}";
        string MapInfo(DischargeMap? forward, DischargeMap? reverse) => forward is null && reverse is null
            ? "Cd constante"
            : string.Join(" / ", new[] { forward, reverse }.Where(m => m is not null)
                .Select(m => $"mapa {m!.Metadata.Direction} · {m.Metadata.CompatibleModel} · {m.Points.Count} puntos · f={m.Points.Min(p => p.Opening):G3}–{m.Points.Max(p => p.Opening):G3}, r={m.Points.Min(p => p.PressureRatio):G3}–{m.Points.Max(p => p.PressureRatio):G3} · {m.Metadata.Source} · SHA {m.Metadata.DataSha256[..Math.Min(12, m.Metadata.DataSha256.Length)]}"));
        PortContourInfo.Text = $"Transfers: {Contour(configuration.Transfer)} · {MapInfo(configuration.Transfer.DischargeMap, configuration.Transfer.ReverseDischargeMap)}. " +
            $"Escape: {Contour(configuration.Exhaust)} · {MapInfo(configuration.Exhaust.DischargeMap, configuration.Exhaust.ReverseDischargeMap)}. " +
            $"Láminas: {MapInfo(configuration.Reed.DischargeMap, configuration.Reed.ReverseDischargeMap)}. " +
            (configuration.IndependentTransfers is { } topology
                ? $"Transfers 1D: {topology.Paths.Count} ramas; fases cárter/cilindro " +
                  string.Join("; ", topology.Paths.Select(path => $"{path.CrankcasePhaseDeg:G3}/{path.CylinderPhaseDeg:G3}°")) +
                  $"; mapas ports-v4 por cara {topology.Paths.Sum(path => new[] { path.CrankcaseFace?.PortsV4DischargeMap,
                      path.CrankcaseFace?.PortsV4ReverseDischargeMap, path.CylinderFace?.PortsV4DischargeMap,
                      path.CylinderFace?.PortsV4ReverseDischargeMap }.Count(map => map is not null))}. "
                : "Transfers 1D por cara desactivados. ") +
            "Anchos múltiples se representan como agregado.";
        populating = false;
        ValidateInputs();
        ClearResolution();
        Render();
    }

    private void ImportTransferContour_Click(object sender, RoutedEventArgs e) => ImportPortContour(true);
    private void ImportExhaustContour_Click(object sender, RoutedEventArgs e) => ImportPortContour(false);

    private void ScientificOptions_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = CurrentConfiguration();
            ScientificOptionsWindow.Edit(DialogOwner, TwoStrokeScientificOptions.From(configuration),
                options => options.BlairProfilesByCylinder is null ? options.Apply(configuration) :
                    throw new ArgumentException("La lista por cilindro corresponde al editor multicilíndrico."),
                candidate => candidate.Validate(), candidate =>
                {
                    Populate(candidate);
                    Edited();
                }, "Para usar un perfil propio, declaralo en customBlairProfile y poné blair1990Scavenging en null. " +
                    "Wiebe explícita y Annand requieren parámetros declarados. CombustionCorrelation admite null o Galindo2011Global; " +
                    "la correlación es empírica, requiere x_r < 0,485 y guarda sus entradas y resultados por ciclo.");
        }
        catch (ArgumentException error) { ShowStatus(error.Message); }
    }

    private void Preset_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (TwoStrokeDesktopOptions.ChoosePreset(DialogOwner) is not int cells) return;
        ParametersGroup.SelectedItem = "Resolución numérica";
        if (cells == 0) return;
        var candidate = TwoStrokeDesktopOptions.ApplyPreset(CurrentConfiguration(), cells);
        candidate.Validate();
        Populate(candidate);
        Edited();
    });

    private void EditTransferFaces_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = CurrentConfiguration();
            var editor = new TransferFaceEditorWindow(configuration) { Owner = DialogOwner };
            if (editor.ShowDialog() != true || editor.Result is not { } transfers) return;
            template = configuration with { IndependentTransfers = transfers };
            Populate(template);
            Edited();
            ShowStatus($"Transfers 1D configurados: {transfers.Paths.Count} ramas con caras independientes.");
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            ShowStatus(ex.Message);
        }
    }

    private void ClearTransferFaces_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = CurrentConfiguration();
            if (configuration.IndependentTransfers is null) return;
            template = configuration with { IndependentTransfers = null };
            Populate(template);
            Edited();
            ShowStatus("Topología 1D independiente quitada; se usa el transfer agregado.");
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            ShowStatus(ex.Message);
        }
    }

    private void ImportTransferMap_Click(object sender, RoutedEventArgs e) => ImportPortMap(true);
    private void ImportExhaustMap_Click(object sender, RoutedEventArgs e) => ImportPortMap(false);
    private void ImportReedMap_Click(object sender, RoutedEventArgs e) => ImportReedMap();
    private void ViewMaps_Click(object sender, RoutedEventArgs e)
    {
        MapViewer.ShowMaps(DischargeMapView.TwoStrokeMaps(template));
        Analysis.SelectedItem = MapTab;
    }

    private void MapViewer_Loaded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == MapViewer)
            MapViewer.ShowMaps(DischargeMapView.TwoStrokeMaps(template));
    }

    private void ImportReedMap()
    {
        Guard(() =>
        {
            string? path = Choose(false, "Mapa Cd CSV (*.csv)|*.csv", "mapa-cd-laminas.csv");
            if (path is null) return;
            ApplyReedMap(DischargeMapFile.Load(path));
        });
    }

    internal void ApplyReedMap(ImportedDischargeMap imported)
    {
        var configuration = CurrentConfiguration();
        var map = imported.Map;
        if (!map.SupportsPortContract("reed_open_area"))
            throw new InvalidDataException("El mapa de láminas requiere un contrato de puerto compatible con reed_open_area.");
        if (configuration.Numerics.Exterior != Dino2.Core.GasDynamics.ExteriorBoundary.PressureReservoir)
            throw new InvalidDataException("El mapa de láminas requiere el contorno de presión ports-v4.");
        var reed = map.Metadata.Direction.Equals("reverse", StringComparison.OrdinalIgnoreCase)
            ? configuration.Reed with { ReverseDischargeMap = map }
            : configuration.Reed with { DischargeMap = map };
        var candidate = configuration with { Reed = reed };
        candidate.Validate();
        Populate(candidate);
        Edited();
        ShowStatus($"Mapa Cd de láminas importado: {imported.Source}, {map.Metadata.Direction}, {map.Points.Count} puntos, SHA-256 {imported.Sha256[..12]}…");
    }

    private void ImportPortMap(bool transfer)
    {
        Guard(() =>
        {
            string? path = Choose(false, "Mapa Cd CSV (*.csv)|*.csv", "mapa-cd.csv");
            if (path is null) return;
            var imported = DischargeMapFile.Load(path);
            ApplyPortMap(transfer, imported);
        });
    }

    internal void ApplyPortMap(bool transfer, ImportedDischargeMap imported)
    {
        var configuration = CurrentConfiguration();
        var port = transfer ? configuration.Transfer : configuration.Exhaust;
        var map = imported.Map;
        string compatible = transfer ? "two-stroke-0d-isentropic-nozzle" : "ports-v4-equivalent-capacity-v1";
        bool compatibleTransfer = string.Equals(map.Metadata.CompatibleModel, compatible, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(map.Metadata.PressureConvention, DischargeMap.NozzlePressureConvention, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(map.Metadata.ReferenceArea, "port_open_area", StringComparison.OrdinalIgnoreCase);
        if (transfer ? !compatibleTransfer : !map.SupportsPortContract("port_open_area"))
            throw new InvalidDataException($"El mapa requiere port_open_area y un contrato compatible con {compatible}.");
        if (!transfer && configuration.Numerics.Exterior != Dino2.Core.GasDynamics.ExteriorBoundary.PressureReservoir)
            throw new InvalidDataException("El mapa de escape 2T requiere el contorno de presión ports-v4; seleccione ese modelo de interfaz antes de importar.");
        var updated = map.Metadata.Direction.Equals("reverse", StringComparison.OrdinalIgnoreCase)
            ? port with { ReverseDischargeMap = map }
            : port with { DischargeMap = map };
        var candidate = transfer ? configuration with { Transfer = updated } : configuration with { Exhaust = updated };
        candidate.Validate();
        Populate(candidate);
        Edited();
        ShowStatus($"Mapa Cd {(transfer ? "de transfer 0D" : "de escape ports-v4 1D")} importado: {imported.Source}, {map.Metadata.Direction}, {map.Points.Count} puntos, SHA-256 {imported.Sha256[..12]}…");
    }

    private void ClearMaps_Click(object sender, RoutedEventArgs e)
    {
        Guard(() =>
        {
            ClearPortMaps();
        });
    }

    internal void ClearPortMaps()
    {
        var configuration = CurrentConfiguration();
        static PistonPort ClearMaps(PistonPort port) => port with
        { DischargeMap = null, ReverseDischargeMap = null, PortsV4DischargeMap = null, PortsV4ReverseDischargeMap = null,
            BlairCdaMap = null, BlairCdaReverseMap = null };
        template = configuration with
        {
            Transfer = ClearMaps(configuration.Transfer),
            Exhaust = ClearMaps(configuration.Exhaust),
            Reed = configuration.Reed with { DischargeMap = null, ReverseDischargeMap = null },
            IndependentTransfers = configuration.IndependentTransfers is { } topology
                ? new TransferDuctSet(topology.Paths.Select(path => path with
                {
                    CrankcaseFace = path.CrankcaseFace is null ? null : ClearMaps(path.CrankcaseFace),
                    CylinderFace = path.CylinderFace is null ? null : ClearMaps(path.CylinderFace)
                }).ToArray()) : null
        };
        Populate(template);
        Edited();
        ShowStatus("Se usa Cd constante en láminas, transfer y escape.");
    }

    private void ImportPortContour(bool transfer)
    {
        Guard(() =>
        {
            var configuration = CurrentConfiguration();
            var port = transfer ? configuration.Transfer : configuration.Exhaust;
            string? path = Choose(false, "Contorno de lumbrera CSV (*.csv)|*.csv", "contorno-lumbrera.csv");
            if (path is null) return;
            var imported = PistonPortWidthProfileFile.Load(path, port.HeightM, port.WidthM);
            var updated = port with { WidthProfile = imported.Points, WidthProfileSource = imported.Source,
                WidthProfileSha256 = imported.Sha256 };
            var candidate = transfer ? configuration with { Transfer = updated } : configuration with { Exhaust = updated };
            candidate.Validate();
            Populate(candidate);
            Edited();
            ShowStatus($"Contorno {(transfer ? "de transfer" : "de escape")} importado: {imported.Source}, SHA-256 {imported.Sha256[..12]}…");
        });
    }

    private void Edited()
    {
        if (populating) return;
        dirty = true; UpdateProjectTitle();
        curve = null;
        ClearResolution();
        Render();
        ValidateInputs();
        ShowStatus("Configuración modificada. Simulá para actualizar la curva.");
    }

    private void Example_Click(object sender, RoutedEventArgs e)
    {
        if (!CanDiscard()) return;
        original = null;
        baseline = curve = null;
        historicalResults.Clear();
        Populate(TwoStrokeConfiguration.MotorcycleTemplate);
        removedReference = null;
        projectPath = null;
        ClearRecovery();
        dirty = true;
        UpdateProjectTitle();
        ShowStatus("Proyecto nuevo a partir de la plantilla 2T.");
    }

    private void Keep_Click(object sender, RoutedEventArgs e)
    {
        if (curve is null || original is not null) return;
        original = curve.Configuration;
        baseline = curve;
        ClearResolution();
        dirty = true; UpdateProjectTitle();
        Render();
        ShowStatus(TwoStrokeFiles.IsScientificallyCurrent(curve) ? "Curva original A conservada." : "Referencia A histórica conservada para inspección. Recalculá A antes de comparar.");
    }

    private void RemoveOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (original is null || MessageBox.Show(DialogOwner, "¿Quitar la referencia A del proyecto?", "Referencia A",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        removedReference = (original, baseline, comparisonEvidence);
        original = null;
        baseline = null;
        ClearResolution();
        dirty = true; UpdateProjectTitle();
        Render();
        ShowStatus("Se quitó la referencia A del proyecto 2T.");
    }
    private void UndoOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (original is not null || removedReference is not { } prior) return;
        (original, baseline, comparisonEvidence) = prior;
        removedReference = null;
        dirty = true;
        UpdateProjectTitle();
        Render();
    }

    private async void RecalculateOriginal_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (original is null) return;
        await Execute("Recalculando explícitamente A…", async token =>
        {
            if (baseline is not null && !historicalResults.Contains(baseline)) historicalResults.Add(baseline);
            var result = await Task.Run(() => TwoStrokeSimulator.Sweep(original, cancellation: token));
            baseline = result; dirty = true; UpdateProjectTitle(); Render();
            ShowStatus("Curva A recalculada con la revisión vigente. El resultado anterior queda en el historial.");
        });
    });

    private void Cancel_Click(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async void Resume_Click(object sender, RoutedEventArgs e) => await Guard(ResumeEditorAsync);

    internal async Task ResumeEditorAsync()
    {
        if (curve is not { } previous || previous.Runs.FirstOrDefault(r => r.RestartState is not null)?.RestartState is not { } restart)
            return;
        var config = TwoStrokeDesktopOptions.ForResume(CurrentConfiguration(), restart.StepAttempts);
        await Execute($"Reanudando {restart.Rpm} RPM desde EVO…", async token =>
        {
            var run = await Task.Run(() => TwoStrokeSimulator.Resume(config, restart, cancellation: token), token);
            curve = new(config, previous.Runs.Select(r => r.Rpm == run.Rpm ? run : r).ToArray(), config.Revision)
                { Provenance = Dino2.Core.ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, config.Revision) };
            Populate(config);
            dirty = true;
            UpdateProjectTitle();
            ShowStatus($"{run.Rpm} RPM · {StateLabel(run.Status)} · presupuesto {config.Numerics.MaximumStepAttempts:N0}.");
        });
    }

    private async void Calculate_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        var config = CurrentConfiguration();
        var previous = curve;
        var stamp = Dino2.Core.ResultProvenance.Capture(TwoStrokeConfiguration.ModelId, config.Revision);
        var pending = new List<TwoStrokeRun>();
        var clock = Stopwatch.StartNew();
        await Execute("Calculando curva 2T…", async token =>
        {
            var progress = new Progress<TwoStrokeRun>(run =>
            {
                if (operation?.Token != token) return;
                pending.Add(run);
                curve = new(config, pending.ToArray(), config.Revision) { Provenance = stamp };
                Render();
                ShowStatus($"{run.Rpm} RPM · {StateLabel(run.Status)} · {pending.Count}/{config.SpeedValues().Count()}");
            });
            try
            {
                ClearResolution();
                var saved = original;
                if (curve is not null && !TwoStrokeFiles.IsScientificallyCurrent(curve) && !historicalResults.Contains(curve))
                    historicalResults.Add(curve);
                var result = await Task.Run(() => TwoStrokeSimulator.Sweep(config, progress: progress, cancellation: token, observeDuctPressure: true));
                if (saved == config) baseline = result;
                curve = result;
                template = config;
                dirty = true; UpdateProjectTitle();
                Render();
                ShowStatus($"Curva 2T: {result.Runs.Count(r => r.Point is not null)}/{result.Runs.Count} regímenes periódicos · {clock.Elapsed.TotalSeconds:F2} s.");
                if (config.Numerics.BoundaryNotice() is { } notice) Status.Text += " " + notice;
            }
            catch (OperationCanceledException)
            {
                if (pending.Count > 0) { curve = new(config, pending.ToArray(), config.Revision) { Provenance = stamp }; dirty = true; UpdateProjectTitle(); }
                else curve = previous;
                Render();
                ShowStatus($"Cálculo cancelado. {pending.Count} de {config.SpeedValues().Count()} regímenes procesados.");
            }
            catch
            {
                curve = previous;
                Render();
                throw;
            }
        });
    });

    private async void VerifyAB_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (ComparisonRpm.SelectedItem is not int rpm || original is null || curve is null ||
            !TwoStrokeFiles.CanCompare(baseline, curve)) return;
        var a = original;
        var b = curve.Configuration;
        var pa = baseline!.Runs.Single(r => r.Rpm == rpm).Point!;
        var pb = curve.Runs.Single(r => r.Rpm == rpm).Point!;
        await Execute("Verificando malla A/B…", async token =>
        {
            var progress = new Progress<string>(ShowStatus);
            var result = await Task.Run(() => TwoStrokeComparison.Verify(a, b, pa, pb, token, progress));
            comparisonEvidence = new(rpm, result);
            dirty = true; UpdateProjectTitle();
            RenderResolution();
            ShowStatus("Contraste A/B terminado.");
        });
    });

    private void ClearResolution()
    {
        comparisonEvidence = null;
        Resolution.Text = "";
    }

    private void RenderResolution()
    {
        if (comparisonEvidence is not { Rpm: var rpm, Check: var result }) return;
        string revision = curve is not null && result.NumericalRevision == TwoStrokeStudy.VerificationRevision(curve.Configuration)
            ? "" : " · evidencia histórica o de otra revisión";
        Resolution.Text = $"{rpm} RPM · {StudyLabel(result.Verdict)} · " +
            string.Join(" / ", result.Levels.Select(l => $"×{l.Scale} {F(l.Advantage)}")) +
            $" N·m · banda observada {F(result.ObservedBand)} N·m{revision} " +
            string.Join(" ", result.Levels.Select(l => l.Error).Where(x => x is not null).Distinct());
    }

    internal async Task Execute(string status, Func<CancellationToken, Task> work)
    {
        if (operation is not null) return;
        using var active = new CancellationTokenSource();
        operation = active;
        Commands.IsEnabled = Editor.IsEnabled = ComparisonControls.IsEnabled = false;
        studies.SetBusy(true);
        CancelButton.IsEnabled = true;
        ShowStatus(status);
        try { await work(active.Token); }
        catch (OperationCanceledException) when (active.IsCancellationRequested) { ShowStatus("Operación cancelada."); }
        finally
        {
            operation = null;
            Commands.IsEnabled = Editor.IsEnabled = ComparisonControls.IsEnabled = true;
            studies.SetBusy(false);
            CancelButton.IsEnabled = false;
            Render();
        }
    }

    internal async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArithmeticException)
        { ShowStatus(ex.Message); }
    }

    internal void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArithmeticException)
        { ShowStatus(ex.Message); }
    }

    internal void ShowStatus(string message) => Status.Text = message;
    internal TwoStrokeConfiguration StudyBase(bool useOriginal) =>
        useOriginal ? original ?? throw new ArgumentException("Conservá primero la configuración A.") : CurrentConfiguration();

    private async void Open_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (!CanDiscard()) return;
        string? path = Choose(false, "Proyecto Dino2 2T (*.json)|*.json", "motor-2t.dino2.json");
        if (path is null) return;
        await LoadProjectAsync(path);
    });

    internal Task LoadProjectAsync(string path) => Execute("Abriendo proyecto 2T…", async token =>
    {
        var project = await Task.Run(() => TwoStrokeFiles.Load(path), token);
        token.ThrowIfCancellationRequested();
        RestoreProject(project);
        projectPath = Path.GetFullPath(path);
        UpdateProjectTitle();
        ClearRecovery();
    });

    internal void RestoreProject(TwoStrokeProject project)
    {
        historicalResults.Clear();
        historicalResults.AddRange(project.HistoricalResults ?? Array.Empty<TwoStrokeSweep>());
        original = project.Original;
        baseline = project.OriginalResult;
        curve = project.CurrentResult;
        Populate(project.Current);
        comparisonEvidence = project.Resolution;
        RenderResolution();
        dirty = false;
        ShowStatus("Proyecto 2T recuperado.");
        if (project.Current.Numerics.BoundaryNotice() is { } notice) Status.Text += " " + notice;
        if ((curve is not null && !CurrentRevision(curve)) || (baseline is not null && !CurrentRevision(baseline)))
            Status.Text += " Resultado de otra revisión. Recalculá antes de interpretarlo.";
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveProject(saveAs: false);
    private void SaveAs_Click(object sender, RoutedEventArgs e) => SaveProject(saveAs: true);

    private bool SaveProject(bool saveAs)
    {
        bool saved = false;
        Guard(() =>
        {
            var current = CurrentConfiguration();
            string? path = saveAs || projectPath is null
                ? Choose(true, "Proyecto Dino2 2T (*.json)|*.json", "motor-2t.dino2.json") : projectPath;
            if (path is null) return;
            TwoStrokeFiles.Save(path, Snapshot(current));
            projectPath = Path.GetFullPath(path);
            dirty = false;
            UpdateProjectTitle();
            ClearRecovery(explicitSave: true);
            ShowStatus("Proyecto 2T guardado.");
            saved = true;
        });
        return saved;
    }

    internal void OpenWorkspaceAsset(EngineeringAttachmentKind kind,string path)
    {
        switch (kind)
        {
            case EngineeringAttachmentKind.PressureField:
                var archive = PressureFieldFiles.Load(path);
                if (archive.PeriodDeg != 360) throw new ArgumentException("El campo de presión no corresponde a un ciclo 2T.");
                DuctPressure.ShowArchive(archive);
                Analysis.SelectedItem = DuctPressureTab;
                break;
            case EngineeringAttachmentKind.Study:
                studies.LoadStudy(path);
                Analysis.SelectedItem = TwoStrokeStudyTab;
                break;
            default:
                throw new ArgumentException("Usá Calibración para abrir una campaña.");
        }
        ShowEditorView();
    }

    internal TwoStrokeProject WorkspaceSnapshot() => Snapshot(CurrentConfiguration());

    private TwoStrokeProject Snapshot(TwoStrokeConfiguration current) =>
        new(current, original, TwoStrokeFiles.SameConfiguration(curve?.Configuration, current) ? curve : null,
            baseline, comparisonEvidence, historicalResults.ToArray());

    private sealed record RecoveryDraft(string? Path, TwoStrokeProject Project, Dictionary<string, string> Fields,
        Dictionary<string, string> ReedFields, bool Equilibrium, bool DynamicReed, DuctScheme Scheme);

    private void SaveRecovery(string path)
    {
        TwoStrokeConfiguration current;
        try { current = CurrentConfiguration(); }
        catch (ArgumentException) { current = template; }
        RecoveryStore.Write(path, new RecoveryDraft(projectPath, Snapshot(current),
            inputs.ToDictionary(p => p.Key.Label, p => p.Value.Text),
            reedLeafInputs.ToDictionary(p => p.Key, p => p.Value.Text),
            equilibrium.IsChecked == true, dynamicReed.IsChecked == true, (DuctScheme)scheme.SelectedItem));
    }

    private void RestoreRecovery(string path)
    {
        var draft = RecoveryStore.Read<RecoveryDraft>(path);
        draft.Project.Current.Validate();
        projectPath = draft.Path;
        RestoreProject(draft.Project);
        populating = true;
        foreach (var (field, input) in inputs)
            if (draft.Fields.TryGetValue(field.Label, out string? value)) input.Text = value;
        foreach (var (name, input) in reedLeafInputs)
            if (draft.ReedFields.TryGetValue(name, out string? value)) input.Text = value;
        equilibrium.IsChecked = draft.Equilibrium;
        dynamicReed.IsChecked = draft.DynamicReed;
        scheme.SelectedItem = draft.Scheme;
        populating = false;
        ValidateInputs();
        dirty = true;
        UpdateProjectTitle();
    }

    private void Export_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (curve is null) return;
        string? path = Choose(true, "CSV (*.csv)|*.csv", "curva-2t.csv");
        if (path is null) return;
        TwoStrokeFiles.Export(path, curve, includeConfiguration: true);
        if (baseline is not null && TwoStrokeFiles.CanCompare(baseline, curve))
        {
            TwoStrokeFiles.ExportComparison(Path.ChangeExtension(path, ".ab.csv"), baseline, curve);
            if (comparisonEvidence is not null) TwoStrokeFiles.ExportComparisonResolution(Path.ChangeExtension(path, ".ab-resolution.csv"), comparisonEvidence);
        }
        ShowStatus("CSV 2T exportado.");
    });

    private void ExportTrace_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (TracePoint() is not { } point) return;
        string? path = Choose(true, "CSV (*.csv)|*.csv", "ciclo-2t.csv");
        if (path is null) return;
        TwoStrokeFiles.ExportTrace(path, point, curve?.Provenance);
        ShowStatus("Traza 2T exportada.");
    });

    internal string? Choose(bool save, string filter, string name)
    {
        FileDialog dialog = save ? new SaveFileDialog() : new OpenFileDialog();
        dialog.Filter = filter;
        if (save) dialog.FileName = name;
        return dialog.ShowDialog(DialogOwner) == true ? dialog.FileName : null;
    }

    private void Render()
    {
        KeepButton.IsEnabled = curve is not null && original is null;
        UndoOriginalButton.IsEnabled = original is null && removedReference.HasValue;
        ExportButton.IsEnabled = curve is not null;
        ResumeButton.IsEnabled = operation is null && curve?.Runs.Any(r => r.RestartState is not null) == true;
        RecalculateOriginalButton.IsEnabled = original is not null && baseline is not null && !TwoStrokeFiles.IsScientificallyCurrent(baseline) && operation is null;
        RemoveOriginalButton.IsEnabled = original is not null;
        UndoOriginalButton.IsEnabled = original is null && removedReference.HasValue;
        RenderCurves(PowerPlot, TorquePlot, baseline, curve);
        ResultGrid.ItemsSource = curve?.Runs.Select(r => Describe(r)).ToArray();
        var turboSpeeds = Points(curve).Where(p => p.Turbocharging is not null).Select(p => p.Rpm).ToArray();
        TwoStrokeTurboPanel.Visibility = turboSpeeds.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        FillRpm(TwoStrokeTurboRpm, turboSpeeds);
        RefreshTwoStrokeTurboBalance();
        ApplyResultLevel();
        UpdateDomainNotice();
        ResultProvenance.Visibility = curve is null ? Visibility.Collapsed : Visibility.Visible;
        ResultSource.Text = curve is null ? "" :
            $"{curve.Runs.Count(r => r.Point is not null)}/{curve.Configuration.SpeedValues().Count()} previstos periódicos · " +
            "predicción condicionada a las entradas y a la malla.\n" +
            string.Join("\n", curve.Configuration.ConfigurationNotices()) + "\n" +
            Dino2.Core.ResultProvenance.Describe(curve.Provenance);
        bool historical = baseline is not null && curve is not null && !TwoStrokeFiles.CanCompare(baseline, curve);
        var pairs = Points(historical ? null : baseline).Join(Points(curve), a => a.Rpm, b => b.Rpm, (a, b) => new
        {
            RPM = a.Rpm, A_W = a.ShaftPowerW, B_W = b.ShaftPowerW, Delta_W = b.ShaftPowerW - a.ShaftPowerW,
            A_Nm = a.ShaftTorqueNm, B_Nm = b.ShaftTorqueNm, Delta_Nm = b.ShaftTorqueNm - a.ShaftTorqueNm,
            Cambio_potencia_pct = ResultPresentation.Percent(a.ShaftPowerW, b.ShaftPowerW - a.ShaftPowerW),
            Cambio_par_pct = ResultPresentation.Percent(a.ShaftTorqueNm, b.ShaftTorqueNm - a.ShaftTorqueNm),
            Delta_atrapada_mg = (b.FreshTrappedKg - a.FreshTrappedKg) * 1e6
        }).ToArray();
        ComparisonNotice.Text = historical
            ? "Curvas históricas o modelos distintos. La comparación cuantitativa requiere revisiones equivalentes."
            : "Diferencias B − A en regímenes comunes. Resolución de par y potencia al mismo régimen.";
        if (baseline is not null && curve is not null && TwoStrokeDesktopOptions.DifferentNumerics(baseline.Configuration, curve.Configuration))
            ComparisonNotice.Text += " A y B usan configuraciones numéricas distintas.";
        var noticeA = baseline?.Configuration.Numerics.BoundaryNotice();
        var noticeB = curve?.Configuration.Numerics.BoundaryNotice();
        if (noticeA == noticeB && noticeA is not null) ComparisonNotice.Text += " " + noticeA;
        else
        {
            if (noticeA is not null) ComparisonNotice.Text += " A: " + noticeA;
            if (noticeB is not null) ComparisonNotice.Text += " B: " + noticeB;
        }
        ComparisonGrid.ItemsSource = pairs;
        FillRpm(ComparisonRpm, pairs.Select(p => p.RPM));
        FillRpm(TraceRpm, Points(curve).Where(p => p.Trace.Count > 0).Select(p => p.Rpm));
        TwoStrokeConfiguration cfg;
        try { cfg = CurrentConfiguration(); }
        catch (ArgumentException)
        {
            GeometrySummary.Text = "Revisá los campos del motor para actualizar la geometría.";
            RefreshParameterReference(null, alreadyValidated: true);
            RenderTrace();
            return;
        }
        GeometrySummary.Text = FormattableString.CurrentCulture($"{cfg.Geometry.DisplacementM3 * 1e6:F1} cm³ · Compresión atrapada {cfg.TrappedCompressionRatio:F2} · Primaria {cfg.PrimaryCompressionRatio:F2}");
        RefreshParameterReference(cfg, alreadyValidated: true);
        RenderTrace();
    }

    private void ResultLevel_Changed(object sender, RoutedEventArgs e) => ApplyResultLevel();

    private void TwoStrokeTurboRpmChanged(object sender, SelectionChangedEventArgs e) => RefreshTwoStrokeTurboBalance();

    private void RefreshTwoStrokeTurboBalance()
    {
        if (TwoStrokeTurboBalance is null) return;
        var turbo = TwoStrokeTurboRpm.SelectedItem is int rpm
            ? Points(curve).FirstOrDefault(p => p.Rpm == rpm)?.Turbocharging : null;
        TwoStrokeTurboBalance.Text = turbo is null ? "" :
            $"Eje {turbo.ShaftSpeedRpm:F0} RPM · turbina {turbo.TurbinePowerW:F1} W · compresor {turbo.CompressorPowerW:F1} W · " +
            $"cojinetes {turbo.BearingLossW:F2} W · residuo {turbo.ShaftResidualW:F3} W\n" +
            $"Admisión {turbo.IntakePressurePa / 1000:F2} kPa / {turbo.IntakeTemperatureK:F1} K · " +
            $"escape {turbo.CollectorPressurePa / 1000:F2} kPa / {turbo.CollectorTemperatureK:F1} K · " +
            $"wastegate {turbo.WastegateOpening:P0} ({turbo.WastegateMassFlowKgPerS:G4} kg/s)";
    }

    private void ApplyResultLevel()
    {
        if (ResultGrid?.Columns is null) return;
        bool main = MainResultsView?.IsChecked == true;
        foreach (DataGridColumn column in ResultGrid.Columns)
        {
            string header = column.Header?.ToString() ?? "";
            bool isMain = header == "RPM" || header == "Estado" || header.Contains("Indicada neta") ||
                header.Contains("Cigüeñal") || header.StartsWith("Par [") || header.Contains("BMEP") ||
                header.Contains("Consumo") || header == "Diagnóstico";
            column.Visibility = !main || isMain ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static void StyleResultRows(DataGrid grid)
    {
        var style = new Style(typeof(DataGridRow));
        var bad = new DataTrigger { Binding = new Binding("Estado"), Value = "Fuera de dominio" };
        bad.Setters.Add(new Setter(DataGridRow.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xFD, 0xEC, 0xEA))));
        style.Triggers.Add(bad);
        var bad2 = new DataTrigger { Binding = new Binding("Estado"), Value = "Fallo numérico" };
        bad2.Setters.Add(new Setter(DataGridRow.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xFD, 0xEC, 0xEA))));
        style.Triggers.Add(bad2);
        var warn = new DataTrigger { Binding = new Binding("Estado"), Value = "No convergió" };
        warn.Setters.Add(new Setter(DataGridRow.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xD6))));
        style.Triggers.Add(warn);
        var warn2 = new DataTrigger { Binding = new Binding("Estado"), Value = "Sin periodicidad" };
        warn2.Setters.Add(new Setter(DataGridRow.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xFF, 0xF3, 0xD6))));
        style.Triggers.Add(warn2);
        grid.RowStyle = style;
    }

    private void DomainGo_Click(object sender, RoutedEventArgs e) => SelectTab(Analysis, "Resultados");

    private void DomainField_Click(object sender, RoutedEventArgs e)
    {
        var field = inputs.Keys.FirstOrDefault(f => f.Label.StartsWith("Relación aire/combustible", StringComparison.Ordinal));
        if (field is null) return;
        if (!UxPreferences.Current.AdvancedMode && field.Group == "Resolución numérica") { UxPreferences.Current.SetAdvancedMode(true); ApplyDisplayMode(true); }
        ParametersGroup.SelectedItem = field.Group;
        ParametersContent.UpdateLayout();
        ParameterReference.Focus(inputs[field]);
    }

    private void UpdateDomainNotice()
    {
        if (curve is null) { DomainNotice.Visibility = Visibility.Collapsed; return; }
        var failed = curve.Runs.Where(r => r.Point is null).ToArray();
        if (failed.Length == 0) { DomainNotice.Visibility = Visibility.Collapsed; return; }
        var groups = failed.GroupBy(r => StateLabel(r.Status)).Select(g => $"{g.Key}: {g.Count()}").ToArray();
        string cause = failed.Select(r => r.Failure).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? "sin diagnóstico del modelo";
        DomainNoticeText.Text = $"{failed.Length} de {curve.Runs.Count} regímenes sin punto calculado ({string.Join(" · ", groups)}). Causa: {cause} " +
            "El detalle completo está en Resultados (columna Diagnóstico).";
        DomainFieldButton.Visibility = cause.Contains("oxidación", StringComparison.OrdinalIgnoreCase) ||
            cause.Contains("mezcla", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
        DomainNotice.Visibility = Visibility.Visible;
    }

    internal override string EngineSummaryText()
    {
        TwoStrokeConfiguration config;
        try { config = CurrentConfiguration(); }
        catch (ArgumentException) { return GeometrySummary.Text ?? ""; }
        string intake = config.RotaryIntake is not null ? "disco rotativo" : config.PistonIntake is not null ? "admisión por pistón" :
            config.Reed.DynamicLeaf is not null ? "láminas dinámicas" : "láminas";
        string extra = "";
        if (config.AdvancedExhaust is { } aux) extra += $" · {aux.Auxiliary.Count} escape(s) auxiliar(es)";
        if (config.BoostPorts is { } boosts) extra += $" · {boosts.Count} boost port(s)";
        if (config.Powervalve is not null) extra += " · powervalve";
        if (config.Turbocharging is { } turbo)
            extra += $" · turbo {turbo.Compressor.Kind} · medio por ciclo";
        else if (config.Supercharging is { } chain)
            extra += $" · sobrealimentado {chain.Compressor.Kind} ×{chain.Compressor.DriveRatio:G4}" +
                (chain.Intercooler is null ? "" : " + intercooler");
        else if (config.Intake.PressurePa > 120000)
            extra += " · admisión prescrita (sin trabajo de compresor)";
        return $"{config.Geometry.DisplacementM3 * 1e6:F1} cm³ · atrapada {config.TrappedCompressionRatio:F2} · primaria {config.PrimaryCompressionRatio:F2} · " +
            $"{intake} · {TwoStrokeDesktopOptions.Profile(config)}{extra}";
    }

    internal override IReadOnlyList<VerificationRow> DescribeVerification()
    {
        ValidateInputs();
        var rows = new List<VerificationRow>();
        Action<string> goField = prefix =>
        {
            var field = inputs.Keys.FirstOrDefault(f => f.Label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (field is null) return;
            if (field.Group == "Resolución numérica" && !UxPreferences.Current.AdvancedMode)
            { UxPreferences.Current.SetAdvancedMode(true); ApplyDisplayMode(true); }
            ParametersGroup.SelectedItem = field.Group;
            ParametersContent.UpdateLayout();
            ParameterReference.Focus(inputs[field]);
        };
        int invalid = inputs.Count(pair => FieldValidation.GetIsInvalid(pair.Value));
        rows.Add(invalid > 0
            ? new("Bloqueante", $"{invalid} campo(s) con formato inválido", "Corregí el número marcado en rojo (coma o punto decimal, sin separadores de miles).", () => goField(inputs.Keys.First(f => FieldValidation.GetIsInvalid(inputs[f])).Label[..12]))
            : new("Correcta", "Formato numérico de los campos", "Todos los campos se leen como número."));
        TwoStrokeConfiguration? config = null;
        try { config = CurrentConfiguration(); }
        catch (ArgumentException error)
        {
            rows.Add(new("Bloqueante", "Configuración no admisible", error.Message,
                invalidField is { } key ? () => goField(key.Label) : null));
        }
        if (config is not null)
        {
            rows.Add(new("Correcta", "Geometría y compresiones",
                $"{config.Geometry.DisplacementM3 * 1e6:F1} cm³ · geométrica {config.Geometry.CompressionRatio:F2} · atrapada {config.TrappedCompressionRatio:F2} · primaria {config.PrimaryCompressionRatio:F2}.",
                () => goField("Diámetro cilindro")));
            rows.Add(new("Correcta", "Admisión activa",
                config.RotaryIntake is not null ? "Disco rotativo." : config.PistonIntake is not null ? "Admisión por pistón." :
                    config.Reed.DynamicLeaf is not null ? "Láminas dinámicas (modal)." : "Láminas cuasiestáticas.",
                () => goField("Garganta de láminas")));
            rows.Add(new("Correcta", "Barrido",
                TwoStrokeDesktopOptions.Profile(config) + (config.IndependentTransfers is null ? " · transfer agregado." : $" · {config.IndependentTransfers.Paths.Count} rama(s) 1D por cara."),
                () => goField("Techo de transfers")));
            string escape = $"Escape principal: techo a {config.Exhaust.RoofM * 1000:F1} mm, altura {config.Exhaust.HeightM * 1000:F1} mm, ancho {config.Exhaust.WidthM * 1000:F1} mm · colector Ø{config.Expansion.InletDiameterM * 1000:F0} mm.";
            if (config.AdvancedExhaust is { } aux) escape += $" {aux.Auxiliary.Count} auxiliar(es) con colector común.";
            if (config.BoostPorts is { } boosts) escape += $" {boosts.Count} boost port(s).";
            if (config.Powervalve is not null) escape += " Powervalve activa.";
            rows.Add(new("Correcta", "Escape", escape, () => goField("Techo de escape")));
            if (config.Turbocharging is { } turbo)
                rows.Add(new("Correcta", "Turbo 2T medio por ciclo",
                    $"Eje {turbo.Shaft.Id} · {turbo.Compressor.Kind} · la contrapresión se resuelve con el caudal y la entalpía de escape.",
                    () => goField("Tipo de compresor")));
            else if (config.Supercharging is { } chain)
            {
                rows.Add(new("Correcta", $"Sobrealimentación {chain.Compressor.Kind}",
                    $"Transmisión ×{chain.Compressor.DriveRatio:G4} · ηmec {chain.Compressor.MechanicalEfficiency:G3}" +
                    (chain.Intercooler is null ? " · sin intercooler." : $" · intercooler ε={chain.Intercooler.Effectiveness:G3} a {chain.Intercooler.CoolantTemperatureK:F0} K.") +
                    " Acoplamiento en media sobre la admisión (cárter/plenum); el barrido no se modifica y la potencia absorbida se resta una vez.",
                    () => goField("Tipo de compresor")));
                if (chain.Compressor.Kind == GasLinkComponentKind.CompressorCentrifugal &&
                    chain.Compressor.Map?.Metadata.DataKind == CompressorMapDataKind.Synthetic)
                    rows.Add(new("Advertencia", "Mapa centrífugo sintético",
                        "El mapa cargado es sintético (no datos de fabricante): resultados de demostración numérica.", () => goField("Tipo de compresor")));
                var lastPoint = curve?.Runs.LastOrDefault(r => r.Point?.Supercharging is not null)?.Point;
                if (lastPoint?.Supercharging is { CouplingConverged: false } uncoupled)
                    rows.Add(new("Advertencia", "Acoplamiento medio no convergido",
                        $"{lastPoint.Rpm} RPM: el punto compresor↔motor no cerró en las iteraciones; se reporta el último iterado.", () => goField("Tipo de compresor")));
                if (lastPoint?.Supercharging?.DomainStatus is { } domainStatus &&
                    domainStatus != CompressorDomainStatus.Inside)
                    rows.Add(new("Advertencia", "Compresor fuera del mapa",
                        $"Último régimen: estado {domainStatus} según el mapa; no se extrapola.", () => goField("Tipo de compresor")));
            }
            else if (config.Intake.PressurePa > 120000)
            {
                rows.Add(new("Advertencia", "Admisión prescrita sobrealimentada",
                    $"Admisión a {config.Intake.PressurePa / 1000:F1} kPa sin cadena de compresor: la potencia neta NO incluye el coste de generar esa presión. Declarâ un compresor en Sobrealimentación para potencia neta realista.",
                    () => goField("Presión admisión")));
            }
            rows.Add(new("Requiere simulación", "Dominio de la combustión (AFR / oxidación parcial)",
                "Si la mezcla atrapada resulta demasiado rica, el modelo puede quedar fuera de dominio: solo se determina con el estado calculado al simular. La relación aire/combustible de entrada es " +
                $"{config.Combustion.AirFuelRatio:G6} kg/kg.", () => goField("Relación aire/combustible")));
            var experimental = new List<string>();
            if (config.EntrainmentCombustion is not null) experimental.Add("entrainment (simulación bloqueada)");
            if (config.TurbulentCombustion is not null) experimental.Add("combustión turbulenta experimental");
            if (config.Combustion.Correlation is not null) experimental.Add("correlación empírica Galindo 2011");
            if (config.CustomBlairProfile is not null) experimental.Add("perfil de barrido personalizado");
            if (config.Reed.DynamicLeaf is not null) experimental.Add("lámina dinámica modal");
            rows.Add(experimental.Count == 0
                ? new("Correcta", "Modelos experimentales activos", "Ninguno: se usa el camino predeterminado (Wiebe prescrita).")
                : new("Advertencia", "Modelos experimentales activos", string.Join(" · ", experimental) + ". Sus resultados deben interpretarse como tales.", () => goField("Exponente Wiebe")));
            rows.Add(new("Correcta", "Resolución numérica",
                $"{config.IntakeDuct.Cells} celdas de admisión · {config.Expansion.Cells} de escape · paso máximo {config.Numerics.MaximumStepDeg:G6}° · CFL {config.Numerics.Courant:G6}.",
                () => goField("Celdas admisión")));
        }
        if (curve is not null)
        {
            int ok = curve.Runs.Count(r => r.Point is not null);
            var outside = curve.Runs.Count(r => r.Status == TwoStrokeRunStatus.OutsideDomain);
            rows.Add(outside > 0
                ? new("Advertencia", $"Última simulación: {ok}/{curve.Runs.Count} puntos periódicos",
                    $"{outside} punto(s) fuera de dominio. Ver el aviso en Curvas y el detalle en Resultados.", () => SelectTab(Analysis, "Resultados"))
                : new("Correcta", $"Última simulación: {ok}/{curve.Runs.Count} puntos periódicos", "Sin puntos fuera de dominio en la última curva."));
        }
        return rows;
    }

    internal override async Task<bool> OpenProjectFileAsync(string path)
    {
        if (!CanDiscard()) return false;
        await LoadProjectAsync(path);
        projectPath = null;
        dirty = true;
        UpdateProjectTitle();
        return true;
    }

    internal static bool CurrentRevision(TwoStrokeSweep? result) => TwoStrokeFiles.IsScientificallyCurrent(result);

    internal static object Describe(TwoStrokeRun run)
    {
        var p = run.Point;
        return new
        {
            RPM = run.Rpm, Estado = StateLabel(run.Status), Indicada_neta_W = p?.IndicatedPowerW, Cigüeñal_W = p?.ShaftPowerW,
            Par_Nm = p?.ShaftTorqueNm, IMEP_bar = p?.ImepPa / 1e5, BMEP_bar = p?.BmepPa / 1e5,
            BSFC_g_kWh = p?.BsfcGPerKwh, Entrega = p?.DeliveryRatio, TE_histórica_con_retorno = p?.TrappingEfficiency,
            TE_transfer_bruta = p?.ChargeIndicators?.TeGrossTransfer,
            Denom_bruto_mg = p?.ChargeIndicators?.TeGrossTransferDenominatorKg * 1e6,
            TE_suministro_neto = p?.ChargeIndicators?.TeNetSupply,
            Denom_neto_mg = p?.ChargeIndicators?.TeNetSupplyDenominatorKg * 1e6,
            TE_transfer_más_retorno = p?.ChargeIndicators?.TeIncludingExhaustReturn,
            Denom_con_retorno_mg = p?.ChargeIndicators?.TeIncludingExhaustReturnDenominatorKg * 1e6,
            TE_admisión_neta = p?.ChargeIndicators?.TeMetered,
            Denom_admisión_mg = p?.ChargeIndicators?.TeMeteredDenominatorKg * 1e6,
            CE_Blair = p?.ChargeIndicators?.CeBlair,
            Barrido = p?.ScavengingEfficiency, Carga = p?.ChargingEfficiency, Fresca_mg = p?.FreshTrappedKg * 1e6,
            Residual_mg = p?.ResidualMassKg * 1e6, Cortocircuito_bruto_mg = p?.FreshExhaustOutKg * 1e6,
            Retorno_escape_mg = p?.FreshExhaustReturnKg * 1e6, Pmáx_bar = p?.PeakPressurePa / 1e5,
            Tmáx_K = p?.PeakTemperatureK, Ciclos = p?.Cycles, Error_periódico = p?.PeriodicError,
            Balance_J = p?.Balance.EnergyJ, Cortocircuito_neto_mg = p?.NetFreshExhaustKg * 1e6,
            Atrapada_por_entrega = p?.TrappingPerTransferDelivery, Ciclos_completados = run.Convergence?.Cycles,
            Residuo_final = run.Convergence?.Residual, Componente_dominante = run.Convergence?.Dominant,
            Turbo_RPM = p?.Turbocharging?.ShaftSpeedRpm,
            Admisión_bar = p?.Turbocharging?.IntakePressurePa / 1e5, Admisión_K = p?.Turbocharging?.IntakeTemperatureK,
            Colector_escape_bar = p?.Turbocharging?.CollectorPressurePa / 1e5, Colector_escape_K = p?.Turbocharging?.CollectorTemperatureK,
            Escape_kg_s = p?.Turbocharging?.ExhaustMassFlowKgPerS, Turbina_W = p?.Turbocharging?.TurbinePowerW,
            Compresor_turbo_W = p?.Turbocharging?.CompressorPowerW, Pérdida_cojinete_W = p?.Turbocharging?.BearingLossW,
            Residuo_eje_W = p?.Turbocharging?.ShaftResidualW, Residuo_energía_turbo_W = p?.Turbocharging?.EnergyResidualW,
            Wastegate_fracción = p?.Turbocharging?.WastegateOpening, Wastegate_kg_s = p?.Turbocharging?.WastegateMassFlowKgPerS,
            Dominio_Cd = p is null ? null : TwoStrokeDesktopOptions.Domain(p), Diagnóstico = run.Failure
        };
    }

    private static string StateLabel(TwoStrokeRunStatus status) => status switch
    {
        TwoStrokeRunStatus.Periodic => "Periódico",
        TwoStrokeRunStatus.NonConverged => "No convergió",
        TwoStrokeRunStatus.OutsideDomain => "Fuera de dominio",
        TwoStrokeRunStatus.WorkBudgetExceeded => "Presupuesto agotado (EVO si se completó un ciclo)",
        _ => "Fallo numérico"
    };

    internal static string F(double? value) => value?.ToString("G6", CultureInfo.CurrentCulture) ?? "—";

    private static void FillRpm(ComboBox box, IEnumerable<int> values)
    {
        var all = values.ToArray();
        if (box.ItemsSource is int[] before && before.SequenceEqual(all)) return;
        var previous = box.SelectedItem;
        box.ItemsSource = all;
        box.SelectedItem = previous;
        if (box.SelectedIndex < 0 && all.Length > 0) box.SelectedIndex = 0;
    }

    internal static IEnumerable<TwoStrokePoint> Points(TwoStrokeSweep? sweep) =>
        sweep?.Runs.Select(r => r.Point).OfType<TwoStrokePoint>() ?? [];

    internal static void RenderCurves(ScientificPlot power, ScientificPlot torque, TwoStrokeSweep? a, TwoStrokeSweep? b)
    {
        IReadOnlyList<PlotLine> Lines(Func<TwoStrokePoint, double> shaft, Func<TwoStrokePoint, double> indicated)
        {
            var lines = new List<PlotLine>();
            void Add(TwoStrokeSweep? sweep, string name, Brush brush, Brush indicatedBrush)
            {
                if (sweep is null) return;
                var points = Points(sweep).ToArray();
                bool markers = !sweep.Complete;
                lines.Add(new(name + " cigüeñal", points.Select(p => new Point(p.Rpm, shaft(p))).ToArray(), brush, MarkersOnly: markers));
                lines.Add(new(name + " indicada", points.Select(p => new Point(p.Rpm, indicated(p))).ToArray(), indicatedBrush, true, markers));
            }
            Add(a, "A", Brushes.SteelBlue, Brushes.LightSteelBlue);
            Add(b, a is null ? "Actual" : "B", Brushes.DarkOrange, Brushes.SeaGreen);
            return lines;
        }
        power.SetLines(Lines(p => p.ShaftPowerW / 1000, p => p.IndicatedPowerW / 1000));
        torque.SetLines(Lines(p => p.ShaftTorqueNm, p => p.IndicatedTorqueNm));
    }

    private TwoStrokePoint? TracePoint() => TraceRpm.SelectedItem is int rpm
        ? Points(curve).FirstOrDefault(p => p.Rpm == rpm) : null;
    private double PvPressure(double pascals) => LogPv?.IsChecked == true ? Math.Log10(pascals / 1e5) : pascals / 1e5;

    private void LogPv_Changed(object sender, RoutedEventArgs e) => RenderTrace();

    private void Trace_Changed(object sender, SelectionChangedEventArgs e) => RenderTrace();
    private void RenderTrace()
    {
        var p = TracePoint();
        try
        {
            var config = curve?.Configuration ?? CurrentConfiguration();
            var a = p is not null && TwoStrokeFiles.CanCompare(baseline, curve)
                ? Points(baseline).FirstOrDefault(point => point.Rpm == p.Rpm) : null;
            var cycle = CyclePresentation.Build(config, p, curve is not null && !CurrentRevision(curve));
            CycleMotion.Show(cycle, 360,
                a is null ? null : CyclePresentation.Build(baseline!.Configuration, a, false));
            DuctPressure.Show(p?.DuctPressure, 360, "Simulá este proyecto para registrar el campo de presión del último ciclo. Las trazas históricas guardan señales de puerto.",
                p?.DuctPressure is not null ? () => PressureFieldFiles.Create(config, p, curve?.Provenance) : null, cycle.Events);
        }
        catch (ArgumentException)
        {
            CycleMotion.Show(null, 360);
            DuctPressure.Show(null, 360, "Corregí los parámetros para calcular el campo de presión.");
        }
        if (p is null)
        {
            foreach (var plot in new[] { PressurePlot, PortsPlot, TemperaturePlot, FlowPlot, PvPlot }) plot.SetLines([]);
            TraceInfo.Text = "Simulá la configuración actual para inspeccionar el ciclo periódico.";
            return;
        }
        PlotLine Trace(string name, Brush brush, Func<TwoStrokeSample, double> y) =>
            new(name, p.Trace.Select(s => new Point(CyclePresentation.Wrap(s.AngleDeg, 360), y(s)))
                .OrderBy(s => s.X).DistinctBy(s => s.X).ToArray(), brush);
        PressurePlot.SetLines([Trace("Cilindro", Blue, s => s.CylinderPressurePa / 1e5),
            Trace("Cárter", Orange, s => s.CrankcasePressurePa / 1e5)]);
        PortsPlot.SetLines([Trace("Admisión en láminas", Blue, s => s.IntakeValvePressurePa / 1e5),
            Trace("Escape en lumbrera", Green, s => s.ExhaustPortPressurePa / 1e5)]);
        TemperaturePlot.SetLines([Trace("Cilindro", Blue, s => s.CylinderTemperatureK), Trace("Cárter", Orange, s => s.CrankcaseTemperatureK)]);
        FlowPlot.SetLines([Trace("Láminas", Blue, s => s.ReedKgPerS * 1000), Trace("Transfer hacia cilindro", Orange, s => s.TransferKgPerS * 1000),
            Trace("Escape saliente", Green, s => s.ExhaustOutKgPerS * 1000)]);
        PvPlot.Caption = LogPv.IsChecked == true ? "log₁₀(p/bar)" : "Presión absoluta [bar]";
        PvPlot.SetLines([new("Cilindro", p.Trace.Select(s => new Point(s.CylinderVolumeM3 * 1e6, PvPressure(s.CylinderPressurePa))).ToArray(), Blue)]);
        var r = p.ResidualCompositionKg;
        TraceInfo.Text = $"Residuales al cierre [mg] · i-C₈H₁₈ {F(r.FuelKg * 1e6)} · O₂ {F(r.OxygenKg * 1e6)} · N₂ {F(r.NitrogenKg * 1e6)} · CO₂ {F(r.CarbonDioxideKg * 1e6)} · H₂O {F(r.WaterKg * 1e6)} · CO {F(r.CarbonMonoxideKg * 1e6)} · H₂ {F(r.HydrogenKg * 1e6)}";
    }

    internal static string StudyLabel(StudyVerdict verdict) => verdict switch
    {
        StudyVerdict.Superior => "Superior dentro de la resolución observada",
        StudyVerdict.Inferior => "Inferior dentro de la resolución observada",
        StudyVerdict.Indistinguishable => "Numéricamente indistinguible",
        StudyVerdict.DiscretizationSensitive => "Sensible a discretización",
        StudyVerdict.Infeasible => "No cumple la restricción del objetivo",
        _ => "Contraste incompleto"
    };
}
