using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using static Dino2.Desktop.TechnicalReference;

namespace Dino2.Desktop;

internal static partial class FourStrokeReferenceFigures
{
    private static void DrawScaledBurn(TechnicalReference view, FourStrokeConfiguration? c, FourStrokePoint? point)
    {
        if (c is not null && c.Thermochemistry?.BurnLaw != BurnLaw.ConditionScaledWiebe)
        {
            view.Note("La duración escalada se activa en Avanzada al seleccionar Wiebe estimada.");
            return;
        }
        var flow = view.Figure(170);
        Box(flow, Ink, Air, 7, 4, 206, 38);
        Label(flow, "Velocidad laminar de referencia", 33, 7);
        Label(flow, "T", 31, 24, Heat, 10);
        Label(flow, "p", 80, 24, size: 10);
        Label(flow, "res.", 126, 24, Exhaust, 10);
        Label(flow, "φ", 184, 24, Intake, 10);
        Label(flow, "+", 106, 41, size: 12);
        Box(flow, Ink, Air, 7, 56, 206, 40);
        Label(flow, "Aporte turbulento de referencia", 29, 59);
        Label(flow, "Up ref.", 54, 77, size: 10);
        Label(flow, "factor k", 134, 77, Intake, 10);
        Arrow(flow, Ink, 110, 96, 110, 113);
        Box(flow, Ink, Metal, 7, 114, 206, 51);
        Label(flow, "Duración = duración ref. × Ø/Øref", 18, 120);
        Label(flow, "× velocidad ref. / velocidad al inicio", 19, 143, size: 10);
        var temp = Line(flow, Heat, 20, 36, 50, 36);
        var pressure = Line(flow, Ink, 68, 36, 98, 36);
        var residual = Line(flow, Exhaust, 120, 36, 150, 36);
        var phi = Line(flow, Intake, 171, 36, 201, 36);
        var up = Line(flow, Ink, 40, 90, 99, 90);
        var turbulence = Line(flow, Intake, 120, 90, 184, 90);
        var bore = Line(flow, Ink, 151, 136, 181, 136);
        view.Links(Link("ReferenceT", "T ref.", temp), Link("ReferenceP", "p ref.", pressure),
            Link("ReferenceResidual", "Residuo", residual), Link("ReferencePhi", "Equivalencia φ", phi),
            Link("ReferenceSpeed", "Up ref.", up), Link("Turbulence", "Factor turbulento", turbulence),
            Link("ReferenceBore", "Ø ref.", bore));
        if (c?.Thermochemistry is { } settings)
        {
            double laminar = ConditionedBurn.LaminarSpeed(settings.ReferenceTemperatureK, settings.ReferencePressurePa,
                settings.ReferenceEquivalenceRatio, settings.ReferenceResidualFraction);
            double turbulent = settings.TurbulenceToPistonSpeed * settings.ReferenceMeanPistonSpeedMPerS;
            view.Note($"Referencia · laminar {N(laminar)} m/s + turbulenta {N(turbulent)} m/s = {N(laminar + turbulent)} m/s.");
            view.Note($"Duración de referencia {N(c.Combustion.DurationS * 1000)} ms (pestaña Combustión).");
        }
        if (point?.Chemistry is { } chemistry)
            view.Note($"Inicio calculado a {point.Rpm} RPM · {N(chemistry.SocTemperatureK)} K · " +
                $"{N(chemistry.SocPressurePa / 1000)} kPa · {N(100 * chemistry.SocResidualFraction)}% residual · {N(chemistry.BurnDurationDeg)}° de duración.");
        else view.Note("El denominador usa el estado al inicio de combustión y Up del motor. Requiere simulación.");
        view.Note("Correlación y turbulencia estimada. La duración de referencia requiere calibración para el motor.");
    }

