using System.Windows.Media;

namespace Dino2.Desktop;

/// <summary>Monochrome vector pictograms, authored on a shared 32 DIP grid.</summary>
public static class SidebarIcons
{
    private static Geometry Shape(string data) => Geometry.Parse(data);

    private static Geometry Line(string data, double weight = 2.4)
    {
        var pen = new Pen(Brushes.Black, weight)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        return Shape(data).GetWidenedPathGeometry(pen);
    }

    private static Geometry Join(params Geometry[] parts)
    {
        Geometry result = Geometry.Empty;
        foreach (var part in parts)
            result = Geometry.Combine(result, part, GeometryCombineMode.Union, null);
        result.Freeze();
        return result;
    }

    public static Geometry Engine { get; } = Join(
        Shape("F0 M6 9H10V6H19V9H24L29 14V22H24L21 26H8L4 22V16H1V11H4V9Z M16 12A6 6 0 1 0 16 24A6 6 0 1 0 16 12Z"),
        Shape("F0 M16 13L17.4 14.7L19.6 14.5L20.1 16.7L22 18L20.1 19.3L19.6 21.5L17.4 21.3L16 23L14.6 21.3L12.4 21.5L11.9 19.3L10 18L11.9 16.7L12.4 14.5L14.6 14.7Z M16 15.9A2.1 2.1 0 1 0 16 20.1A2.1 2.1 0 1 0 16 15.9Z"),
        Shape("M10 3H21V5H10Z"));

    public static Geometry Motor4T { get; } = Join(
        Shape("M6 5Q16 2 26 5V7.5H6Z M6 9H26V11.5H6Z"),
        Shape("F0 M6 13H26V18Q21 16.8 16 17.8Q11 16.8 6 18Z M16 13.6A1.7 1.7 0 1 0 16 17A1.7 1.7 0 1 0 16 13.6Z"),
        Shape("F0 M13.8 17.4L17.8 17.5L21.5 23.2A5.2 5.2 0 1 1 14.4 25.6L16 22.9Z M19 24A2.7 2.7 0 1 0 19 29.4A2.7 2.7 0 1 0 19 24Z"));

    public static Geometry Motor2T { get; } = Join(
        Line("M7 26V5Q16 2 25 5V26", 2.2),
        Shape("M10 9H22V11H10Z M10 12.5H22V17.5H10Z"),
        Shape("F0 M14.1 17H17.9V23A4.2 4.2 0 1 1 14.1 23Z M16 24A2.1 2.1 0 1 0 16 28.2A2.1 2.1 0 1 0 16 24Z"),
        Shape("M0.5 18H4V14L9 19L4 24V20.5H0.5Z M31.5 18H28V14L23 19L28 24V20.5H31.5Z"));

    public static Geometry Multi4T { get; } = BuildMulti(false);
    public static Geometry Multi2T { get; } = BuildMulti(true);

    private static Geometry BuildMulti(bool twoStroke)
    {
        var parts = new List<Geometry>();
        if (!twoStroke)
            parts.Add(Line("M4.5 8V5H27.5V8", 2.2));
        for (int i = 0; i < 4; i++)
        {
            double x = 1 + 7.5 * i;
            Geometry piston = twoStroke
                ? Join(Shape("M0 9H6.5V13H0Z M0 14.3H6.5V17.5H0Z"),
                    Line("M0.3 19.8V23Q0.3 26.2 3.25 26.2Q6.2 26.2 6.2 23V19.8", 1.6),
                    Shape("M2.15 17H4.35V23H2.15Z"))
                : Join(Shape("M0 10Q3.25 8.8 6.5 10V12H0Z M0 13.3H6.5V18H0Z M2.15 18H4.35V23H2.15Z"),
                    Line("M3.25 23A2.4 2.4 0 1 0 3.25 27.8A2.4 2.4 0 1 0 3.25 23", 1.65));
            var shifted = piston.Clone();
            shifted.Transform = new TranslateTransform(x, 0);
            parts.Add(shifted);
            if (!twoStroke && i is 1 or 2)
                parts.Add(Line(FormattableString.Invariant($"M{x+3.25} 5V8"), 2.0));
        }
        return Join(parts.ToArray());
    }

    public static Geometry Otto { get; } = Join(
        Line("M4 3V27H29", 2.2),
        Line("M9 23V8C14 13 20 15 26 16V23C20 25 14 25 9 23Z", 2.35));

    public static Geometry Validation { get; } = Join(
        Line("M16 3L25 6V15Q25 24 16 29Q7 24 7 15V6Z", 2.2),
        Line("M11.5 16L14.5 19L21 11", 2.4));

    public static Geometry Calibration { get; } = Join(
        Line("M3 5V27H29 M6 23L12 16L18 18L27 7", 2.2),
        Shape("M12 13.5A2.5 2.5 0 1 0 12 18.5A2.5 2.5 0 1 0 12 13.5Z M18 15.5A2.5 2.5 0 1 0 18 20.5A2.5 2.5 0 1 0 18 15.5Z M27 4.5A2.5 2.5 0 1 0 27 9.5A2.5 2.5 0 1 0 27 4.5Z"),
        Line("M7 5H17 M7 9H14", 2.0),
        Shape("M10 3.2H12V6.8H10Z M11 7.2H13V10.8H11Z"));
}
