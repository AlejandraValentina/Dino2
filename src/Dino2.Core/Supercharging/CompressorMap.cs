using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Dino2.Core.Supercharging;

public enum CompressorMapDataKind { Measured, Digitized, Estimated, Synthetic }

/// <summary>Provenance and reference conditions of one compressor map. No map is used without them.</summary>
public sealed record CompressorMapMetadata(string Manufacturer, string Model, string Source,
    string ReferenceDate, CompressorMapDataKind DataKind, double ReferencePressurePa = 101325,
    double ReferenceTemperatureK = 288.15, string? UncertaintyNote = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Manufacturer) || string.IsNullOrWhiteSpace(Model) ||
            string.IsNullOrWhiteSpace(Source) || string.IsNullOrWhiteSpace(ReferenceDate) ||
            !(ReferencePressurePa > 0 && double.IsFinite(ReferencePressurePa)) ||
            !(ReferenceTemperatureK >= 200 && ReferenceTemperatureK <= 350))
            throw new ArgumentException("Metadatos del mapa incompletos: fabricante, modelo, fuente, fecha y condiciones de referencia son obligatorios.");
    }
}

public sealed record CompressorMapPoint(double CorrectedFlowKgPerS, double PressureRatio, double IsentropicEfficiency);
public sealed record CompressorSpeedLine(double CorrectedSpeedRpm, IReadOnlyList<CompressorMapPoint> Points);

/// <summary>
/// Centrifugal compressor map in corrected variables (manufacturer convention):
///   mdot_corr = mdot·sqrt(T01/Tref)/(p01/pref),  N_corr = N·sqrt(Tref/T01),  PR = p02/p01.
/// Points of each speed line are stored from surge (minimum flow) to choke (maximum flow)
/// along the stable branch, where PR decreases monotonically with corrected flow.
/// Interpolation is linear along flows and between speed lines; nothing is extrapolated:
/// the operating-point solver clamps to the map edge and reports surge/choke/overspeed.
/// </summary>
public sealed record CompressorMap(CompressorMapMetadata Metadata, IReadOnlyList<CompressorSpeedLine> Lines)
{
    public double MinimumSpeedRpm => Lines.Min(l => l.CorrectedSpeedRpm);
    public double MaximumSpeedRpm => Lines.Max(l => l.CorrectedSpeedRpm);

    public void Validate()
    {
        Metadata.Validate();
        if (Lines is null || Lines.Count < 2 || Lines.Count > 32)
            throw new ArgumentException("El mapa centrífugo requiere entre 2 y 32 líneas de velocidad.");
        double previousSpeed = 0;
        foreach (var line in Lines)
        {
            if (line is null || line.Points is null || line.Points.Count < 3 || line.Points.Count > 64 ||
                !(line.CorrectedSpeedRpm > 0) || line.CorrectedSpeedRpm <= previousSpeed)
                throw new ArgumentException("Líneas de velocidad del mapa: velocidades crecientes y 3–64 puntos por línea.");
            previousSpeed = line.CorrectedSpeedRpm;
            double previousFlow = 0, previousPr = double.PositiveInfinity;
            foreach (var point in line.Points)
            {
                if (point is null || !(point.CorrectedFlowKgPerS > previousFlow) ||
                    !(point.PressureRatio > 1 && point.PressureRatio < 30) ||
                    !(point.IsentropicEfficiency > 0 && point.IsentropicEfficiency <= 1) ||
                    !double.IsFinite(point.CorrectedFlowKgPerS + point.PressureRatio + point.IsentropicEfficiency))
                    throw new ArgumentException("Puntos del mapa: caudal creciente, PR>1 y rendimiento isentrópico en (0, 1].");
                if (point.PressureRatio > previousPr * (1 + 1e-6))
                    throw new ArgumentException("La rama estable del mapa debe tener PR monótonamente decreciente con el caudal (del punto de surge al de choke).");
                previousFlow = point.CorrectedFlowKgPerS;
                previousPr = point.PressureRatio;
            }
        }
    }

    internal (double MinFlow, double MaxFlow) FlowBracket(double correctedSpeedRpm)
    {
        var (lo, hi, _) = Bracket(correctedSpeedRpm);
        double minFlow = Math.Max(lo.Points[0].CorrectedFlowKgPerS, hi.Points[0].CorrectedFlowKgPerS);
        double maxFlow = Math.Min(lo.Points[^1].CorrectedFlowKgPerS, hi.Points[^1].CorrectedFlowKgPerS);
        return (minFlow, maxFlow);
    }

