using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

public partial class TwoStrokeWindow
{
    internal sealed record Field(string Group, string Label, Func<TwoStrokeConfiguration, double> Read,
        Func<TwoStrokeConfiguration, double, TwoStrokeConfiguration> Set);

    private readonly Dictionary<string, TechnicalReference> parameterReferences = [];
    private readonly Dictionary<string, FrameworkElement> editorViews = [];
    private readonly List<FrameworkElement> advancedElements = [];

    private static bool IsAdvancedField(string label) =>
        label.Contains("Rugosidad") || label.Contains("Pared de") || label.Contains("Capacidad lineal") ||
        label.Contains("Conductancia") || label.Contains("Longitud de trabajo") || label.Contains("jet") ||
        label.Contains("Acceso relativo") || label.StartsWith("FMEP") || label.Contains("Arrastre con aire");

    private static readonly Dictionary<string, string> FieldHelp = new()
    {
        ["Diámetro cilindro"] = "Diámetro interior del cilindro [mm]. Junto con la carrera determina la cilindrada (ver resumen).",
        ["Carrera"] = "Carrera del pistón entre PMS y PMI [mm].",
        ["Biela"] = "Longitud entre centros de biela [mm]; influye en la cinemática y en el volumen de cárter.",
        ["Compresión geométrica"] = "Relación de compresión geométrica (sin unidades). La atrapada y la primaria se muestran en el resumen.",
        ["RPM inicio"] = "Régimen inicial del barrido [rpm]. Entero.",
        ["RPM fin"] = "Régimen final del barrido, incluido si lo alcanza el paso [rpm]. Entero.",
        ["RPM paso"] = "Paso entre regímenes del barrido [rpm]. Entero positivo.",
        ["Relación aire/combustible"] = "Relación aire/combustible de la mezcla [kg/kg]. Mezclas ricas pueden quedar fuera del dominio del modelo de oxidación parcial (ver Verificar).",
        ["Avance"] = "Avance de encendido [° antes del PMS de combustión].",
        ["Techo de transfers"] = "Techo de la lumbrera de transfer medido desde el PMS [mm].",
        ["Techo de escape"] = "Techo de la lumbrera de escape medido desde el PMS [mm].",
        ["Cd de transfers"] = "Coeficiente de descarga de los transfers (adimensional, típicamente 0–1).",
        ["Cd de escape"] = "Coeficiente de descarga de la lumbrera de escape (adimensional, típicamente 0–1).",
        ["Cd de láminas"] = "Coeficiente de descarga de la admisión por láminas (adimensional, típicamente 0–1).",
        ["Diámetro del colector"] = "Diámetro de entrada de la cámara de expansión [mm].",
        ["Presión admisión"] = "Presión absoluta del depósito de admisión [kPa abs]. Sin sobrealimentación, suele estar cerca de la atmosférica.",
        ["Temperatura admisión"] = "Temperatura del depósito de admisión [K].",
        ["Tipo de compresor"] = "0 atmosférico o prescrito, 1 Roots, 2 tornillo, 3 centrífugo, 4 turbo medio, 5 turbo medio con compresor Roots de barrido.",
    };

    private static string? HelpFor(string label)
    {
        foreach (var (key, text) in FieldHelp)
            if (label.StartsWith(key, StringComparison.Ordinal)) return text;
        return null;
    }

    internal override void ApplyDisplayMode(bool advanced)
    {
        if (editorViews.Count == 0) return;
        string? selected = ParametersGroup.SelectedItem as string;
        var visible = editorViews.Keys.Where(group => advanced || group != "Resolución numérica").ToList();
        ParametersGroup.ItemsSource = visible;
        foreach (var element in advancedElements) element.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;
        if (ModeHint is not null)
            ModeHint.Text = advanced ? "" :
                "Modo Básico: la resolución numérica y los parámetros avanzados de cada sección están plegados (sin cambiar valores). " +
                "Buscá cualquier parámetro con el buscador del árbol o activá Modo Avanzado en el menú Editar.";
        ParametersGroup.SelectedItem = selected is not null && visible.Contains(selected) ? selected : visible.FirstOrDefault();
    }

