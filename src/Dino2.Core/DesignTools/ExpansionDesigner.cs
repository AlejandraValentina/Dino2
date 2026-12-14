using System.Globalization;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.DesignTools;

/// <summary>Entradas del generador de cámaras de expansión (método de tiempos de onda).</summary>
public sealed record ExpansionDesignInput(
    double ExhaustOpenDeg,          // EVO en ° tras PMS (p. ej. 81)
    double ExhaustCloseDeg,         // EPC en ° tras PMS (simétrico: 360−EVO)
    int TargetRpm,
    double GasTemperatureK,         // temperatura del gas en el escape
    double HeaderDiameterM,         // diámetro del colector inicial
    double HeaderLengthM,           // longitud de colector (decisión de empaquetado)
    double BellyDiameterM,          // diámetro de cámara central
    double StingerDiameterM,
    double DiffuserHalfAngleDeg = 7,   // valor de partida declarado, ajustable
    double RearConeHalfAngleDeg = 12,  // valor de partida declarado, ajustable
    double Gamma = 1.35, double GasConstant = 287.0);

/// <summary>Geometría generada y avisos (ninguna dimensión se presenta como óptima).</summary>
public sealed record ExpansionDesign(
    double HeaderLengthM, double DiffuserLengthM, double BellyLengthM, double RearConeLengthM,
    double StingerLengthM, double TotalLengthM, double ApexLengthM, double TotalVolumeM3,
    double ResonanceRpmEstimate, IReadOnlyList<string> Avisos);

/// <summary>
/// Método de tiempos de onda (Blair, cap. 2 y §6.2): la onda de expansión
/// emitida en EVO regresa del vértice del cono trasero como compresión y
/// debe llegar al puerto en el cierre del escape (plugging). Con velocidad
/// acústica a = √(γRT) (Blair Ec. 2.1.1) el recorrido de ida y vuelta
/// EVO→EPC fija la longitud al vértice L_apex = a·Δt/2 con Δt=(EPC−EVO)/(6N).
/// Difusor y cono trasero se dimensionan por semiángulo declarado; la
/// cámara central absorbe el resto hasta L_apex. No se emplean coeficientes
/// empíricos no verificados: los semiángulos y cocientes son valores de
/// partida explícitos del usuario, con avisos fuera de bandas habituales.
/// </summary>
public static class ExpansionDesigner
{
    public static double SoundSpeed(double temperatureK, double gamma = 1.35, double gasConstant = 287.0) =>
        Math.Sqrt(gamma * gasConstant * temperatureK);

    public static ExpansionDesign Generate(ExpansionDesignInput i)
    {
        var avisos = new List<string>();
        double a = SoundSpeed(i.GasTemperatureK, i.Gamma, i.GasConstant);
        double dtEvoEpc = (i.ExhaustCloseDeg - i.ExhaustOpenDeg) / (6.0 * i.TargetRpm);
        double lApex = a * dtEvoEpc / 2;
        double tanD = Math.Tan(i.DiffuserHalfAngleDeg * Math.PI / 180);
        double tanR = Math.Tan(i.RearConeHalfAngleDeg * Math.PI / 180);
        if (tanD <= 0 || tanR <= 0) throw new ArgumentException("Los semiángulos deben ser positivos.");
        double lDiff = (i.BellyDiameterM - i.HeaderDiameterM) / (2 * tanD);
        double lCone = (i.BellyDiameterM - i.StingerDiameterM) / (2 * tanR);
        double lBelly = lApex - i.HeaderLengthM - lDiff;
        // el stinger se fija por empaquetado: se conserva el de la base de diseño si no llega
        double lStinger = 0.112;
        if (lBelly < 0.020)
        {
            avisos.Add($"Cámara central resultante {lBelly*1000:0} mm < 20 mm: el vértice objetivo es más corto que colector+difusor. "
                       + "Baje el régimen objetivo, suba la temperatura o reduzca el colector; no se recorta en silencio.");
            lBelly = Math.Max(lBelly, 0.0);
        }
        if (i.DiffuserHalfAngleDeg > 10) avisos.Add("Semiángulo de difusor >10°: reformas fuertes y pérdidas habituales; revisar.");
        if (i.RearConeHalfAngleDeg > 20) avisos.Add("Semiángulo de contracono >20°: reflexión más brusca y pérdidas; revisar.");
        if (i.BellyDiameterM <= i.HeaderDiameterM) avisos.Add("El diámetro de cámara no supera al del colector: no hay expansión.");
        double volumen = FrustumVolume(i.HeaderDiameterM, i.HeaderDiameterM, i.HeaderLengthM)
            + FrustumVolume(i.HeaderDiameterM, i.BellyDiameterM, lDiff)
            + FrustumVolume(i.BellyDiameterM, i.BellyDiameterM, lBelly)
            + FrustumVolume(i.BellyDiameterM, i.StingerDiameterM, lCone)
            + FrustumVolume(i.StingerDiameterM, i.StingerDiameterM, lStinger);
        double total = i.HeaderLengthM + lDiff + lBelly + lCone + lStinger;
        double resonance = i.ExhaustCloseDeg - i.ExhaustOpenDeg > 0
            ? (i.ExhaustCloseDeg - i.ExhaustOpenDeg) * a / (12 * Math.Max(lApex, 1e-9)) : double.NaN;
        return new(i.HeaderLengthM, lDiff, lBelly, lCone, lStinger, total, lApex, volumen, resonance, avisos);
    }

