using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;
using static Dino2.Desktop.TechnicalReference;

namespace Dino2.Desktop;

internal static class TwoStrokeReferenceFigures
{
    internal const string CouplingField = "Acoplamiento 1D · 1 físico · 0 legacy · 2 ausente";
    internal static readonly IReadOnlyDictionary<string, (string Id, string Header)> Sections =
        new Dictionary<string, (string, string)>
        {
            ["Motor y regímenes"] = ("TwoGeometry", "Geometría y barrido"),
            ["Cárter, láminas y admisión"] = ("TwoIntake", "Cárter y admisión"),
            ["Lumbreras y transfers"] = ("TwoPorts", "Lumbreras y distribución"),
            ["Combustión y pérdidas"] = ("TwoCombustion", "Combustión, calor y fricción"),
            ["Escape de expansión"] = ("TwoExpansion", "Escape de expansión"),
            ["Sobrealimentación"] = ("TwoSupercharging", "Compresor mecánico"),
            ["Resolución numérica"] = ("TwoNumerics", "Malla y periodicidad")
        };

    private static string Key(TwoStrokeParameter key) => TwoStrokeParameters.Get(key).ToString();
    private static (string Key, string Caption, Shape[] Artwork) Link(string key, string caption, params Shape[] shapes) =>
        (key, caption, shapes);
    private static (string Key, string Caption, Shape[] Artwork) Link(TwoStrokeParameter key, string caption, params Shape[] shapes) =>
        Link(Key(key), caption, shapes);

    internal static void Draw(string group, TechnicalReference reference, TwoStrokeConfiguration? c, string? error)
    {
        reference.Clear();
        switch (group)
        {
            case "Motor y regímenes": Geometry(reference, c); break;
            case "Cárter, láminas y admisión": IntakeSystem(reference, c); break;
            case "Lumbreras y transfers": Ports(reference, c); break;
            case "Combustión y pérdidas": Combustion(reference, c); break;
            case "Escape de expansión": Expansion(reference, c); break;
            case "Sobrealimentación": Supercharging(reference, c); break;
            case "Resolución numérica": Numerics(reference, c); break;
        }
        if (c is null) reference.Note("Valores derivados no disponibles. " + (error ?? "Revisá los parámetros."));
    }

    private static void Supercharging(TechnicalReference reference, TwoStrokeConfiguration? c)
    {
        if (c?.Supercharging is not { } chain)
        {
            reference.Note("Seleccioná tipo Roots, tornillo o centrífugo para activar el compresor. El modo 2T usa acoplamiento en media del ciclo y contabiliza el trabajo de eje una sola vez.");
            return;
        }
        string intercooler = chain.Intercooler is { } ic
            ? $"Intercooler ε={ic.Effectiveness:G3}, refrigerante {ic.CoolantTemperatureK:F0} K."
            : "Sin intercooler.";
        reference.Note($"Compresor {chain.Compressor.Kind}; transmisión ×{chain.Compressor.DriveRatio:G4}; " +
            $"cilindrada {chain.Compressor.DisplacementM3PerRev * 1000:G4} L/rev; rendimiento mecánico {chain.Compressor.MechanicalEfficiency:P1}. {intercooler}");
        reference.Note("Acoplamiento compresor↔motor por caudal medio de ciclo. Conserva el balance de masa y energía del solucionador 2T, resta potencia absorbida una vez y no resuelve las pulsaciones instantáneas del compresor.");
        if (chain.Compressor.Kind == Dino2.Core.Supercharging.GasLinkComponentKind.CompressorCentrifugal && chain.Compressor.Map is { } map)
            reference.Note($"Mapa {map.Metadata.Manufacturer} · {map.Metadata.Model} · {map.Metadata.DataKind} · {map.Lines.Count} líneas. Procedencia: {map.Metadata.Source}.");
    }

