using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class FourStrokeWindow
{
    private EngineeringProject? workshop;
    private FourStrokeWorkspacePanel? workshopPanel;
    private bool renderWorkshop;

    private void RefreshWorkshop()
    {
        if (renderWorkshop || workshop is null) return;
        renderWorkshop = true;
        try
        {
            try { workshop = PreserveActive(workshop, ReadConfiguration()); }
            catch (ArgumentException error)
            {
                workshopPanel?.Display(workshop, "La variante activa tiene una edición pendiente. " + error.Message);
                return;
            }
            if (CurrentResult is { } result)
            {
                var active = workshop.Find(workshop.Active);
                if (EngineeringProjectFiles.Fingerprint(workshop.Effective(active)) ==
                    EngineeringProjectFiles.Fingerprint(result.Configuration))
                    workshop = workshop.Replace(active with { Result = StoredFourStrokeResult.From(result) });
            }
            if (OriginalResult is { } baseline && workshop.Reference != workshop.Active)
            {
                var reference = workshop.Find(workshop.Reference);
                if (EngineeringProjectFiles.Fingerprint(workshop.Effective(reference)) == EngineeringProjectFiles.Fingerprint(baseline.Configuration))
                    workshop = workshop.Replace(reference with { Result = StoredFourStrokeResult.From(baseline) });
            }
            if (Resolution is { } check && CurrentResult is { } b && OriginalResult is { } a && workshop.Reference != workshop.Active)
            {
                var evidence = new EngineeringMeshEvidence(EngineeringProjectFiles.Fingerprint(a.Configuration),
                    EngineeringProjectFiles.Fingerprint(b.Configuration), check);
                var prior = workshop.MeshChecks ?? [];
                if (!prior.Contains(evidence))
                    workshop = workshop with { MeshChecks = [.. prior, evidence] };
            }
            workshopPanel?.Display(workshop);
        }
        finally { renderWorkshop = false; }
    }

    internal void StartWorkshop() => Guard(() =>
    {
        if (busy) return;
        bool created = workshop is null;
        var project = GetWorkshop();
        if (created) UseWorkshop(project, true);
    });

    private EngineeringProject GetWorkshop()
    {
        var config = ReadConfiguration();
        if (workshop is null)
        {
            workshop = EngineeringProject.Import(new(config, original));
            var active = workshop.Find(workshop.Active);
            if (CurrentResult is { } current)
                workshop = workshop.Replace(active with { Result = StoredFourStrokeResult.From(current) });
            if (workshop.Reference != active.Id && OriginalResult is { } baseline)
                workshop = workshop.Replace(workshop.Find(workshop.Reference) with { Result = StoredFourStrokeResult.From(baseline) });
            workshopPanel?.Display(workshop);
        }
        var variant = workshop.Find(workshop.Active);
        if (!variant.NumericalOverride && !Equals(workshop.Numerics.Apply(config), config))
            throw new ArgumentException("La numérica de la variante activa es compartida. Aplicá los ajustes a todo el proyecto o habilitá numérica propia.");
        return workshop = workshop.Replace(variant with { Configuration = config });
    }

    private void UseWorkshop(EngineeringProject project, bool changed)
    {
        var active = project.Find(project.Active);
        var reference = project.Find(project.Reference);
        var current = project.CurrentResult(active);
        var savedReference = project.CurrentResult(reference);
        original = active.Id == reference.Id ? null : project.Effective(reference);
        OriginalResult = original is null ? null : savedReference;
        removedReference = null;
        Resolution = null;
        renderWorkshop = true;
        try
        {
            workshop = project;
            Populate(project.Effective(active));
            CurrentResult = current;
            Resolution = current is not null && savedReference is not null ? project.MeshCheck(active) : null;
            if (project.Display.SelectedRpm is { } rpm && current?.Points.Any(p => p.Rpm == rpm) == true)
            {
                TraceRpm.ItemsSource = current.Points.Select(p => p.Rpm).ToArray();
                TraceRpm.SelectedItem = rpm;
            }
            RenderResults();
            if (project.Display.SelectedAngle is { } angle) CycleMotion.Seek(angle);
        }
        finally { renderWorkshop = false; }
        if (changed) MarkModified();
        workshopPanel?.Display(project);
    }

    internal void ActivateVariant(Guid id) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        if (project.Find(id).Archived) throw new ArgumentException("Restaurá la variante antes de abrirla.");
        UseWorkshop(project with { Active = id }, project.Active != id);
    });

    internal void DuplicateVariant(Guid id) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        var source = project.Find(id);
        string? name = Prompt("Duplicar variante", "Nombre de la nueva variante", source.Name + " · copia");
        if (name is null) return;
        ValidateVariantName(project, name);
        var variant = source with { Id = Guid.NewGuid(), Name = name, Color = project.Variants.Max(v => v.Color) + 1, Archived = false };
        UseWorkshop(project with { Variants = [.. project.Variants, variant], Active = variant.Id }, true);
    });

    internal void RenameVariant(Guid id) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        var source = project.Find(id);
        string? name = Prompt("Renombrar variante", "Nombre de la variante", source.Name);
        if (name is null || name == source.Name) return;
        ValidateVariantName(project, name, id);
        UseWorkshop(project.Replace(source with { Name = name }), true);
    });

    private static void ValidateVariantName(EngineeringProject project, string name, Guid? current = null)
    {
        if (name.Length is < 1 or > 100 || project.Variants.Any(v => v.Id != current &&
            StringComparer.OrdinalIgnoreCase.Equals(v.Name, name)))
            throw new ArgumentException("Ingresá un nombre único de 1 a 100 caracteres.");
    }

    internal void PromoteVariant(Guid id) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        if (project.Find(id).Archived) throw new ArgumentException("Restaurá la variante antes de promoverla.");
        UseWorkshop(project with { Reference = id }, project.Reference != id);
    });

    internal void ToggleVariantArchive(Guid id) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        if (id == project.Active || id == project.Reference) throw new ArgumentException("Elegí primero otra variante activa o de referencia.");
        var selected = project.Find(id);
        if (!selected.Archived && !Confirm("Archivar variante", $"¿Archivar {selected.Name}? Podés restaurarla con sus resultados.")) return;
        UseWorkshop(project.Replace(selected with { Archived = !selected.Archived }), true);
    });

    internal void ToggleNumericalOverride(Guid id) => Guard(() =>
    {
        if (busy || workshop is null) return;
        var selected = workshop.Find(id);
        string prompt = selected.NumericalOverride ? "¿Volver a la numérica compartida de todo el proyecto?" :
            "¿Habilitar una excepción numérica explícita para esta variante?";
        if (!Confirm("Numérica de variante", prompt)) return;
        var config = id == workshop.Active ? ReadConfiguration() : workshop.Effective(selected);
        var candidate = workshop.Replace(selected with { Configuration = config, NumericalOverride = !selected.NumericalOverride });
        if (id != workshop.Active) candidate = PreserveActive(candidate, ReadConfiguration());
        EngineeringProjectFiles.Validate(candidate);
        UseWorkshop(candidate, true);
    });

    private static EngineeringProject PreserveActive(EngineeringProject project, FourStrokeConfiguration current)
    {
        var active = project.Find(project.Active);
        if (!active.NumericalOverride && !Equals(project.Numerics.Apply(current), current))
            throw new ArgumentException("Hay cambios numéricos en la variante activa. Confirmá primero cómo compartirlos.");
        return project.Replace(active with { Configuration = current });
    }

    internal void ShareCurrentNumerics() => Guard(() =>
    {
        if (busy || workshop is null) return;
        var current = ReadConfiguration();
        var active = workshop.Find(workshop.Active);
        var candidate = workshop.Replace(active with { Configuration = current, NumericalOverride = false })
            with { Numerics = SharedFourStrokeNumerics.From(current) };
        EngineeringProjectFiles.Validate(candidate);
        var changedResults = candidate.Variants.Where(v => !v.Archived && v.Result is not null && candidate.CurrentResult(v) is null)
            .Select(v => v.Name).ToArray();
        if (!Confirm("Numérica del proyecto", $"¿Aplicar los ajustes a las variantes compartidas? " +
            (changedResults.Length == 0 ? "Ningún resultado guardado queda pendiente." : "Pendientes de recálculo: " + string.Join(", ", changedResults)))) return;
        UseWorkshop(candidate, true);
    });

    internal async void RecalculateWorkspace()
    {
        if (busy) return;
        try
        {
            var project = GetWorkshop();
            var pending = project.Variants.Where(v => !v.Archived && project.CurrentResult(v) is null).ToArray();
            if (pending.Length == 0) { Status.Text = "Todas las variantes activas tienen resultados vigentes."; return; }
            busy = true;
            cancellation = new CancellationTokenSource();
            Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = workshopPanel!.IsEnabled = false;
            CancelButton.IsEnabled = true;
            var token = cancellation.Token;
            foreach (var variant in pending)
            {
                var config = project.Effective(variant);
                Status.Text = "Calculando " + variant.Name;
                var result = await Task.Run(() => EngineSimulation.Run(config, token, observeDuctPressure: true), token);
                token.ThrowIfCancellationRequested();
                project = project.Replace(variant with { Result = StoredFourStrokeResult.From(result) });
                UseWorkshop(project, true);
            }
            Status.Text = $"Se recalcularon {pending.Length} variantes. Revisá calidad por RPM.";
        }
        catch (OperationCanceledException) { Status.Text = "Se canceló la cola. Las variantes terminadas se conservan."; }
        catch (Exception ex) when (Expected(ex)) { Status.Text = "Se interrumpió la cola. " + ex.Message; }
        finally
        {
            busy = false;
            cancellation?.Dispose();
            cancellation = null;
            Commands.IsEnabled = ParameterTabs.IsEnabled = PhysicsModel.IsEnabled = workshopPanel!.IsEnabled = true;
            CancelButton.IsEnabled = false;
            ValidateInputs();
        }
    }

    internal void SelectWorkRpm(double rpm)
    {
        if (TraceRpm.ItemsSource is not int[] speeds || speeds.Length == 0) return;
        int selected = speeds.MinBy(x => Math.Abs(x - rpm));
        TraceRpm.SelectedItem = selected;
        AnalysisTabs.SelectedItem = EngineCycleTab;
    }

    private string? Prompt(string title, string caption, string initial)
    {
        var content = new StackPanel { Margin = new Thickness(16), MinWidth = 320 };
        var field = new TextBox { Text = initial };
        content.Children.Add(new Label { Content = caption, Target = field });
        content.Children.Add(field);
        return ProjectDialog(title, content, () => field.Focus()) ? field.Text.Trim() : null;
    }

    private bool Confirm(string title, string question) =>
        MessageBox.Show(DialogOwner, question, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private bool ProjectDialog(string title, StackPanel content, Action? focus = null)
    {
        var dialog = new Window { Owner = DialogOwner, Title = title, Content = content, SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var accept = new Button { Content = "Aceptar", IsDefault = true, Margin = new Thickness(4) };
        var cancel = new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(4) };
        accept.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(accept);
        buttons.Children.Add(cancel);
        content.Children.Add(buttons);
        if (focus is not null) dialog.Loaded += (_, _) => focus();
        return dialog.ShowDialog() == true;
    }

    internal void CreateWorkshopProject() => Guard(() =>
    {
        if (busy) return;
        var content = new StackPanel { Margin = new Thickness(16), MinWidth = 360 };
        var template = new ComboBox { ItemsSource = new[] { "Monocilíndrico 4T · conductos 1D", "Monocilíndrico 4T · equilibrio 0D", "Monocilíndrico 4T · pseudoaire" }, SelectedIndex = 0 };
        AddDialogField(content, "Plantilla", template);
        TextBox Number(string label, string text) { var field = new TextBox { Text = text }; AddDialogField(content, label, field); return field; }
        var bore = Number("Diámetro [mm]", "80");
        var stroke = Number("Carrera [mm]", "80");
        var compression = Number("Relación de compresión", "10");
        var first = Number("RPM inicial", "2000");
        var last = Number("RPM final", "6000");
        var step = Number("Paso de RPM", "1000");
        if (!ProjectDialog("Nuevo motor 4T", content)) return;
        double Num(TextBox box) => FieldValidation.TryParseInvariant(box.Text, out double n) ? n : throw new ArgumentException("Revisá los números del asistente.");
        int Rpm(TextBox box) => Num(box) == Math.Truncate(Num(box)) && Num(box) is >= 0 and <= int.MaxValue ?
            (int)Num(box) : throw new ArgumentException("Las RPM requieren números enteros positivos.");
        var basis = template.SelectedIndex switch
        {
            0 => NewEngineConfiguration(),
            1 => ThermochemicalOptions.EquilibriumExample with { Ducts = null },
            _ => FourStrokeConfiguration.Example with { Thermochemistry = null, Ducts = null }
        };
        var config = basis with
        {
            Geometry = basis.Geometry with { BoreM = Num(bore) / 1000, StrokeM = Num(stroke) / 1000, CompressionRatio = Num(compression) },
            Speeds = new(Rpm(first), Rpm(last), Rpm(step))
        };
        config.Validate(false);
        if (!ConfirmDiscard()) return;
        ClearRecovery();
        projectPath = null;
        UseWorkshop(EngineeringProject.Import(new(config, null)), true);
        Status.Text = "Motor creado desde plantilla. Revisá distribución, conductos y condiciones antes de simular.";
    });

    private static void AddDialogField(Panel parent, string name, Control field)
    {
        parent.Children.Add(new Label { Content = name, Target = field });
        System.Windows.Automation.AutomationProperties.SetName(field, name);
        parent.Children.Add(field);
    }

    internal void ExportWorkshopTemplate() => Guard(() =>
    {
        var config = ReadConfiguration();
        var dialog = new SaveFileDialog { Filter = "Plantilla de motor 4T (*.json)|*.json", FileName = "plantilla-4t.json" };
        if (dialog.ShowDialog(DialogOwner) == true) FourStrokeFiles.Save(dialog.FileName, new(config, null));
    });

    internal void LoadWorkshopTemplate() => Guard(() =>
    {
        if (busy) return;
        var dialog = new OpenFileDialog { Filter = "Plantilla de motor 4T (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        var template = FourStrokeFiles.Load(dialog.FileName);
        if (!ConfirmDiscard()) return;
        projectPath = null;
        ClearRecovery();
        UseWorkshop(EngineeringProject.Import(new(template.Current, null)), true);
    });

    internal void ChangeWorkshopUnits() => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        var content = new StackPanel { Margin = new Thickness(16), MinWidth = 240 };
        ComboBox Options(string label, string current, params string[] choices)
        {
            var combo = new ComboBox { ItemsSource = choices, SelectedItem = current };
            AddDialogField(content, label, combo);
            return combo;
        }
        var power = Options("Potencia", project.Display.Power, "kW", "HP");
        var length = Options("Longitud", project.Display.Length, "mm", "in");
        var pressure = Options("Presión", project.Display.Pressure, "bar", "kPa", "psi");
        var temperature = Options("Temperatura", project.Display.Temperature, "K", "°C");
        var torque = Options("Par", project.Display.Torque, "N·m", "lbf·ft");
        if (!ProjectDialog("Unidades del proyecto", content)) return;
        UseWorkshop(project with { Display = project.Display with
        {
            Power = (string)power.SelectedItem, Length = (string)length.SelectedItem, Pressure = (string)pressure.SelectedItem,
            Temperature = (string)temperature.SelectedItem, Torque = (string)torque.SelectedItem
        } }, true);
    });

    internal void AddWorkshopFile(EngineeringAttachmentKind kind) => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        var dialog = new OpenFileDialog { Filter = "Archivo Dino2 (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        Guid id = workshopPanel?.Selected ?? project.Active;
        var variant = project.Find(id);
        var item = EngineeringAttachment.From(dialog.FileName, kind, id, EngineeringProjectFiles.Fingerprint(project.Effective(variant)));
        UseWorkshop(project with { Attachments = [.. project.Attachments, item] }, true);
    });

    internal void CaptureWorkshopPressure() => Guard(() =>
    {
        if (busy) return;
        var project = GetWorkshop();
        if (TraceRpm.SelectedItem is not int rpm || CurrentResult?.Points.SingleOrDefault(p => p.Rpm == rpm) is not { DuctPressure: not null } point)
            throw new ArgumentException("Simulá una variante con conductos y seleccioná un régimen con campo 1D.");
        string temp = Path.Combine(Path.GetTempPath(), $"dino2-{Guid.NewGuid():N}.json");
        try
        {
            var result = CurrentResult;
            PressureFieldFiles.Save(temp, PressureFieldFiles.Create(result.Configuration, point, result.Provenance));
            string fingerprint = EngineeringProjectFiles.Fingerprint(result.Configuration);
            var attachment = EngineeringAttachment.From(temp, EngineeringAttachmentKind.PressureField, project.Active, fingerprint)
                with { Name = $"campo-4t-{rpm}.dino2.json" };
            UseWorkshop(project with { Attachments = [.. project.Attachments, attachment] }, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    });

    internal void OpenWorkshopPressure(EngineeringAttachment attachment) => Guard(() =>
    {
        if (attachment.Kind != EngineeringAttachmentKind.PressureField) return;
        string temp = Path.Combine(Path.GetTempPath(), $"dino2-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllBytes(temp, attachment.Content);
            var field = PressureFieldFiles.Load(temp);
            if (field.PeriodDeg != 720) throw new ArgumentException("El campo no corresponde a un motor 4T.");
            DuctPressure.ShowArchive(field);
            AnalysisTabs.SelectedItem = DuctPressureTab;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    });

    internal void ExtractWorkshopFile(EngineeringAttachment attachment) => Guard(() =>
    {
        var dialog = new SaveFileDialog { Filter = "Archivo Dino2 (*.json)|*.json", FileName = attachment.Name };
        if (dialog.ShowDialog(DialogOwner) == true) File.WriteAllBytes(dialog.FileName, attachment.Content);
    });

    internal void ExportWorkshopReport() => Guard(() =>
    {
        var project = GetWorkshop();
        var dialog = new SaveFileDialog { Filter = "Informe de ingeniería (*.html)|*.html", FileName = "informe-dino2.html" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        EngineeringReport.Export(dialog.FileName, project, RenderWorkshopCurves());
        Status.Text = "Informe de ingeniería guardado.";
    });

    private byte[]? RenderWorkshopCurves()
    {
        var chart = workshopPanel!.Overlay;
        const int width = 900, height = 400;
        if (chart.ActualWidth <= 0 || chart.ActualHeight <= 0)
        {
            chart.Measure(new Size(width, height));
            chart.Arrange(new Rect(0, 0, width, height));
        }
        if (chart.ActualWidth <= 0 || chart.ActualHeight <= 0) return null;
        var bitmap = new RenderTargetBitmap((int)chart.ActualWidth, (int)chart.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(chart);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }
}
