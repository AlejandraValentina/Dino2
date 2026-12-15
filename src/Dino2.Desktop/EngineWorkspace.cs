using System.Diagnostics;
using System.IO;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Dino2.Core;
using Dino2.Core.Multicylinder;
using Dino2.Core.TwoStroke;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

internal static class EngineWorkspace
{
    private static readonly SemaphoreSlim SolverSlot = new(1,1);
    internal static FrameworkElement? Create(EngineDocument editor) => editor switch
    {
        TwoStrokeWindow w => new ProjectPanel<TwoStrokeProject>(w, w.WorkspaceSnapshot, w.RestoreProject,
            p => p.Current, p => p.Original is null ? null : new(p.Original, null, p.OriginalResult),
            (p,a) => p with { Original = a?.Current, OriginalResult = a?.CurrentResult, Resolution = null },
            (p,a) => new(WithNumerics(p.Current, a.Current), null, HistoricalResults: p.HistoricalResults),
            (p,token,progress) => p with { CurrentResult = TwoStrokeSimulator.Sweep(p.Current, cancellation: token,
                progress: new Relay<TwoStrokeRun>(r => progress.Report($"{r.Rpm} RPM · {r.Status}"))) },
            p => p.CurrentResult?.Provenance,
            p => p.CurrentResult?.Runs.Select(r => new Reading(r.Rpm, r.Point?.ShaftPowerW, Status(r.Status.ToString()), r.Failure)).ToArray() ?? [],
            TwoStrokeFiles.Load),
        MulticylinderWindow w => new ProjectPanel<MultiProject>(w, w.Snapshot, w.Restore,
            p => p.Current, p => p.Original is null ? null : new(p.Original, CurrentResult: p.OriginalResult),
            (p,a) => p with { Original = a?.Current, OriginalResult = a?.CurrentResult, Differences = null },
            (p,a) => new(p.Current with { Cylinder = SharedFourStrokeNumerics.From(a.Current.Cylinder).Apply(p.Current.Cylinder) }, Study: p.Study),
            (p,token,progress) => p with { CurrentResult = MultiSimulator.Run(p.Current, token, progress) },
            p => p.CurrentResult?.Provenance,
            p => p.CurrentResult?.Points.Select(r => new Reading(r.Rpm, r.Metrics?.BrakePowerW, Status(r.Status.ToString()), r.Detail)).ToArray() ?? [],
            MultiFiles.Load),
        MultiTwoStrokeWindow w => new ProjectPanel<MultiTwoStrokeProject>(w, w.Snapshot, w.Restore,
            p => p.Current, p => p.Original is null ? null : new(p.Original, Curve: p.Baseline),
            (p,a) => p with { Original = a?.Current, Baseline = a?.Curve, Contrast = null },
            (p,a) => new(p.Current with { Cylinder = WithNumerics(p.Current.Cylinder, a.Current.Cylinder) }, Study: p.Study),
            (p,token,progress) => p with { Curve = TwoStrokeSimulator.Sweep(p.Current, cancellation: token, activity: progress) },
            p => p.Curve?.Provenance,
            p => p.Curve?.Runs.Select(r => new Reading(r.Rpm, r.Point?.ShaftPowerW, Status(r.Status.ToString()), r.Failure)).ToArray() ?? [],
            TwoStrokeFiles.LoadMulti),
        _ => null
    };

    private static TwoStrokeConfiguration WithNumerics(TwoStrokeConfiguration current, TwoStrokeConfiguration basis)
    {
        var n = basis.Numerics;
        return current with { Numerics = current.Numerics with
        {
            Scheme = n.Scheme, Courant = n.Courant, MaximumStepDeg = n.MaximumStepDeg,
            PeriodicTolerance = n.PeriodicTolerance, MaximumCycles = n.MaximumCycles, MaximumStepAttempts = n.MaximumStepAttempts
        } };
    }

    private static string Status(string value) => value switch
    {
        "Periodic" or "Converged" => "Periódico",
        "NonConverged" or "NotPeriodic" => "Sin periodicidad",
        "OutsideDomain" => "Fuera de dominio",
        "NumericalFailure" => "Fallo numérico",
        _ => value
    };

