using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Dino2.Desktop;

internal static class ParameterControl
{
    private sealed record Choice(int Code, string Name)
    {
        public override string ToString() => Name;
    }

    internal static string Label(string label)
    {
        int marker = label.LastIndexOf(" · ", StringComparison.Ordinal);
        if (marker >= 0 && (label[(marker + 3)..].StartsWith('0') || label[(marker + 3)..].StartsWith('1') ||
            label[(marker + 3)..].StartsWith('−'))) return label[..marker];
        int codes = label.IndexOf(" (0 ", StringComparison.Ordinal);
        return codes >= 0 ? label[..codes] : label;
    }

    internal static (FrameworkElement Editor, Control Target) Build(string label, TextBox input)
    {
        string name = Label(label);
        if (label.Contains("presión · 0 legacy") || label == TwoStrokeReferenceFigures.CouplingField)
        {
            var choices = new List<Choice>();
            if (label.Contains("hereda")) choices.Add(new(-1, "Usar el acoplamiento del motor"));
            choices.Add(new(1, "Depósito a presión prescrita"));
            choices.Add(new(0, "Acoplamiento histórico de Riemann"));
            if (label.Contains("2 ausente")) choices.Add(new(2, "Entrada o salida sin acoplamiento"));
            return Select(choices, name, input);
        }
        if (label.StartsWith("Política de mapas Cd", StringComparison.Ordinal))
            return Select([new(0, "Exploratoria"), new(1, "Certificada")], name, input);
        if (label.Contains("(0 no, 1 sí)") || label.Contains("(0 libre, 1 embridada)"))
            return Check(name, input, 0, 1, false);
        if (label.Contains("−1 omite"))
            return Check("Incluir fricción de pared", input, -1, 0, true);
        if (label.Contains("0 usa ms")) return Check("Prescribir en grados", input, 0, 36, true);
        if (label.Contains("0 desactiva")) return Check("Aplicar contracción", input, 0, .65, true);
        if (label.Contains("0 adiabática")) return Check("Fijar temperatura de pared", input, 0, 450, true);
        if (label.Contains("0 fija")) return Check("Activar capacidad térmica", input, 0, 100, true);
        if (label.Contains("0 celda terminal")) return Check("Prescribir longitud", input, 0, 20, true);
        if (label.Contains("0 homogéneo")) return Check("Activar barrido jet–masa", input, 0, 1, true);
        return (input, input);
    }

    private static (FrameworkElement, Control) Select(List<Choice> choices, string name, TextBox input)
    {
        var combo = new ComboBox { ItemsSource = choices };
        AutomationProperties.SetName(combo, name);
        bool syncing = false;
        input.TextChanged += (_, _) =>
        {
            syncing = true;
            combo.SelectedItem = FieldValidation.TryParseInvariant(input.Text, out double value) ?
                choices.FirstOrDefault(item => item.Code == value) : null;
            syncing = false;
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (!syncing && combo.SelectedItem is Choice item)
                input.Text = item.Code.ToString(CultureInfo.InvariantCulture);
        };
        input.IsEnabledChanged += (_, _) => combo.IsEnabled = input.IsEnabled;
        return (combo, combo);
    }

    private static (FrameworkElement, Control) Check(string name, TextBox input, double missing, double fallback, bool showNumber)
    {
        var check = new CheckBox { Content = name, Margin = new Thickness(0, 3, 0, 4) };
        AutomationProperties.SetName(check, name);
        bool syncing = false;
        string last = fallback.ToString("R", CultureInfo.CurrentCulture);
        string sentinel = missing.ToString("R", CultureInfo.InvariantCulture);
        input.TextChanged += (_, _) =>
        {
            if (FieldValidation.TryParseInvariant(input.Text, out double value))
            {
                syncing = true;
                check.IsChecked = value != missing;
                if (check.IsChecked == true) last = input.Text;
                syncing = false;
            }
            input.Visibility = showNumber && check.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        };
        check.Checked += (_, _) => { if (!syncing) input.Text = last; };
        check.Unchecked += (_, _) => { if (!syncing) input.Text = sentinel; };
        input.Visibility = Visibility.Collapsed;
        input.IsEnabledChanged += (_, _) => check.IsEnabled = input.IsEnabled;
        var panel = new StackPanel();
        panel.Children.Add(check);
        if (showNumber) panel.Children.Add(input);
        return (panel, check);
    }
}