    private static void DrawDucts(TechnicalReference view, GasPath? path, bool enabled)
    {
        if (!enabled)
        {
            view.Note("La malla y la pared de conductos se aplican con modelos 1D, seleccionables en Avanzada.");
            return;
        }
        var drawing = view.Figure(145);
        Label(drawing, "Admisión", 13, 3, Intake);
        Label(drawing, "Escape", 166, 3, Exhaust);
        var intake = path?.Intake;
        var exhaust = path?.Exhaust;
        double inLength = intake?.LengthM ?? .5, outLength = exhaust?.LengthM ?? .5;
        double intakeWidth = 74 + 36 * (inLength / (inLength + outLength) - .5);
        const double leftMouth = 11, rightMouth = 209, y = 65;
        double intakeValve = leftMouth + intakeWidth, exhaustValve = intakeValve + 50;
        Box(drawing, Ink, Metal, intakeValve, 45, 50, 70);
        Box(drawing, Ink, Air, intakeValve + 6, 52, 38, 47);
        Box(drawing, Ink, Metal, intakeValve + 6, 91, 38, 11);
        Label(drawing, "cilindro", intakeValve + 7, 118, size: 10);
        Duct(true, intake, path?.IntakeBoundary, leftMouth, intakeValve);
        Duct(false, exhaust, path?.ExhaustBoundary, rightMouth, exhaustValve);
        view.Links(Link("Courant", "Límite CFL"));
        if (path is not null)
        {
            view.Note($"CFL {N(path.Courant)} · {(path.Scheme == DuctScheme.Muscl ? "MUSCL" : "primer orden")}.");
            view.Note("Longitudes comprimidas en el dibujo. Las líneas internas muestran una selección de caras de celdas.");
        }

        void Duct(bool isIntake, DuctGeometry? duct, ExteriorBoundary? boundary, double outside, double inside)
        {
            Brush color = isIntake ? Intake : Exhaust;
            string prefix = isIntake ? "Intake" : "Exhaust";
            double Radius(double? diameter) => diameter is double d ? 5 + 17 * d / .15 : 10;
            double r0 = Radius(duct?.ReservoirDiameterM), r1 = Radius(duct?.ValveDiameterM);
            Trace(drawing, color, [new(outside, y - r0), new(inside, y - r1), new(inside, y + r1), new(outside, y + r0)], Air);
            var cells = new List<Shape>();
            if (duct is not null)
            {
                int stride = (int)Math.Ceiling(duct.Cells / 10.0);
                for (int i = stride; i < duct.Cells; i += stride)
                {
                    double fraction = (double)i / duct.Cells;
                    double x = outside + fraction * (inside - outside);
                    double radius = r0 + fraction * (r1 - r0);
                    cells.Add(Line(drawing, GridLine, x, y - radius, x, y + radius));
                }
            }
            double offset = isIntake ? 4 : -4;
            var d0 = Arrow(drawing, color, outside + offset, y - r0, outside + offset, y + r0, both: true);
            var d1 = Arrow(drawing, color, inside - offset, y - r1, inside - offset, y + r1, both: true);
            var length = Arrow(drawing, color, outside, 106, inside, 106, both: true);
            var end = Line(drawing, color, outside, 35, outside, 96, dashed: true);
            var wall = Line(drawing, color, outside, y - r0, inside, y - r1);
            var rough = Line(drawing, color, outside, y + r0, inside, y + r1);
            Label(drawing, isIntake ? "L adm." : "L esc.", (outside + inside) / 2 - 14, 110, color, 10);
            Label(drawing, "Ø", outside - 3, 21, color);
            Label(drawing, "Ø", inside - 3, 21, color);
            view.Caption(isIntake ? "Admisión" : "Escape");
            view.Links(Link(prefix + "DuctLength", "Longitud", length), Link(prefix + "ReservoirBore", "Ø depósito", d0),
                Link(prefix + "ValveBore", "Ø válvula", d1), Link(prefix + "Cells", "Celdas", [.. cells]),
                Link(prefix + "Boundary", "Contorno", end), Link(prefix + "Roughness", "Rugosidad", rough),
                Link(prefix + "WallT", "Pared", wall));
            if (duct is null) return;
            string condition = boundary switch
            {
                ExteriorBoundary.PressureReservoir => "depósito de presión",
                ExteriorBoundary.HistoricalRiemann => "adaptado histórico",
                _ => "ausente en archivo histórico"
            };
            string wallText = duct.Wall is null ? "sin modelo de pared" :
                $"rugosidad {N(duct.Wall.RoughnessM * 1e6)} µm · " + (duct.Wall.TemperatureK is double t ? $"{N(t)} K" : "adiabática");
            view.Note($"{N(duct.LengthM * 1000)} mm · Ø {N(duct.ReservoirDiameterM * 1000)} → {N(duct.ValveDiameterM * 1000)} mm.\n" +
                $"{duct.Cells} celdas · Δx {N(1000 * duct.LengthM / duct.Cells)} mm · {condition} · {wallText}.");
        }
    }

