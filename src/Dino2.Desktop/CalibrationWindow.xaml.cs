using System.IO;
using System.Text.Json;
using System.Windows;
using Dino2.Core.Calibration;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class CalibrationWindow : Window
{
    private CalibrationProblem? problem;
    private CalibrationResult? result;
    private PhysicalCalibrationCampaign? physicalCampaign;
    private PhysicalCalibrationResult? physicalResult;
    private string? physicalCampaignPath;
    private CancellationTokenSource? physicalCancellation;

    public CalibrationWindow() => InitializeComponent();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var path = Path.GetFullPath(dialog.FileName);
            problem = JsonSerializer.Deserialize<CalibrationProblem>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("El JSON no contiene una campaña.");
            problem = problem with { Source = path };
            problem.Validate();
            physicalCampaign = null; physicalResult = null; physicalCampaignPath = null;
            ContinueButton.IsEnabled = false;
            result = null;
            Parameters.ItemsSource = null;
            ExportButton.IsEnabled = false;
            RunButton.IsEnabled = true;
            ProfileButton.IsEnabled = false;
            CampaignInfo.Text = $"{problem.Name} · datos: {problem.DataClass} · observaciones: {problem.Observations.Count} · parámetros: {problem.Parameters.Count} · fuente: {problem.Source}";
            Status.Text = "Campaña validada. Revise procedencia, unidades, incertidumbres y parámetros antes del ajuste.";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo abrir la campaña", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OpenPhysical_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña física Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(this) != true) return;
        try { LoadPhysicalCampaign(dialog.FileName); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo abrir la campaña física", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal void LoadPhysicalCampaign(string path)
    {
        physicalCampaignPath = Path.GetFullPath(path);
        physicalCampaign = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(physicalCampaignPath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("El JSON no contiene una campaña física.");
        physicalResult = null; problem = null; result = null; Parameters.ItemsSource = null;
        ExportButton.IsEnabled = false; RunButton.IsEnabled = true; ProfileButton.IsEnabled = false;
        ContinueButton.IsEnabled = true;
        CampaignInfo.Text = $"{physicalCampaign.Name} · solver: {physicalCampaign.SolverKind} · clase: {physicalCampaign.DataClass} · observaciones: {physicalCampaign.Observations.Count} · parámetros: {physicalCampaign.Parameters.Count} · fuente: {physicalCampaignPath}";
        Status.Text = "Campaña física cargada. El solver validará el proyecto, los bindings y los dominios al ejecutar.";
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaign is not null && physicalCampaignPath is not null)
        {
            var save = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
            if (save.ShowDialog(this) != true) return;
            try { await StartPhysicalCampaignAsync(save.FileName); return; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló la calibración física", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        }
        if (problem is null) return;
        try
        {
            result = CalibrationEngine.Run(problem);
            Parameters.ItemsSource = result.Parameters.Select(p => new ParameterRow(p.Name, p.Value, p.StandardUncertainty95, p.InputClass,
                p.BoundaryActive ? "Indeterminado · cota activa" : p.Status switch { ParameterStatus.Fixed => "Fijado", ParameterStatus.Identified => "Estimado · identificado", ParameterStatus.PartiallyIdentified => "Parcialmente identificado", _ => "Indeterminado" },
                string.Join("; ", p.Correlations.Select(c => $"{c.Key}: {c.Value:+0.000;-0.000}")))).ToArray();
            ExportButton.IsEnabled = true;
            Status.Text = $"Ajuste {result.Name} · objetivo ponderado {result.WeightedObjective:G6} · {result.Evaluations} evaluaciones · {result.Starts} arranques · {(result.BudgetExhausted ? "presupuesto agotado" : "completado")}. Los intervalos son aproximaciones locales lineales; consulte residuos y valores singulares en el JSON.";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló la calibración", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal PhysicalCalibrationResult RunPhysicalCampaign(string resultPath)
    {
        if (physicalCampaign is null || physicalCampaignPath is null)
            throw new InvalidOperationException("Abra una campaña física antes de ejecutar.");
        Status.Text = "Ejecutando el solver físico…";
        physicalResult = PhysicalCalibrationService.Run(physicalCampaignPath, resultPath);
        DisplayPhysicalResult(physicalResult);
        return physicalResult;
    }

    private async void Continue_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "Checkpoint Dino2 (*.checkpoint.json)|*.checkpoint.json" };
        if (open.ShowDialog(this) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
        if (save.ShowDialog(this) != true) return;
        try { await StartPhysicalCampaignAsync(save.FileName, open.FileName); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo continuar", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal async Task<PhysicalCalibrationResult?> StartPhysicalCampaignAsync(string resultPath, string? continuationCheckpoint = null)
    {
        if (physicalCampaign is null || physicalCampaignPath is null || physicalCancellation is not null)
            throw new InvalidOperationException("La acción requiere una campaña física y el solver disponible.");
        string campaignPath = physicalCampaignPath;
        physicalCancellation = new CancellationTokenSource();
        RunButton.IsEnabled = false;
        ContinueButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ExportButton.IsEnabled = false;
        Status.Text = "Ejecutando el solver físico…";
        try
        {
            physicalResult = await Task.Run(() => PhysicalCalibrationService.Run(campaignPath, resultPath,
                physicalCancellation.Token, progress => Dispatcher.BeginInvoke(() =>
                    Status.Text = $"Evaluación {progress.Evaluations} · objetivo {progress.Objective:G6} · mejor {progress.BestObjective:G6}"), continuationCheckpoint));
            DisplayPhysicalResult(physicalResult);
            return physicalResult;
        }
        catch (OperationCanceledException)
        {
            Status.Text = "Calibración cancelada; se conserva el último checkpoint atómico disponible.";
            return null;
        }
        finally
        {
            physicalCancellation.Dispose();
            physicalCancellation = null;
            RunButton.IsEnabled = true;
            ContinueButton.IsEnabled = physicalCampaign is not null;
            CancelButton.IsEnabled = false;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => physicalCancellation?.Cancel();

    private async void Profile_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaign is null || physicalCampaignPath is null || Parameters.SelectedItem is not ParameterRow row)
        {
            MessageBox.Show(this, "Ejecute una campaña y seleccione un parámetro libre en la tabla.", "Perfil físico", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var parameter = physicalCampaign.Parameters.SingleOrDefault(p => p.Name == row.Name);
        if (parameter is null || parameter.IsFixed) { Status.Text = "Seleccione un parámetro libre para calcular el perfil."; return; }
        var save = new SaveFileDialog { Filter = "Perfil de verosimilitud (*.json)|*.json", FileName = $"profile-{parameter.Name}.json" };
        if (save.ShowDialog(this) != true) return;
        var grid = Enumerable.Range(0, 9).Select(i => parameter.Lower + i * (parameter.Upper - parameter.Lower) / 8).ToArray();
        physicalCancellation = new CancellationTokenSource();
        RunButton.IsEnabled = false; ProfileButton.IsEnabled = false; CancelButton.IsEnabled = true; ExportButton.IsEnabled = false;
        Status.Text = $"Perfilando {parameter.Name}; se reoptimizan los demás parámetros en cada punto…";
        try
        {
            var profile = await Task.Run(() => PhysicalCalibrationService.Profile(physicalCampaignPath, parameter.Name, grid,
                startsPerPoint: 2, maximumEvaluationsPerPoint: Math.Max(120, physicalCampaign.MaximumEvaluations / 3),
                cancellation: physicalCancellation.Token, progress: (i, value, best) => Dispatcher.BeginInvoke(() =>
                    Status.Text = $"Perfil {parameter.Name}: punto {i}/{grid.Length} · fijado {value:G6} · mínimo {best:G6}")));
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(profile, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            Status.Text = $"Perfil físico guardado. Mínimo {profile.BestValue:G7}; intervalo {(profile.ProfileOpenAtLowerBound || profile.ProfileOpenAtUpperBound ? "abierto en una cota" : "cerrado en la rejilla")}; revise modos y puntos junto con la resolución de la malla.";
        }
        catch (OperationCanceledException) { Status.Text = "Perfil cancelado; la calibración original y sus resultados se conservan."; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló el perfil físico", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            physicalCancellation?.Dispose(); physicalCancellation = null;
            RunButton.IsEnabled = true; ProfileButton.IsEnabled = true; CancelButton.IsEnabled = false;
        }
    }

    private async void AcousticAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "CSV acústico digitizado (*.csv)|*.csv" };
        if (open.ShowDialog(this) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico acústico (*.json)|*.json", FileName = "acoustic-auxiliary-fit.json" };
        if (save.ShowDialog(this) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var data = AcousticCalibrationCsv.Read(open.FileName);
            var fit = await Task.Run(() => SinglePoleAcousticCalibrator.Fit(data.Observations, data.SourceSha256, cancellation: token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return $"Banco acústico {fit.DataClass} · β={fit.Fit.Parameters.Single(p => p.Name == "beta").Value:G6} · δ={fit.Fit.Parameters.Single(p => p.Name == "delta").Value:G6} · J={fit.Fit.WeightedObjective:G6}. Describe el banco auxiliar, no un motor.";
        });
    }

    private async void Refine_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaignPath is null) return;
        var fit = new OpenFileDialog { Filter = "Resultado de ajuste físico (*.json)|*.json", Title = "Resultado opcional para fijar el vector evaluado" };
        string? fitPath = fit.ShowDialog(this) == true ? fit.FileName : null;
        var save = new SaveFileDialog { Filter = "Presupuesto de refinamiento (*.json)|*.json", FileName = "physical-refinement.json" };
        if (save.ShowDialog(this) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var result = await Task.Run(() => PhysicalCalibrationService.Refine(physicalCampaignPath, save.FileName, fitPath, cancellation: token), token);
            if (result.AuditedFit is { } assessed) DisplayPhysicalResult(assessed);
            return $"Refinamiento físico · {result.NumericalIdentificationStatus} · {result.SolverEvaluations} corridas. " +
                string.Join(", ", result.Categories.Select(c => c.Category + "=" + c.Status));
        });
    }

    private void InspectCdNodes_Click(object sender, RoutedEventArgs e)
    {
        if (physicalResult is not { CalibratedMapNodes.Count: > 0 } fit)
        {
            Status.Text = "Ejecute primero una campaña física con nodos Cd ajustados.";
            return;
        }

        var rows = fit.CalibratedMapNodes.Select(node => new
        {
            Parámetro = node.Parameter, Apertura = node.Opening, RelaciónP = node.PressureRatio,
            node.Cd, Incertidumbre95 = node.StandardUncertainty95, Cara = node.Face, Sentido = node.Direction,
            Correlaciones = string.Join(", ", node.Correlations.Select(pair => $"{pair.Key} {pair.Value:G4}")),
            Modelo = node.CompatibleModel, Fuente = node.Source, node.SourceSha256
        }).ToArray();
        var window = new Window
        {
            Owner = this, Title = $"Nodos Cd · {fit.NumericalIdentificationStatus ?? "diagnóstico local"}",
            Width = 960, Height = 410, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new System.Windows.Controls.DataGrid { ItemsSource = rows, IsReadOnly = true, CanUserAddRows = false }
        };
        window.ShowDialog();
    }

    private void InstallCdMap_Click(object sender, RoutedEventArgs e)
    {
        var fit = new OpenFileDialog { Filter = "Ajuste de mapa Cd (*.json)|*.json" };
        if (fit.ShowDialog(this) != true) return;
        var project = new OpenFileDialog { Filter = "Proyecto 2T (*.json)|*.json", Title = "Proyecto base 2T" };
        if (project.ShowDialog(this) != true) return;
        string? target = Prompt("Destino", "aggregate-transfer-0d, ports-v4-crankcase o ports-v4-cylinder", "aggregate-transfer-0d");
        if (target is null) return;
        string? face = Prompt("Cara", "upstream o downstream", "upstream");
        if (face is null) return;
        string? direction = Prompt("Dirección", "forward o reverse", "forward");
        if (direction is null) return;
        string? indexText = Prompt("Índice de ruta", "Índice de ducto transfer (0 en mapa 0D)", "0");
        if (indexText is null || !int.TryParse(indexText, out int index) || index < 0) return;
        var output = new SaveFileDialog { Filter = "Proyecto 2T (*.json)|*.json", FileName = "motor-2t-cd-calibrado.json" };
        if (output.ShowDialog(this) != true) return;
        try
        {
            var installed = CdMapCalibrationInstaller.Install(fit.FileName, project.FileName, output.FileName, target, face, direction, index);
            Status.Text = $"Mapa Cd instalado en {installed.Target} · cara {installed.Face} · {installed.Direction} · cobertura {installed.ObservedCoverageFraction:P0} · {installed.GridNodes} nodos. Proyecto: {installed.OutputConfigurationPath}";
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "No se pudo instalar el mapa Cd", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private string? Prompt(string title, string label, string initial)
    {
        var input = new System.Windows.Controls.TextBox { Text = initial, MinWidth = 360, Margin = new Thickness(0, 6, 0, 12) };
        var ok = new System.Windows.Controls.Button { Content = "Aceptar", IsDefault = true, Padding = new Thickness(14, 5, 14, 5), HorizontalAlignment = HorizontalAlignment.Right };
        var window = new Window { Title = title, Owner = this, SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = new System.Windows.Controls.StackPanel { Margin = new Thickness(14), Children =
            { new System.Windows.Controls.TextBlock { Text = label }, input, ok } } };
        ok.Click += (_, _) => window.DialogResult = true;
        return window.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private async void ThermalAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "Banco térmico JSON (*.json)|*.json" };
        if (open.ShowDialog(this) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico térmico (*.json)|*.json", FileName = "thermal-auxiliary-fit.json" };
        if (save.ShowDialog(this) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
            var request = JsonSerializer.Deserialize<ThermalCalibrationRequest>(File.ReadAllText(open.FileName), options)
                ?? throw new InvalidDataException("Solicitud térmica vacía.");
            request = request with { SourceSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(open.FileName))) };
            var fit = await Task.Run(() => LumpedThermalCalibrator.Fit(request, token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return $"Banco térmico {request.DataClass} · J={fit.Fit.WeightedObjective:G6} · {fit.Fit.Evaluations} evaluaciones. Resultado condicionado al modelo lumped; no es calibración de motor.";
        });
    }

    private async void CdMapAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "Solicitud de mapa Cd JSON (*.json)|*.json" };
        if (open.ShowDialog(this) != true) return;
        var save = new SaveFileDialog { Filter = "Mapa Cd y diagnóstico (*.json)|*.json", FileName = "cd-map-fit.json" };
        if (save.ShowDialog(this) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
            var request = JsonSerializer.Deserialize<CdMapCalibrationRequest>(File.ReadAllText(open.FileName), options)
                ?? throw new InvalidDataException("Solicitud de mapa Cd vacía.");
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(open.FileName)));
            var fit = await Task.Run(() => CdMapCalibrator.Fit(request.Observations, hash, request.DataClass, request.Seed,
                request.MaximumEvaluations, request.AdjacentLogSmoothnessSigma, request.LogCovarianceBlocks, token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return $"Mapa Cd {fit.DataClass} · nodos {fit.Map.Nodes.Count} · cobertura observada {string.Join(", ", fit.CoverageByFaceDirection.Select(x => x.Key + " " + x.Value.ToString("P0")))}. Evalúe el dominio antes de usarlo en un solver.";
        });
    }

    private async Task RunAuxiliaryAsync(Func<CancellationToken, Task<string>> operation)
    {
        physicalCancellation = new CancellationTokenSource();
        RunButton.IsEnabled = false; ProfileButton.IsEnabled = false; CancelButton.IsEnabled = true; ExportButton.IsEnabled = false;
        Status.Text = "Ejecutando banco auxiliar de identificación…";
        try { Status.Text = await operation(physicalCancellation.Token); }
        catch (OperationCanceledException) { Status.Text = "Banco auxiliar cancelado; no se publica un resultado parcial."; }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Falló el banco auxiliar", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            physicalCancellation?.Dispose(); physicalCancellation = null;
            RunButton.IsEnabled = physicalCampaign is not null || problem is not null;
            ProfileButton.IsEnabled = physicalCampaign is not null && physicalResult is not null;
            CancelButton.IsEnabled = false;
        }
    }

    private void DisplayPhysicalResult(PhysicalCalibrationResult value)
    {
        physicalResult = value;
        var fit = value.Optimization;
        Parameters.ItemsSource = fit.Parameters.Select(p => new ParameterRow(p.Name, p.Value, p.StandardUncertainty95, p.InputClass,
            p.BoundaryActive ? "Indeterminado · cota activa" : p.Status switch { ParameterStatus.Fixed => "Fijado", ParameterStatus.Identified => "Estimado · identificado", ParameterStatus.PartiallyIdentified => "Parcialmente identificado", _ => "Indeterminado" },
            string.Join("; ", p.Correlations.Select(c => $"{c.Key}: {c.Value:+0.000;-0.000}")))).ToArray();
        ExportButton.IsEnabled = true;
        ProfileButton.IsEnabled = true;
        RefineButton.IsEnabled = true;
        Status.Text = $"Solver {value.SolverKind} · clase {value.Classification} · objetivo {fit.WeightedObjective:G6} · evaluaciones {fit.Evaluations} · ejecuciones físicas {value.SolverEvaluations}. Configuración: {value.CalibratedConfigurationPath}. " +
            (value.NumericalIdentificationStatus is { } assessment ? $"Resolución numérica {assessment}." : "Intervalos locales por aproximación gaussiana.");
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (physicalResult is not null)
        {
            var physicalDialog = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
            if (physicalDialog.ShowDialog(this) != true) return;
            string calibratedCopy = Path.GetFullPath(physicalDialog.FileName) + ".calibrated.json";
            File.Copy(physicalResult.CalibratedConfigurationPath, calibratedCopy, true);
            var exported = physicalResult with { CalibratedConfigurationPath = calibratedCopy };
            File.WriteAllText(physicalDialog.FileName, JsonSerializer.Serialize(exported, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            Status.Text = "Diagnóstico y configuración calibrada exportados: " + physicalDialog.FileName;
            return;
        }
        if (result is null) return;
        var dialog = new SaveFileDialog { Filter = "Diagnóstico de calibración (*.json)|*.json", FileName = "calibration-result.json" };
        if (dialog.ShowDialog(this) != true) return;
        CalibrationEngine.SaveResult(dialog.FileName, result);
        Status.Text = "Diagnóstico exportado: " + dialog.FileName;
    }

    private sealed record ParameterRow(string Name, double Value, double? StandardUncertainty95, string InputClass, string Status, string CorrelationText);
}
