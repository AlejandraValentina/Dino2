using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using static Dino2.Desktop.TechnicalReference;

namespace Dino2.Desktop;

internal static partial class FourStrokeReferenceFigures
{
    internal const string ScaledCombustionGroup = "Comb. v2";
    internal static readonly IReadOnlyDictionary<string, (string Id, string Header, string[] Dependencies)> Sections =
        new Dictionary<string, (string, string, string[])>
        {
            ["Válvulas"] = ("Valves", "Culata y distribución", ["Bore"]),
            ["Combustión"] = ("Combustion", "Ley de combustión", ["Ivc", "Evo", "RpmStart", "RpmEnd", "RpmStep"]),
            [ScaledCombustionGroup] = ("ScaledBurn", "Modelo de duración", ["Duration"]),
            ["Conductos"] = ("Ducts", "Trazado y malla 1D", []),
            ["Contornos"] = ("Boundaries", "Masas y calor", []),
            ["Fricción"] = ("Friction", "Pérdidas mecánicas", ["Stroke", "RpmStart", "RpmEnd", "RpmStep"]),
            ["RPM / cálculo"] = ("Numerics", "Barrido y convergencia", ["Courant"])
        };

    internal static void Draw(string group, TechnicalReference view, FourStrokeConfiguration? configuration,
        FourStrokeConfiguration template, FourStrokePoint? point, string? error)
    {
        view.Clear();
        switch (group)
        {
            case "Válvulas": DrawValves(view, configuration); break;
            case "Combustión":
                DrawCombustion(view, configuration, template.Thermochemistry?.BurnLaw == BurnLaw.ConditionScaledWiebe, point);
                break;
            case ScaledCombustionGroup: DrawScaledBurn(view, configuration, point); break;
            case "Conductos": DrawDucts(view, configuration?.Ducts, template.Ducts is not null); break;
            case "Contornos": DrawBoundaries(view, configuration); break;
            case "Fricción": DrawFriction(view, configuration, point); break;
            case "RPM / cálculo": DrawNumerics(view, configuration, template.Ducts is not null, point); break;
        }
        if (error is not null) view.Note("Valores derivados no disponibles. " + error);
    }

    private static string N(double value, string format = "0.##") => value.ToString(format, CultureInfo.InvariantCulture);
    private static (string Key, string Caption, Shape[] Artwork) Link(string key, string caption, params Shape[] artwork) =>
        (key, caption, artwork);