    private static void Geometry(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var geometry = new GeometryReference();
        geometry.ConnectFields((TextBox)v.Field("Diámetro cilindro [mm]"), (TextBox)v.Field("Carrera [mm]"),
            (TextBox)v.Field("Biela [mm]"), (TextBox)v.Field(Key(TwoStrokeParameter.Compression)));
        geometry.ShowDerived(c?.Geometry, null);
        v.Append(geometry);
        if (c is not null)
            v.Note($"Compresión efectiva desde el cierre de escape {c.TrappedCompressionRatio:F2}:1.");
        var sweep = v.Figure(46);
        var first = Line(sweep, Intake, 15, 13, 15, 32);
        var last = Line(sweep, Intake, 205, 13, 205, 32);
        Arrow(sweep, Ink, 15, 23, 211, 23);
        var spacing = Arrow(sweep, Ink, 22, 7, 65, 7, both: true);
        if (c is not null)
        {
            var runs = c.SpeedValues().ToArray();
            double span = Math.Max(1, c.Speeds.End - c.Speeds.Start);
            foreach (var rpm in runs) Dot(sweep, Intake, 15 + 190 * (rpm - c.Speeds.Start) / span, 23, runs.Length < 24 ? 2.2 : 1.1);
            Label(sweep, $"{c.Speeds.Start}", 7, 31, size: 10);
            if (c.Speeds.End != c.Speeds.Start) Label(sweep, $"{c.Speeds.End}", 184, 31, size: 10);
            v.Note($"{runs.Length} {(runs.Length == 1 ? "régimen" : "regímenes")} · Δ {c.Speeds.Step} RPM · último {runs[^1]} RPM.");
        }
        v.Links(Link("RPM inicio", "Inicial", first), Link("RPM fin", "Final", last), Link("RPM paso", "Paso RPM", spacing));
    }

    private static void IntakeSystem(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var d = v.Figure(116);
        Box(d, Intake, Air, 2, 31, 38, 40);
        Trace(d, Intake, [new(40, 39), new(125, 43), new(125, 59), new(40, 63)], Air);
        Box(d, Ink, Metal, 127, 27, 81, 58);
        Box(d, Ink, Air, 134, 38, 66, 39);
        var volume = Box(d, GridLine, Air, 141, 45, 50, 27);
        var reed = Trace(d, Intake, [new(122, 45), new(113, 59), new(118, 66)]);
        var reedThroat = Arrow(d, Intake, 128, 43, 128, 63, both: true);
        var length = Arrow(d, Ink, 42, 93, 121, 93, both: true);
        var reservoirBore = Arrow(d, Intake, 44, 38, 44, 64, both: true);
        var reedBore = Arrow(d, Intake, 106, 43, 106, 59, both: true);
        var pressure = Line(d, Intake, 6, 47, 36, 47);
        var temp = Line(d, Intake, 6, 65, 36, 65);
        Label(d, "Depósito", 1, 14, Intake, 10);
        Label(d, "Cárter", 158, 50, Ink, 10);
        Label(d, "Lámina", 104, 11, Intake, 10);
        Label(d, "Longitud", 63, 96, Ink, 10);
        v.Links(Link("Presión admisión [kPa abs]", "p depósito", pressure), Link("Temperatura admisión [K]", "T depósito", temp),
            Link(TwoStrokeParameter.IntakeLength, "Longitud", length), Link("Diámetro admisión lado depósito [mm]", "Ø depósito", reservoirBore),
            Link(TwoStrokeParameter.IntakeDiameter, "Ø láminas", reedBore), Link(TwoStrokeParameter.CrankcaseVolume, "V mín. cárter", volume),
            Link("Garganta de láminas [mm²]", "Garganta", reedThroat), Link(TwoStrokeParameter.ReedLift, "Tope", reed),
            Link(TwoStrokeParameter.ReedStiffness, "Rigidez"), Link(TwoStrokeParameter.ReedOpeningPressure, "Umbral"),
            Link("Cd de láminas", "Cd"), Link("Perímetro de láminas [mm]", "Perímetro"), Link("Lámina modal", "Modelo modal"));
        if (c is not null)
        {
            v.Note($"Cárter {c.CrankcaseMinimumM3 * 1e6:F1} → {(c.CrankcaseMinimumM3 + c.Geometry.DisplacementM3) * 1e6:F1} cm³ · precompresión {c.PrimaryCompressionRatio:F2}:1.");
            v.Note($"Admisión {c.Intake.PressurePa / 1000:F1} kPa abs · {c.Intake.TemperatureK:F0} K · Δx {c.IntakeDuct.LengthM * 1000 / c.IntakeDuct.Cells:F2} mm.");
        }
        v.Note(c?.Reed.DynamicLeaf is null
            ? "La lámina cuasiestática responde a la diferencia de presión. El paso máximo también depende de la garganta."
            : "El modo modal usa masa, rigidez, amortiguamiento y contacto. La alzada calculada se inspecciona en Motor en ciclo.");
    }

