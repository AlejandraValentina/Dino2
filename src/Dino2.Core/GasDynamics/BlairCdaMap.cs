using System.Text.Json.Serialization;

namespace Dino2.Core.GasDynamics;

/// <summary>What to do outside the measured (k, P) hull. Throw is the default: no silent extrapolation.</summary>
public enum BlairCdaOutsidePolicy { Throw, Plateau }

public sealed record BlairCdaMetadata(string Direction, string Source, string DataKind, string DataSha256)
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public BlairCdaOutsidePolicy OutsidePolicy { get; init; } = BlairCdaOutsidePolicy.Throw;
}

public readonly record struct BlairCdaPoint(double PressureRatioP, double Cda);

/// <summary>One measured station of Blair App. A2.3: Cda(P) at a fixed geometric area ratio k = At/Ap.</summary>
public sealed record BlairCdaCurve(double K, IReadOnlyList<BlairCdaPoint> Points);

public readonly record struct BlairCdaResult(double Cda, bool OutsideMeasuredDomain);

/// <summary>
/// Blair 1996 Appendix A2.3 "actual" discharge coefficient map: Cda = Aeff/At as a function of
/// geometric area ratio k=At/Ap and pressure ratio P=p_cylinder/p_pipe (static), per flow direction.
/// This is an area-ratio contract (GPB Eq. 2.16.8 place), not the ports-v4 mass-ratio (Cdis-like)
/// contract of DischargeMap: the solver prescribes Aeff = Cda·At and iterates because P depends on
/// the solution. Interpolation is bilinear in (curve P, then k) inside the measured hull only;
/// Plateau is an explicit opt-in that holds the nearest measured value and flags it in the result.
/// </summary>
public sealed class BlairCdaMap
{
    public const string CdaModel = "blair-a23-cda-area-v1";
    private readonly BlairCdaCurve[] curves;

    [JsonInclude]
    public BlairCdaMetadata Metadata { get; init; }
    [JsonInclude]
    public IReadOnlyList<BlairCdaCurve> Curves { get; init; }

    public BlairCdaMap(BlairCdaMetadata metadata, IReadOnlyList<BlairCdaCurve> curves)
    {
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        if (string.IsNullOrWhiteSpace(metadata.Source) || string.IsNullOrWhiteSpace(metadata.DataKind) ||
            metadata.DataSha256 is not { Length: 64 } hash || hash.Any(ch => !Uri.IsHexDigit(ch)) ||
            !Enum.IsDefined(metadata.OutsidePolicy))
            throw new ArgumentException("El mapa Cda de Blair requiere fuente, clase de datos y SHA-256 del origen.", nameof(metadata));
        if (!new[] { "forward", "reverse" }.Contains(metadata.Direction, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("El mapa Cda de Blair debe declarar sentido forward o reverse.", nameof(metadata));
        var rows = curves?.ToArray() ?? throw new ArgumentNullException(nameof(curves));
        if (rows.Length < 2)
            throw new ArgumentException("El mapa Cda requiere al menos dos curvas k medidas.", nameof(curves));
        foreach (var curve in rows)
        {
            if (curve is null || !double.IsFinite(curve.K) || curve.K is <= 0 or > 2 ||
                curve.Points is not { Count: >= 3 } points ||
                points.Any(p => !double.IsFinite(p.PressureRatioP + p.Cda) || p.PressureRatioP <= 0 || p.Cda is <= 0 or > 1) ||
                points.Zip(points.Skip(1)).Any(p => p.Second.PressureRatioP <= p.First.PressureRatioP))
                throw new ArgumentException("Cada curva Cda requiere k en (0,2] y al menos 3 puntos con P creciente y Cda en (0,1].", nameof(curves));
        }
        if (rows.Select(c => c.K).Distinct().Count() != rows.Length)
            throw new ArgumentException("Las curvas Cda deben tener valores k distintos.", nameof(curves));
        this.curves = rows.OrderBy(c => c.K).ToArray();
        Curves = Array.AsReadOnly(this.curves);
    }

    public bool DirectionIs(string direction) =>
        string.Equals(Metadata.Direction, direction, StringComparison.OrdinalIgnoreCase);

    public BlairCdaResult Evaluate(double k, double pressureRatioP)
    {
        if (!double.IsFinite(k) || !double.IsFinite(pressureRatioP) || k <= 0 || pressureRatioP <= 0)
            throw new ArgumentOutOfRangeException(nameof(k), "Consulta Cda no finita o no positiva.");
        bool plateau = Metadata.OutsidePolicy == BlairCdaOutsidePolicy.Plateau;
        bool outside = false;
        double kk = k;
        if (kk < curves[0].K || kk > curves[^1].K)
        {
            if (!plateau)
                throw new ArgumentOutOfRangeException(nameof(k), k,
                    $"Consulta Cda fuera del casco medido k∈[{curves[0].K:R},{curves[^1].K:R}]; no se extrapola.");
            outside = true;
            kk = Math.Clamp(kk, curves[0].K, curves[^1].K);
        }
        int i = 0;
        while (i < curves.Length - 2 && kk > curves[i + 1].K) i++;
        bool exactLow = kk == curves[i].K;
        double low = CurveValue(curves[i], pressureRatioP, plateau, ref outside);
        if (exactLow || i + 1 >= curves.Length) return new(low, outside);
        double high = CurveValue(curves[i + 1], pressureRatioP, plateau, ref outside);
        if (kk == curves[i + 1].K) return new(high, outside);
        double fraction = (kk - curves[i].K) / (curves[i + 1].K - curves[i].K);
        return new(low + fraction * (high - low), outside);
    }

    private double CurveValue(BlairCdaCurve curve, double pressureRatioP, bool plateau, ref bool outside)
    {
        var points = curve.Points;
        if (pressureRatioP < points[0].PressureRatioP || pressureRatioP > points[^1].PressureRatioP)
        {
            if (!plateau)
                throw new ArgumentOutOfRangeException(nameof(pressureRatioP), pressureRatioP,
                    $"Consulta Cda fuera del casco medido P∈[{points[0].PressureRatioP:R},{points[^1].PressureRatioP:R}] para k={curve.K:R}; no se extrapola.");
            outside = true;
            return pressureRatioP < points[0].PressureRatioP ? points[0].Cda : points[^1].Cda;
        }
        int j = 0;
        while (j < points.Count - 2 && pressureRatioP > points[j + 1].PressureRatioP) j++;
        var a = points[j];
        var b = points[j + 1];
        if (pressureRatioP == a.PressureRatioP) return a.Cda;
        if (pressureRatioP == b.PressureRatioP) return b.Cda;
        double fraction = (pressureRatioP - a.PressureRatioP) / (b.PressureRatioP - a.PressureRatioP);
        return a.Cda + fraction * (b.Cda - a.Cda);
    }

    public bool Equals(BlairCdaMap? other) => other is not null && Metadata == other.Metadata &&
        Curves.Count == other.Curves.Count &&
        Curves.Zip(other.Curves).All(pair => pair.First.K == pair.Second.K && pair.First.Points.SequenceEqual(pair.Second.Points));

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Metadata);
        foreach (var curve in Curves)
        {
            hash.Add(curve.K);
            foreach (var point in curve.Points) hash.Add(point);
        }
        return hash.ToHashCode();
    }
}
