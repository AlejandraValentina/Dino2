using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

namespace Dino2.Desktop;

internal sealed record CycleEvent(string Name, double Start, double Duration);

internal sealed record CycleReading(double Angle, double Volume, double Pressure, double Temperature, double Mass,
    double IntakeFlow, double TransferFlow, double ExhaustFlow, double? CasePressure = null, double? CaseVolume = null,
    double? ReedLift = null, double? FreshMass = null, double? Heat = null,
    double? IntakeArea = null, double? TransferArea = null, double? ExhaustArea = null,
    IReadOnlyList<TransferFaceArea>? TransferFaces = null);

internal sealed class CyclePresentation
{
    internal required CylinderGeometry Geometry { get; init; }
    internal required int Period { get; init; }
    internal required int Rpm { get; init; }
    internal required IReadOnlyList<CycleEvent> Events { get; init; }
    internal required IReadOnlyList<CycleReading> Readings { get; init; }
    internal FourStrokeConfiguration? Four { get; init; }
    internal TwoStrokeConfiguration? Two { get; init; }
    internal bool Historical { get; init; }
    internal double? TrappedMassKg { get; init; }
    internal double? ResidualFraction { get; init; }
    internal double? Filling { get; init; }

    internal static double Wrap(double angle, double period) => ((angle % period) + period) % period;
    internal static bool Applies(CycleEvent item, double angle, int period) =>
        item.Duration > 0 && Wrap(angle - item.Start, period) < item.Duration;

    internal CycleReading? Sample(double angle)
    {
        if (Readings.Count == 0) return null;
        int low = 0, high = Readings.Count;
        while (low < high)
        {
            int center = low + (high - low) / 2;
            if (Readings[center].Angle < angle) low = center + 1;
            else high = center;
        }
        if (Period == 720)
        {
            if (low == 0) return Readings[0];
            if (low == Readings.Count) return Readings[^1];
            return angle - Readings[low - 1].Angle <= Readings[low].Angle - angle ? Readings[low - 1] : Readings[low];
        }
        var before = low == 0 ? Readings[^1] : Readings[low - 1];
        var after = low == Readings.Count ? Readings[0] : Readings[low];
        return Wrap(angle - before.Angle, Period) < Wrap(after.Angle - angle, Period) ? before : after;
    }

    internal static CyclePresentation Build(FourStrokeConfiguration c, FourStrokePoint? point)
    {
        int rpm = point?.Rpm ?? c.Speeds.Start;
        double? duration = c.Thermochemistry?.BurnLaw == BurnLaw.ConditionScaledWiebe
            ? point?.Chemistry?.BurnDurationDeg
            : c.Combustion.CrankDuration(rpm);
        var events = new List<CycleEvent>
        {
            new("Admisión", c.IntakeValve.OpensDeg, c.IntakeValve.ClosesDeg - c.IntakeValve.OpensDeg),
            new("Escape", c.ExhaustValve.OpensDeg, c.ExhaustValve.ClosesDeg - c.ExhaustValve.OpensDeg),
            new("Chispa", 360 - c.Combustion.SparkAdvanceDeg, 0)
        };
        if (duration is double d && c.OperatingPointError(rpm) is null && c.Combustion.HeatReleaseEfficiency > 0 &&
            (point is null || point.HeatReleasedJ > 0))
            events.Add(new("Combustión", c.Combustion.CrankIgnition(rpm), d));
        double? trapped = point?.Trace.Where(s => Math.Abs(s.AngleDeg - c.IntakeValve.ClosesDeg) <= 1e-6)
            .Select(s => (double?)s.MassKg).FirstOrDefault();
        return new()
        {
            Geometry = c.Geometry, Period = 720, Rpm = rpm, Four = c, Events = events, TrappedMassKg = trapped,
            ResidualFraction = point?.Chemistry?.SocResidualFraction, Filling = point?.VolumetricEfficiency,
            Readings = point?.Trace.Select(s => new CycleReading(s.AngleDeg, s.VolumeM3, s.PressurePa, s.TemperatureK,
                s.MassKg, s.IntakeFlowKgPerS, 0, -s.ExhaustFlowKgPerS, FreshMass: s.FreshMassKg, Heat: s.HeatReleasedJ,
                IntakeArea: s.IntakeEffectiveAreaM2, ExhaustArea: s.ExhaustEffectiveAreaM2)).ToArray() ?? []
        };
    }

    internal static CyclePresentation Build(TwoStrokeConfiguration c, TwoStrokePoint? point, bool historical)
    {
        int rpm = point?.Rpm ?? c.Speeds.Start;
        double open = c.Exhaust.Opening(c.Geometry), transfer = c.Transfer.Opening(c.Geometry);
        var events = new List<CycleEvent> { new("Escape", open, 360 - 2 * open) };
        if (c.IndependentTransfers is { } ducts)
        {
            for (int i = 0; i < ducts.Paths.Count; i++)
            {
                var path = ducts.Paths[i];
                double start = (path.CylinderFace ?? c.Transfer).Opening(c.Geometry);
                events.Add(new($"Transfer {i + 1}", start - path.CylinderPhaseDeg, 360 - 2 * start));
            }
        }
        else events.Add(new("Transfer", transfer, 360 - 2 * transfer));
        if (!c.DryMotoring && c.Combustion.BurnFraction > 0)
        {
            events.Add(new("Chispa", 360 - c.Combustion.AdvanceDeg, 0));
            double start = 360 - c.Combustion.AdvanceDeg + 6 * rpm * c.Combustion.DelayS;
            double duration = point?.CombustionCorrelation?.DurationDeg ??
                c.Combustion.DurationDeg ?? 6 * rpm * c.Combustion.DurationS;
            if ((point is null || point.FuelBurnedKg > 0) && start > 360 - open && start + duration < 360 + open)
                events.Add(new("Combustión", start, duration));
        }
        return new()
        {
            Geometry = c.Geometry, Period = 360, Rpm = rpm, Two = c, Events = events, Historical = historical,
            TrappedMassKg = point is null ? null : point.FreshTrappedKg + point.ResidualMassKg,
            ResidualFraction = point is not null && point.FreshTrappedKg + point.ResidualMassKg > 0
                ? point.ResidualMassKg / (point.FreshTrappedKg + point.ResidualMassKg) : null,
            Filling = point?.ChargingEfficiency,
            Readings = point?.Trace.Select(s => new CycleReading(Wrap(s.AngleDeg, 360), s.CylinderVolumeM3, s.CylinderPressurePa,
                s.CylinderTemperatureK, s.CylinderMassKg, s.ReedKgPerS, s.TransferKgPerS, s.ExhaustOutKgPerS,
                s.CrankcasePressurePa, s.CrankcaseVolumeM3, c.Reed.DynamicLeaf is null ? null : s.ReedLiftM, s.FreshCylinderKg,
                s.HeatReleaseJPerDegree, s.ReedEffectiveAreaM2, s.TransferEffectiveAreaM2, s.ExhaustEffectiveAreaM2, s.TransferFaceAreas))
                .OrderBy(s => s.Angle).DistinctBy(s => s.Angle).ToArray() ?? []
        };
    }
}