    private static void Ports(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var d = v.Figure(134);
        Line(d, GridLine, 12, 25, 210, 25, dashed: true);
        Label(d, "PMS", 12, 8, size: 10);
        Label(d, "Transfer", 26, 96, Intake, 10);
        Label(d, "Escape", 143, 96, Exhaust, 10);
        Port(true, c?.Transfer);
        Port(false, c?.Exhaust);
        if (c is not null)
        {
            var timing = v.Figure(98);
            double X(double a) => 12 + 196 * a / 360;
            foreach (int deg in new[] { 0, 180, 360 })
            {
                Line(timing, GridLine, X(deg), 22, X(deg), 64, dashed: true);
                Label(timing, deg == 180 ? "PMI" : "PMS", X(deg) - 10, 2, size: 9);
                Label(timing, $"{deg}°", X(deg) - 10, 65, size: 9);
            }
            Band("Escape", c.Exhaust, Exhaust, 32);
            Band("Transfer agregado", c.Transfer, Intake, 52);
            if (c.IndependentTransfers is not null)
                v.Note("La banda de transfer corresponde al agregado. El visor del ciclo incorpora las fases de cara de las ramas 1D.");
            void Band(string name, PistonPort port, Brush color, double y)
            {
                double open = port.Opening(c.Geometry);
                bool covered = open >= 180;
                if (!covered) Box(timing, color, color, X(open), y, X(360 - open) - X(open), 6);
                double geometric = port.GeometricArea(c.Geometry.StrokeM);
                v.Note($"{name} · " + (covered ? "sin abertura" : $"{open:F1}° → {360 - open:F1}° · {360 - 2 * open:F1}°") +
                    $" · área geométrica máxima {geometric * 1e6:F1} mm².");
            }
        }
        v.Note("El pistón descubre escape y transfer. La admisión del cárter usa láminas; su paso responde a la presión y al modelo de lámina.");

        void Port(bool transfer, PistonPort? port)
        {
            double x = transfer ? 35 : 148;
            var color = transfer ? Intake : Exhaust;
            double roof = port is null ? 56 : 30 + 35 * port.RoofM / c!.Geometry.StrokeM;
            double height = port is null ? 18 : Math.Clamp(42 * port.HeightM / c!.Geometry.StrokeM, 8, 28);
            Shape window;
            if (port?.WidthProfile is { Count: >= 2 } contour)
            {
                double Normalize(double h) => roof + height * h / port.HeightM;
                double width = contour.Max(point => point.WidthM);
                window = Trace(d, color, contour.Select(point => new Point(x + 24 - 23 * point.WidthM / width, Normalize(point.HeightM)))
                    .Concat(contour.Reverse().Select(point => new Point(x + 24 + 23 * point.WidthM / width, Normalize(point.HeightM)))).ToArray(), Air);
            }
            else window = Box(d, color, Air, x, roof, 48, height);
            var roofDimension = Arrow(d, color, x - 8, 25, x - 8, roof, both: true);
            var heightDimension = Arrow(d, color, x + 53, roof, x + 53, roof + height, both: true);
            var widthDimension = Arrow(d, color, x, roof + height + 7, x + 48, roof + height + 7, both: true);
            v.Links(Link(transfer ? TwoStrokeParameter.TransferRoof : TwoStrokeParameter.ExhaustRoof, transfer ? "Techo tr." : "Techo esc.", roofDimension),
                Link(transfer ? TwoStrokeParameter.TransferHeight : TwoStrokeParameter.ExhaustHeight, "Altura", heightDimension),
                Link(transfer ? TwoStrokeParameter.TransferWidth : TwoStrokeParameter.ExhaustWidth, "Ancho", widthDimension),
                Link(transfer ? TwoStrokeParameter.TransferThroat : TwoStrokeParameter.ExhaustThroat, "Garganta", window),
                Link(transfer ? "Cd de transfers" : "Cd de escape", "Cd"));
        }
    }

