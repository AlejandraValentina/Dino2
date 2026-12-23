using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Dino2.Core.Calibration;
using Dino2.Storage;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class CalibrationWindow : EngineDocument
{
    private static readonly JsonSerializerOptions PhysicalExportJson = new(JsonSerializerDefaults.Web)
    { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    private CalibrationProblem? problem;
    private CalibrationResult? result;
    private PhysicalCalibrationCampaign? physicalCampaign;
    private PhysicalCalibrationResult? physicalResult;
    private string? physicalCampaignPath;
    private CancellationTokenSource? physicalCancellation;

    public CalibrationWindow()
    {
        InitializeComponent();
        DesktopLayout.Fit(this);
        DesktopLayout.Shortcut(this, Key.F5, ModifierKeys.None, RunButton);
        DesktopLayout.Shortcut(this, Key.Escape, ModifierKeys.None, CancelButton);
        DesktopLayout.Shortcut(this, Key.E, ModifierKeys.Control, ExportButton);
        FieldValidation.Attach(MapPathIndex, text => int.TryParse(text, out int index) && index >= 0
            ? null : "Ingresá un índice de ruta entero no negativo.");
        if (MapPathIndex.Parent is StackPanel pathPanel)
            pathPanel.Children.Add(FieldValidation.ErrorLabel(MapPathIndex));
        Closing += (_, e) => e.Cancel = !CanCloseDocument();
    }

    internal override bool CanCloseDocument()
    {
        if (physicalCancellation is null) return true;
        physicalCancellation.Cancel();
        return false;
    }

    private void SynchronizeActions()
    {
        bool idle = physicalCancellation is null;
        CampaignActions.IsEnabled = DiagnosticActions.IsEnabled = AuxiliaryActions.IsEnabled = idle;
        RunButton.IsEnabled = idle && (physicalCampaign is not null || problem is not null);
        ContinueButton.IsEnabled = idle && physicalCampaign is not null;
        CancelButton.IsEnabled = !idle;
        ExportButton.IsEnabled = idle && (result is not null || physicalResult is not null);
        ProfileButton.IsEnabled = RefineButton.IsEnabled = idle && physicalResult is not null;
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try
        {
            var path = Path.GetFullPath(dialog.FileName);
            var loaded = JsonSerializer.Deserialize<CalibrationProblem>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("El JSON no contiene una campaña.");
            loaded = loaded with { Source = path };
            loaded.Validate();
            problem = loaded;
            physicalCampaign = null; physicalResult = null; physicalCampaignPath = null;
            ContinueButton.IsEnabled = false;
            result = null;
            Parameters.ItemsSource = null;
            ClearDiagnostics();
            ExportButton.IsEnabled = false;
            RunButton.IsEnabled = true;
            ProfileButton.IsEnabled = false;
            CampaignInfo.Text = $"{problem.Name} · datos: {problem.DataClass} · observaciones: {problem.Observations.Count} · parámetros: {problem.Parameters.Count} · fuente: {problem.Source}";
            Status.Text = "Campaña validada. Revise procedencia, unidades, incertidumbres y parámetros antes del ajuste.";
        }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "No se pudo abrir la campaña", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void OpenPhysical_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Campaña física Dino2 (*.json)|*.json|Todos los archivos (*.*)|*.*" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        try { LoadPhysicalCampaign(dialog.FileName); }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "No se pudo abrir la campaña física", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal void LoadPhysicalCampaign(string path)
    {
        string fullPath = Path.GetFullPath(path);
        var loaded = JsonSerializer.Deserialize<PhysicalCalibrationCampaign>(File.ReadAllText(fullPath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("El JSON no contiene una campaña física.");
        physicalCampaignPath = fullPath;
        physicalCampaign = loaded;
        physicalResult = null; problem = null; result = null; Parameters.ItemsSource = null;
        ClearDiagnostics();
        SynchronizeActions();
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
            if (save.ShowDialog(DialogOwner) != true) return;
            try { await StartPhysicalCampaignAsync(save.FileName); return; }
            catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "Falló la calibración física", MessageBoxButton.OK, MessageBoxImage.Error); return; }
        }
        if (problem is not { } current) return;
        try
        {
            result = CalibrationEngine.Run(current);
            ShowFit(result);
            SynchronizeActions();
            Status.Text = $"Ajuste {result.Name} · objetivo ponderado {result.WeightedObjective:G6} · {result.Evaluations} evaluaciones · {result.Starts} arranques · {(result.BudgetExhausted ? "presupuesto agotado" : "completado")}. Intervalos locales por aproximación gaussiana.";
        }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "Falló la calibración", MessageBoxButton.OK, MessageBoxImage.Error); }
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
        if (open.ShowDialog(DialogOwner) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        try { await StartPhysicalCampaignAsync(save.FileName, open.FileName); }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "No se pudo continuar", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    internal async Task<PhysicalCalibrationResult?> StartPhysicalCampaignAsync(string resultPath, string? continuationCheckpoint = null)
    {
        if (physicalCampaign is null || physicalCampaignPath is null || physicalCancellation is not null)
            throw new InvalidOperationException("La acción requiere una campaña física y el solver disponible.");
        string campaignPath = physicalCampaignPath;
        physicalCancellation = new CancellationTokenSource();
        SynchronizeActions();
        Status.Text = "Ejecutando el solver físico…";
        try
        {
            physicalResult = await Task.Run(() => PhysicalCalibrationService.Run(campaignPath, resultPath,
                physicalCancellation.Token, progress => Dispatcher.BeginInvoke(() =>
                    Status.Text = $"Evaluación {progress.Evaluations} · objetivo {progress.Objective:G6} · mejor {progress.BestObjective:G6}"), continuationCheckpoint));
            ClearStudies();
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
            SynchronizeActions();
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => physicalCancellation?.Cancel();

    private async void Profile_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaign is null || physicalCampaignPath is null || Parameters.SelectedItem is not ParameterRow row)
        {
            MessageBox.Show(DialogOwner, "Ejecute una campaña y seleccione un parámetro libre en la tabla.", "Perfil físico", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var parameter = physicalCampaign.Parameters.SingleOrDefault(p => p.Name == row.Name);
        if (parameter is null || parameter.IsFixed) { Status.Text = "Seleccione un parámetro libre para calcular el perfil."; return; }
        var save = new SaveFileDialog { Filter = "Perfil de verosimilitud (*.json)|*.json", FileName = $"profile-{parameter.Name}.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        var grid = Enumerable.Range(0, 9).Select(i => parameter.Lower + i * (parameter.Upper - parameter.Lower) / 8).ToArray();
        physicalCancellation = new CancellationTokenSource();
        SynchronizeActions();
        Status.Text = $"Perfilando {parameter.Name}; se reoptimizan los demás parámetros en cada punto…";
        try
        {
            var profile = await Task.Run(() => PhysicalCalibrationService.Profile(physicalCampaignPath, parameter.Name, grid,
                startsPerPoint: 2, maximumEvaluationsPerPoint: Math.Max(120, physicalCampaign.MaximumEvaluations / 3),
                cancellation: physicalCancellation.Token, progress: (i, value, best) => Dispatcher.BeginInvoke(() =>
                    Status.Text = $"Perfil {parameter.Name}: punto {i}/{grid.Length} · fijado {value:G6} · mínimo {best:G6}")));
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(profile, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            ShowProfile(profile);
            Status.Text = $"Perfil físico guardado. Mínimo {profile.BestValue:G7}; intervalo {(profile.ProfileOpenAtLowerBound || profile.ProfileOpenAtUpperBound ? "abierto en una cota" : "cerrado en la rejilla")}; revise modos y puntos junto con la resolución de la malla.";
        }
        catch (OperationCanceledException) { Status.Text = "Perfil cancelado; la calibración original y sus resultados se conservan."; }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "Falló el perfil físico", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            physicalCancellation?.Dispose(); physicalCancellation = null;
            SynchronizeActions();
        }
    }

    private async void AcousticAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "CSV acústico digitizado (*.csv)|*.csv" };
        if (open.ShowDialog(DialogOwner) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico acústico (*.json)|*.json", FileName = "acoustic-auxiliary-fit.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var data = AcousticCalibrationCsv.Read(open.FileName);
            var fit = await Task.Run(() => SinglePoleAcousticCalibrator.Fit(data.Observations, data.SourceSha256, cancellation: token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return BankDetails.Text = $"Banco acústico {fit.DataClass} · β={fit.Fit.Parameters.Single(p => p.Name == "beta").Value:G6} · δ={fit.Fit.Parameters.Single(p => p.Name == "delta").Value:G6} · J={fit.Fit.WeightedObjective:G6}. Alcance del banco auxiliar.";
        });
    }

    private async void Refine_Click(object sender, RoutedEventArgs e)
    {
        if (physicalCampaignPath is null) return;
        var fit = new OpenFileDialog { Filter = "Resultado de ajuste físico (*.json)|*.json", Title = "Resultado opcional para fijar el vector evaluado" };
        string? fitPath = fit.ShowDialog(DialogOwner) == true ? fit.FileName : null;
        var save = new SaveFileDialog { Filter = "Presupuesto de refinamiento (*.json)|*.json", FileName = "physical-refinement.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        try { await RefinePhysicalAsync(save.FileName, fitPath); }
        catch (OperationCanceledException) { Status.Text = "Refinamiento cancelado; la calibración original y sus resultados se conservan."; }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "Falló el refinamiento físico", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    /// <summary>Dialog-free refinement entry point so automated smokes can exercise the solver-in-the-loop exploration.</summary>
    internal async Task<PhysicalRefinementResult> RefinePhysicalAsync(string outputPath, string? fitPath = null)
    {
        if (physicalCampaignPath is null)
            throw new InvalidOperationException("Abra una campaña física antes de refinar.");
        physicalCancellation = new CancellationTokenSource();
        SynchronizeActions();
        Status.Text = "Ejecutando refinamiento físico…";
        try
        {
            var result = await Task.Run(() => PhysicalCalibrationService.Refine(physicalCampaignPath, outputPath, fitPath,
                cancellation: physicalCancellation.Token), CancellationToken.None);
            if (result.AuditedFit is { } assessed) DisplayPhysicalResult(assessed);
            ShowRefinement(result);
            Status.Text = $"Refinamiento físico · {result.NumericalIdentificationStatus} · {result.SolverEvaluations} corridas. " +
                string.Join(", ", result.Categories.Select(c => c.Category + "=" + c.Status));
            return result;
        }
        finally
        {
            physicalCancellation.Dispose();
            physicalCancellation = null;
            SynchronizeActions();
        }
    }

    private void InspectCdNodes_Click(object sender, RoutedEventArgs e)
    {
        CalibrationPages.SelectedItem = NodesPage;
    }

    private void InstallCdMap_Click(object sender, RoutedEventArgs e)
    {
        string face = MapFace.Text.Trim();
        if (face.Length == 0 || !int.TryParse(MapPathIndex.Text, out int index) || index < 0)
        {
            Status.Text = "Indicá la cara declarada y un índice de ruta entero no negativo.";
            return;
        }
        var fit = new OpenFileDialog { Filter = "Ajuste de mapa Cd (*.json)|*.json" };
        if (fit.ShowDialog(DialogOwner) != true) return;
        var project = new OpenFileDialog { Filter = "Proyecto 2T (*.json)|*.json", Title = "Proyecto base 2T" };
        if (project.ShowDialog(DialogOwner) != true) return;
        var output = new SaveFileDialog { Filter = "Proyecto 2T (*.json)|*.json", FileName = "motor-2t-cd-calibrado.json" };
        if (output.ShowDialog(DialogOwner) != true) return;
        try { InstallCdMap(fit.FileName, project.FileName, output.FileName); }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "No se pudo instalar el mapa Cd", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    /// <summary>Dialog-free installation entry point so automated smokes can exercise a real map installation.</summary>
    internal InstalledCdMap InstallCdMap(string fitPath, string projectPath, string outputPath)
    {
        string target = (string)((ComboBoxItem)MapTarget.SelectedItem).Tag;
        string direction = (string)((ComboBoxItem)MapDirection.SelectedItem).Tag;
        string face = MapFace.Text.Trim();
        if (face.Length == 0 || !int.TryParse(MapPathIndex.Text, out int index) || index < 0)
            throw new InvalidDataException("Indicá la cara declarada y un índice de ruta entero no negativo.");
        var installed = CdMapCalibrationInstaller.Install(fitPath, projectPath, outputPath, target, face, direction, index);
        Status.Text = BankDetails.Text = $"Mapa Cd instalado en {installed.Target} · cara {installed.Face} · {installed.Direction} · cobertura {installed.ObservedCoverageFraction:P0} · {installed.GridNodes} nodos. Proyecto: {installed.OutputConfigurationPath}";
        return installed;
    }

    private void MapTarget_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MapFace is null || MapPathIndex is null) return;
        MapFace.Text = MapTarget.SelectedIndex switch { 1 => "crankcase", 2 => "cylinder", _ => "transfer" };
        if (MapTarget.SelectedIndex == 0) MapPathIndex.Text = "0";
        MapPathIndex.IsEnabled = MapTarget.SelectedIndex != 0;
    }

    private async void ThermalAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "Banco térmico JSON (*.json)|*.json" };
        if (open.ShowDialog(DialogOwner) != true) return;
        var save = new SaveFileDialog { Filter = "Diagnóstico térmico (*.json)|*.json", FileName = "thermal-auxiliary-fit.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
            var request = JsonSerializer.Deserialize<ThermalCalibrationRequest>(File.ReadAllText(open.FileName), options)
                ?? throw new InvalidDataException("Solicitud térmica vacía.");
            request = request with { SourceSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(open.FileName))) };
            var fit = await Task.Run(() => LumpedThermalCalibrator.Fit(request, token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return BankDetails.Text = $"Banco térmico {request.DataClass} · J={fit.Fit.WeightedObjective:G6} · {fit.Fit.Evaluations} evaluaciones. Resultado condicionado al modelo térmico concentrado.";
        });
    }

    private async void CdMapAux_Click(object sender, RoutedEventArgs e)
    {
        var open = new OpenFileDialog { Filter = "Solicitud de mapa Cd JSON (*.json)|*.json" };
        if (open.ShowDialog(DialogOwner) != true) return;
        var save = new SaveFileDialog { Filter = "Mapa Cd y diagnóstico (*.json)|*.json", FileName = "cd-map-fit.json" };
        if (save.ShowDialog(DialogOwner) != true) return;
        await RunAuxiliaryAsync(async token =>
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };
            var request = JsonSerializer.Deserialize<CdMapCalibrationRequest>(File.ReadAllText(open.FileName), options)
                ?? throw new InvalidDataException("Solicitud de mapa Cd vacía.");
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(open.FileName)));
            var fit = await Task.Run(() => CdMapCalibrator.Fit(request with { SourceSha256 = hash }, token), token);
            File.WriteAllText(save.FileName, JsonSerializer.Serialize(fit, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
            return BankDetails.Text = $"Mapa Cd {fit.DataClass} · nodos {fit.Map.Nodes.Count} · cobertura observada {string.Join(", ", fit.CoverageByFaceDirection.Select(x => x.Key + " " + x.Value.ToString("P0")))}. Evalúe el dominio antes de usarlo en un solver.";
        });
    }

    private async Task RunAuxiliaryAsync(Func<CancellationToken, Task<string>> operation)
    {
        physicalCancellation = new CancellationTokenSource();
        SynchronizeActions();
        Status.Text = "Ejecutando diagnóstico…";
        try { Status.Text = await operation(physicalCancellation.Token); }
        catch (OperationCanceledException) { Status.Text = "Banco auxiliar cancelado; no se publica un resultado parcial."; }
        catch (Exception ex) { MessageBox.Show(DialogOwner, ex.Message, "Falló el banco auxiliar", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            physicalCancellation?.Dispose(); physicalCancellation = null;
            SynchronizeActions();
        }
    }

    private void DisplayPhysicalResult(PhysicalCalibrationResult value)
    {
        physicalResult = value;
        var fit = value.Optimization;
        ShowFit(fit);
        ShowPhysicalEvidence(value);
        SynchronizeActions();
        Status.Text = $"Solver {value.SolverKind} · clase {value.Classification} · objetivo {fit.WeightedObjective:G6} · evaluaciones {fit.Evaluations} · ejecuciones físicas {value.SolverEvaluations}. Configuración: {value.CalibratedConfigurationPath}. " +
            (value.NumericalIdentificationStatus is { } assessment ? $"Resolución numérica {assessment}." : "Intervalos locales por aproximación gaussiana.");
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (physicalResult is not null)
        {
            var physicalDialog = new SaveFileDialog { Filter = "Diagnóstico físico (*.json)|*.json", FileName = "physical-calibration-result.json" };
            if (physicalDialog.ShowDialog(DialogOwner) != true) return;
            string calibratedCopy = Path.GetFullPath(physicalDialog.FileName) + ".calibrated.json";
            try
            {
                if (!Path.GetFullPath(physicalResult.CalibratedConfigurationPath).Equals(calibratedCopy, StringComparison.OrdinalIgnoreCase))
                    File.Copy(physicalResult.CalibratedConfigurationPath, calibratedCopy, true);
                var exported = physicalResult with { CalibratedConfigurationPath = calibratedCopy };
                File.WriteAllText(physicalDialog.FileName, JsonSerializer.Serialize(exported, PhysicalExportJson));
                Status.Text = "Diagnóstico y configuración calibrada exportados: " + physicalDialog.FileName;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Status.Text = "No se pudo exportar el diagnóstico. " + ex.Message;
            }
            return;
        }
        if (result is null) return;
        var dialog = new SaveFileDialog { Filter = "Diagnóstico de calibración (*.json)|*.json", FileName = "calibration-result.json" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        CalibrationEngine.SaveResult(dialog.FileName, result);
        Status.Text = "Diagnóstico exportado: " + dialog.FileName;
    }

    private sealed record ParameterRow(string Name, double Value, double? StandardUncertainty95, string InputClass, string Status, string CorrelationText);
}