    public static double FrustumVolume(double d1, double d2, double length) =>
        Math.PI * length / 12 * (d1 * d1 + d1 * d2 + d2 * d2);

    /// <summary>Convierte el diseño al contrato del solver (sin pérdida silenciosa:
    /// la cámara central va como belly y difusor/cono como segmentos únicos).</summary>
    public static ExpansionChamber ToExpansionChamber(ExpansionDesign d, ExpansionDesignInput i, int cells = 64) =>
        new(i.HeaderDiameterM, d.HeaderLengthM, d.DiffuserLengthM, i.BellyDiameterM, d.BellyLengthM,
            d.RearConeLengthM, i.StingerDiameterM, d.StingerLengthM, cells)
        {
            DiffuserSegments = [new ExpansionSegment(d.DiffuserLengthM, i.BellyDiameterM)],
            ConeSegments = [new ExpansionSegment(d.RearConeLengthM, i.StingerDiameterM)],
        };

    /// <summary>Desarrollo plano de un tronco de cono (patrón de chapa).
    /// Radio mayor R1 = s·D/(D−d), ángulo del sector θ = π(D−d)/s, con
    /// s = √(L²+((D−d)/2)²) la generatriz. Verificación: arco mayor = πD.</summary>
    public sealed record ConeDevelopment(double SlantM, double RadiusBigM, double RadiusSmallM, double SectorAngleRad);
    public static ConeDevelopment Develop(double bigD, double smallD, double length)
    {
        if (bigD <= smallD) throw new ArgumentException("Se requiere D mayor que d para un tronco de cono.");
        double s = Math.Sqrt(length * length + Math.Pow((bigD - smallD) / 2, 2));
        return new(s, s * bigD / (bigD - smallD), s * smallD / (bigD - smallD), Math.PI * (bigD - smallD) / s);
    }

    /// <summary>SVG del sector desarrollado (radio en mm en el dibujo).</summary>
    public static string DevelopmentSvg(double bigD, double smallD, double length, string titulo)
    {
        var d = Develop(bigD, smallD, length);
        double scale = 400 / Math.Max(2 * d.RadiusBigM, 1e-9);
        double cx = 430, cy = 430;
        double a0 = -Math.PI / 2 - d.SectorAngleRad / 2, a1 = -Math.PI / 2 + d.SectorAngleRad / 2;
        string Pt(double r, double a) => $"{(cx + r * scale * Math.Cos(a)):0.0},{(cy + r * scale * Math.Sin(a)):0.0}";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"860\" height=\"500\" viewBox=\"0 0 860 500\" font-family=\"sans-serif\" font-size=\"13\">");
        sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"#f7f9fb\"/>");
        sb.AppendLine($"<text x=\"20\" y=\"26\" font-size=\"16\" font-weight=\"bold\">{titulo}</text>");
        sb.AppendLine($"<text x=\"20\" y=\"48\">D={bigD*1000:0} mm d={smallD*1000:0} mm L={length*1000:0} mm generatriz={d.SlantM*1000:0.0} mm</text>");
        sb.AppendLine($"<path d=\"M {Pt(d.RadiusBigM, a0)} A {d.RadiusBigM*scale:0.0} {d.RadiusBigM*scale:0.0} 0 0 1 {Pt(d.RadiusBigM, a1)} L {Pt(d.RadiusSmallM, a1)} A {d.RadiusSmallM*scale:0.0} {d.RadiusSmallM*scale:0.0} 0 0 0 {Pt(d.RadiusSmallM, a0)} Z\" fill=\"#dbe7f2\" stroke=\"#234\"/>");
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    /// <summary>DXF mínimo (ASCII) del desarrollo: polilínea del sector en mm.</summary>
    public static string DevelopmentDxf(double bigD, double smallD, double length)
    {
        var d = Develop(bigD, smallD, length);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("0\nSECTION\n2\nENTITIES");
        const int n = 24;
        double a0 = -d.SectorAngleRad / 2;
        void Line(double x1, double y1, double x2, double y2) =>
            sb.AppendLine($"0\nLINE\n10\n{x1.ToString("0.###", CultureInfo.InvariantCulture)}\n20\n{y1.ToString("0.###", CultureInfo.InvariantCulture)}\n11\n{x2.ToString("0.###", CultureInfo.InvariantCulture)}\n21\n{y2.ToString("0.###", CultureInfo.InvariantCulture)}");
        double X(double r, double a) => r * 1000 * Math.Cos(a);
        double Y(double r, double a) => r * 1000 * Math.Sin(a);
        for (int i = 0; i < n; i++)
        {
            double t0 = a0 + d.SectorAngleRad * i / n, t1 = a0 + d.SectorAngleRad * (i + 1) / n;
            Line(X(d.RadiusBigM, t0), Y(d.RadiusBigM, t0), X(d.RadiusBigM, t1), Y(d.RadiusBigM, t1));
            Line(X(d.RadiusSmallM, t0), Y(d.RadiusSmallM, t0), X(d.RadiusSmallM, t1), Y(d.RadiusSmallM, t1));
        }
        Line(X(d.RadiusBigM, a0), Y(d.RadiusBigM, a0), X(d.RadiusSmallM, a0), Y(d.RadiusSmallM, a0));
        double ae = a0 + d.SectorAngleRad;
        Line(X(d.RadiusBigM, ae), Y(d.RadiusBigM, ae), X(d.RadiusSmallM, ae), Y(d.RadiusSmallM, ae));
        sb.AppendLine("0\nENDSEC\n0\nEOF");
        return sb.ToString();
    }
}