    private void BuildEditor()
    {
        var tabs = new Dictionary<string, StackPanel>();
        StackPanel Group(string name)
        {
            if (tabs.TryGetValue(name, out var panel)) return panel;
            panel = new StackPanel { Margin = new Thickness(10, 1, 10, 10) };
            tabs.Add(name, panel);
            return panel;
        }

        var controls = new Dictionary<string, Control>();
        {
            var panel = Group("Combustión y pérdidas");
            combustionModel = new ComboBox
            {
                ItemsSource = new[] { "Wiebe prescrita · 1.9", "Galindo 2011 global · empírica" },
                Margin = new Thickness(0, 2, 0, 2)
            };
            AutomationProperties.SetName(combustionModel, "Modelo de combustión 2T");
            panel.Children.Add(new Label { Content = "Modelo de combustión 2T", Target = combustionModel,
                Padding = new Thickness(0, 6, 0, 3) });
            panel.Children.Add(combustionModel);
            combustionModel.SelectionChanged += (_, _) =>
            {
                if (populating) return;
                if (combustionModel.SelectedIndex == 1)
                {
                    template = template with { Combustion = template.Combustion with { Wiebe = null, DurationDeg = null } };
                    foreach (var (field, input) in inputs.Where(pair => pair.Key.Label.StartsWith("Duración Wiebe [°]", StringComparison.Ordinal)))
                        input.Text = "0";
                }
                Edited();
            };
            controls.Add("Modelo de combustión 2T", combustionModel);
        }
        {
            var panel = Group("Lumbreras y transfers");
            scavengingModel = new ComboBox { ItemsSource = ScavengingLabels, Margin = new Thickness(0, 2, 0, 2) };
            AutomationProperties.SetName(scavengingModel, "Modelo de barrido");
            panel.Children.Add(new Label { Content = "Modelo de barrido", Target = scavengingModel, Padding = new Thickness(0, 6, 0, 3) });
            panel.Children.Add(scavengingModel);
            scavengingModel.SelectionChanged += (_, _) =>
            {
                if (populating) return;
                string code = ScavengingCodes[Math.Clamp(scavengingModel.SelectedIndex, 0, ScavengingCodes.Length - 1)];
                if ((code == "custom" || code == "geometrico") && template.CustomBlairProfile is null)
                {
                    scavengingModel.SelectedIndex = Array.IndexOf(ScavengingCodes, ScavengingCodeFor(template));
                    scavengingHelp.Text = "Todavía no hay un perfil " + (code == "custom" ? "personalizado" : "geométrico") +
                        " cargado: definilo en Herramientas de diseño u Opciones científicas y volvé a elegirlo.";
                    return;
                }
                UpdateScavengingHelp();
                Edited();
            };
            scavengingExtraction = new ComboBox
            {
                ItemsSource = new[] { "Homogénea por zona (predeterminada)", "Por volumen", "JetReach multicara · experimental" },
                Margin = new Thickness(0, 2, 0, 2)
            };
            AutomationProperties.SetName(scavengingExtraction, "Extracción Blair");
            panel.Children.Add(new Label { Content = "Extracción Blair", Target = scavengingExtraction, Padding = new Thickness(0, 6, 0, 3) });
            panel.Children.Add(scavengingExtraction);
            scavengingExtraction.SelectionChanged += (_, _) => { if (!populating) { UpdateScavengingHelp(); Edited(); } };
            scavengingHelp = new TextBlock { TextWrapping = TextWrapping.Wrap, Style = (Style)FindResource("Dino2.Muted"), Margin = new Thickness(0, 2, 0, 8) };
            AutomationProperties.SetName(scavengingHelp, "Ayuda del modelo de barrido");
            panel.Children.Add(scavengingHelp);
            controls.Add("Modelo de barrido", scavengingModel);
            controls.Add("Extracción Blair", scavengingExtraction);
        }
        foreach (var field in DefineFields())
        {
            string label = field.Label;
            var input = new TextBox();
            var (editor, target) = ParameterControl.Build(label, input);
            string displayLabel = ParameterControl.Label(label);
            AutomationProperties.SetName(input, displayLabel);
            controls.Add(label, target);
            var panel = Group(field.Group);
            var labelControl = new Label { Content = displayLabel, Target = target, Padding = new Thickness(0, 6, 0, 3) };
            panel.Children.Add(labelControl);
            panel.Children.Add(editor);
            panel.Children.Add(FieldValidation.ErrorLabel(input));
            input.ToolTip = HelpFor(displayLabel);
            if (IsAdvancedField(label))
            {
                advancedElements.Add(labelControl);
                advancedElements.Add(editor);
            }
            inputs.Add(field, input);
            FieldValidation.Attach(input, FieldValidation.Flexible);
            input.TextChanged += (_, _) => Edited();
        }

        equilibrium = new CheckBox { Content = "Equilibrio UV en tramo cerrado", Margin = new Thickness(0, 8, 0, 8) };
        equilibrium.Checked += (_, _) => Edited();
        equilibrium.Unchecked += (_, _) => Edited();
        Group("Combustión y pérdidas").Children.Add(equilibrium);

        dynamicReed = new CheckBox { Content = "Activar lámina dinámica modal con contacto", Margin = new Thickness(0, 8, 0, 8) };
        dynamicReed.Checked += (_, _) => Edited();
        dynamicReed.Unchecked += (_, _) => Edited();
        Group("Cárter, láminas y admisión").Children.Add(dynamicReed);
        advancedElements.Add(dynamicReed);
        foreach (string label in new[] { "Longitud modal [mm]", "Ancho modal [mm]", "Espesor modal [mm]",
                     "Densidad modal [kg/m³]", "Módulo de Young [GPa]", "Amortiguamiento modal ζ",
                     "Tope de alzada [mm]", "Área efectiva de presión [mm²]" })
        {
            var input = new TextBox();
            AutomationProperties.SetName(input, label);
            var leafLabel = new Label { Content = label, Target = input, Padding = new Thickness(0, 4, 0, 2) };
            Group("Cárter, láminas y admisión").Children.Add(leafLabel);
            Group("Cárter, láminas y admisión").Children.Add(input);
            advancedElements.Add(leafLabel);
            advancedElements.Add(input);
            reedLeafInputs.Add(label, input);
            input.TextChanged += (_, _) => Edited();
        }

        scheme = new ComboBox { ItemsSource = Enum.GetValues<DuctScheme>() };
        scheme.ItemTemplate = new DataTemplate(typeof(ComboBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(TextBlock)) };
        scheme.ItemTemplate.VisualTree.SetBinding(TextBlock.TextProperty, new Binding(".") { Converter = new EnumHumanLabelConverter() });
        AutomationProperties.SetName(scheme, "Esquema de conductos");
        Group("Resolución numérica").Children.Add(new Label { Content = "Esquema de conductos", Target = scheme });
        Group("Resolución numérica").Children.Add(scheme);
        scheme.SelectionChanged += (_, _) => Edited();

        void SectionButton(string group, string text, Action action)
        {
            var button = new Button { Content = text, Margin = new Thickness(0, 8, 0, 2), HorizontalAlignment = HorizontalAlignment.Stretch };
            button.Click += (_, _) => action();
            Group(group).Children.Add(button);
        }
        SectionButton("Lumbreras y transfers", "Editar transfers independientes 1D…", () => EditTransferFaces_Click(this, new RoutedEventArgs()));
        SectionButton("Lumbreras y transfers", "Diseñar lumbreras en Herramientas…", () => OpenDesignTools(0));
        SectionButton("Escape de expansión", "Escape avanzado: auxiliares, boost y válvula…", () => OpenDesignTools(4));
        SectionButton("Combustión y pérdidas", "Indicador de detonación y barrido avanzado…", () => OpenDesignTools(4));
        SectionButton("Cárter, láminas y admisión", "Diseñar admisión (láminas, disco, pistón)…", () => OpenDesignTools(3));

        foreach (var (label, field) in reedLeafInputs) controls.Add(label, field);
        const string modal = "Lámina modal";
        const string schemeKey = "Esquema de conductos";
        controls.Add(modal, dynamicReed);
        controls.Add(schemeKey, scheme);
        AutomationProperties.SetName(dynamicReed, modal);
        var groups = inputs.Keys.ToDictionary(field => field.Label, field => field.Group);
        foreach (var label in reedLeafInputs.Keys.Append(modal)) groups.Add(label, "Cárter, láminas y admisión");
        groups.Add(schemeKey, "Resolución numérica");
        void Focus(string key)
        {
            if (!UxPreferences.Current.AdvancedMode && groups[key] == "Resolución numérica")
            {
                UxPreferences.Current.SetAdvancedMode(true);
                ApplyDisplayMode(true);
            }
            ParametersGroup.SelectedItem = groups[key];
            ParametersContent.UpdateLayout();
            ParameterReference.Focus(controls[key]);
        }
        var views = tabs.ToDictionary(item => item.Key, item =>
        {
            var (id, header) = TwoStrokeReferenceFigures.Sections[item.Key];
            var view = new TechnicalReference(id, header, key => controls[key], Focus);
            parameterReferences.Add(item.Key, view);
            return new ScrollViewer
            {
                Content = FourStrokeWindow.LayoutReference(item.Value, view, visualFirst: false),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
        });
        foreach (var (key, view) in views) editorViews.Add(key, view);
        ParametersGroup.ItemsSource = views.Keys;
        ParametersGroup.SelectionChanged += (_, _) =>
        {
            if (ParametersGroup.SelectedItem is string name)
            {
                ParametersContent.Content = views[name];
                RefreshParameterReference();
            }
        };
        ParametersGroup.SelectedIndex = 0;
        ApplyDisplayMode(UxPreferences.Current.AdvancedMode);
    }

    private void RefreshParameterReference(TwoStrokeConfiguration? configuration = null, bool alreadyValidated = false)
    {
        if (ParametersGroup.SelectedItem is not string group || !parameterReferences.TryGetValue(group, out var view)) return;
        string? error = null;
        if (!alreadyValidated)
        {
            try { configuration = CurrentConfiguration(); }
            catch (ArgumentException ex) { error = ex.Message; }
        }
        TwoStrokeReferenceFigures.Draw(group, view, configuration, error);
    }

    internal static IReadOnlyList<Field> DefineFields()
    {
        var fields = new List<Field>();
        void Add(string group, string label, Func<TwoStrokeConfiguration, double> read,
            Func<TwoStrokeConfiguration, double, TwoStrokeConfiguration> set) => fields.Add(new(group, label, read, set));
        const string engine = "Motor y regímenes", combustion = "Combustión y pérdidas", reed = "Cárter, láminas y admisión",
            ports = "Lumbreras y transfers", exhaust = "Escape de expansión", numerics = "Resolución numérica";
        static int Integer(double value) => Math.Truncate(value) == value && value >= 0 && value <= int.MaxValue
            ? (int)value : throw new ArgumentException("Usá un número entero positivo.");
        Add(engine, "Diámetro cilindro [mm]", c => c.Geometry.BoreM * 1000, (c,v) => c with { Geometry = c.Geometry with { BoreM = v / 1000 } });
        Add(engine, "Carrera [mm]", c => c.Geometry.StrokeM * 1000, (c,v) => c with { Geometry = c.Geometry with { StrokeM = v / 1000 } });
        Add(engine, "Biela [mm]", c => c.Geometry.RodLengthM * 1000, (c,v) => c with { Geometry = c.Geometry with { RodLengthM = v / 1000 } });
        Add(engine, "RPM inicio", c => c.Speeds.Start, (c,v) => c with { Speeds = c.Speeds with { Start = Integer(v) } });
        Add(engine, "RPM fin", c => c.Speeds.End, (c,v) => c with { Speeds = c.Speeds with { End = Integer(v) } });
        Add(engine, "RPM paso", c => c.Speeds.Step, (c,v) => c with { Speeds = c.Speeds with { Step = Integer(v) } });
        foreach (var spec in TwoStrokeParameters.All.Where(p => p.Id < TwoStrokeParameter.TransferLength1))
        {
            string group = spec.Id switch
            {
                TwoStrokeParameter.Compression => engine,
                TwoStrokeParameter.SparkAdvance => combustion,
                >= TwoStrokeParameter.TransferRoof and <= TwoStrokeParameter.ExhaustThroat => ports,
                >= TwoStrokeParameter.HeaderLength => exhaust,
                _ => reed
            };
            Add(group, spec.ToString(), spec.Read, spec.Set);
        }

        Add(reed, "Presión admisión [kPa abs]", c => c.Intake.PressurePa / 1000, (c,v) => c with { Intake = c.Intake with { PressurePa = v * 1000 } });
        Add(reed, "Temperatura admisión [K]", c => c.Intake.TemperatureK, (c,v) => c with { Intake = c.Intake with { TemperatureK = v } });
        Add(reed, "Diámetro admisión lado depósito [mm]", c => c.IntakeDuct.ReservoirDiameterM * 1000, (c,v) => c with { IntakeDuct = c.IntakeDuct with { ReservoirDiameterM = v / 1000 } });
        Add(reed, "Garganta de láminas [mm²]", c => c.Reed.ThroatM2 * 1e6, (c,v) => c with { Reed = c.Reed with { ThroatM2 = v / 1e6 } });
        Add(reed, "Perímetro de láminas [mm]", c => c.Reed.PerimeterM * 1000, (c,v) => c with { Reed = c.Reed with { PerimeterM = v / 1000 } });
        Add(reed, "Cd de láminas", c => c.Reed.Cd, (c,v) => c with { Reed = c.Reed with { Cd = v } });
        Add(ports, "Cd de transfers", c => c.Transfer.Cd, (c,v) => c with { Transfer = c.Transfer with { Cd = v } });
        Add(ports, "Cd de escape", c => c.Exhaust.Cd, (c,v) => c with { Exhaust = c.Exhaust with { Cd = v } });
        Add(ports, "Extracción relativa de fresca [1 = mezcla]", c => c.FreshExtractionRatio, (c,v) => c with { FreshExtractionRatio = v });
        Add(exhaust, "Diámetro del colector [mm]", c => c.Expansion.InletDiameterM * 1000, (c,v) => c with { Expansion = c.Expansion with { InletDiameterM = v / 1000 } });
        Add(exhaust, "Presión salida [kPa abs]", c => c.Tail.PressurePa / 1000, (c,v) => c with { Tail = c.Tail with { PressurePa = v * 1000 } });
        Add(exhaust, "Temperatura salida [K]", c => c.Tail.TemperatureK, (c,v) => c with { Tail = c.Tail with { TemperatureK = v } });
        Add(combustion, "Relación aire/combustible [kg/kg]", c => c.Combustion.AirFuelRatio, (c,v) => c with { Combustion = c.Combustion with { AirFuelRatio = v } });
        Add(combustion, "Demora de encendido [ms]", c => c.Combustion.DelayS * 1000, (c,v) => c with { Combustion = c.Combustion with { DelayS = v / 1000 } });
        Add(combustion, "Duración Wiebe [ms]", c => c.Combustion.DurationS * 1000, (c,v) => c with { Combustion = c.Combustion with { DurationS = v / 1000 } });
        Add(combustion, "Duración Wiebe [°] · 0 usa ms", c => c.Combustion.DurationDeg ?? 0,
            (c,v) => c with { Combustion = c.Combustion with { DurationDeg = v == 0 ? null : v } });
        Add(combustion, "Fracción de mezcla reactiva quemada", c => c.Combustion.BurnFraction, (c,v) => c with { Combustion = c.Combustion with { BurnFraction = v } });
        Add(combustion, "Exponente Wiebe", c => c.Combustion.WiebeExponent, (c,v) => c with { Combustion = c.Combustion with { WiebeExponent = v } });
        Add(combustion, "Temperatura de pared [K]", c => c.Thermal.WallTemperatureK, (c,v) => c with { Thermal = c.Thermal with { WallTemperatureK = v } });
        Add(combustion, "Multiplicador Hohenberg", c => c.Thermal.HohenbergMultiplier, (c,v) => c with { Thermal = c.Thermal with { HohenbergMultiplier = v } });
        Add(combustion, "FMEP constante [kPa]", c => c.Friction.ConstantPa / 1000, (c,v) => c with { Friction = c.Friction with { ConstantPa = v * 1000 } });
        Add(combustion, "FMEP factor presión máxima", c => c.Friction.PeakPressureFactor, (c,v) => c with { Friction = c.Friction with { PeakPressureFactor = v } });
        Add(combustion, "FMEP lineal [Pa/(m/s)]", c => c.Friction.SpeedPaPerMPerS, (c,v) => c with { Friction = c.Friction with { SpeedPaPerMPerS = v } });
        Add(combustion, "FMEP cuadrático [Pa/(m/s)²]", c => c.Friction.SpeedSquaredPaPerM2PerS2, (c,v) => c with { Friction = c.Friction with { SpeedSquaredPaPerM2PerS2 = v } });
        Add(numerics, "Celdas admisión", c => c.IntakeDuct.Cells, (c,v) => c with { IntakeDuct = c.IntakeDuct with { Cells = Integer(v) } });
        Add(numerics, "Celdas escape", c => c.Expansion.Cells, (c,v) => c with { Expansion = c.Expansion with { Cells = Integer(v) } });
        Add(numerics, "Paso máximo [°]", c => c.Numerics.MaximumStepDeg, (c,v) => c with { Numerics = c.Numerics with { MaximumStepDeg = v } });
        Add(numerics, "CFL", c => c.Numerics.Courant, (c,v) => c with { Numerics = c.Numerics with { Courant = v } });
        Add(numerics, TwoStrokeReferenceFigures.CouplingField, c => (int)c.Numerics.Exterior,
            (c,v) => c with { Numerics = c.Numerics with { Exterior = (ExteriorBoundary)Integer(v) } });
        Add(numerics, "Boca de admisión · −1 hereda · 1 presión · 0 legacy", c => (int?)c.Numerics.IntakeMouth ?? -1,
            (c,v) => c with { Numerics = c.Numerics with { IntakeMouth = Mouth(v) } });
        Add(numerics, "Boca de escape · −1 hereda · 1 presión · 0 legacy", c => (int?)c.Numerics.ExhaustMouth ?? -1,
            (c,v) => c with { Numerics = c.Numerics with { ExhaustMouth = Mouth(v) } });
        static ExteriorBoundary? Mouth(double value) => value == -1 ? null : (ExteriorBoundary)Integer(value);
        Add(numerics, "Área contraída / área de boca de admisión · 0 desactiva", c => c.Numerics.IntakeEntranceAreaRatio ?? 0,
            (c,v) => c with { Numerics = c.Numerics with { IntakeEntranceAreaRatio = v == 0 ? null : v } });
        Add(numerics, "Área contraída / área de boca de escape · 0 desactiva", c => c.Numerics.ExhaustEntranceAreaRatio ?? 0,
            (c,v) => c with { Numerics = c.Numerics with { ExhaustEntranceAreaRatio = v == 0 ? null : v } });
        static DuctWall? WallRoughness(DuctWall? wall, double value) => value == -1 ? null :
            new(value / 1e6, wall?.TemperatureK) { ThermalCapacity = wall?.ThermalCapacity };
        static DuctWall? WallTemperature(DuctWall? wall, double value) => value == 0 && wall is null ? null :
            new(wall?.RoughnessM ?? 0, value == 0 ? null : value) { ThermalCapacity = wall?.ThermalCapacity };
        static DuctWall? WallCapacity(DuctWall? wall, double value) => wall is null && value == 0 ? null :
            (wall ?? new DuctWall(0, null)) with
            { ThermalCapacity = value == 0 ? null : new(value, wall?.ThermalCapacity?.AmbientConductanceWPerMK ?? 0) };
        static DuctWall? WallConductance(DuctWall? wall, double value)
        {
            if (wall?.ThermalCapacity is { } thermal)
                return wall with { ThermalCapacity = thermal with { AmbientConductanceWPerMK = value } };
            if (value != 0) throw new ArgumentException("La conductancia de pared requiere capacidad térmica positiva.");
            return wall;
        }
        Add(reed, "Rugosidad de admisión [µm] · −1 omite pared", c => c.IntakeDuct.Wall is { } w ? w.RoughnessM * 1e6 : -1,
            (c,v) => c with { IntakeDuct = c.IntakeDuct with { Wall = WallRoughness(c.IntakeDuct.Wall, v) } });
        Add(reed, "Pared de admisión [K] · 0 adiabática", c => c.IntakeDuct.Wall?.TemperatureK ?? 0,
            (c,v) => c with { IntakeDuct = c.IntakeDuct with { Wall = WallTemperature(c.IntakeDuct.Wall, v) } });
        Add(reed, "Capacidad lineal de pared de admisión [J/(m·K)] · 0 fija",
            c => c.IntakeDuct.Wall?.ThermalCapacity?.HeatCapacityJPerMK ?? 0,
            (c,v) => c with { IntakeDuct = c.IntakeDuct with { Wall = WallCapacity(c.IntakeDuct.Wall, v) } });
        Add(reed, "Conductancia lineal al ambiente de admisión [W/(m·K)]",
            c => c.IntakeDuct.Wall?.ThermalCapacity?.AmbientConductanceWPerMK ?? 0,
            (c,v) => c with { IntakeDuct = c.IntakeDuct with { Wall = WallConductance(c.IntakeDuct.Wall, v) } });
        Add(reed, "Longitud de trabajo de lámina [mm] · 0 celda terminal",
            c => c.ReedWorkLengthM * 1000, (c,v) => c with { ReedWorkLengthM = v / 1000 });
        Add(exhaust, "Rugosidad de expansión [µm] · −1 omite pared", c => c.Expansion.Wall is { } w ? w.RoughnessM * 1e6 : -1,
            (c,v) => c with { Expansion = c.Expansion with { Wall = WallRoughness(c.Expansion.Wall, v) } });
        Add(exhaust, "Pared de expansión [K] · 0 adiabática", c => c.Expansion.Wall?.TemperatureK ?? 0,
            (c,v) => c with { Expansion = c.Expansion with { Wall = WallTemperature(c.Expansion.Wall, v) } });
        Add(exhaust, "Capacidad lineal de pared de expansión [J/(m·K)] · 0 fija",
            c => c.Expansion.Wall?.ThermalCapacity?.HeatCapacityJPerMK ?? 0,
            (c,v) => c with { Expansion = c.Expansion with { Wall = WallCapacity(c.Expansion.Wall, v) } });
        Add(exhaust, "Conductancia lineal al ambiente de expansión [W/(m·K)]",
            c => c.Expansion.Wall?.ThermalCapacity?.AmbientConductanceWPerMK ?? 0,
            (c,v) => c with { Expansion = c.Expansion with { Wall = WallConductance(c.Expansion.Wall, v) } });
        Add(numerics, "Tolerancia periódica", c => c.Numerics.PeriodicTolerance, (c,v) => c with { Numerics = c.Numerics with { PeriodicTolerance = v } });
        Add(combustion, "Mezcla jet–masa [ms] · 0 homogéneo", c => (c.Scavenging?.JetMixingTimeS ?? 0) * 1000,
            (c,v) => c with { Scavenging = v == 0 ? null : new TwoStrokeScavenging(v / 1000)
                { ExhaustJetAccess = c.Scavenging?.ExhaustJetAccess ?? 0 } });
        Add(combustion, "Acceso relativo del jet al escape", c => c.Scavenging?.ExhaustJetAccess ?? 0,
            (c,v) => c.Scavenging is { } zones ? c with { Scavenging = zones with { ExhaustJetAccess = v } } :
                v == 0 ? c : throw new ArgumentException("El acceso del jet requiere el barrido jet–masa."));
        Add(numerics, "Ciclos máximos", c => c.Numerics.MaximumCycles, (c,v) => c with { Numerics = c.Numerics with { MaximumCycles = Integer(v) } });
        Add(numerics, "Presupuesto máximo de intentos de paso", c => c.Numerics.EffectiveMaximumStepAttempts,
            (c,v) => c with { Numerics = c.Numerics with { MaximumStepAttempts = checked((long)Integer(v)) } });
        Add(numerics, "Política de mapas Cd (0 exploratoria, 1 certificada)", c => (int)c.Numerics.CdPolicy,
            (c,v) => c with { Numerics = c.Numerics with { CdPolicy = (CdMapPolicy)Integer(v) } });
        Add(numerics, "Carga radiativa de escape (0 no, 1 sí)", c => c.Numerics.RadiatingExhaust ? 1 : 0,
            (c,v) => c with { Numerics = c.Numerics with { RadiatingExhaust = Integer(v) != 0 } });
        Add(combustion, "Arrastre con aire seco (0 no, 1 sí)", c => c.DryMotoring ? 1 : 0,
            (c,v) => c with { DryMotoring = Integer(v) != 0 });
        Add(numerics, "Boca embridada (0 libre, 1 embridada)", c => c.Numerics.RadiationFlanged ? 1 : 0,
            (c,v) => c with { Numerics = c.Numerics with { RadiationFlanged = Integer(v) != 0 } });
        const string boost = "Sobrealimentación";
        Add(boost, "Tipo de compresor (0–5)",
            c => c.Turbocharging is not null ? (c.Supercharging is null ? 4 : 5) : c.Supercharging?.Compressor.Kind switch
            {
                GasLinkComponentKind.CompressorRoots => 1,
                GasLinkComponentKind.CompressorScrew => 2,
                GasLinkComponentKind.CompressorCentrifugal => 3,
                _ => 0
            },
            (c, v) => SetSuperKind2T(c, Integer(v)));
        Add(boost, "Relación de transmisión del compresor",
            c => c.Supercharging?.Compressor.DriveRatio ?? 2,
            (c, v) => c.Supercharging is null ? c : c with { Supercharging = c.Supercharging with { Compressor = c.Supercharging.Compressor with { DriveRatio = v } } });
        Add(boost, "Cilindrada del compresor [L/rev]",
            c => c.Supercharging?.Compressor.DisplacementM3PerRev * 1000 ?? .06,
            (c, v) => c.Supercharging is null ? c : c with { Supercharging = c.Supercharging with { Compressor = c.Supercharging.Compressor with { DisplacementM3PerRev = v / 1000 } } });
        Add(boost, "Fuga equivalente Cd·A [mm²]",
            c => c.Supercharging?.Compressor.EffectiveLeakageAreaM2 * 1e6 ?? 2,
            (c, v) => c.Supercharging is null ? c : c with { Supercharging = c.Supercharging with { Compressor = c.Supercharging.Compressor with { EffectiveLeakageAreaM2 = v / 1e6 } } });
        Add(boost, "Relación volumétrica interna Vi (tornillo)",
            c => c.Supercharging?.Compressor.BuiltInVolumeRatio is > 0 ? c.Supercharging.Compressor.BuiltInVolumeRatio : 2.6,
            (c, v) => c.Supercharging is null ? c : c with { Supercharging = c.Supercharging with { Compressor = c.Supercharging.Compressor with { BuiltInVolumeRatio = v } } });
        Add(boost, "Rendimiento mecánico del compresor",
            c => c.Supercharging?.Compressor.MechanicalEfficiency ?? .95,
            (c, v) => c.Supercharging is null ? c : c with { Supercharging = c.Supercharging with { Compressor = c.Supercharging.Compressor with { MechanicalEfficiency = v } } });
        Add(boost, "Efectividad del intercooler · 0 sin intercooler",
            c => c.Supercharging?.Intercooler?.Effectiveness ?? 0,
            (c, v) => SetSuperIntercooler2T(c, v));
        Add(boost, "Temperatura del refrigerante [K]",
            c => c.Supercharging?.Intercooler?.CoolantTemperatureK ?? 300,
            (c, v) => c.Supercharging?.Intercooler is null ? c : c with
            { Supercharging = c.Supercharging with { Intercooler = c.Supercharging.Intercooler with { CoolantTemperatureK = v } } });
        void TurboField(string label, Func<TwoStrokeTurbocharging, double> read,
            Func<TwoStrokeTurbocharging, double, TwoStrokeTurbocharging> write) =>
            Add(boost, label, c => read(c.Turbocharging ?? DefaultTurbo2T), (c, v) => c.Turbocharging is { } turbo
                ? c with { Turbocharging = write(turbo, v) } : c);
        TurboField("Turbo · régimen inicial [RPM]", t => t.Shaft.InitialSpeedRpm,
            (t, v) => t with { Shaft = t.Shaft with { InitialSpeedRpm = v } });
        TurboField("Turbo · régimen máximo [RPM]", t => t.Shaft.MaximumSpeedRpm,
            (t, v) => t with { Shaft = t.Shaft with { MaximumSpeedRpm = v } });
        TurboField("Turbo · pérdidas de cojinete [N·m]", t => t.Shaft.BearingLossTorqueNm,
            (t, v) => t with { Shaft = t.Shaft with { BearingLossTorqueNm = v } });
        TurboField("Turbo Roots · cilindrada [cm³/rev]", t => t.Compressor.DisplacementM3PerRev * 1e6,
            (t, v) => t.Compressor.Kind == GasLinkComponentKind.CompressorRoots
                ? t with { Compressor = t.Compressor with { DisplacementM3PerRev = v / 1e6 } } : t);
        TurboField("Turbina · área [mm²]", t => t.Turbine.TurbineEffectiveAreaM2 * 1e6,
            (t, v) => t with { Turbine = t.Turbine with { TurbineEffectiveAreaM2 = v / 1e6 } });
        TurboField("Turbina · rendimiento isentrópico", t => t.Turbine.TurbineTotalToTotalEfficiency,
            (t, v) => t with { Turbine = t.Turbine with { TurbineTotalToTotalEfficiency = v } });
        TurboField("Wastegate · apertura fija", t => t.Wastegate?.FixedFraction ?? 0,
            (t, v) => t with { Wastegate = (t.Wastegate ?? DefaultTurbo2T.Wastegate!) with
                { OpeningMode = BypassOpeningMode.Fixed, FixedFraction = v } });
        TurboField("Turbo · semilla de presión de admisión [relación]", t => t.InitialIntakePressureRatio,
            (t, v) => t with { InitialIntakePressureRatio = v });
        TurboField("Turbo · semilla de contrapresión [relación]", t => t.InitialExhaustPressureRatio,
            (t, v) => t with { InitialExhaustPressureRatio = v });
        TurboField("Turbo · semilla de temperatura de escape [K]", t => t.InitialCollectorTemperatureK,
            (t, v) => t with { InitialCollectorTemperatureK = v });
        return fields;
    }

    private static readonly TwoStrokeTurbocharging DefaultTurbo2T = new(
        new("turbo-2t", .00002, .0005, 32000, 150000),
        new(GasLinkComponentKind.CompressorRoots) { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = "turbo-2t",
            MechanicalEfficiency = .96, DisplacementM3PerRev = 1.8e-5, EffectiveLeakageAreaM2 = 2e-6 },
        new(GasLinkComponentKind.Turbine) { TurboShaftId = "turbo-2t", TurbineEffectiveAreaM2 = .000085,
            TurbineDischargeCoefficient = .85, TurbineTotalToTotalEfficiency = .75, TurbineMechanicalEfficiency = .95 },
        new(GasLinkComponentKind.Wastegate) { OpeningMode = BypassOpeningMode.Fixed, FixedFraction = .1,
            GeometricAreaM2 = .00002, DischargeCoefficient = .7 },
        InitialIntakePressureRatio: 1.32, InitialExhaustPressureRatio: 1.23, InitialCollectorTemperatureK: 950);

    private static TwoStrokeConfiguration SetSuperKind2T(TwoStrokeConfiguration c, int kind)
    {
        if (kind == 0) return c with { Supercharging = null, Turbocharging = null };
        if (kind == 4) return c with { Supercharging = null, Turbocharging = c.Turbocharging ?? DefaultTurbo2T };
        if (kind == 5) return c with { Turbocharging = c.Turbocharging ?? DefaultTurbo2T,
            Supercharging = c.Supercharging ?? new(new(GasLinkComponentKind.CompressorRoots)
            { DriveRatio = 2, DisplacementM3PerRev = 4.5e-5, EffectiveLeakageAreaM2 = 3e-6, MechanicalEfficiency = .95 }) };
        var wanted = kind switch
        {
            1 => GasLinkComponentKind.CompressorRoots,
            2 => GasLinkComponentKind.CompressorScrew,
            3 => GasLinkComponentKind.CompressorCentrifugal,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "Tipo de sobrealimentación fuera de 0–5.")
        };
        var compressor = c.Supercharging?.Compressor.Kind == wanted
            ? c.Supercharging.Compressor
            : wanted switch
            {
                GasLinkComponentKind.CompressorRoots => new GasLinkComponent(wanted)
                { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = 6e-5, EffectiveLeakageAreaM2 = 2e-6, Provenance = "Desktop (grupo Sobrealimentación)" },
                GasLinkComponentKind.CompressorScrew => new GasLinkComponent(wanted)
                { DriveRatio = 2, MechanicalEfficiency = .95, DisplacementM3PerRev = 6.5e-5, EffectiveLeakageAreaM2 = 1e-6, BuiltInVolumeRatio = 2.6, Provenance = "Desktop (grupo Sobrealimentación)" },
                _ => new GasLinkComponent(wanted)
                {
                    DriveRatio = 20, MechanicalEfficiency = .97,
                    Map = SyntheticCompressorMap.Generate(140000, .03, 1.9, .72), MaximumShaftSpeedRpm = 150000,
                    Provenance = "Desktop (mapa sintético por defecto)"
                }
            };
        return c with { Supercharging = new(compressor, c.Supercharging?.Intercooler), Turbocharging = null };
    }

    private static TwoStrokeConfiguration SetSuperIntercooler2T(TwoStrokeConfiguration c, double effectiveness)
    {
        if (c.Supercharging is null) return c;
        if (effectiveness == 0) return c with { Supercharging = c.Supercharging with { Intercooler = null } };
        var intercooler = c.Supercharging.Intercooler ?? new GasLinkComponent(GasLinkComponentKind.Intercooler)
        { CoolantTemperatureK = 300, FaceAreaM2 = .01, PressureLossCoefficient = 2, Provenance = "Desktop (grupo Sobrealimentación)" };
        return c with { Supercharging = c.Supercharging with { Intercooler = intercooler with { Effectiveness = effectiveness } } };
    }
}
