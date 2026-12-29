using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Storage;

namespace Dino2.Desktop;

internal sealed class FourStrokeWorkspacePanel : DockPanel
{
    private sealed record Row(Guid Id, string Variant, string Reference, string Numerics, string State, string Archive);
    private sealed record Quality(string Variant, int Rpm, string Status, double? Power, double? Delta, string? Percent,
        string Assessment, double? Mass, double? Energy, string Details);

    private readonly FourStrokeWindow owner;
    private readonly DataGrid variants = Grid("Variantes");
    private readonly DataGrid differences = Grid("Cambios de configuración respecto a la referencia");
    private readonly DataGrid quality = Grid("Calidad por régimen");
    private readonly DataGrid attachments = Grid("Archivos del proyecto");
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    private readonly Button archive;
    private EngineeringProject? value;
    private bool populating;
    internal ScientificPlot Overlay { get; } = new() { MinHeight = 230, XLabel = "RPM" };
    internal Guid? Selected => (variants.SelectedItem as Row)?.Id;

    internal FourStrokeWorkspacePanel(FourStrokeWindow owner)
    {
        this.owner = owner;
        Margin = new Thickness(8);
        var tools = new WrapPanel();
        Button(tools, "Asistente de motor…", owner.CreateWorkshopProject);
        Button(tools, "Diseño 4T: levas, dinámica, tapa y Pareto…", owner.OpenFourStrokeDesign);
        Button(tools, "Integrar motor abierto", owner.StartWorkshop);
        Button(tools, "Abrir variante", () => WithSelection(owner.ActivateVariant));
        Button(tools, "Duplicar…", () => WithSelection(owner.DuplicateVariant));
        Button(tools, "Renombrar…", () => WithSelection(owner.RenameVariant));
        Button(tools, "Usar como referencia", () => WithSelection(owner.PromoteVariant));
        archive = Button(tools, "Archivar variante…", () => WithSelection(owner.ToggleVariantArchive));
        Button(tools, "Habilitar o quitar numérica propia…", () => WithSelection(owner.ToggleNumericalOverride));
        Button(tools, "Compartir numérica de la variante activa…", owner.ShareCurrentNumerics);
        Button(tools, "Recalcular resultados pendientes", owner.RecalculateWorkspace);
        Button(tools, "Unidades de proyecto…", owner.ChangeWorkshopUnits);
        Button(tools, "Guardar plantilla…", owner.ExportWorkshopTemplate);
        Button(tools, "Usar plantilla…", owner.LoadWorkshopTemplate);
        Button(tools, "Exportar informe…", owner.ExportWorkshopReport);
        SetDock(tools, Dock.Top);
        Children.Add(tools);
        SetDock(status, Dock.Top);
        Children.Add(status);
        ResultPresentation.SetColumns(variants,
            ("Variant", "Variante", null), ("Reference", "Papel", null), ("Numerics", "Numérica", null),
            ("State", "Resultado", null), ("Archive", "Archivo", null));
        variants.MaxHeight = 155;
        SetDock(variants, Dock.Top);
        Children.Add(variants);
        ResultPresentation.SetColumns(differences, ("Parameter", "Parámetro (SI)", null), ("Reference", "Referencia", null), ("Variant", "Variante", null));
        ResultPresentation.SetColumns(quality, ("Variant", "Variante", null), ("Rpm", "RPM", null), ("Status", "Estado", null),
            ("Power", "Potencia (unidad del proyecto)", "G5"), ("Delta", "Δ potencia", "G5"), ("Percent", "Δ %", null),
            ("Assessment", "Contraste", null), ("Mass", "Balance masa [kg]", "E2"),
            ("Energy", "Balance energía [J]", "E2"), ("Details", "Detalle", null));
        ResultPresentation.SetColumns(attachments, ("Name", "Archivo", null), ("Kind", "Tipo", null), ("Sha256", "SHA-256", null));
        var assetPane = new DockPanel();
        var assetTools = new WrapPanel();
        Button(assetTools, "Vincular estudio…", () => owner.AddWorkshopFile(EngineeringAttachmentKind.Study));
        Button(assetTools, "Vincular campaña…", () => owner.AddWorkshopFile(EngineeringAttachmentKind.CalibrationCampaign));
        Button(assetTools, "Vincular campo 1D…", () => owner.AddWorkshopFile(EngineeringAttachmentKind.PressureField));
        Button(assetTools, "Conservar campo 1D del régimen", owner.CaptureWorkshopPressure);
        Button(assetTools, "Ver campo 1D", () =>
        {
            if (attachments.SelectedItem is EngineeringAttachment item) owner.OpenWorkshopPressure(item);
        });
        Button(assetTools, "Extraer archivo…", () =>
        {
            if (attachments.SelectedItem is EngineeringAttachment item) owner.ExtractWorkshopFile(item);
        });
        SetDock(assetTools, Dock.Top);
        assetPane.Children.Add(assetTools);
        assetPane.Children.Add(attachments);

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Curvas", Content = Overlay });
        tabs.Items.Add(new TabItem { Header = "Diferencias", Content = differences });
        tabs.Items.Add(new TabItem { Header = "Calidad por RPM", Content = quality });
        tabs.Items.Add(new TabItem { Header = "Estudios, campañas y campos", Content = assetPane });
        Children.Add(tabs);
        variants.SelectionChanged += (_, _) => { if (!populating) UpdateSelection(); };
        variants.MouseDoubleClick += (_, _) => WithSelection(owner.ActivateVariant);
        Overlay.ReferenceRequested += owner.SelectWorkRpm;
    }

