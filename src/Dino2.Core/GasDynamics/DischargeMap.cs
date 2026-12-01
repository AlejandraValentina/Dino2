using System.Text.Json.Serialization;

namespace Dino2.Core.GasDynamics;

/// <summary>Measured mass-discharge coefficient map. Coefficients are relative to the declared
/// reference area and the isentropic, ideal-gas nozzle mass flux evaluated from upstream stagnation state.</summary>
public sealed record DischargeMapMetadata(
    string ReferenceArea,
    string PressureConvention,
    string Direction,
    string Units,
    string Source,
    string CompatibleModel,
    string DataKind)
{
    public string DataSha256 { get; init; } = "";
    /// <summary>Observed fraction of the reported face/direction grid; domain coverage is not solver acceptance.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ObservedCoverageFraction { get; init; }
    /// <summary>Traceable ordered node standard uncertainties and full covariance, serialized without discarding correlations.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NodeDiagnosticsJson { get; init; }
}

public readonly record struct DischargeMapPoint(double Opening, double PressureRatio, double Cd);

/// <summary>
/// Rectangular, strictly increasing opening × downstream/upstream pressure-ratio grid.
/// Bilinear interpolation is bounded by tabulated points; extrapolation is always rejected.
/// Opening is a caller-defined normalized geometric opening (typically lift/maximum lift).
/// </summary>
public sealed class DischargeMap
{
    public const string EquivalentCapacityModel = "ports-v4-equivalent-capacity-v1";
    public const string PrescribedAreaModel = "ports-v4-prescribed-area-v1";
    public const string WallPressureConvention = "lower_to_higher_closed_wall_and_reservoir_pressure";
    public const string NozzlePressureConvention = "upstream_stagnation_to_downstream_static";
    private readonly double[] openings, ratios, values;
    internal ReadOnlySpan<double> PressureRatios => ratios;
    [JsonInclude]
    public DischargeMapMetadata Metadata { get; init; }
    [JsonInclude]
    public IReadOnlyList<DischargeMapPoint> Points { get; init; }

