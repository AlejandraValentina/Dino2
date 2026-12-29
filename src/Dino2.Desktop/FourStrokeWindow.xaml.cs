using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Data;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;
using MahApps.Metro.IconPacks;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class FourStrokeWindow : EngineDocument
{
    private readonly Dictionary<string, TextBox> fields = [];
    private readonly Dictionary<string, Control> visibleFields = [];
    private readonly GeometryReference geometryReference;
    private readonly Dictionary<string, (TabItem Tab, TechnicalReference View)> technicalReferences = [];
    private FourStrokeConfiguration? original;
    private FourStrokeConfiguration editorTemplate = NewEngineConfiguration();
    private EvidenceEditor evidenceEditor = null!;
    private bool populating, dirty, busy, rendering;
    private string? projectPath;
    private (FourStrokeConfiguration? Configuration, FourStrokeResult? Result, DuctResolution? Resolution)? removedReference;
    private string? meshFailure;
    private string? inputIssue;
    private TextBox? inputIssueField;
    private CancellationTokenSource? cancellation;
    private readonly Func<bool>? confirmDiscard;

    private static FourStrokeConfiguration NewEngineConfiguration()
    {
        var configuration = ThermochemicalOptions.EquilibriumExample;
        return configuration with
        {
            Ducts = GasPath.RecoveryExample with { Courant = .20 },
            Solver = configuration.Solver with { MaximumStepDeg = .15 }
        };
    }
    private FourStrokeResult? currentResult;
    internal DuctResolution? Resolution { get; private set; }
    internal FourStrokeResult? CurrentResult
    {
        get => currentResult;
        private set { currentResult = value; Resolution = null; }
    }
    internal FourStrokeResult? OriginalResult { get; private set; }

    internal void OpenFourStrokeDesign()
    {
        try
        {
            var dialog = new FourStrokeDesignWindow(ReadConfiguration(false), ApplyStudyVariant) { Owner = this };
            dialog.ShowDialog();
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            Status.Text = "No se pudo abrir Diseño 4T: " + error.Message;
        }
    }

    private void ImportIntakeLift_Click(object sender, RoutedEventArgs e) => ImportLiftProfile(true);
    private void ImportExhaustLift_Click(object sender, RoutedEventArgs e) => ImportLiftProfile(false);

    private void ImportIntakeMap_Click(object sender, RoutedEventArgs e) => ImportDischargeMap(true);
    private void ImportExhaustMap_Click(object sender, RoutedEventArgs e) => ImportDischargeMap(false);
    private void ViewMaps_Click(object sender, RoutedEventArgs e)
    {
        RefreshMaps();
        AnalysisTabs.SelectedItem = MapTab;
    }
    private void MapViewer_Loaded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == MapViewer) RefreshMaps();
    }

    private void RefreshMaps()
    {
        var config = editorTemplate;
        var maps = new List<(string Component, DischargeMap Map)>();
        if (config.IntakeValve.DischargeMap is { } intake) maps.Add(("4T · admisión", intake));
        if (config.IntakeValve.ReverseDischargeMap is { } intakeReverse) maps.Add(("4T · admisión inverso", intakeReverse));
        if (config.ExhaustValve.DischargeMap is { } exhaust) maps.Add(("4T · escape", exhaust));
        if (config.ExhaustValve.ReverseDischargeMap is { } exhaustReverse) maps.Add(("4T · escape inverso", exhaustReverse));
        MapViewer.ShowMaps(maps);
    }
    private void ImportDischargeMap(bool intake)
    {
        var dialog = new OpenFileDialog { Filter = "Mapa Cd CSV (*.csv)|*.csv", Title = intake ? "Mapa Cd de admisión" : "Mapa Cd de escape" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try
        {
            ApplyDischargeMap(intake, DischargeMapFile.Load(dialog.FileName));
        }
        catch (Exception ex) when (Expected(ex) || ex is IOException || ex is InvalidDataException) { Status.Text = "No se importó el mapa Cd: " + ex.Message; }
    }
    internal void ApplyDischargeMap(bool intake, ImportedDischargeMap imported)
    {
        var config = ReadConfiguration(false);
        var valve = intake ? config.IntakeValve : config.ExhaustValve;
        var map = imported.Map;
        bool nozzle = string.Equals(map.Metadata.ReferenceArea, "curtain_area", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(map.Metadata.PressureConvention, DischargeMap.NozzlePressureConvention, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(map.Metadata.CompatibleModel, "four-stroke-0d-isentropic-nozzle", StringComparison.OrdinalIgnoreCase);
        if (!nozzle && !map.SupportsPortContract("curtain_area"))
            throw new InvalidDataException("El mapa requiere curtain_area y un contrato compatible con el puerto 4T.");
        var updated = map.Metadata.Direction.Equals("reverse", StringComparison.OrdinalIgnoreCase)
            ? valve with { ReverseDischargeMap = map } : valve with { DischargeMap = map };
        editorTemplate = intake ? config with { IntakeValve = updated } : config with { ExhaustValve = updated };
        editorTemplate.Validate(false);
        Populate(editorTemplate);
        dirty = true;
        Status.Text = $"Mapa Cd importado: {imported.Source}, {map.Metadata.Direction}, {map.Points.Count} puntos, SHA-256 {imported.Sha256[..12]}…";
    }
    private void ClearMaps_Click(object sender, RoutedEventArgs e)
    {
        ClearDischargeMaps();
    }
    internal void ClearDischargeMaps()
    {
        var config = ReadConfiguration(false);
        editorTemplate = config with { IntakeValve = config.IntakeValve with { DischargeMap = null, ReverseDischargeMap = null },
            ExhaustValve = config.ExhaustValve with { DischargeMap = null, ReverseDischargeMap = null } };
        Populate(editorTemplate); dirty = true; Status.Text = "Se usa Cd constante en admisión y escape.";
    }

    private void ImportLiftProfile(bool intake)
    {
        var dialog = new OpenFileDialog { Filter = "Perfil de alzada CSV (*.csv)|*.csv", Title = intake ? "Alzada de admisión" : "Alzada de escape" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try
        {
            var config = ReadConfiguration(false);
            var valve = intake ? config.IntakeValve : config.ExhaustValve;
            var profile = ValveLiftProfileFile.Load(dialog.FileName, valve.MaximumLiftM);
            var updated = valve with { LiftProfile = profile.Points, LiftProfileSource = profile.Source,
                LiftProfileSha256 = profile.Sha256 };
            editorTemplate = intake ? config with { IntakeValve = updated } : config with { ExhaustValve = updated };
            editorTemplate.Validate(false);
            Populate(editorTemplate);
            dirty = true;
            MarkModified();
            Status.Text = $"Perfil {(intake ? "de admisión" : "de escape")} importado: {profile.Source}, SHA-256 {profile.Sha256[..12]}… · grados de cigüeñal y alzada mm. Interpolación lineal; medición y alineación requieren procedencia del usuario.";
        }
        catch (Exception ex) when (Expected(ex) || ex is IOException || ex is InvalidDataException)
        {
            Status.Text = "No se importó el perfil: " + ex.Message;
        }
    }

    public FourStrokeWindow() : this(null) { }
    internal FourStrokeWindow(Func<bool>? confirmDiscard)
    {
        this.confirmDiscard = confirmDiscard;
        InitializeComponent();
        workshopPanel = new FourStrokeWorkspacePanel(this);
        WorkshopHost.Content = workshopPanel;
        workshopPanel.Display(null);
        PowerChart.SelectReferenceOnClick = TorqueChart.SelectReferenceOnClick = workshopPanel.Overlay.SelectReferenceOnClick = true;
        PowerChart.ReferenceRequested += SelectWorkRpm;
        TorqueChart.ReferenceRequested += SelectWorkRpm;
        DesktopLayout.Fit(this);
        Commands.SizeChanged += (_, _) => RefreshValveTools();
        DesktopLayout.Shortcut(this, Key.F5, ModifierKeys.None, CalculateButton);
        DesktopLayout.Shortcut(this, Key.O, ModifierKeys.Control, OpenButton);
        DesktopLayout.Shortcut(this, Key.S, ModifierKeys.Control, SaveButton);
        DesktopLayout.Shortcut(this, Key.S, ModifierKeys.Control | ModifierKeys.Shift, SaveAsButton);
        DesktopLayout.Shortcut(this, Key.E, ModifierKeys.Control, ExportButton);
        DesktopLayout.Shortcut(this, Key.Escape, ModifierKeys.None, CancelButton);
        Studies.Configure(() => ReadConfiguration(), () => original, ApplyStudyVariant);
        PowerChart.Caption = "Potencia [kW]"; TorqueChart.Caption = "Par [N·m]";
        PressureChart.Caption = "Presión absoluta [bar]"; PressureChart.XLabel = "Ángulo [°]";
        TemperatureChart.Caption = "Temperatura [K]"; TemperatureChart.XLabel = "Ángulo [°]";
        PortChart.Caption = "Presión junto a la válvula [bar]"; PortChart.XLabel = "Ángulo [°]";
        FlowChart.Caption = "Caudal hacia el cilindro [g/s]"; FlowChart.XLabel = "Ángulo [°]";
        PvChart.Caption = "Presión absoluta [bar]"; PvChart.XLabel = "Volumen [cm³]";
        CycleMotion.BindRpm(TraceRpm);
        DuctPressure.BindRpm(TraceRpm);
        DuctPressure.AngleRequested += CycleMotion.Seek;
        var angularPlots = new[] { PressureChart, TemperatureChart, PortChart, FlowChart };
        foreach (var plot in angularPlots) plot.ReferenceRequested += CycleMotion.Seek;
        CycleMotion.InspectionChanged += (angle, sample) =>
        {
            foreach (var plot in angularPlots) plot.SetReference(angle);
            if (workshop is not null && !renderWorkshop) workshop = workshop with
            { Display = workshop.Display with { SelectedAngle = angle, SelectedRpm = TraceRpm.SelectedItem as int? } };
            PvChart.SetReference(null, sample is null ? null : new Point(sample.Volume * 1e6, PvPressure(sample.Pressure)));
            DuctPressure.Seek(angle);
        };
        RefreshReferenceButton();
        ResultPresentation.SetColumns(ResultGrid,
            ("Rpm", "RPM", null), ("Estado", "Periodicidad y dominio", null), ("Diagnóstico", "Detalle", null),
            ("Indicada_neta_kW", "Indicada neta [kW]", "G6"), ("Cigüeñal_kW", "Cigüeñal [kW]", "G6"),
            ("Compresor_kW", "Compresor [kW]", "G6"),
            ("Par_indicado_Nm", "Par indicado [N·m]", "G6"), ("Par_cigüeñal_Nm", "Par al cigüeñal [N·m]", "G6"),
            ("BMEP_bar", "BMEP [bar]", "G6"), ("Plausibilidad", "Plausibilidad", null),
            ("Eficiencia_volumétrica", "Llenado", "P2"), ("Eficiencia_indicada", "Rendimiento indicado", "P2"),
            ("Eficiencia_cigüeñal", "Rendimiento al cigüeñal", "P2"), ("Ciclos", "Ciclos", null),
            ("Combustión_extrapolada", "Extrapolación de combustión", null), ("Masa", "Balance de masa [kg]", "E2"),
            ("Energía", "Balance de energía [J]", "E2"));
        StyleResultRows(ResultGrid);
        ApplyResultLevel();
        ResultPresentation.SetColumns(ComparisonGrid,
            ("Rpm", "RPM", null), ("A_kW", "A [kW]", "G6"), ("B_kW", "B [kW]", "G6"), ("Delta_kW", "B − A [kW]", "G6"),
            ("Percent", "B − A [% de |A|]", null), ("Band", "Variación de malla [kW]", "G6"), ("Verdict", "Veredicto de malla", null),
            ("A_Nm", "A [N·m]", "G6"), ("B_Nm", "B [N·m]", "G6"), ("Delta_Nm", "B − A [N·m]", "G6"), ("Delta_VE", "Δ llenado", "P2"));
        geometryReference = new GeometryReference { Name = "GeometryReference" };
        RegisterName(geometryReference.Name, geometryReference);
        foreach (var group in EngineParameter.All.GroupBy(p => p.Group))
        {
            bool isGeometry = group.Key == "Geometría";
            var panel = new StackPanel { Margin = new Thickness(10) };
            foreach (var parameter in group)
            {
                var input = new TextBox { Name = "Field_" + parameter.Key };
                var (editor, target) = ParameterControl.Build(parameter.Label, input);
                visibleFields.Add(parameter.Key, target);
                var label = new Label { Content = new TextBlock { Text = ParameterControl.Label(parameter.Label), TextWrapping = TextWrapping.Wrap }, Target = target,
                    Padding = isGeometry ? new Thickness(0, 5, 0, 3) : new Thickness(0, 10, 0, 4) };
                RegisterName("Label_"+parameter.Key,label);
                RegisterName(input.Name, input);
                System.Windows.Automation.AutomationProperties.SetName(input, ParameterControl.Label(parameter.Label));
                fields.Add(parameter.Key, input); panel.Children.Add(label); panel.Children.Add(editor);
                panel.Children.Add(FieldValidation.ErrorLabel(input));
                FieldValidation.Attach(input, text => FieldValidation.Invariant(text, parameter.Integer));
                input.TextChanged += (_, _) =>
                {
                    if (populating) return;
                    if (isGeometry) RefreshGeometryReference();
                    evidenceEditor.InvalidateCalibration(parameter.Group);
                    dirty = true; CurrentResult = null;
                    MarkModified();
                    meshFailure = null;
                    ValidateInputs();
                    RenderResults();
                    Status.Text = "Configuración modificada. A se conserva; vuelva a simular para obtener la curva actual.";
                };
            }
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var tab = new TabItem { Header = group.Key, Content = scroll };
            if (isGeometry)
                scroll.Content = LayoutReference(panel, geometryReference, visualFirst: false);
            else if (FourStrokeReferenceFigures.Sections.TryGetValue(group.Key, out var section))
            {
                var reference = new TechnicalReference(section.Id, section.Header, key => visibleFields[key], FocusReferenceField);
                technicalReferences.Add(group.Key, (tab, reference));
                if (group.Key == FourStrokeReferenceFigures.ScaledCombustionGroup)
                {
                    tab.Header = "Ley escalada";
                    tab.ToolTip = "Combustión avanzada · duración escalada";
                    System.Windows.Automation.AutomationProperties.SetName(tab, "Combustión avanzada");
                }
                scroll.Content = LayoutReference(panel, reference, visualFirst: true);
            }
            else scroll.Content = panel;
            ParameterTabs.Items.Add(tab);
        }
        geometryReference.ConnectFields(fields["Bore"], fields["Stroke"], fields["Rod"], fields["Compression"]);
        evidenceEditor = new EvidenceEditor(() =>
        {
            if(populating)return;
            MarkModified(); CurrentResult=null; ValidateInputs(); RenderResults();Status.Text="Evidencia modificada; vuelva a simular. La procedencia declarada no certifica validación.";
        });
        ParameterTabs.Items.Add(evidenceEditor.Tab);
        var advancedModelTab = (TabItem)FindName("AdvancedModelTab");
        ParameterTabs.Items.Remove(advancedModelTab);
        ParameterTabs.Items.Add(advancedModelTab);
        ParameterTabs.SelectionChanged += (_, e) =>
        {
            if (e.OriginalSource == ParameterTabs) RefreshTechnicalReference();
        };
        Populate(NewEngineConfiguration());
        ConfigureRecovery("4t", () => dirty, SaveRecovery, RestoreRecovery, message => Status.Text = message);
        Closing += (_, e) => { e.Cancel = !CanCloseDocument(); if (!e.Cancel) ClearRecovery(); };
    }

    private bool compactValveToolsOpen;

    private void RefreshValveTools()
    {
        bool compact = Commands.ActualWidth is > 0 and < 1020;
        ToggleValveTools.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        var toolsVisibility = !compact || compactValveToolsOpen ? Visibility.Visible : Visibility.Collapsed;
        PhysicsBar.Visibility = ValveProfileInfo.Visibility = toolsVisibility;
    }

    private void ToggleValveTools_Click(object sender, RoutedEventArgs e)
    {
        compactValveToolsOpen = !compactValveToolsOpen;
        RefreshValveTools();
    }

    internal static Grid LayoutReference(StackPanel editors, FrameworkElement reference, bool visualFirst)
    {
        double referenceWidth = visualFirst ? 260 : 230;
        const double columnGap = 12;
        const double minimumEditorWidth = 200;
        var referenceColumn = new ColumnDefinition { Width = new GridLength(0) };
        var layout = new Grid { Margin = editors.Margin };
        editors.Margin = new Thickness(0);
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(referenceColumn);
        layout.Children.Add(editors);
        layout.Children.Add(reference);
        reference.MaxWidth = referenceWidth;
        reference.VerticalAlignment = VerticalAlignment.Top;
        var stackedMargin = visualFirst ? new Thickness(0, 0, 0, 5) : new Thickness(0, 10, 0, 0);
        Grid.SetRow(editors, visualFirst ? 1 : 0);
        Grid.SetRow(reference, visualFirst ? 0 : 1);
        reference.Margin = stackedMargin;
        layout.SizeChanged += (_, e) =>
        {
            bool sideBySide = e.NewSize.Width >= minimumEditorWidth + columnGap + referenceWidth;
            int column = sideBySide ? 1 : 0;
            if (Grid.GetColumn(reference) == column) return;
            referenceColumn.Width = new GridLength(sideBySide ? referenceWidth + columnGap : 0);
            Grid.SetColumn(reference, column);
            Grid.SetRow(reference, sideBySide || visualFirst ? 0 : 1);
            Grid.SetRow(editors, sideBySide || !visualFirst ? 0 : 1);
            reference.Margin = sideBySide ? new Thickness(columnGap, 0, 0, 0) : stackedMargin;
        };
        return layout;
    }

    private void FocusReferenceField(string key)
    {
        var parameter = EngineParameter.All.Single(p => p.Key == key);
        if (technicalReferences.TryGetValue(parameter.Group, out var target) && ParameterTabs.SelectedItem != target.Tab)
        {
            ParameterTabs.SelectedItem = target.Tab;
            target.Tab.UpdateLayout();
        }
        ParameterReference.Focus(visibleFields[key]);
    }

    private void RefreshTechnicalReference()
    {
        if (populating || ParameterTabs.SelectedItem is not TabItem tab) return;
        var selected = technicalReferences.FirstOrDefault(entry => entry.Value.Tab == tab);
        if (selected.Key is not { } group) return;
        var dependencies = FourStrokeReferenceFigures.Sections[group].Dependencies;
        var config = editorTemplate;
        string? error = null;
        bool inactive = (group == "Conductos" && config.Ducts is null) ||
            (group == FourStrokeReferenceFigures.ScaledCombustionGroup &&
                config.Thermochemistry?.BurnLaw != BurnLaw.ConditionScaledWiebe);
        if (!inactive)
        {
            try
            {
                foreach (var parameter in EngineParameter.All)
                    if (parameter.Group == group || dependencies.Contains(parameter.Key))
                        config = ApplyField(config, parameter);
                config.Validate(false);
            }
            catch (ArgumentException ex) { error = ex.Message; }
        }
        var point = TraceRpm.SelectedItem is int rpm ? CurrentResult?.Points.FirstOrDefault(p => p.Rpm == rpm) : null;
        FourStrokeReferenceFigures.Draw(group, selected.Value.View, error is null ? config : null, editorTemplate,
            error is null ? point : null, error);
    }

    private void RefreshGeometryReference()
    {
        if (!FieldValidation.TryParseInvariant(fields["Bore"].Text, out double bore) ||
            !FieldValidation.TryParseInvariant(fields["Stroke"].Text, out double stroke) ||
            !FieldValidation.TryParseInvariant(fields["Rod"].Text, out double rod) ||
            !FieldValidation.TryParseInvariant(fields["Compression"].Text, out double compression))
        {
            geometryReference.ShowDerived(null, "Complete los cuatro parámetros de geometría con valores numéricos.");
            return;
        }

        double NativeMetres(string key, double value) => ParameterUnits.For(EngineParameter.All.First(p => p.Key == key),
            workshop?.Display).FromDisplay(value) / 1000;
        var geometry = new CylinderGeometry(NativeMetres("Bore", bore), NativeMetres("Stroke", stroke), NativeMetres("Rod", rod), compression);
        try
        {
            FourStrokeConfiguration.ValidateGeometry(geometry);
            geometryReference.ShowDerived(geometry, null);
        }
        catch (ArgumentException ex)
        {
            geometryReference.ShowDerived(null, ex.Message);
        }
    }

    internal override WorkspaceTopology DescribeTopology() => WorkspaceTopology.Four(ReadConfiguration());

    internal override IEnumerable<WorkspaceProperty> WorkspaceProperties() =>
        EngineParameter.All.Select(p => new WorkspaceProperty(p.Group, ParameterControl.Label(p.Label), () =>
        {
            SelectTab(ParameterTabs,p.Group);
            ParameterReference.Focus(visibleFields[p.Key]);
        }));

    internal override bool CanCloseDocument()
    {
        if (Studies.IsBusy) { Studies.Cancel(); Status.Text = "Cancelando el estudio."; return false; }
        if (busy) { cancellation?.Cancel(); Status.Text = "Cancelando; cierre cuando termine el cálculo."; return false; }
        return ConfirmDiscard() && Studies.ConfirmDiscard(DialogOwner, confirmDiscard);
    }

    private static int ModelIndex(FourStrokeConfiguration configuration) => configuration.Ducts is { } ducts
        ? (ducts.Scheme == DuctScheme.Muscl ? 7 : 5) + (configuration.Thermochemistry?.BurnLaw == BurnLaw.PrescribedWiebe ? 0 : 1)
        : configuration.Thermochemistry switch
    {
        null => 0,
        { UsesEquilibrium: true, BurnLaw: BurnLaw.PrescribedWiebe } => 4,
        { UsesEquilibrium: true } => 3,
        { BurnLaw: BurnLaw.PrescribedWiebe } => 1,
        _ => 2
    };

    private void Populate(FourStrokeConfiguration configuration)
    {
        populating = true;
        editorTemplate = configuration;
        ShowModel(ModelIndex(configuration));
        foreach (var parameter in EngineParameter.All)
        {
            var units = ParameterUnits.For(parameter, workshop?.Display);
            ((TextBlock)((Label)FindName("Label_" + parameter.Key)).Content).Text = units.Label;
            System.Windows.Automation.AutomationProperties.SetName(fields[parameter.Key], units.Label);
            fields[parameter.Key].Text = units.ToDisplay(parameter.Get(configuration) * parameter.Scale).ToString("R", CultureInfo.CurrentCulture);
        }
        foreach(var parameter in EngineParameter.All.Where(p=>p.Group=="Comb. v2")) fields[parameter.Key].IsEnabled=configuration.Thermochemistry?.BurnLaw==BurnLaw.ConditionScaledWiebe;
        foreach (var parameter in EngineParameter.All.Where(p => p.Group == "Conductos"))
            fields[parameter.Key].IsEnabled = configuration.Ducts is not null;
        fields["LocalTolerance"].IsEnabled = configuration.Ducts is null;
        fields["LocalTolerance"].ToolTip = configuration.Ducts is null
            ? "Tolerancia local del integrador 0D."
            : "Deshabilitada con conductos 1D: el paso lo fija el esquema de conductos (CFL y paso máximo en Conductos).";
        fields["DurationDeg"].IsEnabled = configuration.Thermochemistry?.BurnLaw != BurnLaw.ConditionScaledWiebe;
        void Label(string key,string text)=>((TextBlock)((Label)FindName("Label_"+key)).Content).Text=text;
        Label("Duration",configuration.Thermochemistry?.BurnLaw==BurnLaw.ConditionScaledWiebe?"Duración de referencia [ms]":"Duración prescrita [ms]");
        Label("BurnEfficiency",configuration.Thermochemistry is null?"Fracción de energía liberada [0–1]":"Conversión de combustible [0–1]");
        fields["Lhv"].IsReadOnly=configuration.Thermochemistry is not null;
        fields["Lhv"].ToolTip=configuration.Thermochemistry is null?"PCI prescrito del modelo de referencia":"PCI del iso-octano gaseoso derivado de entalpías NASA; no se añade de nuevo al balance total.";
        evidenceEditor.Populate(configuration.Thermochemistry);
        ModelNotice.Text = configuration.Ducts is not null
            ? "Conductos cuasi-1D. Verificá contorno y pared en Conductos. El borde adaptado histórico queda como referencia. Validación experimental pendiente."
            : configuration.Thermochemistry is null
            ? "Referencia v1: pseudoaire con cp(T), Wiebe prescrita, depósitos sin ondas y pérdidas empíricas. Sin validación experimental de motor."
            : configuration.Thermochemistry.UsesEquilibrium
                ? "Iso-octano vaporizado. Equilibrio reducido CO/H₂ durante combustión y expansión cerrada; composición congelada desde apertura de escape. Wiebe y pérdidas requieren identificación. Sin validación experimental de motor."
                : "Iso-octano vaporizado y productos congelados: conserva especies y energía química, omite disociación y ondas. Wiebe prescrita o escalada; no predice propagación de llama. Evidencia/calibración declaradas por el usuario; sin validación independiente del motor.";
        string Profile(PoppetValve valve) => valve.LiftProfile is null
            ? "alzada histórica seno-cuadrado"
            : $"perfil CSV {valve.LiftProfileSource} · {valve.LiftProfile.Count} puntos · SHA-256 {valve.LiftProfileSha256}";
        ValveProfileInfo.Text = $"Admisión: {Profile(configuration.IntakeValve)}. Escape: {Profile(configuration.ExhaustValve)}. " +
            "Cd sigue siendo constante; los perfiles importados no implican calibración experimental.";
        populating = false;
        RefreshGeometryReference();
        CurrentResult = null;
        meshFailure = null;
        ValidateInputs();
        RenderResults();
    }

    private void ValidateInputs()
    {
        if (busy || populating) return;
        foreach (var (key, box) in fields)
        {
            var formatError = box.IsEnabled ? FieldValidation.Invariant(box.Text, EngineParameter.All.First(p => p.Key == key).Integer) : null;
            FieldValidation.Apply(box, formatError);
        }
        inputIssue = null;
        inputIssueField = null;
        try { ReadConfiguration(); }
        catch (ArgumentException error)
        {
            inputIssue = error.Message;
            // UX-02: el mensaje de campo usa la etiqueta mostrada; emparejar con esa misma etiqueta.
            var match = EngineParameter.All.FirstOrDefault(p => error.Message.Contains(ParameterUnits.For(p, workshop?.Display).Label, StringComparison.CurrentCultureIgnoreCase))
                ?? EngineParameter.All.FirstOrDefault(p => p.Label.Split('[')[0].Trim().Length >= 8 &&
                    error.Message.Contains(p.Label.Split('[')[0].Trim(), StringComparison.CurrentCultureIgnoreCase));
            if (match is null && error.Message.Contains("RPM", StringComparison.OrdinalIgnoreCase))
                match = EngineParameter.All.First(p => p.Key == "RpmEnd");
            if (match is not null)
            {
                inputIssueField = fields[match.Key];
                FieldValidation.Apply(inputIssueField, FieldValidation.GetMessage(inputIssueField) ?? inputIssue);
            }
        }
        InputProblem.Content = inputIssue is null ? null :
            "No se puede simular: " + inputIssue + (inputIssueField is null ? "" : "  (pulsá para ir al campo)");
        InputProblem.Visibility = inputIssue is null ? Visibility.Collapsed : Visibility.Visible;
        CalculateButton.IsEnabled = inputIssue is null;
    }

    private void ResultLevel_Changed(object sender, RoutedEventArgs e) => ApplyResultLevel();

    private void ApplyResultLevel()
    {
        if (ResultGrid?.Columns is null) return;
        bool main = MainResultsView?.IsChecked == true;
        foreach (DataGridColumn column in ResultGrid.Columns)
        {
            string header = column.Header?.ToString() ?? "";
            bool isMain = header == "RPM" || header == "Periodicidad y dominio" || header == "Detalle" ||
                header.Contains("Indicada neta") || header.Contains("Cigüeñal") ||
                header.Contains("Par al cigüeñal") || header.Contains("BMEP");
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

    private void InputProblem_Click(object sender, RoutedEventArgs e)
    {
        if (inputIssueField is null) return;
        foreach (TabItem tab in ParameterTabs.Items)
            if (FieldValidation.Invalid(tab).Contains(inputIssueField)) { ParameterTabs.SelectedItem = tab; break; }
        ParameterReference.Focus(inputIssueField);
    }

    // UX-02: la verificación debe nombrar el campo con la etiqueta que el usuario ve ahora
    // (unidades conmutadas), no con la etiqueta nativa SI.
    private string FieldLabel(TextBox box) =>
        EngineParameter.All.FirstOrDefault(p => "Field_" + p.Key == box.Name) is { } parameter
            ? ParameterUnits.For(parameter, workshop?.Display).Label : box.Name;

    private FourStrokeConfiguration ReadConfiguration(bool validate = true)
    {
        var config = editorTemplate;
        foreach (var parameter in EngineParameter.All)
            config = ApplyField(config, parameter);
        if(config.Thermochemistry is not null) config=config with{Thermochemistry=evidenceEditor.Read(config.Thermochemistry)};
        if(validate) config.Validate(false);
        return config;
    }

    private FourStrokeConfiguration ApplyField(FourStrokeConfiguration config, EngineParameter parameter)
    {
        // Applicability follows the model snapshot even while the editor is locked during simulation.
        if ((parameter.Group == "Conductos" && config.Ducts is null) ||
            (parameter.Group == FourStrokeReferenceFigures.ScaledCombustionGroup &&
                config.Thermochemistry?.BurnLaw != BurnLaw.ConditionScaledWiebe) ||
            (parameter.Key == "LocalTolerance" && config.Ducts is not null) ||
            (parameter.Key == "DurationDeg" && config.Thermochemistry?.BurnLaw == BurnLaw.ConditionScaledWiebe) ||
            (parameter.Key == "Lhv" && config.Thermochemistry is not null)) return config;
        var units = ParameterUnits.For(parameter, workshop?.Display);
        if (!FieldValidation.TryParseInvariant(fields[parameter.Key].Text, out double value))
            throw new ArgumentException("Número inválido en " + units.Label);
        if (parameter.Integer && (value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue))
            throw new ArgumentException("Se requiere un entero en " + units.Label);
        return value == units.ToDisplay(parameter.Get(config) * parameter.Scale) ? config :
            parameter.Set(config, units.FromDisplay(value) / parameter.Scale);
    }

    internal async Task SimulateAsync()
    {
        if (busy) return;
        try
        {
            var config = ReadConfiguration(); // Immutable input captured before leaving the UI thread.
            if (workshop is not null) GetWorkshop();
            cancellation = new CancellationTokenSource();
            busy = true; Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = false; CancelButton.IsEnabled = true;
            CurrentResult = null; RenderResults();
            var token = cancellation.Token;
            var progress = new Progress<string>(message => { if (busy && !token.IsCancellationRequested) Status.Text = message; });
            if (original is not null && OriginalResult is null)
                OriginalResult = await Task.Run(() => EngineSimulation.Run(original, token, progress), token);
            CurrentResult = await Task.Run(() => EngineSimulation.Run(config, token, progress, observeDuctPressure: true), token);
            MarkModified();
            RenderResults();
            Status.Text = $"{CurrentResult.Points.Count}/{config.Speeds.Values().Count()} RPM · {CurrentResult.ElapsedMilliseconds:F0} ms · {SelectedComboText(ModelFamily)}. Ver diagnósticos.";
            if (config.Ducts is { } path)
                Status.Text += $" CFL {path.Courant:G3} · paso máximo {config.Solver.MaximumStepDeg:G3}° · tolerancia periódica {config.Solver.PeriodicTolerance:G3}.";
            if (config.Ducts?.BoundaryNotice() is { } notice) Status.Text += " " + notice;
        }
        catch (OperationCanceledException) { Status.Text = "Simulación cancelada. A se conserva; no se publican resultados parciales."; }
        catch (Exception ex) when (Expected(ex)) { Status.Text = "No se completó la simulación: " + ex.Message; }
        finally
        {
            busy = false; Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = true; CancelButton.IsEnabled = false;
            cancellation?.Dispose(); cancellation = null;
            RenderResults();
            ExportButton.IsEnabled = CurrentResult is not null;
            RefreshReferenceButton();
        }
    }
    private async void Simulate_Click(object sender, RoutedEventArgs e) => await SimulateAsync();
    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellation?.Cancel();

    /// <summary>
    /// Índice de modelo físico 0–8 (v1; v2 prescrita/escalada; v3 escalada/prescrita; v4 1D y MUSCL, prescrita/escalada).
    /// Se elige con dos selectores: modelo y ley de combustión. Asignarlo equivale a elegirlo en la interfaz.
    /// </summary>
    internal int PhysicsModelIndex
    {
        get => ModelFamily.SelectedIndex switch
        {
            0 => 0,
            1 => BurnLawChoice.SelectedIndex == 0 ? 1 : 2,
            2 => BurnLawChoice.SelectedIndex == 0 ? 4 : 3,
            3 => BurnLawChoice.SelectedIndex == 0 ? 5 : 6,
            4 => BurnLawChoice.SelectedIndex == 0 ? 7 : 8,
            _ => -1
        };
        set
        {
            bool wasPopulating = populating;
            populating = true;
            ShowModel(value);
            populating = wasPopulating;
            if (!populating) ApplyModel(value);
        }
    }

    private void ShowModel(int index)
    {
        (ModelFamily.SelectedIndex, BurnLawChoice.SelectedIndex) = index switch
        {
            0 => (0, 0), 1 => (1, 0), 2 => (1, 1), 3 => (2, 1), 4 => (2, 0), 5 => (3, 0), 6 => (3, 1), 7 => (4, 0), _ => (4, 1)
        };
        BurnLawChoice.IsEnabled = index != 0;
    }

    private void ModelSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (populating || evidenceEditor is null || ModelFamily.SelectedIndex < 0 || BurnLawChoice.SelectedIndex < 0) return;
        BurnLawChoice.IsEnabled = ModelFamily.SelectedIndex != 0;
        ApplyModel(PhysicsModelIndex);
    }

    private void ApplyModel(int model)
    {
        if (evidenceEditor is null || model < 0) return;
        try
        {
            var config=ReadConfiguration(false);
            bool ducts = model >= 5;
            var path = config.Ducts ?? GasPath.RecoveryExample;
            if (model >= 7 && config.Ducts is null)
            {
                path = path with { Courant = .20 };
                if (config.Solver.MaximumStepDeg == SolverSettings.Default.MaximumStepDeg)
                    config = config with { Solver = config.Solver with { MaximumStepDeg = .15 } };
            }
            config = config with { Ducts = ducts ? path with
            {
                Scheme = model >= 7 ? DuctScheme.Muscl : DuctScheme.FirstOrder
            } : null };
            if(model==0) config=config with{Thermochemistry=null};
            else
            {
                bool wasLegacy=config.Thermochemistry is null;
                var settings=config.Thermochemistry??ThermochemicalOptions.Default;
                settings=settings with{BurnLaw=model is 1 or 4 or 5 or 7 ? BurnLaw.PrescribedWiebe : BurnLaw.ConditionScaledWiebe,
                    Products=model >= 3 ? ProductChemistry.ClosedCycleEquilibrium : ProductChemistry.Frozen,
                    CombustionEvidence=settings.CombustionEvidence with{Status=EvidenceStatus.Estimated},
                    HeatTransferEvidence=settings.HeatTransferEvidence with{Status=EvidenceStatus.Estimated},
                    FrictionEvidence=settings.FrictionEvidence with{Status=EvidenceStatus.Estimated}};
                config=config with{Thermochemistry=settings,Combustion=config.Combustion with{
                    DurationDeg=settings.BurnLaw == BurnLaw.ConditionScaledWiebe ? null : config.Combustion.DurationDeg,
                    LowerHeatingValueJPerKg=SpeciesThermodynamics.LowerHeatingValue,
                    AirFuelRatio=wasLegacy?SpeciesThermodynamics.StoichiometricAfr:config.Combustion.AirFuelRatio}};
            }
            Populate(config);dirty=true;MarkModified();
            Status.Text="Modelo cambiado. Al activar iso-octano desde v1 se fijan AFR estequiométrico y PCI NASA. Revise entradas y evidencia; A se conserva.";
        }
        catch(Exception ex) when(Expected(ex))
        {
            bool wasPopulating=populating;populating=true;ShowModel(ModelIndex(editorTemplate));populating=wasPopulating;
            Status.Text="No se cambió el modelo: "+ex.Message;
        }
    }

    internal void KeepOriginal()
    {
        if (CurrentResult is null) throw new InvalidOperationException("Simule antes de conservar el original.");
        Resolution = null;
        original = CurrentResult.Configuration;
        OriginalResult = CurrentResult;
        dirty = true;
        MarkModified();
        RenderResults();
        Status.Text = "Original A conservado. Edite una característica para simular B; A permanecerá intacto.";
    }
    internal bool HasReferenceAForDisplay => original is not null || OriginalResult is not null;

    private void RefreshReferenceButton()
    {
        bool hasA = HasReferenceAForDisplay;
        ReferenceIcon.Kind = hasA ? PackIconMaterialKind.Pin : PackIconMaterialKind.PinOutline;
        ReferenceButton.ToolTip = hasA ? "La referencia A ya está fijada" : "Fijar el resultado actual como A";
        ReferenceButton.Foreground = (Brush)FindResource(hasA ? "Dino2.Brushes.Accent" : "Dino2.Brushes.Text");
        ReferenceButton.Background = (Brush)FindResource(hasA ? "Dino2.Brushes.AccentSoft" : "Dino2.Brushes.Panel");
        ReferenceButton.BorderBrush = (Brush)FindResource(hasA ? "Dino2.Brushes.Accent" : "Dino2.Brushes.Border");
        ReferenceButton.IsEnabled = workshop is null && !hasA && CurrentResult is not null && !busy;
        RemoveReferenceButton.IsEnabled = workshop is null && hasA && !busy;
        UndoReferenceButton.IsEnabled = !hasA && removedReference.HasValue && !busy;
    }

    private void Reference_Click(object sender, RoutedEventArgs e)
    {
        if (!HasReferenceAForDisplay && CurrentResult is not null) KeepOriginal();
    }

    private void RemoveOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (!HasReferenceAForDisplay || !(confirmDiscard?.Invoke() ?? (MessageBox.Show(DialogOwner, "¿Quitar la referencia A del proyecto?",
            "Referencia A", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes))) return;
        removedReference = (original, OriginalResult, Resolution);
        Resolution = null;
        original = null; OriginalResult = null;
        MarkModified();
        RenderResults();
        Status.Text = "Referencia A quitada. Podés restaurarla desde la barra del proyecto.";
    }

    private void UndoReference_Click(object sender, RoutedEventArgs e)
    {
        if (HasReferenceAForDisplay || removedReference is not { } previous) return;
        (original, OriginalResult, Resolution) = previous;
        removedReference = null;
        MarkModified();
        RenderResults();
    }

    private List<PlotLine> SweepLines(bool power)
    {
        var lines = new List<PlotLine>();
        void Explicit(FourStrokeResult? r, string name, Brush color, Brush indicatedColor)
        {
            if (r is null) return;
            var points = r.Points.ToDictionary(p => p.Rpm);
            Point[] Plot(Func<FourStrokePoint, double> ordinate) => r.Configuration.Speeds.Values().Select(rpm =>
                new Point(rpm, points.TryGetValue(rpm, out var p) ? ordinate(p) : double.NaN)).ToArray();
            lines.Add(new(name + " indicada", Plot(p => power ? p.IndicatedPowerW / 1000 : DisplayTorque(p.IndicatedTorqueNm)), indicatedColor, true));
            lines.Add(new(name + " cigüeñal", Plot(p => power ? p.BrakePowerW / 1000 : DisplayTorque(p.BrakeTorqueNm)), color));
        }
        Explicit(OriginalResult, "A", Brushes.SteelBlue, Brushes.LightSteelBlue);
        Explicit(CurrentResult, original is null ? "Actual" : "B", Brushes.DarkOrange, Brushes.SeaGreen);
        return lines;
    }

    private void RenderResults()
    {
        Dispatcher.VerifyAccess();
        if (rendering) return;
        rendering = true;
        try
        {
            RenderResultViews();
            PresentationProblem.Visibility = Visibility.Collapsed;
        }
        catch (InvalidOperationException error)
        {
            PresentationProblem.Text = "No se pudo actualizar la vista del 4T. Los resultados y el proyecto siguen disponibles. " +
                "Cambiá de vista o volvé a abrir el resultado. Detalle: " + error.Message;
            PresentationProblem.Visibility = Visibility.Visible;
            System.Diagnostics.Trace.TraceError(error.ToString());
        }
        finally { rendering = false; }
    }

    private void RenderResultViews()
    {
        PowerChart.SetLines(SweepLines(true));
        TorqueChart.Caption = "Par al cigüeñal [" + (workshop?.Display.Torque ?? "N·m") + "]";
        TorqueChart.SetLines(SweepLines(false));
        RefreshReferenceButton();
        ExportButton.IsEnabled = CurrentResult is not null && !busy;
        var r = CurrentResult;
        Summary.Text = r is null ? (OriginalResult is null ? "Sin simulación para la configuración actual." : "Original A conservado. La configuración actual requiere simulación.") :
            FormattableString.Invariant($"{r.Configuration.Geometry.DisplacementM3 * 1e6:F2} cm³ · {r.Points.Count} RPM · {r.ElapsedMilliseconds:F0} ms") +
            (r.Points.Count == 0 ? "." : $" · Tmáx {r.Points.Max(p => p.PeakTemperatureK):F0} K.");
        if(r?.Configuration.Thermochemistry is not null)
            Summary.Text+=$" Extrapolación de combustión: {r.Points.Count(p=>p.Chemistry!.FlameCorrelationExtrapolated)}/{r.Points.Count} RPM. Ver diagnósticos.";
        if(r is not null && r.Failures.Count > 0)
            Summary.Text+=$" {r.Failures.Count} régimen(es) sin punto ({string.Join(", ", r.Failures.GroupBy(f => f.Kind).Select(g => $"{g.Key}: {g.Count()}"))}). Detalle en Resultados.";
        ResultGrid.ItemsSource = r?.Configuration.Speeds.Values().Select(rpm =>
        {
            var p = r.Points.SingleOrDefault(x => x.Rpm == rpm);
            var failure = r.Failures.SingleOrDefault(x => x.Rpm == rpm);
            string status = failure?.Kind switch
            {
                FourStrokeFailureKind.OutsideDomain => "Fuera de dominio",
                FourStrokeFailureKind.NonConverged => "Sin periodicidad",
                FourStrokeFailureKind.NumericalFailure => "Fallo numérico",
                _ => "Periódico"
            };
            return new { Rpm = rpm, Estado = status, Plausibilidad = p is null ? "—" :
                p.BrakePowerW < 0 ? "Potencia negativa · revisar carga y fricción" : "Sin señal de potencia negativa",
                Indicada_neta_kW = p?.IndicatedPowerW / 1000,
                Cigüeñal_kW = p?.BrakePowerW / 1000, Compresor_kW = p?.Supercharging?.ShaftPowerW / 1000,
                Par_indicado_Nm = p?.IndicatedTorqueNm,
                Par_cigüeñal_Nm = p?.BrakeTorqueNm, BMEP_bar = p?.BmepPa / 1e5, Eficiencia_volumétrica = p?.VolumetricEfficiency,
                Eficiencia_indicada = p?.IndicatedEfficiency, Eficiencia_cigüeñal = p?.BrakeEfficiency, Ciclos = p?.Cycles,
                Combustión_extrapolada = p?.Chemistry is { } chem ? chem.FlameCorrelationExtrapolated ? "Sí" : "No" : "—",
                Masa = p?.MassResidualKg, Energía = p?.EnergyResidualJ, Diagnóstico = failure?.Message };
        }).ToArray();
        var comparison = OriginalResult is not null && r is not null ? EngineComparison.Compare(OriginalResult, r) : null;
        ComparisonGrid.ItemsSource = comparison?.Select(p => new { p.Rpm, A_kW = p.OriginalBrakePowerW / 1000, B_kW = p.VariantBrakePowerW / 1000,
            Delta_kW = p.PowerDifferenceW / 1000,
            Percent = ResultPresentation.Percent(p.OriginalBrakePowerW, p.PowerDifferenceW),
            Band = Resolution?.Rpm == p.Rpm ? Resolution.BrakePowerW.ObservedEnvelope / 1000 : (double?)null,
            Verdict = Resolution?.Rpm == p.Rpm ? Resolution.BrakePowerW.AboveObservedVariation ?
                "Supera la variación observada" : Math.Abs(Resolution.BrakePowerW.Fine) <= Resolution.BrakePowerW.ObservedEnvelope
                    ? "Indistinguible dentro de la variación" : "Contraste inconcluso" : "Mejora sin comprobar",
            A_Nm = p.OriginalBrakeTorqueNm, B_Nm = p.VariantBrakeTorqueNm, Delta_Nm = p.TorqueDifferenceNm, Delta_VE = p.FillingDifference }).ToArray();
        ComparisonNotice.Text = comparison is null ? "Conserve A, modifique un parámetro y vuelva a simular. El original no cambia al editar." :
            $"B − A: {comparison.Count} RPM comunes exactas; sin interpolación. Se comparan estimaciones al cigüeñal. " +
            (comparison is not null && OriginalResult!.Model!=r!.Model?"A/B usan modelos diferentes: no atribuya la diferencia a una modificación mecánica.":"Positivo = aumenta, negativo = disminuye en el modelo; no demuestra una ganancia experimental.");
        static bool Historical(GasPath? path) => path?.UsesLegacyExterior() == true;
        if (comparison is not null && (Historical(OriginalResult?.Configuration.Ducts) || Historical(r?.Configuration.Ducts)))
            ComparisonNotice.Text += " Referencia histórica con borde adaptado. Comparación de sintonía restringida.";
        bool ducts = OriginalResult?.Configuration.Ducts is not null && r?.Configuration.Ducts is not null;
        ResolutionPanel.Visibility = ducts ? Visibility.Visible : Visibility.Collapsed;
        if (ducts)
        {
            int? selected = ResolutionRpm.SelectedItem as int?;
            int[] common = comparison!.Select(p => p.Rpm).ToArray();
            ResolutionRpm.ItemsSource = common;
            ResolutionRpm.SelectedItem = selected is { } rpm && common.Contains(rpm) ? rpm :
                common.Contains(4000) ? 4000 : common.FirstOrDefault();
            bool eligible = DuctResolution.CanEvaluate(OriginalResult!, r!) && common.Length > 0;
            var a = OriginalResult!.Configuration.Ducts!;
            var b = r!.Configuration.Ducts!;
            bool unequal = DifferentSpacing(a.Intake, b.Intake) || DifferentSpacing(a.Exhaust, b.Exhaust);
            if (unequal) ComparisonNotice.Text += " A y B tienen pasos espaciales distintos. Revisá la resolución antes de interpretar diferencias pequeñas.";
            ResolveMeshButton.IsEnabled = eligible && !busy;
            ResolutionText.Text = meshFailure ?? (Resolution is { } check ? FormatResolution(check) : eligible
                ? "Resolución A/B sin comprobar. El contraste usa mallas base, ×2 y ×4 en el régimen elegido."
                : "Resolución A/B sin comprobar. " + ResolutionIneligibleReason(OriginalResult!, r!));
        }
        int? inspected = TraceRpm.SelectedItem as int?;
        int[] traceSpeeds = r?.Points.Select(p => p.Rpm).ToArray() ?? [];
        if (TraceRpm.ItemsSource is not int[] previousSpeeds || !previousSpeeds.SequenceEqual(traceSpeeds))
        {
            TraceRpm.ItemsSource = traceSpeeds;
            if (traceSpeeds.Length > 0)
                TraceRpm.SelectedItem = inspected is int rpm && traceSpeeds.Contains(rpm) ? rpm :
                    traceSpeeds.Contains(3000) ? 3000 : traceSpeeds[0];
        }
        if (r?.Points.Count > 0) RenderTrace();
        else
        {
            PressureChart.SetLines([]); PvChart.SetLines([]); TemperatureChart.SetLines([]); CycleDiagnostics.Text = "";
            RenderMotion();
        }
        if (r?.Points.Count is not > 0)
        {
            PortChart.SetLines([]); FlowChart.SetLines([]);
            PortCaption.Text = "Simulá para consultar caudales. La presión interna de los conductos requiere un modelo 1D.";
        }
        Diagnostics.Text = BuildDiagnostics(r);
        if (r is not null)
        {
            Diagnostics.Text = Dino2.Core.ResultProvenance.Describe(r.Provenance) + "\n" + Diagnostics.Text;
            if (r.Failures.Count > 0)
                Diagnostics.Text = string.Join("\n", r.Failures.Select(f => $"{f.Rpm} RPM · {f.Kind} · {f.Message}")) + "\n\n" + Diagnostics.Text;
        }
        RefreshTechnicalReference();
        RefreshWorkshop();
    }

    private static string BuildDiagnostics(FourStrokeResult? r)
    {
        if (r is null) return "Sin resultados actuales. La referencia A, si existe, se conserva por separado.";
        if(r.Configuration.Thermochemistry is not null) return ReactiveDiagnosticText.Build(r);
        var text = new StringBuilder();
        text.AppendLine("MODELO: " + FourStrokeResult.ModelId);
        text.AppendLine("0° = PMS de intercambio; combustión alrededor de 360°. Admisión 0–180°, compresión 180–360°, expansión 360–540°, escape 540–720°.");
        text.AppendLine("Pi: trabajo neto del gas en 720°. Pb: Pi menos fricción. Bombeo se integra en 0–180° y 540–720°; ya está incluido en Pi. BMEP usa trabajo al cigüeñal. VE usa aire fresco retenido al cierre de admisión y densidad del depósito de admisión.");
        text.AppendLine("No hay datos calibrados. Cd y combustión son entradas asumidas. Fricción del ejemplo: transferencia de coeficientes de literatura, no calibración de este cilindro. El modelo no incluye ondas, química, detonación, fugas ni accesorios separados.");
        text.AppendLine("Valores negativos de par/potencia se conservan: no se recortan a cero. El ejemplo es sintético; sus cifras no especifican una precisión predictiva.");
        foreach (var p in r.Points)
            text.AppendLine(FormattableString.Invariant($"\n{p.Rpm} RPM · {p.Cycles} ciclos · periodicidad {p.PeriodicError:E3} · {p.AcceptedSteps} pasos aceptados / {p.RejectedSteps} rechazados · {p.ElapsedMilliseconds:F1} ms\nResidual masa {p.MassResidualKg:E3} kg; energía {p.EnergyResidualJ:E3} J\nTrabajo bruto {p.GrossWorkJ:F4} J; bombeo {p.PumpingWorkJ:F4} J; neto {p.NetWorkJ:F4} J; fricción {p.FrictionWorkJ:F4} J\nQ liberado {p.HeatReleasedJ:F4} J; pared {p.WallHeatJ:F4} J; entalpía neta {p.FlowEnthalpyJ:F4} J; T pico {p.PeakTemperatureK:F1} K."));
        return text.ToString();
    }

    private void TraceRpm_Changed(object sender, SelectionChangedEventArgs e)
    {
        RenderTrace();
        RefreshTechnicalReference();
    }

    private double DisplayTorque(double nm) => workshop is { } project ? EngineeringReport.Torque(nm, project.Display) : nm;

    private double DisplayPressure(double pascal) => pascal / UnitFactors.PaTo(workshop?.Display.Pressure);

    private double PvPressure(double pascal) => PvLog?.IsChecked == true ? Math.Log10(DisplayPressure(pascal)) : DisplayPressure(pascal);

    private void PvLog_Changed(object sender, RoutedEventArgs e)
    {
        if (CurrentResult is not null) RenderTrace();
    }

    private void RenderTrace()
    {
        if (CurrentResult is null || TraceRpm.SelectedItem is not int rpm ||
            CurrentResult.Points.FirstOrDefault(point => point.Rpm == rpm) is not { } p) return;
        var originalPoint = OriginalResult?.Model == CurrentResult.Model ? OriginalResult?.Points.FirstOrDefault(q => q.Rpm == rpm) : null;
        PlotLine[] CompareTrace(Func<CycleSample, Point> point, Brush brush)
        {
            var line = new PlotLine("Actual", p.Trace.Select(point).ToArray(), brush);
            return originalPoint is { } a ? [new("A", a.Trace.Select(point).ToArray(), brush, Dashed: true), line] : [line];
        }
        string pressure = workshop?.Display.Pressure ?? "bar";
        string temperature = workshop?.Display.Temperature ?? "K";
        PressureChart.Caption = $"Presión absoluta [{pressure}]";
        PvChart.Caption = (PvLog?.IsChecked == true ? "log₁₀ de presión" : "Presión absoluta") + $" [{pressure}]";
        TemperatureChart.Caption = $"Temperatura [{temperature}]";
        PressureChart.SetLines(CompareTrace(s => new Point(s.AngleDeg, DisplayPressure(s.PressurePa)), Brushes.SteelBlue));
        PvChart.SetLines(CompareTrace(s => new Point(s.VolumeM3 * 1e6, PvPressure(s.PressurePa)), Brushes.DarkOrange));
        TemperatureChart.SetLines(CompareTrace(s => new Point(s.AngleDeg, temperature == "°C" ? s.TemperatureK - 273.15 : s.TemperatureK), Brushes.SteelBlue));
        var pressures = new List<PlotLine>();
        var flows = new List<PlotLine>();
        void Add(FourStrokePoint point, string label, bool original)
        {
            if (point.GasDynamics is not null)
            {
                pressures.Add(new(label + " admisión", point.Trace.Select(s => new Point(s.AngleDeg, s.IntakePortPressurePa / 1e5)).ToArray(), Brushes.SteelBlue, original));
                pressures.Add(new(label + " escape", point.Trace.Select(s => new Point(s.AngleDeg, s.ExhaustPortPressurePa / 1e5)).ToArray(), Brushes.DarkOrange, original));
            }
            flows.Add(new(label + " admisión", point.Trace.Select(s => new Point(s.AngleDeg, s.IntakeFlowKgPerS * 1000)).ToArray(), Brushes.SteelBlue, original));
            flows.Add(new(label + " escape", point.Trace.Select(s => new Point(s.AngleDeg, s.ExhaustFlowKgPerS * 1000)).ToArray(), Brushes.DarkOrange, original));
        }
        if (originalPoint is { } a) Add(a, "A", true);
        Add(p, "Actual", false);
        PortChart.SetLines(pressures);
        FlowChart.SetLines(flows);
        PortCaption.Text = $"{rpm} RPM · Admisión en azul, escape en naranja, A en trazo discontinuo. Caudal negativo hacia el conducto.";
        CycleDiagnostics.Text = FormattableString.Invariant($"{p.Cycles} ciclos · residual masa {p.MassResidualKg:E2} kg · residual energía {p.EnergyResidualJ:E2} J · periodicidad {p.PeriodicError:E2}. Último ciclo periódico.");
        if (p.Chemistry is not null)
        {
            var species = p.Trace[^1].Composition;
            CycleDiagnostics.Text += FormattableString.CurrentCulture(
                $" Cierre del ciclo [mg] · combustible {species.FuelKg * 1e6:G4} · O₂ {species.OxygenKg * 1e6:G4} · N₂ {species.NitrogenKg * 1e6:G4} · CO₂ {species.CarbonDioxideKg * 1e6:G4} · H₂O {species.WaterKg * 1e6:G4} · CO {species.CarbonMonoxideKg * 1e6:G4} · H₂ {species.HydrogenKg * 1e6:G4}.");
        }
        RenderMotion(p);
    }

    private void RenderMotion(FourStrokePoint? point = null)
    {
        try
        {
            var config = CurrentResult?.Configuration ?? ReadConfiguration(false);
            config.Validate(false);
            var a = point is not null && OriginalResult?.Model == CurrentResult?.Model
                ? OriginalResult?.Points.FirstOrDefault(p => p.Rpm == point.Rpm) : null;
            var cycle = CyclePresentation.Build(config, point);
            CycleMotion.Show(cycle, 720,
                a is null ? null : CyclePresentation.Build(OriginalResult!.Configuration, a));
            DuctPressure.Show(point?.DuctPressure, 720, config.Ducts is null
                ? "Los campos internos de presión se calculan con un modelo de conductos 1D."
                : "Simulá este proyecto para registrar el campo de presión del último ciclo.",
                point?.DuctPressure is not null ? () => PressureFieldFiles.Create(config, point, CurrentResult?.Provenance) : null, cycle.Events);
        }
        catch (ArgumentException)
        {
            CycleMotion.Show(null, 720);
            DuctPressure.Show(null, 720, "Corregí los parámetros para calcular el campo de presión.");
        }
    }

    private static string ResolutionIneligibleReason(FourStrokeResult a, FourStrokeResult b)
    {
        if (a.Configuration.Ducts is not { } left || b.Configuration.Ducts is not { } right)
            return "Falta conductos 1D en A o en B.";
        if (left.Scheme != right.Scheme) return $"El esquema de conductos difiere (A: {left.Scheme}; B: {right.Scheme}).";
        if (left.Courant != right.Courant) return $"El número de Courant difiere (A: {left.Courant:G6}; B: {right.Courant:G6}).";
        if (left.IntakeBoundary != right.IntakeBoundary || left.ExhaustBoundary != right.ExhaustBoundary)
            return "Los contornos de boca de admisión/escape difieren entre A y B.";
        if (left.Intake.Cells > 64 || left.Exhaust.Cells > 64 || right.Intake.Cells > 64 || right.Exhaust.Cells > 64)
            return "El contraste automático admite hasta 64 celdas por conducto en A y en B.";
        var mapped = a.Configuration with { Ducts = right, Speeds = b.Configuration.Speeds };
        if (mapped == b.Configuration) return "Revisá modelos y ajustes (ver Diagnósticos).";
        var names = new List<string>();
        foreach (var property in typeof(FourStrokeConfiguration).GetProperties())
        {
            if (property.Name is "Ducts" or "Speeds") continue;
            object? va = property.GetValue(mapped), vb = property.GetValue(b.Configuration);
            if (!Equals(va, vb)) names.Add(property.Name);
        }
        return names.Count == 0 ? "Revisá modelos y ajustes (ver Diagnósticos)." :
            $"Las configuraciones difieren en: {string.Join(", ", names)}. El contraste requiere la misma configuración salvo malla y régimen.";
    }

    private static bool DifferentSpacing(DuctGeometry a, DuctGeometry b)
    {
        double dxA = a.LengthM / a.Cells, dxB = b.LengthM / b.Cells;
        return Math.Max(dxA, dxB) > 1.15 * Math.Min(dxA, dxB);
    }

    private static string FormatResolution(DuctResolution check)
    {
        string Signal(string label, string unit, MeshSignal s) =>
            FormattableString.Invariant($"{label}: {s.Coarse:G5} / {s.Medium:G5} / {s.Fine:G5} {unit}, banda observada {s.ObservedEnvelope:G3} {unit}. ") +
            (s.AboveObservedVariation ? "Señal superior a la variación. " : "Diferencia indeterminada. ");
        return $"{check.Rpm} RPM · B−A con mallas base / ×2 / ×4. " +
            Signal("Potencia", "W", check.BrakePowerW) + Signal("Par", "N·m", check.BrakeTorqueNm) +
            Signal("VE", "–", check.Filling) + "Banda empírica de discretización.";
    }

    internal async Task CheckResolutionAsync(int rpm)
    {
        if (busy || OriginalResult is not { } a || CurrentResult is not { } b || !DuctResolution.CanEvaluate(a, b)) return;
        Resolution = null;
        cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        busy = true; Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = ResolveMeshButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ResolutionText.Text = $"Comprobando la resolución a {rpm} RPM.";
        try
        {
            var progress = new Progress<string>(message => { if (busy && !token.IsCancellationRequested) Status.Text = message; });
            meshFailure = null;
            Resolution = await Task.Run(() => DuctResolution.Evaluate(a, b, rpm, token, progress), token);
            if (workshop is not null) MarkModified();
            Status.Text = $"Contraste de malla completado a {rpm} RPM.";
        }
        catch (OperationCanceledException) { Status.Text = "Contraste de malla cancelado. Las curvas base siguen disponibles."; }
        catch (Exception ex) when (Expected(ex))
        {
            meshFailure = $"{rpm} RPM · sin banda de malla. {ex.Message} " +
                "Revisá ciclos máximos y paso angular o elegí otro régimen para reintentar.";
            Status.Text = meshFailure;
        }
        finally
        {
            busy = false; Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = true;
            CancelButton.IsEnabled = false; cancellation.Dispose(); cancellation = null; RenderResults();
        }
    }

    private async void ResolveMesh_Click(object sender, RoutedEventArgs e)
    {
        if (ResolutionRpm.SelectedItem is int rpm) await CheckResolutionAsync(rpm);
    }

    private void ScientificOptions_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = ReadConfiguration();
            ScientificOptionsWindow.Edit(DialogOwner, FourStrokeScientificOptions.From(configuration),
                options => options.Apply(configuration), candidate => candidate.Validate(false), ApplyStudyVariant,
                "Oxidación parcial y estaciones interiores de los conductos de admisión y escape.");
        }
        catch (ArgumentException error) { Status.Text = error.Message; }
    }

    private void ApplyStudyVariant(FourStrokeConfiguration configuration)
    {
        if (busy) throw new ArgumentException("Esperá a que termine el cálculo A/B antes de aplicar una variante.");
        Populate(configuration);
        dirty = true;
        AnalysisTabs.SelectedIndex = 0;
        MarkModified();
        Status.Text = "Variante aplicada. Simulá para regenerar el ciclo y compararla con el original A si existe.";
    }

    private void MarkModified()
    {
        dirty = true;
        UpdateProjectTitle();
    }

    private void UpdateProjectTitle() => Title = "Dino2 · Motor 4T · " +
        (projectPath is null ? "Sin nombre" : Path.GetFileName(projectPath)) + (dirty ? " *" : "");

    internal void SaveTo(string path)
    {
        if (Path.GetExtension(path).Equals(".dino2", StringComparison.OrdinalIgnoreCase))
            EngineeringProjectFiles.Save(path, GetWorkshop());
        else FourStrokeFiles.Save(path, new(ReadConfiguration(), original));
        dirty = false;
        projectPath = Path.GetFullPath(path);
        UpdateProjectTitle();
        ClearRecovery(explicitSave: true);
        Status.Text = "Proyecto guardado: " + path;
    }
    private static string SelectedComboText(ComboBox combo) =>
        (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? combo.SelectedItem?.ToString() ?? "";

    internal override void ApplyDisplayMode(bool advanced)
    {
        foreach (TabItem tab in ParameterTabs.Items.OfType<TabItem>())
        {
            string header = tab.Header?.ToString() ?? "";
            if (header is "Ley escalada" or "Evidencia" or "Avanzada")
                tab.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        }
        if (FindName("MapTab") is TabItem mapTab) mapTab.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        if (!advanced && ParameterTabs.SelectedItem is TabItem selected &&
            selected.Visibility == Visibility.Collapsed)
            ParameterTabs.SelectedIndex = 0;
    }

    internal override string EngineSummaryText()
    {
        try
        {
            var c = ReadConfiguration(false);
            string ducts = c.Ducts is null ? "sin conductos 1D" : "conductos 1D";
            string boost = c.Supercharging is { } chain
                ? $" · sobrealimentado {chain.Compressor.Kind} ×{chain.Compressor.DriveRatio:G4}" +
                  (chain.Intercooler is null ? "" : " + intercooler")
                : c.Intake.PressurePa > 120000 ? " · admisión prescrita (sin trabajo de compresor)" : "";
            return $"{c.Geometry.DisplacementM3 * 1e6:F1} cm³ · {SelectedComboText(ModelFamily)} · {SelectedComboText(BurnLawChoice)} · válvulas {c.IntakeValve.Count}×Ø{c.IntakeValve.DiameterM * 1000:F0} / {c.ExhaustValve.Count}×Ø{c.ExhaustValve.DiameterM * 1000:F0} · {ducts}{boost}";
        }
        catch (ArgumentException) { return ""; }
    }

    internal override IReadOnlyList<VerificationRow> DescribeVerification()
    {
        ValidateInputs();
        var rows = new List<VerificationRow>();
        void Go(string key)
        {
            if (!UxPreferences.Current.AdvancedMode && key is "Evidencia") { UxPreferences.Current.SetAdvancedMode(true); ApplyDisplayMode(true); }
            if (fields.TryGetValue(key, out var field))
            {
                foreach (var parameter in EngineParameter.All.Where(p => p.Key == key))
                {
                    foreach (TabItem tab in ParameterTabs.Items.OfType<TabItem>())
                        if (Equals(tab.Header?.ToString(),
                            parameter.Group == "Comb. v2" ? "Ley escalada" : parameter.Group))
                        { ParameterTabs.SelectedItem = tab; break; }
                }
                ParameterReference.Focus(field);
            }
        }
        var invalid = FieldValidation.Invalid(ParameterTabs).ToList();
        rows.Add(invalid.Count == 0
            ? new("Correcta", "Formato numérico de los campos", "Todos los campos se leen como número.")
            : new("Bloqueante", $"{invalid.Count} campo(s) con formato inválido",
                $"Revisá '{FieldLabel(invalid[0])}' (marcado en rojo): coma o punto decimal, sin separadores de miles.",
                () => ParameterReference.Focus(invalid[0])));
        FourStrokeConfiguration? config = null;
        try { config = ReadConfiguration(); }
        catch (ArgumentException error)
        {
            rows.Add(new("Bloqueante", "Configuración no admisible", error.Message,
                inputIssueField is not null ? (Action)(() => ParameterReference.Focus(inputIssueField)) : null));
        }
        if (config is not null)
        {
            var iv = config.IntakeValve; var ev = config.ExhaustValve;
            double areaIn = iv.Count * Math.Min(Math.PI * iv.DiameterM * iv.MaximumLiftM, Math.PI * iv.DiameterM * iv.DiameterM / 4) * 1e6;
            double areaEx = ev.Count * Math.Min(Math.PI * ev.DiameterM * ev.MaximumLiftM, Math.PI * ev.DiameterM * ev.DiameterM / 4) * 1e6;
            rows.Add(new("Correcta", "Geometría y compresión",
                $"{config.Geometry.DisplacementM3 * 1e6:F1} cm³ · relación de compresión {config.Geometry.CompressionRatio:F2} · biela/carrera {config.Geometry.RodLengthM / config.Geometry.StrokeM:F2}.",
                () => Go("Bore")));
            rows.Add(new("Correcta", "Áreas de válvula máximas",
                $"Admisión ≈ {areaIn:F0} mm² · Escape ≈ {areaEx:F0} mm² (n·min(π·D·h, π·D²/4), antes del Cd).",
                () => Go("IntakeDiameter")));
            rows.Add(new("Correcta", "Distribución angular",
                $"Admisión {config.IntakeValve.OpensDeg:G6}° a {config.IntakeValve.ClosesDeg:G6}° · Escape {config.ExhaustValve.OpensDeg:G6}° a {config.ExhaustValve.ClosesDeg:G6}° (convención de cada campo).",
                () => Go("Ivo")));
            rows.Add(config.Ducts is null
                ? new("Advertencia", "Sin conductos 1D", "El modelo actual no resuelve ondas en admisión/escape; elegí un modelo con conductos para incluirlas.", () => Go("IntakeCd"))
                : new("Correcta", "Conductos 1D", config.Ducts.BoundaryNotice() ?? "Contornos y pared según la pestaña Conductos.", () => Go("Courant")));
            rows.Add(config.Thermochemistry?.BurnLaw == BurnLaw.ConditionScaledWiebe
                ? new("Advertencia", "Ley de combustión escalada (estimada)", "Wiebe escalada con correlación extrapolada en los regímenes fuera de su rango; ver Diagnósticos tras simular.", () => Go("ReferenceT"))
                : new("Correcta", "Combustión", $"Modelo: {SelectedComboText(BurnLawChoice)}.", () => Go("Spark")));
            rows.Add(new("Requiere simulación", "Dominio y periodicidad por régimen",
                "La extrapolación química y la convergencia periódica solo se conocen con el estado calculado en cada RPM.", null));
            if (config.Supercharging is { } chain)
            {
                rows.Add(new("Correcta", $"Sobrealimentación {chain.Compressor.Kind}",
                    $"Transmisión ×{chain.Compressor.DriveRatio:G4} · ηmec {chain.Compressor.MechanicalEfficiency:G3}" +
                    (chain.Intercooler is null ? " · sin intercooler." : $" · intercooler ε={chain.Intercooler.Effectiveness:G3} a {chain.Intercooler.CoolantTemperatureK:F0} K.") +
                    " Acoplamiento en media calculado; la potencia absorbida se resta una vez del eje.", () => Go("SuperKind")));
                if (chain.Compressor.Kind == Dino2.Core.Supercharging.GasLinkComponentKind.CompressorCentrifugal &&
                    chain.Compressor.Map?.Metadata.DataKind == Dino2.Core.Supercharging.CompressorMapDataKind.Synthetic)
                    rows.Add(new("Advertencia", "Mapa centrífugo sintético",
                        "El mapa cargado es sintético (no datos de fabricante): los resultados son de demostración numérica.", () => Go("SuperKind")));
                var lastCoupled = CurrentResult?.Points.LastOrDefault(p => p.Supercharging is not null);
                if (lastCoupled?.Supercharging is { } lastSummary && !lastSummary.CouplingConverged)
                    rows.Add(new("Advertencia", "Acoplamiento medio no convergido",
                        $"{lastCoupled.Rpm} RPM: el punto compresor↔motor no cerró en las iteraciones (error >2 %); el punto se reporta con el mejor iterado.", null));
                if (lastCoupled?.Supercharging?.DomainStatus is { } status &&
                    status != Dino2.Core.Supercharging.CompressorDomainStatus.Inside)
                    rows.Add(new("Advertencia", "Compresor fuera del mapa",
                        $"Último régimen: estado {status} según el mapa; no se extrapola.", null));
            }
            else if (config.Intake.PressurePa > 120000)
            {
                rows.Add(new("Advertencia", "Admisión prescrita sobrealimentada",
                    $"Depósito de admisión a {config.Intake.PressurePa / 1000:F1} kPa sin cadena de compresor: la potencia neta NO incluye el trabajo de generar esa presión. Para potencia neta realista, declarâ un compresor en Sobrealimentación.", () => Go("IntakePressure")));
            }
        }
        if (CurrentResult is { } result)
        {
            var failures = result.Failures;
            rows.Add(failures.Count == 0
                ? new("Correcta", $"Última simulación: {result.Points.Count} punto(s) periódicos", "Sin fallos registrados.")
                : new("Advertencia", $"Última simulación con {failures.Count} fallo(s)",
                    string.Join(" · ", failures.Take(2).Select(f => $"{f.Rpm} RPM: {f.Message}")), null));
        }
        return rows;
    }

    internal override Task<bool> OpenProjectFileAsync(string path)
    {
        if (!ConfirmDiscard()) return Task.FromResult(false);
        LoadFrom(path);
        projectPath = null;
        dirty = true;
        UpdateProjectTitle();
        return Task.FromResult(true);
    }

    internal void LoadFrom(string path)
    {
        if (Path.GetExtension(path).Equals(".dino2", StringComparison.OrdinalIgnoreCase))
        {
            var integrated = EngineeringProjectFiles.Load(path);
            UseWorkshop(integrated, false);
            Status.Text = "Proyecto integrado recuperado con sus configuraciones y resultados compatibles.";
        }
        else
        {
            var project = FourStrokeFiles.Load(path);
            workshop = null;
            original = project.Original;
            OriginalResult = null;
            Populate(project.Current);
            workshopPanel?.Display(null);
            Status.Text = "Proyecto 4T recuperado. Pulse Simular para reconstruir las curvas A y actual.";
            if (project.Current.Ducts?.BoundaryNotice() is { } notice) Status.Text += " " + notice;
        }
        dirty = false;
        projectPath = Path.GetFullPath(path);
        removedReference = null;
        UpdateProjectTitle();
        ClearRecovery();
    }
    private sealed record RecoveryDraft(string? Path, FourStrokeConfiguration Template, FourStrokeConfiguration? Original,
        Dictionary<string, string> Fields, EngineeringProject? Project = null, StoredFourStrokeResult? Result = null,
        StoredFourStrokeResult? Reference = null);

    private void SaveRecovery(string path) => RecoveryStore.Write(path, new RecoveryDraft(projectPath,
        TryRecoveryConfiguration(), original, fields.ToDictionary(p => p.Key, p => p.Value.Text), workshop,
        CurrentResult is { } current ? StoredFourStrokeResult.From(current) : null,
        OriginalResult is { } baseline ? StoredFourStrokeResult.From(baseline) : null));

    private FourStrokeConfiguration TryRecoveryConfiguration()
    {
        try { return ReadConfiguration(); }
        catch (ArgumentException) { return editorTemplate; }
    }

    private void RestoreRecovery(string path)
    {
        var draft = RecoveryStore.Read<RecoveryDraft>(path);
        draft.Template.Validate(false); // The file may contain invalid numbers only as raw editor text.
        projectPath = draft.Path;
        if (draft.Project is { } integrated)
        {
            EngineeringProjectFiles.Validate(integrated);
            UseWorkshop(integrated, false);
        }
        else
        {
            workshop = null;
            original = draft.Original;
            OriginalResult = original is not null && draft.Reference?.Matches(original) == true ? draft.Reference.Result : null;
            Populate(draft.Template);
        }
        populating = true;
        foreach (var (key, value) in draft.Fields)
            if (fields.TryGetValue(key, out var input)) input.Text = value;
        populating = false;
        if (draft.Result?.Matches(draft.Template) == true) CurrentResult = draft.Result.Result;
        ValidateInputs();
        RenderResults();
        MarkModified();
    }

    private bool ConfirmDiscard() => !dirty || (confirmDiscard?.Invoke() ??
        DesktopLayout.ConfirmChanges(DialogOwner, Title, () => GuardSave(saveAs: false)));
    private static bool Expected(Exception e) => e is ArgumentException or ArithmeticException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException;
    private void Guard(Action action) { try { action(); } catch (Exception e) when (Expected(e)) { Status.Text = "No se completó la operación: " + e.Message; } }
    private void Example_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        workshop = null;
        workshopPanel?.Display(null);
        original = null; OriginalResult = null; removedReference = null;
        Populate(NewEngineConfiguration());
        projectPath = null;
        ClearRecovery();
        MarkModified();
        Status.Text = "Proyecto nuevo a partir de la plantilla 4T con conductos.";
    }
    private void Open_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (!ConfirmDiscard()) return;
        var dialog = new OpenFileDialog { Filter = "Proyectos Dino2 (*.dino2;*.json)|*.dino2;*.json|Proyecto integrado (*.dino2)|*.dino2|Proyecto histórico (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) == true) LoadFrom(dialog.FileName);
    });
    private void Save_Click(object sender, RoutedEventArgs e) => GuardSave(saveAs: false);
    private void SaveAs_Click(object sender, RoutedEventArgs e) => GuardSave(saveAs: true);

    private bool GuardSave(bool saveAs)
    {
        try
        {
            string? path = saveAs ? null : projectPath;
            if (path is null)
            {
                var dialog = new SaveFileDialog { Filter = "Proyecto integrado (*.dino2)|*.dino2|Proyecto histórico A/B (*.json)|*.json", FileName = "motor-4t" };
                if (dialog.ShowDialog(DialogOwner) != true) return false;
                path = dialog.FileName;
            }
            if (workshop is not null && Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) &&
                !Confirm("Guardar en formato histórico", "El archivo JSON conserva solo la configuración actual y A. ¿Guardar en este formato?")) return false;
            SaveTo(path);
            return true;
        }
        catch (Exception e) when (Expected(e))
        {
            Status.Text = "No se guardó el proyecto: " + e.Message;
            return false;
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (CurrentResult is null) return;
        var dialog = new SaveFileDialog { Filter = "Resultados CSV (*.csv)|*.csv", FileName = "motor-4t.csv" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        ExportTo(dialog.FileName);
    });

    internal void ExportTo(string path)
    {
        if (CurrentResult is null) return;
        FourStrokeFiles.Export(path, CurrentResult);
        if (CurrentResult.Points.FirstOrDefault() is { } first)
            FourStrokeFiles.ExportTrace(Path.ChangeExtension(path, ".trace.csv"), CurrentResult, TraceRpm.SelectedItem is int selected ? selected : first.Rpm);
        if (OriginalResult is not null)
        {
            FourStrokeFiles.Export(Path.ChangeExtension(path, ".original.csv"), OriginalResult);
            FourStrokeFiles.ExportComparison(Path.ChangeExtension(path, ".comparison.csv"), OriginalResult, CurrentResult);
            if (Resolution is { } check)
                File.WriteAllText(Path.ChangeExtension(path, ".mesh.json"),
                    JsonSerializer.Serialize(check, new JsonSerializerOptions { WriteIndented = true }));
        }
        Status.Text = "Se exportaron curvas, traza del régimen seleccionado y comparación cuando existe A: " + path;
    }
}