    private static void Combustion(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var f = v.Figure(105);
        Arrow(f, Ink, 18, 82, 207, 82);
        Line(f, GridLine, 18, 18, 18, 82);
        Label(f, "Fracción Wiebe", 20, 1, Ink, 10);
        var advance = Line(f, Heat, 28, 35, 28, 81, dashed: true);
        var delay = Arrow(f, Ink, 29, 50, 51, 50, both: true);
        var duration = Arrow(f, Exhaust, 52, 90, 198, 90, both: true);
        Shape[] law = c is null || c.DryMotoring || c.Combustion.BurnFraction == 0 ? [] :
            [Trace(f, Heat, Enumerable.Range(0, 41).Select(i => new Point(53 + 144 * i / 40.0,
                82 - 62 * HeatRelease.Fraction(i / 40.0, c.Combustion.WiebeExponent))).ToArray())];
        v.Links(Link(TwoStrokeParameter.SparkAdvance, "Avance", advance), Link("Demora de encendido [ms]", "Demora", delay),
            Link(c?.Combustion.DurationDeg is null ? "Duración Wiebe [ms]" : "Duración Wiebe [°] · 0 usa ms", "Duración", duration),
            Link("Exponente Wiebe", "Exponente", law), Link("Fracción de mezcla reactiva quemada", "Fracción"),
            Link("Relación aire/combustible [kg/kg]", "Aire / combustible"));
        if (c is not null)
        {
            int rpm = c.Speeds.Start;
            double start = 360 - c.Combustion.AdvanceDeg + 6 * rpm * c.Combustion.DelayS;
            double length = c.Combustion.DurationDeg ?? 6 * rpm * c.Combustion.DurationS;
            v.Note(c.DryMotoring ? "Arrastre con aire seco · combustión desactivada." :
                $"Prescrita a {rpm} RPM · inicio {CyclePresentation.Wrap(start, 360):F1}° desde PMS · duración {length:F1}° · fracción {c.Combustion.BurnFraction:P0}.");
        }
        v.Caption("Calor y pérdida mecánica");
        var d = v.Figure(100);
        Box(d, Ink, Air, 10, 13, 84, 35);
        Label(d, "Gas del cilindro", 19, 24, size: 10);
        var heat = Arrow(d, Heat, 95, 31, 151, 31, both: true, dashed: true);
        var wall = Box(d, Ink, Metal, 152, 13, 58, 35);
        Label(d, "Pared", 167, 24, Heat);
        Label(d, "FMEP = A + B·p máx. + C·Up + D·Up²", 9, 66, Ink, 11);
        v.Links(Link("Temperatura de pared [K]", "T pared", wall), Link("Multiplicador Hohenberg", "Hohenberg", heat),
            Link("FMEP constante [kPa]", "A constante"), Link("FMEP factor presión máxima", "B presión"),
            Link("FMEP lineal [Pa/(m/s)]", "C velocidad"), Link("FMEP cuadrático [Pa/(m/s)²]", "D velocidad²"));
        v.Note("Intercambio térmico según el estado del gas. Los coeficientes de fricción se aplican a la pérdida agregada.");
    }

