using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Dino2.Desktop;

internal sealed class TechnicalReference : Expander
{
    internal static readonly Brush Ink = BrushesFor("#3C5668");
    internal static readonly Brush GridLine = BrushesFor("#ADBFCB");
    internal static readonly Brush Metal = BrushesFor("#DCE6ED");
    internal static readonly Brush Intake = BrushesFor("#287B72");
    internal static readonly Brush Exhaust = BrushesFor("#94573C");
    internal static readonly Brush Heat = BrushesFor("#A66026");
    internal static readonly Brush Air = BrushesFor("#EEF5F8");

    private readonly Func<string, Control> findField;
    private readonly Action<string> focusField;
    private readonly StackPanel body = new();
    private readonly Style targetStyle;
    private readonly Dictionary<Brush, Style> artworkStyles = [];

    internal TechnicalReference(string id, string header, Func<string, Control> findField, Action<string> focusField)
    {
        this.findField = findField;
        this.focusField = focusField;
        Name = id + "Reference";
        AutomationProperties.SetAutomationId(this, Name);
        Header = header;
        IsExpanded = true;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = new Border
        {
            Child = body, Background = BrushesFor("#F7FAFC"), BorderBrush = BrushesFor("#CDD8E1"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            Padding = new Thickness(7), Margin = new Thickness(0, 4, 0, 0)
        };
        targetStyle = MakeTargetStyle();
    }

    internal void Clear() => body.Children.Clear();
    internal void Append(UIElement element) => body.Children.Add(element);
    internal Control Field(string key) => findField(key);

    internal void Caption(string text) => AddText(text, 12, FontWeights.SemiBold);
    internal void Note(string text) => AddText(text, 11, FontWeights.Normal);

    private void AddText(string text, double size, FontWeight weight)
    {
        body.Children.Add(new TextBlock
        {
            Text = text, FontSize = size, FontWeight = weight, Foreground = Ink,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3)
        });
    }

