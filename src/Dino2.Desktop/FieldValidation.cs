using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dino2.Desktop;

/// <summary>
/// Validación de formato numérico mientras se escribe. El campo inválido se resalta (estilo en Styles.xaml) y
/// explica el problema en su ayuda emergente. Solo comprueba que el texto pueda leerse como número; los rangos
/// físicos se siguen validando al simular, con el mensaje del modelo.
/// </summary>
public static class FieldValidation
{
    public static readonly DependencyProperty IsInvalidProperty = DependencyProperty.RegisterAttached(
        "IsInvalid", typeof(bool), typeof(FieldValidation), new PropertyMetadata(false));

    public static readonly DependencyProperty MessageProperty = DependencyProperty.RegisterAttached(
        "Message", typeof(string), typeof(FieldValidation), new PropertyMetadata(null));

    public static bool GetIsInvalid(DependencyObject element) => (bool)element.GetValue(IsInvalidProperty);
    public static void SetIsInvalid(DependencyObject element, bool value) => element.SetValue(IsInvalidProperty, value);
    public static string? GetMessage(DependencyObject element) => (string?)element.GetValue(MessageProperty);
    public static void SetMessage(DependencyObject element, string? value) => element.SetValue(MessageProperty, value);

    internal const string NotANumber = "No es un número. Usá coma o punto decimal, sin separadores de miles.";
    internal const string NotAnInteger = "Se requiere un número entero.";

    /// <summary>Criterio de las ventanas 4T y Otto: punto o coma decimal, cultura invariante.</summary>
    internal static string? Invariant(string text, bool integer = false)
    {
        if (!TryParseInvariant(text, out double value)) return NotANumber;
        return integer && (value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue) ? NotAnInteger : null;
    }

    internal static bool TryParseInvariant(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        double.IsFinite(value);

    /// <summary>Criterio de los editores 2T: cultura actual, invariante o coma convertida.</summary>
    internal static string? Flexible(string text)
    {
        try { TwoStrokeWindow.Parse(text, ""); return null; }
        catch (ArgumentException) { return NotANumber; }
    }

    /// <summary>Criterio del editor multicilíndrico 4T: cultura actual o invariante.</summary>
    internal static string? CurrentOrInvariant(string text, bool integer = false)
    {
        if (!TryParseCurrentOrInvariant(text, out double value)) return NotANumber;
        return integer && (value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue) ? NotAnInteger : null;
    }

    /// <summary>
    /// Parseo compartido (cultura actual o invariante, finito) usado por <see cref="CurrentOrInvariant"/> y por
    /// los lectores de valores de Multicylinder, GeneralizedMulticylinder y Supercharging, que conservan su mensaje.
    /// </summary>
    internal static bool TryParseCurrentOrInvariant(string text, out double value) =>
        (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) ||
         double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) &&
        double.IsFinite(value);

    private static readonly ConditionalWeakTable<TextBox, TextBlock> InlineErrors = new();

    /// <summary>
    /// Aplica el resultado de validación al campo: resaltado, mensaje, texto de ayuda accesible
    /// (lectores de pantalla) y etiqueta inline registrada con <see cref="ErrorLabel"/>.
    /// </summary>
    internal static void Apply(TextBox box, string? message)
    {
        SetIsInvalid(box, message is not null);
        SetMessage(box, message);
        AutomationProperties.SetHelpText(box, message ?? string.Empty);
        if (InlineErrors.TryGetValue(box, out var label))
        {
            label.Text = message ?? string.Empty;
            label.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>
    /// Etiqueta inline (texto de error visible sin ayuda emergente) asociada al campo. Se crea una vez;
    /// el contenedor la agrega junto al campo para que se muestre por campo.
    /// </summary>
    internal static TextBlock ErrorLabel(TextBox box)
    {
        if (!InlineErrors.TryGetValue(box, out var label))
        {
            var brush = Application.Current?.TryFindResource("Dino2.Brushes.Error") as Brush ?? Brushes.Firebrick;
            label = new TextBlock
            {
                Foreground = brush,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 2, 0, 0),
                Visibility = Visibility.Collapsed
            };
            InlineErrors.Add(box, label);
        }
        return label;
    }

    /// <summary>
    /// Revalida el campo al cambiar su texto o su habilitación. Un campo deshabilitado no participa del cálculo
    /// y nunca se marca.
    /// </summary>
    internal static void Attach(TextBox box, Func<string, string?> problem)
    {
        void Check() => Apply(box, box.IsEnabled ? problem(box.Text) : null);
        box.TextChanged += (_, _) => Check();
        box.IsEnabledChanged += (_, _) => Check();
        Check();
    }

    /// <summary>Campos marcados como inválidos dentro de <paramref name="root"/>.</summary>
    internal static IEnumerable<TextBox> Invalid(DependencyObject root) =>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()
            .SelectMany(child => (child is TextBox box && GetIsInvalid(box) ? [box] : Enumerable.Empty<TextBox>()).Concat(Invalid(child)));
}
