using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dino2.Desktop;

public sealed class DuctPressureMap : FrameworkElement
{
    private BitmapSource? image;
    private double maximumX, minimum, maximum, angle;
    private int period;
    private IReadOnlyList<CycleEvent> events = [];
    private Rect Chart => new(55, 16, Math.Max(1, ActualWidth - 83), Math.Max(1, ActualHeight - 69));
    internal event Action<double>? AngleRequested;

    public DuctPressureMap()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        Focusable = true;
    }

    internal void Show(IReadOnlyList<(double Angle, float[] Values)> frames, double step, int cyclePeriod)
    {
        image = null;
        period = cyclePeriod;
        if (frames.Count > 0)
        {
            int cells = frames[0].Values.Length;
            maximumX = step * cells;
            minimum = frames.Min(frame => frame.Values.Min()) / 1e5;
            maximum = frames.Max(frame => frame.Values.Max()) / 1e5;
            const int rows = 360;
            int stride = cells * 4;
            var pixels = new byte[rows * stride];
            for (int row = 0; row < rows; row++)
            {
                var sample = frames[Nearest(frames, (row + .5) * period / rows, period)].Values;
                for (int cell = 0; cell < cells; cell++)
                {
                    int offset = row * stride + cell * 4;
                    var color = Shade((sample[cell] / 1e5 - minimum) / Math.Max(1e-9, maximum - minimum));
                    pixels[offset] = color.B; pixels[offset + 1] = color.G; pixels[offset + 2] = color.R; pixels[offset + 3] = 255;
                }
            }
            image = BitmapSource.Create(cells, rows, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            image.Freeze();
        }
        InvalidateVisual();
    }

    internal void SetEvents(IReadOnlyList<CycleEvent> values)
    {
        events = values;
        InvalidateVisual();
    }

    internal void Seek(double degrees)
    {
        angle = degrees;
        InvalidateVisual();
    }

    internal static int Nearest(IReadOnlyList<(double Angle, float[] Values)> frames, double angle, int period)
    {
        int low = 0, high = frames.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (frames[middle].Angle < angle) low = middle + 1;
            else high = middle;
        }
        int after = low % frames.Count, before = (low + frames.Count - 1) % frames.Count;
        return CyclePresentation.Wrap(angle - frames[before].Angle, period) <=
            CyclePresentation.Wrap(frames[after].Angle - angle, period) ? before : after;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(RenderSize));
        if (image is null) return;
        Rect area = Chart;
        dc.DrawImage(image, area);
        var pen = new Pen(TechnicalReference.Ink, 1);
        dc.DrawRectangle(null, pen, area);
        for (int i = 0; i <= 4; i++)
        {
            double y = area.Top + area.Height * i / 4;
            double x = area.Left + area.Width * i / 4;
            Text(dc, $"{period * i / 4}°", 5, y - 7);
            Text(dc, $"{maximumX * i / 4:F2}", x - 12, area.Bottom + 3);
        }
        foreach (var item in events)
        {
            foreach (var (angle, label) in new[] { (item.Start, "Abre"), (item.Start + item.Duration, "Cierra") })
            {
                double y = area.Top + area.Height * CyclePresentation.Wrap(angle, period) / period;
                var eventPen = new Pen(Brushes.GhostWhite, 1) { DashStyle = DashStyles.Dash };
                dc.DrawLine(eventPen, new(area.Left, y), new(area.Right, y));
                dc.DrawRectangle(Brushes.White, null, new Rect(area.Right - 58, y - 9, 58, 17));
                Text(dc, label, area.Right - 53, y - 8);
            }
        }
        double cursor = area.Top + area.Height * angle / period;
        dc.DrawLine(new Pen(Brushes.White, 3), new(area.Left, cursor), new(area.Right, cursor));
        dc.DrawLine(pen, new(area.Left, cursor), new(area.Right, cursor));
        Text(dc, "Posición [m]", area.Left, area.Bottom + 19);
        var bar = new LinearGradientBrush(new GradientStopCollection(
            [new(Shade(0), 0), new(Shade(.5), .5), new(Shade(1), 1)]), new Point(0, 0), new Point(1, 0));
        double start = area.Left, width = Math.Min(area.Width * .5, 230);
        dc.DrawRectangle(bar, null, new Rect(start, area.Bottom + 37, width, 8));
        Text(dc, $"{minimum:F2}–{maximum:F2} bar abs", start + width + 7, area.Bottom + 32);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Point point = e.GetPosition(this);
        if (image is null || !Chart.Contains(point)) return;
        Focus();
        AngleRequested?.Invoke(period * (point.Y - Chart.Top) / Chart.Height);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (image is null || e.Key is not (Key.Up or Key.Down or Key.Home or Key.End)) return;
        AngleRequested?.Invoke(e.Key switch
        {
            Key.Home => 0, Key.End => period, Key.Up => Math.Max(0, angle - 1), _ => Math.Min(period, angle + 1)
        });
        e.Handled = true;
    }

    private static Color Shade(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        (Color c0, Color c1, double fraction) = t <= .5
            ? (Color.FromRgb(30, 62, 95), Color.FromRgb(119, 179, 166), t * 2)
            : (Color.FromRgb(119, 179, 166), Color.FromRgb(231, 134, 60), t * 2 - 1);
        byte Blend(byte a, byte b) => (byte)Math.Round(a + (b - a) * fraction);
        return Color.FromRgb(Blend(c0.R, c1.R), Blend(c0.G, c1.G), Blend(c0.B, c1.B));
    }

    private void Text(DrawingContext dc, string text, double x, double y) =>
        dc.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11, TechnicalReference.Ink, VisualTreeHelper.GetDpi(this).PixelsPerDip), new(x, y));
}