    private sealed class Relay<T>(Action<T> output) : IProgress<T>
    {
        public void Report(T value) => output(value);
    }

    private sealed record Reading(int Rpm, double? Watts, string Status, string? Detail);

    internal interface ISession
    {
        bool CanClose();
        void FinishClose();
    }

    private sealed class ProjectPanel<T> : DockPanel, ISession where T : class
    {
        private readonly EngineDocument editor;
        private readonly Func<T> capture;
        private readonly Action<T> restore;
        private readonly Func<T, object> inputs;
        private readonly Func<T, T?> original;
        private readonly Func<T,T?,T> pair;
        private readonly Func<T,T,T> applyNumerics;
        private readonly Func<T,CancellationToken,IProgress<string>,T> solve;
        private readonly Func<T,ResultProvenance?> stamp;
        private readonly Func<T,Reading[]> readings;
        private readonly Func<string,T> import;
        private readonly ListBox list = new() { MinWidth = 175 };
        private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock timeLabel = new();
        private readonly ScientificPlot chart = new() { Caption = "Potencia al cigüeñal [kW]" };
        private readonly DataGrid table = new() { IsReadOnly = true, CanUserAddRows = false };
        private readonly Button cancelButton = new() { Content = "Cancelar cola", IsEnabled = false };
        private readonly WrapPanel commands = new();
        private readonly System.Windows.Threading.DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly string recovery;
        private EngineWorkspace<T>? project;
        private CancellationTokenSource? cancellation;
        private string? path;
        private bool modified;
        private bool recoveryOffered;
        private bool preserveOlderRecovery;
        private Guid? editorVariant;

