using System.Globalization;
using Dino2.Core.FourStroke;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.DesignTools;

/// <summary>Tipos de lumbrera del diseñador gráfico (desarrollo plano del cilindro).</summary>
public enum PortKind { ExhaustMain, ExhaustAuxiliary, TransferMain, TransferSecondary, Boost, InletPiston }

/// <summary>
/// Una lumbrera en el desarrollo plano de la camisa. `RoofM` es la distancia
/// desde el PMS (recorrido del borde superior del pistón) al techo de la
/// lumbrera; `WidthM` es la anchura **desarrollada** sobre la circunferencia
/// (longitud de arco), no la cuerda proyectada. `CenterAngleDeg` es la
/// posición circunferencial del centro de la ventana (0° = centro del escape
/// principal por convenio del diseñador). El radio de esquina y la
/// orientación del conducto son datos geométricos: el solver 1.0 no los
/// representa en `PistonPort` y la conversión lo avisa (ver `ToPistonPort`).
/// </summary>
public sealed record PortDesign(
    string Id, PortKind Kind, double RoofM, double HeightM, double WidthM,
    double CenterAngleDeg = 0, double CornerRadiusM = 0, double ThroatM2 = 0,
    double Cd = 0.7, double? AzimuthDeg = null, double? ElevationDeg = null,
    double? YawDeg = null, IReadOnlyList<PortWidthPoint>? WidthProfile = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("La lumbrera requiere identificador.");
        if (!(RoofM >= 0) || !(HeightM > 0) || !(WidthM > 0)) throw new ArgumentException($"Lumbrera {Id}: dimensiones no positivas.");
        if (CornerRadiusM < 0 || CornerRadiusM > Math.Min(HeightM, WidthM) / 2)
            throw new ArgumentException($"Lumbrera {Id}: radio de esquina mayor que la mitad de la ventana.");
        if (!(ThroatM2 >= 0)) throw new ArgumentException($"Lumbrera {Id}: garganta negativa.");
        if (!(Cd > 0 && Cd <= 1)) throw new ArgumentException($"Lumbrera {Id}: Cd fuera de (0,1].");
    }

    /// <summary>Convierte al contrato del solver. El radio de esquina no tiene
    /// representación en `PistonPort`: se devuelve en `perdidas` para avisar,
    /// nunca se descarta en silencio. Lo mismo aplica a tipos sin contrato
    /// (auxiliares, boost y admisión por pistón se modelan en 1.2).</summary>
    public (PistonPort Port, IReadOnlyList<string> Perdidas) ToPistonPort()
    {
        Validate();
        var perdidas = new List<string>();
        if (CornerRadiusM > 0) perdidas.Add($"{Id}: radio de esquina {CornerRadiusM*1000:0.0} mm no representado en el solver (se ignora al aplicar)");
        if (WidthProfile is { Count: > 0 }) { }
        var port = new PistonPort(RoofM, HeightM, WidthM, ThroatM2 > 0 ? ThroatM2 : double.PositiveInfinity, Cd)
        { WidthProfile = WidthProfile?.Count > 0 ? WidthProfile : null };
        return (port, perdidas);
    }
}

/// <summary>Cinemática exacta biela-manivela reutilizada por las herramientas.
/// x(θ) = r(1−cosθ) + L − √(L² − r²sin²θ) (Blair 1990 §1.4.3 / docs 02).</summary>
public static class DesignKinematics
{
    public static double TravelFromTdc(CylinderGeometry g, double crankAngleDegAfterTdc)
    {
        double th = crankAngleDegAfterTdc * Math.PI / 180;
        double r = g.StrokeM / 2;
        double sin = Math.Sin(th);
        return r * (1 - Math.Cos(th)) + g.RodLengthM - Math.Sqrt(g.RodLengthM * g.RodLengthM - r * r * sin * sin);
    }

    public static double CylinderVolumeM3(CylinderGeometry g, double crankAngleDegAfterTdc) =>
        SliderCrank.At(g, crankAngleDegAfterTdc).VolumeM3;

    /// <summary>Ángulo (0..180, después del PMS) en que el pistón descubre el
    /// techo de la lumbrera; NaN si el techo está más allá del PMI.</summary>
    public static double OpeningAngleDeg(CylinderGeometry g, double roofM)
    {
        if (roofM <= 0) return 0;
        if (roofM >= g.StrokeM) return double.NaN;
        double lo = 0, hi = 180;
        for (int i = 0; i < 80; i++)
        {
            double mid = (lo + hi) / 2;
            if (TravelFromTdc(g, mid) < roofM) lo = mid; else hi = mid;
        }
        return (lo + hi) / 2;
    }
}