    private static void DrawBoundaries(TechnicalReference view, FourStrokeConfiguration? c)
    {
        var drawing = view.Figure(153);
        Label(drawing, "Admisión", 4, 4, Intake);
        Label(drawing, "Escape", 172, 4, Exhaust);
        Box(drawing, Intake, Air, 4, 26, 53, 54);
        Box(drawing, Exhaust, Air, 163, 26, 53, 54);
        var pin = Line(drawing, Intake, 8, 52, 53, 52);
        var tin = Line(drawing, Intake, 8, 74, 53, 74);
        var pout = Line(drawing, Exhaust, 167, 52, 212, 52);
        var tout = Line(drawing, Exhaust, 167, 74, 212, 74);
        Label(drawing, c is null ? "p" : N(c.Intake.PressurePa / 1000) + " kPa", 8, 31, Intake, 10);
        Label(drawing, c is null ? "T" : N(c.Intake.TemperatureK) + " K", 8, 54, Intake, 10);
        Label(drawing, c is null ? "p" : N(c.Exhaust.PressurePa / 1000) + " kPa", 167, 31, Exhaust, 10);
        Label(drawing, c is null ? "T" : N(c.Exhaust.TemperatureK) + " K", 167, 54, Exhaust, 10);
        Box(drawing, Ink, Metal, 80, 34, 60, 65);
        Box(drawing, Ink, Air, 86, 39, 48, 53);
        Box(drawing, Ink, Metal, 86, 81, 48, 10);
        Label(drawing, "gas", 102, 53);
        Arrow(drawing, Intake, 57, 47, 85, 47, both: true);
        Arrow(drawing, Exhaust, 135, 47, 163, 47, both: true);
        var wall = Line(drawing, Heat, 80, 100, 140, 100);
        var exchange = Arrow(drawing, Heat, 110, 63, 110, 115, both: true, dashed: true);
        Label(drawing, c is null ? "Pared del cilindro" : $"Pared · {N(c.Thermal.WallTemperatureK)} K", 69, 118, Heat, 10);
        Label(drawing, "Masa ──    Calor  – –", 61, 136, size: 10);
        view.Links(Link("IntakePressure", "p adm.", pin), Link("IntakeTemperature", "T adm.", tin),
            Link("ExhaustPressure", "p esc.", pout), Link("ExhaustTemperature", "T esc.", tout),
            Link("WallTemperature", "T pared", wall), Link("HeatMultiplier", "Hohenberg", exchange));
        view.Note("Flechas de intercambio posibles. La transferencia térmica depende de h y de la diferencia gas–pared.");
        if (c is not null) view.Note($"Multiplicador Hohenberg · {N(c.Thermal.HohenbergMultiplier)}. Las presiones de depósito son absolutas.");
    }

    private static void DrawFriction(TechnicalReference view, FourStrokeConfiguration? c, FourStrokePoint? point)
    {
        var graph = view.Figure(164);
        var loss = c?.Friction;
        (string Key, string Caption, string Formula, Func<double, double> Shape)[] terms =
        [
            ("FrictionA", "A constante", "A", _ => 1),
            ("FrictionB", "B presión pico", "B · p máx.", x => x),
            ("FrictionC", "C velocidad", "C · Up", x => x),
            ("FrictionD", "D velocidad²", "D · Up²", x => x * x)
        ];
        var links = new List<(string, string, Shape[])>();
        for (int i = 0; i < terms.Length; i++)
        {
            var (key, caption, formula, shape) = terms[i];
            double x0 = 8 + 107 * (i % 2), y0 = 64 + 78 * (i / 2);
            Line(graph, GridLine, x0, y0, x0, y0 - 44);
            Line(graph, GridLine, x0, y0, x0 + 83, y0);
            Label(graph, formula, x0, y0 - 63);
            Label(graph, i switch { 0 => "régimen", 1 => "p máx.", _ => "Up" }, x0 + 52, y0 + 3, size: 9);
            var curve = Trace(graph, Intake, Enumerable.Range(0, 21).Select(j =>
                new Point(x0 + 80 * j / 20.0, y0 - 31 * shape(j / 20.0))).ToArray());
            links.Add(Link(key, caption, curve));
        }
        view.Links([.. links]);
        view.Note("Presión media de fricción = A + B·p máx. + C·Up + D·Up². Diagramas de dependencia sin escala.");
        if (c is null || loss is null) return;
        int rpm = point?.Rpm ?? c.Speeds.Start;
        double up = 2 * c.Geometry.StrokeM * rpm / 60;
        const double toKpa = 1e-3;
        var noLoss = new MechanicalLosses(0, 0, 0, 0);
        double Term(MechanicalLosses term) => LossModels.FrictionMep(term, point?.PeakPressurePa ?? 0, up) * toKpa;
        view.Note($"{rpm} RPM · Up {N(up)} m/s · A {N(Term(noLoss with { ConstantPa = loss.ConstantPa }))} kPa · " +
            $"C·Up {N(Term(noLoss with { SpeedPaPerMPerS = loss.SpeedPaPerMPerS }))} kPa · " +
            $"D·Up² {N(Term(noLoss with { SpeedSquaredPaPerM2PerS2 = loss.SpeedSquaredPaPerM2PerS2 }))} kPa.");
        if (point is { } solved)
            view.Note($"p máx. calculada {N(solved.PeakPressurePa * toKpa)} kPa · B·p máx. " +
                $"{N(Term(noLoss with { PeakPressureFactor = loss.PeakPressureFactor }))} kPa · total {N(Term(loss))} kPa.");
        else view.Note("B·p máx. y la pérdida total dependen de la presión pico simulada.");
        view.Note("Los coeficientes representan pérdidas agregadas y requieren calibración para el motor.");
    }

