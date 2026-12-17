using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Threading;
using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;
using Dino2.Core.Supercharging;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

/// <summary>Template-driven 4T editor for generalized inline, V, boxer and W architectures.</summary>
public partial class GeneralizedMulticylinderWindow : MahApps.Metro.Controls.MetroWindow
{
    private GeneralizedFourStrokeConfiguration? configuration;
    private GeneralizedMultiResult? lastResult;
    private string? projectPath;
    private bool populating;
    private Task? runTask;
    private CancellationTokenSource? runCancellation;

    public GeneralizedMulticylinderWindow()
    {
        InitializeComponent();
        InitializePlots();
        ApplyMode(UxPreferences.Current.AdvancedMode);
        UxPreferences.Current.Changed += PreferencesChanged;
        Closed += (_, _) =>
        {
            UxPreferences.Current.Changed -= PreferencesChanged;
            runCancellation?.Cancel();
        };
        TemplateBox.SelectedIndex = 4;
    }

    private void PreferencesChanged(object? sender, EventArgs e) => ApplyMode(UxPreferences.Current.AdvancedMode);
    private void ApplyMode(bool advanced) => AdvancedTab.Visibility = advanced ? Visibility.Visible : Visibility.Collapsed;

    private void CreateTemplate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string kind = SelectedTag(TemplateBox);
            double bore = Number(BoreBox) / 1000, stroke = Number(StrokeBox) / 1000,
                rod = Number(RodBox) / 1000, mass = Number(MassBox);
            GeneralizedArchitecture architecture = kind switch
            {
                "L4" => GeneralizedTemplates.Inline(4, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V4" => GeneralizedTemplates.Vee(4, 60, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V6" => GeneralizedTemplates.Vee(6, 60, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V8" => GeneralizedTemplates.Vee(8, 90, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V10" => GeneralizedTemplates.Vee(10, 72, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V12" => GeneralizedTemplates.Vee(12, 60, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "V16" => GeneralizedTemplates.Vee(16, 90, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                "W12" => GeneralizedTemplates.W(3, 72, 15, PinMode.Independent, 720, bore, stroke, rod, mass),
                "W12Split" => GeneralizedTemplates.W(3, 72, 15, PinMode.SplitPin, 720, bore, stroke, rod, mass),
                "W16" => GeneralizedTemplates.W(4, 90, 15, PinMode.Independent, 720, bore, stroke, rod, mass),
                "B12" => GeneralizedTemplates.Boxer(12, boreM: bore, strokeM: stroke, rodM: rod, reciprocatingMassKg: mass),
                _ => throw new ArgumentException("Plantilla multicilíndrica desconocida.")
            };
            double rpm = Number(RpmBox);
            if (rpm < 100 || rpm > 30000 || rpm != Math.Truncate(rpm))
                throw new ArgumentException("El régimen debe ser un entero entre 100 y 30000 RPM.");
            var prototype = MultiConfiguration.Example(2).Cylinder with { Speeds = new((int)rpm, (int)rpm, 1) };
            configuration = BuildGasConfiguration(architecture, prototype, ReadGrouping(IntakeGroupingBox),
                ReadGrouping(ExhaustGroupingBox), null, null);
            lastResult = null;
            projectPath = null;
            Populate();
            StatusText.Text = $"Plantilla {TemplateBox.Text} creada y verificada · {architecture.Count} cilindros · {architecture.FiringIntervalsDeg().Min():G5}–{architecture.FiringIntervalsDeg().Max():G5}° entre eventos.";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException or FormatException)
        { StatusText.Text = error.Message; }
    }

    private static GeneralizedFourStrokeConfiguration BuildGasConfiguration(GeneralizedArchitecture architecture,
        FourStrokeConfiguration prototype, GasGrouping intake, GasGrouping exhaust,
        ManifoldSide? intakeSide, ManifoldSide? exhaustSide)
    {
        var result = GeneralizedFourStrokeConfiguration.Template(architecture, prototype, intake, exhaust,
            intakeSide, exhaustSide);
        var cylinders = architecture.Cylinders.Select(c => prototype with
        {
            Geometry = new CylinderGeometry(c.BoreM, c.StrokeM, c.RodLengthM, prototype.Geometry.CompressionRatio)
        }).ToArray();
        result = result with { Cylinders = cylinders };
        result.Validate();
        return result;
    }

    private void ApplyGeometry_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null) return;
        try
        {
            double bore = Number(BoreBox) / 1000, stroke = Number(StrokeBox) / 1000,
                rod = Number(RodBox) / 1000, mass = Number(MassBox);
            string scope = SelectedTag(ScopeBox);
            string target = TargetBox.SelectedItem as string ?? "";
            bool Applies(GeneralizedCylinder c) => scope switch
            {
                "All" => true,
                "Bank" => c.BankId == target,
                "Row" => c.RowId == target,
                "Cylinder" => c.Id == target,
                _ => false
            };
            var updated = configuration.Architecture.Cylinders.Select(c => Applies(c)
                ? c with { BoreM = bore, StrokeM = stroke, RodLengthM = rod, ReciprocatingMassKg = mass } : c).ToArray();
            var arch = configuration.Architecture with { Cylinders = updated };
            arch.Validate();
            var gases = configuration.Cylinders.Select((c, i) => Applies(configuration.Architecture.Cylinders[i])
                ? c with { Geometry = new(bore, stroke, rod, c.Geometry.CompressionRatio) } : c).ToArray();
            configuration = configuration with { Architecture = arch, Cylinders = gases };
            configuration.Validate();
            lastResult = null;
            Populate();
            StatusText.Text = $"Geometría aplicada a {updated.Count(Applies)} cilindro(s); fases y asociaciones de muñequilla conservadas.";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or FormatException)
        { StatusText.Text = error.Message; }
    }

    private void Scope_Changed(object sender, SelectionChangedEventArgs e) => UpdateTargets();

    private void EditNetwork_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null || !RunButton.IsEnabled) return;
        try
        {
            var editor = new PhysicalGasEditor(configuration) { Owner = this };
            if (editor.ShowDialog() != true || editor.Result is null) return;
            configuration = editor.Result;
            lastResult = null;
            Populate();
            StatusText.Text = $"Red física verificada · {configuration.PhysicalNetwork!.Nodes.Count} componentes.";
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            StatusText.Text = error.Message;
        }
    }

    private void EditSupercharging_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null || !RunButton.IsEnabled) return;
        try
        {
            var editor = new SuperchargingEditor(configuration) { Owner = this };
            if (editor.ShowDialog() != true || editor.Result is null) return;
            configuration = editor.Result;
            configuration.Validate();
            lastResult = null;
            Populate();
            string mode = configuration.PrescribedBoost is not null ? "admisión prescrita (sin trabajo de compresor)"
                : configuration.TurboShafts.Count > 0 ? "turbocompresor en red gaseosa"
                : configuration.HasSupercharging ? "compresor mecánico en red gaseosa" : "atmosférico";
            StatusText.Text = $"Sobrealimentación aplicada: {mode}.";
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException)
        {
            StatusText.Text = error.Message;
        }
    }

    private void Grouping_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (populating || configuration is null || configuration.PhysicalNetwork is not null) return;
        try
        {
            var oldIn = configuration.IntakeGroups.FirstOrDefault()?.Side;
            var oldOut = configuration.ExhaustGroups.FirstOrDefault()?.Side;
            configuration = BuildGasConfiguration(configuration.Architecture, configuration.TemplateCylinder,
                ReadGrouping(IntakeGroupingBox), ReadGrouping(ExhaustGroupingBox), oldIn, oldOut);
            lastResult = null;
            RefreshAdvanced();
            StatusText.Text = "Grupos de colectores y ramas actualizados.";
            RefreshSummary();
        }
        catch (ArgumentException error) { StatusText.Text = error.Message; }
    }

    private void UpdateTargets()
    {
        if (configuration is null || TargetBox is null) return;
        string scope = SelectedTag(ScopeBox);
        var items = scope switch
        {
            "Bank" => configuration.Architecture.Cylinders.Select(c => c.BankId).Distinct().Order().ToArray(),
            "Row" => configuration.Architecture.Cylinders.Select(c => c.RowId).Distinct().Order().ToArray(),
            "Cylinder" => configuration.Architecture.Cylinders.Select(c => c.Id).ToArray(),
            _ => new[] { "Todos" }
        };
        TargetBox.ItemsSource = items;
        TargetBox.SelectedIndex = 0;
    }

    private void Populate()
    {
        if (configuration is null) return;
        populating = true;
        var c = configuration.Architecture.Cylinders[0];
        BoreBox.Text = Fmt(c.BoreM * 1000); StrokeBox.Text = Fmt(c.StrokeM * 1000);
        RodBox.Text = Fmt(c.RodLengthM * 1000); MassBox.Text = Fmt(c.ReciprocatingMassKg);
        IntakeGroupingBox.SelectedItem = FindGrouping(IntakeGroupingBox, InferGrouping(configuration, true));
        ExhaustGroupingBox.SelectedItem = FindGrouping(ExhaustGroupingBox, InferGrouping(configuration, false));
        CylinderGrid.ItemsSource = configuration.Architecture.Cylinders.Select((x, i) => new CylinderRow(
            i + 1, x.Id, x.BankId, x.RowId, x.StationId, x.AxisFromVerticalDeg, x.CrankPhaseDeg,
            x.CyclePhaseDeg, x.AxialStationM * 1000, x.PinGroupId, x.BoreM * 1000, x.StrokeM * 1000,
            x.RodLengthM * 1000, x.ReciprocatingMassKg,
            configuration.Assignments[i].IntakeGroupId ?? "(rama independiente)",
            configuration.Assignments[i].ExhaustGroupId ?? "(rama independiente)" )).ToArray();
        RpmBox.Text = Fmt(configuration.TemplateCylinder.Speeds.Values().First());
        var speeds = configuration.TemplateCylinder.Speeds;
        FinalRpmBox.Text = speeds.End != speeds.Start ? Fmt(speeds.End) : "";
        RpmStepBox.Text = speeds.End != speeds.Start ? Fmt(speeds.Step) : "500";
        MaximumCyclesBox.Text = Fmt(configuration.TemplateCylinder.Solver.MaximumCycles);
        PeriodicToleranceBox.Text = configuration.TemplateCylinder.Solver.PeriodicTolerance.ToString("G", CultureInfo.InvariantCulture);
        IntakeGroupingBox.IsEnabled = ExhaustGroupingBox.IsEnabled = ApplyConnectionsButton.IsEnabled =
            configuration.PhysicalNetwork is null;
        CylinderSelector.ItemsSource = configuration.Architecture.Cylinders.Select(x => x.Id).ToArray();
        CylinderSelector.SelectedIndex = 0;
        CrankPinGrid.ItemsSource = configuration.Architecture.CrankPins.Select(p => new CrankPinRow(p.Id,
            p.MainPhaseDeg, p.AxialCenterM * 1000,
            string.Join(" / ", p.Journals.Select(j => $"{j.CylinderId} ({j.AngularOffsetDeg:+0.###;-0.###}°, {j.AxialOffsetM * 1000:+0.###;-0.###} mm)")))).ToArray();
        SplitAngleBox.Text = Fmt(configuration.Architecture.SplitPinOffsetDeg);
        SplitAxialBox.Text = Fmt(configuration.Architecture.CrankPins.FirstOrDefault()?.Journals.Sum(j => Math.Abs(j.AxialOffsetM)) * 1000 ?? 0);
        ApplyCrankGeometryButton.IsEnabled = configuration.Architecture.CrankPins.Count > 0;
        populating = false;
        UpdateTargets();
        DrawArchitecture();
        RefreshAdvanced();
        RefreshSummary();
        TotalsText.Text = lastResult is null ? "Todavía no hay resultados." : ResultSummary(lastResult);
        ResultGrid.ItemsSource = lastResult?.Points.LastOrDefault()?.Cylinders.Select(x => new ResultRow(
            x.CylinderNumber, x.FiringOffsetDeg, x.NetWorkJ, x.IndicatedPowerW, x.BrakePowerW,
            x.PeakPressurePa / 1e5, x.PeriodicError)).ToArray();
        PopulatePlotSelectors();
        PopulateTurboResults();
    }

    private void PopulateTurboResults()
    {
        string? previous = TurboResultShaft.SelectedItem as string;
        int? previousRpm = TurboResultRpm.SelectedItem as int?;
        var ids = configuration?.TurboShafts.Select(s => s.Id).ToArray() ?? [];
        TurboResultsTab.Visibility = ids.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        TurboResultShaft.ItemsSource = ids;
        TurboResultShaft.SelectedItem = ids.Contains(previous) ? previous : ids.FirstOrDefault();
        int[] speeds = lastResult?.Points.Select(p => p.Rpm).ToArray() ?? [];
        TurboResultRpm.ItemsSource = speeds;
        if (previousRpm is int rpm && speeds.Contains(rpm)) TurboResultRpm.SelectedItem = rpm;
        else TurboResultRpm.SelectedIndex = speeds.Length - 1;
        RefreshTurboResults();
    }

    private void TurboResultSelectionChanged(object sender, SelectionChangedEventArgs e) => RefreshTurboResults();

    private void RefreshTurboResults()
    {
        if (TurboResultGrid is null) return;
        TurboResultGrid.ItemsSource = null;
        TurboResultBalance.Text = "Todavía no hay resultados para este régimen.";
        if (TurboResultShaft.SelectedItem is not string id || TurboResultRpm.SelectedItem is not int rpm ||
            configuration?.PhysicalNetwork is not { } graph || lastResult?.Points.FirstOrDefault(p => p.Rpm == rpm) is not { } point)
            return;
        if (point.Supercharging is not { } summary || summary.TurboShafts.FirstOrDefault(s => s.Id == id) is not { } rotor)
        {
            TurboResultBalance.Text = point.Detail ?? point.Status.ToString();
            return;
        }
        var compressor = graph.Links.Single(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft } c && c.TurboShaftId == id);
        var turbine = graph.Links.Single(l => l.Component is { Kind: GasLinkComponentKind.Turbine } c && c.TurboShaftId == id);
        var gate = TurbocompressorNetworkBuilder.FindWastegate(graph, turbine);
        var componentIds = graph.Links.Where(l => l.Id == compressor.Id || l.Id == turbine.Id || l.Id == gate?.Id ||
            l.From == compressor.To && l.Component?.Kind == GasLinkComponentKind.Intercooler).Select(l => l.Id).ToHashSet();
        double frequency = rpm / 120.0;
        TurboResultBalance.Text = $"{rotor.SpeedRpm:F0} RPM · residuo medio {rotor.CycleMeanNetPowerW:G5} W · " +
            $"cojinetes {rotor.BearingLossJPerCycle * frequency:G5} W · Δ energía {rotor.EnergyChangeJ:G5} J";
        TurboResultGrid.ItemsSource = summary.Links.Where(l => componentIds.Contains(l.LinkId)).Select(l => new
        {
            Componente = l.Kind, Dominio = l.DomainStatus, Caudal_medio_kg_s = l.AverageMassFlowKgPerS,
            Potencia_compresor_W = l.ShaftWorkJPerCycle * frequency, Potencia_turbina_W = l.TurbineShaftWorkJPerCycle * frequency,
            Pérdida_W = l.MechanicalLossJPerCycle * frequency, Calor_al_gas_W = l.HeatIntoGasJPerCycle * frequency,
            Entrada_bar = l.EndOfCycle?.InletPressurePa / 1e5, Salida_bar = l.EndOfCycle?.OutletPressurePa / 1e5,
            Entrada_K = l.EndOfCycle?.InletTemperatureK, Nodo_salida_K = l.EndOfCycle?.OutletTemperatureK,
            Apertura_final = l.EndOfCycle?.OpeningFraction, Relación_final = l.EndOfCycle?.PressureRatio,
            Rendimiento_final = l.EndOfCycle?.IsentropicEfficiency, Diagnóstico = l.Detail
        }).ToArray();
    }

    private void RefreshSummary()
    {
        if (configuration is null) return;
        var a = configuration.Architecture;
        string layout = a.Layout switch
        {
            GeneralizedLayout.Inline => "En línea",
            GeneralizedLayout.Vee => "V",
            GeneralizedLayout.Boxer => "Bóxer",
            GeneralizedLayout.W => "W",
            _ => a.Layout.ToString()
        };
        string pins = a.PinMode switch
        {
            PinMode.Independent => "muñequillas independientes",
            PinMode.Shared => "muñequillas compartidas",
            PinMode.SplitPin => "muñequillas split-pin",
            _ => a.PinMode.ToString()
        };
        ArchitectureTitle.Text = $"{layout} · {a.Count} cilindros · {pins} · ciclo {a.CyclePeriodDeg}°";
        string supercharging = configuration.PrescribedBoost is { } pb
            ? $"Sobrealimentación: admisión prescrita {pb.PressurePa / 1000:F1} kPa abs ({pb.GaugePressurePa / 1000:F2} bar man.) a {pb.TemperatureK:F0} K — sin trabajo de compresor; potencia neta no realista en este modo.\n"
            : configuration.PhysicalNetwork?.Links.Any(l => l.Component is not null) == true
                ? "Sobrealimentación: " + string.Join("; ", configuration.PhysicalNetwork.Links
                    .Where(l => l.Component is not null)
                    .Select(l => $"{l.Id} {l.Component!.Kind} ×{l.Component.DriveRatio:G4}")) + "\n"
                : "Sobrealimentación: atmosférico.\n";
        SummaryText.Text = supercharging + $"Cilindrada total: {configuration.DisplacementM3 * 1e6:F1} cm³\n" +
            $"Bancadas: {string.Join(", ", a.Cylinders.Select(x => x.BankId).Distinct())}\n" +
            $"Filas: {string.Join(", ", a.Cylinders.Select(x => x.RowId).Distinct())}\n" +
            $"Orden de encendido: {string.Join(" → ", a.FiringOrder().Select(i => $"C{i}"))}\n" +
            $"Intervalos de encendido: {string.Join(" / ", a.FiringIntervalsDeg().Select(x => x.ToString("0.#", CultureInfo.InvariantCulture)))}°";
    }

    private void DrawArchitecture()
    {
        if (configuration is null) return;
        ArchitectureCanvas.Children.Clear();
        var groups = configuration.Architecture.Cylinders.GroupBy(c => c.RowId)
            .OrderBy(g => g.Min(c => c.AxisFromVerticalDeg)).ToArray();
        ArchitectureCanvas.Width = Math.Max(640, 110 + groups.Max(g => g.Count()) * 94);
        for (int r = 0; r < groups.Length; r++)
        {
            var group = groups[r].OrderBy(c => c.AxialStationM).ToArray();
            double y = 17 + r * 49;
            var head = new TextBlock { Text = $"{group[0].RowId} · {group[0].BankId} · δ={group[0].AxisFromVerticalDeg:0.#}°",
                Width = 128, FontWeight = FontWeights.SemiBold };
            Canvas.SetLeft(head, 2); Canvas.SetTop(head, y + 3); ArchitectureCanvas.Children.Add(head);
            var line = new Line { X1 = 136, X2 = 150 + group.Length * 92, Y1 = y + 17, Y2 = y + 17,
                Stroke = SystemColors.GrayTextBrush, StrokeThickness = 1 };
            ArchitectureCanvas.Children.Add(line);
            for (int j = 0; j < group.Length; j++)
            {
                var box = new Border { Width = 52, Height = 30, CornerRadius = new CornerRadius(3),
                    Background = (Brush)FindResource("Dino2.Brushes.Panel"),
                    BorderBrush = (Brush)FindResource("Dino2.Brushes.Accent"), BorderThickness = new Thickness(1),
                    Child = new TextBlock { Text = group[j].Id, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold } };
                Canvas.SetLeft(box, 150 + j * 92); Canvas.SetTop(box, y + 2); ArchitectureCanvas.Children.Add(box);
            }
        }
        var axis = new TextBlock { Text = "Eje cigüeñal · estaciones ordenadas axialmente (Z)", FontSize = 11, Opacity = .75 };
        Canvas.SetLeft(axis, 150); Canvas.SetTop(axis, 17 + groups.Length * 49); ArchitectureCanvas.Children.Add(axis);
    }

    private void RefreshAdvanced()
    {
        if (configuration is null) return;
        var intake = new List<string> { "(rama independiente)" };
        intake.AddRange(configuration.IntakeGroups.Select(g => g.Id));
        var exhaust = new List<string> { "(rama independiente)" };
        exhaust.AddRange(configuration.ExhaustGroups.Select(g => g.Id));
        IntakeAssignmentBox.ItemsSource = intake; ExhaustAssignmentBox.ItemsSource = exhaust;
        if (CylinderSelector.SelectedIndex < 0) CylinderSelector.SelectedIndex = 0;
        UpdateAssignmentEditors();
    }

    private void Cylinder_Changed(object sender, SelectionChangedEventArgs e)
    {
        UpdateAssignmentEditors();
    }

    private void UpdateAssignmentEditors()
    {
        if (configuration is null || CylinderSelector.SelectedIndex < 0 || IntakeAssignmentBox is null) return;
        int i = CylinderSelector.SelectedIndex;
        var a = configuration.Assignments[i];
        IntakeAssignmentBox.SelectedItem = a.IntakeGroupId ?? "(rama independiente)";
        ExhaustAssignmentBox.SelectedItem = a.ExhaustGroupId ?? "(rama independiente)";
    }

    private void ApplyAssignment_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null || CylinderSelector.SelectedIndex < 0) return;
        string? Read(ComboBox box) => box.SelectedItem as string is { } id && id != "(rama independiente)" ? id : null;
        configuration = configuration.WithAssignment(CylinderSelector.SelectedIndex,
            new(Read(IntakeAssignmentBox), Read(ExhaustAssignmentBox)));
        configuration.Validate(); lastResult = null; Populate();
        StatusText.Text = $"Asignación de gas actualizada para {configuration.Architecture.Cylinders[CylinderSelector.SelectedIndex].Id}.";
    }

    private void ApplyCrankGeometry_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null || configuration.Architecture.CrankPins.Count == 0) return;
        try
        {
            double split = Number(SplitAngleBox), separation = Number(SplitAxialBox) / 1000;
            if (split <= 0 || split >= 180 || separation <= 0)
                throw new ArgumentException("El split debe estar entre 0° y 180° y la separación axial debe ser positiva.");
            var cylinders = configuration.Architecture.Cylinders.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var pins = new List<CrankPinAssembly>();
            foreach (var pin in configuration.Architecture.CrankPins)
            {
                var journals = new[]
                {
                    pin.Journals[0] with { AngularOffsetDeg = -split / 2, AxialOffsetM = -separation / 2 },
                    pin.Journals[1] with { AngularOffsetDeg = split / 2, AxialOffsetM = separation / 2 }
                };
                foreach (var journal in journals)
                {
                    var cylinder = cylinders[journal.CylinderId];
                    double phase = Wrap360(pin.MainPhaseDeg + journal.AngularOffsetDeg);
                    double eventResidue = Wrap360(cylinder.AxisFromVerticalDeg - phase);
                    double cycleTurn = cylinder.CyclePhaseDeg >= 360 ? 360 : 0;
                    cylinders[journal.CylinderId] = cylinder with
                    {
                        CrankPhaseDeg = phase,
                        AxialStationM = pin.AxialCenterM + journal.AxialOffsetM,
                        CyclePhaseDeg = eventResidue + cycleTurn
                    };
                }
                pins.Add(pin with { Journals = journals });
            }
            var architecture = configuration.Architecture with
            {
                SplitPinOffsetDeg = split,
                CrankPins = pins,
                Cylinders = configuration.Architecture.Cylinders.Select(c => cylinders[c.Id]).ToArray()
            };
            architecture.Validate();
            configuration = configuration with { Architecture = architecture };
            configuration.Validate();
            lastResult = null;
            Populate();
            StatusText.Text = $"Split de {split:G4}° y separación axial de {separation * 1000:G4} mm aplicados a {pins.Count} tiros.";
        }
        catch (Exception error) when (error is ArgumentException or FormatException or KeyNotFoundException)
        { StatusText.Text = error.Message; Populate(); }
    }

    private void Verify_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null) { StatusText.Text = "Creá una plantilla antes de verificar."; return; }
        try
        {
            configuration.Validate();
            var intervals = configuration.Architecture.FiringIntervalsDeg();
            string extra = "";
            if (configuration.PrescribedBoost is not null)
                extra += " Advertencia: admisión prescrita — la potencia neta no incluye el trabajo de generar la presión.";
            if (configuration.PhysicalNetwork is { } network)
            {
                foreach (var link in network.Links.Where(l => l.Component is not null))
                {
                    var component = link.Component!;
                    if (component.Kind == GasLinkComponentKind.CompressorCentrifugal && component.Map is { } map)
                    {
                        if (map.Metadata.DataKind == CompressorMapDataKind.Synthetic)
                            extra += $" Advertencia: {link.Id} usa un mapa SINTÉTICO (no datos de fabricante).";
                        double maxShaft = configuration.TemplateCylinder.Speeds.Values().Max() * component.DriveRatio;
                        if (maxShaft > map.MaximumSpeedRpm)
                            extra += $" Advertencia: {link.Id} puede superar la velocidad corregida máxima del mapa ({maxShaft:F0} > {map.MaximumSpeedRpm:F0} RPM de eje).";
                        if (component.MaximumShaftSpeedRpm > 0 && maxShaft > component.MaximumShaftSpeedRpm)
                            extra += $" Advertencia: {link.Id} puede exceder su régimen máximo declarado.";
                    }
                    if (component.Kind == GasLinkComponentKind.CompressorRoots)
                        extra += $" Nota: {link.Id} (Roots) sin compresión interna; dominio lumped habitual PR≤3.";
                }
            }
            StatusText.Text = $"Modelo válido · {configuration.Count} cilindros · {configuration.IntakeGroups.Count} grupos de admisión / {configuration.ExhaustGroups.Count} de escape · encendidos {intervals.Min():G5}–{intervals.Max():G5}°.{extra}";
        }
        catch (ArgumentException error) { StatusText.Text = "Modelo inválido: " + error.Message; }
    }

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null) { CreateTemplate_Click(sender, e); if (configuration is null) return; }
        try
        {
            double start = Number(RpmBox);
            bool single = string.IsNullOrWhiteSpace(FinalRpmBox.Text);
            var config = WithRequestedRpm(configuration, start, single ? start : Number(FinalRpmBox),
                single ? 1 : Number(RpmStepBox));
            double maximumCycles = Number(MaximumCyclesBox), tolerance = Number(PeriodicToleranceBox);
            if (maximumCycles != Math.Truncate(maximumCycles) || maximumCycles is < 3 or > 200)
                throw new ArgumentException("Los ciclos máximos deben ser un entero entre 3 y 200.");
            var original = configuration.TemplateCylinder.Solver;
            config = config with { Cylinders = config.Cylinders.Select(c => c with { Solver = c.Solver with
            {
                MaximumCycles = maximumCycles == original.MaximumCycles ? c.Solver.MaximumCycles : (int)maximumCycles,
                PeriodicTolerance = tolerance == original.PeriodicTolerance ? c.Solver.PeriodicTolerance : tolerance
            } }).ToArray() };
            config.Validate();
            EditorRoot.IsEnabled = false;
            StatusText.Text = "Simulación multicilíndrica en curso…";
            runTask = RunAsync(config);
        }
        catch (Exception error) when (error is ArgumentException or FormatException or InvalidOperationException)
        { StatusText.Text = error.Message; }
    }

    private async Task RunAsync(GeneralizedFourStrokeConfiguration config)
    {
        using var cancellation = new CancellationTokenSource();
        runCancellation = cancellation;
        try
        {
            var result = await Task.Run(() => MultiSimulator.Run(config, cancellation.Token), cancellation.Token);
            configuration = config; lastResult = result;
            Populate();
            int converged = result.Points.Count(p => p.Status == MultiStatus.Converged);
            StatusText.Text = result.Points.Count == 1
                ? ResultSummary(result)
                : $"Regímenes convergidos: {converged}/{result.Points.Count}. Elegí un régimen en Gráficas.";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) { StatusText.Text = "Simulación fallida: " + error.Message; }
        finally { runCancellation = null; EditorRoot.IsEnabled = true; }
    }

    private static GeneralizedFourStrokeConfiguration WithRequestedRpm(GeneralizedFourStrokeConfiguration config,
        double start, double end, double step)
    {
        if (new[] { start, end, step }.Any(value => value != Math.Truncate(value) || value < 1 || value > 10000))
            throw new ArgumentException("El régimen y el paso deben expresarse en RPM enteras.");
        var speeds = new RpmRange((int)start, (int)end, (int)step);
        speeds.Validate();
        var cylinders = config.Cylinders.Select(c => c with { Speeds = speeds }).ToArray();
        return config with { Cylinders = cylinders };
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (projectPath is null) { SaveAs_Click(sender, e); return; }
        SaveProject(projectPath);
    }

    private void ExportGeneralized_Click(object sender, RoutedEventArgs e)
    {
        if (lastResult is not { } result) { StatusText.Text = "Simulá el motor antes de exportar."; return; }
        var dialog = new SaveFileDialog { Filter = "Archivo de datos CSV (*.zip)|*.zip",
            DefaultExt = ".zip", FileName = "trazas-multicilindricas.zip" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            GeneralizedTraceCsv.Save(dialog.FileName, result);
            StatusText.Text = $"Datos exportados: {dialog.FileName}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = error.Message;
        }
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        if (configuration is null) { CreateTemplate_Click(sender, e); if (configuration is null) return; }
        var dialog = new SaveFileDialog { Filter = "Proyecto Dino2 4T multicilíndrico (*.d4m)|*.d4m", DefaultExt = ".d4m",
            FileName = "motor-multicilindrico.d4m" };
        if (dialog.ShowDialog(this) == true) SaveProject(dialog.FileName);
    }

    private void SaveProject(string path)
    {
        if (configuration is null) return;
        try
        {
            GeneralizedFourStrokeFiles.Save(path, new(configuration) { LastResult = lastResult,
                PlotSelection = CapturePlotSelection() });
            projectPath = path; StatusText.Text = $"Proyecto guardado: {path}";
            UxPreferences.Current.AddRecent(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { StatusText.Text = "No se pudo guardar: " + error.Message; }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Proyecto Dino2 4T multicilíndrico (*.d4m)|*.d4m|JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) == true) OpenProject(dialog.FileName);
    }

    private void OpenProject(string path)
    {
        if (runCancellation is not null) { StatusText.Text = "Esperá a que termine el cálculo antes de abrir otro proyecto."; return; }
        try
        {
            var project = GeneralizedFourStrokeFiles.Load(path);
            configuration = project.Current; lastResult = project.LastResult; projectPath = path;
            SelectTemplate(configuration.Architecture);
            Populate();
            RestorePlotSelection(project.PlotSelection);
            StatusText.Text = $"Proyecto reabierto: {path}";
            UxPreferences.Current.AddRecent(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        { StatusText.Text = "No se pudo abrir: " + error.Message; }
    }

    private static GasGrouping ReadGrouping(ComboBox box) => Enum.Parse<GasGrouping>(SelectedTag(box));
    private static string SelectedTag(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "";
    private static ComboBoxItem? FindGrouping(ComboBox box, GasGrouping grouping) => box.Items.OfType<ComboBoxItem>()
        .FirstOrDefault(i => i.Tag?.ToString() == grouping.ToString());
    private static GasGrouping InferGrouping(GeneralizedFourStrokeConfiguration config, bool intake)
    {
        var groups = intake ? config.IntakeGroups : config.ExhaustGroups;
        if (groups.Count == 0) return GasGrouping.Individual;
        if (groups.Count == 1) return GasGrouping.Common;
        if (groups.Select(g => g.Id).All(id => id.StartsWith(intake ? "intake-" : "exhaust-", StringComparison.Ordinal)))
        {
            var suffix = groups.Select(g => g.Id[(intake ? "intake-" : "exhaust-").Length..]).ToHashSet();
            var banks = config.Architecture.Cylinders.Select(c => c.BankId).ToHashSet();
            var rows = config.Architecture.Cylinders.Select(c => c.RowId).ToHashSet();
            return suffix.SetEquals(banks) ? GasGrouping.ByBank : suffix.SetEquals(rows) ? GasGrouping.ByRow : GasGrouping.Common;
        }
        return GasGrouping.ByRow;
    }

    private static string ResultSummary(GeneralizedMultiResult result)
    {
        var p = result.Points.LastOrDefault();
        if (p is null || p.Metrics is null) return p?.Detail ?? "Sin puntos de resultado.";
        var m = p.Metrics;
        string status = p.Status switch
        {
            MultiStatus.Converged => "Convergido",
            MultiStatus.NotPeriodic => "No periódico",
            MultiStatus.OutsideDomain => "Fuera del dominio",
            MultiStatus.NumericalFailure => "Fallo numérico",
            _ => p.Status.ToString()
        };
        string extra = "";
        if (p.Supercharging is { } summary)
        {
            if (summary.PrescribedMode)
                extra += "\nAdmisión prescrita: la potencia neta NO incluye el coste del compresor (modo de referencia).";
            else if (summary.Links.Count > 0)
            {
                var plenums = p.Cycle.FirstOrDefault()?.NetworkNodes?
                    .Where(kv => kv.Key.Contains("Intake") && !kv.Key.EndsWith("boundary") && !kv.Key.Contains("duct"))
                    .Select(kv => kv.Key).ToArray() ?? [];
                string boostText = plenums.Length > 0
                    ? $" · admisión media {p.Cycle.Average(s => plenums.Average(id => s.NetworkNodes![id].PressurePa)) / 1000:F1} kPa a {p.Cycle.Average(s => plenums.Average(id => s.NetworkNodes![id].TemperatureK)):F1} K"
                    : "";
                extra += $"\nCompresor: trabajo al eje {summary.CompressorWorkJPerCycle:F2} J/ciclo · {summary.CompressorPowerW / 1000:F2} kW absorbidos" +
                    $"{boostText} · estado del punto: {summary.WorstDomainStatus}" +
                    (summary.WorstDomainStatus != CompressorDomainStatus.Inside
                        ? " (fuera del dominio del mapa en parte del ciclo: ver editor)" : "");
                if (summary.TurboShafts.Count > 0)
                {
                    string shafts = string.Join("; ", summary.TurboShafts.Select(s =>
                        $"{s.Id}: {s.SpeedRpm:F0} rpm · residuo medio {s.CycleMeanNetPowerW:F3} W"));
                    extra += $"\nTurbo: turbina {summary.TurbineShaftWorkJPerCycle:F2} J/ciclo · compresor {summary.TurboCompressorWorkJPerCycle:F2} J/ciclo · ejes [{shafts}]";
                }
            }
        }
        return $"{status} · {p.Rpm} RPM · {p.Cycles} ciclos · error de periodicidad {p.PeriodicError:G4}\n" +
            $"Potencia al eje {m.BrakePowerW / 1000:F2} kW · par {m.BrakeTorqueNm:F2} N·m · BMEP {m.BmepPa / 1e5:F2} bar · consumo {m.FuelKgPerCycle:G5} kg/ciclo{extra}";
    }

    private static double Number(TextBox box)
    {
        if ((!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value) &&
             !double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) || !double.IsFinite(value))
            throw new FormatException($"Valor no válido: {box.Text}");
        return value;
    }
    private static string Fmt(double value) => value.ToString("0.####", CultureInfo.CurrentCulture);
    private static double Wrap360(double angle) => ((angle % 360) + 360) % 360;

    public void OpenProjectFromPath(string path) => OpenProject(path);
    public void SaveProjectToPath(string path) => SaveProject(path);
    internal Task? CurrentRunTask => runTask;

    private void SelectTemplate(GeneralizedArchitecture architecture)
    {
        int index = architecture.Layout switch
        {
            GeneralizedLayout.Vee when architecture.Count == 4 => 0,
            GeneralizedLayout.Vee when architecture.Count == 6 => 1,
            GeneralizedLayout.Vee when architecture.Count == 8 => 2,
            GeneralizedLayout.Vee when architecture.Count == 10 => 3,
            GeneralizedLayout.Vee when architecture.Count == 12 => 4,
            GeneralizedLayout.Vee when architecture.Count == 16 => 5,
            GeneralizedLayout.W when architecture.Count == 12 && architecture.PinMode == PinMode.SplitPin => 7,
            GeneralizedLayout.W when architecture.Count == 12 => 6,
            GeneralizedLayout.W when architecture.Count == 16 => 8,
            GeneralizedLayout.Boxer when architecture.Count == 12 => 9,
            GeneralizedLayout.Inline when architecture.Count == 4 => 10,
            _ => -1
        };
        TemplateBox.SelectedIndex = index;
    }

    private sealed record CylinderRow(int Number, string Id, string Bank, string Row, string Station,
        double AxisDeg, double CrankPhaseDeg, double FiringCycleDeg, double AxialPositionMm, string PinGroup,
        double BoreMm, double StrokeMm, double RodMm, double ReciprocatingMassKg, string IntakeGroup, string ExhaustGroup);
    private sealed record CrankPinRow(string Id, double MainPhaseDeg, double AxialCenterMm, string Journals);
    private sealed record ResultRow(int Cylinder, double FiringOffsetDeg, double NetWorkJ, double IndicatedPowerW,
        double BrakePowerW, double PeakPressureBar, double PeriodicError);
}
