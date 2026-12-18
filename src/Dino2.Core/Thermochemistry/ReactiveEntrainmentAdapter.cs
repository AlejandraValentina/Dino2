using Dino2.Core.Combustion;
using Dino2.Core.FourStroke;

namespace Dino2.Core.Thermochemistry;

internal sealed record ReactiveEntrainmentStep(TwoZoneState State, double Error,
    double PistonWorkJ, double WallHeatJ, EntrainmentTraceSample Sample);

/// <summary>Closed-cylinder adapter used only between reactive SOC and EVO.</summary>
internal static class ReactiveEntrainmentAdapter
{
    private static (double? TurbulenceMPerS, double? IntegralScaleM) CorrelationOverrides(
        FourStrokeConfiguration c, int rpm, TwoZoneState state, TwoZoneOperatingPoint point)
    {
        var settings = c.Thermochemistry!.Entrainment!;
        double? turbulence = null, scale = null;
        if (settings.TurbulenceCorrelation == TurbulenceSpeedCorrelation.MetghalchiKeck1982InletFlow ||
            settings.IntegralLengthModel == IntegralLengthCorrelation.MetghalchiKeck1982ValveLiftDensity)
        {
            double[] fresh = SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio);
            double rhoIntake = c.Intake.PressurePa /
                (SpeciesThermodynamics.GasConstant(fresh) * c.Intake.TemperatureK);
            double rhoUnburned = SpeciesThermodynamics.TotalMass(state.UnburnedSpeciesKg) /
                point.UnburnedVolumeM3;
            if (!(rhoIntake > 0 && rhoUnburned > 0))
                throw new NumericalStateException("Correlación de turbulencia requiere densidad positiva.");
            if (settings.TurbulenceCorrelation == TurbulenceSpeedCorrelation.MetghalchiKeck1982InletFlow)
            {
                double pistonArea = Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4;
                double valveArea = c.IntakeValve.Count * Math.PI * c.IntakeValve.DiameterM * c.IntakeValve.MaximumLiftM;
                double volumetricEfficiency = state.AvailableMassKg /
                    (rhoIntake * c.Geometry.DisplacementM3);
                double inletMeanSpeed = volumetricEfficiency * pistonArea / valveArea *
                    (2 * c.Geometry.StrokeM * rpm / 60);
                turbulence = .08 * inletMeanSpeed * Math.Sqrt(rhoUnburned / rhoIntake);
            }
            if (settings.IntegralLengthModel == IntegralLengthCorrelation.MetghalchiKeck1982ValveLiftDensity)
                scale = .8 * c.IntakeValve.MaximumLiftM * Math.Pow(rhoIntake / rhoUnburned, .75);
        }
        return (turbulence, scale);
    }

    internal static ReactiveEntrainmentStep Advance(FourStrokeConfiguration c, int rpm,
        TwoZoneState accepted, double angle, double stepDeg, double relativeTolerance, double residualFraction,
        double initialFuelKg)
    {
        int n = accepted.UnburnedSpeciesKg.Length;
        double dt = stepDeg / (6.0 * rpm);
        TwoZoneForcing Force(double elapsed, TwoZoneState state)
        {
            double a = angle + elapsed * 6 * rpm;
            var position = SliderCrank.At(c.Geometry, a);
            double area = Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4;
            var point = TwoZoneThermodynamics.Resolve(state, position.VolumeM3);
            double height = position.VolumeM3 / area;
            double kernel = c.Thermochemistry!.Entrainment!.KernelRadiusToBore * c.Geometry.BoreM;
            var chamber = new CylindricalChamber(c.Geometry.BoreM, height);
            double center = Math.Clamp(height - Math.Min(kernel, .001), 0, height);
            double residual = residualFraction;
            double phi = SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio;
            var (turbulenceOverride, scaleOverride) = CorrelationOverrides(c, rpm, state, point);
            var coupling = EntrainmentTwoZoneCoupler.Evaluate(state, position.VolumeM3, chamber,
                center, phi, residual, 2 * c.Geometry.StrokeM * rpm / 60, c.Thermochemistry.Entrainment,
                turbulenceOverride, scaleOverride);
            if (coupling.Status != EntrainmentCouplingStatus.InsideDomain)
                throw new ModelDomainException($"Entrainment fuera de dominio a {a:F4}°: {coupling.Status}; " +
                    $"Tu={point.UnburnedTemperatureK:G6} K, p={point.PressurePa:G6} Pa, phi={phi:G5}, " +
                    $"residuo={residual:G5}, correlación={c.Thermochemistry.Entrainment.LaminarCorrelation}.");
            double bulk = (point.UnburnedTemperatureK * point.UnburnedVolumeM3 +
                point.BurnedTemperatureK * point.BurnedVolumeM3) / position.VolumeM3;
            double wall = c.Thermal.HohenbergMultiplier * LossModels.HeatTransferCoefficient(
                position.VolumeM3, point.PressurePa, bulk, 2 * c.Geometry.StrokeM * rpm / 60) *
                position.WettedAreaM2 * (bulk - c.Thermal.WallTemperatureK);
            double qU = position.VolumeM3 > 0 ? -wall * point.UnburnedVolumeM3 / position.VolumeM3 : 0;
            double qB = position.VolumeM3 > 0 ? -wall * point.BurnedVolumeM3 / position.VolumeM3 : 0;
            double tolerance = Math.Max(1e-12, 1e-8 * Math.Max(c.IntakeValve.MaximumLiftM, c.ExhaustValve.MaximumLiftM));
            if (ValveFlow.Lift(c.IntakeValve, a) > tolerance || ValveFlow.Lift(c.ExhaustValve, a) > tolerance)
                throw new ModelDomainException($"El cilindro no está cerrado durante entrainment a {a:F4}°.");
            double laminarBurnRate = c.Thermochemistry.Entrainment!.BurningFormulation ==
                EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder
                ? coupling.UnburnedDensityKgPerM3 * coupling.FlameAreaM2 * coupling.LaminarSpeedMPerS : 0;
            return new(position.VolumeM3, position.VolumeDerivativeM3PerDeg * 6 * rpm,
                qU, qB, coupling.EntrainmentRateKgPerS, coupling.BurnUpTimeS, laminarBurnRate);
        }
        var full = TwoZoneThermodynamics.AdvanceRk4Variable(accepted, Force, dt);
        var midpoint = TwoZoneThermodynamics.AdvanceRk4Variable(accepted, Force, dt / 2);
        var half = TwoZoneThermodynamics.AdvanceRk4Variable(midpoint, (t, s) => Force(dt / 2 + t, s), dt / 2);
        double endVolume = SliderCrank.At(c.Geometry, angle + stepDeg).VolumeM3;
        var pFull = TwoZoneThermodynamics.Resolve(full, endVolume);
        var pHalf = TwoZoneThermodynamics.Resolve(half, endVolume);
        double error = Math.Abs(pHalf.PressurePa - pFull.PressurePa) /
            (relativeTolerance * Math.Max(1e5, pHalf.PressurePa));
        void Compare(double x, double y, double scale) => error = Math.Max(error,
            Math.Abs(x - y) / (relativeTolerance * (scale + Math.Max(Math.Abs(x), Math.Abs(y)))));
        for (int i = 0; i < n; i++) { Compare(half.UnburnedSpeciesKg[i], full.UnburnedSpeciesKg[i], 1e-7); Compare(half.BurnedSpeciesKg[i], full.BurnedSpeciesKg[i], 1e-7); }
        Compare(half.UnburnedInternalEnergyJ, full.UnburnedInternalEnergyJ, 1);
        Compare(half.BurnedInternalEnergyJ, full.BurnedInternalEnergyJ, 1);
        Compare(half.EntrainedMassKg, full.EntrainedMassKg, 1e-8);
        Compare(half.BurnedMassKg, full.BurnedMassKg, 1e-8);
        var midForce = Force(dt / 2, midpoint);
        var mid = TwoZoneThermodynamics.Resolve(midpoint, midForce.VolumeM3);
        var endForce = Force(dt, half);
        var startForce = Force(0, accepted);
        var start = TwoZoneThermodynamics.Resolve(accepted, startForce.VolumeM3);
        var end = TwoZoneThermodynamics.Resolve(half, endForce.VolumeM3);
        double work = dt / 6 * (start.PressurePa * startForce.VolumeRateM3PerS +
            4 * mid.PressurePa * midForce.VolumeRateM3PerS + end.PressurePa * endForce.VolumeRateM3PerS);
        double wall = dt / 6 * (-(startForce.HeatToUnburnedW + startForce.HeatToBurnedW) -
            4 * (midForce.HeatToUnburnedW + midForce.HeatToBurnedW) -
            (endForce.HeatToUnburnedW + endForce.HeatToBurnedW));
        var finalPoint = TwoZoneThermodynamics.Resolve(half, endVolume);
        var finalOverrides = CorrelationOverrides(c, rpm, half, finalPoint);
        var geometry = EntrainmentTwoZoneCoupler.Evaluate(half, endVolume,
            new(c.Geometry.BoreM, endVolume / (Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4)),
            Math.Max(1e-9, endVolume / (Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4) - Math.Min(.001, c.Thermochemistry!.Entrainment!.KernelRadiusToBore * c.Geometry.BoreM)),
            SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio, 0,
            2 * c.Geometry.StrokeM * rpm / 60, c.Thermochemistry.Entrainment,
            finalOverrides.TurbulenceMPerS, finalOverrides.IntegralScaleM);
        double pendingMass = SpeciesThermodynamics.TotalMass(half.PendingFreshSpeciesKg);
        double burnRate = TwoZoneThermodynamics.Evaluate(half, endForce)[3 * n + 3];
        double fuelRate = pendingMass > 1e-14 ? burnRate * half.PendingFreshSpeciesKg[0] / pendingMass : 0;
        double oxygenRemaining = half.UnburnedSpeciesKg[1] + half.BurnedSpeciesKg[1];
        var sample = new EntrainmentTraceSample(angle + stepDeg, finalPoint.PressurePa,
            finalPoint.UnburnedTemperatureK, finalPoint.BurnedTemperatureK,
            finalPoint.UnburnedVolumeM3, finalPoint.BurnedVolumeM3, half.EntrainedMassKg,
            half.BurnedMassKg, burnRate,
            geometry.FlameAreaM2, geometry.FlameRadiusM, geometry.TouchesHead, geometry.TouchesPiston,
            geometry.TouchesLiner, work, wall, Math.Max(0, initialFuelKg - half.UnburnedSpeciesKg[0] - half.BurnedSpeciesKg[0]))
        {
            AvailableMassKg = half.AvailableMassKg,
            PendingMassKg = pendingMass,
            AvailableFuelKg = initialFuelKg,
            RemainingOxygenKg = oxygenRemaining,
            UnburnedDensityKgPerM3 = geometry.UnburnedDensityKgPerM3,
            LaminarSpeedMPerS = geometry.LaminarSpeedMPerS,
            TurbulenceIntensityMPerS = geometry.TurbulenceSpeedMPerS,
            EffectiveFlameSpeedMPerS = geometry.EffectiveFlameSpeedMPerS,
            IntegralScaleM = geometry.IntegralScaleM,
            BurnUpTimeS = geometry.BurnUpTimeS,
            EntrainmentRateKgPerS = geometry.EntrainmentRateKgPerS,
            FuelConsumptionRateKgPerS = fuelRate,
            ChemicalHeatReleaseW = fuelRate * SpeciesThermodynamics.LowerHeatingValue,
            CorrelationDomain = geometry.Status.ToString()
        };
        return new(half, error, work, wall, sample);
    }
}
