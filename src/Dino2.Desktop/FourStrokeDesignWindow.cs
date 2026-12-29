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
    private readonly TextBox rpm = Input("6000"), sampleSize = Input("3"), budget = Input("4");
    private readonly ComboBox law = new() { ItemsSource = Enum.GetValues<CamMotionLaw>(), SelectedItem = CamMotionLaw.Polynomial345, MinWidth = 150 };
    private readonly ComboBox mechanism = new() { ItemsSource = Enum.GetValues<ValveMechanism>(), SelectedItem = ValveMechanism.DirectActing, MinWidth = 150 };
    private readonly ComboBox follower = new() { ItemsSource = Enum.GetValues<FollowerKind>(), SelectedItem = FollowerKind.Roller, MinWidth = 150 };
    private readonly TextBlock report = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8) };
    private FourStrokeConfiguration configuration;
    private DesignCampaign? lastCampaign;
    private DesignRun? lastRun;
    private CamLobeDesign intakeCam = new(), exhaustCam = new() { MaximumValveLiftM = .007, CenterCrankDeg = 600 };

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
        AddRow(cam, "RPM para dinámica/tapa", rpm);
        cam.Children.Add(new TextBlock { Text = "Dinámica: balance preliminar de resorte prescrito; no calcula surge, contacto flexible ni fatiga.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) });
        tabs.Items.Add(new TabItem { Header = "Levas y dinámica", Content = new ScrollViewer { Content = cam, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        var head = new StackPanel { Margin = new Thickness(12) };
        head.Children.Add(new TextBlock { Text = "Tapa conceptual vinculada a la geometría editable del motor. Área geométrica y área-tiempo no sustituyen Cd ni flujo de banco.", TextWrapping = TextWrapping.Wrap });
        AddButton(head, "Analizar tapa y sincronizar geometría conceptual", AnalyzeHead);
        tabs.Items.Add(new TabItem { Header = "Tapa", Content = head });
        var opt = new StackPanel { Margin = new Thickness(12) };
        opt.Children.Add(new TextBlock { Text = "Campaña determinista de alzada de admisión con dos objetivos: potencia pico y torque medio. Cada candidato pasa por el solver; checkpoint JSON preserva la búsqueda.", TextWrapping = TextWrapping.Wrap });
        AddRow(opt, "Muestras iniciales", sampleSize); AddRow(opt, "Presupuesto de evaluaciones", budget);
        tabs.Items.Add(new TabItem { Header = "Optimización Pareto", Content = opt });
        tabs.Items.Add(new TabItem { Header = "Resultados / límites", Content = new ScrollViewer { Content = report, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        root.Children.Add(tabs); Content = root;
        report.Text = "Listo. El proyecto activo no cambia al editar; ‘Aplicar’ crea una variante B editable después de simular o revalidar.";
    }

    private static TextBox Input(string value) => new() { Text = value, Width = 100, Margin = new Thickness(4) };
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
        configuration = configuration with { IntakeValve = intakeCam.ApplyTo(configuration.IntakeValve), ExhaustValve = exhaustCam.ApplyTo(configuration.ExhaustValve) };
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
        var spring = new ValveSpringDesign(.045, .012, .018, 24000, 35, .035, .020, .7, 0);
        var dynamic = ValveSpringModel.Evaluate(intakeCam, spring, Number(rpm));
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

    private void Optimize()
    {
        Generate();
        int samples = checked((int)Number(sampleSize)), max = checked((int)Number(budget));
        var speedValues = configuration.Speeds.Values().ToArray();
        var objectives = new[] { new StudyObjective(ObjectiveKind.PeakPower), new StudyObjective(ObjectiveKind.MeanTorque) };
        var parameter = CamDesignParameters.IntakeLiftMm(intakeCam, Math.Max(.5, intakeCam.MaximumValveLiftM * 900), intakeCam.MaximumValveLiftM * 1100, .1);
        lastCampaign = FourStrokeCamCampaign.Create("dino2-2.5-cam-design", configuration, [parameter], objectives,
            [new DesignConstraint("peak-pressure-domain", DesignConstraintKind.MaxPeakPressurePa, 25e6, true)], 251029, samples, max);
        var eval = new FourStrokeDesignEvaluator(lastCampaign);
        lastRun = DesignEngine.Run(lastCampaign, eval);
        var rev = DesignEngine.RevalidateBest(lastCampaign, eval, lastRun.State, lastRun.Evaluations);
        report.Text = $"Campaña {lastCampaign.Name}, seed={lastCampaign.Seed}, evaluaciones={lastRun.State.BudgetUsed}/{max}, Pareto=[{string.Join(",", lastRun.ParetoFront)}], revalidado={rev.Revalidated}\n" +
            string.Join("\n", lastRun.Evaluations.Select(e => $"#{e.CandidateId} {e.Outcome} scores=[{string.Join(",", e.Scores.Select(s => s?.ToString("G6", CultureInfo.InvariantCulture) ?? "n/d"))}] {e.Error}"));
        if (rev.Revalidated) report.Text += "\nRevalidación ×1/×2/×4: " + JsonSerializer.Serialize(rev.Revalidation);
        else report.Text += "\nSin revalidación: " + rev.Skipped;
        var save = new SaveFileDialog { Title = "Guardar checkpoint de optimización 4T", Filter = "Checkpoint JSON|*.json", FileName = "dino2-2.5-cam-checkpoint.json" };
        if (save.ShowDialog(this) == true) File.WriteAllText(save.FileName, JsonSerializer.Serialize(lastRun.State, new JsonSerializerOptions { WriteIndented = true }));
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
    internal void GenerateForVerification() => Generate();
    internal void AnalyzeHeadForVerification() => AnalyzeHead();
}
