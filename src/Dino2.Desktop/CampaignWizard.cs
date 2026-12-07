using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using Dino2.Core.Calibration;
using Dino2.Storage;

namespace Dino2.Desktop;

public partial class CalibrationWindow
{
    private void CreateCampaign_Click(object sender, RoutedEventArgs e)
    {
        var source = new OpenFileDialog { Title = "Configuración 4T histórica", Filter = "Proyecto 4T|*.json" };
        if (source.ShowDialog(DialogOwner) != true) return;
        var csv = new OpenFileDialog { Title = "Mediciones con procedencia", Filter = "Datos CSV|*.csv" };
        if (csv.ShowDialog(DialogOwner) != true) return;
        try
        {
            var configuration = FourStrokeFiles.Load(source.FileName).Current;
            var (calibration, reserved) = CampaignCsv.Read(csv.FileName);
            var panel = new StackPanel { Margin = new Thickness(16), Width = 430 };
            var label = new TextBlock { Text = $"{calibration.Length} mediciones de ajuste · {reserved.Length} mediciones reservadas",
                TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(label);
            void Field(string title, Control field)
            {
                panel.Children.Add(new Label { Content = title, Target = field });
                System.Windows.Automation.AutomationProperties.SetName(field, title);
                panel.Children.Add(field);
            }
            var name = new TextBox { Text = Path.GetFileNameWithoutExtension(csv.FileName) };
            Field("Nombre de campaña", name);
            var dataClass = new ComboBox { ItemsSource = new[] { "experimental-raw", "experimental-digitized", "synthetic" }, SelectedIndex = 0 };
            Field("Clase de datos", dataClass);
            var parameter = new ComboBox { ItemsSource = new[] { "Fricción constante [Pa]" }, SelectedIndex = 0 };
            Field("Parámetro ajustable 4T", parameter);
            var lower = new TextBox { Text = (configuration.Friction.ConstantPa / 2).ToString("R",CultureInfo.CurrentCulture) };
            var upper = new TextBox { Text = (configuration.Friction.ConstantPa * 1.5).ToString("R",CultureInfo.CurrentCulture) };
            Field("Límite inferior [Pa]", lower);
            Field("Límite superior [Pa]", upper);
            var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,7,0,0) };
            panel.Children.Add(error);
            var build = new Button { Content = "Revisar y guardar…", IsDefault = true };
            var cancel = new Button { Content = "Cancelar", IsCancel = true };
            var commands = new WrapPanel();
            commands.Children.Add(build); commands.Children.Add(cancel); panel.Children.Add(commands);
            var dialog = new Window { Owner = DialogOwner, Title = "Nueva campaña física 4T", Content = panel,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false };
            string? written = null;
            build.Click += (_,_) =>
            {
                try
                {
                    if (!FieldValidation.TryParseInvariant(lower.Text,out double lo) || !FieldValidation.TryParseInvariant(upper.Text,out double hi))
                        throw new ArgumentException("Revisá los límites del parámetro.");
                    var campaign = new PhysicalCalibrationCampaign(name.Text.Trim(),"four-stroke",source.FileName,
                        [new("friction_constant",configuration.Friction.ConstantPa,lo,hi)],
                        [new("friction_constant","F","Pa","friction.constantPa")],calibration,(string)dataClass.SelectedItem,
                        Starts: 1,MaximumEvaluations: 100);
                    string directory = Path.GetDirectoryName(source.FileName)!;
                    PhysicalCalibrationService.Review(campaign,directory);
                    if (reserved.Length != 0) PhysicalCalibrationService.Review(campaign with { Observations = reserved },directory);
                    var save = new SaveFileDialog { Filter = "Campaña física|*.json", FileName = "campaña-4t.json" };
                    if (save.ShowDialog(dialog) != true) return;
                    if (reserved.Length != 0) RecoveryStore.Write(Path.ChangeExtension(save.FileName,".validacion-reservada.json"), reserved);
                    RecoveryStore.Write(save.FileName,campaign);
                    written = save.FileName;
                    dialog.DialogResult = true;
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or MalformedLineException or UnauthorizedAccessException or System.Text.Json.JsonException)
                { error.Text = ex.Message; }
            };
            if (dialog.ShowDialog() == true && written is not null) LoadPhysicalCampaign(written);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException or MalformedLineException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { Status.Text = ex.Message; }
    }
}

internal static class CampaignCsv
{
    internal static (PhysicalObservation[] Calibration, PhysicalObservation[] Reserved) Read(string path)
    {
        using var csv = new TextFieldParser(path);
        csv.SetDelimiters(",");
        string[] header = csv.ReadFields() ?? throw new InvalidDataException("El CSV está vacío.");
        var columns = header.Select((name,index) => (name,index)).ToDictionary(p => p.name,p => p.index,StringComparer.OrdinalIgnoreCase);
        var calibration = new List<PhysicalObservation>();
        var reserved = new List<PhysicalObservation>();
        while (!csv.EndOfData)
        {
            string[] fields = csv.ReadFields() ?? [];
            string Value(string field) => columns.TryGetValue(field,out int index) && index < fields.Length && fields[index].Length != 0
                ? fields[index] : throw new InvalidDataException($"Falta el valor de la columna {field}.");
            double Number(string field) => double.TryParse(Value(field),NumberStyles.Float,CultureInfo.InvariantCulture,out double value)
                ? value : throw new InvalidDataException($"Número inválido en {field}. Usá punto decimal.");
            if (!int.TryParse(Value("rpm"),NumberStyles.Integer,CultureInfo.InvariantCulture,out int rpm))
                throw new InvalidDataException("El régimen debe ser entero.");
            var row = new PhysicalObservation(Value("id"),rpm,Value("observable"),Value("unit"),Number("measured"),Number("standardUncertainty"),
                Channel: Value("channel"),Plane: Value("plane"),SpecimenId: Value("specimenId"),InstallationId: Value("installationId"),
                SessionId: Value("sessionId"),ConditionId: Value("conditionId"),ClockReference: Value("clockReference"),
                PmsReference: Value("pmsReference"),Cycle: Value("cycle"),Reduction: Value("reduction"));
            switch (Value("partition"))
            {
                case "calibration": calibration.Add(row); break;
                case "validation": reserved.Add(row); break;
                default: throw new InvalidDataException("partition debe indicar calibration o validation.");
            }
        }
        if (calibration.Count == 0 || calibration.Select(r => r.SessionId).Intersect(reserved.Select(r => r.SessionId)).Any() ||
            calibration.Concat(reserved).Select(r => r.Id).Distinct(StringComparer.Ordinal).Count() != calibration.Count + reserved.Count)
            throw new InvalidDataException("Se requiere un conjunto de ajuste. Los identificadores de medición deben ser únicos y las sesiones de validación independientes.");
        return (calibration.ToArray(), reserved.ToArray());
    }
}