    private static void DrawValves(TechnicalReference view, FourStrokeConfiguration? configuration)
    {
        var head = view.Figure(130);
        // Sectioned head, split intake/exhaust ports, seats and poppet stems.
        Trace(head, Ink, [new(7, 16), new(213, 16), new(213, 90), new(151, 90), new(126, 79),
            new(94, 79), new(69, 90), new(7, 90)], Metal);
        Trace(head, Intake, [new(7, 27), new(42, 27), new(66, 41), new(88, 78), new(70, 86),
            new(51, 61), new(34, 49), new(7, 49)], Air);
        Trace(head, Exhaust, [new(213, 31), new(184, 31), new(157, 44), new(134, 78), new(150, 86),
            new(170, 64), new(191, 53), new(213, 53)], Air);
        Box(head, Ink, Metal, 53, 91, 9, 35);
        Box(head, Ink, Metal, 158, 91, 9, 35);
        Trace(head, Ink, [new(63, 120), new(157, 120), new(157, 128), new(63, 128)], Metal);
        Label(head, "Admisión", 9, 0, Intake);
        Label(head, "Escape", 166, 0, Exhaust);
        Valve(intake: true, configuration?.IntakeValve);
        Valve(intake: false, configuration?.ExhaustValve);

        void Valve(bool intake, PoppetValve? valve)
        {
            double x = intake ? 78 : 143;
            double lean = intake ? -23 : 23;
            var color = intake ? Intake : Exhaust;
            string prefix = intake ? "Intake" : "Exhaust";
            Trace(head, Ink, [new(x + lean - 3, 21), new(x + lean + 2, 20), new(x + 3, 86), new(x - 2, 87)], Metal);
            double dx = intake ? 3 : -3;
            Trace(head, Ink, [new(x - 16, 93 + dx), new(x + 16, 93 - dx), new(x + 13, 88 - dx),
                new(x - 13, 88 + dx)], Metal);
            var diameter = Arrow(head, color, x - 17, 107, x + 17, 107, both: true);
            var lift = Arrow(head, color, x + (intake ? -24 : 24), 83, x + (intake ? -24 : 24), 96, both: true);
            var curtain = Line(head, color, x - 9, 85 + dx, x + 9, 85 - dx, dashed: true);
            Label(head, "Ø", x - 3, 108, color);
            Label(head, "h", x + (intake ? -34 : 28), 81, color);
            view.Links(Link(prefix + "Diameter", intake ? "Ø adm." : "Ø esc.", diameter),
                Link(prefix + "Lift", "Alzada", lift), Link(prefix + "Count", "Cantidad"), Link(prefix + "Cd", "Cd", curtain));
            if (valve is null) return;
            double peak = valve.LiftProfile is { } profile
                ? profile.MaxBy(sample => sample.LiftM)!.CrankAngleDeg
                : (valve.OpensDeg + valve.ClosesDeg) / 2;
            double area = ValveFlow.GeometricArea(valve, peak) * 1e6;
            double liftMm = ValveFlow.Lift(valve, peak) * 1000;
            var suffix = valve.DischargeMap is not null || valve.ReverseDischargeMap is not null ? " · mapa Cd importado" : "";
            var liftSource = valve.LiftProfile is not null ? " medida" : "";
            view.Note($"{(intake ? "Adm." : "Esc.")} · {valve.Count} × Ø {N(valve.DiameterM * 1000)} mm · " +
                $"h máx.{liftSource} {N(liftMm)} mm · A máx. {N(area)} mm²{suffix}");
        }

        view.Note("A = n · mín(πØh, πØ²/4). Cd convierte el área geométrica en efectiva según el modelo de flujo.");
        view.Caption("Distribución · grados de cigüeñal");
        var timing = view.Figure(121);
        double X(double angle) => 23 + 184 * angle / 720;
        foreach (int angle in new[] { 0, 180, 360, 540, 720 })
        {
            double x = X(angle);
            Line(timing, GridLine, x, 20, x, 81, dashed: true);
            Label(timing, angle % 360 == 0 ? "PMS" : "PMI", x - 10, 0, size: 10);
            Label(timing, angle + "°", x - (angle == 720 ? 17 : 7), 84, size: 10);
        }
        Label(timing, "A", 6, 25, Intake);
        Label(timing, "E", 6, 47, Exhaust);
        Label(timing, "Cruce", 1, 67, Heat, 9);
        var intakeEvents = Band(configuration?.IntakeValve, Intake, 32);
        var exhaustEvents = Band(configuration?.ExhaustValve, Exhaust, 54);
        view.Links(Link("Ivo", "Abre adm.", intakeEvents.Open), Link("Ivc", "Cierra adm.", intakeEvents.Close),
            Link("Evo", "Abre esc.", exhaustEvents.Open), Link("Evc", "Cierra esc.", exhaustEvents.Close));
        Label(timing, "0° intercambio · 360° combustión", 14, 104, size: 10);
        if (configuration is not null)
        {
            var intake = configuration.IntakeValve;
            var exhaust = configuration.ExhaustValve;
            double overlap = 0;
            foreach (var a in CycleIntervals(intake))
                foreach (var e in CycleIntervals(exhaust))
                {
                    double start = Math.Max(a.Start, e.Start), end = Math.Min(a.End, e.End);
                    if (start >= end) continue;
                    overlap += end - start;
                    Box(timing, Heat, Heat, X(start), 71, X(end) - X(start), 5);
                }
            view.Note($"Adm. {N(intake.OpensDeg)}° → {N(intake.ClosesDeg)}° · {N(intake.ClosesDeg - intake.OpensDeg)}°");
            view.Note($"Esc. {N(exhaust.OpensDeg)}° → {N(exhaust.ClosesDeg)}° · {N(exhaust.ClosesDeg - exhaust.OpensDeg)}°");
            view.Note($"Cruce nominal {N(overlap)}° · bandas según eventos declarados.");
        }

        (Shape[] Open, Shape[] Close) Band(PoppetValve? valve, Brush color, double y)
        {
            Line(timing, GridLine, X(0), y, X(720), y);
            if (valve is null) return ([], []);
            foreach (var (start, end) in CycleIntervals(valve))
                Box(timing, color, color, X(start), y - 3, X(end) - X(start), 6);
            double Wrap(double angle) => ((angle % 720) + 720) % 720;
            Shape Marker(double angle) => Line(timing, color, X(angle), y - 8, X(angle), y + 8);
            Shape[] Markers(double angle) => Wrap(angle) == 0 ? [Marker(0), Marker(720)] : [Marker(Wrap(angle))];
            return (Markers(valve.OpensDeg), Markers(valve.ClosesDeg));
        }
    }