    public DischargeMap(DischargeMapMetadata metadata, IReadOnlyList<DischargeMapPoint> points)
    {
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        if (string.IsNullOrWhiteSpace(metadata.ReferenceArea) || string.IsNullOrWhiteSpace(metadata.PressureConvention) ||
            string.IsNullOrWhiteSpace(metadata.Direction) || string.IsNullOrWhiteSpace(metadata.Units) ||
            string.IsNullOrWhiteSpace(metadata.Source) || string.IsNullOrWhiteSpace(metadata.CompatibleModel) ||
            string.IsNullOrWhiteSpace(metadata.DataKind))
            throw new ArgumentException("El mapa Cd requiere metadatos de área, presión, sentido, unidades, fuente, modelo y clase de datos.", nameof(metadata));
        if (!new[] { "forward", "reverse", "both" }.Contains(metadata.Direction, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Direction debe ser forward, reverse o both.", nameof(metadata));
        var rows = points?.ToArray() ?? throw new ArgumentNullException(nameof(points));
        Points = Array.AsReadOnly(rows);
        if (rows.Length < 4 || rows.Any(p => !double.IsFinite(p.Opening) || !double.IsFinite(p.PressureRatio) ||
                !double.IsFinite(p.Cd) || p.Opening < 0 || p.PressureRatio <= 0 || p.PressureRatio > 1 || p.Cd < 0))
            throw new ArgumentException("Mapa Cd inválido: se requieren al menos 2×2 puntos finitos, apertura ≥0, 0<r≤1 y Cd≥0.", nameof(points));
        openings = rows.Select(p => p.Opening).Distinct().Order().ToArray();
        ratios = rows.Select(p => p.PressureRatio).Distinct().Order().ToArray();
        if (openings.Length < 2 || ratios.Length < 2 || rows.Length != openings.Length * ratios.Length)
            throw new ArgumentException("El mapa Cd debe cubrir una grilla rectangular completa.", nameof(points));
        values = new double[rows.Length];
        var occupied = new HashSet<(double Opening, double Ratio)>();
        foreach (var p in rows)
        {
            if (!occupied.Add((p.Opening, p.PressureRatio)))
                throw new ArgumentException("El mapa Cd contiene coordenadas duplicadas.", nameof(points));
            int i = Array.BinarySearch(openings, p.Opening), j = Array.BinarySearch(ratios, p.PressureRatio);
            values[i * ratios.Length + j] = p.Cd;
        }
        if (string.Equals(Metadata.CompatibleModel, PrescribedAreaModel, StringComparison.OrdinalIgnoreCase) &&
            (rows.Any(p => p.Cd > 1 || p.Opening > 1) ||
             !string.Equals(Metadata.PressureConvention, WallPressureConvention, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("El mapa de área prescrita requiere fracciones de área y apertura en [0,1] y la presión de pared cerrada.", nameof(points));
        if (openings.Zip(openings.Skip(1)).Any(p => p.Second <= p.First) ||
            ratios.Zip(ratios.Skip(1)).Any(p => p.Second <= p.First))
            throw new ArgumentException("Ejes del mapa Cd no estrictamente crecientes.", nameof(points));
    }

    public bool SupportsPortContract(string referenceArea) =>
        string.Equals(Metadata.ReferenceArea, referenceArea, StringComparison.OrdinalIgnoreCase) &&
        (string.Equals(Metadata.CompatibleModel, EquivalentCapacityModel, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Metadata.PressureConvention, NozzlePressureConvention, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(Metadata.CompatibleModel, PrescribedAreaModel, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Metadata.PressureConvention, WallPressureConvention, StringComparison.OrdinalIgnoreCase));

    public bool Equals(DischargeMap? other) => other is not null && Metadata == other.Metadata && Points.SequenceEqual(other.Points);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Metadata);
        foreach (var point in Points) hash.Add(point);
        return hash.ToHashCode();
    }

    public double Evaluate(double opening, double downstreamToUpstreamPressureRatio)
    {
        if (!double.IsFinite(opening) || !double.IsFinite(downstreamToUpstreamPressureRatio))
            throw new ArgumentOutOfRangeException(nameof(opening), "Consulta Cd no finita.");
        int i = Bracket(openings, opening, nameof(opening));
        int j = Bracket(ratios, downstreamToUpstreamPressureRatio, nameof(downstreamToUpstreamPressureRatio));
        double fx = (opening - openings[i]) / (openings[i + 1] - openings[i]);
        double fy = (downstreamToUpstreamPressureRatio - ratios[j]) / (ratios[j + 1] - ratios[j]);
        double a = Lerp(values[i * ratios.Length + j], values[i * ratios.Length + j + 1], fy);
        double b = Lerp(values[(i + 1) * ratios.Length + j], values[(i + 1) * ratios.Length + j + 1], fy);
        return Lerp(a, b, fx);
    }

    internal (bool HasZero, bool AllZero) ZeroCoverageAtOpening(double opening)
    {
        if (opening < openings[0] || opening > openings[^1]) return (false, false);
        int i = Bracket(openings, opening, nameof(opening));
        double fraction = (opening - openings[i]) / (openings[i + 1] - openings[i]);
        bool hasZero = false, allZero = true;
        for (int j = 0; j < ratios.Length; j++)
        {
            bool zero = Lerp(values[i * ratios.Length + j], values[(i + 1) * ratios.Length + j], fraction) == 0;
            hasZero |= zero;
            allZero &= zero;
        }
        return (hasZero, allZero);
    }

    private static int Bracket(double[] axis, double value, string name)
    {
        if (value < axis[0] || value > axis[^1])
            throw new ArgumentOutOfRangeException(name, value, $"Consulta fuera del dominio [{axis[0]:R}, {axis[^1]:R}]; no se extrapola.");
        if (value == axis[^1]) return axis.Length - 2;
        int index = Array.BinarySearch(axis, value);
        return index >= 0 ? Math.Min(index, axis.Length - 2) : ~index - 1;
    }
    private static double Lerp(double a, double b, double f) => Math.Max(0, a + f * (b - a));
}