    private static void Expansion(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var d = v.Figure(115);
        var e = c?.Expansion;
        double[] lengths = e is null ? [1, 1, 1, 1, 1] : [e.HeaderM, e.DiffuserM, e.BellyM, e.ConeM, e.StingerM];
        double[] x = [8, 0, 0, 0, 0, 0];
        for (int i = 0; i < lengths.Length; i++) x[i + 1] = x[i] + 23 + 86 * lengths[i] / lengths.Sum();
        double big = e?.BellyDiameterM ?? .09;
        double inlet = e?.InletDiameterM ?? .034;
        double tail = e?.StingerDiameterM ?? .02;
        double R(double diameter) => 5 + 27 * diameter / Math.Max(big, Math.Max(inlet, tail));
        double[] radii = [R(inlet), R(inlet), R(big), R(big), R(tail), R(tail)];
        TwoStrokeParameter[] keys = [TwoStrokeParameter.HeaderLength, TwoStrokeParameter.DiffuserLength, TwoStrokeParameter.BellyLength,
            TwoStrokeParameter.ConeLength, TwoStrokeParameter.StingerLength];
        string[] names = ["Colector", "Difusor", "Cámara", "Contracono", "Salida"];
        var links = new List<(string, string, Shape[])>();
        for (int i = 0; i < 5; i++)
        {
            var section = Trace(d, Exhaust, [new(x[i], 49 - radii[i]), new(x[i + 1], 49 - radii[i + 1]),
                new(x[i + 1], 49 + radii[i + 1]), new(x[i], 49 + radii[i])], Air);
            var dimension = Arrow(d, Ink, x[i], 93, x[i + 1], 93, both: true);
            Label(d, $"{i + 1}", (x[i] + x[i + 1]) / 2 - 3, 97, size: 10);
            links.Add(Link(keys[i], $"{i + 1} {names[i]}", section, dimension));
        }
        v.Links([.. links]);
        v.Links(Link("Diámetro del colector [mm]", "Ø colector", Arrow(d, Exhaust, 10, 49 - radii[0], 10, 49 + radii[0], both: true)),
            Link(TwoStrokeParameter.BellyDiameter, "Ø cámara", Arrow(d, Exhaust, (x[2] + x[3]) / 2, 49 - radii[2], (x[2] + x[3]) / 2, 49 + radii[2], both: true)),
            Link(TwoStrokeParameter.StingerDiameter, "Ø salida", Arrow(d, Exhaust, 206, 49 - radii[^1], 206, 49 + radii[^1], both: true)),
            Link("Presión salida [kPa abs]", "p salida"), Link("Temperatura salida [K]", "T salida"),
            Link("Rugosidad de expansión [µm] · −1 omite pared", "Rugosidad"),
            Link("Pared de expansión [K] · 0 adiabática", "T pared"));
        if (e is not null)
            v.Note($"Longitud total {e.LengthM * 1000:F1} mm · {e.Cells} celdas · Δx {e.LengthM * 1000 / e.Cells:F2} mm · " +
                $"salida {c!.Tail.PressurePa / 1000:F1} kPa abs, {c.Tail.TemperatureK:F0} K.");
        v.Note("Trazado con escala longitudinal comprimida. Consultá el mapa de presión del ciclo para inspeccionar propagación y reflexión.");
    }

    private static void Numerics(TechnicalReference v, TwoStrokeConfiguration? c)
    {
        var d = v.Figure(114);
        Box(d, Ink, Air, 9, 9, 202, 30);
        for (int i = 1; i < 8; i++) Line(d, GridLine, 9 + i * 25, 9, 9 + i * 25, 39);
        var mesh = Arrow(d, Intake, 34, 24, 59, 24, both: true);
        var step = Arrow(d, Ink, 119, 24, 134, 24, both: true);
        var a = Box(d, Ink, Air, 9, 60, 60, 26);
        var b = Box(d, Ink, Air, 150, 60, 61, 26);
        Label(d, "Ciclo n−1", 17, 66);
        Label(d, "Ciclo n", 159, 66);
        var compare = Arrow(d, Intake, 73, 73, 146, 73, both: true);
        Label(d, "Comparar estados en apertura de escape", 8, 92, size: 10);
        v.Links(Link("Celdas admisión", "Malla admisión", mesh), Link("Celdas escape", "Malla escape"),
            Link("Paso máximo [°]", "Paso angular", step), Link("CFL", "CFL"), Link("Esquema de conductos", "Esquema"),
            Link("Tolerancia periódica", "Tolerancia", compare), Link("Ciclos máximos", "Máx. ciclos", a, b),
            Link(CouplingField, "Acoplamiento interno"));
        if (c is not null)
            v.Note($"{c.IntakeDuct.Cells} / {c.Expansion.Cells} celdas · paso ≤ {c.Numerics.MaximumStepDeg:G4}° · CFL {c.Numerics.Courant:G4} · " +
                $"tolerancia {c.Numerics.PeriodicTolerance:E2} · hasta {c.Numerics.MaximumCycles} ciclos.");
    }
}