    internal static IEnumerable<(double Start, double End)> CycleIntervals(PoppetValve valve)
    {
        foreach (int shift in new[] { -720, 0, 720 })
        {
            double start = Math.Max(0, valve.OpensDeg + shift);
            double end = Math.Min(720, valve.ClosesDeg + shift);
            if (start < end) yield return (start, end);
        }
    }

    private static void DrawCombustion(TechnicalReference view, FourStrokeConfiguration? c, bool scaled, FourStrokePoint? point)
    {
        var graph = view.Figure(176);
        const double left = 26, right = 205, top = 18, bottom = 120;
        double Y(double fraction) => bottom - (bottom - top) * fraction;
        Line(graph, GridLine, left, top, left, bottom);
        Line(graph, GridLine, left, bottom, right, bottom);
        foreach (double fraction in new[] { 0, .5, 1 })
        {
            Line(graph, GridLine, left, Y(fraction), right, Y(fraction), dashed: true);
            Label(graph, N(100 * fraction) + "%", 2, Y(fraction) - 8, size: 9);
        }
        Shape[] sparkShape = [], delayShape = [], durationShape = [], curveShape = [], conversionShape = [];
        int rpm = point?.Rpm ?? c?.Speeds.Start ?? 0;
        var combustion = c?.Combustion;
        double spark = combustion is null ? 0 : 360 - combustion.SparkAdvanceDeg;
        double soc = combustion?.CrankIgnition(rpm) ?? 0;
        var chemistry = point?.Chemistry;
        double? duration = scaled ? chemistry?.BurnDurationDeg : combustion?.CrankDuration(rpm);
        string? operatingError = c?.OperatingPointError(rpm);
        bool angleAxis = duration.HasValue && operatingError is null;
        Label(graph, angleAxis ? "Ángulo [°] · PMS combustión = 360°" : "Fase de combustión [%]", 25, 156, size: 10);
        if (combustion is not null && operatingError is null)
        {
            double axisStart = angleAxis ? Math.Min(spark, soc) - 5 : 0;
            double axisEnd = angleAxis ? soc + duration!.Value + 5 : 1;
            double X(double value) => left + (right - left) * (value - axisStart) / (axisEnd - axisStart);
            double PhaseX(double phase) => X(angleAxis ? soc + phase * duration!.Value : phase);
            foreach (double tick in new[] { 0, .5, 1 })
            {
                double value = axisStart + tick * (axisEnd - axisStart);
                double x = X(value);
                Line(graph, GridLine, x, bottom, x, bottom + 3);
                Label(graph, N(angleAxis ? value : 100 * value, "0.#"), x - 9, bottom + 4, size: 9);
            }
            var curve = Enumerable.Range(0, 81).Select(i =>
                new Point(PhaseX(i / 80.0), Y(HeatRelease.Fraction(i / 80.0, combustion.WiebeExponent)))).ToArray();
            curveShape = [Trace(graph, Intake, curve)];
            conversionShape = [Dot(graph, Intake, PhaseX(1), Y(1), 3)];
            if (angleAxis)
            {
                sparkShape = [Line(graph, Heat, X(spark), 53, X(spark), bottom, dashed: true)];
                delayShape = [Line(graph, Ink, X(soc), 35, X(soc), bottom, dashed: true)];
                if (soc > spark) delayShape = [.. delayShape, Arrow(graph, Ink, X(spark), 48, X(soc), 48, both: true)];
                durationShape = [Arrow(graph, Exhaust, PhaseX(0), 146, PhaseX(1), 146, both: true)];
                if (combustion.HeatReleaseEfficiency > 0 && (chemistry is null || chemistry.FuelConsumedKg > 0))
                {
                    double[] fractions = [.1, .5, .9];
                    double[] angles = chemistry is { } calculated
                        ? [calculated.Ca10Deg, calculated.Ca50Deg, calculated.Ca90Deg]
                        : fractions.Select(f => soc + duration!.Value * ConditionedBurn.PhaseAtFraction(f, combustion.WiebeExponent)).ToArray();
                    for (int i = 0; i < angles.Length; i++)
                        Dot(graph, Exhaust, X(angles[i]), Y(fractions[i]), 2.5);
                    view.Note($"CA10 {N(angles[0])}° · CA50 {N(angles[1])}° · CA90 {N(angles[2])}° " +
                        (chemistry is null ? "(ley prescrita)." : "(simulación actual)."));
                }
                else view.Note("Sin liberación de energía o combustible convertido · CA no aplicable.");
            }
            else
            {
                var events = view.Figure(43);
                double min = Math.Min(spark, 360) - 10, max = Math.Max(soc, 360) + 10;
                double EventX(double angle) => 16 + 188 * (angle - min) / (max - min);
                Line(events, GridLine, 16, 24, 204, 24);
                Line(events, GridLine, EventX(360), 18, EventX(360), 29, dashed: true);
                sparkShape = [Line(events, Heat, EventX(spark), 16, EventX(spark), 28)];
                delayShape = [Line(events, Ink, EventX(soc), 19, EventX(soc), 34)];
                if (soc > spark) delayShape = [.. delayShape, Arrow(events, Ink, EventX(spark), 14, EventX(soc), 14, both: true)];
                Label(events, "Chispa", Math.Max(1, EventX(spark) - 22), 0, Heat, 9);
                Label(events, "Inicio [°]", Math.Min(180, EventX(soc) - 10), 29, size: 9);
            }
        }
        if (operatingError is not null) view.Note(operatingError);
        if (combustion is not null)
        {
            view.Note($"{rpm} RPM · chispa {N(spark)}° · comienzo {N(soc)}° · retraso {N(combustion.IgnitionDelayS * 1000)} ms.");
            if (angleAxis) view.Note($"{(scaled ? "Duración calculada" : "Duración prescrita")} {N(duration!.Value)}° · Wiebe m = {N(combustion.WiebeExponent)}.");
            else if (scaled) view.Note("Wiebe normalizada · duración y CA angulares dependen del estado al inicio y requieren simulación.");
            view.Note($"{(c!.Thermochemistry is null ? "Energía liberada prescrita" : "Conversión prescrita de combustible")} {N(100 * combustion.HeatReleaseEfficiency)}%.");
        }
        else view.Note("Fracción normalizada del total liberado o convertido.");
        string durationKey = !scaled && combustion?.DurationDeg is not null ? "DurationDeg" : "Duration";
        view.Links(Link("Spark", "Avance", sparkShape), Link("Delay", "Retraso / inicio", delayShape),
            Link(durationKey, scaled ? "Duración ref." : "Duración", durationShape),
            Link("Wiebe", "Exponente m", curveShape), Link("BurnEfficiency", "Fracción", conversionShape));
        if (!scaled && durationKey != "DurationDeg") view.Links(Link("DurationDeg", "Duración [°]"));
        if (!scaled && durationKey != "Duration") view.Links(Link("Duration", "Duración [ms]"));
        view.Links(Link("Afr", "Aire / combustible"), Link("Lhv", "PCI"));
        view.Note("La curva expresa el progreso normalizado de la ley Wiebe; la fracción configurada fija su total.");
    }
}
