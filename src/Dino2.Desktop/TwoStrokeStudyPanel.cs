using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.Studies;
using Dino2.Core.TwoStroke;
using Dino2.Storage;

namespace Dino2.Desktop;

internal sealed class TwoStrokeStudyPanel : DockPanel
{
    private readonly TwoStrokeWindow host;
    private readonly StackPanel inputs = new();
    private readonly WrapPanel files = new(), candidateActions = new();
    private readonly TabControl displays = new();
    private readonly ComboBox baseSource = Combo("Motor base del estudio", 195);
    private TwoStrokeConfiguration? loadedBase;
    private readonly ComboBox first, second, objective, workers;
    private readonly TextBox firstStart, firstEnd, firstStep, secondStart, secondEnd, secondStep;
    private readonly TextBox bandStart, bandEnd, lowStart, lowEnd, lowLoss;
    private readonly TextBlock summary = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    private readonly DataGrid rows = Grid("Candidatos 2T");
    private readonly Grid heatMap = new() { Margin = new Thickness(6) };
    private readonly DataGrid diagnostics = Grid("Resultados de candidato por RPM");
    private readonly DataGrid paretoRows = Grid("Frente Pareto de diseño 2T");
    private readonly ComboBox paretoFirst = Combo("Primer objetivo Pareto 2T", 205), paretoSecond = Combo("Segundo objetivo Pareto 2T", 205), profile = Combo("Presupuesto de optimización 2T", 135), resolution = Combo("Resolución de búsqueda 2T", 75);
    private readonly TextBox maximumPressure = new() { Width = 90, Margin = new Thickness(2), ToolTip = "Presión máxima de cilindro [Pa]; vacío desactiva el límite" };
    private readonly TextBox minimumTrapping = new() { Width = 65, Margin = new Thickness(2), ToolTip = "Eficiencia mínima de atrapamiento [0–1]" };
    private readonly TextBox maximumShortCircuit = new() { Width = 90, Margin = new Thickness(2), ToolTip = "Masa fresca neta máxima al escape [kg/ciclo]" };
    private readonly TextBlock paretoStatus = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    private readonly ScientificPlot power = new() { Caption = "Potencia [kW]" };
    private readonly ScientificPlot torque = new() { Caption = "Par [N·m]" };
    private TwoStrokeStudy? plan;
    private TwoStrokeStudyRun? run;
    private TwoStrokeParetoDesignRun? pareto;
    private bool unsavedRun;
    private sealed record Candidate(int Id, string Valores, string Estado, double? Objetivo, double? Margen_bajo_Nm,
        string Resolución, string Diagnóstico);
    private sealed record ObjectiveChoice(ObjectiveKind Kind, string Label)
    {
        public override string ToString() => Label;
    }

    public TwoStrokeStudyPanel(TwoStrokeWindow host)
    {
        this.host = host;
        Margin = new Thickness(6);
        DesktopLayout.FormatGrid(diagnostics);
        ResultPresentation.SetColumns(rows,("Id","Candidato",null),("Valores","Valores",null),("Estado","Estado",null),
            ("Objetivo","Objetivo","G6"),("Margen_bajo_Nm","Margen en baja [N·m]","G6"),("Resolución","Evidencia numérica",null),
            ("Diagnóstico","Diagnóstico",null));

        var pick = new WrapPanel();
        baseSource.Items.Add("Motor actual");
        baseSource.Items.Add("Original A");
        baseSource.SelectedIndex = 0;
        pick.Children.Add(baseSource);
        pick.Children.Add(new TextBlock { Text = "RPM tomadas del motor elegido", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6) });
        inputs.Children.Add(pick);
        inputs.Children.Add(new TextBlock { Text = "Rangos de cada parámetro en orden: inicio, fin, paso.", Margin = new Thickness(4) });

        var axisOne = AxisLine("Parámetro 1", out first, out firstStart, out firstEnd, out firstStep);
        var axisTwo = AxisLine("Parámetro 2", out second, out secondStart, out secondEnd, out secondStep);
        UpdateAxes();
        baseSource.SelectionChanged += (_, _) => UpdateAxes();
        first.DropDownOpened += (_, _) => UpdateAxes();
        second.DropDownOpened += (_, _) => UpdateAxes();
        inputs.Children.Add(axisOne);
        inputs.Children.Add(axisTwo);

