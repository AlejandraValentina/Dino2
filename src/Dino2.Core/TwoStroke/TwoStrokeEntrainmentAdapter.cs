using Dino2.Core.Combustion;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

internal sealed record TwoStrokeEntrainmentStep(TwoZoneState State, double Error,
    double PistonWorkJ, double WallHeatJ, EntrainmentTraceSample Sample);

public sealed partial class TwoStrokeSimulator
{
    private TwoStrokeEntrainmentStep AdvanceEntrainment(TwoZoneState accepted, double angle,
        double stepDeg, double residualFraction, double initialFuelKg)
    {
        var settings = c.TwoZoneEntrainment!;
        int count = accepted.UnburnedSpeciesKg.Length;
        double dt = stepDeg / dps;
        TwoZoneForcing Force(double elapsed, TwoZoneState state)
        {
            double localAngle = angle + elapsed * dps;
            var piston = SliderCrank.At(c.Geometry, localAngle);
            double area = Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4;
            var point = TwoZoneThermodynamics.Resolve(state, piston.VolumeM3);
            double height = piston.VolumeM3 / area;
            double kernel = settings.KernelRadiusToBore * c.Geometry.BoreM;
            var chamber = new CylindricalChamber(c.Geometry.BoreM, height);
            double center = Math.Max(0, height - Math.Min(kernel, .001));
            var coupling = EntrainmentTwoZoneCoupler.Evaluate(state, piston.VolumeM3, chamber, center,
                SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio,
                residualFraction, meanSpeed, new(settings.TurbulenceToMeanPistonSpeed,
                    settings.IntegralScaleToBore, settings.KernelRadiusToBore, settings.GeometryIntervals,
                    settings.BurningFormulation, settings.LaminarCorrelation));
            if (coupling.Status != EntrainmentCouplingStatus.InsideDomain)
                throw new ModelDomainException($"Entrainment 2T fuera de dominio a {localAngle:F4}°: {coupling.Status}; Tu={point.UnburnedTemperatureK:G6} K, p={point.PressurePa:G6} Pa, phi={SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio:G5}, residuo={residualFraction:G5}, correlación={settings.LaminarCorrelation}.");
            double bulk = (point.UnburnedTemperatureK * point.UnburnedVolumeM3 +
                point.BurnedTemperatureK * point.BurnedVolumeM3) / piston.VolumeM3;
            double wall = c.Thermal.HohenbergMultiplier * LossModels.HeatTransferCoefficient(
                piston.VolumeM3, point.PressurePa, bulk, meanSpeed) * piston.WettedAreaM2 *
                (bulk - c.Thermal.WallTemperatureK);
            double qU = -wall * point.UnburnedVolumeM3 / piston.VolumeM3;
            double qB = -wall * point.BurnedVolumeM3 / piston.VolumeM3;
            double laminarBurnRate = settings.BurningFormulation ==
                EntrainmentBurningFormulation.LaminarSurfacePlusPendingFirstOrder
                ? coupling.UnburnedDensityKgPerM3 * coupling.FlameAreaM2 * coupling.LaminarSpeedMPerS : 0;
            return new(piston.VolumeM3, piston.VolumeDerivativeM3PerDeg * dps,
                qU, qB, coupling.EntrainmentRateKgPerS, coupling.BurnUpTimeS, laminarBurnRate);
        }

        var full = TwoZoneThermodynamics.AdvanceRk4Variable(accepted, Force, dt);
        var midpoint = TwoZoneThermodynamics.AdvanceRk4Variable(accepted, Force, dt / 2);
        var half = TwoZoneThermodynamics.AdvanceRk4Variable(midpoint,
            (t, s) => Force(dt / 2 + t, s), dt / 2);
        double volumeEnd = SliderCrank.At(c.Geometry, angle + stepDeg).VolumeM3;
        var fullPoint = TwoZoneThermodynamics.Resolve(full, volumeEnd);
        var endPoint = TwoZoneThermodynamics.Resolve(half, volumeEnd);
        double error = Math.Abs(endPoint.PressurePa - fullPoint.PressurePa) /
            (settings.RelativeTolerance * Math.Max(1e5, endPoint.PressurePa));
        void Compare(double a, double b, double scale) => error = Math.Max(error,
            Math.Abs(a - b) / (settings.RelativeTolerance * (scale + Math.Max(Math.Abs(a), Math.Abs(b)))));
        for (int i = 0; i < count; i++)
        { Compare(half.UnburnedSpeciesKg[i], full.UnburnedSpeciesKg[i], 1e-7); Compare(half.BurnedSpeciesKg[i], full.BurnedSpeciesKg[i], 1e-7); }
        Compare(half.UnburnedInternalEnergyJ, full.UnburnedInternalEnergyJ, 1);
        Compare(half.BurnedInternalEnergyJ, full.BurnedInternalEnergyJ, 1);
        Compare(half.EntrainedMassKg, full.EntrainedMassKg, 1e-8);
        Compare(half.BurnedMassKg, full.BurnedMassKg, 1e-8);
        var startForce = Force(0, accepted); var startPoint = TwoZoneThermodynamics.Resolve(accepted, startForce.VolumeM3);
        var midForce = Force(dt / 2, midpoint); var midPoint = TwoZoneThermodynamics.Resolve(midpoint, midForce.VolumeM3);
        var endForce = Force(dt, half); var finalPoint = TwoZoneThermodynamics.Resolve(half, endForce.VolumeM3);
        double work = dt / 6 * (startPoint.PressurePa * startForce.VolumeRateM3PerS +
            4 * midPoint.PressurePa * midForce.VolumeRateM3PerS + finalPoint.PressurePa * endForce.VolumeRateM3PerS);
        double heat = dt / 6 * (-(startForce.HeatToUnburnedW + startForce.HeatToBurnedW) -
            4 * (midForce.HeatToUnburnedW + midForce.HeatToBurnedW) -
            (endForce.HeatToUnburnedW + endForce.HeatToBurnedW));
        var finalCoupling = EntrainmentTwoZoneCoupler.Evaluate(half, volumeEnd,
            new(c.Geometry.BoreM, volumeEnd / (Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4)),
            Math.Max(1e-9, volumeEnd / (Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4) - Math.Min(.001, settings.KernelRadiusToBore * c.Geometry.BoreM)),
            SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio, residualFraction,
            meanSpeed, new(settings.TurbulenceToMeanPistonSpeed, settings.IntegralScaleToBore,
                settings.KernelRadiusToBore, settings.GeometryIntervals, settings.BurningFormulation,
                settings.LaminarCorrelation));
        double burnRate = TwoZoneThermodynamics.Evaluate(half, endForce)[3 * count + 3];
        double pendingMass = SpeciesThermodynamics.TotalMass(half.PendingFreshSpeciesKg);
        double fuelRate = pendingMass > 1e-14 ? burnRate * half.PendingFreshSpeciesKg[0] / pendingMass : 0;
        double oxygenRemaining = half.UnburnedSpeciesKg[1] + half.BurnedSpeciesKg[1];
        var sample = new EntrainmentTraceSample(angle + stepDeg, finalPoint.PressurePa,
            finalPoint.UnburnedTemperatureK, finalPoint.BurnedTemperatureK,
            finalPoint.UnburnedVolumeM3, finalPoint.BurnedVolumeM3, half.EntrainedMassKg,
            half.BurnedMassKg, burnRate, finalCoupling.FlameAreaM2, finalCoupling.FlameRadiusM,
            finalCoupling.TouchesHead, finalCoupling.TouchesPiston, finalCoupling.TouchesLiner,
            work, heat, Math.Max(0, initialFuelKg - half.UnburnedSpeciesKg[0] - half.BurnedSpeciesKg[0]))
        {
            AvailableMassKg = half.AvailableMassKg,
            PendingMassKg = pendingMass,
            AvailableFuelKg = initialFuelKg,
            RemainingOxygenKg = oxygenRemaining,
            UnburnedDensityKgPerM3 = finalCoupling.UnburnedDensityKgPerM3,
            LaminarSpeedMPerS = finalCoupling.LaminarSpeedMPerS,
            TurbulenceIntensityMPerS = finalCoupling.TurbulenceSpeedMPerS,
            EffectiveFlameSpeedMPerS = finalCoupling.EffectiveFlameSpeedMPerS,
            IntegralScaleM = finalCoupling.IntegralScaleM,
            BurnUpTimeS = finalCoupling.BurnUpTimeS,
            EntrainmentRateKgPerS = finalCoupling.EntrainmentRateKgPerS,
            FuelConsumptionRateKgPerS = fuelRate,
            ChemicalHeatReleaseW = fuelRate * SpeciesThermodynamics.LowerHeatingValue,
            CorrelationDomain = finalCoupling.Status.ToString()
        };
        return new(half, error, work, heat, sample);
    }

    private TwoStrokeCombustionPhases EntrainmentPhaseAngles(double burnableFuelKg,
        IReadOnlyList<EntrainmentTraceSample> trace)
    {
        double At(double fraction)
        {
            double target = burnableFuelKg * fraction;
            if (target <= 0 || trace.Count == 0 || trace[^1].FuelConsumedKg < target) return double.NaN;
            for (int i = 1; i < trace.Count; i++)
                if (trace[i].FuelConsumedKg >= target)
                {
                    double width = trace[i].FuelConsumedKg - trace[i - 1].FuelConsumedKg;
                    double f = (target - trace[i - 1].FuelConsumedKg) / Math.Max(1e-30, width);
                    return trace[i - 1].AngleDeg + f * (trace[i].AngleDeg - trace[i - 1].AngleDeg) - soc;
                }
            return double.NaN;
        }
        return new(At(.1), At(.5), At(.9));
    }
}