/// <summary>Magnitudes derivadas de una lumbrera para un cilindro dado.</summary>
public sealed record PortDerived(string Id, double OpeningDeg, double ClosingDeg, double DurationDeg,
    double MaxGeometricAreaM2, double DevelopedWidthM, double ChordWidthM, double WidthBoreRatio,
    double AngularHalfWidthDeg);

public static class PortDesigner
{
    public static PortDerived Evaluate(CylinderGeometry g, PortDesign p)
    {
        p.Validate();
        double open = DesignKinematics.OpeningAngleDeg(g, p.RoofM);
        double close = double.IsNaN(open) ? double.NaN : 360 - open;
        var port = p.ToPistonPort().Port;
        double r = g.BoreM / 2;
        double arcRad = p.WidthM / r;
        return new(p.Id, open, close, double.IsNaN(open) ? double.NaN : close - open,
            port.MaximumGeometricAreaM2, p.WidthM, 2 * r * Math.Sin(Math.Min(arcRad, 2 * Math.PI) / 2),
            p.WidthM / g.BoreM, arcRad * 90 / Math.PI);
    }

    /// <summary>Área geométrica descubierta a un ángulo dado (° tras PMS), limitada por garganta.</summary>
    public static double GeometricArea(CylinderGeometry g, PortDesign p, double crankAngleDeg) =>
        p.ToPistonPort().Port.GeometricArea(DesignKinematics.TravelFromTdc(g, crankAngleDeg));

    /// <summary>Duración de blowdown (EVO→TPO) en grados, con avance si el escape abre antes.</summary>
    public static double BlowdownDeg(CylinderGeometry g, PortDesign exhaust, PortDesign transfer)
    {
        double evo = DesignKinematics.OpeningAngleDeg(g, exhaust.RoofM);
        double tpo = DesignKinematics.OpeningAngleDeg(g, transfer.RoofM);
        return double.IsNaN(evo) || double.IsNaN(tpo) ? double.NaN : tpo - evo;
    }

    /// <summary>CR atrapada: volumen al cierre del escape / volumen de holgura (Blair Ec. 1.4.5).</summary>
    public static double TrappedCompressionRatio(CylinderGeometry g, PortDesign exhaust)
    {
        double evo = DesignKinematics.OpeningAngleDeg(g, exhaust.RoofM);
        if (double.IsNaN(evo)) return double.NaN;
        double clearance = g.DisplacementM3 / (g.CompressionRatio - 1);
        return DesignKinematics.CylinderVolumeM3(g, 360 - evo) / clearance;
    }

    /// <summary>Pares de lumbreras que se solapan en el desarrollo (intervalos
    /// circunferenciales con solape angular y rangos verticales solapados).
    /// Advertencia geométrica orientativa, no certificación mecánica.</summary>
    public static IReadOnlyList<(string A, string B, double OverlapAngularDeg)> DetectOverlaps(
        CylinderGeometry g, IReadOnlyList<PortDesign> ports)
    {
        var res = new List<(string, string, double)>();
        var d = ports.Select(p => (P: p, D: Evaluate(g, p))).ToList();
        for (int i = 0; i < d.Count; i++)
            for (int j = i + 1; j < d.Count; j++)
            {
                var a = d[i]; var b = d[j];
                double va = Math.Min(a.P.RoofM + a.P.HeightM, b.P.RoofM + b.P.HeightM) - Math.Max(a.P.RoofM, b.P.RoofM);
                if (va <= 0) continue;
                double ca = ((a.P.CenterAngleDeg % 360) + 360) % 360, cb = ((b.P.CenterAngleDeg % 360) + 360) % 360;
                double dist = Math.Abs(ca - cb); dist = Math.Min(dist, 360 - dist);
                double overlap = a.D.AngularHalfWidthDeg + b.D.AngularHalfWidthDeg - dist;
                if (overlap > 0) res.Add((a.P.Id, b.P.Id, overlap));
            }
        return res;
    }

    /// <summary>Separación circunferencial (grados de arco libre) entre dos lumbreras vecinas.</summary>
    public static double AngularSeparationDeg(PortDesign a, PortDesign b, CylinderGeometry g)
    {
        double da = Evaluate(g, a).AngularHalfWidthDeg, db = Evaluate(g, b).AngularHalfWidthDeg;
        double ca = ((a.CenterAngleDeg % 360) + 360) % 360, cb = ((b.CenterAngleDeg % 360) + 360) % 360;
        double dist = Math.Abs(ca - cb); dist = Math.Min(dist, 360 - dist);
        return dist - da - db;
    }

