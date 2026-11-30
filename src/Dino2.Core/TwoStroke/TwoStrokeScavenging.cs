using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    private readonly record struct EngineScavengingState(ScavengingZoneState Jet, ScavengingZoneState Bulk,
        ScavengingZoneClosure Closure);

    private EngineScavengingState ReadScavengingState(ReadOnlySpan<double> y, double volume)
    {
        // Store the jet as a subset of the existing extensives. The bulk is the
        // complementary inventory, including energy and fresh/residual species.
        var jetSpecies = new double[N];
        var bulkSpecies = new double[N];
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
        if (bulk.MassKg <= 0)
            throw new ModelDomainException("El cierre jet–masa requiere inventario activo en el donante de retorno y escape.");
        var closure = ScavengingZones.ClosePressure(jet, bulk, volume);
        return new(jet, bulk, closure);
    }

    private static double ZoneMass(double mass)
    {
        if (!double.IsFinite(mass) || mass < -1e-14)
            throw new NumericalStateException("Inventario de especie fuera del dominio jet–masa.");
        return Math.Max(0, mass);
    }

    private double ApplyScavengingRates(ReadOnlySpan<double> y, Span<double> rate, EngineScavengingState zones,
        ReadOnlySpan<double> inflow, ReadOnlySpan<double> freshInflow, double volume, double volumeRate,
        double signedBulkOut, double signedJetOut)
    {
        double mixingTime = c.Scavenging!.JetMixingTimeS;
        double jetMass = zones.Jet.MassKg;
        bool active = zones.Closure.JetVolumeM3 > 0;
        double mixingRate = active ? 1 / mixingTime : 0;
        double jetRemoval = mixingRate - signedJetOut;
        var jetSpeciesRate = new double[N];
        var bulkSpeciesRate = new double[N];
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
        double jetPower = inflow[gas.Energy] - jetMass * jetRemoval * jetEnthalpy;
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

    private static double MixExhaustDonors(EngineScavengingState zones, double jetShare, Span<double> mixture)
    {
        double jetTemperature = zones.Closure.JetTemperatureK;
        double bulkTemperature = zones.Closure.BulkTemperatureK;
        double jetMass = zones.Jet.MassKg;
        for (int i = 0; i < mixture.Length; i++)
            mixture[i] = (1 - jetShare) * mixture[i] + jetShare * zones.Jet.SpeciesKg[i] / jetMass;
        double enthalpy = (1 - jetShare) * SpeciesThermodynamics.Enthalpy(zones.Bulk.SpeciesKg, bulkTemperature) +
            jetShare * SpeciesThermodynamics.Enthalpy(zones.Jet.SpeciesKg, jetTemperature);
        double lo = Math.Min(jetTemperature, bulkTemperature), hi = Math.Max(jetTemperature, bulkTemperature);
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
        if (c.Scavenging is not null) ClearJetState(y, JetOffset, N);
    }

    internal static void ClearJetState(Span<double> state, int offset, int speciesCount) =>
        state.Slice(offset, 2 * speciesCount + 1).Clear();
}
