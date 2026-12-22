using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using MahApps.Metro.Controls;

namespace Dino2.Desktop;

internal static class DesktopLayout
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, object> DpiRefit = new();
    private sealed record Nominal(Size Value);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, Nominal> NominalMinimum = new();

    /// <summary>Mínimo nominal de la ventana, capturado la primera vez que se ajusta (antes de cualquier
    /// rebaja por área útil pequeña). Sirve para restaurar la restricción de tamaño mínimo al volver a
    /// un área útil mayor, sin perderla de forma permanente.</summary>
    internal static Size NominalMinimumFor(Window window)
    {
        if (!NominalMinimum.TryGetValue(window, out var nominal))
        {
            nominal = new Nominal(new Size(window.MinWidth, window.MinHeight));
            NominalMinimum.Add(window, nominal);
        }
        return nominal.Value;
    }

    /// <summary>Tamaño que debe tener la ventana: respeta el mínimo nominal solo si el área útil lo permite;
    /// nunca supera el área útil menos 20 px y nunca es negativo.</summary>
    internal static Size ComputeFit(Size requested, Size minimum, Rect workArea)
    {
        double width = Math.Min(Math.Max(requested.Width, minimum.Width), Math.Max(0, workArea.Width - 20));
        double height = Math.Min(Math.Max(requested.Height, minimum.Height), Math.Max(0, workArea.Height - 20));
        return new Size(width, height);
    }

    internal static void Fit(Window window)
    {
        ApplyFit(window, SystemParameters.WorkArea);
        if (window is MetroWindow metro) ApplyChrome(metro);
        AttachDpiRefit(window);
    }

    internal static void ApplyFit(Window window, Rect workArea)
    {
        var nominal = NominalMinimumFor(window);
        var size = ComputeFit(new Size(window.Width, window.Height), nominal, workArea);
        // Si el área útil es menor que el mínimo nominal, se rebaja el mínimo al tamaño resultante para
        // que la ventana quepa (el contenido desplazará en vez de desbordar fuera de la pantalla);
        // cuando el área útil lo permite, el mínimo nominal se restaura (no se pierde la restricción).
        window.MinWidth = Math.Min(nominal.Width, size.Width);
        window.MinHeight = Math.Min(nominal.Height, size.Height);
        window.Width = size.Width;
        window.Height = size.Height;
    }

    /// <summary>Al cambiar el DPI/monitor, reajusta solo si la ventana excede la nueva área útil o si su
    /// mínimo quedó rebajado y el nuevo área útil permite restaurar el nominal; no agranda una ventana
    /// ya redimensionada por el usuario que ya cabe.</summary>
    private static void AttachDpiRefit(Window window)
    {
        if (DpiRefit.TryGetValue(window, out _)) return;
        DpiRefit.Add(window, new object());
        window.DpiChanged += (_, _) =>
        {
            var work = SystemParameters.WorkArea;
            var nominal = NominalMinimumFor(window);
            bool exceeds = window.Width > Math.Max(0, work.Width - 20) || window.Height > Math.Max(0, work.Height - 20);
            bool degraded = window.MinWidth < nominal.Width || window.MinHeight < nominal.Height;
            if (exceeds || degraded) ApplyFit(window, work);
        };
    }

    private static void ApplyChrome(MetroWindow window)
    {
        Brush Resource(string key, Color fallback) => window.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
        window.TitleCharacterCasing = CharacterCasing.Normal;
        window.TitleBarHeight = 32;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.WindowTitleBrush = Resource("Dino2.Brushes.TitleBar", Color.FromRgb(0x1C, 0x2A, 0x35));
        window.NonActiveWindowTitleBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x48, 0x53));
        window.GlowBrush = Resource("Dino2.Brushes.Accent", Color.FromRgb(0x17, 0x6B, 0x8C));
        window.NonActiveGlowBrush = new SolidColorBrush(Color.FromRgb(0x88, 0x99, 0xA6));
    }

    /// <summary>Atajo de teclado que equivale a pulsar el botón, solo cuando el botón está habilitado.</summary>
    internal static void Shortcut(Window window, Key key, ModifierKeys modifiers, Button target)
    {
        var command = new RoutedCommand();
        window.CommandBindings.Add(new CommandBinding(command,
            (_, _) => target.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, target)),
            (_, e) => e.CanExecute = target.IsEnabled));
        window.InputBindings.Add(new KeyBinding(command, key, modifiers));
    }

    internal static bool ConfirmDiscard(Window owner, string document) =>
        MessageBox.Show(!owner.IsVisible && owner.Owner is not null ? owner.Owner : owner, $"Hay resultados sin guardar en {document}. ¿Descartarlos?",
            "Dino2", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    internal static bool ConfirmChanges(Window owner, string document, Func<bool> save)
    {
        var choices = new Window
        {
            Owner = owner.IsVisible ? owner : null, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Title = "Cambios sin guardar", ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight,
            ShowInTaskbar = false
        };
        var panel = new StackPanel { Margin = new Thickness(18), MaxWidth = 410 };
        panel.Children.Add(new TextBlock { Text = document + "\n¿Querés guardar los cambios antes de continuar?",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var saveButton = new Button { Content = "Guardar", Margin = new Thickness(4) };
        var discard = new Button { Content = "No guardar", Margin = new Thickness(4) };
        var cancel = new Button { Content = "Cancelar", Margin = new Thickness(4), IsCancel = true, IsDefault = true };
        saveButton.Click += (_, _) => { if (save()) choices.DialogResult = true; };
        discard.Click += (_, _) => choices.DialogResult = true;
        buttons.Children.Add(saveButton);
        buttons.Children.Add(discard);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        choices.Content = panel;
        choices.Loaded += (_, _) => cancel.Focus();
        return choices.ShowDialog() == true;
    }

    internal static void FormatGrid(DataGrid grid)
    {
        grid.FrozenColumnCount = 1;
        grid.AutoGeneratingColumn += (_, e) =>
        {
            string[] words = e.PropertyName.Split('_');
            string unit = words[^1] switch { "W" => "W", "kW" => "kW", "Nm" => "N·m", "K" => "K", "mg" => "mg", "bar" => "bar", "J" => "J", "pct" => "%", _ => "" };
            e.Column.Header = e.PropertyName == "BSFC_g_kWh" ? "Consumo específico [g/kWh]" : unit.Length == 0
                ? string.Join(" ", words) : $"{string.Join(" ", words[..^1])} [{unit}]";
            if ((Nullable.GetUnderlyingType(e.PropertyType) ?? e.PropertyType) == typeof(double) &&
                e.Column is DataGridTextColumn column)
                column.Binding = new Binding(e.PropertyName) { StringFormat = "G6", TargetNullValue = "—" };
        };
        DisplayPreferences.AttachPowerGrid(grid);
    }
}
