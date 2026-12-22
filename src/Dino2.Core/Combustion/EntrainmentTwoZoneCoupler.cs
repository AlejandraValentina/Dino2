using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Combustion;

public enum EntrainmentBurningFormulation
{
    PendingFirstOrder = 0,
    LaminarSurfacePlusPendingFirstOrder = 1
}

public enum LaminarFlameSpeedCorrelation
{
    MetghalchiKeck1982Isooctane = 0,
    Metghalchi1977ThesisIsooctaneStoichiometric = 1
}

public enum TurbulenceSpeedCorrelation
{
    MeanPistonSpeedMultiplier = 0,
    MetghalchiKeck1982InletFlow = 1
}

public enum IntegralLengthCorrelation
{
    FixedBoreFraction = 0,
    MetghalchiKeck1982ValveLiftDensity = 1
}

public sealed record EntrainmentCouplingParameters(double TurbulenceToMeanPistonSpeed,
    double IntegralScaleToBore, double KernelRadiusToBore, int GeometryIntervals = 128,
    EntrainmentBurningFormulation BurningFormulation = EntrainmentBurningFormulation.PendingFirstOrder,
    LaminarFlameSpeedCorrelation LaminarCorrelation = LaminarFlameSpeedCorrelation.MetghalchiKeck1982Isooctane)
{
    public TurbulenceSpeedCorrelation TurbulenceCorrelation { get; init; } = TurbulenceSpeedCorrelation.MeanPistonSpeedMultiplier;
    public IntegralLengthCorrelation IntegralLengthModel { get; init; } = IntegralLengthCorrelation.FixedBoreFraction;

    public void Validate()
    {
        if (!double.IsFinite(TurbulenceToMeanPistonSpeed) || TurbulenceToMeanPistonSpeed < 0 ||
            !double.IsFinite(IntegralScaleToBore) || IntegralScaleToBore <= 0 ||
            !double.IsFinite(KernelRadiusToBore) || KernelRadiusToBore <= 0 ||
            GeometryIntervals is < 8 or > 4096 || !Enum.IsDefined(BurningFormulation) ||
            !Enum.IsDefined(LaminarCorrelation) || !Enum.IsDefined(TurbulenceCorrelation) || !Enum.IsDefined(IntegralLengthModel))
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
        double residualFraction, double meanPistonSpeedMPerS, EntrainmentCouplingParameters parameters,
        double? turbulenceSpeedOverrideMPerS = null, double? integralScaleOverrideM = null)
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
        // An exhausted unburned zone (massU <= 1e-14, the same threshold Resolve and
        // the zero-rate branch below use) holds no fresh mixture to entrain. Resolve
        // substitutes the burned-gas temperature there, so the empirical correlation
        // domain must not be checked against that substituted value. The entrainment
        // rate is zero in this case and pending mixture keeps burning through the
        // burn-up time, so combustion is not cancelled. The domain guard still applies
        // whenever fresh mass exists.
        bool inCorrelationDomain = massU <= 1e-14 || parameters.LaminarCorrelation switch
        {
            LaminarFlameSpeedCorrelation.MetghalchiKeck1982Isooctane =>
                ConditionedBurn.IsWithinPracticalRange(point.UnburnedTemperatureK, point.PressurePa,
                    equivalenceRatio, residualFraction),
            LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric =>
                ConditionedBurn.IsWithinMetghalchi1977IsooctaneRange(point.UnburnedTemperatureK,
                    point.PressurePa, equivalenceRatio, residualFraction),
            _ => false
        };
        if (!inCorrelationDomain)
            return new(EntrainmentCouplingStatus.OutsideCorrelationDomain, rho, double.NaN, double.NaN,
                double.NaN, parameters.IntegralScaleToBore * chamber.BoreM, double.NaN, double.NaN,
                double.NaN, double.NaN, double.NaN, double.NaN, false, false, false);

        // Exhausted unburned zone (massU <= 1e-14): there is no fresh mixture to
        // entrain (rate is zero below), but sl is still evaluated at the substituted
        // burned-gas temperature (~2009 K in the REG-SCI-01 case), far outside the
        // 350-700 K practical range. ConditionedBurn.LaminarSpeed (Metghalchi & Keck
        // 1982) has no upper temperature bound, so sl is a power-law extrapolation and
        // tau = scale/sl is correspondingly shortened (roughly an order of magnitude or
        // more versus any in-range fresh temperature). This is acceptable only as a
        // non-cancelling closure: entrainment is zero, and pending mixture keeps
        // burning first-order through this tau (TwoZoneThermodynamics burn-up rate).
        // The extrapolated magnitude is unvalidated and uncertain; it is not a physical
        // fresh-mixture flame speed. The 1977 correlation instead rejects temperatures
        // above 750 K. Documentation only; no physics, domain range or tolerance is
        // changed here.
        double flameTemperature = massU > 1e-14 ? point.UnburnedTemperatureK : point.BurnedTemperatureK;
        double sl = parameters.LaminarCorrelation switch
        {
            LaminarFlameSpeedCorrelation.MetghalchiKeck1982Isooctane =>
                ConditionedBurn.LaminarSpeed(flameTemperature, point.PressurePa, equivalenceRatio, residualFraction),
            LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric =>
                massU > 1e-14
                    ? ConditionedBurn.Metghalchi1977IsooctaneSpeed(flameTemperature, point.PressurePa, equivalenceRatio, residualFraction)
                    : ExhaustedMetghalchi1977Closure(point, residualFraction),
            _ => throw new ArgumentOutOfRangeException(nameof(parameters.LaminarCorrelation))
        };
        if ((turbulenceSpeedOverrideMPerS is double ut && (!double.IsFinite(ut) || ut < 0)) ||
            (integralScaleOverrideM is double lt && (!double.IsFinite(lt) || lt <= 0)))
            throw new ArgumentOutOfRangeException(nameof(turbulenceSpeedOverrideMPerS));
        double turbulence = turbulenceSpeedOverrideMPerS ?? parameters.TurbulenceToMeanPistonSpeed * meanPistonSpeedMPerS;
        double flameSpeed = sl + turbulence;
        double scale = integralScaleOverrideM ?? parameters.IntegralScaleToBore * chamber.BoreM;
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

    // Exhausted unburned zone with the 1977 stoichiometric fit: there is no fresh
    // mixture to entrain (rate is zero above), but Resolve substitutes a burned-gas
    // temperature and a common pressure that may lie outside the thesis fit domain
    // (298-750 K, 0.4-40 atm, phi=1, residual 0-0.2). This closure projects that
    // state onto the fit domain and uses phi=1, the only condition of the fit. The
    // returned sl is a numerical closure, not a physical flame speed at the burned
    // temperature; it keeps tau=scale/sl finite and positive so pending mixture
    // continues burning first-order. Its timing is uncertain relative to any
    // extrapolated or in-range fresh value. Fresh-mixture calls keep the domain
    // guard and the original 1977 evaluation above.
    private static double ExhaustedMetghalchi1977Closure(TwoZoneOperatingPoint point, double residualFraction) =>
        ConditionedBurn.Metghalchi1977IsooctaneSpeed(
            Math.Clamp(point.BurnedTemperatureK, 298, 750),
            Math.Clamp(point.PressurePa, .4 * 101325, 40 * 101325),
            1,
            Math.Clamp(residualFraction, 0, .2));
}
