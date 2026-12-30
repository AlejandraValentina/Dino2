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
    public static double SoundSpeed(double temperatureK, double gamma = 1.35, double gasConstant = 287.0)
    {
        if (!double.IsFinite(temperatureK) || temperatureK <= 0 || !double.IsFinite(gamma) || gamma <= 1 ||
            !double.IsFinite(gasConstant) || gasConstant <= 0)
            throw new ArgumentOutOfRangeException(nameof(temperatureK), "T y R deben ser positivos y finitos; γ debe ser finito y mayor que 1.");
        double speed = Math.Sqrt(gamma * gasConstant * temperatureK);
        if (!double.IsFinite(speed)) throw new ArgumentOutOfRangeException(nameof(temperatureK), "La velocidad de onda calculada excede el rango numérico representable.");
        return speed;
    }

    public static ExpansionDesign Generate(ExpansionDesignInput i)
    {
        ValidateInput(i);
        var avisos = new List<string>();
        double a = SoundSpeed(i.GasTemperatureK, i.Gamma, i.GasConstant);
        double dtEvoEpc = (i.ExhaustCloseDeg - i.ExhaustOpenDeg) / (6.0 * i.TargetRpm);
        double lApex = a * dtEvoEpc / 2;
        double tanD = Math.Tan(i.DiffuserHalfAngleDeg * Math.PI / 180);
        double tanR = Math.Tan(i.RearConeHalfAngleDeg * Math.PI / 180);
        if (!double.IsFinite(a) || !double.IsFinite(lApex) || !double.IsFinite(tanD) || !double.IsFinite(tanR) || tanD <= 0 || tanR <= 0)
            throw new ArgumentException("Las entradas producen una velocidad de onda, vértice o semiángulo fuera del rango numérico representable.", nameof(i));
        double lDiff = (i.BellyDiameterM - i.HeaderDiameterM) / (2 * tanD);
        double lCone = (i.BellyDiameterM - i.StingerDiameterM) / (2 * tanR);
        if (!double.IsFinite(lDiff) || !double.IsFinite(lCone))
            throw new ArgumentException("Las longitudes de cono exceden el rango numérico representable.", nameof(i));
        double lBelly = lApex - i.HeaderLengthM - lDiff;
        // el stinger se fija por empaquetado: se conserva el de la base de diseño si no llega
        double lStinger = 0.112;
        if (lBelly <= 0)
            throw new ArgumentException($"El vértice acústico queda antes de completar colector y difusor (cámara calculada {lBelly * 1000:0.###} mm). Ajuste régimen, geometría o semiángulo; no se recorta la cámara automáticamente.", nameof(i));
        if (lBelly < 0.035)
        {
            avisos.Add($"Cámara central resultante {lBelly*1000:0.###} mm < 35 mm, límite actual de sección del solver. "
                       + "La longitud acústica se conserva sin recorte, pero no podrá aplicarse al solver hasta ajustar el diseño.");
        }
        if (i.DiffuserHalfAngleDeg > 10) avisos.Add("Semiángulo de difusor >10°: reformas fuertes y pérdidas habituales; revisar.");
        if (i.RearConeHalfAngleDeg > 20) avisos.Add("Semiángulo de contracono >20°: reflexión más brusca y pérdidas; revisar.");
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

    private static void ValidateInput(ExpansionDesignInput i)
    {
        static void PositiveFinite(double value, string name)
        {
            if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(name, "Debe ser positivo y finito.");
        }
        static void Finite(double value, string name)
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Debe ser finito.");
        }
        Finite(i.ExhaustOpenDeg, nameof(i.ExhaustOpenDeg));
        Finite(i.ExhaustCloseDeg, nameof(i.ExhaustCloseDeg));
        if (i.ExhaustOpenDeg < 0 || i.ExhaustOpenDeg >= 180 || i.ExhaustCloseDeg <= i.ExhaustOpenDeg || i.ExhaustCloseDeg > 360)
            throw new ArgumentOutOfRangeException(nameof(i), "EVO debe estar en [0, 180)° y EPC debe ser mayor que EVO y no exceder 360°.");
        if (i.TargetRpm <= 0) throw new ArgumentOutOfRangeException(nameof(i.TargetRpm), "El régimen debe ser positivo.");
        PositiveFinite(i.GasTemperatureK, nameof(i.GasTemperatureK));
        PositiveFinite(i.HeaderDiameterM, nameof(i.HeaderDiameterM));
        PositiveFinite(i.HeaderLengthM, nameof(i.HeaderLengthM));
        PositiveFinite(i.BellyDiameterM, nameof(i.BellyDiameterM));
        PositiveFinite(i.StingerDiameterM, nameof(i.StingerDiameterM));
        if (i.BellyDiameterM <= i.HeaderDiameterM || i.StingerDiameterM >= i.BellyDiameterM)
            throw new ArgumentException("Se requiere Ø cámara > Ø colector y Ø stinger < Ø cámara.", nameof(i));
        PositiveFinite(i.Gamma, nameof(i.Gamma));
        if (i.Gamma <= 1) throw new ArgumentOutOfRangeException(nameof(i.Gamma), "γ debe ser mayor que 1.");
        PositiveFinite(i.GasConstant, nameof(i.GasConstant));
        PositiveFinite(i.DiffuserHalfAngleDeg, nameof(i.DiffuserHalfAngleDeg));
        PositiveFinite(i.RearConeHalfAngleDeg, nameof(i.RearConeHalfAngleDeg));
        if (i.DiffuserHalfAngleDeg >= 90 || i.RearConeHalfAngleDeg >= 90)
            throw new ArgumentOutOfRangeException(nameof(i), "Los semiángulos deben ser menores que 90°.");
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

    /// <summary>Round-trip-safe dimensions for the geometry shown and applied by Design Tools.</summary>
    public static string GeometryCsv(ExpansionDesignInput i, ExpansionDesign d)
    {
        ArgumentNullException.ThrowIfNull(i);
        ArgumentNullException.ThrowIfNull(d);
        static string Mm(double metres) => (metres * 1000).ToString("R", CultureInfo.InvariantCulture);
        return "tramo,longitud_mm,diametro_entrada_mm,diametro_salida_mm\n" +
            $"colector,{Mm(d.HeaderLengthM)},{Mm(i.HeaderDiameterM)},{Mm(i.HeaderDiameterM)}\n" +
            $"difusor,{Mm(d.DiffuserLengthM)},{Mm(i.HeaderDiameterM)},{Mm(i.BellyDiameterM)}\n" +
            $"camara,{Mm(d.BellyLengthM)},{Mm(i.BellyDiameterM)},{Mm(i.BellyDiameterM)}\n" +
            $"contracono,{Mm(d.RearConeLengthM)},{Mm(i.BellyDiameterM)},{Mm(i.StingerDiameterM)}\n" +
            $"stinger,{Mm(d.StingerLengthM)},{Mm(i.StingerDiameterM)},{Mm(i.StingerDiameterM)}\n";
    }

    /// <summary>Desarrollo plano de un tronco de cono (patrón de chapa).
    /// Radio mayor R1 = s·D/(D−d), ángulo del sector θ = π(D−d)/s, con
    /// s = √(L²+((D−d)/2)²) la generatriz. Verificación: arco mayor = πD.</summary>
    public sealed record ConeDevelopment(double SlantM, double RadiusBigM, double RadiusSmallM, double SectorAngleRad);
    public static ConeDevelopment Develop(double bigD, double smallD, double length)
    {
        if (!double.IsFinite(bigD) || !double.IsFinite(smallD) || !double.IsFinite(length) ||
            bigD <= smallD || smallD <= 0 || length <= 0)
            throw new ArgumentException("El desarrollo requiere diámetros positivos y finitos D > d, y longitud positiva y finita.");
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

    /// <summary>DXF ASCII de un sector anular exacto, con arcos y unidades explícitas en mm.</summary>
    public static string DevelopmentDxf(double bigD, double smallD, double length)
    {
        var d = Develop(bigD, smallD, length);
        var sb = new System.Text.StringBuilder();
        void Pair(int code, string value) => sb.Append(code.ToString(CultureInfo.InvariantCulture)).Append("\r\n").Append(value).Append("\r\n");
        string N(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        Pair(0, "SECTION"); Pair(2, "HEADER"); Pair(9, "$ACADVER"); Pair(1, "AC1015");
        Pair(9, "$INSUNITS"); Pair(70, "4"); Pair(0, "ENDSEC");
        Pair(0, "SECTION"); Pair(2, "ENTITIES");
        double a0 = -d.SectorAngleRad / 2 * 180 / Math.PI;
        double a1 = d.SectorAngleRad / 2 * 180 / Math.PI;
        void Arc(double radiusM)
        {
            Pair(0, "ARC"); Pair(8, "0"); Pair(10, "0"); Pair(20, "0"); Pair(30, "0");
            Pair(40, N(radiusM * 1000)); Pair(50, N(a0)); Pair(51, N(a1));
        }
        void Radial(double angleDeg)
        {
            double angle = angleDeg * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
            Pair(0, "LINE"); Pair(8, "0");
            Pair(10, N(d.RadiusBigM * 1000 * cos)); Pair(20, N(d.RadiusBigM * 1000 * sin)); Pair(30, "0");
            Pair(11, N(d.RadiusSmallM * 1000 * cos)); Pair(21, N(d.RadiusSmallM * 1000 * sin)); Pair(31, "0");
        }
        Arc(d.RadiusBigM); Arc(d.RadiusSmallM); Radial(a0); Radial(a1);
        Pair(0, "ENDSEC"); Pair(0, "EOF");
        return sb.ToString();
    }
}
