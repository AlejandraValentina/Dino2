using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Storage;

namespace Dino2.Desktop.Tests;

/// <summary>Escalas de gráficos, validación de campos en vivo y selector de modelo dividido.</summary>
internal static class UiPolishSmoke
{
    internal static void Run()
    {
        static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception(label);
            Console.WriteLine("PASS ui " + label);
        }

        Check(ScientificPlot.NiceStep(19.228, 5) == 5 && ScientificPlot.NiceStep(4000, 5) == 1000 &&
              Math.Abs(ScientificPlot.NiceStep(0.0042, 4) - 0.001) < 1e-15 && ScientificPlot.NiceStep(720, 8) == 100,
            "los pasos de marca son 1, 2 o 5 por potencia de diez");
        Check(ScientificPlot.Ticks(-0.3, 1.05, 0.5).SequenceEqual([0, 0.5, 1]) &&
              ScientificPlot.Ticks(2000, 6000, 1000).SequenceEqual([2000, 3000, 4000, 5000, 6000]),
            "las marcas caen en múltiplos del paso dentro de la vista");
        Check(ScientificPlot.TickLabel(2.5, 0.5) == 2.5.ToString("F1", CultureInfo.CurrentCulture) &&
              ScientificPlot.TickLabel(3000, 1000) == "3000",
            "las etiquetas usan los decimales del paso y no agregan separadores de miles");

        var plot = new ScientificPlot { Caption = "Potencia [kW]" };
        plot.SetLines([new("A", [new(2000, 7.1), new(4000, 19.228)], Brushes.SteelBlue)]);
        double top = plot.View.Bottom, step = ScientificPlot.NiceStep(top, 5);
        Check(plot.View.Y == 0 && Math.Abs(top / step - Math.Round(top / step)) < 1e-9 && top >= 19.228,
            "el eje vertical empieza en cero y termina en un valor redondo");

