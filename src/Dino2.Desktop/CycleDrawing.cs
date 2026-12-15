using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using static Dino2.Desktop.TechnicalReference;

namespace Dino2.Desktop;

public sealed class CycleDrawing : FrameworkElement
{
    private CyclePresentation? cycle;
    private double angle;
    internal void Show(CyclePresentation? model, double crankAngle)
    {
        cycle = model;
        angle = crankAngle;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        drawing.DrawRoundedRectangle(Brushes.White, new Pen(GridLine, 1), new Rect(RenderSize), 4, 4);
        double scale = Math.Min((ActualWidth - 8) / 368, (ActualHeight - 8) / 242);
        if (scale <= 0) return;
        drawing.PushTransform(new MatrixTransform(scale, 0, 0, scale,
            (ActualWidth - scale * 368) / 2, (ActualHeight - scale * 242) / 2));
        try
        {
            if (cycle is not { } model)
            {
                Label(drawing, "Complete o corrija los parámetros del motor.", 30, 100);
                return;
            }
            DrawMechanism(drawing, model);
            DrawDial(drawing, model);
        }
        finally { drawing.Pop(); }
    }

    private void DrawMechanism(DrawingContext dc, CyclePresentation model)
    {
        var geometry = model.Geometry;
        var reading = model.Sample(angle);
        double mm = 127 / (geometry.RodLengthM + geometry.StrokeM * 1.55);
        double r = geometry.StrokeM * mm / 2;
        double chamberWidth = Math.Clamp(geometry.BoreM * mm, 52, 80), x = 104;
        double faceAtPms = 52, pinAtPms = faceAtPms + 17, axleY = pinAtPms + mm * geometry.RodLengthM + r;
        double radians = angle * Math.PI / 180;
        var axle = new Point(x, axleY);
        var crankpin = new Point(x + r * Math.Sin(radians), axleY - r * Math.Cos(radians));
        double clearance = geometry.DisplacementM3 / (geometry.CompressionRatio - 1);
        double travel = (SliderCrank.At(geometry, angle).VolumeM3 - clearance) * geometry.StrokeM / geometry.DisplacementM3;
        double y = faceAtPms + mm * travel, boreLeft = x - chamberWidth / 2, boreRight = x + chamberWidth / 2;
        var wrist = new Point(x, y + 17);
        var metalPen = new Pen(Ink, 1.3);
        bool burning = model.Events.Any(item => item.Name == "Combustión" && CyclePresentation.Applies(item, angle, model.Period));
        dc.DrawRoundedRectangle(model.Two is null ? Air : Metal, metalPen, new Rect(x - 53, axleY - 40, 106, 85), 16, 16);
        dc.DrawRectangle(Metal, metalPen, new Rect(boreLeft - 8, 34, chamberWidth + 16, r * 2 + 49));
        dc.DrawRectangle(Air, metalPen, new Rect(boreLeft, 42, chamberWidth, r * 2 + 36));
        if (burning)
            dc.DrawRectangle(Brushes.Moccasin, null, new Rect(boreLeft + 1, 43, chamberWidth - 2, Math.Max(0, y - 43)));
        dc.DrawLine(new Pen(GridLine, 1) { DashStyle = DashStyles.Dash }, new Point(x, 44), new Point(x, axleY + 25));
        dc.DrawEllipse(Air, metalPen, axle, r + 7, r + 7);
        dc.DrawLine(new Pen(Ink, 8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, axle, crankpin);
        dc.DrawLine(new Pen(Ink, 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, crankpin, wrist);
        dc.DrawLine(new Pen(Metal, 5), crankpin, wrist);
        dc.DrawEllipse(Brushes.White, metalPen, crankpin, 5, 5);
        dc.DrawEllipse(Metal, metalPen, axle, 4, 4);
        dc.DrawRectangle(Metal, metalPen, new Rect(boreLeft + 2, y, chamberWidth - 4, 25));
        dc.DrawLine(metalPen, new(boreLeft + 3, y + 5), new(boreRight - 3, y + 5));
        dc.DrawLine(metalPen, new(boreLeft + 3, y + 9), new(boreRight - 3, y + 9));
        dc.DrawEllipse(Brushes.White, metalPen, wrist, 5, 5);

        if (model.Four is { } c)
        {
            Valve(x - 18, c.IntakeValve, Intake);
            Valve(x + 18, c.ExhaustValve, Exhaust);
            Label(dc, "Admisión", 5, 18, Intake);
            Label(dc, "Escape", 148, 18, Exhaust);
            if (reading is { } flow)
            {
                Flow(dc, new(20, 43), new(boreLeft - 5, 43), flow.IntakeFlow, Intake);
                Flow(dc, new(boreRight + 5, 43), new(185, 43), flow.ExhaustFlow, Exhaust);
            }
            Label(dc, ((int)CyclePresentation.Wrap(angle, 720) / 180) switch
            {
                0 => "Admisión", 1 => "Compresión", 2 => "Expansión", _ => "Escape"
            }, 72, 224);
        }
        else if (model.Two is { } two)
        {
            Port(two.Exhaust, boreRight, Exhaust, CyclePresentation.Applies(model.Events[0], angle, 360));
            bool transferOpen = model.Events.Any(item => item.Name.StartsWith("Transfer", StringComparison.Ordinal) &&
                CyclePresentation.Applies(item, angle, 360));
            Port(two.IndependentTransfers?.Paths[0].CylinderFace ?? two.Transfer, boreLeft - 18, Intake, transferOpen);
            Label(dc, "Transfer", 9, 17, Intake);
            Label(dc, "Escape", 148, 17, Exhaust);
            double reedY = axleY - 10;
            dc.DrawRectangle(Air, metalPen, new Rect(9, reedY - 5, 42, 22));
            double deflection = reading?.ReedLift is double lift ? Math.Clamp(lift * mm * 4, 0, 11) :
                reading is { IntakeFlow: > 0 } ? 6 : 0;
            dc.DrawLine(new Pen(Intake, 2), new(47, reedY - 3), new(30, reedY + 4 + deflection));
            Label(dc, two.Reed.DynamicLeaf is null ? "Lámina cuasiestática" : "Lámina modal", 6, reedY + 18, Intake, 9);
            if (reading is { } flow)
            {
                Flow(dc, new(8, reedY + 5), new(27, reedY + 5), flow.IntakeFlow, Intake);
                Flow(dc, new(boreLeft - 27, 91), new(boreLeft - 5, 91), flow.TransferFlow, Intake);
                Flow(dc, new(boreRight + 8, 91), new(184, 91), flow.ExhaustFlow, Exhaust);
            }
            double volume = TwoStrokeGeometry.CrankcaseVolume(two.Geometry, two.CrankcaseMinimumM3, angle);
            string direction = CyclePresentation.Wrap(angle, 360) < 180 ? "compresión" : "expansión";
            Label(dc, $"Cárter · {direction} geométrica · {volume * 1e6:F1} cm³", 8, 224, size: 10);
        }

        void Valve(double vx, PoppetValve valve, Brush color)
        {
            double offset = Math.Min(10, ValveFlow.Lift(valve, angle) * mm);
            var stroke = new Pen(color, 2);
            dc.DrawLine(stroke, new(vx, 19 + offset), new(vx, 43 + offset));
            dc.DrawRectangle(Metal, stroke, new Rect(vx - 10, 42 + offset, 20, 3));
        }

        void Port(PistonPort port, double px, Brush color, bool open)
        {
            double roof = faceAtPms + port.RoofM * mm;
            if (port.WidthProfile is { Count: > 0 } profile && port.WidthM > 0)
            {
                // Contorno variable punto a punto (Dino2 1.3): cada punto del perfil se
                // dibuja a su anchura sobre los 18 px de la ventana (antes: rectángulo equivalente).
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    bool first = true;
                    foreach (var pt in profile)
                    {
                        double half = 9 * Math.Clamp(pt.WidthM / port.WidthM, 0, 1);
                        var point = new Point(px + 9 - half, roof + pt.HeightM * mm);
                        if (first) { ctx.BeginFigure(point, true, true); first = false; }
                        else ctx.LineTo(point, true, false);
                    }
                    for (int i = profile.Count - 1; i >= 0; i--)
                    {
                        double half = 9 * Math.Clamp(profile[i].WidthM / port.WidthM, 0, 1);
                        ctx.LineTo(new Point(px + 9 + half, roof + profile[i].HeightM * mm), true, false);
                    }
                }
                dc.DrawGeometry(open ? color : Air, new Pen(color, 1), geo);
                return;
            }
            dc.DrawRectangle(open ? color : Air, new Pen(color, 1),
                new Rect(px, roof, 18, Math.Max(4, port.HeightM * mm)));
        }
    }

    private void DrawDial(DrawingContext dc, CyclePresentation model)
    {
        var center = new Point(275, 101);
        var radius = 61d;
        Point At(double degrees, double r)
        {
            double t = degrees / model.Period * 2 * Math.PI;
            return new(center.X + r * Math.Sin(t), center.Y - r * Math.Cos(t));
        }
        dc.DrawEllipse(Air, new Pen(GridLine, 1), center, radius + 3, radius + 3);
        foreach (int tick in Enumerable.Range(0, 4))
        {
            double a = tick * model.Period / 4.0;
            dc.DrawLine(new Pen(GridLine, 1), At(a, 12), At(a, radius + 10));
            var pos = At(a, radius + 20);
            Label(dc, $"{a:0}°", pos.X - 13, pos.Y - 8, size: 10);
        }
        int transfer = 0;
        foreach (var item in model.Events)
        {
            Brush color = item.Name switch { "Escape" => Exhaust, "Combustión" or "Chispa" => Heat, _ => Intake };
            double track = item.Name switch { "Escape" => 57, "Combustión" => 44, "Chispa" => 61,
                "Admisión" => 62, _ => 61 - (transfer++ % 4) * 5 };
            if (item.Duration <= 0)
            {
                dc.DrawLine(new Pen(color, 3), At(item.Start, track - 20), At(item.Start, track + 3));
                continue;
            }
            var arc = new StreamGeometry();
            using (var context = arc.Open())
            {
                context.BeginFigure(At(item.Start, track), false, false);
                context.ArcTo(At(item.Start + item.Duration, track), new Size(track, track), 0,
                    item.Duration > model.Period / 2, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, new Pen(color, CyclePresentation.Applies(item, angle, model.Period) ? 6 : 3), arc);
        }
        dc.DrawLine(new Pen(Ink, 2), center, At(angle, 52));
        dc.DrawEllipse(Ink, null, center, 3, 3);
        Label(dc, model.Period == 720 ? "PMS intercambio: 0° / 720°" : "PMS: 0° / 360° · PMI: 180°", 210, 190, size: 10);
        if (model.Period == 720) Label(dc, "PMS combustión: 360°", 220, 204, size: 10);
        Label(dc, model.Period == 720 ? "Admisión" : "Transfer", 207, 224, Intake, 10);
        Label(dc, "Escape", 258, 224, Exhaust, 10);
        Label(dc, "Combustión", 304, 224, Heat, 10);
    }

    private static void Flow(DrawingContext dc, Point from, Point to, double rate, Brush color)
    {
        if (Math.Abs(rate) < 1e-8) return;
        if (rate < 0) (from, to) = (to, from);
        var pen = new Pen(color, Math.Clamp(Math.Abs(rate) * 300, 1.5, 4));
        dc.DrawLine(pen, from, to);
        var direction = to - from;
        direction.Normalize();
        var side = new Vector(-direction.Y, direction.X);
        dc.DrawLine(pen, to, to - direction * 7 + side * 4);
        dc.DrawLine(pen, to, to - direction * 7 - side * 4);
    }

    private void Label(DrawingContext drawing, string text, double x, double y, Brush? brush = null, double size = 11) =>
        drawing.DrawText(new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush ?? Ink, VisualTreeHelper.GetDpi(this).PixelsPerDip), new Point(x, y));
}
