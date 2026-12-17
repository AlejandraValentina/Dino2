using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class MulticylinderWindow : EngineDocument
{
    private static readonly Brush[] CylinderColors = [Brushes.SteelBlue, Brushes.IndianRed, Brushes.SeaGreen, Brushes.DarkViolet];
    private static readonly EngineParameter[] Parameters = EngineParameter.All
        // Supercharging scalars configure the single-cylinder template; the legacy
        // multicylinder solver does not use them (use the generalized editor instead).
        .Where(p => p.Group != "Sobrealimentación" && p.Key is not ("Lhv" or "LocalTolerance")).ToArray();
    private string? projectPath;
    private readonly Dictionary<string, TextBox> engine = [];
    private readonly Dictionary<string, TextBox> collector = [];
    private readonly ComboBox cylinderCount = new() { Name = "MultiCylinderCount" };
    private readonly ComboBox scheme = new();
    private readonly ComboBox burnLaw = new();
    private readonly CheckBox shared = new() { Content = "Colectores compartidos" };
    private readonly TextBox[] phases = [new(), new(), new()];
    private readonly TextBlock topology = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Func<bool>? confirmDiscard;
    private MultiConfiguration template = MultiConfiguration.Example(exterior: ExteriorBoundary.PressureReservoir);
    private MultiConfiguration? original;
    private MultiResult? currentResult, originalResult;
    private IReadOnlyList<MultiDifference>? differences;
    private CancellationTokenSource? cancellation;
    private bool populating, dirty, renderingCycle, initialized;

    public MulticylinderWindow() : this(null) { }
    internal MulticylinderWindow(Func<bool>? confirmDiscard)
    {
        this.confirmDiscard = confirmDiscard;
        InitializeComponent();
        DesktopLayout.Fit(this);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.F5, System.Windows.Input.ModifierKeys.None, MultiCalculate);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.O, System.Windows.Input.ModifierKeys.Control, MultiOpen);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control, MultiSave);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift, SaveAsButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control, MultiExport);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.Escape, System.Windows.Input.ModifierKeys.None, MultiCancel);
        BuildEditor();
        BuildStudyEditor();
        foreach (var grid in new[] { MultiRows, CylinderRows, DifferenceRows, StudyRows, StudyPointRows })
            DesktopLayout.FormatGrid(grid);
        CycleSource.ItemsSource = new[] { "Actual / B", "Original A" };
        CycleSource.SelectedIndex = 0;
        initialized = true;
        Populate(template);
        Render();
        ConfigureRecovery("multi4", () => dirty,
            path => RecoveryStore.Write(path, Snapshot()), path =>
            {
                var project = RecoveryStore.Read<MultiProject>(path);
                project.Current.Validate();
                Restore(project);
                MarkModified();
                UpdateTitle();
            }, message => MultiStatusText.Text = message);
        Closing += (_, e) => { e.Cancel = !CanCloseDocument(); if (!e.Cancel) ClearRecovery(); };
    }

    internal override WorkspaceTopology DescribeTopology()
    {
        var c = ReadEditor();
        return WorkspaceTopology.Four(c.Cylinder,c);
    }

    internal override IEnumerable<WorkspaceProperty> WorkspaceProperties() =>
        Parameters.Select(p => new WorkspaceProperty(p.Group, ParameterControl.Label(p.Label), () =>
        {
            SelectTab(Editor,p.Group == "Conductos" ? "Ramales" : p.Group);
            ParameterReference.Focus(engine[p.Key]);
        })).Concat(collector.Select(item => new WorkspaceProperty("Colectores",
            System.Windows.Automation.AutomationProperties.GetName(item.Value), () =>
            {
                SelectTab(Editor,"Colectores");
                ParameterReference.Focus(item.Value);
            })));

    internal override bool CanCloseDocument()
    {
        if (cancellation is not null)
        {
            cancellation.Cancel();
            MultiStatusText.Text = "Cancelando el trabajo. Cerrá cuando finalice.";
            return false;
        }
        return ConfirmDiscard();
    }

    private bool ConfirmDiscard() => !dirty || (confirmDiscard?.Invoke() ?? DesktopLayout.ConfirmChanges(DialogOwner, Title, () => SaveProject(false)));

    private void BuildEditor()
    {
        StackPanel Tab(string name)
        {
            var panel = new StackPanel { Margin = new Thickness(9) };
            Editor.Items.Add(new TabItem { Header = name, Content = new ScrollViewer
            {
                Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            } });
            return panel;
        }
        var setup = Tab("Motor");
        cylinderCount.ItemsSource = new[] { 2, 3, 4 };
        RegisterName(cylinderCount.Name, cylinderCount);
        Label(setup, "Disposición en línea · cilindros", cylinderCount);
        for (int i = 0; i < phases.Length; i++)
        {
            phases[i].Name = "MultiPhase" + (i + 2);
            RegisterName(phases[i].Name, phases[i]);
            Label(setup, $"Cilindro {i + 2} · desfase de PMS [°]", phases[i]);
            phases[i].TextChanged += (_, _) => Changed();
        }
        var presets = new Button { Content = "Fases de ejemplo", Margin = new Thickness(0, 7, 0, 0) };
        presets.Click += (_, _) => ResetPhases();
        setup.Children.Add(presets);
        cylinderCount.SelectionChanged += (_, _) => { if (!populating) ResetPhases(); };
        scheme.ItemsSource = Enum.GetValues<DuctScheme>();
        scheme.ItemTemplate = new DataTemplate(typeof(ComboBoxItem))
            { VisualTree = new FrameworkElementFactory(typeof(TextBlock)) };
        scheme.ItemTemplate.VisualTree.SetBinding(TextBlock.TextProperty, new Binding(".") { Converter = new EnumHumanLabelConverter() });
        Label(setup, "Reconstrucción en conductos", scheme);
        scheme.SelectionChanged += (_, _) => Changed();
        burnLaw.ItemsSource = new[] { BurnLaw.PrescribedWiebe, BurnLaw.ConditionScaledWiebe };
burnLaw.ItemTemplate = new DataTemplate(typeof(ComboBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(TextBlock)) };
        burnLaw.ItemTemplate.VisualTree.SetBinding(TextBlock.TextProperty, new Binding(".") { Converter = new EnumHumanLabelConverter() });
        Label(setup, "Ley de combustión", burnLaw);
        burnLaw.SelectionChanged += (_, _) => Changed();
        shared.Margin = new Thickness(0, 9, 0, 4);
        setup.Children.Add(shared);
        shared.Checked += (_, _) => Changed();
        shared.Unchecked += (_, _) => Changed();
        setup.Children.Add(topology);
        var common = Tab("Colectores");
        foreach (bool intake in new[] { true, false })
        {
            string side = intake ? "Admisión" : "Escape";
            string key = intake ? "Intake" : "Exhaust";
            Add(common, key + "TrunkLength", side + " · longitud común [mm]", collector);
            Add(common, key + "TrunkOuter", side + " · Ø en depósito [mm]", collector);
            Add(common, key + "TrunkInner", side + " · Ø en unión [mm]", collector);
            Add(common, key + "TrunkCells", side + " · celdas", collector);
            Add(common, key + "Volume", side + " · volumen de unión [L]", collector);
        }
        foreach (var group in Parameters.GroupBy(p => p.Group))
        {
            var panel = Tab(group.Key == "Conductos" ? "Ramales" : group.Key);
            foreach (var p in group) Add(panel, p.Key, p.Label, engine);
        }
        void Add(Panel panel, string key, string caption, Dictionary<string, TextBox> fields)
        {
            var box = new TextBox { Name = "MultiField_" + key };
            RegisterName(box.Name, box);
            fields.Add(key, box);
            FieldValidation.Attach(box, text => FieldValidation.CurrentOrInvariant(text));
            var (presentation, target) = ParameterControl.Build(caption, box);
            Label(panel, ParameterControl.Label(caption), target, presentation);
            box.TextChanged += (_, _) => Changed();
        }
    }

    private static void Label(Panel panel, string caption, Control input, FrameworkElement? presentation = null)
    {
        panel.Children.Add(new Label { Content = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap },
            Target = input, Padding = new Thickness(0, 8, 0, 2) });
        System.Windows.Automation.AutomationProperties.SetName(input, caption);
        panel.Children.Add(presentation ?? input);
    }

    private void ResetPhases()
    {
        if (cylinderCount.SelectedItem is not int count) return;
        populating = true;
        var layout = FiringPhases.Inline(count);
        SetPhases(layout);
        populating = false;
        Changed();
        MultiStatusText.Text = $"Fases de ejemplo aplicadas para {count} cilindros: {string.Join(" ° · ", layout.Values().Select(v => $"{v:G6}°"))}. Editá los desfases si necesitás otro orden de encendido.";
    }

    private void SetPhases(FiringPhases layout)
    {
        var values = layout.Values();
        for (int i = 0; i < phases.Length; i++)
        {
            bool inLayout = i + 1 < values.Length;
            phases[i].IsEnabled = inLayout;
            phases[i].Text = inLayout ? Format(values[i + 1]) : "";
        }
    }

    private static string Format(double value) => value.ToString("R", CultureInfo.CurrentCulture);
    private static double Value(TextBox box, string label, bool whole = false)
    {
        if ((!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double d) &&
             !double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) ||
            !double.IsFinite(d) || (whole && (d != Math.Truncate(d) || d is < int.MinValue or > int.MaxValue)))
            throw new ArgumentException($"Revisá el valor de {label}.");
        return d;
    }

    private FiringPhases ReadPhases()
    {
        int count = (int)cylinderCount.SelectedItem;
        double Phase(int i) => Value(phases[i - 2], $"desfase del cilindro {i}");
        return new(Phase(2), count >= 3 ? Phase(3) : null, count == 4 ? Phase(4) : null);
    }

    private MultiConfiguration ReadEditor()
    {
        var c = template.Cylinder;
        foreach (var p in Parameters)
        {
            if ((p.Group == "Comb. v2" && burnLaw.SelectedItem is not BurnLaw.ConditionScaledWiebe) ||
                (p.Key == "DurationDeg" && burnLaw.SelectedItem is BurnLaw.ConditionScaledWiebe)) continue;
            double value = Value(engine[p.Key], p.Label, p.Integer);
            var previous = p.Get(c);
            if (value != previous * p.Scale) c = p.Set(c, value / p.Scale);
        }
        var law = (BurnLaw)burnLaw.SelectedItem;
        var evidence = c.Thermochemistry!;
        if (c != template.Cylinder || evidence.BurnLaw != law)
        {
            ParameterEvidence Edited(ParameterEvidence p) => p.Status != EvidenceStatus.Calibrated ? p :
                p with { Status = EvidenceStatus.Estimated, Source = "Configuración editada; " + p.Source, CalibrationDataset = "" };
            evidence = evidence with { CombustionEvidence = Edited(evidence.CombustionEvidence),
                HeatTransferEvidence = Edited(evidence.HeatTransferEvidence), FrictionEvidence = Edited(evidence.FrictionEvidence) };
        }
        c = c with { Ducts = c.Ducts! with { Scheme = (DuctScheme)scheme.SelectedItem },
            Thermochemistry = evidence with { BurnLaw = law }, Combustion = law == BurnLaw.ConditionScaledWiebe
                ? c.Combustion with { DurationDeg = null } : c.Combustion };
        ManifoldSide Side(string key)
        {
            var existing = template.Manifolds ?? MultiConfiguration.Example().Manifolds!;
            var side = key == "Intake" ? existing.Intake : existing.Exhaust;
            double D(string suffix, bool whole = false) => Value(collector[key + suffix], key + " " + suffix, whole);
            double Si(string suffix, double old)
            {
                double value = D(suffix);
                return value == old * 1000 ? old : value / 1000;
            }
            return side with
            {
                Trunk = side.Trunk with { LengthM = Si("TrunkLength", side.Trunk.LengthM),
                    ReservoirDiameterM = Si("TrunkOuter", side.Trunk.ReservoirDiameterM),
                    ValveDiameterM = Si("TrunkInner", side.Trunk.ValveDiameterM), Cells = (int)D("TrunkCells", true) },
                VolumeM3 = Si("Volume", side.VolumeM3)
            };
        }
        var result = new MultiConfiguration(c, ReadPhases(),
            shared.IsChecked == true ? new(Side("Intake"), Side("Exhaust")) : null);
        result.Validate();
        return result;
    }

    private void Populate(MultiConfiguration config)
    {
        populating = true;
        template = config;
        cylinderCount.SelectedItem = config.Phases.Count;
        SetPhases(config.Phases);
        scheme.SelectedItem = config.Cylinder.Ducts!.Scheme;
        burnLaw.SelectedItem = config.Cylinder.Thermochemistry!.BurnLaw;
        shared.IsChecked = config.Manifolds is not null;
        foreach (var p in Parameters) engine[p.Key].Text = Format(p.Get(config.Cylinder) * p.Scale);
        var network = config.Manifolds ?? MultiConfiguration.Example().Manifolds!;
        Side("Intake", network.Intake);
        Side("Exhaust", network.Exhaust);
        populating = false;
        UpdateTopology();
        void Side(string key, ManifoldSide side)
        {
            collector[key + "TrunkLength"].Text = Format(side.Trunk.LengthM * 1000);
            collector[key + "TrunkOuter"].Text = Format(side.Trunk.ReservoirDiameterM * 1000);
            collector[key + "TrunkInner"].Text = Format(side.Trunk.ValveDiameterM * 1000);
            collector[key + "TrunkCells"].Text = Format(side.Trunk.Cells);
            collector[key + "Volume"].Text = Format(side.VolumeM3 * 1000);
        }
    }

    private void UpdateTopology()
    {
        foreach (var field in collector.Values) field.IsEnabled = shared.IsChecked == true;
        foreach (var p in Parameters.Where(p => p.Group == "Comb. v2"))
            engine[p.Key].IsEnabled = burnLaw.SelectedItem is BurnLaw.ConditionScaledWiebe;
        engine["DurationDeg"].IsEnabled = burnLaw.SelectedItem is not BurnLaw.ConditionScaledWiebe;
        string order;
        try { order = string.Join(" → ", ReadPhases().FiringOrder()); }
        catch (ArgumentException) { order = "revisar desfases"; }
        string cylinders = string.Join("  ", Enumerable.Range(1, (int)cylinderCount.SelectedItem).Select(n => $"C{n}"));
        topology.Text = (shared.IsChecked == true
            ? $"Depósito admisión ↔ tronco ↔ unión\n↕ ramales individuales\n{cylinders}\n↕ ramales individuales\nUnión ↔ tronco ↔ depósito escape"
            : $"Depósitos separados ↔ ramales ↔ {cylinders}") + $"\n\nOrden de encendido\n{order}";
    }

    private void ScientificOptions_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = ReadEditor();
            ScientificOptionsWindow.Edit(DialogOwner, FourStrokeScientificOptions.From(configuration.Cylinder),
                options => configuration with { Cylinder = options.Apply(configuration.Cylinder) },
                candidate => candidate.Validate(), candidate =>
                {
                    Populate(candidate);
                    Changed();
                }, "Estaciones interiores de los ramales. El simulador de red comprueba qué opciones admite.");
        }
        catch (ArgumentException error) { MultiStatusText.Text = error.Message; }
    }

    private void Changed()
    {
        if (populating || !initialized) return;
        MarkModified();
        currentResult = null;
        differences = null;
        UpdateTopology();
        Render();
        ValidateInputState();
        if (MultiCalculate.IsEnabled) MultiStatusText.Text = "Configuración editada. A se conserva.";
    }

    private void ValidateInputState()
    {
        try
        {
            ReadEditor();
            MultiCalculate.IsEnabled = true;
            InputProblem.Visibility = Visibility.Collapsed;
            InputProblem.Content = null;
        }
        catch (ArgumentException error)
        {
            MultiCalculate.IsEnabled = false;
            MultiStatusText.Text = "Revisá la configuración: " + error.Message;
            InputProblem.Content = "No se puede simular: " + error.Message + "  (pulsá para ir al campo)";
            InputProblem.Visibility = Visibility.Visible;
        }
    }

    private void InputProblem_Click(object sender, RoutedEventArgs e)
    {
        var property = WorkspaceProperties().FirstOrDefault(p =>
            MultiStatusText.Text.Contains(p.Name, StringComparison.CurrentCultureIgnoreCase) ||
            p.Name.Contains("desfase", StringComparison.CurrentCultureIgnoreCase) && MultiStatusText.Text.Contains("desfase", StringComparison.OrdinalIgnoreCase));
        if (property is not null) { ShowEditorView(); property.Focus(); return; }
        SelectTab(Editor, "Motor");
        ParameterReference.Focus(phases[0]);
    }

    internal override void ApplyDisplayMode(bool advanced)
    {
        foreach (TabItem tab in Editor.Items.OfType<TabItem>())
            if (Equals(tab.Header?.ToString(), "Comb. v2"))
                tab.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
    }

    internal override string EngineSummaryText()
    {
        try
        {
            var config = ReadEditor();
            int count = config.Phases.Count;
            return $"{count} cilindros en línea · {config.Cylinder.Geometry.DisplacementM3 * 1e6:F1} cm³ por cilindro ({count} \u00d7) · " +
                $"colectores {(shared.IsChecked == true ? "compartidos" : "individuales")} · {new EnumHumanLabelConverter().Convert(scheme.SelectedItem, typeof(string), "", CultureInfo.CurrentCulture)} · {new EnumHumanLabelConverter().Convert(burnLaw.SelectedItem, typeof(string), "", CultureInfo.CurrentCulture)}";
        }
        catch (ArgumentException) { return ""; }
    }

    internal override IReadOnlyList<VerificationRow> DescribeVerification()
    {
        ValidateInputState();
        var rows = new List<VerificationRow>();
        MultiConfiguration? config = null;
        try { config = ReadEditor(); }
        catch (ArgumentException error)
        {
            rows.Add(new("Bloqueante", "Configuración no admisible", error.Message,
                () => { ShowEditorView(); SelectTab(Editor, "Motor"); ParameterReference.Focus(phases[0]); }));
        }
        if (config is not null)
        {
            rows.Add(new("Correcta", "Geometría por cilindro",
                $"{config.Cylinder.Geometry.DisplacementM3 * 1e6:F1} cm³ × {config.Phases.Count} cilindros · compresión {config.Cylinder.Geometry.CompressionRatio:F2}.",
                () => { ShowEditorView(); SelectTab(Editor, "Geometría"); }));
            rows.Add(new("Correcta", "Fases de combustión",
                "Desfases: " + string.Join(" · ", config.Phases.Values().Select(v => $"{v:G6}°")) + " (distintos y en [0, 720)°).",
                () => { ShowEditorView(); SelectTab(Editor, "Motor"); ParameterReference.Focus(phases[0]); }));
            rows.Add(new("Correcta", "Colectores",
                shared.IsChecked == true ? "Colectores compartidos de admisión y escape (tronco + unión + ramales)." : "Ramales individuales por cilindro.",
                () => { ShowEditorView(); SelectTab(Editor, "Colectores"); }));
            rows.Add(new("Requiere simulación", "Red gaseosa, alcance cinemático vs. gaseoso",
                "Los desfases definen la cinemática; la influencia real de colectores y ondas solo se determina al simular la red completa."));
        }
        return rows;
    }

    internal override async Task<bool> OpenProjectFileAsync(string path)
    {
        if (!ConfirmDiscard()) return false;
        await LoadProjectAsync(path);
        projectPath = null;
        dirty = true;
        UpdateTitle();
        return true;
    }

    private async Task ExecuteAsync<T>(Func<CancellationToken, IProgress<string>, T> work, Action<T> show)
    {
        if (cancellation is not null) return;
        using var source = new CancellationTokenSource();
        cancellation = source;
        SetBusy(true);
        var progress = new Progress<string>(message => { if (cancellation == source) MultiStatusText.Text = message; });
        try
        {
            var result = await Task.Run(() => work(source.Token, progress), source.Token);
            show(result);
        }
        catch (OperationCanceledException) { MultiStatusText.Text = "Cancelado. Se conservan los resultados anteriores."; }
        catch (Exception ex) when (IsInputError(ex)) { Message(ex); }
        finally
        {
            cancellation = null;
            SetBusy(false);
            Render();
        }
    }

    private void SetBusy(bool busy)
    {
        Editor.IsEnabled = Commands.IsEnabled = StudyCommands.IsEnabled = StudyEditor.IsEnabled = !busy;
        MultiCancel.IsEnabled = busy;
        RefreshButtons();
    }

    private async void Run_Click(object sender, RoutedEventArgs e) => await RunEditor();
    internal async Task RunEditor()
    {
        MultiConfiguration config;
        try { config = ReadEditor(); }
        catch (ArgumentException ex) { Message(ex); return; }
        var a = original;
        var old = CurrentRevision(originalResult) ? originalResult : null;
        await ExecuteAsync((token, progress) =>
        {
            var b = MultiSimulator.Run(config, token, progress);
            var solvedA = a is null ? null : a == config ? b : old ?? MultiSimulator.Run(a, token, progress);
            return (b, solvedA);
        }, result =>
        {
            currentResult = result.b;
            originalResult = result.solvedA;
            differences = null;
            MarkModified();
            MultiStatusText.Text = $"Cálculo completado · {result.b.Points.Count(p => p.Status == MultiStatus.Converged)}/{result.b.Points.Count} RPM periódicas · {result.b.ElapsedMilliseconds / 1000:F2} s";
            if (config.Cylinder.Ducts?.BoundaryNotice() is { } notice) MultiStatusText.Text += " · " + notice;
        });
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellation?.Cancel();

    private void Keep_Click(object sender, RoutedEventArgs e)
    {
        if (currentResult is null) return;
        original = currentResult.Configuration;
        originalResult = currentResult;
        differences = null;
        MarkModified();
        Render();
        MultiStatusText.Text = "Configuración y curva guardadas como A.";
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmRemoveReference()) return;
        original = null;
        originalResult = null;
        differences = null;
        MarkModified();
        Render();
    }

    internal MultiProject Snapshot() => new(ReadEditor(), original, currentResult, originalResult, savedStudy, differences);

    internal void Restore(MultiProject project)
    {
        Populate(project.Current);
        original = project.Original;
        currentResult = project.CurrentResult;
        originalResult = project.OriginalResult;
        differences = project.Differences;
        RestoreStudy(project.Study);
        dirty = false;
        UpdateTitle();
        Render();
        MultiStatusText.Text = "Proyecto multicilíndrico abierto.";
        if (project.Current.Cylinder.Ducts?.BoundaryNotice() is { } notice) MultiStatusText.Text += " " + notice;
        if (currentResult is { } loaded)
        {
            MultiStatusText.Text += " " + Dino2.Core.ResultProvenance.Describe(loaded.Provenance);
            if (loaded.Provenance?.NumericalRevision != project.Current.Cylinder.ModelIdentifier + "-network-recovery-v1")
                MultiStatusText.Text += " Recalculá antes de interpretar la curva histórica.";
        }
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Proyecto multicilíndrico 4T (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) != true || !ConfirmDiscard()) return;
        await LoadProjectAsync(dialog.FileName);
    }

    internal Task LoadProjectAsync(string path) => ExecuteAsync((_, _) => MultiFiles.Load(path), project =>
    {
        projectPath = Path.GetFullPath(path);
        Restore(project);
        ClearRecovery();
    });

    private void MarkModified()
    {
        dirty = true;
        UpdateTitle();
    }

    private void UpdateTitle() => Title = "Dino2 · Multicilíndrico 4T · " +
        (projectPath is null ? "Sin nombre" : Path.GetFileName(projectPath)) + (dirty ? " *" : "");

    private bool ConfirmRemoveReference() => original is not null &&
        MessageBox.Show(DialogOwner, "¿Quitar la referencia A del proyecto?", "Referencia A",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        projectPath = null;
        Restore(new(MultiConfiguration.Example(2)));
        ClearRecovery();
        MarkModified();
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveProject(false);
    private void SaveAs_Click(object sender, RoutedEventArgs e) => SaveProject(true);

    private bool SaveProject(bool saveAs)
    {
        try
        {
            var project = Snapshot();
            string? path = saveAs ? null : projectPath;
            if (path is null)
            {
                var dialog = new SaveFileDialog { Filter = "Proyecto Multicilíndrico 4T (*.json)|*.json", FileName = "motor-multicilindrico.json" };
                if (dialog.ShowDialog(DialogOwner) != true) return false;
                path = dialog.FileName;
            }
            MultiFiles.Save(path, project);
            projectPath = Path.GetFullPath(path);
            dirty = false;
            UpdateTitle();
            ClearRecovery(explicitSave: true);
            MultiStatusText.Text = "Proyecto guardado.";
            return true;
        }
        catch (Exception ex) when (IsInputError(ex)) { Message(ex); return false; }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Proyecto 4T monocilíndrico (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) != true || !ConfirmDiscard()) return;
        try
        {
            var mono = FourStrokeFiles.Load(dialog.FileName).Current;
            if (mono.Ducts is null) throw new ArgumentException("La importación requiere un 4T termoquímico con ramales 1D.");
            Restore(new(MultiConfiguration.Example((int)cylinderCount.SelectedItem) with { Cylinder = mono }));
            MarkModified();
        }
        catch (Exception ex) when (IsInputError(ex)) { Message(ex); }
    }

    private void DoExport(string name, Action<string> export)
    {
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = name + ".csv" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try { export(dialog.FileName); MultiStatusText.Text = "CSV exportado."; }
        catch (Exception ex) when (IsInputError(ex)) { Message(ex); }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var result = currentResult ?? originalResult;
        if (result is not null) DoExport("4t-multicilindrico", path => MultiFiles.Export(path, result));
    }

    private void ExportTrace_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCurve is { } result && MultiRpm.SelectedItem is int rpm)
            DoExport("4t-multicilindrico-ciclo", path => MultiFiles.ExportTrace(path, result, rpm));
    }

    private void ExportCylinders_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCurve is { } result)
            DoExport("4t-multicilindrico-cilindros", path => MultiFiles.ExportCylinders(path, result));
    }

    private void ExportComparison_Click(object sender, RoutedEventArgs e)
    {
        if (originalResult is not null && currentResult is not null && CurrentRevision(originalResult) && CurrentRevision(currentResult))
            DoExport("4t-multicilindrico-ab", path => MultiFiles.ExportComparison(path, originalResult, currentResult, ComparisonRows()));
    }

    private static bool IsInputError(Exception ex) =>
        ex is ArgumentException or ArithmeticException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException;
    private void Message(Exception ex) => MultiStatusText.Text = "No se completó. " + ex.Message;
}
