using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    private const double ZoneFusionMassToleranceKg = 1e-14;
    private static readonly double[] EmptySpeciesRate = new double[N];
    // Evaluate is single-threaded per simulator instance. These workspaces hold
    // only intermediate species rates/inventories and are consumed before the
    // next stage evaluation; the conserved state remains in the integrator.
    private readonly double[] scavengingJetSpeciesScratch = new double[N];
    private readonly double[] scavengingBulkSpeciesScratch = new double[N];
    private readonly double[] scavengingJetRateScratch = new double[N];
    private readonly double[] scavengingBulkRateScratch = new double[N];
    private readonly double[] scavengingDisplacementSpeciesScratch = new double[N];
    private readonly double[] scavengingMixingSpeciesScratch = new double[N];
    private readonly double[] scavengingDisplacementInflowScratch = new double[N];

    private readonly record struct EngineScavengingState(ScavengingZoneState Jet, ScavengingZoneState Bulk,
        ScavengingZoneClosure Closure);

    private EngineScavengingState ReadScavengingState(ReadOnlySpan<double> y, double volume)
    {
        // Store the jet as a subset of the existing extensives. The bulk is the
        // complementary inventory, including energy and fresh/residual species.
        var jetSpecies = scavengingJetSpeciesScratch;
        var bulkSpecies = scavengingBulkSpeciesScratch;
        double jetMarker = 0, bulkMarker = 0;
        for (int i = 0; i < N; i++)
        {
            double jf = ZoneMass(y[JetOffset + i]);
            double jr = ZoneMass(y[JetOffset + N + i]);
            double bf = ZoneMass(y[i] - y[JetOffset + i]);
            double br = ZoneMass(y[Old + i] - y[JetOffset + N + i]);
            jetSpecies[i] = jf + jr;
            bulkSpecies[i] = bf + br;
            jetMarker += jf;
            bulkMarker += bf;
        }

        var jet = new ScavengingZoneState(jetSpecies, y[JetEnergyIndex], jetMarker);
        var bulk = new ScavengingZoneState(bulkSpecies, y[Uc] - y[JetEnergyIndex], bulkMarker);
        if (bulk.MassKg <= 0 && !c.UsesBlairScavenging)
            throw new ModelDomainException("El cierre jet–masa requiere inventario activo en el donante de retorno y escape.");
        var closure = ScavengingZones.ClosePressure(jet, bulk, volume);
        return new(jet, bulk, closure);
    }

    private void FuseDepletedBulkZone(Span<double> state)
    {
        if (!c.UsesBlairScavenging) return;
        double bulkMass = 0;
        for (int i = 0; i < N; i++)
            bulkMass += ZoneMass(state[i] - state[JetOffset + i]) +
                ZoneMass(state[Old + i] - state[JetOffset + N + i]);
        if (bulkMass > ZoneFusionMassToleranceKg) return;


        // Re-label the remaining cylinder inventory as one active zone. Species,
        // total energy and the fresh tracer remain exactly the cylinder extensives.
        for (int i = 0; i < N; i++)
        {
            state[JetOffset + i] = state[i];
            state[JetOffset + N + i] = state[Old + i];
        }
        state[JetEnergyIndex] = state[Uc];
    }

    private double ZoneMass(double mass)
    {
        // Explicit RK predictor stages may fall a few ulps below zero at exact
        // zone exhaustion. Accepted states are projected separately at 1e-12 kg.
        if (captureNumericalAudit && mass < 0)
        {
            double deficit = -mass;
            zoneNegativeReadCount++;
            zoneNegativeMassReadSumKg += deficit;
            zoneMaximumNegativeReadKg = Math.Max(zoneMaximumNegativeReadKg, deficit);
        }
        if (!double.IsFinite(mass) || mass < -1e-8)
            throw new NumericalStateException($"Inventario de especie fuera del dominio jet–masa: {mass:G17} kg.");
        return Math.Max(0, mass);
    }

    private void ResetZoneNumericalAudit()
    {
        zoneNegativeReadCount = acceptedZoneProjectionCount = 0;
        zoneNegativeMassReadSumKg = zoneMaximumNegativeReadKg = 0;
        acceptedZoneProjectedMassKg = maximumAcceptedZoneProjectionKg = projectedFreshMarkerKg = 0;
        Array.Clear(projectedZoneSpeciesKg);
    }

    private void ProjectZoneRoundoff(Span<double> state)
    {
        const double toleranceKg = 1e-12;
        for (int i = 0; i < 2 * N; i++)
        {
            int index = JetOffset + i;
            if (state[index] >= 0) continue;
            if (state[index] < -toleranceKg)
                throw new NumericalStateException($"Inventario jet zonal negativo al aceptar el paso: {state[index]:G17} kg.");
            if (captureNumericalAudit)
            {
                double correctionKg = -state[index];
                acceptedZoneProjectionCount++;
                acceptedZoneProjectedMassKg += correctionKg;
                maximumAcceptedZoneProjectionKg = Math.Max(maximumAcceptedZoneProjectionKg, correctionKg);
                projectedZoneSpeciesKg[i % N] += correctionKg;
                if (i < N) projectedFreshMarkerKg += correctionKg;
            }
            // The zone is a subset of the already-conserved cylinder total. Setting
            // a roundoff-sized negative subset to zero transfers that tiny amount
            // to its complementary bulk inventory without changing cylinder totals.
            state[index] = 0;
        }
    }

    private double ApplyScavengingRates(ReadOnlySpan<double> y, Span<double> rate, EngineScavengingState zones,
        ReadOnlySpan<double> inflow, ReadOnlySpan<double> freshInflow, double volume, double volumeRate,
        double signedBulkOut, double signedJetOut, double zoneHeatW)
    {
        double mixingTime = c.Scavenging!.JetMixingTimeS;
        double jetMass = zones.Jet.MassKg;
        bool active = zones.Closure.JetVolumeM3 > 0;
        double mixingRate = active ? 1 / mixingTime : 0;
        double jetRemoval = mixingRate - signedJetOut;
        var jetSpeciesRate = scavengingJetRateScratch;
        var bulkSpeciesRate = scavengingBulkRateScratch;
        double jetMarkerRate = 0, bulkMarkerRate = 0;
        for (int i = 0; i < N; i++)
        {
            double fresh = freshInflow[i] - jetRemoval * y[JetOffset + i];
            double residual = inflow[i] - freshInflow[i] - jetRemoval * y[JetOffset + N + i];
            rate[JetOffset + i] = fresh;
            rate[JetOffset + N + i] = residual;
            jetSpeciesRate[i] = fresh + residual;
            bulkSpeciesRate[i] = (rate[i] + rate[Old + i]) * dps - jetSpeciesRate[i];
            jetMarkerRate += fresh;
            bulkMarkerRate += rate[i] * dps - fresh;
        }
        double jetEnthalpy = active ? SpeciesThermodynamics.Enthalpy(zones.Jet.SpeciesKg,
            zones.Closure.JetTemperatureK) : 0;
        double jetPower = inflow[gas.Energy] - jetMass * jetRemoval * jetEnthalpy - zoneHeatW;
        double bulkPower = rate[Uc] * dps + zones.Closure.PressurePa * volumeRate - jetPower;
        double birth = !active && SpeciesThermodynamics.TotalMass(inflow[..N]) > 0
            ? ScavengingZones.InflowPressureVolume(inflow[..N], inflow[gas.Energy], 1) : 0;
        var closure = ScavengingZones.CloseRates(zones.Jet, zones.Bulk,
            new(jetSpeciesRate, jetPower, jetMarkerRate), new(bulkSpeciesRate, bulkPower, bulkMarkerRate),
            volume, volumeRate, birth);
        rate[JetEnergyIndex] = closure.JetInternalEnergyJPerS;
        // Total chamber energy is advanced by port enthalpy, wall exchange and
        // piston work; the interzone enthalpy and p dV split cancel internally.
        return Math.Min(active ? 1 / jetRemoval : mixingTime,
            signedBulkOut < 0 ? -1 / signedBulkOut : double.PositiveInfinity);
    }

    internal static double ExhaustJetShare(double access, double jetMass, double bulkMass) =>
        access == 0 || jetMass == 0 ? 0 : 1 / (1 + bulkMass / jetMass / access);

    private double ApplyBlairScavengingRates(ReadOnlySpan<double> state, Span<double> rate, EngineScavengingState zones,
        ReadOnlySpan<double> acceptedTransfer, double displacementIn,
        double volume, double volumeRate, double signedMixingOut, double signedDisplacementOut, double zoneHeatW)
    {
        if (zones.Bulk.MassKg == 0)
            return ApplyBlairSingleZoneRates(rate, zones, volume, volumeRate);
        // The displacement inventory is a subset of the cylinder. Use the accepted
        // cylinder-face packet so runner storage and its thermodynamic state are retained.
        if (acceptedTransfer.Length != Width)
            throw new ArgumentException("El paquete aceptado del transfer debe incluir especies, energía y trazador.", nameof(acceptedTransfer));
        double acceptedMass = SpeciesThermodynamics.TotalMass(acceptedTransfer[..N]);
        if (displacementIn > 0 && !(acceptedMass > 0))
            throw new ModelDomainException("Blair solicita desplazamiento sin paquete aceptado en la cara del cilindro.");
        double markerShare = acceptedMass > 0 ? Math.Clamp(acceptedTransfer[gas.Tag] / acceptedMass, 0, 1) : 0;
        var displacementSpecies = scavengingDisplacementSpeciesScratch;
        var mixingSpecies = scavengingMixingSpeciesScratch;
        var displacementInflow = scavengingDisplacementInflowScratch;
        double mixingMarker = 0, displacementMarker = 0;
        for (int i = 0; i < N; i++)
        {
            double supplied = Math.Max(0, acceptedTransfer[i]);
            displacementInflow[i] = supplied;
            double marked = supplied * markerShare;
            rate[JetOffset + i] = marked + signedDisplacementOut * state[JetOffset + i];
            rate[JetOffset + N + i] = supplied - marked + signedDisplacementOut * state[JetOffset + N + i];
            displacementSpecies[i] = rate[JetOffset + i] + rate[JetOffset + N + i];
            mixingSpecies[i] = (rate[i] + rate[Old + i]) * dps - displacementSpecies[i];
            displacementMarker += rate[JetOffset + i];
            mixingMarker += rate[i] * dps - rate[JetOffset + i];
        }
        double displacementPower = acceptedTransfer[gas.Energy] - zoneHeatW;
        if (signedDisplacementOut != 0)
            displacementPower += signedDisplacementOut * zones.Jet.MassKg *
                SpeciesThermodynamics.Enthalpy(zones.Jet.SpeciesKg, zones.Closure.JetTemperatureK);
        double mixingPower = rate[Uc] * dps + zones.Closure.PressurePa * volumeRate - displacementPower;
        double birth = displacementIn > 0
            ? ScavengingZones.InflowPressureVolume(displacementInflow, acceptedTransfer[gas.Energy], 1)
            : 0;
        var closure = ScavengingZones.CloseRates(zones.Jet, zones.Bulk,
            new(displacementSpecies, displacementPower, displacementMarker),
            new(mixingSpecies, mixingPower, mixingMarker), volume, volumeRate, birth);
        rate[JetEnergyIndex] = closure.JetInternalEnergyJPerS;
        double depletionRate = Math.Max(-signedMixingOut, -signedDisplacementOut);
        return depletionRate > 0 ? 1 / depletionRate : double.PositiveInfinity;
    }

    private double ApplyBlairScavengingRates(ReadOnlySpan<double> state, Span<double> rate, EngineScavengingState zones,
        ReadOnlySpan<double> donor, double freshFraction, double donorTemperature, double displacementIn,
        double volume, double volumeRate, double signedMixingOut, double signedDisplacementOut, double zoneHeatW)
    {
        if (zones.Bulk.MassKg == 0)
            return ApplyBlairSingleZoneRates(rate, zones, volume, volumeRate);
        var displacementSpecies = scavengingDisplacementSpeciesScratch;
        var mixingSpecies = scavengingMixingSpeciesScratch;
        double mixingMarker = 0, displacementMarker = 0;
        for (int i = 0; i < N; i++)
        {
            double supplied = displacementIn * donor[i];
            double marked = supplied * freshFraction;
            rate[JetOffset + i] = marked + signedDisplacementOut * state[JetOffset + i];
            rate[JetOffset + N + i] = supplied - marked + signedDisplacementOut * state[JetOffset + N + i];
            displacementSpecies[i] = rate[JetOffset + i] + rate[JetOffset + N + i];
            mixingSpecies[i] = (rate[i] + rate[Old + i]) * dps - displacementSpecies[i];
            displacementMarker += rate[JetOffset + i];
            mixingMarker += rate[i] * dps - rate[JetOffset + i];
        }
        double displacementPower = displacementIn * SpeciesThermodynamics.Enthalpy(donor, donorTemperature) - zoneHeatW;
        if (signedDisplacementOut != 0)
            displacementPower += signedDisplacementOut * zones.Jet.MassKg *
                SpeciesThermodynamics.Enthalpy(zones.Jet.SpeciesKg, zones.Closure.JetTemperatureK);
        double mixingPower = rate[Uc] * dps + zones.Closure.PressurePa * volumeRate - displacementPower;
        double birth = displacementIn * SpeciesThermodynamics.GasConstant(donor) * donorTemperature;
        var closure = ScavengingZones.CloseRates(zones.Jet, zones.Bulk,
            new(displacementSpecies, displacementPower, displacementMarker),
            new(mixingSpecies, mixingPower, mixingMarker), volume, volumeRate, birth);
        rate[JetEnergyIndex] = closure.JetInternalEnergyJPerS;
        double depletionRate = Math.Max(-signedMixingOut, -signedDisplacementOut);
        return depletionRate > 0 ? 1 / depletionRate : double.PositiveInfinity;
    }

    private double ApplyBlairSingleZoneRates(Span<double> rate, EngineScavengingState zones,
        double volume, double volumeRate)
    {
        var speciesRate = scavengingJetRateScratch;
        double freshMarkerRate = 0;
        for (int i = 0; i < N; i++)
        {
            double fresh = rate[i] * dps;
            double residual = rate[Old + i] * dps;
            rate[JetOffset + i] = fresh;
            rate[JetOffset + N + i] = residual;
            speciesRate[i] = fresh + residual;
            freshMarkerRate += fresh;
        }
        var jetSource = new ScavengingZoneRate(speciesRate,
            rate[Uc] * dps + zones.Closure.PressurePa * volumeRate, freshMarkerRate);
        var emptySource = new ScavengingZoneRate(EmptySpeciesRate, 0, 0);
        var closure = ScavengingZones.CloseRates(zones.Jet, zones.Bulk, jetSource, emptySource,
            volume, volumeRate);
        rate[JetEnergyIndex] = closure.JetInternalEnergyJPerS;
        return double.PositiveInfinity;
    }

    private static double MixExhaustDonors(EngineScavengingState zones, double jetShare, Span<double> mixture)
    {
        double jetTemperature = zones.Closure.JetTemperatureK;
        double bulkTemperature = zones.Closure.BulkTemperatureK;
        double jetMass = zones.Jet.MassKg;
        double bulkMass = zones.Bulk.MassKg;
        for (int i = 0; i < mixture.Length; i++)
            mixture[i] = (1 - jetShare) * (bulkMass > 0 ? zones.Bulk.SpeciesKg[i] / bulkMass : 0) +
                jetShare * zones.Jet.SpeciesKg[i] / jetMass;
        return MixedDonorTemperature(mixture, bulkTemperature, jetTemperature,
            bulkMass > 0 ? SpeciesThermodynamics.Enthalpy(zones.Bulk.SpeciesKg, bulkTemperature) : 0,
            SpeciesThermodynamics.Enthalpy(zones.Jet.SpeciesKg, jetTemperature), jetShare);
    }

    private static double MixedDonorTemperature(ReadOnlySpan<double> mixture, double firstTemperature,
        double secondTemperature, double firstEnthalpy, double secondEnthalpy, double secondShare)
    {
        double enthalpy = (1 - secondShare) * firstEnthalpy + secondShare * secondEnthalpy;
        double lo = Math.Min(firstTemperature, secondTemperature), hi = Math.Max(firstTemperature, secondTemperature);
        // Positive cp makes the mixed enthalpy strictly increasing with temperature.
        while (hi - lo > 1e-9)
        {
            double temperature = (lo + hi) * .5;
            if (SpeciesThermodynamics.Enthalpy(mixture, temperature) < enthalpy) lo = temperature;
            else hi = temperature;
        }
        return (lo + hi) * .5;
    }

    private void MergeScavengingZones(Span<double> y)
    {
        if (HasScavengingZones) ClearJetState(y, JetOffset, N);
        if (c.UsesBlairScavenging) y[BlairProgressIndex] = 0;
    }

    internal static void ClearJetState(Span<double> state, int offset, int speciesCount) =>
        state.Slice(offset, 2 * speciesCount + 1).Clear();
}