        var window = new FourStrokeWindow(() => true) { Width = 1100, Height = 720 };
        try
        {
            window.Show();
            TextBox Field(string key) => (TextBox)window.FindName("Field_" + key);
            var bore = Field("Bore");
            bore.Text = "8o";
            Check(FieldValidation.GetIsInvalid(bore) && FieldValidation.GetMessage(bore) == FieldValidation.NotANumber,
                "un número mal escrito se marca al escribirlo");
            bore.Text = "80,5";
            Check(!FieldValidation.GetIsInvalid(bore), "la coma decimal se acepta y limpia la marca");
            Field("RpmStart").Text = "1000.5";
            Check(FieldValidation.GetMessage(Field("RpmStart")) == FieldValidation.NotAnInteger, "las RPM exigen enteros");
            Field("RpmStart").Text = "2000";
            var duct = Field("IntakeDuctLength");
            window.PhysicsModelIndex = 0;
            duct.Text = "x";
            Check(!duct.IsEnabled && !FieldValidation.GetIsInvalid(duct), "un campo deshabilitado no se marca");
            duct.Text = "450";
            Check(!FieldValidation.Invalid(window).Any(), "sin campos inválidos tras corregir");

            // UX-02: matriz de parseo y errores accionables por campo (etiqueta inline + ayuda accesible)
            // 8e1 = 80 mm, dentro del rango de diámetro (20–200 mm) para no mezclar el chequeo de formato con el de rango.
            bore.Text = "8e1";
            Check(!FieldValidation.GetIsInvalid(bore), "la notación exponencial se acepta");
            bore.Text = "1.500,5";
            Check(FieldValidation.GetIsInvalid(bore) && FieldValidation.GetMessage(bore) == FieldValidation.NotANumber,
                "los separadores de miles se rechazan");
            bore.Text = "NaN";
            Check(FieldValidation.GetIsInvalid(bore), "NaN se rechaza");
            bore.Text = "Infinity";
            Check(FieldValidation.GetIsInvalid(bore), "el infinito se rechaza");
            bore.Text = "80";
            var inline = FieldValidation.ErrorLabel(bore);
            Check(inline.Visibility == Visibility.Collapsed, "un campo válido oculta la etiqueta inline");
            Check(((StackPanel)bore.Parent).Children.Contains(inline), "la etiqueta inline vive en el contenedor del campo");
            bore.Text = "8o";
            Check(inline.Visibility == Visibility.Visible && inline.Text == FieldValidation.NotANumber,
                "un campo inválido muestra la etiqueta inline con el mensaje accionable");
            Check(AutomationProperties.GetHelpText(bore) == FieldValidation.NotANumber,
                "el texto de ayuda accesible repite el mensaje accionable");
            bore.Text = "80";
            Check(inline.Visibility == Visibility.Collapsed && AutomationProperties.GetHelpText(bore) == "",
                "corregir el campo limpia la etiqueta inline y la ayuda");
            var rpm = Field("RpmStart");
            rpm.Text = "3.5";
            Check(FieldValidation.GetMessage(rpm) == FieldValidation.NotAnInteger, "un decimal se rechaza en campo entero");
            rpm.Text = "99999999999";
            Check(FieldValidation.GetMessage(rpm) == FieldValidation.NotAnInteger, "un entero fuera de rango se rechaza");
            rpm.Text = "2000";
            Check(!FieldValidation.GetIsInvalid(rpm), "las RPM vuelven a ser válidas");

            // UX-02 corrección: con unidades conmutadas, la verificación nombra el campo con la
            // etiqueta mostrada ([in]), no con la etiqueta nativa SI ([mm]).
            var workshopField = typeof(FourStrokeWindow).GetField("workshop", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var populate = typeof(FourStrokeWindow).GetMethod("Populate", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var project = EngineeringProject.Import(new FourStrokeProject(FourStrokeConfiguration.Example, null));
            workshopField.SetValue(window, project with { Display = project.Display with { Length = "in" } });
            populate.Invoke(window, [project.Effective(project.Find(project.Active))]);
            Check(((TextBlock)((Label)window.FindName("Label_Bore")).Content).Text == "Diámetro [in]",
                "con unidades conmutadas la etiqueta del campo muestra [in]");
            bore.Text = "8o";
            var blocking = window.DescribeVerification().First(r => r.State == "Bloqueante");
            Check(blocking.Detail.Contains("Diámetro [in]") && !blocking.Detail.Contains("[mm]"),
                "la verificación nombra el campo inválido con la etiqueta mostrada, no con la nativa");
            bore.Text = "80";
            workshopField.SetValue(window, null);
            populate.Invoke(window, [FourStrokeConfiguration.Example]);
            Check(((TextBlock)((Label)window.FindName("Label_Bore")).Content).Text == "Diámetro [mm]",
                "sin unidades conmutadas la etiqueta vuelve a [mm]");

            var burn = (ComboBox)window.FindName("BurnLawChoice");
            for (int model = 0; model <= 8; model++)
            {
                window.PhysicsModelIndex = model;
                Check(window.PhysicsModelIndex == model && burn.IsEnabled == (model != 0),
                    $"el selector dividido representa el modelo {model}");
            }
        }
        finally { window.Close(); }

        // UX-02: errores accionables por campo también en el flujo Otto (MainWindow), con limpieza al corregir.
        // El borrador vive en el directorio de la prueba (bin, excluido del índice Git), nunca en TEMP externo.
        var otto = new MainWindow();
        string draft = Path.Combine(AppContext.BaseDirectory, "dino2-ux02-otto-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            otto.SaveTo(draft);
            TextBox boreOtto = (TextBox)otto.FindName("Input0");
            boreOtto.Text = "8o";
            var ottoInline = FieldValidation.ErrorLabel(boreOtto);
            Check(ottoInline.Visibility == Visibility.Visible && ottoInline.Text == FieldValidation.NotANumber,
                "el flujo Otto muestra la etiqueta inline con el mensaje accionable");
            Check(AutomationProperties.GetHelpText(boreOtto) == FieldValidation.NotANumber,
                "la ayuda accesible del flujo Otto repite el mensaje accionable");
            TextBox rpmOtto = (TextBox)otto.FindName("Input8");
            rpmOtto.Text = "1000.5";
            Check(FieldValidation.GetMessage(rpmOtto) == FieldValidation.NotAnInteger,
                "las RPM del flujo Otto exigen enteros");
            // UX-02 corrección: un valor fuera de rango se asocia al campo responsable, se marca y se limpia al corregir.
            static ArgumentException Expect(Action action)
            {
                try { action(); }
                catch (ArgumentException error) { return error; }
                throw new Exception("la operación debía fallar por RPM fuera de rango");
            }
            TextBox stepOtto = (TextBox)otto.FindName("Input10");
            var rpmInline = FieldValidation.ErrorLabel(rpmOtto);
            boreOtto.Text = "80"; // Corregir el diámetro primero: el rango de RPM se lee después.
            rpmOtto.Text = "35000";
            ArgumentException range = Expect(() => otto.SaveTo(draft));
            Check(range.Message.Contains("RPM inicial") && FieldValidation.GetIsInvalid(rpmOtto) &&
                  rpmInline.Visibility == Visibility.Visible && rpmInline.Text.Contains("RPM inicial"),
                "las RPM fuera de rango se marcan y nombran al campo responsable");
            rpmOtto.Text = "2000";
            stepOtto.Text = "0";
            ArgumentException stepError = Expect(() => otto.SaveTo(draft));
            Check(stepError.Message.Contains("Paso RPM") && FieldValidation.GetIsInvalid(stepOtto) &&
                  !FieldValidation.GetIsInvalid(rpmOtto),
                "el paso fuera de rango nombra 'Paso RPM' y limpia el campo corregido");
            stepOtto.Text = "1000";
            Check(!FieldValidation.GetIsInvalid(stepOtto) && rpmInline.Visibility == Visibility.Collapsed,
                "corregir el paso limpia la marca y la etiqueta inline");
            boreOtto.Text = "80";
            rpmOtto.Text = "2000";
            Check(ottoInline.Visibility == Visibility.Collapsed &&
                  AutomationProperties.GetHelpText(boreOtto) == "",
                "corregir los campos del flujo Otto limpia la etiqueta inline y la ayuda");
            otto.LoadFrom(draft); // Populate reinicia dirty para cerrar sin diálogo.
        }
        finally
        {
            if (File.Exists(draft)) File.Delete(draft);
            otto.Close();
        }
    }
}