    internal (CompressorSpeedLine Lo, CompressorSpeedLine Hi, double Fraction) Bracket(double correctedSpeedRpm)
    {
        if (correctedSpeedRpm <= Lines[0].CorrectedSpeedRpm) return (Lines[0], Lines[0], 0);
        if (correctedSpeedRpm >= Lines[^1].CorrectedSpeedRpm) return (Lines[^1], Lines[^1], 0);
        for (int i = 0; i < Lines.Count - 1; i++)
            if (correctedSpeedRpm >= Lines[i].CorrectedSpeedRpm && correctedSpeedRpm <= Lines[i + 1].CorrectedSpeedRpm)
            {
                double f = (correctedSpeedRpm - Lines[i].CorrectedSpeedRpm) /
                    (Lines[i + 1].CorrectedSpeedRpm - Lines[i].CorrectedSpeedRpm);
                return (Lines[i], Lines[i + 1], f);
            }
        return (Lines[^1], Lines[^1], 0);
    }

    private static double InterpolateLine(CompressorSpeedLine line, double flow, Func<CompressorMapPoint, double> select)
    {
        var points = line.Points;
        if (flow <= points[0].CorrectedFlowKgPerS) return select(points[0]);
        if (flow >= points[^1].CorrectedFlowKgPerS) return select(points[^1]);
        int lo = 0, hi = points.Count - 1;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (points[mid].CorrectedFlowKgPerS <= flow) lo = mid; else hi = mid;
        }
        double x0 = points[lo].CorrectedFlowKgPerS, x1 = points[hi].CorrectedFlowKgPerS;
        double f = (flow - x0) / (x1 - x0);
        return select(points[lo]) + f * (select(points[hi]) - select(points[lo]));
    }

    /// <summary>Map pressure ratio at (corrected flow, corrected speed); flow is clamped per line (flagged by the solver, never extrapolated in speed).</summary>
    internal double PressureRatioAt(double correctedFlowKgPerS, double correctedSpeedRpm)
    {
        var (lo, hi, f) = Bracket(correctedSpeedRpm);
        double a = InterpolateLine(lo, correctedFlowKgPerS, p => p.PressureRatio);
        if (ReferenceEquals(lo, hi)) return a;
        return a + f * (InterpolateLine(hi, correctedFlowKgPerS, p => p.PressureRatio) - a);
    }

    internal double EfficiencyAt(double correctedFlowKgPerS, double correctedSpeedRpm)
    {
        var (lo, hi, f) = Bracket(correctedSpeedRpm);
        double a = InterpolateLine(lo, correctedFlowKgPerS, p => p.IsentropicEfficiency);
        if (ReferenceEquals(lo, hi)) return a;
        return a + f * (InterpolateLine(hi, correctedFlowKgPerS, p => p.IsentropicEfficiency) - a);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string ToCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# manufacturer: {Metadata.Manufacturer}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# model: {Metadata.Model}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# source: {Metadata.Source}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# referenceDate: {Metadata.ReferenceDate}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# dataKind: {Metadata.DataKind}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# referencePressurePa: {Metadata.ReferencePressurePa:G17}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"# referenceTemperatureK: {Metadata.ReferenceTemperatureK:G17}");
        if (Metadata.UncertaintyNote is not null)
            sb.AppendLine(CultureInfo.InvariantCulture, $"# uncertainty: {Metadata.UncertaintyNote}");
        sb.AppendLine("correctedSpeedRpm,correctedFlowKgPerS,pressureRatio,isentropicEfficiency");
        foreach (var line in Lines)
            foreach (var p in line.Points)
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"{line.CorrectedSpeedRpm:G17},{p.CorrectedFlowKgPerS:G17},{p.PressureRatio:G17},{p.IsentropicEfficiency:G17}");
        return sb.ToString();
    }

    public static CompressorMap FromCsv(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Mapa CSV vacío.");
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<(double Speed, double Flow, double Pr, double Eta)>();
        bool headerSeen = false;
        foreach (string rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                string body = line[1..].Trim();
                int colon = body.IndexOf(':');
                if (colon > 0) meta[body[..colon].Trim()] = body[(colon + 1)..].Trim();
                continue;
            }
            var parts = line.Split(',');
            if (!headerSeen && parts.Any(p => !double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
            {
                if (!string.Equals(parts[0].Trim(), "correctedSpeedRpm", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Cabecera CSV del mapa no reconocida: se espera correctedSpeedRpm,correctedFlowKgPerS,pressureRatio,isentropicEfficiency.");
                headerSeen = true;
                continue;
            }
            if (parts.Length != 4 || parts.Any(p => !double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
                throw new ArgumentException($"Fila de mapa inválida: {line}");
            rows.Add((double.Parse(parts[0], CultureInfo.InvariantCulture), double.Parse(parts[1], CultureInfo.InvariantCulture),
                double.Parse(parts[2], CultureInfo.InvariantCulture), double.Parse(parts[3], CultureInfo.InvariantCulture)));
        }
        if (rows.Count == 0) throw new ArgumentException("El CSV del mapa no contiene filas de datos.");
        string Required(string key) => meta.TryGetValue(key, out var v) ? v : throw new ArgumentException($"Falta metadato #{key} en el CSV del mapa.");
        double MetaDouble(string key, double fallback) => meta.TryGetValue(key, out var v) &&
            double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : fallback;
        var metadata = new CompressorMapMetadata(Required("manufacturer"), Required("model"), Required("source"),
            Required("referenceDate"),
            Enum.TryParse<CompressorMapDataKind>(meta.GetValueOrDefault("dataKind", "Estimated"), true, out var kind)
                ? kind : CompressorMapDataKind.Estimated,
            MetaDouble("referencePressurePa", 101325), MetaDouble("referenceTemperatureK", 288.15),
            meta.GetValueOrDefault("uncertainty"));
        var lines = rows.GroupBy(r => r.Speed).OrderBy(g => g.Key)
            .Select(g => new CompressorSpeedLine(g.Key,
                g.OrderBy(r => r.Flow).Select(r => new CompressorMapPoint(r.Flow, r.Pr, r.Eta)).ToArray())).ToArray();
        var map = new CompressorMap(metadata, lines);
        map.Validate();
        return map;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
    public static CompressorMap FromJson(string json)
    {
        var map = JsonSerializer.Deserialize<CompressorMap>(json, JsonOptions)
            ?? throw new ArgumentException("JSON de mapa inválido.");
        map.Validate();
        return map;
    }
}

/// <summary>
/// Analytic synthetic map family for numerical tests and Desktop demonstration.
/// Explicitly labelled Synthetic in its metadata; it is NOT manufacturer data and must
/// never be presented as measured. PR falls monotonically from surge to choke on each line
/// and efficiency peaks mid-line, mimicking the stable branch shape of published maps.
/// </summary>
public static class SyntheticCompressorMap
{
    public static CompressorMap Generate(double maximumCorrectedSpeedRpm = 120000, double designCorrectedFlowKgPerS = .18,
        double designPressureRatio = 2.2, double peakEfficiency = .74)
    {
        if (!(maximumCorrectedSpeedRpm > 20000 && designCorrectedFlowKgPerS > 0 &&
              designPressureRatio > 1.2 && designPressureRatio < 6 && peakEfficiency is > .4 and <= .9))
            throw new ArgumentException("Parámetros del mapa sintético fuera de rango.");
        double[] fractions = [.35, .5, .65, .8, .9, 1];
        var lines = new List<CompressorSpeedLine>();
        foreach (double s in fractions)
        {
            double speed = maximumCorrectedSpeedRpm * s;
            double fMax = designCorrectedFlowKgPerS * s * 1.18;
            double fMin = designCorrectedFlowKgPerS * s * .42;
            double prSurge = 1 + (designPressureRatio - 1) * s * s * 1.10;
            double prChoke = 1 + (designPressureRatio - 1) * s * s * .52;
            double fOpt = fMin + .45 * (fMax - fMin);
            double etaPeak = peakEfficiency * (.72 + .28 * s);
            var points = new List<CompressorMapPoint>();
            for (int i = 0; i < 7; i++)
            {
                double f = (double)i / 6;
                double flow = fMin + f * (fMax - fMin);
                double pr = prChoke + (prSurge - prChoke) * Math.Pow(1 - f, .7);
                double eta = Math.Clamp(etaPeak - .30 * Math.Pow((flow - fOpt) / (.55 * (fMax - fMin)), 2), .35, .95);
                points.Add(new(flow, pr, eta));
            }
            lines.Add(new(speed, points));
        }
        var map = new CompressorMap(new CompressorMapMetadata("Sintético (generador Dino2)", "genérico-analítico",
            "Generador analítico sintético Dino2 1.5 — NO es un mapa de fabricante", "2026",
            CompressorMapDataKind.Synthetic, 101325, 288.15,
            "Forma analítica plausible para pruebas numéricas; incertidumbre no aplicable (sin datos medidos)."),
            lines);
        map.Validate();
        return map;
    }
}

/// <summary>
/// Map-based centrifugal evaluation. Given inlet state, shaft speed and the discharge
/// pressure imposed by the downstream volume, the corrected operating point is resolved
/// by bisection on the stable branch. Outside the map the flow is clamped to the nearest
/// edge and the status is reported (Surge/Choke/Overspeed/OutsideMap) — never extrapolated.
/// Turbine-shaft driving (Dino2 1.6) reuses this solver unchanged: only the shaft-speed
/// source changes, which is why speed is an explicit input here.
/// </summary>
public sealed class CentrifugalCompressorModel(CompressorMap map, double mechanicalEfficiency, double? maximumShaftSpeedRpm = null)
{
    public CompressorMap Map { get; } = map ?? throw new ArgumentException("Se requiere un mapa de compresor para el modelo centrífugo.");
    public double MechanicalEfficiency { get; } = mechanicalEfficiency;
    public double? MaximumShaftSpeedRpm { get; } = maximumShaftSpeedRpm;

    public CompressorEvaluation Evaluate(CompressorInlet inlet, double shaftSpeedRpm, double dischargePressurePa)
    {
        Map.Validate();
        if (!(MechanicalEfficiency > .5 && MechanicalEfficiency <= 1))
            throw new ArgumentException("Rendimiento mecánico centrífugo fuera de (0.5, 1].");
        inlet.Validate();
        if (!(shaftSpeedRpm >= 0 && double.IsFinite(shaftSpeedRpm)) || !(dischargePressurePa > 0))
            throw new ArgumentException("Régimen del eje o presión de descarga inválidos.");
        double tRef = Map.Metadata.ReferenceTemperatureK, pRef = Map.Metadata.ReferencePressurePa;
        double nCorr = shaftSpeedRpm * Math.Sqrt(tRef / inlet.TemperatureK);
        double targetPr = inlet.PressureRatioTo(dischargePressurePa);
        var (fMin, fMax) = Map.FlowBracket(nCorr);
        double prAtMin = Map.PressureRatioAt(fMin, nCorr);
        double prAtMax = Map.PressureRatioAt(fMax, nCorr);
        CompressorDomainStatus status;
        string? detail;
        double flowCorr;
        bool speedOutside = nCorr < Map.MinimumSpeedRpm || nCorr > Map.MaximumSpeedRpm;
        bool overspeed = (MaximumShaftSpeedRpm is { } max && shaftSpeedRpm > max) || nCorr > Map.MaximumSpeedRpm * 1.000001;
        if (targetPr >= prAtMin) { flowCorr = fMin; status = CompressorDomainStatus.Surge; detail = "Punto bajo el límite de surge del mapa (caudal corregido mínimo): caudal fijado en el borde, sin extrapolar."; }
        else if (targetPr <= prAtMax) { flowCorr = fMax; status = CompressorDomainStatus.Choke; detail = "Punto más allá del choke del mapa (caudal corregido máximo): caudal fijado en el borde, sin extrapolar."; }
        else
        {
            double lo = fMin, hi = fMax;
            for (int i = 0; i < 60; i++)
            {
                double mid = .5 * (lo + hi);
                if (Map.PressureRatioAt(mid, nCorr) > targetPr) lo = mid; else hi = mid;
            }
            flowCorr = .5 * (lo + hi);
            status = CompressorDomainStatus.Inside;
            detail = null;
        }
        if (overspeed && status == CompressorDomainStatus.Inside)
        {
            status = CompressorDomainStatus.Overspeed;
            detail = "Velocidad corregida o de eje por encima del límite del mapa/declarado.";
        }
        else if (speedOutside && status == CompressorDomainStatus.Inside)
        {
            status = CompressorDomainStatus.OutsideMap;
            detail = "Velocidad corregida fuera del rango de líneas del mapa: interpolación limitada a la línea extrema.";
        }
        double mdot = flowCorr * (inlet.PressurePa / pRef) / Math.Sqrt(inlet.TemperatureK / tRef);
        double etaIs = Math.Clamp(Map.EfficiencyAt(flowCorr, nCorr), .05, 1);
        double gamma = inlet.Gamma, cp = inlet.HeatCapacityJPerKgK;
        double achievedPr = Map.PressureRatioAt(flowCorr, nCorr);
        double specificWorkIsentropic = cp * inlet.TemperatureK * (Math.Pow(Math.Max(achievedPr, 1), (gamma - 1) / gamma) - 1);
        double specificWork = etaIs > 0 ? specificWorkIsentropic / etaIs : 0;
        double gasPower = mdot * specificWork;
        double shaftPower = gasPower / MechanicalEfficiency;
        double t2 = inlet.TemperatureK + specificWork / cp;
        return new(mdot, achievedPr, t2, specificWork, gasPower, shaftPower, shaftPower - gasPower, etaIs, null,
            flowCorr, nCorr, status, detail);
    }
}
