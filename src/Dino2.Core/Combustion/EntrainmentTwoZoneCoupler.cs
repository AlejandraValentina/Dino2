using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Combustion;

public sealed record EntrainmentCouplingParameters(double TurbulenceToMeanPistonSpeed,
    double IntegralScaleToBore, double KernelRadiusToBore, int GeometryIntervals = 128)
{
    public void Validate()
    {
        if (!double.IsFinite(TurbulenceToMeanPistonSpeed) || TurbulenceToMeanPistonSpeed < 0 ||
            !double.IsFinite(IntegralScaleToBore) || IntegralScaleToBore <= 0 ||
            !double.IsFinite(KernelRadiusToBore) || KernelRadiusToBore <= 0 ||
            GeometryIntervals is < 8 or > 4096)
            throw new ArgumentException("Invalid declared entrainment coupling parameters.");
    }
}

public enum EntrainmentCouplingStatus { InsideDomain, OutsideCorrelationDomain, GeometryNotRepresentable }

public sealed record EntrainmentCouplingResult(EntrainmentCouplingStatus Status,
    double UnburnedDensityKgPerM3, double LaminarSpeedMPerS, double TurbulenceSpeedMPerS,
    double EffectiveFlameSpeedMPerS, double IntegralScaleM, double EntrainmentRateKgPerS,
    double BurnUpTimeS, double TargetEnclosedVolumeM3, double FlameRadiusM,
    double FlameAreaM2, double GeometricVolumeResidualM3, bool TouchesHead, bool TouchesPiston,
    bool TouchesLiner);

/// <summary>
/// Links the common-pressure two-zone state to a centered spherical front clipped
/// by the declared cylindrical chamber. Pending entrained fresh mixture occupies
/// its own fresh-density volume in addition to the burned-gas volume; it is not
/// equated with the flame's total swept volume alone.
/// </summary>
public static class EntrainmentTwoZoneCoupler
{
    public static EntrainmentCouplingResult Evaluate(TwoZoneState state, double totalVolumeM3,
        CylindricalChamber chamber, double flameCenterHeightM, double equivalenceRatio,
        double residualFraction, double meanPistonSpeedMPerS, EntrainmentCouplingParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(state); ArgumentNullException.ThrowIfNull(chamber);
        ArgumentNullException.ThrowIfNull(parameters);
        state.Validate(); chamber.Validate(); parameters.Validate();
        if (!double.IsFinite(flameCenterHeightM) || flameCenterHeightM < 0 || flameCenterHeightM > chamber.HeightM ||
            !double.IsFinite(meanPistonSpeedMPerS) || meanPistonSpeedMPerS < 0)
            throw new ArgumentOutOfRangeException(nameof(flameCenterHeightM));

        var point = TwoZoneThermodynamics.Resolve(state, totalVolumeM3);
        double rho = SpeciesThermodynamics.TotalMass(state.UnburnedSpeciesKg) / point.UnburnedVolumeM3;
        if (!double.IsFinite(rho) || rho <= 0)
            throw new InvalidOperationException("Entrainment requires a positive unburned-zone inventory and density.");
        if (!ConditionedBurn.IsWithinPracticalRange(point.UnburnedTemperatureK, point.PressurePa,
                equivalenceRatio, residualFraction))
            return new(EntrainmentCouplingStatus.OutsideCorrelationDomain, rho, double.NaN, double.NaN,
                double.NaN, parameters.IntegralScaleToBore * chamber.BoreM, double.NaN, double.NaN,
                double.NaN, double.NaN, double.NaN, double.NaN, false, false, false);

        double sl = ConditionedBurn.LaminarSpeed(point.UnburnedTemperatureK, point.PressurePa,
            equivalenceRatio, residualFraction);
        double turbulence = parameters.TurbulenceToMeanPistonSpeed * meanPistonSpeedMPerS;
        double flameSpeed = sl + turbulence;
        double scale = parameters.IntegralScaleToBore * chamber.BoreM;
        double tau = scale / sl;
        double pending = state.EntrainmentMass.PendingBurnKg;
        double target = point.BurnedVolumeM3 + pending / rho;
        double fullVolume = Math.PI * chamber.BoreM * chamber.BoreM / 4 * chamber.HeightM;
        double maxRadius = 2 * Math.Sqrt(chamber.BoreM * chamber.BoreM / 4 + chamber.HeightM * chamber.HeightM);
        var atMax = ConfinedFlameGeometry.Evaluate(chamber,
            new(0, 0, flameCenterHeightM, maxRadius), parameters.GeometryIntervals);
        if (target < 0 || target > atMax.SweptVolumeM3 + 2e-5 * fullVolume)
            return new(EntrainmentCouplingStatus.GeometryNotRepresentable, rho, sl, turbulence, flameSpeed,
                scale, 0, tau, target, double.NaN, 0, atMax.SweptVolumeM3 - target,
                false, false, false);

        double low = Math.Max(parameters.KernelRadiusToBore * chamber.BoreM, 1e-9);
        var atKernel = ConfinedFlameGeometry.Evaluate(chamber,
            new(0, 0, flameCenterHeightM, low), parameters.GeometryIntervals);
        if (target < atKernel.SweptVolumeM3)
            return new(EntrainmentCouplingStatus.GeometryNotRepresentable, rho, sl, turbulence, flameSpeed,
                scale, 0, tau, target, double.NaN, 0, atKernel.SweptVolumeM3 - target,
                false, false, false);
        double high = maxRadius;
        ConfinedFlameGeometryResult geometry = ConfinedFlameGeometry.Evaluate(chamber,
            new(0, 0, flameCenterHeightM, high), parameters.GeometryIntervals);
        for (int iteration = 0; iteration < 40; iteration++)
        {
            double mid = .5 * (low + high);
            geometry = ConfinedFlameGeometry.Evaluate(chamber,
                new(0, 0, flameCenterHeightM, mid), parameters.GeometryIntervals);
            if (geometry.SweptVolumeM3 < target) low = mid; else high = mid;
        }
        double radius = .5 * (low + high);
        geometry = ConfinedFlameGeometry.Evaluate(chamber,
            new(0, 0, flameCenterHeightM, radius), parameters.GeometryIntervals);
        double rate = rho * geometry.FrontAreaM2 * flameSpeed;
        double tol = Math.Max(1e-8, 2e-4 * chamber.BoreM);
        return new(EntrainmentCouplingStatus.InsideDomain, rho, sl, turbulence, flameSpeed, scale,
            rate, tau, target, radius, geometry.FrontAreaM2, geometry.SweptVolumeM3 - target,
            radius >= chamber.HeightM - flameCenterHeightM - tol,
            radius >= flameCenterHeightM - tol,
            radius + Math.Sqrt(chamber.BoreM * chamber.BoreM / 4) >= chamber.BoreM / 2 - tol);
    }
}