    private void WithSelection(Action<Guid> action)
    {
        if (Selected is { } id) action(id);
    }

    private static DataGrid Grid(string name)
    {
        var result = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, MinColumnWidth = 76 };
        AutomationProperties.SetName(result, name);
        return result;
    }

    private static Button Button(Panel panel, string name, Action action)
    {
        var button = new Button { Content = name, Margin = new Thickness(2) };
        button.Click += (_, _) => action();
        panel.Children.Add(button);
        return button;
    }

    internal void Display(EngineeringProject? project, string? message = null)
    {
        value = project;
        Guid? selected = Selected;
        populating = true;
        var rows = project?.Variants.Select(v => new Row(v.Id, v.Name,
            (v.Id == project.Reference ? "Referencia " : "") + (v.Id == project.Active ? "· En edición" : ""),
            v.NumericalOverride ? "Propia" : "Compartida",
            project.CurrentResult(v) is not null ? "Vigente" : v.Result is not null ? "Histórico · recalcular" : "Pendiente",
            v.Archived ? "Archivada" : "")).ToArray() ?? [];
        variants.ItemsSource = rows;
        variants.SelectedItem = rows.FirstOrDefault(p => p.Id == selected) ?? rows.FirstOrDefault(p => p.Id == project?.Active);
        populating = false;
        UpdateSelection();
        status.Text = message ?? (project is null ? "Abrí el asistente o duplicá la configuración activa para empezar el proyecto." :
            $"Referencia {project.Find(project.Reference).Name} · {rows.Count(x => x.State == "Vigente")} resultados vigentes.");
        if (project is null) { Overlay.SetLines([]); return; }
        DisplayPreferences.Current.SetPowerUnit(project.Display.Power == "HP", persist: false);
        Overlay.Caption = "Potencia al cigüeñal [kW]";
        Overlay.SetLines(project.Variants.Where(v => !v.Archived).Select(v => (v, result: project.CurrentResult(v)))
            .Where(x => x.result is not null).Select(x =>
            {
                var byRpm = x.result!.Points.ToDictionary(p => p.Rpm);
                var samples = x.result.Configuration.Speeds.Values().Select(rpm => new Point(rpm,
                    byRpm.TryGetValue(rpm, out var p) ? p.BrakePowerW / 1000 : double.NaN)).ToArray();
                return new PlotLine(x.v.Name, samples, ColorFor(x.v.Color), x.v.Id == project.Reference, MarkersOnly: samples.Length == 1);
            }).ToArray());
        PopulateQuality(project);
    }

    private static Brush ColorFor(int index)
    {
        Brush[] colors = [Brushes.SteelBlue, Brushes.DarkOrange, Brushes.SeaGreen, Brushes.MediumVioletRed,
            Brushes.DarkCyan, Brushes.Indigo, Brushes.Sienna, Brushes.DarkSlateGray];
        return colors[index % colors.Length];
    }

    private void UpdateSelection()
    {
        if (value is null || Selected is not { } id)
        {
            differences.ItemsSource = null;
            attachments.ItemsSource = null;
            quality.ItemsSource = null;
            archive.IsEnabled = false;
            return;
        }
        var selected = value.Find(id);
        var basis = value.Find(value.Reference);
        archive.Content = selected.Archived ? "Restaurar variante" : "Archivar variante…";
        archive.IsEnabled = selected.Id != basis.Id && selected.Id != value.Active;
        differences.ItemsSource = EngineeringReport.Differences(value.Effective(basis), value.Effective(selected)).ToArray();
        attachments.ItemsSource = value.Attachments.Where(item => item.Variant == id).ToArray();
    }

    private void PopulateQuality(EngineeringProject project)
    {
        var a = project.CurrentResult(project.Find(project.Reference));
        string unit = project.Display.Power;
        var rows = new List<Quality>();
        foreach (var variant in project.Variants.Where(v => !v.Archived))
        {
            if (project.CurrentResult(variant) is not { } run) continue;
            foreach (int rpm in run.Configuration.Speeds.Values())
            {
                var point = run.Points.FirstOrDefault(p => p.Rpm == rpm);
                var baseline = a?.Points.FirstOrDefault(p => p.Rpm == rpm);
                double? delta = baseline is null || point is null ? null : point.BrakePowerW - baseline.BrakePowerW;
                string assessment = project.Reference == variant.Id ? "Referencia" : "Mejora sin comprobar";
                if (project.Reference != variant.Id && project.MeshCheck(variant, rpm) is { } band)
                    assessment = $"{(band.BrakePowerW.AboveObservedVariation ? "Supera la variación observada" : "Mejora sin comprobar")} · ±{EngineeringReport.Power(band.BrakePowerW.ObservedEnvelope, project.Display):G5} {unit}";
                rows.Add(new(variant.Name, rpm, point is null ? "Sin resultado periódico" : "Periódico",
                    point is null ? null : EngineeringReport.Power(point.BrakePowerW, project.Display),
                    delta is null ? null : EngineeringReport.Power(delta.Value, project.Display),
                    delta is null || baseline is null ? null : ResultPresentation.Percent(baseline.BrakePowerW, delta.Value),
                    assessment, point?.MassResidualKg, point?.EnergyResidualJ,
                    point is null ? run.Failures.FirstOrDefault(p => p.Rpm == rpm)?.Message ?? "Sin dato" :
                    (point.BrakePowerW < 0 ? "Potencia negativa. " : "") + (point.Chemistry?.FlameCorrelationExtrapolated == true ? "Combustión extrapolada." : "")));
            }
        }
        quality.ItemsSource = rows.ToArray();
    }
}
