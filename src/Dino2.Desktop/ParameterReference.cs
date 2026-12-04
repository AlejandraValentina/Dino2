using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Dino2.Desktop;

public static class ParameterReference
{
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.RegisterAttached(
        "IsActive", typeof(bool), typeof(ParameterReference),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsActive(DependencyObject element) => (bool)element.GetValue(IsActiveProperty);
    public static void SetIsActive(DependencyObject element, bool value) => element.SetValue(IsActiveProperty, value);

    internal static void Connect(Button target, Control field, params FrameworkElement[] artwork)
        => Connect(target, field, () => Focus(field), artwork);

    internal static void Connect(Button target, Control field, Action focus, params FrameworkElement[] artwork)
    {
        foreach (var element in artwork)
            BindingOperations.SetBinding(element, IsActiveProperty,
                new Binding(nameof(UIElement.IsKeyboardFocusWithin)) { Source = field, Mode = BindingMode.OneWay });
        target.Click += (_, _) => focus();
    }

    internal static void Focus(Control field)
    {
        if (field.Focus())
            field.BringIntoView();
    }
}
