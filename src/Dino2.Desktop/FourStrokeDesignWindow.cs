using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core.FourStroke;
using Dino2.Core.FourStrokeDesign;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

/// <summary>Integrated conceptual 4T valve/cam design using the production solver for every run.</summary>
internal sealed class FourStrokeDesignWindow : Window
{
    private readonly Action<FourStrokeConfiguration> applyVariant;
    private readonly TextBox intakeLift = Input("8"), intakeDuration = Input("240"), intakeCenter = Input("100");
    private readonly TextBox exhaustLift = Input("7"), exhaustDuration = Input("240"), exhaustCenter = Input("600");
    private readonly TextBox baseRadius = Input("12"), openingRamp = Input("5"), closingRamp = Input("5"), clearance = Input("0.2"), rollerRadius = Input("6");
    private readonly TextBox camArm = Input("28"), valveArm = Input("35"), rockerAngle = Input("0");
    private readonly TextBox valveMassG = Input("45"), retainerMassG = Input("12"), effectiveSpringMassG = Input("18");
    private readonly TextBox springRate = Input("24000"), springPreload = Input("35"), springInstalledMm = Input("35");
    private readonly TextBox springSolidMm = Input("20"), springDamping = Input("0.7"), springGasForce = Input("0");
    private readonly TextBox rpm = Input("6000"), sampleSize = Input("8"), budget = Input("24"), seed = Input("251029");
    private readonly TextBox maxPressure = Input("25000000"), maxTemperature = Input("2500"), minMeanPower = Input("0");
    private readonly TextBox minContactForce = Input("0"), minBlockMarginMm = Input("0");
    private readonly ComboBox law = new() { ItemsSource = Enum.GetValues<CamMotionLaw>(), SelectedItem = CamMotionLaw.Polynomial345, MinWidth = 150 };
    private readonly ComboBox mechanism = new() { ItemsSource = Enum.GetValues<ValveMechanism>(), SelectedItem = ValveMechanism.DirectActing, MinWidth = 150 };
    private readonly ComboBox follower = new() { ItemsSource = Enum.GetValues<FollowerKind>(), SelectedItem = FollowerKind.Roller, MinWidth = 150 };
    private readonly TextBlock report = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) };
    private readonly StackPanel parameterPanel = new() { Margin = new Thickness(4) };
    private readonly CheckBox pressureConstraint = new() { Content = "Máximo de presión pico [Pa]", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox temperatureConstraint = new() { Content = "Máximo de temperatura [K]", VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox powerConstraint = new() { Content = "Potencia media mínima [W]", VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox contactConstraint = new() { Content = "Carga mínima de contacto estimada [N]", VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox blockConstraint = new() { Content = "Margen mínimo a bloqueo [mm]", VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox bandStart = new() { MinWidth = 110, Margin = new Thickness(4) };
    private readonly ComboBox bandEnd = new() { MinWidth = 110, Margin = new Thickness(4) };
    private readonly List<ParameterEntry> parameterEntries = new();
    private readonly List<(ObjectiveKind Kind, CheckBox Check)> objectiveChecks = new();
    private readonly Button cancelOptimization = new() { Content = "Cancelar campaña", Margin = new Thickness(3), Padding = new Thickness(7, 4, 7, 4), IsEnabled = false };
    private FourStrokeConfiguration configuration;
    private DesignCampaign? lastCampaign;
    private DesignRun? lastRun;
    private CamLobeDesign intakeCam = new(), exhaustCam = new() { MaximumValveLiftM = .007, CenterCrankDeg = 600 };
    private CancellationTokenSource? optimizationCancellation;
    private CamLobeDesign campaignIntakeTemplate = new(), campaignExhaustTemplate = new();

    private sealed record ParameterEntry(string Id, CheckBox Enabled, TextBox Minimum, TextBox Maximum, TextBox Step);

    internal FourStrokeDesignWindow(FourStrokeConfiguration configuration, Action<FourStrokeConfiguration> applyVariant)
    {
        this.configuration = configuration;
        this.applyVariant = applyVariant;
        Title = "Dino2 · Diseño 4T"; Width = 920; Height = 700; MinWidth = 720; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        intakeCam = configuration.IntakeValve.CamDesign ?? new CamLobeDesign
        {
            MaximumValveLiftM = configuration.IntakeValve.MaximumLiftM,
            DurationCrankDeg = configuration.IntakeValve.ClosesDeg - configuration.IntakeValve.OpensDeg,
            CenterCrankDeg = ((configuration.IntakeValve.ClosesDeg + configuration.IntakeValve.OpensDeg) / 2 + 720) % 720
        };
        exhaustCam = configuration.ExhaustValve.CamDesign ?? new CamLobeDesign
        {
            MaximumValveLiftM = configuration.ExhaustValve.MaximumLiftM,
            DurationCrankDeg = configuration.ExhaustValve.ClosesDeg - configuration.ExhaustValve.OpensDeg,
            CenterCrankDeg = ((configuration.ExhaustValve.ClosesDeg + configuration.ExhaustValve.OpensDeg) / 2 + 720) % 720
        };
        var root = new DockPanel { Margin = new Thickness(10) };
        var commands = new WrapPanel();
        AddButton(commands, "Generar perfiles", Generate);
        AddButton(commands, "Simular con solver 4T", Simulate);
        AddButton(commands, "Optimizar Pareto", Optimize);
        cancelOptimization.Click += (_, _) => optimizationCancellation?.Cancel();
        commands.Children.Add(cancelOptimization);
        AddButton(commands, "Reanudar checkpoint…", ResumeCheckpoint);
        AddButton(commands, "Guardar checkpoint…", SaveCheckpoint);
        AddButton(commands, "Aplicar diseño verificado como variante B", ApplyBest);
        AddButton(commands, "Importar perfil CSV…", Import);
        AddButton(commands, "Exportar levas CSV / DXF…", Export);
        DockPanel.SetDock(commands, Dock.Top); root.Children.Add(commands);
        var tabs = new TabControl();
        var cam = new StackPanel { Margin = new Thickness(12) };
        cam.Children.Add(new TextBlock { Text = "Perfiles definidos a nivel de válvula. Alzada en mm; eventos en grados de cigüeñal sobre ciclo 720°.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) });
        AddRow(cam, "Ley de movimiento", law); AddRow(cam, "Mecanismo cinemático", mechanism);
        AddRow(cam, "Contacto seguidor", follower);
        AddRow(cam, "Admisión · alzada máxima [mm]", intakeLift); AddRow(cam, "Admisión · duración [°]", intakeDuration); AddRow(cam, "Admisión · centro [°]", intakeCenter);
        AddRow(cam, "Escape · alzada máxima [mm]", exhaustLift); AddRow(cam, "Escape · duración [°]", exhaustDuration); AddRow(cam, "Escape · centro [°]", exhaustCenter);
        AddRow(cam, "Círculo base [mm]", baseRadius); AddRow(cam, "Rampa apertura/cierre [°]", openingRamp); AddRow(cam, "Rampa cierre [°]", closingRamp);
        AddRow(cam, "Holgura [mm]", clearance); AddRow(cam, "Radio rodillo [mm]", rollerRadius);
        AddRow(cam, "Balancín · brazo leva [mm]", camArm); AddRow(cam, "Balancín · brazo válvula [mm]", valveArm); AddRow(cam, "Balancín · ángulo inicial [°]", rockerAngle);
        cam.Children.Add(new TextBlock { Text = "Resorte y masas estimadas (usadas sólo en el balance dinámico preliminar y la optimización de cargas)",
            FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 10, 4, 2) });
        AddRow(cam, "Masa móvil de válvula [g]", valveMassG); AddRow(cam, "Masa de platillo [g]", retainerMassG);
        AddRow(cam, "Masa efectiva de resorte [g]", effectiveSpringMassG); AddRow(cam, "Rigidez [N/m]", springRate);
        AddRow(cam, "Precarga [N]", springPreload); AddRow(cam, "Altura instalada [mm]", springInstalledMm);
        AddRow(cam, "Altura sólida [mm]", springSolidMm); AddRow(cam, "Amortiguamiento [N·s/m]", springDamping);
        AddRow(cam, "Fuerza de gas constante [N]", springGasForce);
        AddRow(cam, "RPM para dinámica/tapa", rpm);
        cam.Children.Add(new TextBlock { Text = "Dinámica: balance preliminar de resorte prescrito; no calcula surge, contacto flexible ni fatiga.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) });
        tabs.Items.Add(new TabItem { Header = "Levas y dinámica", Content = new ScrollViewer { Content = cam, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        var head = new StackPanel { Margin = new Thickness(12) };
        head.Children.Add(new TextBlock { Text = "Tapa conceptual vinculada a la geometría editable del motor. Área geométrica y área-tiempo no sustituyen Cd ni flujo de banco.", TextWrapping = TextWrapping.Wrap });
        AddButton(head, "Analizar tapa y sincronizar geometría conceptual", AnalyzeHead);
        tabs.Items.Add(new TabItem { Header = "Tapa", Content = head });
        var opt = new StackPanel { Margin = new Thickness(12) };
        opt.Children.Add(new TextBlock { Text = "Campañas multi-parámetro. Cada candidato ejecuta el solver productivo; parámetros geométricos sólo se habilitan si su subsistema existe. Muestras, presupuesto y límites pertenecen a la campaña, no alteran el proyecto A.", TextWrapping = TextWrapping.Wrap });
        AddRow(opt, "Muestras iniciales", sampleSize); AddRow(opt, "Presupuesto de evaluaciones", budget); AddRow(opt, "Semilla reproducible", seed);
        opt.Children.Add(new TextBlock { Text = "Parámetros simultáneos (máximo seis). Ajustá mínimo, máximo y paso de fabricación.", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 10, 4, 2) });
        var parameterScroll = new ScrollViewer { Content = parameterPanel, Height = 190, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        opt.Children.Add(parameterScroll);
        AddObjectiveChoices(opt);
        opt.Children.Add(new TextBlock { Text = "Restricciones duras configurables", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 10, 4, 2) });
        AddConstraintRow(opt, pressureConstraint, maxPressure); AddConstraintRow(opt, temperatureConstraint, maxTemperature);
        AddConstraintRow(opt, powerConstraint, minMeanPower);
        AddConstraintRow(opt, contactConstraint, minContactForce); AddConstraintRow(opt, blockConstraint, minBlockMarginMm);
        tabs.Items.Add(new TabItem { Header = "Optimización Pareto", Content = new ScrollViewer { Content = opt, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        BuildParameterChoices();
        tabs.Items.Add(new TabItem { Header = "Resultados / límites", Content = new ScrollViewer { Content = report, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        root.Children.Add(tabs); Content = root;
        report.Text = "Listo. El proyecto activo no cambia al editar; ‘Aplicar’ crea una variante B editable después de simular o revalidar.";
    }

    private static TextBox Input(string value) => new() { Text = value, Width = 100, Margin = new Thickness(4) };
    private void AddObjectiveChoices(Panel panel)
    {
        panel.Children.Add(new TextBlock { Text = "Objetivos Pareto (seleccioná dos o más)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 10, 4, 2) });
        int[] speeds = configuration.Speeds.Values().ToArray();
        bandStart.ItemsSource = speeds; bandStart.SelectedIndex = 0;
        bandEnd.ItemsSource = speeds; bandEnd.SelectedIndex = speeds.Length - 1;
        AddRow(panel, "Banda común de análisis · RPM", bandStart);
        AddRow(panel, "Hasta · RPM simuladas", bandEnd);
        var choices = new[]
        {
            (ObjectiveKind.PeakPower, "Potencia máxima [W]", true),
            (ObjectiveKind.PeakTorque, "Par máximo [N·m]", false),
            (ObjectiveKind.MeanPower, "Potencia media [W]", false),
            (ObjectiveKind.MeanTorque, "Par medio [N·m]", true),
            (ObjectiveKind.MaximumVolumetricEfficiency, "Eficiencia volumétrica media", true),
            (ObjectiveKind.UsefulPowerBandwidth, "Ancho útil de potencia (RPM muestreadas)", false),
            (ObjectiveKind.MinimumPumpingWorkMagnitude, "Magnitud media de trabajo de bombeo [J/ciclo]", false),
            (ObjectiveKind.MinimumPeakPressure, "Presión pico mínima [Pa]", false),
            (ObjectiveKind.MinimumValveDynamicLoad, "Carga máxima estimada de válvula [N]", false)
        };
        foreach (var (kind, label, selected) in choices)
        {
            var check = new CheckBox { Content = label, IsChecked = selected, Margin = new Thickness(4) };
            objectiveChecks.Add((kind, check)); panel.Children.Add(check);
        }
        var bsfc = new CheckBox { Content = "Consumo específico mínimo [g/kWh]", Margin = new Thickness(4) };
        objectiveChecks.Add((ObjectiveKind.MinimumBsfc, bsfc));
        panel.Children.Add(bsfc);
    }

    private void AddConstraintRow(Panel panel, CheckBox check, TextBox value)
    {
        var row = new DockPanel { Margin = new Thickness(3) };
        row.Children.Add(check); row.Children.Add(value); panel.Children.Add(row);
    }

    private void BuildParameterChoices()
    {
        parameterEntries.Clear(); parameterPanel.Children.Clear();
        AddCamParameter(FourStrokeDesignParameters.IntakeLift, "Alzada admisión [mm]", intakeCam.MaximumValveLiftM * 1000,
            .1, 25, .1, true);
        AddCamParameter(FourStrokeDesignParameters.ExhaustLift, "Alzada escape [mm]", exhaustCam.MaximumValveLiftM * 1000,
            .1, 25, .1, false);
        AddCamParameter(FourStrokeDesignParameters.IntakeDuration, "Duración admisión [° cigüeñal]", intakeCam.DurationCrankDeg,
            20, 360, 1, false);
        AddCamParameter(FourStrokeDesignParameters.ExhaustDuration, "Duración escape [° cigüeñal]", exhaustCam.DurationCrankDeg,
            20, 360, 1, false);
        AddCamParameter(FourStrokeDesignParameters.IntakeCenter, "Centro admisión [° cigüeñal]", intakeCam.CenterCrankDeg,
            0, 720, 1, false);
        AddCamParameter(FourStrokeDesignParameters.ExhaustCenter, "Centro escape [° cigüeñal]", exhaustCam.CenterCrankDeg,
            0, 720, 1, false);
        AddStudyParameter(StudyParameter.Compression, "Compresión [–]", false);
        AddStudyParameter(StudyParameter.Spark, "Avance de encendido [° APMS]", false);
        AddStudyParameter(StudyParameter.IntakePressure, "Presión de admisión [kPa]", false);
        AddStudyParameter(StudyParameter.ExhaustPressure, "Presión de escape [kPa]", false);
        AddStudyParameter(StudyParameter.IntakeLength, "Longitud admisión [mm]", configuration.Ducts is not null);
        AddStudyParameter(StudyParameter.ExhaustLength, "Longitud escape [mm]", configuration.Ducts is not null);
        AddStudyParameter(StudyParameter.IntakeOuterDiameter, "Diámetro plenum admisión [mm]", configuration.Ducts is not null);
        AddStudyParameter(StudyParameter.IntakeValveDiameter, "Diámetro conducto admisión [mm]", configuration.Ducts is not null);
        AddStudyParameter(StudyParameter.ExhaustOuterDiameter, "Diámetro plenum escape [mm]", configuration.Ducts is not null);
        AddStudyParameter(StudyParameter.ExhaustValveDiameter, "Diámetro conducto escape [mm]", configuration.Ducts is not null);
    }

    private void AddCamParameter(string id, string label, double current, double physicalMinimum, double physicalMaximum,
        double step, bool selected)
    {
        double span = Math.Max(step * 2, Math.Abs(current) * .10);
        AddParameterEntry(id, label, Math.Max(physicalMinimum, current - span), Math.Min(physicalMaximum, current + span), step, selected);
    }

    private void AddStudyParameter(StudyParameter parameter, string label, bool available)
    {
        var spec = StudyParameters.Get(parameter);
        if (!available || (spec.RequiresDucts && configuration.Ducts is null))
        {
            AddParameterEntry(FourStrokeDesignParameters.StudyPrefix + parameter, label + " (requiere conductos 1D)",
                spec.Minimum, spec.Maximum, Math.Max((spec.Maximum - spec.Minimum) / 20, 1e-6), false, isEnabled: false);
            return;
        }
        double current = spec.Read(configuration);
        double span = Math.Max((spec.Maximum - spec.Minimum) * .05, Math.Abs(current) * .05);
        double minimum = Math.Max(spec.Minimum, current - span), maximum = Math.Min(spec.Maximum, current + span);
        if (minimum >= maximum) { minimum = spec.Minimum; maximum = spec.Maximum; }
        double step = Math.Max((maximum - minimum) / 20, parameter == StudyParameter.Compression ? .1 : 1);
        AddParameterEntry(FourStrokeDesignParameters.StudyPrefix + parameter, label, minimum, maximum, step, false);
    }

    private void AddParameterEntry(string id, string label, double minimum, double maximum, double step,
        bool selected, bool isEnabled = true)
    {
        var row = new DockPanel { Margin = new Thickness(2) };
        var enabled = new CheckBox { Content = label, IsChecked = selected, IsEnabled = isEnabled,
            Width = 240, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2) };
        var min = Input(minimum.ToString("G6", CultureInfo.InvariantCulture));
        var max = Input(maximum.ToString("G6", CultureInfo.InvariantCulture));
        var increment = Input(step.ToString("G6", CultureInfo.InvariantCulture));
        min.Width = max.Width = increment.Width = 72;
        row.Children.Add(enabled); row.Children.Add(min); row.Children.Add(max); row.Children.Add(increment);
        parameterPanel.Children.Add(row); parameterEntries.Add(new(id, enabled, min, max, increment));
    }

    private static void AddButton(Panel panel, string title, Action action)
    {
        var button = new Button { Content = title, Margin = new Thickness(3), Padding = new Thickness(7, 4, 7, 4) };
        button.Click += (_, _) => { try { action(); } catch (Exception e) { MessageBox.Show(e.Message, "Diseño 4T", MessageBoxButton.OK, MessageBoxImage.Warning); } };
        panel.Children.Add(button);
    }
    private static void AddRow(Panel panel, string label, UIElement value)
    {
        var row = new DockPanel { Margin = new Thickness(3) };
        var text = new TextBlock { Text = label, Width = 285, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(text); row.Children.Add(value); panel.Children.Add(row);
    }

    private void Generate()
    {
        intakeCam = intakeCam with { MotionLaw = (CamMotionLaw)law.SelectedItem!, Mechanism = (ValveMechanism)mechanism.SelectedItem!,
            Follower = (FollowerKind)follower.SelectedItem!,
            BaseCircleRadiusM = Number(baseRadius) / 1000, OpeningRampCrankDeg = Number(openingRamp), ClosingRampCrankDeg = Number(closingRamp),
            ValveClearanceM = Number(clearance) / 1000, RollerRadiusM = Number(rollerRadius) / 1000,
            CamSideArmM = Number(camArm) / 1000, ValveSideArmM = Number(valveArm) / 1000, RockerInitialAngleDeg = Number(rockerAngle),
            MaximumValveLiftM = Number(intakeLift) / 1000, DurationCrankDeg = Number(intakeDuration), CenterCrankDeg = Number(intakeCenter) };
        exhaustCam = exhaustCam with { MotionLaw = intakeCam.MotionLaw, Mechanism = intakeCam.Mechanism,
            Follower = intakeCam.Follower,
            BaseCircleRadiusM = intakeCam.BaseCircleRadiusM, OpeningRampCrankDeg = intakeCam.OpeningRampCrankDeg, ClosingRampCrankDeg = intakeCam.ClosingRampCrankDeg,
            ValveClearanceM = intakeCam.ValveClearanceM, RollerRadiusM = intakeCam.RollerRadiusM,
            CamSideArmM = intakeCam.CamSideArmM, ValveSideArmM = intakeCam.ValveSideArmM, RockerInitialAngleDeg = intakeCam.RockerInitialAngleDeg,
            MaximumValveLiftM = Number(exhaustLift) / 1000, DurationCrankDeg = Number(exhaustDuration), CenterCrankDeg = Number(exhaustCenter) };
        intakeCam.Validate(); exhaustCam.Validate();
        var spring = new ValveSpringDesign(Number(valveMassG) / 1000, Number(retainerMassG) / 1000,
            Number(effectiveSpringMassG) / 1000, Number(springRate), Number(springPreload), Number(springInstalledMm) / 1000,
            Number(springSolidMm) / 1000, Number(springDamping), Number(springGasForce));
        spring.Validate();
        configuration = configuration with { IntakeValve = intakeCam.ApplyTo(configuration.IntakeValve),
            ExhaustValve = exhaustCam.ApplyTo(configuration.ExhaustValve), IntakeValveSpring = spring, ExhaustValveSpring = spring };
        var kinematics = CamKinematics.Analyze(intakeCam, exhaustCam, Number(rpm), .5);
        string contact;
        try
        {
            var geometry = CamContactGeometry.Analyze(intakeCam, 720);
            contact = FormattableString.Invariant($"Presión máxima {geometry.MaximumPressureAngleDeg:G4}°, radio mínimo {geometry.MinimumCurvatureRadiusM * 1000:G4} mm, socavado={geometry.UndercutRisk}.");
        }
        catch (NotSupportedException e) { contact = e.Message; }
        report.Text = FormattableString.Invariant($"Perfiles generados y conectados al solver.\nAdmisión: {intakeCam.MotionLaw}, continuidad nominal {intakeCam.ContinuityOrder}, alzada {intakeCam.MaximumValveLiftM * 1000:G4} mm, duración {intakeCam.DurationCrankDeg:G4}° cigüeñal.\nEscape: alzada {exhaustCam.MaximumValveLiftM * 1000:G4} mm, duración {exhaustCam.DurationCrankDeg:G4}° cigüeñal.\nLSA={kinematics.LobeSeparationCamDeg:G4}° árbol; duración @0.5mm={kinematics.DurationAt050MmCrankDeg:G4}° cigüeñal; duración @1mm={kinematics.DurationAt100MmCrankDeg:G4}° cigüeñal.\nA {kinematics.Rpm:G4} rpm: v pico={kinematics.PeakVelocityMPerS:G4} m/s, a pico={kinematics.PeakAccelerationMPerS2:G4} m/s², jerk pico={kinematics.PeakJerkMPerS3:G4} m/s³. {contact}\nSHA-256 guardado con la válvula. El proyecto original sigue intacto.");
    }

    private void Simulate()
    {
        Generate(); configuration.Validate(false);
        var result = EngineSimulation.Run(configuration);
        if (!result.Complete) { report.Text = "Simulación no completa: " + string.Join("; ", result.Failures.Select(f => $"{f.Rpm} RPM {f.Kind}: {f.Message}")); return; }
        report.Text = "Solver 4T · perfiles generados\n" + string.Join("\n", result.Points.Select(p => FormattableString.Invariant($"{p.Rpm} rpm: {p.BrakePowerW / 1000:F3} kW, {p.BrakeTorqueNm:F3} N·m, VE {p.VolumetricEfficiency:P2}, residuo masa {p.MassResidualKg:G3} kg, energía {p.EnergyResidualJ:G3} J")));
        var dynamic = ValveSpringModel.Evaluate(intakeCam, configuration.IntakeValveSpring!, Number(rpm));
        report.Text += FormattableString.Invariant($"\n\nDinámica prescrita a {dynamic.Rpm:G0} rpm: fn {dynamic.NaturalFrequencyHz:G4} Hz; razón evento/fn {dynamic.FrequencyRatio:G4}; contacto mínimo {dynamic.MinimumContactForceN:G4} N; margen a bloqueo {dynamic.MinimumBlockMarginM * 1000:G4} mm; pérdida de contacto predicha={dynamic.ContactLossPredicted}.\nParámetros de resorte ilustrativos; resultado preliminar.");
    }

    private void AnalyzeHead()
    {
        Generate();
        var g = configuration.Geometry;
        FourStrokeHeadDesign Head(PoppetValve v) => new(g,
            new HeadValveGeometry(v.Count, v.DiameterM, v.DiameterM * .92, v.DiameterM * .82, v.MaximumLiftM, 45, 10, g.BoreM * .22),
            new HeadValveGeometry(v.Count, v.DiameterM, v.DiameterM * .92, v.DiameterM * .82, v.MaximumLiftM, 45, 10, g.BoreM * .22),
            Math.PI / 4 * g.BoreM * g.BoreM * g.StrokeM / (g.CompressionRatio - 1), 0,
            "geometría conceptual derivada de la configuración activa; válvulas/asientos estimados, requiere plano y medición");
        var design = Head(configuration.IntakeValve) with { Intake = new HeadValveGeometry(configuration.IntakeValve.Count, configuration.IntakeValve.DiameterM,
            configuration.IntakeValve.DiameterM * .92, configuration.IntakeValve.DiameterM * .82, configuration.IntakeValve.MaximumLiftM, 45, 10, g.BoreM * .22),
            Exhaust = new HeadValveGeometry(configuration.ExhaustValve.Count, configuration.ExhaustValve.DiameterM,
            configuration.ExhaustValve.DiameterM * .92, configuration.ExhaustValve.DiameterM * .82, configuration.ExhaustValve.MaximumLiftM, 45, 10, g.BoreM * .22) };
        design.Validate();
        var a = design.Analyze(Number(rpm), .25, intakeCam, exhaustCam);
        configuration = configuration with { HeadDesign = design };
        report.Text = $"Tapa conceptual ({design.Provenance})\nVd={a.DisplacementM3 * 1e6:F3} cm³ · Vc={a.ClearanceVolumeM3 * 1e6:F3} cm³ · CR={a.CompressionRatio:F4}\nAdmisión: cortina pico={a.Intake.PeakCurtainAreaM2 * 1e4:F3} cm², garganta={a.Intake.TotalThroatAreaM2 * 1e4:F3} cm², At/Vd={a.Intake.SpecificAreaTimeSM:G5} s/m\nEscape At/Vd={a.Exhaust.SpecificAreaTimeSM:G5} s/m\nPuente proyectado={a.ProjectedSeatBridgeM * 1000:F3} mm. Cd, flujo, interferencia 3D, agua, espesores y temperatura no calculados.";
    }

    private async void Optimize()
    {
        try
        {
            Generate();
            if (optimizationCancellation is not null) throw new InvalidOperationException("Ya hay una campaña en ejecución.");
            var selected = parameterEntries.Where(p => p.Enabled.IsChecked == true).ToArray();
            if (selected.Length is < 1 or > DesignParameterSpec.MaximumFreeParameters)
                throw new ArgumentException($"Seleccioná entre 1 y {DesignParameterSpec.MaximumFreeParameters} parámetros libres.");
            var parameters = selected.Select(p => FourStrokeDesignParameters.Create(p.Id, configuration, intakeCam, exhaustCam,
                Number(p.Minimum), Number(p.Maximum), Number(p.Step))).ToArray();
            if (bandStart.SelectedItem is not int firstRpm || bandEnd.SelectedItem is not int lastRpm || firstRpm > lastRpm)
                throw new ArgumentException("La banda de optimización requiere límites RPM válidos en orden creciente.");
            var band = new RpmBand(firstRpm, lastRpm);
            var objectives = objectiveChecks.Where(x => x.Check.IsChecked == true)
                .Select(x => new StudyObjective(x.Kind, band) { UsefulPowerFraction = .9 }).ToArray();
            if (objectives.Length < 2) throw new ArgumentException("Seleccioná al menos dos objetivos para formar el frente Pareto.");
            var constraints = new List<DesignConstraint>();
            if (pressureConstraint.IsChecked == true)
                constraints.Add(new("maximum-peak-pressure", DesignConstraintKind.MaxPeakPressurePa, Number(maxPressure), true));
            if (temperatureConstraint.IsChecked == true)
                constraints.Add(new("maximum-peak-temperature", DesignConstraintKind.MaxPeakTemperatureK, Number(maxTemperature), true));
            if (powerConstraint.IsChecked == true)
                constraints.Add(new("minimum-mean-power", DesignConstraintKind.MinMeanPowerW, Number(minMeanPower), true));
            if (contactConstraint.IsChecked == true)
                constraints.Add(new("minimum-valve-contact-force", DesignConstraintKind.MinValveContactForceN, Number(minContactForce), true));
            if (blockConstraint.IsChecked == true)
                constraints.Add(new("minimum-valve-spring-block-margin", DesignConstraintKind.MinSpringBlockMarginM, Number(minBlockMarginMm) / 1000, true));
            int samples = WholeNumber(sampleSize, "Muestras iniciales", 1, DesignCampaign.MaximumSampleSize);
            int maximum = WholeNumber(budget, "Presupuesto", 2, 10000);
            if (maximum < samples + 1) throw new ArgumentException("El presupuesto debe incluir la línea base y las muestras iniciales.");
            long reproducibleSeed = checked((long)Number(seed));
            var campaign = FourStrokeCamCampaign.Create("dino2-2.6-4t-design", configuration, parameters, objectives,
                constraints, reproducibleSeed, samples, maximum);
            campaignIntakeTemplate = intakeCam; campaignExhaustTemplate = exhaustCam;
            await ExecuteCampaignAsync(campaign, null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or OverflowException)
        {
            report.Text = "No se inició la campaña: " + exception.Message;
        }
    }

    private async Task ExecuteCampaignAsync(DesignCampaign campaign, DesignSearchState? checkpoint)
    {
        if (optimizationCancellation is not null) throw new InvalidOperationException("Ya hay una campaña en ejecución.");
        lastCampaign = campaign;
        var evaluator = new FourStrokeDesignEvaluator(campaign);
        using var cancellation = new CancellationTokenSource();
        optimizationCancellation = cancellation;
        cancelOptimization.IsEnabled = true;
        try
        {
            var progress = new Progress<DesignProgress>(state =>
                report.Text = $"Campaña {campaign.Name} · evaluaciones {state.Evaluated}/{state.Budget} · candidato #{state.Evaluation.CandidateId} {state.Evaluation.Outcome}");
            var run = await Task.Run(() => DesignEngine.Run(campaign, evaluator, cancellation.Token, checkpoint, progress));
            lastRun = run;
            DesignRevalidationOutcome? revalidation = null;
            if (!run.Cancelled && run.State.Revalidation is null)
                revalidation = await Task.Run(() => DesignEngine.RevalidateBest(campaign, evaluator, run.State, run.Evaluations));
            report.Text = FormatCampaignResult(campaign, run, revalidation);
        }
        finally
        {
            optimizationCancellation = null;
            cancelOptimization.IsEnabled = false;
        }
    }

    private static string FormatCampaignResult(DesignCampaign campaign, DesignRun run, DesignRevalidationOutcome? revalidation)
    {
        string state = run.Cancelled ? "pausada por cancelación" : run.BudgetExhausted ? "presupuesto agotado" : "finalizada";
        string result = $"Campaña 4T {state} · seed={campaign.Seed} · evaluaciones={run.State.BudgetUsed}/{campaign.MaximumEvaluations} · " +
            $"parámetros=[{string.Join(", ", campaign.Parameters.Select(p => p.Id))}] · Pareto=[{string.Join(",", run.ParetoFront)}]\n" +
            string.Join("\n", run.Evaluations.Select(e => $"#{e.CandidateId} {e.Outcome} scores=[{string.Join(",", e.Scores.Select(s => s?.ToString("G6", CultureInfo.InvariantCulture) ?? "n/d"))}] {e.Error}"));
        if (revalidation?.Revalidated == true) result += "\nRevalidación ×1/×2/×4: " + JsonSerializer.Serialize(revalidation.Revalidation);
        else if (run.State.Revalidation is not null) result += "\nRevalidación ×1/×2/×4 conservada en checkpoint.";
        else if (revalidation is not null) result += "\nSin revalidación: " + revalidation.Skipped;
        else result += "\nLa campaña está pausada; reanudá para terminar y revalidar.";
        return result;
    }

    private async void ResumeCheckpoint()
    {
        try
        {
            if (optimizationCancellation is not null) throw new InvalidOperationException("Cancelá la campaña actual antes de reanudar otra.");
            var dialog = new OpenFileDialog { Title = "Reanudar campaña 4T", Filter = "Checkpoint de diseño 4T|*.json" };
            if (dialog.ShowDialog(this) != true) return;
            var loaded = FourStrokeDesignCampaignFile.Load(dialog.FileName);
            configuration = loaded.Campaign.Base;
            campaignIntakeTemplate = loaded.IntakeTemplate; campaignExhaustTemplate = loaded.ExhaustTemplate;
            await ExecuteCampaignAsync(loaded.Campaign, loaded.State);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or InvalidOperationException or IOException)
        {
            report.Text = "No se pudo reanudar: " + exception.Message;
        }
    }

    private void SaveCheckpoint()
    {
        if (lastCampaign is null || lastRun is null) throw new InvalidOperationException("No hay una campaña para guardar.");
        var dialog = new SaveFileDialog { Title = "Guardar campaña y checkpoint 4T", Filter = "Checkpoint de diseño 4T|*.json",
            FileName = "dino2-2.6-4t-design-checkpoint.json" };
        if (dialog.ShowDialog(this) == true)
            FourStrokeDesignCampaignFile.Save(dialog.FileName, lastCampaign, lastRun.State, campaignIntakeTemplate, campaignExhaustTemplate);
    }

    private static int WholeNumber(TextBox box, string label, int minimum, int maximum)
    {
        double value = Number(box);
        if (value != Math.Truncate(value) || value < minimum || value > maximum)
            throw new ArgumentException($"{label}: use un entero entre {minimum} y {maximum}.");
        return (int)value;
    }

    private void ApplyBest()
    {
        if (lastCampaign is null || lastRun is null) throw new InvalidOperationException("Ejecutá Pareto y revalidación antes de aplicar candidato.");
        if (lastRun.State.Revalidation is null) throw new InvalidOperationException("El candidato no pasó la revalidación; no se aplicó.");
        int id = lastRun.State.Revalidation.CandidateId;
        var candidate = lastRun.Evaluations.Single(e => e.CandidateId == id);
        if (!candidate.Eligible) throw new InvalidOperationException("El candidato revalidado ya no es elegible.");
        var changed = lastCampaign.Base;
        for (int i = 0; i < lastCampaign.Parameters.Count; i++) changed = lastCampaign.Parameters[i].Write(changed, lastRun.State.Proposals[id][i]);
        applyVariant(changed);
        report.Text += "\nCandidato revalidado aplicado como variante B.";
    }

    private void Export()
    {
        Generate();
        var dialog = new SaveFileDialog { Filter = "CSV de alzada|*.csv", FileName = "cam-intake-lift.csv" };
        if (dialog.ShowDialog(this) != true) return;
        FourStrokeDesignFiles.ExportValveLiftCsv(dialog.FileName, intakeCam);
        string dxf = Path.ChangeExtension(dialog.FileName, ".dxf");
        FourStrokeDesignFiles.ExportCamProfileDxf(dxf, intakeCam);
        report.Text = $"Exportado CSV {dialog.FileName} y DXF 2D {dxf}, unidades mm. La exportación de rocker no incluye contacto CAD y reportará limitación.";
    }

    private void Import()
    {
        var dialog = new OpenFileDialog { Title = "Importar perfil de alzada 0–720°", Filter = "CSV de alzada|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        bool intake = MessageBox.Show(this, "¿Asignar el perfil a la válvula de admisión? (No = escape)", "Importar perfil",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        var imported = FourStrokeDesignFiles.ImportValveLiftCsv(dialog.FileName, intake ? configuration.IntakeValve : configuration.ExhaustValve);
        configuration = intake ? configuration with { IntakeValve = imported } : configuration with { ExhaustValve = imported };
        report.Text = $"Perfil importado a {(intake ? "admisión" : "escape")}: {imported.LiftProfile!.Count} puntos, alzada máxima {imported.MaximumLiftM * 1000:G5} mm, SHA-256 {imported.LiftProfileSha256}. La traza se conecta al solver; geometría de contacto no se infiere del CSV.";
    }

    private static double Number(TextBox box)
    {
        if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
            throw new ArgumentException("Valor numérico inválido (use punto decimal). ");
        return value;
    }

    internal FourStrokeConfiguration ConfigurationForVerification => configuration;
    internal IReadOnlyList<string> OptimizationParameterIdsForVerification => parameterEntries.Select(p => p.Id).ToArray();
    internal IReadOnlyList<ObjectiveKind> OptimizationObjectivesForVerification => objectiveChecks.Select(x => x.Kind).ToArray();
    internal void GenerateForVerification() => Generate();
    internal void AnalyzeHeadForVerification() => AnalyzeHead();
}
