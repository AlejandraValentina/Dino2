using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;
using Dino2.Core.Thermochemistry;
using Dino2.Core.Combustion;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Dino2.Core.TwoStroke;

public sealed record PistonPort(double RoofM, double HeightM, double WidthM, double ThroatM2, double Cd)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PortWidthPoint>? WidthProfile { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WidthProfileSource { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WidthProfileSha256 { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? DischargeMap { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? ReverseDischargeMap { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? PortsV4DischargeMap { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? PortsV4ReverseDischargeMap { get; init; }
    /// <summary>Blair A2.3 Cda area map for outflow through this port (exhaust only; see BlairCdaMap).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlairCdaMap? BlairCdaMap { get; init; }
    /// <summary>Blair A2.3 Cda area map for inflow through this port (exhaust only; see BlairCdaMap).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlairCdaMap? BlairCdaReverseMap { get; init; }

    public bool Equals(PistonPort? other) => other is not null && RoofM == other.RoofM && HeightM == other.HeightM &&
        WidthM == other.WidthM && ThroatM2 == other.ThroatM2 && Cd == other.Cd &&
        (WidthProfile is null ? other.WidthProfile is null : other.WidthProfile is not null && WidthProfile.SequenceEqual(other.WidthProfile)) &&
        WidthProfileSource == other.WidthProfileSource && WidthProfileSha256 == other.WidthProfileSha256 &&
        MapEquals(DischargeMap, other.DischargeMap) && MapEquals(ReverseDischargeMap, other.ReverseDischargeMap) &&
        MapEquals(PortsV4DischargeMap, other.PortsV4DischargeMap) &&
        MapEquals(PortsV4ReverseDischargeMap, other.PortsV4ReverseDischargeMap) &&
        (BlairCdaMap is null ? other.BlairCdaMap is null : BlairCdaMap.Equals(other.BlairCdaMap)) &&
        (BlairCdaReverseMap is null ? other.BlairCdaReverseMap is null : BlairCdaReverseMap.Equals(other.BlairCdaReverseMap));

    private static bool MapEquals(DischargeMap? a, DischargeMap? b) => a is null ? b is null : b is not null &&
        a.Metadata == b.Metadata && a.Points.SequenceEqual(b.Points);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(RoofM); hash.Add(HeightM); hash.Add(WidthM); hash.Add(ThroatM2); hash.Add(Cd);
        hash.Add(WidthProfileSource); hash.Add(WidthProfileSha256);
        if (DischargeMap is not null) { hash.Add(DischargeMap.Metadata); foreach (var point in DischargeMap.Points) hash.Add(point); }
        if (ReverseDischargeMap is not null) { hash.Add(ReverseDischargeMap.Metadata); foreach (var point in ReverseDischargeMap.Points) hash.Add(point); }
        if (PortsV4DischargeMap is not null) { hash.Add(PortsV4DischargeMap.Metadata); foreach (var point in PortsV4DischargeMap.Points) hash.Add(point); }
        if (PortsV4ReverseDischargeMap is not null) { hash.Add(PortsV4ReverseDischargeMap.Metadata); foreach (var point in PortsV4ReverseDischargeMap.Points) hash.Add(point); }
        if (BlairCdaMap is not null) hash.Add(BlairCdaMap);
        if (BlairCdaReverseMap is not null) hash.Add(BlairCdaReverseMap);
        if (WidthProfile is not null) foreach (var point in WidthProfile) hash.Add(point);
        return hash.ToHashCode();
    }

    public double GeometricOpeningArea(double pistonTravelM)
    {
        double exposed = Math.Clamp(pistonTravelM - RoofM, 0, HeightM);
        if (WidthProfile is not { } profile) return WidthM * exposed;
        double area = 0;
        for (int i = 0; i < profile.Count - 1; i++)
        {
            var a = profile[i];
            var b = profile[i + 1];
            if (exposed <= a.HeightM) break;
            double end = Math.Min(exposed, b.HeightM);
            double fraction = (end - a.HeightM) / (b.HeightM - a.HeightM);
            double widthAtEnd = a.WidthM + fraction * (b.WidthM - a.WidthM);
            area += (end - a.HeightM) * (a.WidthM + widthAtEnd) / 2;
            if (end == exposed) break;
        }
        return area;
    }

    public double MaximumGeometricAreaM2 => Math.Min(ThroatM2, GeometricOpeningArea(RoofM + HeightM));
    public double GeometricArea(double pistonTravelM) => Math.Min(ThroatM2, GeometricOpeningArea(pistonTravelM));
    public double OpeningFraction(double pistonTravelM) => MaximumGeometricAreaM2 <= 0 ? 0 :
        Math.Clamp(GeometricArea(pistonTravelM) / MaximumGeometricAreaM2, 0, 1);

    public double Area(double pistonTravelM) => Cd * GeometricArea(pistonTravelM);