    /// <summary>Exportación SVG del desarrollo plano (x: ángulo, y: distancia desde PMS).</summary>
    public static string ExportSvg(CylinderGeometry g, IReadOnlyList<PortDesign> ports, double crankAngleDeg = 180)
    {
        const double W = 900, H = 520, ml = 60, mt = 30, mb = 50, mr = 20;
        double yMax = Math.Max(g.StrokeM * 1.15, ports.Count == 0 ? g.StrokeM : ports.Max(p => p.RoofM + p.HeightM) * 1.05);
        double X(double ang) => ml + (W - ml - mr) * (((ang % 360) + 360) % 360) / 360;
        double Y(double distDesdePms) => mt + (H - mt - mb) * (1 - distDesdePms / yMax);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{W}\" height=\"{H}\" viewBox=\"0 0 {W} {H}\" font-family=\"sans-serif\" font-size=\"12\">");
        sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"#f7f9fb\"/>");
        sb.AppendLine($"<text x=\"{ml}\" y=\"18\" font-size=\"15\" font-weight=\"bold\">Desarrollo del cilindro Ø{g.BoreM*1000:0} mm — pistón a {crankAngleDeg:0}°</text>");
        // camisa
        sb.AppendLine($"<rect x=\"{ml}\" y=\"{Y(g.StrokeM):0.0}\" width=\"{W-ml-mr}\" height=\"{Y(0)-Y(g.StrokeM):0.0}\" fill=\"none\" stroke=\"#234\"/>");
        foreach (var (p, col) in ports.Select((p, i) => (p, new[] { "#c97b5a", "#7fa8c9", "#8fbc8f", "#d8b25c", "#b48ec7", "#888" }[i % 6])))
        {
            double half = Evaluate(g, p).AngularHalfWidthDeg;
            double x0 = X(p.CenterAngleDeg - half), x1 = X(p.CenterAngleDeg + half);
            if (x1 < x0) x1 += (W - ml - mr);
            sb.AppendLine($"<rect x=\"{x0:0.0}\" y=\"{Y(p.RoofM + p.HeightM):0.0}\" width=\"{x1-x0:0.0}\" height=\"{Y(p.RoofM)-Y(p.RoofM+p.HeightM):0.0}\" fill=\"{col}\" fill-opacity=\"0.65\" stroke=\"#234\"/>");
            sb.AppendLine($"<text x=\"{x0+3:0.0}\" y=\"{Y(p.RoofM + p.HeightM)-4:0.0}\">{p.Id}</text>");
        }
        double pist = DesignKinematics.TravelFromTdc(g, crankAngleDeg);
        sb.AppendLine($"<line x1=\"{ml}\" y1=\"{Y(pist):0.0}\" x2=\"{W-mr}\" y2=\"{Y(pist):0.0}\" stroke=\"#c00\" stroke-width=\"2\"/>");
        sb.AppendLine($"<text x=\"{W-mr-190}\" y=\"{Y(pist)-6:0.0}\" fill=\"#c00\">borde del pistón</text>");
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    /// <summary>CSV de coordenadas de las esquinas de cada ventana (ángulo°, distancia desde PMS en mm).</summary>
    public static string ExportCsv(CylinderGeometry g, IReadOnlyList<PortDesign> ports)
    {
        var sb = new System.Text.StringBuilder("id,tipo,esquina,angulo_deg,distancia_desde_pms_mm\n");
        var inv = CultureInfo.InvariantCulture;
        foreach (var p in ports)
        {
            double half = Evaluate(g, p).AngularHalfWidthDeg;
            double a0 = p.CenterAngleDeg - half, a1 = p.CenterAngleDeg + half;
            sb.AppendLine($"{p.Id},{p.Kind},sup_izq,{a0.ToString("0.###", inv)},{((p.RoofM + p.HeightM) * 1000).ToString("0.###", inv)}");
            sb.AppendLine($"{p.Id},{p.Kind},sup_der,{a1.ToString("0.###", inv)},{((p.RoofM + p.HeightM) * 1000).ToString("0.###", inv)}");
            sb.AppendLine($"{p.Id},{p.Kind},inf_izq,{a0.ToString("0.###", inv)},{(p.RoofM * 1000).ToString("0.###", inv)}");
            sb.AppendLine($"{p.Id},{p.Kind},inf_der,{a1.ToString("0.###", inv)},{(p.RoofM * 1000).ToString("0.###", inv)}");
        }
        return sb.ToString();
    }
}