        public ProjectPanel(EngineDocument editor, Func<T> capture, Action<T> restore, Func<T,object> inputs, Func<T,T?> original,
            Func<T,T?,T> pair, Func<T,T,T> applyNumerics, Func<T,CancellationToken,IProgress<string>,T> solve,
            Func<T,ResultProvenance?> stamp, Func<T,Reading[]> readings, Func<string,T> import)
        {
            (this.editor,this.capture,this.restore,this.inputs,this.original,this.pair,this.applyNumerics,this.solve,this.stamp,this.readings,this.import)
                = (editor,capture,restore,inputs,original,pair,applyNumerics,solve,stamp,readings,import);
            recovery = RecoveryStore.PathFor("integrado-" + typeof(T).Name);
            Margin = new Thickness(8);
            Button("Guardar configuración actual como variante", Integrate);
            Button("Abrir…", Open);
            Button("Guardar", () => Save(false));
            Button("Guardar como…", () => Save(true));
            Button("Actualizar desde editor", CaptureEditor);
            Button("Editar variante", Edit);
            Button("Duplicar…", Duplicate);
            Button("Renombrar…", Rename);
            Button("Fijar referencia", () => Change(v => project! with { Reference = v.Id }));
            Button("Archivar o restaurar…", Archive);
            Button("Compartir ajustes numéricos…", Share);
            Button("Usar ajuste numérico alternativo", () => Change(v => project!.Replace(v with { NumericalOverride = !v.NumericalOverride })));
            Button("Calcular pendientes", () => _ = Run());
            Button("Vincular archivo…", Attach);
            Button("Extraer archivo vinculado…", Extract);
            Button("Informe HTML…", Export);
            var header = new StackPanel();
            header.Children.Add(commands);
            header.Children.Add(cancelButton);
            header.Children.Add(timeLabel);
            header.Children.Add(status);
            cancelButton.Click += (_,_) => cancellation?.Cancel();
            SetDock(header, Dock.Top);
            Children.Add(header);
            SetDock(list, Dock.Left);
            System.Windows.Automation.AutomationProperties.SetName(list,"Variantes del proyecto");
            var template = new DataTemplate();
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(EngineVariant<T>.DisplayName)));
            template.VisualTree = label;
            list.ItemTemplate = template;
            Children.Add(list);
            var tabs = new TabControl();
            tabs.Items.Add(new TabItem { Header = "Curvas", Content = chart });
            tabs.Items.Add(new TabItem { Header = "Calidad y diferencias", Content = table });
            Children.Add(tabs);
            ResultPresentation.SetColumns(table, ("Variant","Variante",null),("Rpm","RPM",null),("Status","Estado",null),
                ("Power","Potencia [kW]","G6"),("Delta","Δ potencia [kW]","G6"),("Detail","Diagnóstico",null));
            Loaded += (_,_) => Recover();
            Refresh();
        }

        private void Button(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new Thickness(2) };
            button.Click += (_,_) => Guard(action);
            commands.Children.Add(button);
        }

        private void Guard(Action action)
        {
            try { action(); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { status.Text = ex.Message; }
        }

        private EngineVariant<T> Selected() => list.SelectedItem as EngineVariant<T> ?? throw new ArgumentException("Seleccioná una variante.");

        private void Integrate()
        {
            if (!CanClose()) return;
            Import(capture());
        }

        private void Import(T native)
        {
            var a = original(native);
            var current = new EngineVariant<T>(Guid.NewGuid(), a is null ? "Referencia" : "Actual", 0, native);
            var reference = a is null ? current : new EngineVariant<T>(Guid.NewGuid(), "Referencia A", 1, a);
            path = null;
            editorVariant = current.Id;
            Set(new(EngineWorkspaceFiles.Version, EngineWorkspaceFiles.Model<T>(), reference.Id, current.Id,
                a is null ? [current] : [reference,current], [], new()));
        }

        private void CaptureEditor()
        {
            if (project is null) { Integrate(); return; }
            if (editorVariant != project.Active) throw new ArgumentException("Cargá la variante activa en el editor antes de incorporar cambios.");
            Set(project.Replace(project.Find(project.Active) with { Snapshot = capture() }));
        }

        private void Edit()
        {
            var selected = Selected();
            if (selected.Archived) throw new ArgumentException("Restaurá la variante antes de editarla.");
            if (!editor.CanCloseDocument()) return;
            T? reference = project!.Reference == selected.Id ? null : project.Find(project.Reference).Snapshot;
            restore(pair(selected.Snapshot, reference));
            editorVariant = selected.Id;
            Set(project with { Active = selected.Id });
            status.Text = $"Variante {selected.Name} cargada en el editor. Usá Actualizar desde editor para incorporar cambios.";
        }

        private void Duplicate()
        {
            var selected = Selected();
            string? name = NameDialog("Duplicar variante", selected.Name + " · copia");
            if (name is null) return;
            Set(project! with { Variants = [.. project!.Variants, selected with { Id = Guid.NewGuid(), Name = name,
                Color = project.Variants.Max(v => v.Color) + 1, Archived = false }] });
        }

        private void Rename()
        {
            var selected = Selected();
            if (NameDialog("Renombrar variante",selected.Name) is { } name) Set(project!.Replace(selected with { Name = name }));
        }

        private string? NameDialog(string title, string initial)
        {
            var input = new TextBox { Text = initial, MinWidth = 240 };
            System.Windows.Automation.AutomationProperties.SetName(input,"Nombre de variante");
            var box = new StackPanel { Margin = new Thickness(12) };
            box.Children.Add(input);
            var accept = new Button { Content = "Aceptar", IsDefault = true };
            box.Children.Add(accept);
            var win = new Window { Owner = editor.DialogOwner, Title = title, Content = box, SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            accept.Click += (_,_) => win.DialogResult = true;
            return win.ShowDialog() == true ? input.Text.Trim() : null;
        }

        private void Change(Func<EngineVariant<T>,EngineWorkspace<T>> action) => Set(action(Selected()));

        private void Archive()
        {
            var v = Selected();
            if (v.Id == project!.Active || v.Id == project.Reference)
                throw new ArgumentException("Elegí otra variante activa o de referencia primero.");
            if (!v.Archived && !Confirm("¿Archivar esta variante? Los resultados se conservan.")) return;
            Set(project.Replace(v with { Archived = !v.Archived }));
        }

        private bool Confirm(string message) => MessageBox.Show(editor.DialogOwner,message,"Proyecto",
            MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No) == MessageBoxResult.Yes;

        private void Share()
        {
            var basis = Selected();
            if (!Confirm("¿Aplicar los ajustes de la variante seleccionada? Se recalcularán las curvas cuya entrada cambie.")) return;
            var updated = project!.Variants.Select(v =>
            {
                if (v.Archived || v.NumericalOverride) return v;
                var changed = applyNumerics(v.Snapshot,basis.Snapshot);
                return EngineeringProjectFiles.Fingerprint(inputs(changed)) == EngineeringProjectFiles.Fingerprint(inputs(v.Snapshot))
                    ? v : v with { Snapshot = changed };
            }).ToArray();
            Set(project with { Variants = updated });
        }

        private void Open()
        {
            var dialog = new OpenFileDialog { Filter = "Proyecto integrado o histórico|*.dino2;*.json" };
            if (dialog.ShowDialog(editor.DialogOwner) != true || !CanClose()) return;
            if (Path.GetExtension(dialog.FileName).Equals(".json",StringComparison.OrdinalIgnoreCase))
            { Import(import(dialog.FileName)); return; }
            var loaded = EngineWorkspaceFiles.Load<T>(dialog.FileName);
            project = loaded;
            editorVariant = null;
            path = dialog.FileName;
            modified = false;
            Refresh();
        }

        private bool Save(bool choose)
        {
            if (project is null) return false;
            string? target = choose ? null : path;
            if (target is null)
            {
                var dialog = new SaveFileDialog { Filter = "Proyecto integrado|*.dino2", DefaultExt = ".dino2" };
                if (dialog.ShowDialog(editor.DialogOwner) != true) return false;
                target = dialog.FileName;
            }
            EngineWorkspaceFiles.Save(target,project);
            path = target;
            modified = false;
            if (Application.Current is App && !preserveOlderRecovery && File.Exists(recovery)) File.Delete(recovery);
            status.Text = "Proyecto guardado.";
            return true;
        }

        private void Set(EngineWorkspace<T> next)
        {
            EngineWorkspaceFiles.Validate(next);
            project = next;
            modified = true;
            Refresh();
            if (Application.Current is App && !preserveOlderRecovery) Guard(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(recovery)!);
                EngineWorkspaceFiles.Save(recovery,next);
            });
        }

        private void Recover()
        {
            if (recoveryOffered) return;
            recoveryOffered = true;
            if (Application.Current is not App || !File.Exists(recovery)) return;
            preserveOlderRecovery = true;
            if (!Confirm("¿Recuperar el proyecto integrado anterior?")) return;
            Guard(() =>
            {
                var previous = EngineWorkspaceFiles.Load<T>(recovery);
                preserveOlderRecovery = false;
                Set(previous);
            });
        }

        bool ISession.CanClose() => CanClose();
        void ISession.FinishClose() => Guard(() =>
        {
            if (Application.Current is App && !preserveOlderRecovery && File.Exists(recovery)) File.Delete(recovery);
        });

        private bool CanClose()
        {
            if (cancellation is not null) { cancellation.Cancel(); return false; }
            return !modified || DesktopLayout.ConfirmChanges(editor.DialogOwner,"Proyecto integrado",() => Save(false));
        }

        private async Task Run()
        {
            if (project is null || cancellation is not null) return;
            var pending = project.Variants.Where(v => !v.Archived && readings(v.Snapshot).Length == 0).ToArray();
            if (pending.Length == 0) { status.Text = "No hay variantes pendientes."; return; }
            using var active = new CancellationTokenSource();
            cancellation = active;
            commands.IsEnabled = false;
            cancelButton.IsEnabled = true;
            var timer = Stopwatch.StartNew();
            EventHandler tick = (_,_) => timeLabel.Text = $"Tiempo transcurrido {timer.Elapsed:mm\\:ss} · {list.Items.Count} variantes";
            clock.Tick += tick;
            clock.Start();
            bool acquired = false;
            try
            {
                status.Text = "En espera de un turno de cálculo.";
                await SolverSlot.WaitAsync(active.Token);
                acquired = true;
                for (int i=0; i<pending.Length; i++)
                {
                    var variant = pending[i];
                    string title = $"{i + 1}/{pending.Length} · {variant.Name}";
                    status.Text = title;
                    var progress = new Progress<string>(message => { if (!active.IsCancellationRequested && cancellation == active) status.Text = title + " · " + message; });
                    T solved = await Task.Run(() => solve(variant.Snapshot,active.Token,progress),active.Token);
                    active.Token.ThrowIfCancellationRequested();
                    Set(project.Replace(variant with { Snapshot = solved }));
                }
                status.Text = $"Cola terminada · {pending.Length} variantes.";
            }
            catch (OperationCanceledException) { status.Text = "Cola cancelada. Se conservan los trabajos terminados."; }
            catch (Exception ex) when (ex is ArgumentException or ArithmeticException or InvalidOperationException or IOException)
            { status.Text = "La cola se interrumpió. " + ex.Message; }
            finally { if (acquired) SolverSlot.Release(); clock.Stop(); clock.Tick -= tick; cancellation = null; commands.IsEnabled = true; cancelButton.IsEnabled = false; }
        }

        private void Attach()
        {
            var variant = Selected();
            var dialog = new OpenFileDialog { Filter = "Estudio, campaña o campo de presión|*.json" };
            if (dialog.ShowDialog(editor.DialogOwner) != true) return;
            var type = new ComboBox { ItemsSource = Enum.GetValues<EngineeringAttachmentKind>(), SelectedIndex = 0, MinWidth = 240 };
            System.Windows.Automation.AutomationProperties.SetName(type,"Tipo de archivo vinculado");
            var box = new StackPanel { Margin = new Thickness(12) };
            box.Children.Add(new Label { Content = "Tipo de archivo vinculado", Target = type });
            box.Children.Add(type);
            var accept = new Button { Content = "Vincular", IsDefault = true };
            box.Children.Add(accept);
            box.Children.Add(new Button { Content = "Cancelar", IsCancel = true });
            var prompt = new Window { Owner = editor.DialogOwner, Title = "Vincular evidencia", Content = box,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            accept.Click += (_,_) => prompt.DialogResult = true;
            if (prompt.ShowDialog() != true || type.SelectedItem is not EngineeringAttachmentKind kind) return;
            if (kind == EngineeringAttachmentKind.PressureField) PressureFieldFiles.Load(dialog.FileName);
            Set(project! with { Attachments = [.. project!.Attachments, EngineeringAttachment.From(dialog.FileName,kind,variant.Id,
                EngineeringProjectFiles.Fingerprint(inputs(variant.Snapshot)))] });
        }

        private void Extract()
        {
            var variant = Selected();
            var assets = project!.Attachments.Where(x => x.Variant == variant.Id).ToArray();
            if (assets.Length == 0) throw new ArgumentException("Esta variante no tiene archivos vinculados.");
            var list = new ListBox { ItemsSource = assets, DisplayMemberPath = "Name", SelectedIndex = 0, MinWidth = 270 };
            System.Windows.Automation.AutomationProperties.SetName(list,"Archivos de la variante");
            var content = new StackPanel { Margin = new Thickness(12) };
            content.Children.Add(list);
            var save = new Button { Content = "Guardar copia…", IsDefault = true };
            content.Children.Add(save);
            var dialog = new Window { Owner = editor.DialogOwner, Title = "Archivos de la variante", Content = content,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            if (editor is TwoStrokeWindow two)
            {
                var open = new Button { Content = "Abrir en el editor 2T" };
                content.Children.Add(open);
                open.Click += (_,_) => Guard(() =>
                {
                    if (list.SelectedItem is not EngineeringAttachment attachment || !two.CanCloseDocument()) return;
                    string temp = Path.Combine(Path.GetTempPath(),"dino2-field-" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        File.WriteAllBytes(temp,attachment.Content);
                        two.OpenWorkspaceAsset(attachment.Kind,temp);
                        dialog.DialogResult = true;
                    }
                    finally { if (File.Exists(temp)) File.Delete(temp); }
                });
            }
            content.Children.Add(new Button { Content = "Cancelar", IsCancel = true });
            save.Click += (_,_) =>
            {
                if (list.SelectedItem is not EngineeringAttachment attachment) return;
                var chooser = new SaveFileDialog { FileName = attachment.Name };
                if (chooser.ShowDialog(dialog) != true) return;
                Guard(() => { File.WriteAllBytes(chooser.FileName,attachment.Content); dialog.DialogResult = true; });
            };
            dialog.ShowDialog();
        }

        private void Refresh()
        {
            Guid? selected = (list.SelectedItem as EngineVariant<T>)?.Id;
            list.ItemsSource = project?.Variants;
            list.SelectedItem = project?.Variants.FirstOrDefault(v => v.Id == selected) ?? project?.Variants.First(v => v.Id == project.Active);
            status.Text = project is null ? "Integrá el motor del editor o abrí un proyecto." :
                $"{project.Variants.Count} variantes · referencia {project.Find(project.Reference).Name}";
            var variants = project?.Variants.Where(v => !v.Archived).ToArray() ?? [];
            var baseline = project is null ? [] : readings(project.Find(project.Reference).Snapshot);
            Brush[] colors = [Brushes.SteelBlue, Brushes.DarkOrange, Brushes.SeaGreen, Brushes.DarkViolet];
            chart.SetLines(variants.Select(v => new PlotLine(v.Name,readings(v.Snapshot)
                .Select(r => new Point(r.Rpm,r.Watts.HasValue ? r.Watts.Value/1000 : double.NaN)).ToArray(),colors[v.Color % colors.Length], MarkersOnly: readings(v.Snapshot).Length == 1)).ToArray());
            table.ItemsSource = variants.SelectMany(v => readings(v.Snapshot).Select(r => new
            { Variant = v.Name, r.Rpm, r.Status, Power = r.Watts/1000, Delta = stamp(v.Snapshot)?.NumericalRevision is { } revision &&
                revision == stamp(project!.Find(project.Reference).Snapshot)?.NumericalRevision ? (r.Watts-baseline.FirstOrDefault(b => b.Rpm == r.Rpm)?.Watts)/1000 : null,
                Detail = (r.Watts < 0 ? "Potencia negativa. " : "") + r.Detail })).ToArray();
        }

        private void Export()
        {
            if (project is null) return;
            var dialog = new SaveFileDialog { Filter = "Informe HTML|*.html", DefaultExt = ".html" };
            if (dialog.ShowDialog(editor.DialogOwner) != true) return;
            string E(string text) => WebUtility.HtmlEncode(text);
            var html = new System.Text.StringBuilder("<!doctype html><html lang=es><meta charset=utf-8><title>Informe de motor</title><h1>Informe de ingeniería Dino2</h1>");
            html.Append("<p>Referencia ").Append(E(project.Find(project.Reference).Name)).Append(". Las diferencias no demuestran una mejora dentro de la incertidumbre numérica.</p>");
            foreach (var v in project.Variants.Where(v => !v.Archived))
            {
                html.Append("<h2>").Append(E(v.Name)).Append("</h2><p>").Append(E(ResultProvenance.Describe(stamp(v.Snapshot))))
                    .Append("</p><table><tr><th>RPM<th>Potencia [W]<th>Estado<th>Diagnóstico");
                foreach (var r in readings(v.Snapshot))
                    html.Append($"<tr><td>{r.Rpm}<td>{r.Watts:G6}<td>{E(r.Status)}<td>{E(r.Detail ?? "")}");
                html.Append("</table><details><summary>Configuración en SI</summary><pre>")
                    .Append(E(System.Text.Json.JsonSerializer.Serialize(inputs(v.Snapshot),new System.Text.Json.JsonSerializerOptions { WriteIndented = true })))
                    .Append("</pre></details>");
            }
            File.WriteAllText(dialog.FileName,html.Append("</html>").ToString());
        }
    }
}
