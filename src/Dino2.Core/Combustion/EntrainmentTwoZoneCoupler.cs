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
/// by the declared cylindrical chamber. The second zone contains all mass that
/// crossed the flame, both pending fresh mixture and products. Its complete
/// volume therefore equals the front's enclosed volume; adding pending mass a
/// second time would double count it.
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
        double massU = SpeciesThermodynamics.TotalMass(state.UnburnedSpeciesKg);
        double rho = massU > 1e-14 ? massU / point.UnburnedVolumeM3 : 0;
        if (!double.IsFinite(rho) || rho < 0)
            throw new InvalidOperationException("Invalid unburned-zone density.");
        if (!ConditionedBurn.IsWithinPracticalRange(point.UnburnedTemperatureK, point.PressurePa,
                equivalenceRatio, residualFraction))
            return new(EntrainmentCouplingStatus.OutsideCorrelationDomain, rho, double.NaN, double.NaN,
                double.NaN, parameters.IntegralScaleToBore * chamber.BoreM, double.NaN, double.NaN,
                double.NaN, double.NaN, double.NaN, double.NaN, false, false, false);

        double flameTemperature = massU > 1e-14 ? point.UnburnedTemperatureK : point.BurnedTemperatureK;
        double sl = ConditionedBurn.LaminarSpeed(flameTemperature, point.PressurePa,
            equivalenceRatio, residualFraction);
        double turbulence = parameters.TurbulenceToMeanPistonSpeed * meanPistonSpeedMPerS;
        double flameSpeed = sl + turbulence;
        double scale = parameters.IntegralScaleToBore * chamber.BoreM;
        double tau = scale / sl;
        double target = point.BurnedVolumeM3;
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
        double kernelVolumeTolerance = Math.Max(1e-24, 1e-8 * Math.Max(target, atKernel.SweptVolumeM3));
        if (target + kernelVolumeTolerance < atKernel.SweptVolumeM3)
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
        double rate = massU > 1e-14 ? rho * geometry.FrontAreaM2 * flameSpeed : 0;
        double tol = Math.Max(1e-8, 2e-4 * chamber.BoreM);
        var contacts = ConfinedFlameGeometry.Contacts(chamber,
            new(0, 0, flameCenterHeightM, radius), tol);
        return new(EntrainmentCouplingStatus.InsideDomain, rho, sl, turbulence, flameSpeed, scale,
            rate, tau, target, radius, geometry.FrontAreaM2, geometry.SweptVolumeM3 - target,
            contacts.Head, contacts.Piston, contacts.Liner);
    }
}