    internal Canvas Figure(double height)
    {
        var canvas = new Canvas { Width = 220, Height = height, ClipToBounds = true };
        body.Children.Add(new Viewbox
        {
            Child = canvas, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 3)
        });
        return canvas;
    }

    internal void Links(params (string Key, string Caption, Shape[] Artwork)[] links)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 3) };
        foreach (var (key, caption, artwork) in links)
            row.Children.Add(Target(key, caption, artwork));
        body.Children.Add(row);
    }

    internal Button Target(string key, string caption, params Shape[] artwork)
    {
        var field = findField(key);
        var target = new Button { Content = caption, Style = targetStyle, ToolTip = AutomationProperties.GetName(field) };
        AutomationProperties.SetName(target, AutomationProperties.GetName(field));
        AutomationProperties.SetAutomationId(target, Name + "_" + key);
        target.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = field, Mode = BindingMode.OneWay });
        foreach (var shape in artwork)
        {
            var stroke = shape.Stroke;
            if (!artworkStyles.TryGetValue(stroke, out var style))
            {
                style = new Style(typeof(Shape));
                style.Setters.Add(new Setter(Shape.StrokeProperty, stroke));
                style.Setters.Add(new Setter(Shape.StrokeThicknessProperty, 1.2));
                var active = new Trigger { Property = ParameterReference.IsActiveProperty, Value = true };
                active.Setters.Add(Accent(Shape.StrokeProperty));
                active.Setters.Add(new Setter(Shape.StrokeThicknessProperty, 2.5));
                active.Setters.Add(new Setter(Shape.OpacityProperty, 1.0));
                style.Triggers.Add(active);
                artworkStyles.Add(stroke, style);
            }
            shape.ClearValue(Shape.StrokeProperty);
            // Stroke width is supplied by a style so active artwork can override it.
            shape.ClearValue(Shape.StrokeThicknessProperty);
            shape.Style = style;
            shape.IsHitTestVisible = true;
            shape.Cursor = Cursors.Hand;
            shape.ToolTip = target.ToolTip;
            shape.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = field, Mode = BindingMode.OneWay });
            shape.MouseLeftButtonDown += (_, e) =>
            {
                focusField(key);
                e.Handled = true;
            };
        }
        ParameterReference.Connect(target, field, () => focusField(key), [target, .. artwork]);
        return target;
    }

    private static Style MakeTargetStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(OverridesDefaultStyleProperty, true));
        style.Setters.Add(new Setter(ForegroundProperty, Ink));
        style.Setters.Add(new Setter(FontSizeProperty, 11.0));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(4, 2, 4, 2)));
        style.Setters.Add(new Setter(MarginProperty, new Thickness(0, 1, 3, 1)));
        style.Setters.Add(new Setter(BackgroundProperty, Air));
        style.Setters.Add(new Setter(BorderBrushProperty, GridLine));
        style.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(CursorProperty, Cursors.Hand));

        // The content is a single, short engineering label. The visible border is also the hit target.
        var template = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        template.VisualTree = border;
        style.Setters.Add(new Setter(TemplateProperty, template));

        foreach (var property in new[] { ParameterReference.IsActiveProperty, IsKeyboardFocusedProperty, IsMouseOverProperty })
        {
            var trigger = new Trigger { Property = property, Value = true };
            trigger.Setters.Add(Accent(ForegroundProperty));
            trigger.Setters.Add(Accent(BorderBrushProperty));
            trigger.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("Dino2.Brushes.AccentSoft")));
            style.Triggers.Add(trigger);
        }
        var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(OpacityProperty, .55));
        disabled.Setters.Add(new Setter(CursorProperty, Cursors.Arrow));
        style.Triggers.Add(disabled);
        return style;
    }

    private static Setter Accent(DependencyProperty property) =>
        new(property, new DynamicResourceExtension("Dino2.Brushes.Accent"));

    internal static void Place(Canvas canvas, UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
    }

    internal static TextBlock Label(Canvas canvas, string text, double x, double y, Brush? color = null, double size = 11)
    {
        var label = new TextBlock { Text = text, Foreground = color ?? Ink, FontSize = size };
        Place(canvas, label, x, y);
        return label;
    }

    internal static Path Trace(Canvas canvas, Brush stroke, Point[] points, Brush? fill = null, bool dashed = false)
    {
        var geometry = new StreamGeometry();
        using (var drawing = geometry.Open())
        {
            drawing.BeginFigure(points[0], fill is not null, fill is not null);
            drawing.PolyLineTo(points.Skip(1).ToArray(), true, false);
        }
        geometry.Freeze();
        var path = new Path
        {
            Data = geometry, Fill = fill, Stroke = stroke, StrokeLineJoin = PenLineJoin.Round,
            StrokeThickness = 1.2, IsHitTestVisible = false
        };
        if (dashed) path.StrokeDashArray = [3, 2];
        canvas.Children.Add(path);
        return path;
    }

    internal static Path Line(Canvas canvas, Brush stroke, double x1, double y1, double x2, double y2, bool dashed = false) =>
        Trace(canvas, stroke, [new(x1, y1), new(x2, y2)], dashed: dashed);

    internal static Path Box(Canvas canvas, Brush stroke, Brush fill, double x, double y, double w, double h) =>
        Trace(canvas, stroke, [new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h)], fill);

    internal static Path Dot(Canvas canvas, Brush stroke, double x, double y, double radius)
    {
        var shape = new Path
        {
            Data = new EllipseGeometry(new Point(x, y), radius, radius), Fill = stroke,
            Stroke = stroke, IsHitTestVisible = false
        };
        canvas.Children.Add(shape);
        return shape;
    }

    internal static Path Arrow(Canvas canvas, Brush stroke, double x1, double y1, double x2, double y2,
        bool both = false, bool dashed = false)
    {
        var a = new Point(x1, y1);
        var b = new Point(x2, y2);
        var unit = b - a;
        unit.Normalize();
        var side = new Vector(-unit.Y, unit.X);
        var figure = new PathGeometry();
        void Segment(Point from, params Point[] to) =>
            figure.Figures.Add(new PathFigure(from, [new PolyLineSegment(to, true)], false));
        Segment(a, b);
        Segment(b - 5 * unit + 2.5 * side, b, b - 5 * unit - 2.5 * side);
        if (both) Segment(a + 5 * unit + 2.5 * side, a, a + 5 * unit - 2.5 * side);
        var path = new Path { Data = figure, Stroke = stroke, StrokeThickness = 1.2, IsHitTestVisible = false };
        if (dashed) path.StrokeDashArray = [3, 2];
        canvas.Children.Add(path);
        return path;
    }

    private static Brush BrushesFor(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
