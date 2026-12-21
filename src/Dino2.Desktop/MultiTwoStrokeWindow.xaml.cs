using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class MultiTwoStrokeWindow : EngineDocument
{
    private MultiTwoStrokeConfiguration template = TwoStrokeDesktopOptions.NewNetwork();
    private MultiTwoStrokeConfiguration? original;
    private MultiTwoStrokeSweep? curve, baseline;
    private TwoStrokeComparisonEvidence? contrast;
    private CancellationTokenSource? operation;
    private string? projectPath;
    private readonly Func<bool>? confirm;
    private bool initializing = true, populating, dirty, changingRpm;
    private readonly Dictionary<TwoStrokeWindow.Field, TextBox> editor = [];
    private readonly Dictionary<string, TextBox> network = [];
    private readonly Dictionary<string, ScrollViewer> groups = [];
    private readonly ComboBox count = new() { Name = "M2Count", ItemsSource = new[] { 2, 3, 4 } };
    private readonly ComboBox scheme = new() { ItemsSource = Enum.GetValues<DuctScheme>() };
    private readonly CheckBox equilibrium = new() { Content = "Equilibrio UV en tramo cerrado" };
    private readonly CheckBox dynamicReed = new() { Content = "Activar lámina dinámica modal con contacto" };
    private readonly Dictionary<string, TextBox> reedLeafInputs = [];
    private readonly CheckBox sharedIntake = new() { Content = "Admisión compartida", Name = "M2SharedIntake" };
    private readonly CheckBox sharedExhaust = new() { Content = "Escape compartido", Name = "M2SharedExhaust" };
    private readonly CheckBox periodicShooting = new() { Content = "Acelerar búsqueda periódica de la red", Name = "M2PeriodicShooting" };
    private readonly TextBox[] phases = [new(), new(), new()];
    private readonly ComboBox scavengingModel = new() { Name = "M2ScavengingModel" };
    private readonly TextBlock scavengingHelp = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) };
    private static readonly string[] M2ScavengingCodes = ["percylinder", "historico", "scre", "yamaha6", "yamaha14", "jetmasa", "custom", "geometrico"];
    private readonly ComboBox architecture = new() { Name = "M2Architecture",
        ItemsSource = new[] { "En línea uniforme 2T", "En línea plano (0-180-180-0)", "V90 · pines independientes", "V90 · pines compartidos (cinemática)", "Bóxer" } };
    private readonly TextBlock architectureInfo = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock diagram = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };

    public MultiTwoStrokeWindow() : this(null) { }
    internal MultiTwoStrokeWindow(Func<bool>? confirmDiscard)
    {
        confirm = confirmDiscard;
        InitializeComponent();
        DesktopLayout.Fit(this);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.F5, System.Windows.Input.ModifierKeys.None, M2Run);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.O, System.Windows.Input.ModifierKeys.Control, M2Open);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control, M2Save);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift, SaveAsButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control, M2Export);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.Escape, System.Windows.Input.ModifierKeys.None, M2Cancel);
        BuildEditor();
        BuildStudy();
        foreach (var grid in new[] { RunRows, CylinderRows, DiffRows, StudyRows, StudyRunRows }) DesktopLayout.FormatGrid(grid);
        CycleSource.ItemsSource = new[] { "Actual / B", "Original A" };
        CycleSource.SelectedIndex = 0;
        initializing = false;
        Populate(template);
        Render();
        ConfigureRecovery("multi2", () => dirty,
            path => RecoveryStore.Write(path, Snapshot()), path =>
            {
                var project = RecoveryStore.Read<MultiTwoStrokeProject>(path);
                project.Current.Validate();
                Restore(project);
                MarkModified();
                UpdateTitle();
            }, message => M2Status.Text = message);
        Closing += (_, e) => { e.Cancel = !CanCloseDocument(); if (!e.Cancel) ClearRecovery(); };
    }

    internal override WorkspaceTopology DescribeTopology()
    {
        var c = ReadEditor();
        return WorkspaceTopology.Two(c.Cylinder,c);
    }

    internal override IEnumerable<WorkspaceProperty> WorkspaceProperties() =>
        editor.Select(item => new WorkspaceProperty(item.Key.Group, ParameterControl.Label(item.Key.Label), () =>
        {
            EditorGroups.SelectedItem = item.Key.Group;
            UpdateLayout();
            ParameterReference.Focus(item.Value);
        }));

    internal override bool CanCloseDocument()
    {
        if (operation is null) return CanDiscard();
        operation.Cancel();
        M2Status.Text = "Cancelando el trabajo antes de cerrar.";
        return false;
    }

    private bool CanDiscard() => !dirty || (confirm?.Invoke() ?? DesktopLayout.ConfirmChanges(DialogOwner, Title, () => SaveProject(false)));

    private void BuildEditor()
    {
        StackPanel Group(string name)
        {
            if (groups.TryGetValue(name, out var old)) return (StackPanel)old.Content;
            var panel = new StackPanel { Margin = new Thickness(9) };
            groups.Add(name, new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            return panel;
        }
        var general = Group("Motor y fases");
        RegisterName(count.Name, count);
        Label(general, "Cilindros en línea", count);
        count.SelectionChanged += (_, _) =>
        {
            if (populating || count.SelectedItem is not int n) return;
            populating = true;
            SetPhases(FiringPhases.Even(n, 360));
            populating = false;
            Edited();
        };
        for (int i = 0; i < phases.Length; i++)
        {
            phases[i].Name = $"M2Phase{i + 2}";
            RegisterName(phases[i].Name, phases[i]);
            Label(general, $"Cilindro {i + 2} · desfase [°]", phases[i]);
            phases[i].TextChanged += (_, _) => Edited();
        }
        scavengingModel.ItemsSource = new[]
        {
            "Por cilindro (perfiles Blair individuales)", "Histórico (sin modelo Blair)", "Blair SCRE · prior genérico",
            "Blair Yamaha6 · prior de familia", "Blair Yamaha14 · experimental", "Jet–masa por zonas · experimental",
            "Perfil personalizado del cilindro (cargado)", "Perfil geométrico experimental (cargado)"
        };
        AutomationProperties.SetName(scavengingModel, "Modelo de barrido multicilíndrico");
        Label(general, "Modelo de barrido", scavengingModel);
        scavengingModel.SelectionChanged += (_, _) =>
        {
            if (populating) return;
            string code = M2ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, M2ScavengingCodes.Length - 1)];
            if (code == "percylinder" && template.BlairProfilesByCylinder is null)
            {
                scavengingModel.SelectedIndex = 1;
                scavengingHelp.Text = "No hay perfiles por cilindro cargados: definilos en Opciones científicas o elegí un modelo común.";
                return;
            }
            if ((code == "custom" || code == "geometrico") && template.Cylinder.CustomBlairProfile is null)
            {
                scavengingModel.SelectedIndex = 1;
                scavengingHelp.Text = "Todavía no hay un perfil " + (code == "custom" ? "personalizado" : "geométrico") + " en el cilindro plantilla.";
                return;
            }
            UpdateM2ScavengingHelp();
            Edited();
        };
        general.Children.Add(scavengingHelp);
        RegisterName(architecture.Name, architecture);
        Label(general, "Arquitectura (aplica las fases de encendido)", architecture);
        architecture.SelectionChanged += (_, _) => ApplyArchitecture();
        general.Children.Add(architectureInfo);
        foreach (var toggle in new[] { sharedIntake, sharedExhaust, periodicShooting })
        {
            RegisterName(toggle.Name, toggle);
            toggle.Margin = new Thickness(0, 7, 0, 3);
            general.Children.Add(toggle);
            toggle.Checked += (_, _) => Edited();
            toggle.Unchecked += (_, _) => Edited();
        }
        general.Children.Add(diagram);
        var transfersButton = new Button { Content = "Editar transfers 1D por cara…", Margin = new Thickness(0, 8, 0, 2), HorizontalAlignment = HorizontalAlignment.Stretch };
        transfersButton.Click += (_, _) => TransferFaces_Click(transfersButton, new RoutedEventArgs());
        general.Children.Add(transfersButton);
        foreach (var (key, caption) in new (string, string)[]
        {
            ("AVolume", "Unión de admisión · volumen [L]"),
            ("ALength", "Tronco de admisión · longitud [mm]"), ("AOuter", "Tronco · Ø en depósito [mm]"),
            ("AInner", "Tronco · Ø en unión [mm]"), ("ACells", "Tronco de admisión · celdas"),
            ("EVolume", "Unión de escape · volumen [L]"),
            ("ELength", "Primario de escape · longitud [mm]"), ("EOuter", "Primario · Ø en unión [mm]"),
            ("EInner", "Primario · Ø en lumbrera [mm]"), ("ECells", "Primario de escape · celdas")
        })
        {
            var box = new TextBox { Name = "M2Network_" + key };
            AutomationProperties.SetAutomationId(box, box.Name);
            RegisterName(box.Name, box);
            network.Add(key, box);
            FieldValidation.Attach(box, FieldValidation.Flexible);
            var group = Group(key[0] == 'A' ? "Colector de admisión" : "Colector de escape");
            Label(group, caption, box);
            group.Children.Add(FieldValidation.ErrorLabel(box));
            box.TextChanged += (_, _) => Edited();
        }

        foreach (var field in TwoStrokeWindow.DefineFields())
        {
            var box = new TextBox();
            editor.Add(field, box);
            FieldValidation.Attach(box, FieldValidation.Flexible);
            var (presentation, target) = ParameterControl.Build(field.Label, box);
            var panel = Group(field.Group);
            Label(panel, ParameterControl.Label(field.Label), target, presentation);
            panel.Children.Add(FieldValidation.ErrorLabel(box));
            box.TextChanged += (_, _) => Edited();
        }
        Group("Combustión y pérdidas").Children.Add(equilibrium);
        equilibrium.Checked += (_, _) => Edited();
        equilibrium.Unchecked += (_, _) => Edited();
        Group("Cárter, láminas y admisión").Children.Add(dynamicReed);
        dynamicReed.Checked += (_, _) => Edited();
        dynamicReed.Unchecked += (_, _) => Edited();
        foreach (string label in new[] { "Longitud modal [mm]", "Ancho modal [mm]", "Espesor modal [mm]",
                     "Densidad modal [kg/m³]", "Módulo de Young [GPa]", "Amortiguamiento modal ζ",
                     "Tope de alzada [mm]", "Área efectiva de presión [mm²]" })
        {
            var input = new TextBox();
            reedLeafInputs.Add(label, input);
            Label(Group("Cárter, láminas y admisión"), label, input);
            input.TextChanged += (_, _) => Edited();
        }
        scheme.ItemTemplate = new DataTemplate(typeof(ComboBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(TextBlock)) };
        scheme.ItemTemplate.VisualTree.SetBinding(TextBlock.TextProperty, new Binding(".") { Converter = new EnumHumanLabelConverter() });
        Label(Group("Resolución numérica"), "Esquema 1D", scheme);
        scheme.SelectionChanged += (_, _) => Edited();
        EditorGroups.ItemsSource = groups.Keys;
        EditorGroups.SelectionChanged += (_, _) =>
        {
            if (EditorGroups.SelectedItem is string group) EditorContent.Content = groups[group];
        };
        EditorGroups.SelectedIndex = 0;
    }

    private static void Label(Panel panel, string name, Control input, FrameworkElement? presentation = null)
    {
        AutomationProperties.SetName(input, name);
        panel.Children.Add(new Label { Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap },
            Target = input, Padding = new Thickness(0, 7, 0, 3) });
        panel.Children.Add(presentation ?? input);
    }

    private static string Text(double value) => value.ToString("R", CultureInfo.CurrentCulture);
    private static double Number(TextBox field) => TwoStrokeWindow.Parse(field.Text, AutomationProperties.GetName(field));
    private static int Integer(TextBox field)
    {
        double value = Number(field);
        if (value != Math.Truncate(value) || value is < 0 or > int.MaxValue)
            throw new ArgumentException("Ingresá valores enteros para celdas o RPM.");
        return (int)value;
    }

    private void SetPhases(FiringPhases layout)
    {
        var values = layout.Values();
        for (int i = 0; i < phases.Length; i++)
        {
            bool inLayout = i + 1 < values.Length;
            phases[i].IsEnabled = inLayout;
            phases[i].Text = inLayout ? Text(values[i + 1]) : "";
        }
    }

    /// <summary>Arquitectura mecánica 1.3: deriva fases 2T y resume el equilibrado (cinemática de rígidos; no estructural).</summary>
    private void ApplyArchitecture()
    {
        if (populating || architecture.SelectedItem is not string choice || count.SelectedItem is not int n) return;
        try
        {
            MulticylinderArchitecture arch = choice switch
            {
                "En línea uniforme 2T" => MulticylinderArchitecture.InlineEvenFiring2T(n, .25),
                "En línea plano (0-180-180-0)" => n != 4
                    ? throw new ArgumentException("El patrón plano es de 4 cilindros: ajuste el número de cilindros a 4.")
                    : new MulticylinderArchitecture(CrankLayout.Inline, 0,
                        [new(0, 0, 0, .25), new(0, 180, .06, .25), new(0, 180, .12, .25), new(0, 0, .18, .25)]),
                "V90 · pines independientes" => n != 4
                    ? throw new ArgumentException("La preset V90 es de 4 cilindros: ajuste el número de cilindros a 4.")
                    : MulticylinderArchitecture.Vee(2, 90, [225, 45, 135, 135], sharedPins: false, .25),
                "V90 · pines compartidos (cinemática)" => n != 4
                    ? throw new ArgumentException("La preset V90 es de 4 cilindros: ajuste el número de cilindros a 4.")
                    : MulticylinderArchitecture.Vee(2, 90, [0, 90], sharedPins: true, .25),
                "Bóxer" => n % 2 != 0
                    ? throw new ArgumentException("El bóxer requiere un número par de cilindros.")
                    : MulticylinderArchitecture.Boxer(n / 2,
                        Enumerable.Range(0, n / 2).Select(i => (double)(i * 360 / (n / 2) % 360)).ToArray(), .25),
                _ => throw new ArgumentException("Arquitectura no reconocida.")
            };
            var balance = arch.Sweep(template.Cylinder.Geometry, 8000);
            string summary = $"Eventos [{string.Join(", ", arch.FiringEventsDeg().Select(e => e.ToString("0")))}]° · " +
                $"intervalos [{string.Join(", ", balance.FiringIntervalsDeg.Select(e => e.ToString("0")))}]° · " +
                $"primaria {balance.PrimaryMaxN / 1000:0.0} kN ({balance.PrimaryRelativeToSingleCylinder:0.00}× un cilindro), " +
                $"secundaria {balance.SecondaryMaxN / 1000:0.0} kN (masa recíproca de referencia 0,25 kg/cil. a 8000 rpm). " +
                "Cinemática/dinámica de sólidos rígidos: no es cálculo estructural ni certificación del cigüeñal.";
            FiringPhases phasesToApply;
            try { phasesToApply = arch.FiringPhases2T(); }
            catch (InvalidOperationException ex)
            {
                architectureInfo.Text = summary + "\n" + ex.Message + " Las fases gaseosas no se modificaron.";
                return;
            }
            populating = true;
            SetPhases(phasesToApply);
            populating = false;
            architectureInfo.Text = summary + "\nFases aplicadas al editor gaseoso.";
            Edited();
        }
        catch (Exception ex) { architectureInfo.Text = "Arquitectura rechazada: " + ex.Message; }
    }

    private FiringPhases ReadPhases()
    {
        int cylinders = (int)count.SelectedItem;
        return new(Number(phases[0]), cylinders >= 3 ? Number(phases[1]) : null,
            cylinders >= 4 ? Number(phases[2]) : null);
    }

    private void MapViewer_Loaded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == MapViewer)
            MapViewer.ShowMaps(DischargeMapView.TwoStrokeMaps(template.Cylinder));
    }

    private void UpdateM2ScavengingHelp()
    {
        string code = M2ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, M2ScavengingCodes.Length - 1)];
        scavengingHelp.Text = code switch
        {
            "percylinder" => "Perfiles Blair individuales por cilindro (Opciones científicas). El selector común queda en espera mientras existan.",
            "historico" => "Histórico · Sin modelo Blair en el cilindro plantilla.",
            "scre" => "Blair SCRE · Prior genérico ajeno al cilindro.",
            "yamaha6" => "Blair Yamaha6 · Prior de familia.",
            "yamaha14" => "Blair Yamaha14 · Experimental, SR 0–1,8.",
            "jetmasa" => "Jet–masa · Experimental por zonas; requiere el campo de mezcla en Combustión.",
            "custom" => "Perfil personalizado del cilindro plantilla, ya cargado.",
            _ => "Geométrico · Experimental; requiere jets en los transfers de cada cilindro."
        };
    }

    private MultiTwoStrokeConfiguration ReadEditor()
    {
        var c = template.Cylinder;
        foreach (var (field, box) in editor)
        {
            double value = Number(box);
            if (value != field.Read(c)) c = field.Set(c, value);
        }
        c = c with { Combustion = c.Combustion with { ProductEquilibrium = equilibrium.IsChecked == true },
            Numerics = c.Numerics with { Scheme = (DuctScheme)scheme.SelectedItem },
            Reed = c.Reed with { DynamicLeaf = dynamicReed.IsChecked == true ? ReadReedLeaf() : null } };
        {
            string code = M2ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, M2ScavengingCodes.Length - 1)];
            c = code switch
            {
                "historico" => c with { Blair1990Scavenging = null, CustomBlairProfile = null, Scavenging = null, BlairExtraction = null },
                "scre" => c with { Blair1990Scavenging = Blair1990ScavengingProfile.Scre, CustomBlairProfile = null, Scavenging = null },
                "yamaha6" => c with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha6, CustomBlairProfile = null, Scavenging = null },
                "yamaha14" => c with { Blair1990Scavenging = Blair1990ScavengingProfile.Yamaha14, CustomBlairProfile = null, Scavenging = null },
                "jetmasa" => c with
                {
                    Blair1990Scavenging = null, CustomBlairProfile = null,
                    Scavenging = c.Scavenging ?? new TwoStrokeScavenging(0.001)
                },
                _ => c with { Blair1990Scavenging = null, Scavenging = null }
            };
        }
        var sample = MultiTwoStrokeConfiguration.Example();
        var a = template.SharedIntake ?? sample.SharedIntake!;
        var e = template.SharedExhaust ?? sample.SharedExhaust!;
        double Si(string key, double old)
        {
            double value = Number(network[key]);
            return value == old * 1000 ? old : value / 1000;
        }
        DuctGeometry Geometry(string suffix, DuctGeometry old) => old with
        {
            LengthM = Si(suffix + "Length", old.LengthM), ReservoirDiameterM = Si(suffix + "Outer", old.ReservoirDiameterM),
            ValveDiameterM = Si(suffix + "Inner", old.ValveDiameterM), Cells = Integer(network[suffix + "Cells"])
        };
        var config = template with
        {
            Cylinder = c,
            Phases = ReadPhases(),
            SharedIntake = sharedIntake.IsChecked == true ? a with { Trunk = Geometry("A", a.Trunk), VolumeM3 = Si("AVolume", a.VolumeM3) } : null,
            SharedExhaust = sharedExhaust.IsChecked == true
                ? e with { Primary = Geometry("E", e.Primary), JunctionVolumeM3 = Si("EVolume", e.JunctionVolumeM3) } : null,
            AcceleratePeriodicity = periodicShooting.IsChecked == true,
            BlairProfilesByCylinder = M2ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, M2ScavengingCodes.Length - 1)] == "percylinder"
                ? template.BlairProfilesByCylinder : null
        };
        config.Validate();
        return config;
    }

    private void Populate(MultiTwoStrokeConfiguration config)
    {
        populating = true;
        template = config;
        count.SelectedItem = config.Phases.Count;
        SetPhases(config.Phases);
        equilibrium.IsChecked = config.Cylinder.Combustion.ProductEquilibrium;
        dynamicReed.IsChecked = config.Cylinder.Reed.DynamicLeaf is not null;
        var leaf = config.Cylinder.Reed.DynamicLeaf ?? new ReedLeaf(.020, .020, .002, 7800, 2e11, .9, .002, 2e-4);
        var leafValues = new Dictionary<string, double>
        {
            ["Longitud modal [mm]"] = leaf.LengthM * 1000, ["Ancho modal [mm]"] = leaf.WidthM * 1000,
            ["Espesor modal [mm]"] = leaf.ThicknessM * 1000, ["Densidad modal [kg/m³]"] = leaf.DensityKgM3,
            ["Módulo de Young [GPa]"] = leaf.YoungModulusPa / 1e9, ["Amortiguamiento modal ζ"] = leaf.DampingRatio,
            ["Tope de alzada [mm]"] = leaf.LimitM * 1000, ["Área efectiva de presión [mm²]"] = leaf.EffectivePressureAreaM2 * 1e6
        };
        foreach (var (label, box) in reedLeafInputs) box.Text = Text(leafValues[label]);
        scheme.SelectedItem = config.Cylinder.Numerics.Scheme;
        scavengingModel.SelectedIndex = config.BlairProfilesByCylinder is not null ? 0 :
            Array.IndexOf(M2ScavengingCodes, TwoStrokeWindow.ScavengingCodeFor(config.Cylinder));
        UpdateM2ScavengingHelp();
        sharedIntake.IsChecked = config.SharedIntake is not null;
        sharedExhaust.IsChecked = config.SharedExhaust is not null;
        periodicShooting.IsChecked = config.AcceleratePeriodicity;
        foreach (var (field, box) in editor)
        {
            box.Text = Text(field.Read(config.Cylinder));
            box.IsEnabled = !field.Label.StartsWith("FMEP ", StringComparison.Ordinal) ||
                config.Cylinder.FrictionModel == TwoStrokeFrictionModel.LegacyCoefficients;
            if (!box.IsEnabled)
                box.ToolTip = "Deshabilitado: estos coeficientes FMEP solo se usan con el modelo de fricción LegacyCoefficients.";
        }
        M2ModelStatus.Text = "Cárteres separados · " + (config.BlairProfilesByCylinder is null
            ? TwoStrokeDesktopOptions.Profile(config.Cylinder) : "perfiles Blair por cilindro") +
            ". Predicción absoluta sin validación experimental.";
        M2ModelStatus.ToolTip = string.Join("\n", config.Cylinder.ConfigurationNotices());
        var sample = MultiTwoStrokeConfiguration.Example();
        var a = config.SharedIntake ?? sample.SharedIntake!;
        var e = config.SharedExhaust ?? sample.SharedExhaust!;
        Write("A", a.Trunk, a.VolumeM3);
        Write("E", e.Primary, e.JunctionVolumeM3);
        populating = false;
        RenderTopology();
        void Write(string key, DuctGeometry d, double volume)
        {
            network[key + "Length"].Text = Text(d.LengthM * 1000);
            network[key + "Outer"].Text = Text(d.ReservoirDiameterM * 1000);
            network[key + "Inner"].Text = Text(d.ValveDiameterM * 1000);
            network[key + "Cells"].Text = Text(d.Cells);
            network[key + "Volume"].Text = Text(volume * 1000);
        }
    }

    private void RenderTopology()
    {
        foreach (var (key, box) in network) box.IsEnabled = (key[0] == 'A' ? sharedIntake : sharedExhaust).IsChecked == true;
        string order;
        try { order = string.Join(" → ", ReadPhases().FiringOrder()); }
        catch (ArgumentException) { order = "revisá los desfases"; }
        string row = string.Join(" · ", Enumerable.Range(1, (int)count.SelectedItem).Select(i => $"C{i}"));
        diagram.Text = (sharedIntake.IsChecked == true ? "Depósito ↔ tronco ↔ unión de admisión\n" : "Depósitos por cilindro\n") +
            $"↕ ramales y láminas\nCárteres separados · {row}\n↕ transfers\nCilindros · {row}\n↕ lumbreras\n" +
            (sharedExhaust.IsChecked == true ? "Primarios ↔ unión ↔ expansión común ↔ salida" : "Expansión propia y salida por cilindro") +
            $"\n\nOrden de encendido\n{order}";
    }

    private ReedLeaf ReadReedLeaf()
    {
        double Read(string key) => Number(reedLeafInputs[key]);
        return new(Read("Longitud modal [mm]") / 1000, Read("Ancho modal [mm]") / 1000,
            Read("Espesor modal [mm]") / 1000, Read("Densidad modal [kg/m³]"),
            Read("Módulo de Young [GPa]") * 1e9, Read("Amortiguamiento modal ζ"),
            Read("Tope de alzada [mm]") / 1000, Read("Área efectiva de presión [mm²]") / 1e6);
    }

    private void ScientificOptions_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var configuration = ReadEditor();
            var options = TwoStrokeScientificOptions.From(configuration.Cylinder) with
                { BlairProfilesByCylinder = configuration.BlairProfilesByCylinder };
            ScientificOptionsWindow.Edit(DialogOwner, options,
                edit => configuration with
                { Cylinder = edit.Apply(configuration.Cylinder), BlairProfilesByCylinder = edit.BlairProfilesByCylinder },
                candidate => candidate.Validate(), candidate =>
                {
                    Populate(candidate);
                    Edited();
                }, "Los perfiles por cilindro se declaran en orden de encendido. La red valida las opciones admitidas.");
        }
        catch (ArgumentException error) { M2Status.Text = error.Message; }
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (TwoStrokeDesktopOptions.ChoosePreset(DialogOwner) is not int cells) return;
            EditorGroups.SelectedItem = "Resolución numérica";
            if (cells == 0) return;
            var config = ReadEditor();
            var candidate = config with { Cylinder = TwoStrokeDesktopOptions.ApplyPreset(config.Cylinder, cells) };
            candidate.Validate();
            Populate(candidate);
            Edited();
        }
        catch (ArgumentException error) { M2Status.Text = error.Message; }
    }

    private void TransferFaces_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var config = ReadEditor();
            var editorConfig = config.Cylinder with
            { Numerics = config.Cylinder.Numerics with { Exterior = ExteriorBoundary.PressureReservoir } };
            var editor = new TransferFaceEditorWindow(editorConfig) { Owner = DialogOwner };
            if (editor.ShowDialog() == true && editor.Result is { } topology) ApplyTransferTopology(topology);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        { M2Status.Text = ex.Message; }
    }

    private void ClearTransferFaces_Click(object sender, RoutedEventArgs e) => ApplyTransferTopology(null);

    internal void ApplyTransferTopology(TransferDuctSet? topology)
    {
        var config = ReadEditor();
        var cylinder = config.Cylinder with { IndependentTransfers = topology };
        if (topology is not null)
            cylinder = cylinder with { Numerics = cylinder.Numerics with { Exterior = ExteriorBoundary.PressureReservoir } };
        var candidate = config with { Cylinder = cylinder };
        candidate.Validate();
        Populate(candidate);
        Edited();
    }

    private void Edited()
    {
        if (initializing || populating) return;
        MarkModified();
        curve = null;
        contrast = null;
        RenderTopology();
        Render();
        ValidateInputState();
        if (M2Run.IsEnabled) M2Status.Text = "Configuración editada. A se conserva.";
    }

    private void ValidateInputState()
    {
        try
        {
            ReadEditor();
            M2Run.IsEnabled = true;
            InputProblem.Visibility = Visibility.Collapsed;
            InputProblem.Content = null;
        }
        catch (ArgumentException error)
        {
            M2Run.IsEnabled = false;
            M2Status.Text = "Revisá la configuración: " + error.Message;
            InputProblem.Content = "No se puede simular: " + error.Message + "  (pulsá para ir al campo)";
            InputProblem.Visibility = Visibility.Visible;
        }
    }

    private void InputProblem_Click(object sender, RoutedEventArgs e)
    {
        var property = WorkspaceProperties().FirstOrDefault(p =>
            M2Status.Text.Contains(p.Name, StringComparison.CurrentCultureIgnoreCase));
        if (property is not null) { ShowEditorView(); property.Focus(); return; }
        EditorGroups.SelectedItem = "Motor y fases";
    }

    internal override void ApplyDisplayMode(bool advanced)
    {
        if (EditorGroups.ItemsSource is IEnumerable<string> groups)
        {
            string? selected = EditorGroups.SelectedItem as string;
            var visible = groups.Where(g => advanced || g != "Resolución numérica").ToList();
            EditorGroups.ItemsSource = visible;
            EditorGroups.SelectedItem = selected is not null && visible.Contains(selected) ? selected : visible.FirstOrDefault();
        }
    }

    internal override string EngineSummaryText()
    {
        try
        {
            var config = ReadEditor();
            int count = config.Phases.Count;
            return $"{count} cilindros en línea · {config.Cylinder.Geometry.DisplacementM3 * 1e6:F1} cm³ por cilindro · " +
                $"cárteres separados · {TwoStrokeDesktopOptions.Profile(config.Cylinder)}";
        }
        catch (ArgumentException) { return ""; }
    }

    internal override IReadOnlyList<VerificationRow> DescribeVerification()
    {
        ValidateInputState();
        var rows = new List<VerificationRow>();
        MultiTwoStrokeConfiguration? config = null;
        try { config = ReadEditor(); }
        catch (ArgumentException error)
        {
            rows.Add(new("Bloqueante", "Configuración no admisible", error.Message,
                () => { ShowEditorView(); EditorGroups.SelectedItem = "Motor y fases"; }));
        }
        if (config is not null)
        {
            rows.Add(new("Correcta", "Geometría por cilindro",
                $"{config.Cylinder.Geometry.DisplacementM3 * 1e6:F1} cm³ × {config.Phases.Count} cilindros · cárter separado por cilindro.",
                () => { ShowEditorView(); EditorGroups.SelectedItem = "Motor y fases"; }));
            rows.Add(new("Correcta", "Barrido y escape",
                TwoStrokeDesktopOptions.Profile(config.Cylinder) + ".",
                () => { ShowEditorView(); EditorGroups.SelectedItem = "Escape de expansión"; }));
            rows.Add(new("Requiere simulación", "Red gaseosa y búsqueda periódica",
                "La convergencia periódica de colectores compartidos solo se determina al simular; el detalle queda en Diagnósticos RPM."));
        }
        return rows;
    }

    internal override async Task<bool> OpenProjectFileAsync(string path)
    {
        if (!CanDiscard()) return false;
        await LoadProjectAsync(path);
        projectPath = null;
        dirty = true;
        UpdateTitle();
        return true;
    }

    private async Task Execute<T>(Func<CancellationToken, IProgress<string>, T> work, Action<T> show)
    {
        if (operation is not null) return;
        using var token = new CancellationTokenSource();
        operation = token;
        SetBusy(true);
        var progress = new Progress<string>(s =>
        {
            if (operation != token) return;
            M2Status.Text = s.StartsWith("norm=", StringComparison.Ordinal)
                ? "Buscando el régimen periódico de la red (detalle en Diagnósticos RPM)…"
                : s;
        });
        try { show(await Task.Run(() => work(token.Token, progress), token.Token)); }
        catch (OperationCanceledException) { M2Status.Text = "Cancelado. Se conservan los resultados anteriores."; }
        catch (Exception ex) when (Expected(ex)) { Message(ex); }
        finally { operation = null; SetBusy(false); Render(); }
    }

    private void SetBusy(bool active)
    {
        Commands.IsEnabled = Editor.IsEnabled = StudyCommands.IsEnabled = StudyEditor.IsEnabled = !active;
        M2Cancel.IsEnabled = active;
        Buttons();
    }

    private async void Run_Click(object sender, RoutedEventArgs e) => await RunEditor();
    private async void Resume_Click(object sender, RoutedEventArgs e)
    {
        if (curve is not { } previous || previous.Runs.FirstOrDefault(r => r.RestartState is not null)?.RestartState is not { } restart)
            return;
        try
        {
            var current = ReadEditor();
            var config = current with { Cylinder = TwoStrokeDesktopOptions.ForResume(current.Cylinder, restart.StepAttempts) };
            M2Status.Text = $"Reanudando {restart.Rpm} RPM desde EVO…";
            await Execute((token, _) => TwoStrokeSimulator.Resume(config, restart, cancellation: token), run =>
            {
                curve = new(config, previous.Runs.Select(r => r.Rpm == run.Rpm ? run : r).ToArray())
                    { Provenance = Dino2.Core.ResultProvenance.Capture(MultiTwoStrokeConfiguration.ModelId, config.Revision) };
                Populate(config);
                contrast = null;
                MarkModified();
                M2Status.Text = $"{run.Rpm} RPM · {State(run.Status)} · presupuesto {config.Cylinder.Numerics.MaximumStepAttempts:N0}.";
            });
        }
        catch (ArgumentException ex) { Message(ex); }
    }

    internal async Task RunEditor()
    {
        MultiTwoStrokeConfiguration c;
        try { c = ReadEditor(); }
        catch (ArgumentException ex) { Message(ex); return; }
        var a = original;
        var old = CurrentRevision(baseline) ? baseline : null;
        await Execute((token, progress) =>
        {
            var update = new Relay<MultiTwoStrokeRun>(r => progress.Report($"{r.Rpm} RPM · {State(r.Status)}"));
            var b = TwoStrokeSimulator.Sweep(c, progress: update, cancellation: token, activity: progress);
            var solved = a is null ? null : a == c ? b : old ?? TwoStrokeSimulator.Sweep(a, cancellation: token, activity: progress);
            return (b, solved);
        }, result =>
        {
            curve = result.b;
            baseline = result.solved;
            contrast = null;
            MarkModified();
            M2Status.Text = $"Cálculo terminado · {curve.Runs.Count(r => r.Point is not null)}/{curve.Runs.Count} RPM periódicas.";
            if (curve.Configuration.Cylinder.Numerics.BoundaryNotice() is { } notice) M2Status.Text += " " + notice;
        });
    }

    private sealed class Relay<T>(Action<T> report) : IProgress<T> { public void Report(T value) => report(value); }

    private void Cancel_Click(object sender, RoutedEventArgs e) => operation?.Cancel();
    private void Keep_Click(object sender, RoutedEventArgs e)
    {
        if (curve is null) return;
        original = curve.Configuration; baseline = curve; contrast = null; MarkModified();
        M2Status.Text = "Configuración conservada como A.";
        Render();
    }
    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmRemoveReference()) return;
        original = null; baseline = null; contrast = null; MarkModified();
        Render();
    }

    internal MultiTwoStrokeProject Snapshot() => new(ReadEditor(), original, curve, baseline, contrast, study);
    internal void Restore(MultiTwoStrokeProject project)
    {
        Populate(project.Current);
        original = project.Original; curve = project.Curve; baseline = project.Baseline; contrast = project.Contrast;
        RestoreStudy(project.Study);
        dirty = false;
        UpdateTitle();
        Render();
        M2Status.Text = "Proyecto 2T multicilíndrico abierto." +
            (curve is null ? "" : " " + Dino2.Core.ResultProvenance.Describe(curve.Provenance));
        if (project.Current.Cylinder.Numerics.BoundaryNotice() is { } notice) M2Status.Text += " " + notice;
        if (curve is not null && curve.Provenance?.NumericalRevision != project.Current.Revision)
            M2Status.Text += " Recalculá antes de interpretar la curva histórica.";
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        string? file = OpenProject();
        if (file is null || !CanDiscard()) return;
        await LoadProjectAsync(file);
    }
    internal Task LoadProjectAsync(string file) => Execute((_, _) => TwoStrokeFiles.LoadMulti(file), project =>
    {
        projectPath = Path.GetFullPath(file);
        Restore(project);
        ClearRecovery();
    });
    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        string? file = OpenProject();
        if (file is null || !CanDiscard()) return;
        FiringPhases layout;
        try { layout = ReadPhases(); }
        catch (ArgumentException ex) { Message(ex); return; }
        await Execute((_, _) => TwoStrokeFiles.Load(file).Current, c =>
        {
            var config = new MultiTwoStrokeConfiguration(c, layout);
            config.Validate();
            Restore(new(config));
            MarkModified();
            M2Status.Text = "Motor importado con admisión y escape independientes.";
        });
    }
    private string? OpenProject()
    {
        var dialog = new OpenFileDialog { Filter = "Proyecto 2T (*.json)|*.json" };
        return dialog.ShowDialog(DialogOwner) == true ? dialog.FileName : null;
    }
    private void MarkModified()
    {
        dirty = true;
        UpdateTitle();
    }

    private void UpdateTitle() => Title = "Dino2 · Multicilíndrico 2T · " +
        (projectPath is null ? "Sin nombre" : Path.GetFileName(projectPath)) + (dirty ? " *" : "");

    private bool ConfirmRemoveReference() => original is not null &&
        MessageBox.Show(DialogOwner, "¿Quitar la referencia A del proyecto?", "Referencia A",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (!CanDiscard()) return;
        projectPath = null;
        Restore(new(TwoStrokeDesktopOptions.NewNetwork()));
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
                var dialog = new SaveFileDialog { Filter = "Proyecto Multicilíndrico 2T (*.json)|*.json", FileName = "motor-multicilindrico-2t.json" };
                if (dialog.ShowDialog(DialogOwner) != true) return false;
                path = dialog.FileName;
            }
            TwoStrokeFiles.SaveMulti(path, project);
            projectPath = Path.GetFullPath(path);
            dirty = false;
            UpdateTitle();
            ClearRecovery(explicitSave: true);
            M2Status.Text = "Proyecto guardado.";
            return true;
        }
        catch (Exception ex) when (Expected(ex)) { Message(ex); return false; }
    }

    private void Export(string name, Action<string> write)
    {
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = name + ".csv" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try { write(dialog.FileName); M2Status.Text = "CSV exportado."; }
        catch (Exception ex) when (Expected(ex)) { Message(ex); }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if ((curve ?? baseline) is { } result) Export("2t-multicilindrico", path => TwoStrokeFiles.ExportMulti(path, result));
    }
    private void Trace_Click(object sender, RoutedEventArgs e)
    {
        if (CycleCurve is { } result && CycleRpm.SelectedItem is int rpm)
            Export("2t-multicilindrico-ciclo", path => TwoStrokeFiles.ExportMultiCycle(path, result, rpm));
    }
    private void Cylinders_Click(object sender, RoutedEventArgs e)
    {
        if (CycleCurve is { } result) Export("2t-cilindros", path => TwoStrokeFiles.ExportMultiCylinders(path, result));
    }
    private void ExportAB_Click(object sender, RoutedEventArgs e)
    {
        if (baseline is { } a && curve is { } b)
            if (TwoStrokeFiles.CanCompare(a, b))
                Export("2t-multicilindrico-ab", path => TwoStrokeFiles.ExportMultiComparison(path, a, b, contrast));
    }

    private static bool Expected(Exception ex) => ex is ArgumentException or ArithmeticException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException;
    private void Message(Exception ex) => M2Status.Text = "No se completó. " + ex.Message;
}
