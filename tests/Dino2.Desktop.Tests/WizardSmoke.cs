using System.IO;
using System.Windows;
using System.Windows.Controls;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using Dino2.Core.Wizard;
using Dino2.Desktop;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

/// <summary>
/// Prueba focal de WIZ-03 (UI del asistente en Desktop): acceso desde MainWindow, navegación
/// atrás/adelante, errores por campo (incluidos casos negativos de formato y rango), creación de
/// proyecto editable al completar (4T y 2T con los contratos reales de apertura) y borrador
/// guardado/reanudado. No ejecuta la suite completa ni abre diálogos del sistema.
/// </summary>
internal static class WizardSmoke
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static Button Named(Window window, string name) =>
        (Button)window.FindName(name) ?? throw new Exception($"Falta el control «{name}» en la ventana del asistente.");

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    public static void Run(string output)
    {
        // 1. Acceso: MainWindow ofrece el asistente y lo abre como ventana propia.
        var main = new MainWindow();
        main.Show(); // Owner exige owner ya mostrado; en la app real MainWindow está visible.
        var wizardButton = (Button)main.FindName("WizardButton") ?? throw new Exception("MainWindow no expone «WizardButton».");
        Click(wizardButton);
        var opened = System.Linq.Enumerable.LastOrDefault(Application.Current.Windows.OfType<WizardWindow>());
        Assert(opened is not null, "MainWindow no abrió el asistente al pulsar «Asistente…».");
        opened!.Close();
        main.Close();
        Console.WriteLine("PASS MainWindow abre el asistente de creación desde la barra de comandos");

        // 2. Navegación atrás/adelante y errores por campo (4T).
        var wizard = new WizardWindow(WizardEngineKind.FourT);
        Assert(wizard.Session.CurrentStep == WizardStep.Template, "El asistente no arranca en Plantilla.");
        Assert(!Named(wizard, "WizardBack").IsEnabled, "«Atrás» habilitado en el primer paso.");
        Click(Named(wizard, "WizardForward"));
        Assert(wizard.Session.CurrentStep == WizardStep.Geometry, "«Adelante» no llegó a Geometría.");

        var bore = wizard.Box(WizardFields.Bore) ?? throw new Exception("Geometría no muestra el campo bore.");
        // Rango 0.02–0.2 (Configuration.cs:110). El validador 4T de geometría de Core reporta el error a nivel
        // de paso (clave «geometry», WizardStepValidator.cs:37), así que la UI lo muestra en el banner y el
        // modelo marca Geometría inválida; el resaltado por campo se demuestra con los errores de formato/entero.
        bore.Text = "0.25";
        Assert(!wizard.Session.ValidationFor(WizardStep.Geometry).IsValid, "Bore 0.25 no marcó Geometría inválida en el modelo.");
        bore.Text = "abc"; // Formato ilegible: error de formato por campo.
        Assert(FieldValidation.GetIsInvalid(bore) && FieldValidation.GetMessage(bore) == FieldValidation.NotANumber,
            "Texto «abc» no mostró el error de formato por campo.");
        bore.Text = "0.09";
        Assert(!FieldValidation.GetIsInvalid(bore), "Bore válido quedó marcado como inválido.");

        Click(Named(wizard, "WizardBack")); // Vuelve a Plantilla.
        Assert(wizard.Session.CurrentStep == WizardStep.Template, "«Atrás» no volvió a Plantilla.");
        Click(Named(wizard, "WizardForward"));
        Assert(wizard.Box(WizardFields.Bore)?.Text == "0.09", "Atrás/Adelante perdió el valor editado del bore.");

        // 3. Régimen: campo entero rechaza decimales (caso negativo) y admite el valor válido.
        for (int i = 0; i < 5; i++) Click(Named(wizard, "WizardForward")); // Geometría→…→Régimen.
        Assert(wizard.Session.CurrentStep == WizardStep.Operating, "La navegación no llegó a Régimen.");
        var rpm = wizard.Box(WizardFields.RpmStart) ?? throw new Exception("Régimen no muestra el campo RPM inicial.");
        rpm.Text = "1500.5";
        Assert(FieldValidation.GetIsInvalid(rpm) && FieldValidation.GetMessage(rpm) == FieldValidation.NotAnInteger,
            "RPM 1500.5 no mostró el error de entero por campo.");
        rpm.Text = "1000";
        Assert(!FieldValidation.GetIsInvalid(rpm), "RPM entero válido quedó marcado como inválido.");

        // 4. Revisión y creación editable 4T con el contrato real de apertura.
        Click(Named(wizard, "WizardForward"));
        Assert(wizard.Session.CurrentStep == WizardStep.Review, "«Adelante» desde Régimen no llegó a Revisión.");
        Assert(!Named(wizard, "WizardForward").IsEnabled, "«Adelante» habilitado en Revisión.");
        Assert(Named(wizard, "WizardCreate").IsEnabled, "«Crear proyecto» deshabilitado con todos los pasos válidos.");
        string projectPath = Path.Combine(output, "wizard-4t.json");
        wizard.ProjectPathProvider = () => projectPath;
        Click(Named(wizard, "WizardCreate"));
        Assert(File.Exists(projectPath), "No se creó el archivo del proyecto 4T.");
        Window? editor4t = wizard.OpenedEditor;
        Assert(editor4t is FourStrokeWindow, "Al crear no se abrió el editor 4T.");
        var project = FourStrokeFiles.Load(projectPath);
        Assert(Math.Abs(project.Current.Geometry.BoreM - 0.09) < 1e-12,
            $"El proyecto 4T no refleja el bore editado ({project.Current.Geometry.BoreM:R}).");
        Assert(!wizard.IsVisible, "El asistente no se cerró al crear el proyecto.");
        editor4t?.Close();
        Console.WriteLine("PASS Asistente 4T navega, marca errores por campo y crea un proyecto editable con editor 4T");

        // 5. Caso negativo: paso inválido bloquea la creación (puerta dura) y no escribe archivo.
        var blocked = new WizardWindow(WizardEngineKind.FourT);
        Click(Named(blocked, "WizardForward")); // Plantilla→Geometría.
        blocked.Box(WizardFields.Bore)!.Text = "0.25";
        for (int i = 0; i < 6; i++) Click(Named(blocked, "WizardForward")); // Geometría→…→Revisión.
        Assert(blocked.Session.CurrentStep == WizardStep.Review, "La puerta blanda no permitió llegar a Revisión con error.");
        Assert(!blocked.Session.CanCreate, "CanCreate true con Geometría inválida.");
        Assert(!Named(blocked, "WizardCreate").IsEnabled, "«Crear proyecto» habilitado con pasos inválidos.");
        string blockedPath = Path.Combine(output, "wizard-4t-bloqueado.json");
        blocked.ProjectPathProvider = () => blockedPath;
        Click(Named(blocked, "WizardCreate"));
        Assert(!File.Exists(blockedPath), "Se creó un proyecto con pasos inválidos.");
        Console.WriteLine("PASS Asistente bloquea la creación con pasos inválidos y no escribe proyecto");

        // 6. Creación editable 2T con el contrato real de apertura.
        var two = new WizardWindow(WizardEngineKind.TwoT);
        for (int i = 0; i < 7; i++) Click(Named(two, "WizardForward")); // Plantilla→…→Revisión.
        Assert(two.Session.CurrentStep == WizardStep.Review && two.Session.CanCreate, "La navegación 2T no llegó a Revisión válida.");
        string twoPath = Path.Combine(output, "wizard-2t.json");
        two.ProjectPathProvider = () => twoPath;
        Click(Named(two, "WizardCreate"));
        Assert(File.Exists(twoPath), "No se creó el archivo del proyecto 2T.");
        Window? editor2t = two.OpenedEditor;
        Assert(editor2t is TwoStrokeWindow, "Al crear no se abrió el editor 2T.");
        var twoProject = TwoStrokeFiles.Load(twoPath);
        Assert(Math.Abs(twoProject.Current.Geometry.BoreM - TwoStrokeConfiguration.Example.Geometry.BoreM) < 1e-12,
            "El proyecto 2T no refleja la geometría del asistente.");
        editor2t?.Close();
        Console.WriteLine("PASS Asistente 2T crea un proyecto editable con editor 2T");

        // 7. Borrador guardado y reanudado conserva paso y valores.
        var draft = new WizardWindow(WizardEngineKind.FourT);
        Click(Named(draft, "WizardForward")); // Plantilla→Geometría.
        draft.Box(WizardFields.Bore)!.Text = "0.09";
        string draftPath = Path.Combine(output, "wizard-draft.json");
        draft.SaveDraft(draftPath);
        var resumed = new WizardWindow(WizardEngineKind.FourT);
        resumed.LoadDraft(draftPath);
        Assert(resumed.Session.CurrentStep == WizardStep.Geometry, "El borrador no reanudó el paso Geometría.");
        Assert(resumed.Box(WizardFields.Bore)?.Text == "0.09", "El borrador no reanudó el bore editado.");
        resumed.Close();
        Console.WriteLine("PASS Asistente guarda y reanuda el borrador con paso y valores");
    }
}