using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core;
using Dino2.Storage;
using Dino2.Core.Calibration;
using Microsoft.Win32;

namespace Dino2.Desktop;

public partial class MainWindow : EngineDocument
{
    private readonly List<TextBox> inputs = [];
    private bool populating;
    private bool dirty;
    private string? projectPath;
    internal OttoResult? Result { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        DisplayPreferences.AttachPowerGrid(ResultsTable);
        DesktopLayout.Fit(this);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.F5, System.Windows.Input.ModifierKeys.None, CalculateButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.O, System.Windows.Input.ModifierKeys.Control, OpenButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control, SaveButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.S, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift, SaveAsButton);
        DesktopLayout.Shortcut(this, System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control, ExportButton);
        string[] labels = ["Diámetro [mm]", "Carrera [mm]", "Relación de compresión [–]",
            "Presión inicial absoluta [kPa]", "Temperatura inicial [K]", "Calor aportado [kJ/kg aire]",
            "Gamma = cp/cv [–]", "R del gas [J/(kg·K)]", "RPM inicial", "RPM final", "Paso RPM"];
        for (int i = 0; i < labels.Length; i++)
        {
            var label = new Label { Content = labels[i], Padding = new Thickness(0, 8, 0, 3) };
            var input = new TextBox { Name = "Input" + i };
            RegisterName(input.Name, input);
            System.Windows.Automation.AutomationProperties.SetName(input, labels[i]);
            label.Target = input;
            inputs.Add(input);
            bool rpm = i >= 8; // RPM inicial, final y paso son enteras.
            FieldValidation.Attach(input, text => FieldValidation.Invariant(text, rpm));
            Fields.Children.Add(label);
            Fields.Children.Add(input);
            Fields.Children.Add(FieldValidation.ErrorLabel(input));
            input.TextChanged += (_, _) =>
            {
                if (populating) return;
                dirty = true;
                UpdateProjectTitle();
                ClearResults();
                Status.Text = "Configuración modificada: vuelva a calcular. Cambios sin guardar.";
            };
        }
        Populate(OttoConfiguration.Example);
        ConfigureRecovery("otto", () => dirty,
            path => RecoveryStore.Write(path, new RecoveryDraft(projectPath, inputs.Select(input => input.Text).ToArray())),
            path =>
            {
                var draft = RecoveryStore.Read<RecoveryDraft>(path);
                if (draft.Fields.Length != inputs.Count) throw new InvalidDataException("Borrador Otto incompatible.");
                projectPath = draft.Path;
                for (int i = 0; i < inputs.Count; i++) inputs[i].Text = draft.Fields[i];
                dirty = true;
                UpdateProjectTitle();
            }, message => Status.Text = message);
        Closing += (_, e) => { e.Cancel = !ConfirmDiscard(); if (!e.Cancel) ClearRecovery(); };
    }

    private void Populate(OttoConfiguration c)
    {
        double[] values = [c.BoreM * 1000, c.StrokeM * 1000, c.CompressionRatio,
            c.InitialPressurePa / 1000, c.InitialTemperatureK, c.HeatInputJPerKg / 1000,
            c.Gamma, c.GasConstantJPerKgK, c.RpmStart, c.RpmEnd, c.RpmStep];
        populating = true;
        for (int i = 0; i < inputs.Count; i++) inputs[i].Text = values[i].ToString("R", CultureInfo.InvariantCulture);
        populating = false;
        dirty = false;
        ClearResults();
    }

    private OttoConfiguration ReadConfiguration()
    {
        double Read(int i)
        {
            if (!FieldValidation.TryParseInvariant(inputs[i].Text, out var value))
            {
                inputs[i].Focus();
                throw new ArgumentException($"Revise «{System.Windows.Automation.AutomationProperties.GetName(inputs[i])}»: introduzca un número finito sin separadores de miles.");
            }
            return value;
        }
        int Rpm(int i)
        {
            double value = Read(i);
            if (value != Math.Truncate(value) || value < 1 || value > 30_000)
            {
                // UX-02: identificar el campo responsable (etiqueta accesible), enfocarlo y marcarlo.
                string field = System.Windows.Automation.AutomationProperties.GetName(inputs[i]);
                string message = $"{field}: las RPM y el paso deben ser enteros entre 1 y 30000.";
                inputs[i].Focus();
                FieldValidation.Apply(inputs[i], message);
                throw new ArgumentException(message);
            }
            return (int)value;
        }
        var config = new OttoConfiguration(Read(0) / 1000, Read(1) / 1000, Read(2),
            Read(3) * 1000, Read(4), Read(5) * 1000, Read(6), Read(7), Rpm(8), Rpm(9), Rpm(10));
        config.Validate();
        return config;
    }

    private void ClearResults()
    {
        Result = null;
        ResultsTable.ItemsSource = null;
        StatesTable.ItemsSource = null;
        PowerPlot.SetPoints(null);
        TorquePlot.SetPoints(null);
        Summary.Text = "Sin resultados para la configuración actual.";
        Balance.Text = "Calcule para inspeccionar el ciclo.";
        ExportButton.IsEnabled = false;
    }

    private void Calculate_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        var result = OttoCycle.Calculate(ReadConfiguration());
        Result = result;
        PowerPlot.SetPoints(result.Points);
        TorquePlot.SetPoints(result.Points);
        ResultsTable.ItemsSource = result.Points;
        StatesTable.ItemsSource = result.States;
        Summary.Text = FormattableString.Invariant($"{result.DisplacementM3 * 1e6:F2} cm³  ·  η ideal {result.Efficiency:P2}  ·  Trabajo {result.WorkJ:F3} J/ciclo  ·  IMEP {result.ImepPa / 1e5:F3} bar");
        Balance.Text = FormattableString.Invariant($"Masa encerrada: {result.MassKg:G8} kg\nQ entrada: {result.HeatInJ:F6} J/ciclo\nQ rechazado (magnitud): {result.HeatOutJ:F6} J/ciclo\nTrabajo neto indicado: {result.WorkJ:F6} J/ciclo\nResidual Qentrada − Qrechazado − W: {result.HeatInJ - result.HeatOutJ - result.WorkJ:E3} J\nRendimiento límite q→0: {result.Efficiency:P4} (con q=0, W/Q no está definido).");
        ExportButton.IsEnabled = true;
        Status.Text = $"{result.Points.Count} regímenes calculados · {OttoCycle.ModelId}. Pase el cursor por las curvas para inspeccionar valores.";
    });


    internal void SaveTo(string path)
    {
        ConfigurationFile.Save(path, ReadConfiguration());
        dirty = false;
        projectPath = Path.GetFullPath(path);
        UpdateProjectTitle();
        ClearRecovery(explicitSave: true);
        Status.Text = "Configuración guardada: " + path;
    }

    internal void LoadFrom(string path)
    {
        var config = ConfigurationFile.Load(path); // Validate completely before replacing the editor.
        Populate(config);
        projectPath = Path.GetFullPath(path);
        UpdateProjectTitle();
        ClearRecovery();
        Status.Text = "Configuración recuperada. Pulse Calcular para regenerar los resultados.";
    }

    internal override bool CanCloseDocument() => ConfirmDiscard();

    internal override Task<bool> OpenProjectFileAsync(string path)
    {
        if (!ConfirmDiscard()) return Task.FromResult(false);
        LoadFrom(path);
        projectPath = null;
        dirty = true;
        UpdateProjectTitle();
        return Task.FromResult(true);
    }

    private sealed record RecoveryDraft(string? Path, string[] Fields);

    private void UpdateProjectTitle() => Title = "Dino2 · Otto ideal · " +
        (projectPath is null ? "Sin nombre" : Path.GetFileName(projectPath)) + (dirty ? " *" : "");

    private bool ConfirmDiscard() => !dirty || DesktopLayout.ConfirmChanges(DialogOwner, Title, () => SaveProject(false));

    private void Example_Click(object sender, RoutedEventArgs e)
    {
        if (!ConfirmDiscard()) return;
        Populate(OttoConfiguration.Example);
        projectPath = null;
        ClearRecovery();
        dirty = true;
        UpdateProjectTitle();
        Status.Text = "Proyecto nuevo a partir de la plantilla Otto ideal.";
    }

    /// <summary>WIZ-03: abre el asistente de creación de motor (2T/4T) como ventana propia.</summary>
    private void Wizard_Click(object sender, RoutedEventArgs e)
    {
        var wizard = new WizardWindow { Owner = this };
        wizard.Show();
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveProject(false);
    private void SaveAs_Click(object sender, RoutedEventArgs e) => SaveProject(true);

    private bool SaveProject(bool saveAs)
    {
        bool saved = false;
        Guard(() =>
        {
            string? path = saveAs ? null : projectPath;
            if (path is null)
            {
                var dialog = new SaveFileDialog { Filter = "Configuración Dino2 (*.json)|*.json", FileName = "motor.json" };
                if (dialog.ShowDialog(DialogOwner) != true) return;
                path = dialog.FileName;
            }
            SaveTo(path);
            saved = true;
        });
        return saved;
    }

    private void Open_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (!ConfirmDiscard()) return;
        var dialog = new OpenFileDialog { Filter = "Configuración Dino2 (*.json)|*.json" };
        if (dialog.ShowDialog(DialogOwner) == true) LoadFrom(dialog.FileName);
    });

    private void Export_Click(object sender, RoutedEventArgs e) => Guard(() =>
    {
        if (Result is null) return;
        var dialog = new SaveFileDialog { Filter = "Resultados CSV (*.csv)|*.csv", FileName = "otto-ideal.csv" };
        if (dialog.ShowDialog(DialogOwner) != true) return;
        ResultCsv.Save(dialog.FileName, Result);
        Status.Text = "Resultados e inputs del cálculo exportados: " + dialog.FileName;
    });

    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            Status.Text = "No se completó la operación: " + ex.Message;
        }
    }
}