    private static void DrawNumerics(TechnicalReference view, FourStrokeConfiguration? c, bool ducts, FourStrokePoint? point)
    {
        view.Caption("Condición de operación");
        var sweep = view.Figure(69);
        const double first = 15, last = 202, axis = 42;
        Arrow(sweep, Ink, first, axis, last + 9, axis);
        int[] rpms = c?.Speeds.Values().ToArray() ?? [];
        Shape[] start = [], end = [], spacing = [];
        if (c is not null)
        {
            double X(int rpm) => c.Speeds.End == c.Speeds.Start
                ? first : first + (last - first) * (rpm - c.Speeds.Start) / (c.Speeds.End - c.Speeds.Start);
            foreach (int rpm in rpms) Dot(sweep, Intake, X(rpm), axis, rpms.Length > 25 ? 1 : 2);
            start = [Line(sweep, Ink, first, 32, first, 52)];
            end = [Line(sweep, Ink, X(c.Speeds.End), 34, X(c.Speeds.End), 50, dashed: true)];
            if (rpms.Length > 1) spacing = [Arrow(sweep, Intake, X(rpms[0]), 26, X(rpms[1]), 26, both: true)];
            Label(sweep, c.Speeds.Start.ToString(), 5, 54, size: 10);
            if (c.Speeds.End != c.Speeds.Start) Label(sweep, c.Speeds.End.ToString(), 184, 54, size: 10);
            Label(sweep, rpms.Length > 1 ? $"Δ {c.Speeds.Step} RPM" : "Un solo punto", 13, 5, Intake);
        }
        view.Links(Link("RpmStart", "RPM inicial", start), Link("RpmEnd", "RPM final", end), Link("RpmStep", "Paso RPM", spacing));
        if (rpms.Length > 0)
            view.Note($"{rpms.Length} {(rpms.Length == 1 ? "punto" : "puntos")} · último régimen del barrido {rpms[^1]} RPM.");
        view.Caption("Integración y periodicidad");
        var numeric = view.Figure(111);
        var step = Arrow(numeric, Ink, 21, 24, 83, 24, both: true);
        var local = Line(numeric, Intake, 109, 24, 204, 24, dashed: true);
        Label(numeric, "Δθ máx.", 29, 4);
        Label(numeric, ducts ? "CFL · conductos" : "Error local", 112, 4, Intake);
        Box(numeric, Ink, Air, 12, 47, 58, 30);
        Box(numeric, Ink, Air, 148, 47, 60, 30);
        Label(numeric, "Ciclo n−1", 19, 55);
        Label(numeric, "Ciclo n", 159, 55);
        var periodic = Arrow(numeric, Intake, 72, 62, 146, 62, both: true);
        var cycles = Trace(numeric, Ink, [new(174, 80), new(174, 96), new(50, 96), new(50, 80), new(46, 85)]);
        Label(numeric, "repetir", 93, 97, size: 10);
        view.Links(Link("AngularStep", "Paso angular", step),
            ducts ? Link("Courant", "CFL", local) : Link("LocalTolerance", "Tolerancia local", local),
            Link("PeriodicTolerance", "Tolerancia periódica", periodic), Link("Cycles", "Máximo de ciclos", cycles));
        if (c is not null)
        {
            view.Note($"Δθ máx. {N(c.Solver.MaximumStepDeg)}° · " +
                (c.Ducts is { } path ? $"CFL {N(path.Courant)}" : $"tolerancia local {N(c.Solver.RelativeTolerance, "0.##E+0")}") +
                $" · tolerancia periódica {N(c.Solver.PeriodicTolerance, "0.##E+0")} · máx. {c.Solver.MaximumCycles} ciclos.");
        }
        if (point is not null)
            view.Note($"{point.Rpm} RPM · {point.Cycles} ciclos calculados · error periódico {N(point.PeriodicError, "0.##E+0")}.");
        view.Note("Periodicidad: dos ciclos consecutivos bajo el umbral a partir del tercer ciclo.");
    }
}
