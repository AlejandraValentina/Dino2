using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

public partial class TwoStrokeWindow
{
    internal sealed record Field(string Group, string Label, Func<TwoStrokeConfiguration, double> Read,
        Func<TwoStrokeConfiguration, double, TwoStrokeConfiguration> Set);

    private readonly Dictionary<string, TechnicalReference> parameterReferences = [];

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
        foreach (var field in DefineFields())
        {
            string label = field.Label;
            var input = new TextBox();
            var (editor, target) = ParameterControl.Build(label, input);
            string displayLabel = ParameterControl.Label(label);
            AutomationProperties.SetName(input, displayLabel);
            controls.Add(label, target);
            var panel = Group(field.Group);
            panel.Children.Add(new Label { Content = displayLabel, Target = target, Padding = new Thickness(0, 6, 0, 3) });
            panel.Children.Add(editor);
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
        foreach (string label in new[] { "Longitud modal [mm]", "Ancho modal [mm]", "Espesor modal [mm]",
                     "Densidad modal [kg/m³]", "Módulo de Young [GPa]", "Amortiguamiento modal ζ",
                     "Tope de alzada [mm]", "Área efectiva de presión [mm²]" })
        {
            var input = new TextBox();
            AutomationProperties.SetName(input, label);
            Group("Cárter, láminas y admisión").Children.Add(new Label { Content = label, Target = input, Padding = new Thickness(0, 4, 0, 2) });
            Group("Cárter, láminas y admisión").Children.Add(input);
            reedLeafInputs.Add(label, input);
            input.TextChanged += (_, _) => Edited();
        }

        scheme = new ComboBox { ItemsSource = Enum.GetValues<DuctScheme>() };
        AutomationProperties.SetName(scheme, "Esquema de conductos");
        Group("Resolución numérica").Children.Add(new Label { Content = "Esquema de conductos", Target = scheme });
        Group("Resolución numérica").Children.Add(scheme);
        scheme.SelectionChanged += (_, _) => Edited();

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
        static ExteriorBoundary? Mouth(double value) => Integer(value) == -1 ? null : (ExteriorBoundary)Integer(value);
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
        return fields;
    }
}