        var choice = new WrapPanel();
        objective = Combo("Objetivo del estudio 2T", 200);
        objective.ItemsSource = new ObjectiveChoice[]
        {
            new(ObjectiveKind.PeakPower, "Potencia máxima"), new(ObjectiveKind.PeakTorque, "Par máximo"),
            new(ObjectiveKind.MeanPower, "Potencia media"), new(ObjectiveKind.MeanTorque, "Par medio en banda"),
            new(ObjectiveKind.HighTorqueLimitedLowLoss, "Par alto con límite en baja"), new(ObjectiveKind.MinimumBsfc, "Consumo específico mínimo")
        };
        choice.Children.Add(objective);
        choice.Children.Add(new TextBlock { Text = "Banda RPM", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        bandStart = Box(choice, "Desde RPM objetivo", "", 66);
        bandEnd = Box(choice, "Hasta RPM objetivo", "", 66);
        workers = Combo("Trabajadores 2T", 49);
        workers.ItemsSource = new[] { 1, 2, 4 };
        workers.SelectedIndex = 0;
        choice.Children.Add(new TextBlock { Text = "Núcleos", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        choice.Children.Add(workers);
        inputs.Children.Add(choice);

        var low = new WrapPanel();
        low.Children.Add(new TextBlock { Text = "Banda baja RPM", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        lowStart = Box(low, "Desde RPM baja", "", 66);
        lowEnd = Box(low, "Hasta RPM baja", "", 66);
        low.Children.Add(new TextBlock { Text = "Pérdida admisible [N·m]", Margin = new Thickness(4), VerticalAlignment = VerticalAlignment.Center });
        lowLoss = Box(low, "Pérdida de par en baja", "0", 66);
        inputs.Children.Add(low);
        objective.SelectionChanged += (_, _) => low.Visibility =
            ((ObjectiveChoice?)objective.SelectedItem)?.Kind == ObjectiveKind.HighTorqueLimitedLowLoss ? Visibility.Visible : Visibility.Collapsed;
        objective.SelectedIndex = 1;

        var runBar = new WrapPanel();
        Button(runBar, "Previsualizar costo 2T", () => host.Guard(Preview));
        Button(runBar, "Ejecutar estudio 2T", async () => await host.Guard(ExecuteStudy));
        Button(candidateActions, "Verificar candidato 2T", async () => await host.Guard(Verify));
        Button(candidateActions, "Aplicar como B", () => host.Guard(Apply));
        inputs.Children.Add(runBar);
        Button(files, "Guardar estudio 2T…", () => host.Guard(Save));
        Button(files, "Abrir estudio 2T…", () => host.Guard(Open));
        Button(files, "Exportar estudio CSV…", () => host.Guard(Export));
        SetDock(files, Dock.Top);
        Children.Add(files);
        SetDock(summary, Dock.Top);
        Children.Add(summary);

        Children.Add(displays);
        displays.Items.Add(new TabItem { Header = "Plan", Content = new ScrollViewer
            { Content = inputs, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        var results = new DockPanel();
        SetDock(candidateActions, Dock.Top);
        results.Children.Add(candidateActions);
        results.Children.Add(rows);
        displays.Items.Add(new TabItem { Header = "Candidatos", Content = results });
        var curves = new System.Windows.Controls.Grid();
        curves.RowDefinitions.Add(new());
        curves.RowDefinitions.Add(new());
        curves.Children.Add(power);
        System.Windows.Controls.Grid.SetRow(torque, 1);
        curves.Children.Add(torque);
        displays.Items.Add(new TabItem { Header = "Curva seleccionada", Content = curves });
        displays.Items.Add(new TabItem { Header = "Mapa 2D", Content = new ScrollViewer
        { Content = heatMap, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto } });
        displays.Items.Add(new TabItem { Header = "Diagnósticos RPM", Content = diagnostics });
        var paretoPlan = new StackPanel { Margin = new Thickness(8) };
        paretoPlan.Children.Add(new TextBlock { Text = "Optimizador multiobjetivo 2T · reutiliza motor base, ejes y límites definidos en Plan. Los extremos de banda deben pertenecer a la grilla RPM. El motor original queda inmutable.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) });
        var paretoInputs = new WrapPanel();
        paretoFirst.ItemsSource = DesignObjectives(); paretoFirst.SelectedIndex = 0;
        paretoSecond.ItemsSource = DesignObjectives(); paretoSecond.SelectedIndex = 1;
        profile.ItemsSource = new[] { "Rápido · ≤12", "Equilibrado · ≤36", "Exhaustivo · ≤95" }; profile.SelectedIndex = 1;
        resolution.ItemsSource = new[] { 1, 2, 4 }; resolution.SelectedIndex = 0;
        paretoInputs.Children.Add(paretoFirst); paretoInputs.Children.Add(paretoSecond); paretoInputs.Children.Add(profile); paretoInputs.Children.Add(new TextBlock { Text = "Malla ×", VerticalAlignment = VerticalAlignment.Center }); paretoInputs.Children.Add(resolution);
        paretoInputs.Children.Add(new TextBlock { Text = "Presión máx. [Pa] (opcional)", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5) });
        AutomationProperties.SetName(maximumPressure, "Presión máxima admisible [Pa]"); paretoInputs.Children.Add(maximumPressure);
        paretoInputs.Children.Add(new TextBlock { Text = "Atrapamiento mín. [0–1]", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5) });
        AutomationProperties.SetName(minimumTrapping, "Eficiencia mínima de atrapamiento"); paretoInputs.Children.Add(minimumTrapping);
        paretoInputs.Children.Add(new TextBlock { Text = "Cortocircuito máx. [kg/ciclo]", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5) });
        AutomationProperties.SetName(maximumShortCircuit, "Masa máxima de cortocircuito [kg/ciclo]"); paretoInputs.Children.Add(maximumShortCircuit);
        paretoPlan.Children.Add(paretoInputs);
        var paretoActions = new WrapPanel();
        Button(paretoActions, "Ejecutar / guardar checkpoint…", async () => await host.Guard(ExecutePareto));
        Button(paretoActions, "Reanudar checkpoint…", async () => await host.Guard(ResumePareto));
        Button(paretoActions, "Elegir en Candidatos", () => SelectParetoCandidate());
        Button(paretoActions, "Exportar Pareto CSV…", () => host.Guard(ExportPareto));
        paretoPlan.Children.Add(paretoActions);
        paretoPlan.Children.Add(paretoStatus);
        displays.Items.Add(new TabItem { Header = "Optimizador Pareto", Content = new ScrollViewer { Content = paretoPlan, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } });
        displays.Items.Add(new TabItem { Header = "Frente Pareto", Content = paretoRows });
        rows.SelectionChanged += (_, _) => ShowCandidate();
        first.SelectionChanged += (_, _) => FillSelected(first, firstStart, firstEnd, firstStep);
        second.SelectionChanged += (_, _) => FillSelected(second, secondStart, secondEnd, secondStep);
        first.SelectedItem = TwoStrokeParameters.Get(TwoStrokeParameter.DiffuserLength);
        second.SelectedIndex = 0;
        firstStart.Text = "250";
        firstEnd.Text = "290";
        firstStep.Text = "40";
        summary.Text = "Verificá las diferencias con refinamiento antes de elegir una variante.";
    }

    private sealed record DesignObjectiveChoice(TwoStrokeDesignObjectiveKind Kind, string Label)
    { public override string ToString() => Label; }

    private static DesignObjectiveChoice[] DesignObjectives() =>
    [
        new(TwoStrokeDesignObjectiveKind.PeakPower, "Potencia pico · maximizar"),
        new(TwoStrokeDesignObjectiveKind.PeakTorque, "Par pico · maximizar"),
        new(TwoStrokeDesignObjectiveKind.MeanPower, "Potencia media · maximizar"),
        new(TwoStrokeDesignObjectiveKind.MeanTorque, "Par medio · maximizar"),
        new(TwoStrokeDesignObjectiveKind.UsefulBandwidth, "Banda útil ≥80% potencia · maximizar"),
        new(TwoStrokeDesignObjectiveKind.MinimumBsfc, "BSFC · minimizar"),
        new(TwoStrokeDesignObjectiveKind.TrappingEfficiency, "Eficiencia de atrapamiento · maximizar"),
        new(TwoStrokeDesignObjectiveKind.ScavengingEfficiency, "Eficiencia de barrido · maximizar"),
        new(TwoStrokeDesignObjectiveKind.FreshShortCircuitMass, "Masa fresca en escape · minimizar"),
        new(TwoStrokeDesignObjectiveKind.MaximumPressure, "Presión máxima · minimizar")
    ];

    private (TwoStrokeConfiguration Basis, TwoStrokeAxis[] Axes, TwoStrokeDesignObjective[] Objectives, TwoStrokeDesignConstraint[] Constraints) ReadParetoPlan()
    {
        var basis = TwoStrokeStudy.Refine(ReadBase(), (int)resolution.SelectedItem);
        var axes = new List<TwoStrokeAxis> { Axis(first, firstStart, firstEnd, firstStep) };
        if (second.SelectedItem is TwoStrokeParameterSpec) axes.Add(Axis(second, secondStart, secondEnd, secondStep));
        var band = Band(bandStart, bandEnd);
        var objectives = new[] { (DesignObjectiveChoice)paretoFirst.SelectedItem, (DesignObjectiveChoice)paretoSecond.SelectedItem }
            .Select(choice => new TwoStrokeDesignObjective(choice.Kind, choice.Kind == TwoStrokeDesignObjectiveKind.UsefulBandwidth ? band ?? throw new ArgumentException("La banda útil necesita inicio y fin RPM.") : band)).ToArray();
        var constraints = new List<TwoStrokeDesignConstraint>();
        if (!string.IsNullOrWhiteSpace(maximumPressure.Text)) constraints.Add(new(TwoStrokeDesignConstraintKind.MaximumPeakPressurePa, Number(maximumPressure)));
        if (!string.IsNullOrWhiteSpace(minimumTrapping.Text)) constraints.Add(new(TwoStrokeDesignConstraintKind.MinimumTrappingEfficiency, Number(minimumTrapping)));
        if (!string.IsNullOrWhiteSpace(maximumShortCircuit.Text)) constraints.Add(new(TwoStrokeDesignConstraintKind.MaximumFreshShortCircuitKg, Number(maximumShortCircuit)));
        return (basis, axes.ToArray(), objectives, constraints.ToArray());
    }

    private async Task ExecutePareto()
    {
        var spec = ReadParetoPlan();
        int max = profile.SelectedIndex switch { 0 => 12, 1 => 36, _ => TwoStrokeStudy.MaximumPoints - 1 };
        var study = TwoStrokeStudy.Create(new(spec.Basis, spec.Axes, new StudyObjective(ObjectiveKind.PeakPower)));
        if (study.Variants.Count - 1 > max) throw new ArgumentException($"El plan tiene {study.Variants.Count - 1} variantes y el perfil limita a {max}. Ajustá el paso o elegí otro perfil.");
        var path = host.Choose(true, "Checkpoint Pareto Dino2 (*.json)|*.json", "optimizacion-pareto-2t.checkpoint.json");
        if (path is null) return;
        var fingerprint = TwoStrokeParetoDesign.Fingerprint(spec.Basis, spec.Axes, spec.Objectives, spec.Constraints);
        TwoStrokeFiles.SaveParetoCheckpoint(path, new(new(study.Definition, Array.Empty<TwoStrokeEvaluation>(), true, 0, (int)workers.SelectedItem), fingerprint));
        await RunPareto(spec, fingerprint, path, null);
    }

    private async Task ResumePareto()
    {
        var spec = ReadParetoPlan();
        var fingerprint = TwoStrokeParetoDesign.Fingerprint(spec.Basis, spec.Axes, spec.Objectives, spec.Constraints);
        var path = host.Choose(false, "Checkpoint Pareto Dino2 (*.json)|*.json", "optimizacion-pareto-2t.checkpoint.json");
        if (path is null) return;
        var checkpoint = TwoStrokeFiles.LoadParetoCheckpoint(path, fingerprint);
        await RunPareto(spec, fingerprint, path, checkpoint.Study);
    }

    private async Task RunPareto((TwoStrokeConfiguration Basis, TwoStrokeAxis[] Axes, TwoStrokeDesignObjective[] Objectives, TwoStrokeDesignConstraint[] Constraints) spec, string fingerprint, string path, TwoStrokeStudyRun? resume)
    {
        if (!ConfirmDiscard()) return;
        int concurrency = (int)workers.SelectedItem;
        var planForProgress = TwoStrokeStudy.Create(new(spec.Basis, spec.Axes, new StudyObjective(ObjectiveKind.PeakPower)));
        await host.Execute("Optimizando diseño 2T…", async token =>
        {
            bool active = true;
            var partial = new Dictionary<int, TwoStrokeEvaluation>();
            var elapsed = Stopwatch.StartNew();
            var progress = new Progress<TwoStrokeStudyProgress>(p =>
            {
                if (!active) return;
                partial[p.Evaluation.Id] = p.Evaluation;
                double eta = p.Evaluated == 0 ? 0 : elapsed.Elapsed.TotalSeconds / p.Evaluated * Math.Max(0, p.Total - p.Evaluated);
                paretoRows.ItemsSource = partial.OrderBy(pair => pair.Key).Select(pair => new
                {
                    Id = pair.Key,
                    Parámetros = string.Join(" / ", planForProgress.Variants[pair.Key].Values.Select(v => TwoStrokeWindow.F(v))),
                    Estado = pair.Value.Status.ToString(), Objetivos = "pendiente de clasificación"
                }).ToArray();
                host.ShowStatus($"Pareto 2T: {p.Evaluated}/{p.Total} candidatos · {p.Evaluation.Status} · ETA ~{eta:F0} s");
            });
            var result = await Task.Run(() => TwoStrokeParetoDesign.Run(spec.Basis, spec.Axes, spec.Objectives, concurrency, token, progress,
                spec.Constraints, resume, snapshot => TwoStrokeFiles.SaveParetoCheckpoint(path, new(snapshot, fingerprint))));
            active = false;
            pareto = result; plan = TwoStrokeStudy.Create(result.Study.Definition); run = result.Study; unsavedRun = true;
            var front = result.ParetoFront.ToHashSet();
            paretoRows.ItemsSource = result.Candidates.Select(c => new { c.Id, Parámetros = string.Join(" / ", c.ParameterValues.Select(v => TwoStrokeWindow.F(v))), Estado = c.Eligible ? front.Contains(c.Id) ? "Pareto" : "Factible" : c.Exclusion ?? "Inválido", Objetivos = string.Join(" / ", c.Scores.Select(v => v?.ToString("G6") ?? "—")) }).ToArray();
            paretoStatus.Text = $"{result.Candidates.Count(c => c.Eligible)} factibles · frente [{string.Join(", ", result.ParetoFront)}] · {result.Milliseconds / 1000:F1} s · checkpoint {path}" + (result.Cancelled ? " · cancelado; reanudable" : " · búsqueda de malla terminada") + " · Predicción del modelo; no es validación experimental.";
            displays.SelectedIndex = 6;
            host.ShowStatus(result.Cancelled ? "Optimización cancelada; checkpoint guardado." : "Optimización Pareto 2T terminada.");
        });
    }

    internal Task RunParetoForTest(TwoStrokeConfiguration basis, IReadOnlyList<TwoStrokeAxis> axes,
        IReadOnlyList<TwoStrokeDesignObjective> objectives, string checkpointPath) =>
        RunPareto((basis, axes.ToArray(), objectives.ToArray(), Array.Empty<TwoStrokeDesignConstraint>()),
            TwoStrokeParetoDesign.Fingerprint(basis, axes, objectives), checkpointPath, null);

    internal Task ResumeParetoForTest(TwoStrokeConfiguration basis, IReadOnlyList<TwoStrokeAxis> axes,
        IReadOnlyList<TwoStrokeDesignObjective> objectives, string checkpointPath)
    {
        var fingerprint = TwoStrokeParetoDesign.Fingerprint(basis, axes, objectives);
        var checkpoint = TwoStrokeFiles.LoadParetoCheckpoint(checkpointPath, fingerprint);
        return RunPareto((basis, axes.ToArray(), objectives.ToArray(), Array.Empty<TwoStrokeDesignConstraint>()),
            fingerprint, checkpointPath, checkpoint.Study);
    }

    internal void SelectParetoCandidateForTest(int id)
    {
        paretoRows.SelectedItem = paretoRows.Items.Cast<object>().Single(item => (int)item.GetType().GetProperty("Id")!.GetValue(item)! == id);
        SelectParetoCandidate();
    }

    internal Task VerifyForTest() => Verify();
    internal void ApplyForTest() => Apply();

    private void SelectParetoCandidate()
    {
        if (pareto is null || paretoRows.SelectedItem is null) throw new ArgumentException("Seleccioná una fila del frente Pareto.");
        var id = (int)paretoRows.SelectedItem.GetType().GetProperty("Id")!.GetValue(paretoRows.SelectedItem)!;
        var candidate = pareto.Candidates.Single(c => c.Id == id);
        if (!candidate.Eligible) throw new ArgumentException("El candidato incumple restricciones o no convergió.");
        var row = run!.Evaluations.Single(e => e.Id == id);
        var score = plan!.Score(row, run.Evaluations.First(e => e.Id == 0).Sweep);
        var item = new Candidate(id, string.Join(" / ", candidate.ParameterValues.Select(v => TwoStrokeWindow.F(v))), "Factible", score.Score, score.LowMarginNm, "Revalidación pendiente", "Elegido desde Pareto");
        rows.ItemsSource = new[] { item }; rows.SelectedItem = item; displays.SelectedIndex = 1;
        var baseline = pareto.Candidates.Single(c => c.Id == 0);
        var deltas = pareto.Objectives.Select((objective, index) =>
        {
            double? from = baseline.Scores[index], to = candidate.Scores[index];
            string change = from is double a && to is double b
                ? $"{a:G5} → {b:G5} {objective.Unit} ({(a == 0 ? "Δ " + (b - a).ToString("G4") : ((b - a) / Math.Abs(a) * 100).ToString("+0.0;-0.0;0") + "%")})"
                : "sin comparación";
            return $"{objective.Kind}: {change}";
        });
        paretoStatus.Text = $"Candidato #{id}: {string.Join(" / ", candidate.ParameterValues.Select((value, index) => $"{TwoStrokeParameters.Get(plan.Definition.Axes[index].Parameter).Label}={value:G5} {TwoStrokeParameters.Get(plan.Definition.Axes[index].Parameter).Unit}"))}. " + string.Join(" · ", deltas) + ". Verificá ×1/×2/×4 antes de aplicar; la incertidumbre experimental no está cuantificada.";
    }

    private void ExportPareto()
    {
        if (pareto is null) throw new ArgumentException("Ejecutá o reanudá una búsqueda Pareto antes de exportar.");
        var path = host.Choose(true, "CSV (*.csv)|*.csv", "pareto-2t.csv");
        if (path is null) return;
        ExportParetoTo(path);
        host.ShowStatus("Frente Pareto exportado a CSV.");
    }

    internal void ExportParetoTo(string path)
    {
        if (pareto is null) throw new ArgumentException("Ejecutá o reanudá una búsqueda Pareto antes de exportar.");
        using var writer = File.CreateText(path);
        writer.WriteLine("id,eligible,pareto,parameters,objectives,exclusion");
        foreach (var candidate in pareto.Candidates)
        {
            string Q(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
            writer.WriteLine(FormattableString.Invariant($"{candidate.Id},{candidate.Eligible},{pareto.ParetoFront.Contains(candidate.Id)},{Q(string.Join(";", candidate.ParameterValues.Select(v => v.ToString("R"))))},{Q(string.Join(";", candidate.Scores.Select(v => v?.ToString("R") ?? "")))},{Q(candidate.Exclusion)}"));
        }
    }

    internal void SetBusy(bool busy) => inputs.IsEnabled = files.IsEnabled = candidateActions.IsEnabled = !busy;

    private static DataGrid Grid(string name)
    {
        var grid = new DataGrid { IsReadOnly = true, CanUserAddRows = false, AutoGenerateColumns = true };
        AutomationProperties.SetName(grid, name);
        return grid;
    }

    private static ComboBox Combo(string name, double width)
    {
        var box = new ComboBox { Width = width, Margin = new Thickness(2) };
        AutomationProperties.SetName(box, name);
        return box;
    }

    private static TextBox Box(WrapPanel panel, string name, string text, double width)
    {
        var box = new TextBox { Text = text, Width = width, Margin = new Thickness(2), ToolTip = name };
        AutomationProperties.SetName(box, name);
        panel.Children.Add(box);
        return box;
    }

    private static WrapPanel AxisLine(string name, out ComboBox parameter, out TextBox start, out TextBox end, out TextBox step)
    {
        var panel = new WrapPanel();
        parameter = Combo(name, 250);
        panel.Children.Add(parameter);
        (string caption, string suffix)[] caps = [("Inicio", "inicio"), ("Fin", "fin"), ("Paso", "paso")];
        var boxes = new TextBox[3];
        for (int i = 0; i < caps.Length; i++)
        {
            panel.Children.Add(new TextBlock { Text = caps[i].caption, FontSize = 10, Foreground = Brushes.Gray, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            boxes[i] = Box(panel, $"{name} {caps[i].suffix}", "", 58);
        }
        start = boxes[0]; end = boxes[1]; step = boxes[2];
        return panel;
    }

    private static void Button(WrapPanel parent, string label, Action action)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => action();
        parent.Children.Add(button);
    }

    internal void AssignFirstAxis(TwoStrokeParameterSpec spec)
    {
        UpdateAxes();
        if (!first.Items.Contains(spec)) return;
        first.SelectedItem = spec;
        displays.SelectedIndex = 0;
        firstStart.Focus();
    }

    private void UpdateAxes()
    {
        TwoStrokeConfiguration? basis;
        try { basis = ReadBase(); }
        catch (ArgumentException) { basis = null; }
        var available = TwoStrokeParameters.All.Where(p => basis is null ? p.Id < TwoStrokeParameter.TransferLength1 :
            TwoStrokeParameters.Applies(p.Id, basis)).ToArray();
        if (first.ItemsSource is TwoStrokeParameterSpec[] previous && previous.SequenceEqual(available)) return;
        var a = first.SelectedItem;
        var b = second.SelectedItem;
        first.ItemsSource = available;
        second.ItemsSource = new object[] { "Sin segundo parámetro" }.Concat(available).ToArray();
        if (a is not null) first.SelectedItem = a;
        if (first.SelectedIndex < 0) first.SelectedIndex = 0;
        if (b is not null) second.SelectedItem = b;
        if (second.SelectedIndex < 0) second.SelectedIndex = 0;
    }

    private void FillSelected(ComboBox box, TextBox start, TextBox end, TextBox step)
    {
        start.IsEnabled = end.IsEnabled = step.IsEnabled = box.SelectedItem is TwoStrokeParameterSpec;
        if (box.SelectedItem is not TwoStrokeParameterSpec spec) return;
        host.Guard(() =>
        {
            var current = ReadBase();
            double value = spec.Read(current);
            start.Text = end.Text = TwoStrokeWindow.F(value);
            step.Text = "1";
        });
    }

    private static double Number(TextBox box) => TwoStrokeWindow.Parse(box.Text, AutomationProperties.GetName(box));
    private static int Rpm(TextBox box)
    {
        double value = Number(box);
        return value is >= 500 and <= 10000 && value == Math.Truncate(value)
            ? (int)value : throw new ArgumentException("Usá una RPM entera de la grilla.");
    }

    private static RpmBand? Band(TextBox start, TextBox end) =>
        string.IsNullOrWhiteSpace(start.Text) && string.IsNullOrWhiteSpace(end.Text) ? null : new(Rpm(start), Rpm(end));

    private static TwoStrokeAxis Axis(ComboBox parameter, TextBox start, TextBox end, TextBox step) =>
        parameter.SelectedItem is TwoStrokeParameterSpec spec
            ? new(spec.Id, Number(start), Number(end), Number(step))
            : throw new ArgumentException("Elegí un parámetro del estudio.");

    private TwoStrokeConfiguration ReadBase() => baseSource.SelectedIndex == 2
        ? loadedBase ?? throw new ArgumentException("Abrí un estudio para usar su motor base.")
        : host.StudyBase(baseSource.SelectedIndex == 1);

    private TwoStrokeStudy ReadPlan()
    {
        var basis = ReadBase();
        var axes = new List<TwoStrokeAxis> { Axis(first, firstStart, firstEnd, firstStep) };
        if (second.SelectedItem is TwoStrokeParameterSpec) axes.Add(Axis(second, secondStart, secondEnd, secondStep));
        var kind = ((ObjectiveChoice)objective.SelectedItem).Kind;
        var target = kind == ObjectiveKind.HighTorqueLimitedLowLoss
            ? new StudyObjective(kind, Band(bandStart, bandEnd), Band(lowStart, lowEnd), Number(lowLoss))
            : new StudyObjective(kind, Band(bandStart, bandEnd));
        return TwoStrokeStudy.Create(new(basis, axes, target));
    }

    private void Preview()
    {
        var preview = ReadPlan();
        int rejected = preview.Variants.Count(v => !TwoStrokeStudy.Admissible(v.Configuration));
        summary.Text = $"{preview.Variants.Count - 1} variantes · {preview.OperatingPoints} combinaciones variante/RPM, incluida A. " +
            $"{rejected} variantes inadmisibles según las reglas del motor antes de ejecutar.";
    }

    private async Task ExecuteStudy()
    {
        var activePlan = ReadPlan();
        if (!ConfirmDiscard()) return;
        int concurrency = (int)workers.SelectedItem;
        await host.Execute("Ejecutando estudio 2T…", async token =>
        {
            plan = activePlan;
            displays.SelectedIndex = 1;
            var partial = new Dictionary<int, TwoStrokeEvaluation>();
            run = null;
            Render();
            bool acceptingProgress = true;
            var progress = new Progress<TwoStrokeStudyProgress>(p =>
            {
                if (!acceptingProgress) return;
                partial[p.Evaluation.Id] = p.Evaluation;
                run = new(activePlan.Definition, partial.Values.OrderBy(row => row.Id).ToArray(), true, 0, concurrency);
                Render();
                host.ShowStatus($"Estudio 2T: {partial.Count}/{p.Total} configuraciones evaluadas.");
            });
            var result = await Task.Run(() => activePlan.Run(concurrency, token, progress));
            acceptingProgress = false;
            run = result;
            unsavedRun = result.Evaluations.Count > 0;
            Render();
            host.ShowStatus(result.Cancelled ? "Estudio 2T cancelado. Se conservan las evaluaciones completas."
                : "Estudio 2T terminado.");
        });
    }

    private async Task Verify()
    {
        if (plan is null || run is null || rows.SelectedItem is not Candidate { Id: > 0 } candidate)
            throw new ArgumentException("Seleccioná una variante convergida para contrastar con la base del estudio.");
        var active = plan;
        var snapshot = run;
        if (HistoricalRun(snapshot))
            throw new ArgumentException("Estudio histórico. Ejecutalo de nuevo antes de verificar los candidatos.");
        await host.Execute("Verificando candidato 2T…", async token =>
        {
            var progress = new Progress<string>(host.ShowStatus);
            var result = await Task.Run(() => active.Verify(snapshot, candidate.Id, token: token, progress: progress));
            run = snapshot with { Checks = [.. (snapshot.Checks ?? []).Where(c => c.CandidateId != candidate.Id), result] };
            unsavedRun = true;
            Render(candidate.Id);
            var delta = string.Join(" / ", result.Levels.Select(l => $"×{l.Scale}: {TwoStrokeWindow.F(l.Advantage)}"));
            summary.Text = $"#{candidate.Id} · {TwoStrokeWindow.StudyLabel(result.Verdict)} · {delta} {plan.Definition.Objective.Unit} · banda {TwoStrokeWindow.F(result.ObservedBand)}. " +
                string.Join(" ", result.Levels.Select(l => l.Error).Where(x => x is not null).Distinct());
            host.ShowStatus("Contraste de candidato terminado.");
        });
    }

    private void Render(int? keep = null)
    {
        if (plan is null || run is null)
        {
            rows.ItemsSource = null;
            heatMap.Children.Clear();
            ShowCandidate();
            return;
        }

        var baseline = run.Evaluations.FirstOrDefault(row => row.Id == 0)?.Sweep;
        int? previous = keep ?? (rows.SelectedItem as Candidate)?.Id;
        var table = run.Evaluations.Select(row =>
        {
            var score = plan.Score(row, baseline);
            bool compatible = row.Sweep is null || TwoStrokeWindow.CurrentRevision(row.Sweep);
            var check = run.Checks?.LastOrDefault(v => v.CandidateId == row.Id);
            var values = plan.Variants[row.Id].Values;
            return (Candidate: new Candidate(row.Id, row.Id == 0 ? "Base del estudio" : string.Join(" / ", values.Select(x => TwoStrokeWindow.F(x))),
                compatible ? row.Status switch
                {
                    StudyStatus.Completed => "Completado",
                    StudyStatus.Inadmissible => "Inadmisible",
                    StudyStatus.NonConverged => "Sin convergencia",
                    _ => "Fallo numérico"
                } : "Histórico / obsoleto",
                compatible ? score.Score : null, compatible ? score.LowMarginNm : null,
                check is null ? "Pendiente de refinamiento" : TwoStrokeWindow.StudyLabel(check.Verdict) +
                    (check.NumericalRevision == TwoStrokeStudy.VerificationRevision(plan.Definition.Base) && !HistoricalRun(run) ? "" : " · evidencia histórica"),
                row.Error ?? score.Exclusion ?? ""),
                Eligible: compatible && score.Eligible);
        }).OrderByDescending(x => x.Eligible)
            .ThenByDescending(x => x.Candidate.Objetivo is double value ? plan.Definition.Objective.Preference(value) : double.NegativeInfinity)
            .Select(x => x.Candidate).ToArray();
        rows.Columns[3].Header = $"Objetivo · {plan.Definition.Objective.Unit}";
        rows.ItemsSource = table;
        RenderHeatMap(table);
        rows.SelectedItem = table.FirstOrDefault(row => row.Id == previous) ?? table.FirstOrDefault();
        summary.Text = $"{run.Evaluations.Count}/{plan.Variants.Count} evaluadas · {plan.Definition.Objective.Unit} · " +
            string.Join(" / ", plan.Definition.Axes.Select(a => TwoStrokeParameters.Get(a.Parameter))) + " · orden preliminar en malla base.";
        if (HistoricalRun(run)) summary.Text += " Estudio histórico. Ejecutalo de nuevo para verificar con el solver actual.";
    }

    private void RenderHeatMap(Candidate[] table)
    {
        heatMap.Children.Clear();
        heatMap.RowDefinitions.Clear();
        heatMap.ColumnDefinitions.Clear();
        if (plan is null || plan.Definition.Axes.Count != 2)
        {
            heatMap.Children.Add(new TextBlock { Text = "Elegí dos ejes para construir el mapa." });
            return;
        }
        var variants = plan.Variants.Skip(1).ToArray();
        var x = variants.Select(v => v.Values[0]).Distinct().Order().ToArray();
        var y = variants.Select(v => v.Values[1]).Distinct().OrderDescending().ToArray();
        foreach (var _ in x.Prepend(0)) heatMap.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foreach (var _ in y.Prepend(0)) heatMap.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        void Add(FrameworkElement element, int row, int column)
        {
            System.Windows.Controls.Grid.SetRow(element,row);
            System.Windows.Controls.Grid.SetColumn(element,column);
            heatMap.Children.Add(element);
        }
        for (int i=0;i<x.Length;i++) Add(new TextBlock { Text = TwoStrokeWindow.F(x[i]), Margin = new Thickness(6) },0,i+1);
        for (int i=0;i<y.Length;i++) Add(new TextBlock { Text = TwoStrokeWindow.F(y[i]), Margin = new Thickness(6) },i+1,0);
        var scores = table.Where(c => c.Id > 0 && c.Objetivo.HasValue).Select(c => c.Objetivo!.Value).ToArray();
        double lower = scores.DefaultIfEmpty().Min(), upper = scores.DefaultIfEmpty().Max();
        var indexed = table.ToDictionary(c => c.Id);
        foreach (var variant in variants)
        {
            indexed.TryGetValue(variant.Id,out var cell);
            double? score = cell?.Objetivo;
            string content = score is { } number ? number.ToString("G5",System.Globalization.CultureInfo.CurrentCulture) : cell?.Estado ?? "Pendiente";
            var button = new Button { Margin = new Thickness(2), Content = content, MinWidth = 70, IsEnabled = cell is not null,
                ToolTip = cell is null ? "Candidato pendiente" : cell.Resolución + " · " + cell.Diagnóstico };
            if (score is { } s)
            {
                double f = upper > lower ? (s-lower)/(upper-lower) : .5;
                button.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(
                    (byte)(230 - 100*f),(byte)(243 - 40*f),(byte)(247 - 13*f)));
            }
            AutomationProperties.SetName(button,$"{variant.Values[0]:G5} / {variant.Values[1]:G5} · {content}");
            button.Click += (_,_) => { rows.SelectedItem = cell; displays.SelectedIndex = 2; };
            Add(button,Array.IndexOf(y,variant.Values[1])+1,Array.IndexOf(x,variant.Values[0])+1);
        }
    }

    private static bool HistoricalRun(TwoStrokeStudyRun run) =>
        run.Evaluations.Any(row => row.Sweep is not null && !TwoStrokeWindow.CurrentRevision(row.Sweep));

    private void ShowCandidate()
    {
        var baseline = run?.Evaluations.FirstOrDefault(row => row.Id == 0)?.Sweep;
        var result = rows.SelectedItem is Candidate candidate ? run?.Evaluations.FirstOrDefault(r => r.Id == candidate.Id)?.Sweep : null;
        TwoStrokeWindow.RenderCurves(power, torque, baseline, result);
        diagnostics.ItemsSource = result?.Runs.Select(TwoStrokeWindow.Describe).ToArray();
    }

    private void Apply()
    {
        if (plan is null || run is null || rows.SelectedItem is not Candidate { Id: > 0 } candidate ||
            run.Evaluations.FirstOrDefault(row => row.Id == candidate.Id) is not { Status: StudyStatus.Completed, Sweep: { } result })
            throw new ArgumentException("Seleccioná una variante con curva periódica completa.");
        host.Apply(plan.Variants[candidate.Id], result, run.Evaluations.FirstOrDefault(row => row.Id == 0)?.Sweep);
    }

    private void Open()
    {
        if (!ConfirmDiscard()) return;
        string? path = host.Choose(false, "Estudio Dino2 2T (*.json)|*.json", "estudio-2t.dino2.json");
        if (path is null) return;
        LoadStudy(path);
    }

    internal void LoadStudy(string path)
    {
        var loaded = TwoStrokeFiles.LoadStudy(path);
        plan = TwoStrokeStudy.Create(loaded.Definition);
        run = loaded;
        displays.SelectedIndex = 1;
        unsavedRun = false;
        loadedBase = loaded.Definition.Base;
        if (baseSource.Items.Count == 2) baseSource.Items.Add("Base del estudio abierto");
        baseSource.SelectedIndex = 2;
        void SetAxis(TwoStrokeAxis axis, ComboBox box, TextBox start, TextBox end, TextBox step)
        {
            box.SelectedItem = TwoStrokeParameters.Get(axis.Parameter);
            start.Text = Exact(axis.Start);
            end.Text = Exact(axis.End);
            step.Text = Exact(axis.Step);
        }
        static string Exact(double value) => value.ToString("R", System.Globalization.CultureInfo.CurrentCulture);
        var axes = loaded.Definition.Axes;
        SetAxis(axes[0], first, firstStart, firstEnd, firstStep);
        if (axes.Count == 2) SetAxis(axes[1], second, secondStart, secondEnd, secondStep);
        else second.SelectedIndex = 0;
        var target = loaded.Definition.Objective;
        objective.SelectedItem = objective.Items.Cast<ObjectiveChoice>().Single(choice => choice.Kind == target.Kind);
        bandStart.Text = target.Band?.Start.ToString() ?? "";
        bandEnd.Text = target.Band?.End.ToString() ?? "";
        lowStart.Text = target.LowBand?.Start.ToString() ?? "";
        lowEnd.Text = target.LowBand?.End.ToString() ?? "";
        lowLoss.Text = Exact(target.AllowedLowLossNm);
        workers.SelectedItem = loaded.Workers;
        Render();
        host.ShowStatus("Estudio 2T recuperado.");
    }

    internal bool ConfirmDiscard() => !unsavedRun || DesktopLayout.ConfirmChanges(host.DialogOwner, "Estudio 2T", () => { host.Guard(Save); return !unsavedRun; });

    private void Save()
    {
        if (run is null) throw new ArgumentException("Ejecutá primero un estudio.");
        string? path = host.Choose(true, "Estudio Dino2 2T (*.json)|*.json", "estudio-2t.dino2.json");
        if (path is null) return;
        TwoStrokeFiles.SaveStudy(path, run);
        unsavedRun = false;
        host.ShowStatus("Estudio 2T guardado.");
    }

    private void Export()
    {
        if (run is null) throw new ArgumentException("Ejecutá primero un estudio.");
        string? path = host.Choose(true, "CSV (*.csv)|*.csv", "estudio-2t.csv");
        if (path is null) return;
        TwoStrokeFiles.ExportStudy(path, run);
        host.ShowStatus("CSV de estudio 2T exportado.");
    }
}
