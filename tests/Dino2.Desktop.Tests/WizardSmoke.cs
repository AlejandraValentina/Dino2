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
        // Rango 0.02–0.2 (Configuration.cs:110). El validador 4T de geometría asocia el error al campo bore
        // (WizardStepValidator.cs, dictamen WIZ-03), así que la UI lo muestra por campo; las reglas agregadas
        // siguen en el banner.
        bore.Text = "0.25";
        Assert(!wizard.Session.ValidationFor(WizardStep.Geometry).IsValid, "Bore 0.25 no marcó Geometría inválida en el modelo.");
        Assert(FieldValidation.GetIsInvalid(bore), "Bore 0.25 no se marcó en su campo.");
        bore.Text = "abc"; // Formato ilegible: error de formato por campo.
        Assert(FieldValidation.GetIsInvalid(bore) && FieldValidation.GetMessage(bore) == FieldValidation.NotANumber,
            "Texto «abc» no mostró el error de formato por campo.");
        bore.Text = "0.09";
        Assert(!FieldValidation.GetIsInvalid(bore), "Bore válido quedó marcado como inválido.");

        Click(Named(wizard, "WizardBack")); // Vuelve a Plantilla.
        Assert(wizard.Session.CurrentStep == WizardStep.Template, "«Atrás» no volvió a Plantilla.");
        Click(Named(wizard, "WizardForward"));
        Assert(wizard.Box(WizardFields.Bore)?.Text == "0.09", "Atrás/Adelante perdió el valor editado del bore.");

        var advancedField = WizardAdvanced.Fields(WizardEngineKind.FourT).First(f => f.Step == WizardStep.Valvetrain);
        Assert(!wizard.IsAdvancedMode, "El asistente debe arrancar en modo guiado.");
        wizard.SetAdvancedModeForVerification(true);
        Click(Named(wizard, "WizardForward"));
        Assert(wizard.IsAdvancedMode && wizard.Session.CurrentStep == WizardStep.Valvetrain && wizard.Box(advancedField.Key) is not null,
            "El modo avanzado debe exponer parámetros tipados del paso actual.");
        wizard.SetAdvancedModeForVerification(false);
        Assert(!wizard.IsAdvancedMode && wizard.Box(advancedField.Key) is null,
            "Volver al modo guiado debe conservar la edición sin dejar controles avanzados duplicados.");
        Click(Named(wizard, "WizardBack"));

        // 3. Régimen: campo entero rechaza decimales (caso negativo) y admite el valor válido.
        for (int i = 0; i < 5; i++) Click(Named(wizard, "WizardForward")); // Geometría→…→Régimen.
        Assert(wizard.Session.CurrentStep == WizardStep.Operating, "La navegación no llegó a Régimen.");
        var rpm = wizard.Box(WizardFields.RpmStart) ?? throw new Exception("Régimen no muestra el campo RPM inicial.");
        rpm.Text = "1500.5";
        Assert(FieldValidation.GetIsInvalid(rpm) && FieldValidation.GetMessage(rpm) == FieldValidation.NotAnInteger,
            "RPM 1500.5 no mostró el error de entero por campo.");
        rpm.Text = "1000";
        Assert(!FieldValidation.GetIsInvalid(rpm), "RPM entero válido quedó marcado como inválido.");
        wizard.SetAdvancedModeForVerification(true);
        var thermal = wizard.Box("thermal") ?? throw new Exception("Falta editor avanzado 4T.");
        thermal.Text = "{\"wallTemperatureK\":100,\"hohenbergMultiplier\":1}";
        Assert(FieldValidation.GetIsInvalid(thermal), "Temperatura avanzada inválida no marcada.");
        thermal.Text = "{\"wallTemperatureK\":475,\"hohenbergMultiplier\":1}";
        Assert(!FieldValidation.GetIsInvalid(thermal), "Temperatura avanzada corregida sigue inválida.");
        wizard.SetAdvancedModeForVerification(false);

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
        Assert(project.Current.Thermal.WallTemperatureK == 475, "El proyecto 4T perdió el parámetro avanzado.");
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
        two.SetAdvancedModeForVerification(true);
        for (int i = 0; i < 4; i++) Click(Named(two, "WizardForward")); // Plantilla→Escape.
        two.Box("freshExtractionRatio")!.Text = "0.9";
        string advancedDraft = Path.Combine(output, "wizard-advanced-2t-draft.json");
        Assert(two.TrySaveDraft(advancedDraft), "No se guardó el ajuste avanzado.");
        two.LoadDraft(advancedDraft);
        Assert(two.Box("freshExtractionRatio")?.Text == "0.9", "Borrador perdió el ajuste avanzado.");
        for (int i = 0; i < 3; i++) Click(Named(two, "WizardForward")); // Escape→Revisión.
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
        Assert(twoProject.Current.FreshExtractionRatio == .9, "El proyecto 2T perdió el parámetro avanzado.");
        editor2t?.Close();
        Console.WriteLine("PASS Asistente 2T crea un proyecto editable con editor 2T y conserva ajuste avanzado reanudado");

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

        // 8. Regresión WIZ-03 (dictamen §2): texto ilegible no se descarta al navegar.
        var guard = new WizardWindow(WizardEngineKind.FourT);
        Click(Named(guard, "WizardForward")); // Plantilla→Geometría.
        var guardBore = guard.Box(WizardFields.Bore) ?? throw new Exception("Geometría no muestra el campo bore.");
        guardBore.Text = "abc";
        Click(Named(guard, "WizardBack"));
        Assert(guard.Session.CurrentStep == WizardStep.Geometry, "La guarda de formato no bloqueó «Atrás» con texto ilegible.");
        Assert(guardBore.Text == "abc", "«Atrás» descartó el texto ilegible en lugar de conservarlo.");
        Assert(guard.StatusText.Contains("Corregí el campo"), "La guarda de formato no explicó el bloqueo.");
        Click(Named(guard, "WizardForward"));
        Assert(guard.Session.CurrentStep == WizardStep.Geometry, "La guarda de formato no bloqueó «Adelante» con texto ilegible.");
        guardBore.Text = "0.09";
        Click(Named(guard, "WizardForward"));
        Assert(guard.Session.CurrentStep == WizardStep.Valvetrain, "Corregir el texto no reactivó la navegación.");
        guard.Close();
        Console.WriteLine("PASS Regresión WIZ-03: el texto ilegible bloquea la navegación y se conserva");

        // 9. Regresión WIZ-03 (dictamen §3): errores de rango atribuibles a un campo se muestran en el campo.
        var fieldErr = new WizardWindow(WizardEngineKind.FourT);
        Click(Named(fieldErr, "WizardForward")); // Plantilla→Geometría.
        var cr = fieldErr.Box(WizardFields.Compression) ?? throw new Exception("Geometría no muestra el campo CR.");
        cr.Text = "20"; // CR fuera de 4–16.
        Assert(FieldValidation.GetIsInvalid(cr), "CR 20 no se marcó en su campo.");
        Assert(System.Linq.Enumerable.Any(fieldErr.Session.ValidationFor(WizardStep.Geometry).Errors,
            error => error.Key == WizardFields.Compression), "El validador 4T no asoció el error de CR al campo.");
        cr.Text = "10";
        Assert(!FieldValidation.GetIsInvalid(cr), "CR válido quedó marcado como inválido.");
        for (int i = 0; i < 5; i++) Click(Named(fieldErr, "WizardForward")); // Geometría→…→Régimen.
        var rpmEnd = fieldErr.Box(WizardFields.RpmEnd) ?? throw new Exception("Régimen no muestra el campo RPM final.");
        rpmEnd.Text = "12000"; // Fuera de 500–10000.
        Assert(FieldValidation.GetIsInvalid(rpmEnd), "RPM 12000 no se marcó en su campo.");
        Assert(System.Linq.Enumerable.Any(fieldErr.Session.ValidationFor(WizardStep.Operating).Errors,
            error => error.Key == WizardFields.RpmEnd), "El validador no asoció el error de RPM al campo speeds.end.");
        rpmEnd.Text = "800"; // Fin < inicio: regla relacional agregada.
        Assert(System.Linq.Enumerable.Any(fieldErr.Session.ValidationFor(WizardStep.Operating).Errors,
            error => error.Key == "speeds"), "La regla fin≥inicio no quedó agregada en «speeds».");
        rpmEnd.Text = "6000";
        Assert(!FieldValidation.GetIsInvalid(rpmEnd), "RPM válido quedó marcado como inválido.");
        fieldErr.Close();
        Console.WriteLine("PASS Regresión WIZ-03: CR y RPM fuera de rango se marcan por campo; fin/inicio queda agregado");

        // 10. Regresión WIZ-03: formato inválido impide guardar un borrador distinto del estado visible.
        var draftGuard = new WizardWindow(WizardEngineKind.FourT);
        Click(Named(draftGuard, "WizardForward")); // Plantilla→Geometría.
        var draftGuardBore = draftGuard.Box(WizardFields.Bore) ?? throw new Exception("Geometría no muestra el campo bore.");
        string guardDraftPath = Path.Combine(output, "wizard-draft-formato.json");
        draftGuardBore.Text = "abc";
        Assert(!draftGuard.TrySaveDraft(guardDraftPath), "Se guardó el borrador con texto ilegible.");
        Assert(!File.Exists(guardDraftPath), "Se escribió un borrador con formato ilegible.");
        draftGuardBore.Text = "0.09";
        Assert(draftGuard.TrySaveDraft(guardDraftPath), "Corregir el texto no permitió guardar el borrador.");
        var resumedGuard = new WizardWindow(WizardEngineKind.FourT);
        resumedGuard.LoadDraft(guardDraftPath);
        Assert(resumedGuard.Session.FieldsFor(WizardStep.Geometry)[WizardFields.Bore].Value == 0.09,
            "El borrador no conservó el bore corregido.");
        resumedGuard.Close();
        Console.WriteLine("PASS Regresión WIZ-03: el formato inválido impide guardar un estado distinto del visible");

        // 11. WIZ-04: validación progresiva del flujo 2T en la UI (parámetros específicos por campo).
        // Defaults 2T (TwoStrokeConfiguration.cs:539-546): transfer techo .043, escape techo .031,
        // láminas rigidez 850 N/m, cárter .00018 m³.
        var twoFlow = new WizardWindow(WizardEngineKind.TwoT);
        Click(Named(twoFlow, "WizardForward")); // Plantilla→Geometría.
        Click(Named(twoFlow, "WizardForward")); // Geometría→Lumbreras (transfer/escape/láminas).
        Assert(twoFlow.Session.CurrentStep == WizardStep.Valvetrain, "La navegación 2T no llegó a Lumbreras.");
        // Regla entre lumbreras (TwoStrokeConfiguration.cs:668-669): escape debe abrir antes que transfer.
        var exhaustRoof = twoFlow.Box(WizardFields.ExhaustPortRoof) ?? throw new Exception("Lumbreras 2T no muestra exhaust.roofM.");
        var exhaustHeight = twoFlow.Box(WizardFields.ExhaustPortHeight) ?? throw new Exception("Lumbreras 2T no muestra exhaust.heightM.");
        exhaustRoof.Text = "0.044"; // ≥ techo de transfer .043.
        exhaustHeight.Text = "0.004"; // Mantiene la altura dentro de rango para aislar la regla.
        Assert(FieldValidation.GetIsInvalid(exhaustRoof), "Techo de escape .044 no se marcó en su campo (flujo 2T).");
        Assert(System.Linq.Enumerable.Any(twoFlow.Session.ValidationFor(WizardStep.Valvetrain).Errors,
            error => error.Key == WizardFields.ExhaustPortRoof), "El validador 2T no asoció el error al campo exhaust.roofM.");
        exhaustRoof.Text = "0.031"; // Valor default válido.
        Assert(!FieldValidation.GetIsInvalid(exhaustRoof), "Techo de escape válido quedó marcado como inválido.");
        // Láminas: rigidez fuera de 50–10000 N/m (TwoStrokeConfiguration.cs:675).
        var reedStiffness = twoFlow.Box(WizardFields.ReedStiffness) ?? throw new Exception("Lumbreras 2T no muestra reed.stiffnessNPerM.");
        reedStiffness.Text = "20";
        Assert(FieldValidation.GetIsInvalid(reedStiffness), "Rigidez de lámina 20 no se marcó en su campo (flujo 2T).");
        reedStiffness.Text = "850";
        Assert(!FieldValidation.GetIsInvalid(reedStiffness), "Rigidez de lámina válida quedó marcada como inválido.");
        // Admisión 2T: cárter fuera de .7–5× cilindrada (TwoStrokeConfiguration.cs:649).
        Click(Named(twoFlow, "WizardForward")); // Lumbreras→Admisión.
        var crankcase = twoFlow.Box(WizardFields.CrankcaseMinimum) ?? throw new Exception("Admisión 2T no muestra crankcase.minimumM3.");
        crankcase.Text = "0.00001";
        Assert(FieldValidation.GetIsInvalid(crankcase), "Cárter .00001 no se marcó en su campo (flujo 2T).");
        Assert(System.Linq.Enumerable.Any(twoFlow.Session.ValidationFor(WizardStep.Intake).Errors,
            error => error.Key == WizardFields.CrankcaseMinimum), "El validador 2T no asoció el error al campo crankcase.minimumM3.");
        crankcase.Text = "0.00018"; // Valor default válido.
        Assert(!FieldValidation.GetIsInvalid(crankcase), "Cárter válido quedó marcado como inválido.");
        twoFlow.Close();
        Console.WriteLine("PASS WIZ-04: el flujo 2T marca por campo techo de escape, láminas y cárter, y se recuperan");

        // 12. WIZ-04 (dictamen, hallazgo 2): el paso de combustión 2T muestra el dominio fijo y las
        // alternativas bloqueadas con su causa (no se ocultan).
        var combustion = new WizardWindow(WizardEngineKind.TwoT);
        for (int i = 0; i < 5; i++) Click(Named(combustion, "WizardForward")); // Plantilla→…→Combustión.
        Assert(combustion.Session.CurrentStep == WizardStep.Combustion, "La navegación 2T no llegó a Combustión.");
        Assert(System.Linq.Enumerable.Any(combustion.CombustionOptionLines, line => line.Contains("iso-octano") && line.Contains("[fijo]")),
            "El paso de combustión 2T no muestra el dominio iso-octano como fijo.");
        Assert(System.Linq.Enumerable.Any(combustion.CombustionOptionLines, line => line.Contains("Wiebe") && line.Contains("[disponible]")),
            "El paso de combustión 2T no muestra Wiebe como disponible.");
        Assert(System.Linq.Enumerable.Count(combustion.CombustionOptionLines, line => line.Contains("[bloqueado]") && line.Contains("—")) >= 4,
            "El paso de combustión 2T no muestra las alternativas bloqueadas con causa.");
        combustion.Close();
        Console.WriteLine("PASS WIZ-04: el paso de combustión 2T muestra dominio fijo y alternativas bloqueadas con causa");

        // 13. WIZ-04 (dictamen, hallazgos 5-6): la Revisión declara las secciones que el proyecto
        // hereda del template Example con su causa (la herencia silenciosa pasa a declarada).
        var inherited = new WizardWindow(WizardEngineKind.FourT);
        for (int i = 0; i < 7; i++) Click(Named(inherited, "WizardForward")); // Plantilla→…→Revisión.
        Assert(inherited.Session.CurrentStep == WizardStep.Review, "La navegación 4T no llegó a Revisión.");
        Assert(System.Linq.Enumerable.Any(inherited.ReviewInheritedLines,
            line => line.Contains("Térmica") && line.Contains("(heredado)") && line.Contains("Configuration.cs")),
            "La Revisión 4T no declara la térmica heredada con causa citada.");
        Assert(System.Linq.Enumerable.Count(inherited.ReviewInheritedLines, line => line.Contains("(heredado)")) == 6,
            "La Revisión 4T no declara las 6 secciones heredadas del manifiesto.");
        // Caso negativo: al salir de Revisión las líneas declaradas se limpian (no quedan en otros pasos).
        Click(Named(inherited, "WizardBack"));
        Assert(inherited.Session.CurrentStep == WizardStep.Operating, "«Atrás» no volvió a Régimen desde Revisión.");
        Assert(inherited.ReviewInheritedLines.Count == 0, "Las líneas heredadas persistieron tras salir de Revisión.");
        inherited.Close();

        var inheritedTwo = new WizardWindow(WizardEngineKind.TwoT);
        for (int i = 0; i < 7; i++) Click(Named(inheritedTwo, "WizardForward")); // Plantilla→…→Revisión.
        Assert(inheritedTwo.Session.CurrentStep == WizardStep.Review, "La navegación 2T no llegó a Revisión.");
        Assert(System.Linq.Enumerable.Any(inheritedTwo.ReviewInheritedLines,
            line => line.Contains("Conducto de admisión") && line.Contains("(heredado)") && line.Contains("TwoStrokeConfiguration.cs")),
            "La Revisión 2T no declara el conducto de admisión heredado con causa citada.");
        Assert(System.Linq.Enumerable.Count(inheritedTwo.ReviewInheritedLines, line => line.Contains("(heredado)")) == 9,
            "La Revisión 2T no declara las 9 secciones heredadas del manifiesto.");
        inheritedTwo.Close();
        Console.WriteLine("PASS WIZ-04: la Revisión declara las secciones heredadas del Example con causa (4T y 2T)");
    }
}