    public double Area(double pistonTravelM, double pressure1Pa, double pressure2Pa, bool forward)
    {
        double geometric = GeometricArea(pistonTravelM);
        if (geometric == 0) return 0;
        if (pressure1Pa == pressure2Pa) return Cd * geometric;
        var map = forward ? DischargeMap : ReverseDischargeMap;
        if (map is null && !forward && DischargeMap is { } bidirectional &&
            string.Equals(bidirectional.Metadata.Direction, "both", StringComparison.OrdinalIgnoreCase)) map = bidirectional;
        if (map is null)
        {
            if (DischargeMap is not null || ReverseDischargeMap is not null)
                throw new ModelDomainException("El mapa Cd de lumbrera no cubre la dirección del flujo actual.");
            return Cd * geometric;
        }
        if (!string.Equals(map.Metadata.CompatibleModel, "two-stroke-0d-isentropic-nozzle", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(map.Metadata.ReferenceArea, "port_open_area", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(map.Metadata.PressureConvention, "upstream_stagnation_to_downstream_static", StringComparison.OrdinalIgnoreCase))
            throw new ModelDomainException("Convención Cd incompatible con el modelo de descarga 2T 0D.");
        if (!string.Equals(map.Metadata.Direction, "both", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(map.Metadata.Direction, forward ? "forward" : "reverse", StringComparison.OrdinalIgnoreCase))
            throw new ModelDomainException("El mapa Cd de lumbrera declara un sentido distinto al flujo actual.");
        try
        {
            return map.Evaluate(OpeningFraction(pistonTravelM), Math.Min(pressure1Pa, pressure2Pa) /
                Math.Max(pressure1Pa, pressure2Pa)) * geometric;
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new ModelDomainException($"Consulta Cd transfer fuera de cobertura; no se extrapola: {ex.Message}");
        }
    }

    public double Opening(CylinderGeometry geometry)
    {
        double low = 0, high = 180;
        for (int i = 0; i < 50; i++)
        {
            double mid = (low + high) / 2;
            if (TwoStrokeGeometry.Travel(geometry, mid) < RoofM) low = mid;
            else high = mid;
        }
        return (low + high) / 2;
    }
}

public sealed record Reed(double ThroatM2, double PerimeterM, double LimitM, double StiffnessNPerM,
    double OpeningPressurePa, double Cd)
{
    /// <summary>Optional reduced beam dynamics. Null preserves the historical quasi-static reed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReedLeaf? DynamicLeaf { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? DischargeMap { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DischargeMap? ReverseDischargeMap { get; init; }

    public bool Equals(Reed? other) => other is not null && ThroatM2 == other.ThroatM2 && PerimeterM == other.PerimeterM &&
        LimitM == other.LimitM && StiffnessNPerM == other.StiffnessNPerM && OpeningPressurePa == other.OpeningPressurePa &&
        Cd == other.Cd && DynamicLeaf == other.DynamicLeaf && MapEquals(DischargeMap, other.DischargeMap) &&
        MapEquals(ReverseDischargeMap, other.ReverseDischargeMap);

    private static bool MapEquals(DischargeMap? a, DischargeMap? b) => a is null ? b is null : b is not null && a.Equals(b);

    public override int GetHashCode() => HashCode.Combine(
        HashCode.Combine(ThroatM2, PerimeterM, LimitM, StiffnessNPerM, OpeningPressurePa, Cd, DynamicLeaf),
        DischargeMap, ReverseDischargeMap);

    public double GeometricEffectiveArea(double pressureDifference) => Math.Min(ThroatM2,
        PerimeterM * Math.Clamp((pressureDifference - OpeningPressurePa) * ThroatM2 / StiffnessNPerM, 0, LimitM));

    public double EffectiveArea(double pressureDifference) => Cd * GeometricEffectiveArea(pressureDifference);

    public double GeometricDynamicArea(double liftM) => Math.Min(ThroatM2,
        PerimeterM * Math.Clamp(liftM, 0, DynamicLeaf?.LimitM ?? LimitM));

    public double DynamicArea(double liftM) => Cd * GeometricDynamicArea(liftM);
}

/// <summary>One linear-diameter conical piece of a diffuser or rear cone, listed in flow order.</summary>
public sealed record ExpansionSegment(double LengthM, double EndDiameterM);

// Listed outward, from the cylinder to the tail. Diameter is linear within each conical section.
public sealed record ExpansionChamber(double InletDiameterM, double HeaderM, double DiffuserM, double BellyDiameterM,
    double BellyM, double ConeM, double StingerDiameterM, double StingerM, int Cells)
{
    public DuctWall? Wall { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DuctRestriction? Restriction { get; init; }
    /// <summary>Optional multi-piece diffuser in flow order (inlet to belly); null preserves the single linear cone. Segment lengths must sum to DiffuserM and the last end diameter must equal BellyDiameterM.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ExpansionSegment>? DiffuserSegments { get; init; }
    /// <summary>Optional multi-piece rear cone in flow order (belly to stinger); null preserves the single linear cone. Segment lengths must sum to ConeM and the last end diameter must equal StingerDiameterM.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ExpansionSegment>? ConeSegments { get; init; }

    public bool Equals(ExpansionChamber? other) => other is not null &&
        InletDiameterM == other.InletDiameterM && HeaderM == other.HeaderM && DiffuserM == other.DiffuserM &&
        BellyDiameterM == other.BellyDiameterM && BellyM == other.BellyM && ConeM == other.ConeM &&
        StingerDiameterM == other.StingerDiameterM && StingerM == other.StingerM && Cells == other.Cells &&
        Wall == other.Wall && Restriction == other.Restriction &&
        SegmentsEqual(DiffuserSegments, other.DiffuserSegments) && SegmentsEqual(ConeSegments, other.ConeSegments);

    private static bool SegmentsEqual(IReadOnlyList<ExpansionSegment>? a, IReadOnlyList<ExpansionSegment>? b) =>
        a is null ? b is null : b is not null && a.SequenceEqual(b);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(InletDiameterM); hash.Add(HeaderM); hash.Add(DiffuserM); hash.Add(BellyDiameterM);
        hash.Add(BellyM); hash.Add(ConeM); hash.Add(StingerDiameterM); hash.Add(StingerM); hash.Add(Cells);
        hash.Add(Wall); hash.Add(Restriction);
        if (DiffuserSegments is not null) foreach (var segment in DiffuserSegments) hash.Add(segment);
        if (ConeSegments is not null) foreach (var segment in ConeSegments) hash.Add(segment);
        return hash.ToHashCode();
    }

    public double LengthM => HeaderM + DiffuserM + BellyM + ConeM + StingerM;
    internal double[] MeshKnots()
    {
        var knots = new List<double> { 0, StingerM, StingerM + ConeM, StingerM + ConeM + BellyM, LengthM - HeaderM, LengthM };
        AddSegmentKnots(knots, ConeSegments, StingerM);
        AddSegmentKnots(knots, DiffuserSegments, StingerM + ConeM + BellyM);
        knots.Sort();
        return knots.ToArray();

        static void AddSegmentKnots(List<double> knots, IReadOnlyList<ExpansionSegment>? segments, double originFromTail)
        {
            if (segments is null) return;
            double cumulative = 0;
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                cumulative += segments[i].LengthM;
                knots.Add(originFromTail + cumulative);
            }
        }
    }
    public double DiameterFromTail(double x)
    {
        if (x <= StingerM) return StingerDiameterM;
        double s = x - StingerM;
        if (s <= ConeM) return Segmented(s, ConeSegments, BellyDiameterM, StingerDiameterM, ConeM);
        s -= ConeM;
        if (s <= BellyM) return BellyDiameterM;
        s -= BellyM;
        if (s <= DiffuserM) return Segmented(s, DiffuserSegments, InletDiameterM, BellyDiameterM, DiffuserM);
        return InletDiameterM;

        // Distance s is measured from the wide end of the piece (belly side); segments are in flow order.
        static double Segmented(double s, IReadOnlyList<ExpansionSegment>? segments, double flowStartDiameter, double flowEndDiameter, double totalLength)
        {
            if (segments is null)
                return flowEndDiameter + (flowStartDiameter - flowEndDiameter) * s / totalLength;
            double remaining = s, wideDiameter = flowEndDiameter;
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                var segment = segments[i];
                double narrowDiameter = i == 0 ? flowStartDiameter : segments[i - 1].EndDiameterM;
                if (remaining <= segment.LengthM)
                    return wideDiameter + (narrowDiameter - wideDiameter) * remaining / segment.LengthM;
                remaining -= segment.LengthM;
                wideDiameter = narrowDiameter;
            }
            return flowStartDiameter;
        }
    }
}

public static class TwoStrokeGeometry
{
    public static double Travel(CylinderGeometry geometry, double angle) =>
        (SliderCrank.At(geometry, angle).VolumeM3 - Clearance(geometry)) * geometry.StrokeM / geometry.DisplacementM3;
    public static double Clearance(CylinderGeometry geometry) => geometry.DisplacementM3 / (geometry.CompressionRatio - 1);
    public static double CrankcaseVolume(CylinderGeometry geometry, double minimum, double angle) =>
        minimum + geometry.DisplacementM3 + Clearance(geometry) - SliderCrank.At(geometry, angle).VolumeM3;
}

public sealed record TwoStrokeWiebe(double A, bool Normalize = false)
{
    public double EndFraction => -double.ExpM1(-A);
    public double Shape(double progress, double exponent) => progress <= 0 ? 0 : progress >= 1 ? 1 :
        -double.ExpM1(-A * Math.Pow(progress, exponent + 1)) / EndFraction;
    public double Phase(double fraction, double exponent) =>
        Math.Pow(-double.LogP1(-fraction * EndFraction) / A, 1 / (exponent + 1));
}

[JsonConverter(typeof(JsonStringEnumConverter<TwoStrokeCombustionCorrelation>))]
public enum TwoStrokeCombustionCorrelation
{
    Galindo2011Global
}

public sealed record TwoStrokeCombustion(double AdvanceDeg, double DelayS, double DurationS,
    double AirFuelRatio, double BurnFraction, double WiebeExponent, bool ProductEquilibrium)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RestrictedOxidationOptions? PartialOxidation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeWiebe? Wiebe { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeCombustionCorrelation? Correlation { get; init; }
    public double? DurationDeg { get; init; }
    internal double EffectiveBurnFraction => BurnFraction * (Wiebe is { Normalize: false } law ? law.EndFraction : 1);
    internal double CrankDuration(int rpm) => DurationDeg ?? 6 * rpm * DurationS;
}
public enum TwoStrokeIntegrator { Heun, RungeKutta4 }
public enum CdMapPolicy { Exploratory, Certified }
public enum TwoStrokeFrictionModel { LegacyCoefficients, Blair1996 }
public enum Blair1990ScavengingProfile { Scre, Yamaha6, Yamaha14 }

public sealed record TwoStrokeScavenging(double JetMixingTimeS)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ExhaustJetAccess { get; init; }
}

public sealed record TwoStrokeNumerics(double MaximumStepDeg, double Courant, double PeriodicTolerance,
    int MaximumCycles, DuctScheme Scheme) : IJsonOnDeserializing
{
    /// <summary>Maximum attempted angular steps per simulation, counting accepted and rejected attempts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long MaximumStepAttempts { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CdMapPolicy CdPolicy { get; init; } = CdMapPolicy.Exploratory;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RadiatingExhaust { get; init; }
    [JsonIgnore]
    public bool TraceCalibrationChannels { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RadiationFlanged { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TraceSampleStepDeg { get; init; }
    [JsonIgnore]
    public double EffectiveTraceSampleStepDeg => TraceSampleStepDeg ?? 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PressureSampleStepDeg { get; init; }
    [JsonIgnore]
    public double EffectivePressureSampleStepDeg => PressureSampleStepDeg ?? 4;
    internal bool PressureSampleDue(double previousAngleDeg, double angleDeg, bool last) =>
        previousAngleDeg != angleDeg &&
        (last || angleDeg - previousAngleDeg >= EffectivePressureSampleStepDeg - 1e-9);
    [JsonIgnore]
    public long EffectiveMaximumStepAttempts => MaximumStepAttempts == 0 ? 2_000_000 : MaximumStepAttempts;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ResearchHighSpeed { get; init; }
    private ExteriorBoundary exterior = ExteriorBoundary.PressureReservoir;
    public ExteriorBoundary Exterior { get => exterior; init => exterior = value; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ExteriorBoundary? IntakeMouth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ExteriorBoundary? ExhaustMouth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? IntakeEntranceAreaRatio { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustEntranceAreaRatio { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RadialMouthOptions? IntakeRadialMouth { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RadialMouthOptions? ExhaustRadialMouth { get; init; }
    [JsonIgnore]
    public ExteriorBoundary IntakeMouthBoundary => IntakeMouth ?? Exterior;
    [JsonIgnore]
    public ExteriorBoundary ExhaustMouthBoundary => ExhaustMouth ?? Exterior;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public TwoStrokeIntegrator Integrator { get; init; } = TwoStrokeIntegrator.Heun;
    void IJsonOnDeserializing.OnDeserializing() => exterior = ExteriorBoundary.UnspecifiedLegacy;
    public string? BoundaryNotice() => IntakeRadialMouth is not null || ExhaustRadialMouth is not null
        ? "Exterior radial cuasi-1D experimental. Requiere contraste para la boca real."
        : IntakeEntranceAreaRatio.HasValue || ExhaustEntranceAreaRatio.HasValue
        ? "Boca con contracción cuasiestacionaria en el flujo entrante. Geometría efectiva experimental."
        : IntakeMouth.HasValue || ExhaustMouth.HasValue
        ? $"Acoplamiento interno: {Exterior}. Boca de admisión: {IntakeMouthBoundary}. " +
          $"Boca de escape: {(RadiatingExhaust ? "radiación lineal de pequeña señal" : ExhaustMouthBoundary)}. Configuración de investigación."
        : Exterior switch
    {
        ExteriorBoundary.PressureReservoir => RadiatingExhaust
            ? "Escape radiativo lineal de pequeña señal y base congelada; no validado para ciclos encendidos."
            : "Depósitos de presión idealizados; sin impedancia radiativa de boca real validada.",
        ExteriorBoundary.UnspecifiedLegacy => "LEGACY / NO PREDICTIVO · contorno ausente en el archivo histórico.",
        _ => "LEGACY / NO PREDICTIVO · extremo adaptado; no representa una boca abierta real."
    };
}

/// <summary>Gas-wetted areas and uniform wall temperatures by surface. Head area includes its squish band.</summary>
/// <summary>Experimental access to the displaced charge during forward transfer.</summary>
public sealed record BlairJetReach(double PathLengthM, double AngleToExhaustDeg, double PenetrationCoefficient = 3)
{
    internal double Access(double elapsedSeconds, double speed, double momentum, double ambientDensity)
    {
        double near = .5 * speed * elapsedSeconds;
        double far = PenetrationCoefficient * Math.Sqrt(elapsedSeconds) * Math.Pow(momentum / ambientDensity, .25);
        double axial = Math.Max(0, Math.Cos(AngleToExhaustDeg * Math.PI / 180));
        return axial * Math.Min(1, Math.Min(near, far) / PathLengthM);
    }
}

public sealed record BlairZoneExtraction(bool ByVolume = false, BlairJetReach? JetReach = null);

public sealed record TwoStrokeHeatTransfer(bool SplitByZoneVolume = false, double? AnnandCoefficient = null);

public sealed record TwoStrokeChamberWalls(double HeadAreaM2, double PistonAreaM2, double LinerAtTdcM2,
    double HeadTemperatureK, double PistonTemperatureK, double LinerTemperatureK)
{
    internal double AreaTemperatureDifference(double boreM, double travelM, double gasTemperatureK) =>
        HeadAreaM2 * (gasTemperatureK - HeadTemperatureK) +
        PistonAreaM2 * (gasTemperatureK - PistonTemperatureK) +
        (LinerAtTdcM2 + Math.PI * boreM * travelM) * (gasTemperatureK - LinerTemperatureK);
}

public sealed record TwoStrokeConfiguration(CylinderGeometry Geometry, double CrankcaseMinimumM3,
    Reservoir Intake, Reservoir Tail, Reed Reed, PistonPort Transfer, PistonPort Exhaust,
    DuctGeometry IntakeDuct, ExpansionChamber Expansion, double FreshExtractionRatio,
    TwoStrokeCombustion Combustion, ThermalBoundary Thermal, MechanicalLosses Friction,
    RpmRange Speeds, TwoStrokeNumerics Numerics)
{
    public static string RestartFingerprint(TwoStrokeConfiguration configuration)
    {
        var physical = configuration with
        {
            Numerics = configuration.Numerics with { MaximumCycles = 2000, MaximumStepAttempts = 0 }
        };
        return Convert.ToHexString(SHA256.HashData(configuration.Numerics.RadiatingExhaust
            ? JsonSerializer.SerializeToUtf8Bytes(new { Configuration = physical, physical.Revision })
            : JsonSerializer.SerializeToUtf8Bytes(physical)));
    }

    public const string ModelId = "two-stroke-reed-expansion-isooctane-v1";
    public const string NumericalRevision = "two-stroke-ssprk2-passive-limiter-v2";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TransferDuctSet? IndependentTransfers { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeScavenging? Scavenging { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(JsonStringEnumConverter<Blair1990ScavengingProfile>))]
    public Blair1990ScavengingProfile? Blair1990Scavenging { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BlairZoneExtraction? BlairExtraction { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeBlairProfile? CustomBlairProfile { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScavengingReference? ScavengingReference { get; init; }
    internal bool UsesBlairScavenging => Blair1990Scavenging is not null || CustomBlairProfile is not null;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double ReedWorkLengthM { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool DryMotoring { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RotaryIntake? RotaryIntake { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PistonIntake? PistonIntake { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeTurbulentCombustion? TurbulentCombustion { get; init; }
    /// <summary>Powervalve variable de escape (1.3): ley de apertura por régimen. Nulo = lumbrera fija histórica.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Powervalve? Powervalve { get; init; }
    /// <summary>Escapes auxiliares y colector común antes de la expansión (1.3). Nulo = escape principal directo histórico.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AdvancedExhaust? AdvancedExhaust { get; init; }
    /// <summary>Boost ports independientes cárter→cilindro (1.3). Nulo = sin boost (histórico).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BoostPortDefinition>? BoostPorts { get; init; }
    /// <summary>Indicador experimental de detonación Livengood–Wu/Douaud–Eyzat (1.3). Nulo = sin indicador.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeKnockOptions? Knock { get; init; }
    /// <summary>Combustión cuasidemensional por entrainment (1.3, experimental). Nulo = Wiebe/turbulenta MK histórica.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeEntrainmentCombustion? EntrainmentCombustion { get; init; }
    /// <summary>Coupled thermochemical two-zone mode, separate from the historical 1.3 bank-only selector.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeTwoZoneEntrainment? TwoZoneEntrainment { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeChamberWalls? ChamberWalls { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeHeatTransfer? CylinderHeatTransfer { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TwoStrokeFrictionModel FrictionModel { get; init; }
    /// <summary>Sobrealimentación mecánica acoplada en media (1.5). Nulo = atmosférico histórico. Con cadena, `Intake` es el ambiente (entrada del compresor).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EngineSupercharging? Supercharging { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TwoStrokeTurbocharging? Turbocharging { get; init; }

    public double FrictionMepPa(double peakPressurePa, double meanPistonSpeedMPerS, int rpm) =>
        FrictionModel switch
        {
            TwoStrokeFrictionModel.LegacyCoefficients => LossModels.FrictionMep(Friction, peakPressurePa, meanPistonSpeedMPerS),
            TwoStrokeFrictionModel.Blair1996 => 105 * Geometry.StrokeM * rpm,
            _ => throw new ArgumentOutOfRangeException(nameof(FrictionModel))
        };
    [JsonIgnore]
    public string Stage15BRevision => Stage11Revision + (Numerics.Exterior == ExteriorBoundary.PressureReservoir ? "-ports-v4" : "") +
        (Numerics.CdPolicy == CdMapPolicy.Certified ? "-cd-certified-v1" : "") +
        (Numerics.RadiatingExhaust ? "-radiating-exhaust-lowka-v2" : "") +
        (IndependentTransfers is null ? "" : "-transfer-1d-faces-v2") +
        (Reed.DynamicLeaf is null ? "" : "-reed-modal-contact-v3") +
        (Numerics.Integrator == TwoStrokeIntegrator.Heun ? "" : "-rk4-experiment-v1");
    public string Revision => Stage15BRevision +
        (Combustion.Wiebe is null ? "" : "-wiebe-configurable-v1") +
        (Combustion.Correlation is null ? "" : "-combustion-galindo-2011-global-v1") +
        (FrictionModel == TwoStrokeFrictionModel.Blair1996 ? "-friction-blair-1996-v1" : "") +
        (Combustion.PartialOxidation is null ? "" : "-partial-oxidation-v1") +
        (Numerics.IntakeRadialMouth is not null || Numerics.ExhaustRadialMouth is not null ? "-radial-mouth-v1" : "") +
        (Numerics.IntakeMouth.HasValue || Numerics.ExhaustMouth.HasValue ? "-independent-mouths-v1" : "") +
        (Numerics.IntakeEntranceAreaRatio.HasValue || Numerics.ExhaustEntranceAreaRatio.HasValue ? "-mouth-entrance-v1" : "") +
        (Transfer.DischargeMap is null && Transfer.ReverseDischargeMap is null ? "" : "-transfer-map-aggregate-v2") +
        (IndependentTransfers is null ? "" : "-branch-marker-v1-transfer-events-v2") +
        (IntakeDuct.Wall?.ThermalCapacity is not null || Expansion.Wall?.ThermalCapacity is not null ||
            IndependentTransfers?.Paths.Any(p => p.Geometry.Wall?.ThermalCapacity is not null) == true
            ? "-cell-wall-v1" : "") +
        (Scavenging is null ? "" : "-scavenging-jet-bulk-v1") +
        (UsesBlairScavenging ? "-scavenging-blair-1990-thermodynamic-v1" : "") +
        (ScavengingReference is null ? "" : "-scavenging-reference-closure-v1") +
        (CustomBlairProfile is not null || Blair1990Scavenging == Blair1990ScavengingProfile.Yamaha14 ? "-profile-v1" : "") +
        (Scavenging?.ExhaustJetAccess > 0 ? "-jet-exhaust-access-v1" : "") +
        (BlairExtraction is null ? "" : "-blair-extraction-v1") +
        (CustomBlairProfile?.GeometricRouting is null ? "" : "-geometric-routing-v2") +
        (UsesBlairScavenging && IndependentTransfers is not null ? "-blair-runner-bypass-v2" : "") +
        (ReedWorkLengthM > 0 ? "-reed-distributed-work-v1" : "") +
        (DryMotoring ? "-dry-motoring-v1" : "") +
        (ChamberWalls is null ? "" : "-measured-chamber-walls-v1") +
        (CylinderHeatTransfer is null ? "" : "-cylinder-heat-transfer-v1") +
        (RotaryIntake is null ? "" : "-rotary-intake-v1") +
        (PistonIntake is null ? "" : "-piston-intake-v1") +
        (TurbulentCombustion is null ? "" : "-turbulent-burn-v1-experimental") +
        (Powervalve is null ? "" : "-powervalve-v1") +
        (AdvancedExhaust is null ? "" : "-advanced-exhaust-v2") +
        (BoostPorts is null ? "" : "-boost-ports-v2") +
        (Knock is null ? "" : "-knock-livengoodwu-v1-experimental") +
        (EntrainmentCombustion is null ? "" : "-entrainment-bench-only-v2") +
        (TwoZoneEntrainment is null ? "" : "-entrainment-two-zone-v1") +
        (TwoZoneEntrainment?.BurningFormulation == EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder ? "-laminar-surface-pending-v1" : "") +
        (TwoZoneEntrainment?.LaminarCorrelation == LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric ? "-mk1977-stoich-v1" : "") +
        (Expansion.Restriction is null ? "" : "-localized-restriction-v1") +
        (Expansion.DiffuserSegments is null && Expansion.ConeSegments is null ? "" : "-expansion-segments-v1") +
        (IntakeDuct.InteriorSections is not null ||
            IndependentTransfers?.Paths.Any(path => path.Geometry.InteriorSections is not null) == true
            ? "-duct-sections-v1" : "") +
        (Numerics.ResearchHighSpeed ? "-research-rpm-v1" : "") +
        (Supercharging is null ? "" : "-supercharging-mean-v1") +
        (Turbocharging is null ? "" : "-turbocharging-mean-v1");
    [JsonIgnore]
    public string Stage14BRevision => Stage11Revision + (Numerics.Exterior == ExteriorBoundary.PressureReservoir ? "-ports-v3" : "");
    [JsonIgnore]
    public string Stage13Revision => Stage11Revision + (Numerics.Exterior == ExteriorBoundary.PressureReservoir ? "-ports-v2" : "");
    [JsonIgnore]
    public string Stage12Revision => Stage11Revision + (Numerics.Exterior == ExteriorBoundary.PressureReservoir ? "-ports-v1" : "");
    [JsonIgnore]
    public string Stage11Revision => NumericalRevision +
        (Numerics.Exterior == ExteriorBoundary.PressureReservoir ? "-pressure-boundary" : "") +
        (IntakeDuct.Wall is not null || Expansion.Wall is not null ? "-wall" : "") +
        (Combustion.DurationDeg.HasValue ? "-wiebe-angle" : "");
    public double TrappedCompressionRatio =>
        SliderCrank.At(Geometry, 360 - Exhaust.Opening(Geometry)).VolumeM3 / TwoStrokeGeometry.Clearance(Geometry);

    /// <summary>Lumbrera de escape efectiva a un régimen (aplica la powervalve si está declarada).</summary>
    public PistonPort EffectiveExhaustPort(int rpm) => Powervalve?.ApplyTo(Exhaust, rpm) ?? Exhaust;

    /// <summary>CR atrapada con la powervalve en la posición que corresponde a `rpm`.</summary>
    public double TrappedCompressionRatioAt(int rpm) =>
        SliderCrank.At(Geometry, 360 - FirstExhaustOpening(rpm)).VolumeM3 / TwoStrokeGeometry.Clearance(Geometry);
    public double PrimaryCompressionRatio => 1 + Geometry.DisplacementM3 / CrankcaseMinimumM3;

    public static TwoStrokeConfiguration Example => new(
        new(.054, .0545, .11, 11), .000180, new(100000, 320), new(100000, 300),
        new(.00049, .11, .004, 850, 40, .7), new(.043, .011, .052, .0008, .73),
        new(.031, .022, .036, .0008, .74), new(.14, .031, .031, 12),
        new(.035, .17, .27, .085, .13, .20, .018, .13, 32), 1,
        new(19, .00016, .0011, SpeciesThermodynamics.StoichiometricAfr, .96, 2, true),
        new(440, 1), new(42000, .004, 4500, 45), new(4000, 6000, 1000),
        new(.65, .44, 5e-5, 160, DuctScheme.Muscl) { Exterior = ExteriorBoundary.HistoricalRiemann });

    public static TwoStrokeConfiguration RecoveryExample
    {
        get
        {
            var example = Example;
            return example with { Numerics = example.Numerics with { Exterior = ExteriorBoundary.PressureReservoir } };
        }
    }

    public static TwoStrokeConfiguration MotorcycleTemplate
    {
        get
        {
            var basis = RecoveryExample;
            return basis with
            {
                Blair1990Scavenging = Blair1990ScavengingProfile.Scre,
                CylinderHeatTransfer = new(SplitByZoneVolume: true),
                FrictionModel = TwoStrokeFrictionModel.Blair1996,
                IntakeDuct = basis.IntakeDuct with { Cells = 24 },
                Expansion = basis.Expansion with { Cells = 64 }
            };
        }
    }

    public IEnumerable<string> ConfigurationNotices()
    {
        if (Numerics.BoundaryNotice() is { } boundary) yield return boundary;
        if (Blair1990Scavenging is Blair1990ScavengingProfile.Scre)
            yield return "Barrido SCRE: prior genérico ajeno al cilindro introducido; requiere caracterización propia.";
        else if (Blair1990Scavenging is Blair1990ScavengingProfile.Yamaha6)
            yield return "Barrido Yamaha6: prior de familia; requiere caracterización del cilindro objetivo.";
        else if (Blair1990Scavenging is Blair1990ScavengingProfile.Yamaha14)
            yield return "Barrido Yamaha14 experimental: perfil derivado, dominio SR de 0 a 1,8.";
        else if (CustomBlairProfile is { } profile && profile.Source.Evidence != ScavengingEvidence.Measured)
            yield return FormattableString.Invariant($"Barrido {profile.Id}: evidencia {profile.Source.Evidence}, dominio SR de 0 a {profile.MaximumSr:G}, incertidumbre estándar SEv {profile.Source.StandardUncertaintySe:G}.");
        if (ScavengingReference is { } reference)
            yield return $"Cierre de referencia {reference.Model}: banco analítico isotermo/isobárico con cortocircuito declarado; control teórico, no perfil predictivo validado.";
        else if (!UsesBlairScavenging && Scavenging is null)
            yield return "Barrido histórico: ley de extracción por pureza.";
        if (Combustion.Wiebe is null && Combustion.Correlation is null)
            yield return "Combustión: ley Wiebe histórica normalizada; declare parámetros propios si dispone de ellos.";
        if (Combustion.Correlation == TwoStrokeCombustionCorrelation.Galindo2011Global)
            yield return "Combustión Galindo 2011 global: correlación empírica de dos motores SI 2T pequeños; requiere x_r < 0,485 y no constituye validación del motor actual.";
        if (FrictionModel == TwoStrokeFrictionModel.Blair1996)
            yield return "Fricción Blair 1996 motocicleta: prior estimado con banda orientativa de ±50 %.";
        else
            yield return "Fricción: formulación histórica por coeficientes.";
        if (Reed.DischargeMap is null && Reed.ReverseDischargeMap is null ||
            Transfer.DischargeMap is null && Transfer.ReverseDischargeMap is null && IndependentTransfers is null ||
            Exhaust.DischargeMap is null && Exhaust.ReverseDischargeMap is null &&
            Exhaust.BlairCdaMap is null && Exhaust.BlairCdaReverseMap is null ||
            IndependentTransfers?.Paths.Any(path => ScalarFace(path.CrankcaseFace) || ScalarFace(path.CylinderFace)) == true)
            yield return "Descarga: los Cd escalares son estimaciones salvo respaldo experimental documentado.";
        if (CylinderHeatTransfer?.AnnandCoefficient is not null)
            yield return "Transferencia térmica Annand experimental.";
        if (Reed.DynamicLeaf is not null)
            yield return "Lámina dinámica experimental; requiere datos de alzada y presión.";
        if (RotaryIntake is not null)
            yield return "Admisión por disco rotativo experimental.";
        if (Numerics.RadiatingExhaust)
            yield return "Boca de escape radiativa experimental.";
        if (Scavenging is not null)
            yield return "Barrido jet-bulk experimental, de formulación histórica.";
        if (BlairExtraction is { } extraction)
            yield return extraction.ByVolume ? "Extracción volumétrica diagnóstica seleccionada explícitamente."
                : "Extracción JetReach experimental seleccionada explícitamente.";
        if (CdaPlateauEnabled)
            yield return "Mapa Cda con plateau habilitado: extrapolación por valor de borde fuera del dominio medido.";
        if (Powervalve is not null)
            yield return "Powervalve 1.3: ley geométrica de apertura por régimen declarada por el usuario; sin validación experimental del mecanismo ni de su ley.";
        if (AdvancedExhaust is not null)
            yield return "Escape avanzado 1.3: auxiliares y colector bien mezclado; los conductos propios se simulan en 1D y las descargas directas son caras 0D al colector.";
        if (BoostPorts is { Count: > 0 })
            yield return "Boost ports 1.3: caras 0D cárter→cilindro en paralelo a los transfers; compatibles con Blair protegido o por volumen.";
        if (Knock is not null)
            yield return $"Indicador experimental Livengood–Wu/Douaud–Eyzat. ON declarado {Knock.OctaneNumber:0}, independiente del grado comercial." +
                (Knock.OctaneNumber is < 80 or > 100 ? " Extrapolación fuera de PRF 80–100." : "");
        if (EntrainmentCombustion is not null)
            yield return "Entrainment disponible en banco de investigación. Seleccione Wiebe o MK para simular el proyecto.";
        if (UsesBlairScavenging && BlairExtraction?.JetReach is not null && IndependentTransfers is not null)
            yield return "Extracción JetReach multicara 1.3 EXPERIMENTAL: acceso por chorro con la ley de penetración de Blair (C declarado); sin rig del cilindro.";

        static bool ScalarFace(PistonPort? face) =>
            face?.PortsV4DischargeMap is null && face?.PortsV4ReverseDischargeMap is null;
    }

    internal bool CdaPlateauEnabled =>
        Exhaust.BlairCdaMap?.Metadata.OutsidePolicy == BlairCdaOutsidePolicy.Plateau ||
        Exhaust.BlairCdaReverseMap?.Metadata.OutsidePolicy == BlairCdaOutsidePolicy.Plateau;

    public void Validate()
    {
        if (Geometry is null || Intake is null || Tail is null || Reed is null || Transfer is null ||
            Exhaust is null || IntakeDuct is null || Expansion is null || Combustion is null || Thermal is null ||
            Friction is null || Speeds is null || Numerics is null)
            throw new ArgumentException("La configuración 2T contiene una sección nula.");
        if (DryMotoring && Combustion.BurnFraction != 0)
            throw new ArgumentException("El arrastre con aire seco requiere combustión desactivada.");
        Check(Geometry.BoreM, .02, .12, "Diámetro");
        Check(Geometry.StrokeM, .02, .12, "Carrera");
        Check(Geometry.RodLengthM, Geometry.StrokeM * .75, .3, "Biela");
        // 2T geometric CR can far exceed trapped CR with early EVO (Cartwright: 17.71 vs 9.0 trapped).
        // Clearance volume stays positive for any CR > 1; 25 keeps motoring states inside the thermo domain.
        Check(Geometry.CompressionRatio, 4, 25, "Compresión geométrica");
        Check(CrankcaseMinimumM3 / Geometry.DisplacementM3, .7, 5, "Volumen mínimo del cárter / cilindrada");
        foreach (var reservoir in new[] { Intake, Tail })
        {
            // Upper pressure bound widened in 1.5 for supercharged supply (mean-coupled
            // boosted intake copies); atmospheric configurations are unaffected numerically.
            Check(reservoir.PressurePa, 50000, 300000, "Presión absoluta");
            Check(reservoir.TemperatureK, 260, 550, "Temperatura de depósito");
        }
        Supercharging?.Validate();
        Turbocharging?.Validate(this);
        foreach (var port in new[] { Transfer, Exhaust })
        {
            Check(port.RoofM, .15 * Geometry.StrokeM, .97 * Geometry.StrokeM, "Techo de lumbrera");
            Check(port.HeightM, .0005, Geometry.StrokeM - port.RoofM, "Altura de lumbrera");
            Check(port.WidthM, .001, Math.PI * Geometry.BoreM, "Ancho agregado de lumbrera");
            Check(port.ThroatM2, 1e-6, Geometry.DisplacementM3 / Geometry.StrokeM, "Garganta de lumbrera");
            Check(port.Cd, .1, 1, "Cd de lumbrera");
            ValidateWidthProfile(port);
        }
        if (Exhaust.RoofM >= Transfer.RoofM)
            throw new ArgumentException("El escape debe abrir antes y cerrar después que los transfers.");
        // Multi-petal blocks (e.g. six petals on the Cartwright 125: 0.00376 m², 0.619 m, 13 mm stop)
        // exceed single-petal historical ranges; flow remains capped by throat, curtain and duct area.
        Check(Reed.ThroatM2, 1e-5, .01, "Garganta de láminas");
        Check(Reed.PerimeterM, .01, 1.5, "Perímetro de láminas");
        Check(Reed.LimitM, .0002, .03, "Tope de láminas");
        Check(Reed.StiffnessNPerM, 50, 10000, "Rigidez de láminas");
        Check(Reed.OpeningPressurePa, 0, 3000, "Umbral de láminas");
        Check(Reed.Cd, .1, 1, "Cd de láminas");
        Reed.DynamicLeaf?.Validate();
        if (RotaryIntake is { } disk)
        {
            disk.Validate();
            if (Numerics.Exterior != ExteriorBoundary.PressureReservoir || Reed.DynamicLeaf is not null ||
                Reed.DischargeMap is not null || Reed.ReverseDischargeMap is not null)
                throw new ArgumentException("El disco rotativo requiere ports-v4 y excluye la lámina dinámica y sus mapas.");
        }
        if (PistonIntake is { } pistonIntake)
        {
            pistonIntake.Validate();
            if (RotaryIntake is not null || Numerics.Exterior != ExteriorBoundary.PressureReservoir ||
                Reed.DynamicLeaf is not null || Reed.DischargeMap is not null || Reed.ReverseDischargeMap is not null)
                throw new ArgumentException("La admisión por pistón requiere ports-v4 y excluye disco, lámina dinámica y mapas de láminas (sin híbridos no soportados).");
        }
        TurbulentCombustion?.Validate();
        Powervalve?.Validate();
        Knock?.Validate();
        EntrainmentCombustion?.Validate();
        TwoZoneEntrainment?.Validate();
        if (TwoZoneEntrainment is not null && (EntrainmentCombustion is not null || TurbulentCombustion is not null ||
            DryMotoring || Combustion.PartialOxidation is not null || Combustion.ProductEquilibrium ||
            ChamberWalls is not null || CylinderHeatTransfer is not null || BoostPorts is not null ||
            AdvancedExhaust is not null || IndependentTransfers is not null || Scavenging is not null || UsesBlairScavenging ||
            Supercharging is not null || Turbocharging is not null))
            throw new ArgumentException("TwoZoneEntrainment 2T requiere carga húmeda NASA congelada, transferencia Hohenberg y conductos/auxiliares de cilindro desactivados durante el tramo cerrado.");
        if (EntrainmentCombustion is not null && TurbulentCombustion is not null)
            throw new ArgumentException("El entrainment cuasidemensional (1.3) y la duración turbulenta MK (1.2) son excluyentes; declare uno solo.");
        if (AdvancedExhaust is { } advanced)
        {
            advanced.Validate();
            if (Numerics.Exterior != ExteriorBoundary.PressureReservoir || Numerics.RadiatingExhaust ||
                Scavenging is not null || BlairExtraction?.JetReach is not null)
                throw new ArgumentException("El escape avanzado requiere ports-v4. Con Blair se admite extracción protegida o por volumen. JetReach requiere geometría relativa de cada escape.");
            if (Exhaust.BlairCdaMap is not null || Exhaust.BlairCdaReverseMap is not null)
                throw new ArgumentException("El escape avanzado no admite mapas Cda de Blair en el escape principal (la cara al colector usa Cd/DischargeMap de lumbrera); retire el Cda o el avance.");
            foreach (var aux in advanced.Auxiliary)
            {
                ValidateAdvancedPort(aux.Port);
                if (aux.BranchDuct is null && (aux.Port.PortsV4DischargeMap is not null || aux.Port.PortsV4ReverseDischargeMap is not null))
                    throw new ArgumentException($"El auxiliar {aux.Id} descarga directo al colector: sus mapas ports-v4 por cara no aplican a una cara 0D; declare BranchDuct o use DischargeMap/Cd.");
            }
            if (advanced.MainBranchDuct is null && (Exhaust.PortsV4DischargeMap is not null || Exhaust.PortsV4ReverseDischargeMap is not null))
                throw new ArgumentException("El escape principal descarga directo al colector: declare MainBranchDuct para usar sus mapas ports-v4 por cara, o retire esos mapas.");
            if (Powervalve is { AppliesToAuxiliary: true })
                foreach (var aux in advanced.Auxiliary)
                {
                    var effective = Powervalve.ApplyTo(aux.Port, Speeds.Start);
                    if (!(effective.RoofM >= 0 && effective.RoofM + effective.HeightM <= Geometry.StrokeM))
                        throw new ArgumentException($"La powervalve aplicada al auxiliar {aux.Id} sale de la camisa.");
                }
        }
        else if (Powervalve is { AppliesToAuxiliary: true })
            throw new ArgumentException("Powervalve.AppliesToAuxiliary requiere un escape avanzado declarado.");
        if (BoostPorts is { } boosts)
        {
            if (boosts.Count is < 1 or > 8) throw new ArgumentException("Se requieren de 1 a 8 boost ports.");
            if (Scavenging is not null || BlairExtraction?.JetReach is not null)
                throw new ArgumentException("El boost con Blair admite extracción protegida o por volumen. JetReach requiere la dirección del chorro boost.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var boost in boosts)
            {
                boost.Validate();
                if (!ids.Add(boost.Id)) throw new ArgumentException("Los boost ports requieren identificadores únicos.");
                ValidateAdvancedPort(boost.Port);
                if (boost.Port.RoofM <= Transfer.RoofM)
                    throw new ArgumentException($"El boost {boost.Id} debe abrir tras los transfers (techo mayor que el de transfer) en esta modelación cárter→cilindro.");
            }
        }

        void ValidateAdvancedPort(PistonPort? port)
        {
            if (port is null) return;
            if (!(port.RoofM >= 0 && port.RoofM < Geometry.StrokeM && port.HeightM > 0 &&
                port.RoofM + port.HeightM <= Geometry.StrokeM + 1e-12 && port.WidthM > 0 &&
                port.ThroatM2 > 0 && port.Cd > 0 && port.Cd <= 1) ||
                !double.IsFinite(port.RoofM + port.HeightM + port.WidthM + port.ThroatM2 + port.Cd))
                throw new ArgumentException("La geometría de una lumbrera avanzada (auxiliar/boost) no es válida dentro de la camisa.");
            ValidateWidthProfile(port);
            if (port.BlairCdaMap is not null || port.BlairCdaReverseMap is not null)
                throw new ArgumentException("Los mapas Cda de Blair son del escape principal medido; los puertos avanzados usan DischargeMap/Cd propios.");
        }
        if (!(ReedWorkLengthM >= 0 && ReedWorkLengthM <= IntakeDuct.LengthM) ||
            (ReedWorkLengthM > 0 && Reed.DynamicLeaf is null))
            throw new ArgumentException("La longitud de trabajo de lámina debe caber en la admisión y requiere una lámina dinámica.");
        if (Scavenging is { } scavenging)
        {
            Check(scavenging.JetMixingTimeS, 1e-5, .1, "Tiempo de mezcla jet–masa");
            if (!(scavenging.ExhaustJetAccess >= 0) || !double.IsFinite(scavenging.ExhaustJetAccess))
                throw new ArgumentException("El acceso relativo del jet al escape debe ser finito y no negativo.");
            if (IndependentTransfers is null || Numerics.Exterior != ExteriorBoundary.PressureReservoir ||
                FreshExtractionRatio != 1)
                throw new ArgumentException("El barrido jet–masa requiere transfers 1D, ports-v4 y extracción homogénea en cada zona.");
        }
        if (UsesBlairScavenging && (Scavenging is not null ||
            Numerics.Exterior != ExteriorBoundary.PressureReservoir || FreshExtractionRatio != 1 ||
            (Blair1990Scavenging is { } blair && (!Enum.IsDefined(blair) || CustomBlairProfile is not null || ScavengingReference is not null)) ||
            (CustomBlairProfile is not null && ScavengingReference is not null)))
            throw new ArgumentException("El barrido por perfil requiere ports-v4, extracción homogénea por zona y un único selector de perfil.");
        if (ScavengingReference is { } reference)
        {
            _ = reference.BuildProfile();
            if (Blair1990Scavenging is not null || CustomBlairProfile is not null || Scavenging is not null || FreshExtractionRatio != 1)
                throw new ArgumentException("El cierre de referencia requiere extracción homogénea y no se combina con otro modelo de barrido.");
            if (reference.Model != ScavengingReferenceModel.PerfectMixing)
                throw new ArgumentException($"El cierre de referencia {reference.Model} está disponible solo en el banco analítico: el acoplamiento 2T requiere un evento conservativo de agotamiento de zona antes de simular el ciclo.");
        }
        if (UsesBlairScavenging && IndependentTransfers is { Paths.Count: > 1 } multiTransfer &&
            multiTransfer.Paths.Any(path => path.Jet is null))
            throw new ArgumentException("El barrido Blair multicara requiere un TransferJet con identificador único en cada runner para fijar un orden reproducible.");
        if (UsesBlairScavenging && IndependentTransfers is not null && BlairExtraction?.JetReach is not null &&
            IndependentTransfers.Paths.Any(path => path.Jet is null))
            throw new ArgumentException("La extracción JetReach multicara 1.3 requiere TransferJet en cada runner (identifica chorro y azimuth); sin él declare extracción volumétrica.");
        CustomBlairProfile?.Validate();
        if (BlairExtraction is { } extraction)
        {
            if (!UsesBlairScavenging || (extraction.ByVolume && extraction.JetReach is not null))
                throw new ArgumentException("La extracción zonal Blair requiere barrido Blair y una sola regla.");
            if (extraction.JetReach is { } reach)
            {
                Check(reach.PathLengthM, .001, 1, "Trayectoria de chorro al escape");
                Check(reach.AngleToExhaustDeg, 0, 180, "Ángulo de chorro al escape");
                Check(reach.PenetrationCoefficient, .1, 10, "Coeficiente de penetración");
            }
        }
        if (Numerics.TraceSampleStepDeg is { } traceStep &&
            (!double.IsFinite(traceStep) || traceStep is < .05 or > 1))
            throw new ArgumentOutOfRangeException(nameof(Numerics.TraceSampleStepDeg), "El paso de muestreo de traza debe estar entre 0,05° y 1°.");
        if (Numerics.PressureSampleStepDeg is { } pressureStep &&
            (!double.IsFinite(pressureStep) || pressureStep is < .05 or > 10))
            throw new ArgumentOutOfRangeException(nameof(Numerics.PressureSampleStepDeg), "El paso de muestreo de presión debe estar entre 0,05° y 10°.");
        ValidateAggregateTransferMap(Transfer.DischargeMap, reverse: false);
        ValidateAggregateTransferMap(Transfer.ReverseDischargeMap, reverse: true);
        if (Transfer.BlairCdaMap is not null || Transfer.BlairCdaReverseMap is not null)
            throw new ArgumentException("Los mapas Cda de Blair (A2.3) son mediciones de la lumbrera de escape; transfers y láminas requieren mapas propios, no publicados para este motor.");
        if (Exhaust.BlairCdaMap is { } exhaustCda && !exhaustCda.DirectionIs("forward") ||
            Exhaust.BlairCdaReverseMap is { } exhaustCdaReverse && !exhaustCdaReverse.DirectionIs("reverse"))
            throw new ArgumentException("Los mapas Cda del escape deben declarar sentidos forward y reverse.");
        if (Exhaust.BlairCdaMap is not null && Exhaust.DischargeMap is not null ||
            Exhaust.BlairCdaReverseMap is not null && Exhaust.ReverseDischargeMap is not null)
            throw new ArgumentException("El escape no puede combinar mapa Cda de Blair con mapa DischargeMap de la misma dirección.");
        if ((Exhaust.BlairCdaMap is not null || Exhaust.BlairCdaReverseMap is not null) &&
            Numerics.Exterior != ExteriorBoundary.PressureReservoir)
            throw new ArgumentException("El mapa Cda de Blair requiere la interfaz ports-v4 de presión.");
        if (IndependentTransfers is { } independentTransfers)
        {
            if (independentTransfers.Paths.Count is < 1 or > 16)
                throw new ArgumentException("Se requieren de 1 a 16 transfers 1D independientes.");
            if (Transfer.DischargeMap is not null || Transfer.ReverseDischargeMap is not null ||
                Transfer.PortsV4DischargeMap is not null || Transfer.PortsV4ReverseDischargeMap is not null)
                throw new ArgumentException("La topología transfer 1D requiere mapas por cara; los mapas del transfer agregado no se aplican.");
            double fractionSum = 0;
            var jetIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in independentTransfers.Paths)
            {
                if (path?.Geometry is null) throw new ArgumentException("Cada transfer 1D requiere una geometría.");
                path.Geometry.Validate();
                if (path.Jet is { } jet)
                {
                    jet.Validate();
                    if (!jetIds.Add(jet.Id)) throw new ArgumentException("Cada TransferJet debe tener un identificador único.");
                }
                if (!double.IsFinite(path.AreaFraction) || path.AreaFraction <= 0 || path.AreaFraction > 1)
                    throw new ArgumentException("La fracción de área de cada transfer debe estar en (0,1].");
                foreach (var (window, phase) in new[]
                         { (path.CrankcaseFace, path.CrankcasePhaseDeg), (path.CylinderFace, path.CylinderPhaseDeg) })
                {
                    if (!double.IsFinite(phase) || phase is < -180 or > 180)
                        throw new ArgumentException("La fase de cada cara transfer debe estar entre -180 y 180 grados.");
                    if (window is not null && (!(window.RoofM >= 0 && window.RoofM < Geometry.StrokeM &&
                        window.HeightM > 0 && window.WidthM > 0 &&
                        window.ThroatM2 > 0 && window.Cd > 0 && window.Cd <= 1) ||
                        !double.IsFinite(window.RoofM + window.HeightM + window.WidthM + window.ThroatM2 + window.Cd)))
                        throw new ArgumentException("La geometría de una cara transfer independiente no es válida.");
                    if (window is not null) ValidateWidthProfile(window);
                    if (window?.DischargeMap is not null || window?.ReverseDischargeMap is not null)
                        throw new ArgumentException("Las caras transfer ports-v4 usan PortsV4DischargeMap; el mapa 0D histórico no es una interfaz de onda.");
                    if (window?.PortsV4DischargeMap is { } map) ValidatePortsV4Map(map);
                    if (window?.PortsV4ReverseDischargeMap is { } reverseMap) ValidatePortsV4Map(reverseMap);
                }
                fractionSum += path.AreaFraction;
            }
            if (Math.Abs(fractionSum - 1) > 1e-12)
                throw new ArgumentException("Las fracciones de área de los transfers deben sumar uno.");
            if (Numerics.Exterior != ExteriorBoundary.PressureReservoir)
                throw new ArgumentException("Los transfers 1D independientes requieren las interfaces ports-v4 de presión.");
        }
        IntakeDuct.Validate();
        foreach (double length in new[] { Expansion.HeaderM, Expansion.DiffuserM, Expansion.BellyM, Expansion.ConeM, Expansion.StingerM })
            Check(length, .035, .8, "Longitud de sección del escape");
        Check(Expansion.InletDiameterM, .015, .12, "Diámetro de colector");
        Check(Expansion.StingerDiameterM, .012, Expansion.InletDiameterM, "Diámetro de salida");
        Check(Expansion.BellyDiameterM, Expansion.InletDiameterM, .18, "Diámetro central");
        ValidateExpansionSegments(Expansion.DiffuserSegments, Expansion.DiffuserM, Expansion.BellyDiameterM, "difusor del escape");
        ValidateExpansionSegments(Expansion.ConeSegments, Expansion.ConeM, Expansion.StingerDiameterM, "cono trasero del escape");
        if (Expansion.Cells is < 12 or > 256) throw new ArgumentException("Escape: 12–256 celdas.");
        Expansion.Wall?.Validate(Expansion.StingerDiameterM);
        if (Expansion.Restriction is { } restriction)
        {
            restriction.Validate(Expansion.LengthM);
            if (restriction.DiameterM >= Expansion.DiameterFromTail(restriction.PositionFromReservoirM))
                throw new ArgumentException("El diámetro de la restricción debe ser inferior al del conducto.");
        }
        Check(FreshExtractionRatio, .2, 5, "Preferencia de extracción de mezcla fresca");
        Check(Combustion.AdvanceDeg, -10, 50, "Avance");
        Check(Combustion.DelayS, 0, .002, "Demora de encendido");
        Check(Combustion.DurationS, .0003, .004, "Duración de combustión");
        if (Combustion.DurationDeg is double duration) Check(duration, 5, 120, "Duración de combustión [°]");
        if (Combustion.Correlation is { } correlation)
        {
            if (!Enum.IsDefined(correlation)) throw new ArgumentOutOfRangeException(nameof(Combustion.Correlation));
            if (Combustion.DurationDeg.HasValue || Combustion.Wiebe is not null)
                throw new ArgumentException("La correlación de combustión 2T define duración y forma; quite la ley Wiebe o duración explícita.");
            if (Combustion.AdvanceDeg <= -1)
                throw new ArgumentException("Galindo 2011 global requiere avance mayor que -1° BTDC.");
            if (TurbulentCombustion is not null || TwoZoneEntrainment is not null || EntrainmentCombustion is not null ||
                Combustion.PartialOxidation is not null)
                throw new ArgumentException("Seleccione un único modelo de combustión 2T; Galindo no se combina con turbulencia, entrainment ni oxidación parcial.");
        }
        Check(Combustion.AirFuelRatio, 11, 22, "Relación aire/combustible");
        if (Combustion.PartialOxidation is { } partial)
        {
            partial.Validate(Combustion.AirFuelRatio);
            if (!Combustion.ProductEquilibrium || DryMotoring)
                throw new ArgumentException("La oxidación UV parcial requiere motor 2T encendido y equilibrio de productos.");
        }
        Check(Combustion.BurnFraction, 0, 1, "Fracción quemada");
        Check(Combustion.WiebeExponent, 1, 5, "Exponente Wiebe");
        if (Combustion.Wiebe is { } law) Check(law.A, .001, 100, "Constante Wiebe a");
        Check(Thermal.WallTemperatureK, 260, 700, "Temperatura de pared");
        Check(Thermal.HohenbergMultiplier, 0, 3, "Multiplicador térmico del cilindro");
        if (CylinderHeatTransfer?.AnnandCoefficient is double annand)
            Check(annand, .1, 1, "Coeficiente convectivo Annand");
        if (ChamberWalls is { } walls)
        {
            double projectedArea = Geometry.DisplacementM3 / Geometry.StrokeM;
            Check(walls.HeadAreaM2, projectedArea, 5 * projectedArea, "Área mojada de culata");
            Check(walls.PistonAreaM2, projectedArea, 5 * projectedArea, "Área mojada de corona");
            Check(walls.LinerAtTdcM2, 0, Math.PI * Geometry.BoreM * Geometry.StrokeM, "Área de camisa expuesta en PMS");
            Check(walls.HeadTemperatureK, 260, 700, "Temperatura de culata");
            Check(walls.PistonTemperatureK, 260, 700, "Temperatura de corona");
            Check(walls.LinerTemperatureK, 260, 700, "Temperatura de camisa");
        }
        Check(Friction.ConstantPa, 0, 300000, "Fricción constante");
        Check(Friction.PeakPressureFactor, 0, .1, "Fricción por presión");
        Check(Friction.SpeedPaPerMPerS, 0, 30000, "Fricción lineal");
        Check(Friction.SpeedSquaredPaPerM2PerS2, 0, 1000, "Fricción cuadrática");
        Check(Numerics.MaximumStepDeg, .02, 3, "Paso angular");
        Check(Numerics.Courant, .05, .5, "CFL");
        Check(Numerics.PeriodicTolerance, 1e-8, .001, "Tolerancia periódica");
        if (Numerics.MaximumCycles is < 3 or > 2000 ||
            (Numerics.MaximumStepAttempts != 0 && Numerics.MaximumStepAttempts is < 1 or > 100_000_000) ||
            !Enum.IsDefined(Numerics.CdPolicy) || !Enum.IsDefined(Numerics.Scheme) ||
            !Enum.IsDefined(Numerics.Exterior) || !Enum.IsDefined(Numerics.Integrator) || !Enum.IsDefined(FrictionModel))
            throw new ArgumentException("Se requieren de 3 a 2000 ciclos y un esquema 1D válido.");
        if (Numerics.IntakeMouth is not (null or ExteriorBoundary.HistoricalRiemann or ExteriorBoundary.PressureReservoir) ||
            Numerics.ExhaustMouth is not (null or ExteriorBoundary.HistoricalRiemann or ExteriorBoundary.PressureReservoir))
            throw new ArgumentException("Cada boca independiente requiere depósito de presión o contorno histórico explícito.");
        ReservoirBoundary.ValidateEntrance(Numerics.IntakeMouthBoundary, Numerics.IntakeEntranceAreaRatio);
        ReservoirBoundary.ValidateEntrance(Numerics.ExhaustMouthBoundary, Numerics.ExhaustEntranceAreaRatio);
        Numerics.IntakeRadialMouth?.Validate();
        Numerics.ExhaustRadialMouth?.Validate();
        if (Numerics.IntakeRadialMouth is not null && (Numerics.IntakeMouth.HasValue || Numerics.IntakeEntranceAreaRatio.HasValue) ||
            Numerics.ExhaustRadialMouth is not null && (Numerics.ExhaustMouth.HasValue || Numerics.ExhaustEntranceAreaRatio.HasValue ||
                Numerics.RadiatingExhaust))
            throw new ArgumentException("La boca radial sustituye la condición de depósito, contracción o radiación de esa boca.");
        if (Numerics.RadiatingExhaust && (Numerics.ExhaustMouth.HasValue || Numerics.ExhaustEntranceAreaRatio.HasValue))
            throw new ArgumentException("La radiación lineal y la condición independiente de la boca de escape son excluyentes.");
        ValidateSpeedRange();
    }

    public IEnumerable<int> SpeedValues()
    {
        ValidateSpeedRange();
        return Speeds.Enumerate();
    }

    private void ValidateSpeedRange()
    {
        int maximumRpm = Numerics.ResearchHighSpeed ? 16000 : 10000;
        if (Speeds.Start < 500 || Speeds.End > maximumRpm || Speeds.End < Speeds.Start || Speeds.Step is < 1 or > 10000 ||
            (Speeds.End - Speeds.Start) / Speeds.Step + 1 > 100)
            throw new ArgumentException($"Rango 2T: 500–{maximumRpm} RPM, fin ≥ inicio, paso positivo y hasta 100 puntos.");
    }

    private static void ValidateWidthProfile(PistonPort port)
    {
        if (port.WidthProfile is not { } profile) return;
        if (string.IsNullOrWhiteSpace(port.WidthProfileSource) || port.WidthProfileSha256 is not { Length: 64 } hash ||
            hash.Any(ch => !Uri.IsHexDigit(ch)))
            throw new ArgumentException("El perfil de ancho requiere nombre de fuente y SHA-256 para su trazabilidad.");
        if (profile.Count < 2 || profile[0].HeightM != 0 || profile[^1].HeightM != port.HeightM)
            throw new ArgumentException("El perfil de ancho debe cubrir exactamente 0–altura de lumbrera [m].");
        double previous = -1;
        foreach (var point in profile)
        {
            if (!double.IsFinite(point.HeightM) || !double.IsFinite(point.WidthM) || point.HeightM <= previous ||
                point.HeightM < 0 || point.HeightM > port.HeightM || point.WidthM < 0 || point.WidthM > port.WidthM)
                throw new ArgumentException("El contorno requiere alturas crecientes y anchos entre cero y el ancho agregado [m].");
            previous = point.HeightM;
        }
    }

    private static void ValidateExpansionSegments(IReadOnlyList<ExpansionSegment>? segments, double totalLengthM,
        double finalDiameterM, string label)
    {
        if (segments is null) return;
        if (segments.Count is < 1 or > 8)
            throw new ArgumentException($"La segmentación del {label} requiere de 1 a 8 tramos.");
        double length = 0;
        foreach (var segment in segments)
        {
            if (segment is null || !double.IsFinite(segment.LengthM + segment.EndDiameterM) ||
                segment.LengthM is <= 0 or > .8 || segment.EndDiameterM is < .012 or > .18)
                throw new ArgumentException($"Cada tramo del {label} requiere longitud positiva y diámetro de salida entre 12 y 180 mm.");
            length += segment.LengthM;
        }
        if (Math.Abs(length - totalLengthM) > 1e-9)
            throw new ArgumentException($"Los tramos del {label} deben sumar la longitud total declarada.");
        if (Math.Abs(segments[^1].EndDiameterM - finalDiameterM) > 1e-9)
            throw new ArgumentException($"El último tramo del {label} debe terminar en el diámetro declarado de la sección siguiente.");
    }

    private static void ValidatePortsV4Map(DischargeMap map)
    {
        if (!map.SupportsPortContract("port_open_area"))
            throw new ArgumentException("El mapa de cara transfer requiere un contrato de puerto compatible con port_open_area.");
    }

    private static void ValidateAggregateTransferMap(DischargeMap? map, bool reverse)
    {
        if (map is null) return;
        if (!string.Equals(map.Metadata.CompatibleModel, "two-stroke-0d-isentropic-nozzle", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(map.Metadata.ReferenceArea, "port_open_area", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(map.Metadata.PressureConvention, DischargeMap.NozzlePressureConvention, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("El mapa Cd del transfer agregado requiere el contrato two-stroke-0d-isentropic-nozzle, port_open_area y presión de estancamiento aguas arriba a estática aguas abajo.");
        string expected = reverse ? "reverse" : "forward";
        if (!string.Equals(map.Metadata.Direction, expected, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(map.Metadata.Direction, "both", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"El mapa Cd del transfer agregado no declara el sentido {expected}.");
    }

    internal static void ValidateScavengingOperatingProfile(TwoStrokeBlairProfile? profile)
    {
        if (profile is { GeometricRouting: null } &&
            profile.Source.Reference.StartsWith("GeometricScavenging2T (", StringComparison.Ordinal))
            throw new ModelDomainException("Perfil geométrico de desarrollo sin ruta de desplazamiento. Regénere el perfil con la geometría y las condiciones del banco.");
    }

    internal double FirstExhaustOpening(int rpm)
    {
        double first = EffectiveExhaustPort(rpm).Opening(Geometry);
        if (AdvancedExhaust is { } advanced)
            foreach (var aux in advanced.Auxiliary)
            {
                var port = Powervalve is { AppliesToAuxiliary: true } valve ? valve.ApplyTo(aux.Port, rpm) : aux.Port;
                first = Math.Min(first, port.Opening(Geometry));
            }
        return first;
    }

    internal void ValidateOperatingPoint(int rpm)
    {
        if (EntrainmentCombustion is not null)
            throw new ModelDomainException("Entrainment experimental disponible en banco desacoplado. Para simular el proyecto, seleccione Wiebe o MK.");
        ValidateScavengingOperatingProfile(CustomBlairProfile);

        if (Combustion.PartialOxidation is null && Combustion.AirFuelRatio < SpeciesThermodynamics.StoichiometricAfr * (1 - 1e-10))
            throw new ModelDomainException($"{rpm} RPM: la oxidación parcial de mezclas ricas está fuera de dominio del modelo 2T.");
        double opening = FirstExhaustOpening(rpm);
        double start = 360 - Combustion.AdvanceDeg + 6 * rpm * Combustion.DelayS;
        double end = TwoZoneEntrainment is not null ? 360 + opening : start + Combustion.CrankDuration(rpm);
        if (start <= 360 - opening || end >= 360 + opening + 1e-10)
            throw new ModelDomainException(
                $"A {rpm} RPM, la combustión prevista ({start:F2}–{end:F2}°) sale del tramo con lumbreras cerradas ({360 - opening:F2}–{360 + opening:F2}°).");
        if (TransferCombustionWindowError(start,end) is { } error)
            throw new ModelDomainException($"{rpm} RPM: {error}");
    }

    /// <summary>Unwrapped interval of a moving face, including inherited window phase.</summary>
    internal static (double Open, double Close) TransferFaceWindow(CylinderGeometry geometry, PistonPort window, double phase)
    {
        double opening = window.Opening(geometry);
        return (opening-phase,360-opening-phase);
    }

    internal string? TransferCombustionWindowError(double start, double end)
    {
        if (DryMotoring || Combustion.BurnFraction == 0 || IndependentTransfers is not { } transfers) return null;
        for (int i=0; i<transfers.Paths.Count; i++)
        {
            var path = transfers.Paths[i];
            var (opens,closes) = TransferFaceWindow(Geometry,path.CylinderFace ?? Transfer,path.CylinderPhaseDeg);
            for (int turn=-1;turn<=2;turn++)
                if (start <= closes+360*turn && end >= opens+360*turn)
                    return $"Combustión fuera del intervalo cerrado de la cara cilindro del transfer {i+1}.";
        }
        return null;
    }

    private static void Check(double value, double min, double max, string label)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentException($"{label}: {min:G5}–{max:G5} en unidades SI.");
    }
}

public readonly record struct PortWidthPoint(double HeightM, double WidthM);

public sealed record TransferDuctPath(DuctGeometry Geometry, double AreaFraction)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TransferJetGeometry? Jet { get; init; }
    /// <summary>Optional independent crankcase-face window; null preserves the legacy shared-window geometry.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PistonPort? CrankcaseFace { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PistonPort? CylinderFace { get; init; }
    /// <summary>Positive phase advances local piston travel; opening event is shifted by the opposite amount.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double CrankcasePhaseDeg { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double CylinderPhaseDeg { get; init; }
}

public sealed class TransferDuctSet : IEquatable<TransferDuctSet>
{
    [JsonConstructor]
    public TransferDuctSet(IReadOnlyList<TransferDuctPath> paths) => Paths = paths?.ToArray() ??
        throw new ArgumentNullException(nameof(paths));

    public IReadOnlyList<TransferDuctPath> Paths { get; }
    public bool Equals(TransferDuctSet? other) => other is not null && Paths.SequenceEqual(other.Paths);
    public override bool Equals(object? obj) => obj is TransferDuctSet other && Equals(other);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var path in Paths) hash.Add(path);
        return hash.ToHashCode();
    }
}
