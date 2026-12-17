using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dino2.Core.Supercharging;

public enum TurbineMapDataKind { Measured, Digitized, Estimated, Synthetic }
public enum TurbineMapOutletConvention { StaticPressure, TotalPressure }
public enum TurbineMapDomainStatus { Inside, OutsideSpeed, OutsideExpansionRatio, OutsideCoverage }

public sealed record TurbineMapMetadata(string Manufacturer, string Model, string Source, string ReferenceDate,
    TurbineMapDataKind DataKind, double ReferencePressurePa, double ReferenceTemperatureK,
    TurbineMapOutletConvention OutletConvention, string? UncertaintyNote);
public sealed record TurbineMapPoint(double ExpansionRatio, double CorrectedMassFlowKgPerS,
    double IsentropicEfficiency);
public sealed record TurbineSpeedLine(double CorrectedSpeedRpm, IReadOnlyList<TurbineMapPoint> Points);
public sealed record TurbineMapEvaluation(double CorrectedSpeedRpm, double CorrectedMassFlowKgPerS,
    double? MassFlowKgPerS, double? IsentropicEfficiency, TurbineMapDomainStatus DomainStatus,
    string? Detail);

/// <summary>
/// Stationary turbine map with explicit inlet-total/outlet-pressure convention. Corrected
/// flow = mdot*sqrt(Tin/Tref)/(Pin/Pref), corrected speed = N/sqrt(Tin/Tref). No extrapolation.
/// </summary>
public sealed class TurbineMap
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true
    };
    [JsonInclude]
    public TurbineMapMetadata Metadata { get; private init; }
    public IReadOnlyList<TurbineSpeedLine> Lines { get; }

    public TurbineMap(TurbineMapMetadata metadata, IReadOnlyList<TurbineSpeedLine> lines)
    {
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        Lines = lines ?? throw new ArgumentNullException(nameof(lines));
        Validate();
    }

    public double MinimumCorrectedSpeedRpm => Lines[0].CorrectedSpeedRpm;
    public double MaximumCorrectedSpeedRpm => Lines[^1].CorrectedSpeedRpm;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Metadata.Manufacturer) || string.IsNullOrWhiteSpace(Metadata.Model) ||
            string.IsNullOrWhiteSpace(Metadata.Source) || string.IsNullOrWhiteSpace(Metadata.ReferenceDate) ||
            !(Metadata.ReferencePressurePa > 0 && double.IsFinite(Metadata.ReferencePressurePa)) ||
            !(Metadata.ReferenceTemperatureK > 0 && double.IsFinite(Metadata.ReferenceTemperatureK)) ||
            !Enum.IsDefined(Metadata.DataKind) || !Enum.IsDefined(Metadata.OutletConvention))
            throw new ArgumentException("Metadatos del mapa de turbina incompletos o inválidos.");
        if (Lines.Count < 2) throw new ArgumentException("El mapa de turbina requiere al menos dos líneas de régimen corregido.");
        double priorSpeed = 0;
        foreach (var line in Lines)
        {
            if (!(line.CorrectedSpeedRpm > priorSpeed && double.IsFinite(line.CorrectedSpeedRpm)))
                throw new ArgumentException("Los regímenes corregidos del mapa deben ser positivos y estrictamente crecientes.");
            priorSpeed = line.CorrectedSpeedRpm;
            if (line.Points is null || line.Points.Count < 2)
                throw new ArgumentException("Cada línea de turbina requiere al menos dos puntos.");
            double priorRatio = 1, priorFlow = -1;
            foreach (var point in line.Points)
            {
                if (!(point.ExpansionRatio > priorRatio && double.IsFinite(point.ExpansionRatio)) ||
                    !(point.CorrectedMassFlowKgPerS >= priorFlow && double.IsFinite(point.CorrectedMassFlowKgPerS)) ||
                    !(point.IsentropicEfficiency > 0 && point.IsentropicEfficiency <= 1 && double.IsFinite(point.IsentropicEfficiency)))
                    throw new ArgumentException("Puntos de turbina inválidos: Π debe crecer, flujo corregido no decrecer y η debe pertenecer a (0,1].");
                priorRatio = point.ExpansionRatio;
                priorFlow = point.CorrectedMassFlowKgPerS;
            }
        }
    }

    public TurbineMapEvaluation Evaluate(TurbineInlet inlet, double shaftSpeedRpm, double outletPressurePa)
    {
        Validate();
        inlet.Validate();
        if (!(shaftSpeedRpm >= 0 && double.IsFinite(shaftSpeedRpm)) ||
            !(outletPressurePa > 0 && double.IsFinite(outletPressurePa)))
            throw new ArgumentException("Régimen o presión de salida inválidos para el mapa de turbina.");
        double ratio = inlet.TotalPressurePa / outletPressurePa;
        double correctedSpeed = shaftSpeedRpm * Math.Sqrt(Metadata.ReferenceTemperatureK / inlet.TotalTemperatureK);
        if (correctedSpeed < MinimumCorrectedSpeedRpm || correctedSpeed > MaximumCorrectedSpeedRpm)
            return Outside(correctedSpeed, TurbineMapDomainStatus.OutsideSpeed);
        int hi = FirstSpeedAtOrAbove(correctedSpeed), lo = Math.Max(0, hi - 1);
        if (correctedSpeed == Lines[hi].CorrectedSpeedRpm) lo = hi;
        if (ratio < Lines[lo].Points[0].ExpansionRatio || ratio > Lines[lo].Points[^1].ExpansionRatio ||
            ratio < Lines[hi].Points[0].ExpansionRatio || ratio > Lines[hi].Points[^1].ExpansionRatio)
            return Outside(correctedSpeed, TurbineMapDomainStatus.OutsideExpansionRatio);
        var lower = InterpolateLine(Lines[lo], ratio);
        var upper = lo == hi ? lower : InterpolateLine(Lines[hi], ratio);
        double fraction = lo == hi ? 0 : (correctedSpeed - Lines[lo].CorrectedSpeedRpm) /
            (Lines[hi].CorrectedSpeedRpm - Lines[lo].CorrectedSpeedRpm);
        double flowCorr = lower.Flow + fraction * (upper.Flow - lower.Flow);
        double eta = lower.Efficiency + fraction * (upper.Efficiency - lower.Efficiency);
        double actualFlow = flowCorr * (inlet.TotalPressurePa / Metadata.ReferencePressurePa) /
            Math.Sqrt(inlet.TotalTemperatureK / Metadata.ReferenceTemperatureK);
        return new(correctedSpeed, flowCorr, actualFlow, eta, TurbineMapDomainStatus.Inside, null);
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
    public static TurbineMap FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        var metadata = document.RootElement.GetProperty("metadata").Deserialize<TurbineMapMetadata>(JsonOptions)
            ?? throw new ArgumentException("Metadatos JSON del mapa de turbina ausentes.");
        var lines = document.RootElement.GetProperty("lines").Deserialize<TurbineSpeedLine[]>(JsonOptions)
            ?? throw new ArgumentException("Líneas JSON del mapa de turbina ausentes.");
        return new TurbineMap(metadata, lines);
    }

    public static TurbineMap FromCsv(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("CSV de mapa de turbina vacío.");
        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<(double Speed, TurbineMapPoint Point)>();
        bool headerSeen = false;
        foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith('#'))
            {
                string entry = line[1..].Trim();
                int colon = entry.IndexOf(':');
                if (colon > 0) metadata[entry[..colon].Trim()] = entry[(colon + 1)..].Trim();
                continue;
            }
            string[] fields = line.Split(',');
            if (!headerSeen && fields.Any(f => !double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
            {
                if (!string.Equals(line, "correctedSpeedRpm,expansionRatio,correctedMassFlowKgPerS,isentropicEfficiency", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Cabecera CSV de turbina no reconocida.");
                headerSeen = true;
                continue;
            }
            if (fields.Length != 4 || fields.Any(f => !double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
                throw new ArgumentException($"Fila CSV de turbina inválida: {line}");
            rows.Add((double.Parse(fields[0], CultureInfo.InvariantCulture), new(
                double.Parse(fields[1], CultureInfo.InvariantCulture), double.Parse(fields[2], CultureInfo.InvariantCulture),
                double.Parse(fields[3], CultureInfo.InvariantCulture))));
        }
        string Required(string key) => metadata.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value : throw new ArgumentException($"Falta metadato #{key} en el CSV de turbina.");
        double Number(string key) => double.TryParse(Required(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value : throw new ArgumentException($"Metadato #{key} debe ser numérico en SI.");
        if (!Enum.TryParse(Required("dataKind"), true, out TurbineMapDataKind kind) ||
            !Enum.TryParse(Required("outletConvention"), true, out TurbineMapOutletConvention convention))
            throw new ArgumentException("dataKind o outletConvention inválido en mapa de turbina.");
        if (rows.Count == 0) throw new ArgumentException("El CSV de turbina no contiene filas.");
        var lines = rows.GroupBy(r => r.Speed).OrderBy(g => g.Key).Select(group => new TurbineSpeedLine(
            group.Key, group.Select(r => r.Point).OrderBy(point => point.ExpansionRatio).ToArray())).ToArray();
        return new(new(Required("manufacturer"), Required("model"), Required("source"), Required("referenceDate"),
            kind, Number("referencePressurePa"), Number("referenceTemperatureK"), convention,
            metadata.GetValueOrDefault("uncertainty")), lines);
    }

    public string ToCsv()
    {
        Validate();
        var text = new System.Text.StringBuilder();
        text.AppendLine($"# manufacturer: {Metadata.Manufacturer}");
        text.AppendLine($"# model: {Metadata.Model}");
        text.AppendLine($"# source: {Metadata.Source}");
        text.AppendLine($"# referenceDate: {Metadata.ReferenceDate}");
        text.AppendLine($"# dataKind: {Metadata.DataKind}");
        text.AppendLine($"# referencePressurePa: {Metadata.ReferencePressurePa.ToString("G17", CultureInfo.InvariantCulture)}");
        text.AppendLine($"# referenceTemperatureK: {Metadata.ReferenceTemperatureK.ToString("G17", CultureInfo.InvariantCulture)}");
        text.AppendLine($"# outletConvention: {Metadata.OutletConvention}");
        text.AppendLine($"# uncertainty: {Metadata.UncertaintyNote ?? "not stated"}");
        text.AppendLine("correctedSpeedRpm,expansionRatio,correctedMassFlowKgPerS,isentropicEfficiency");
        foreach (var line in Lines)
            foreach (var point in line.Points)
                text.AppendLine(CultureInfo.InvariantCulture,
                    $"{line.CorrectedSpeedRpm:G17},{point.ExpansionRatio:G17},{point.CorrectedMassFlowKgPerS:G17},{point.IsentropicEfficiency:G17}");
        return text.ToString();
    }

    private int FirstSpeedAtOrAbove(double speed)
    {
        for (int i = 0; i < Lines.Count; i++) if (Lines[i].CorrectedSpeedRpm >= speed) return i;
        return Lines.Count - 1;
    }

    private static (double Flow, double Efficiency) InterpolateLine(TurbineSpeedLine line, double ratio)
    {
        int hi = 0;
        while (hi < line.Points.Count && line.Points[hi].ExpansionRatio < ratio) hi++;
        if (hi == 0) hi = 1;
        int lo = hi - 1;
        double f = (ratio - line.Points[lo].ExpansionRatio) /
            (line.Points[hi].ExpansionRatio - line.Points[lo].ExpansionRatio);
        return (Lerp(line.Points[lo].CorrectedMassFlowKgPerS, line.Points[hi].CorrectedMassFlowKgPerS, f),
            Lerp(line.Points[lo].IsentropicEfficiency, line.Points[hi].IsentropicEfficiency, f));
    }

    private TurbineMapEvaluation Outside(double speed, TurbineMapDomainStatus status) =>
        new(speed, double.NaN, null, null, status, "Estado fuera de cobertura del mapa de turbina; no se extrapoló.");
    private static double Lerp(double a, double b, double f) => a + f * (b - a);
}
