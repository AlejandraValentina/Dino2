using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Stored extensive state of one zone in the independent scavenging bank.</summary>
public sealed record BlairBankZone(double[] SpeciesKg, double InternalEnergyJ, double FreshTracerKg)
{
    public double MassKg => SpeciesThermodynamics.TotalMass(SpeciesKg);
}

public enum BlairBankZoneId { Displacement, Mixing }

/// <summary>
/// A prescribed directed stream over a bank step. Null source means an external reservoir;
/// null target means exhaust. External source composition, temperature and tracer share are
/// mandatory. A null source and null target represents direct short-circuit transport. Mark a
/// signed transfer-boundary stream to include its current-pressure equivalent volume in SR.
/// </summary>
public sealed record BlairBankFlow(double MassFlowKgPerS, BlairBankZoneId? Source,
    BlairBankZoneId? Target, double[]? ExternalMassFractions = null,
    double ExternalTemperatureK = 0, double ExternalFreshTracerFraction = 0,
    bool CountsTowardScavengeRatio = false);

public sealed record BlairBankState(BlairBankZone Displacement, BlairBankZone Mixing,
    double TotalVolumeM3);

public sealed record BlairBankZoneSnapshot(double MassKg, double[] SpeciesKg, double FreshTracerKg,
    double InternalEnergyJ, double VolumeM3, double TemperatureK, double DensityKgPerM3,
    double FreshTracerFraction);

public sealed record BlairBankSnapshot(double PressurePa, double TotalVolumeM3,
    BlairBankZoneSnapshot Displacement, BlairBankZoneSnapshot Mixing);

public sealed record BlairBankBalance(double MassInKg, double MassOutKg, double EnergyInJ,
    double EnergyOutJ, double FreshTracerInKg, double FreshTracerOutKg,
    double[] SpeciesInKg, double[] SpeciesOutKg, double PistonWorkJ,
    double SignedTransferEquivalentVolumeM3,
    double DisplacementPressureWorkJ, double MixingPressureWorkJ,
    double MassResidualKg, double EnergyResidualJ, double FreshTracerResidualKg,
    double MaximumSpeciesResidualKg, double MassRelativeResidual, double EnergyRelativeResidual,
    double FreshTracerRelativeResidual, double MaximumSpeciesRelativeResidual, int Substeps);

public sealed record BlairBankStepResult(BlairBankState State, BlairBankSnapshot Snapshot,
    BlairBankBalance Balance);

/// <summary>
/// Independent variable-volume, two-zone thermodynamic bank. It has no crank-angle or engine
/// solver dependencies. Stream inputs are rates over the requested interval and use donor
/// enthalpy; the common-pressure p dV work split is solved from extensive zone states.
/// </summary>
public static class BlairThermodynamicBank
{
    private const double RelativeMassTolerance = 2e-13;
    private const int MaximumSubsteps = 200000;

    public static BlairBankState Create(BlairBankZone displacement, BlairBankZone mixing,
        double totalVolumeM3)
    {
        var state = new BlairBankState(Clone(displacement), Clone(mixing), totalVolumeM3);
        ValidateState(state);
        _ = Snapshot(state);
        return state;
    }

    public static BlairBankSnapshot Snapshot(BlairBankState state)
    {
        ValidateState(state);
        var d = ToScavengingZone(state.Displacement);
        var m = ToScavengingZone(state.Mixing);
        var closure = ScavengingZones.ClosePressure(d, m, state.TotalVolumeM3);
        return new(closure.PressurePa, state.TotalVolumeM3,
            ZoneSnapshot(state.Displacement, closure.JetVolumeM3, closure.JetTemperatureK),
            ZoneSnapshot(state.Mixing, closure.BulkVolumeM3, closure.BulkTemperatureK));
    }

    /// <summary>
    /// Advances prescribed streams and piston volume with conservative first-order substeps.
    /// A step is shortened to the first donor-species depletion event; no state is projected.
    /// Flow directions are explicit, so reverse flow is represented by a new stream in the
    /// opposite direction carrying that stream's actual composition, temperature and tracer.
    /// </summary>
    public static BlairBankStepResult Advance(BlairBankState initial, double finalVolumeM3,
        double durationSeconds, IReadOnlyList<BlairBankFlow> flows,
        double maximumVolumeFractionPerSubstep = .01, double maximumMassFractionPerSubstep = .02)
    {
        ValidateState(initial);
        if (!(finalVolumeM3 > 0) || !(durationSeconds > 0) ||
            !double.IsFinite(finalVolumeM3 + durationSeconds) || flows is null ||
            !(maximumVolumeFractionPerSubstep > 0 && maximumVolumeFractionPerSubstep <= .1) ||
            !(maximumMassFractionPerSubstep > 0 && maximumMassFractionPerSubstep <= .1) ||
            !double.IsFinite(maximumVolumeFractionPerSubstep + maximumMassFractionPerSubstep))
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        foreach (var flow in flows) ValidateFlow(flow);

        BlairBankState state = Create(initial.Displacement, initial.Mixing, initial.TotalVolumeM3);
        double massIn = 0, massOut = 0, energyIn = 0, energyOut = 0;
        double tracerIn = 0, tracerOut = 0, pistonWork = 0, signedTransferEquivalentVolume = 0;
        double displacementWork = 0, mixingWork = 0;
        var speciesIn = new double[SpeciesThermodynamics.ExtendedCount];
        var speciesOut = new double[SpeciesThermodynamics.ExtendedCount];
        int substeps = 0;
        double elapsed = 0;
        while (elapsed < durationSeconds)
        {
            if (++substeps > MaximumSubsteps)
                throw new InvalidOperationException("El banco termodinámico excedió el límite de subpasos.");
            double remaining = durationSeconds - elapsed;
            double volumeRate = (finalVolumeM3 - initial.TotalVolumeM3) / durationSeconds;
            double step = remaining;
            var evaluated = EvaluateRates(state, flows);
            if (volumeRate != 0)
                step = Math.Min(step, maximumVolumeFractionPerSubstep * state.TotalVolumeM3 / Math.Abs(volumeRate));
            double flowScale = Math.Max(state.Displacement.MassKg + state.Mixing.MassKg, 1e-12);
            double maximumZoneRate = Math.Max(AbsoluteRate(evaluated.Displacement.SpeciesKgPerS),
                AbsoluteRate(evaluated.Mixing.SpeciesKgPerS));
            if (maximumZoneRate > 0)
                step = Math.Min(step, maximumMassFractionPerSubstep * flowScale / maximumZoneRate);
            double depletionTime = FirstDepletionTime(state, evaluated.Displacement.SpeciesKgPerS,
                evaluated.Displacement.FreshTracerKgPerS, evaluated.Mixing.SpeciesKgPerS,
                evaluated.Mixing.FreshTracerKgPerS);
            if (double.IsFinite(depletionTime) && depletionTime > 0)
            {
                bool exactDisplacementDrain = IsProportionalDrain(state.Displacement, evaluated.Displacement) &&
                    Math.Abs(depletionTime - state.Displacement.MassKg / -evaluated.Displacement.SpeciesKgPerS.Sum()) <= durationSeconds * 1e-12;
                bool exactMixingDrain = IsProportionalDrain(state.Mixing, evaluated.Mixing) &&
                    Math.Abs(depletionTime - state.Mixing.MassKg / -evaluated.Mixing.SpeciesKgPerS.Sum()) <= durationSeconds * 1e-12;
                step = Math.Min(step, exactDisplacementDrain || exactMixingDrain ? depletionTime : .5 * depletionTime);
            }
            if (!(step > 0) || !double.IsFinite(step))
                throw new InvalidOperationException("El evento de agotamiento del banco no permite avanzar.");

            double nextVolume = elapsed + step >= durationSeconds
                ? finalVolumeM3
                : initial.TotalVolumeM3 + volumeRate * (elapsed + step);
            var snapshot = Snapshot(state);
            var closure = CloseRates(state, evaluated, state.TotalVolumeM3, volumeRate);
            displacementWork += snapshot.PressurePa * closure.DisplacementVolumeRate * step;
            mixingWork += snapshot.PressurePa * closure.MixingVolumeRate * step;
            var nextD = AddRate(state.Displacement, evaluated.Displacement, closure.DisplacementEnergyRate, step);
            var nextM = AddRate(state.Mixing, evaluated.Mixing, closure.MixingEnergyRate, step);
            bool depletionEvent = double.IsFinite(depletionTime) &&
                Math.Abs(step - depletionTime) <= Math.Max(1e-15, durationSeconds * 1e-12);
            if (depletionEvent)
            {
                if (IsProportionalDrain(state.Displacement, evaluated.Displacement)) nextD = EmptyZone();
                if (IsProportionalDrain(state.Mixing, evaluated.Mixing)) nextM = EmptyZone();
            }

            double pWork = snapshot.PressurePa * (nextVolume - state.TotalVolumeM3);
            pistonWork += pWork;
            AccumulateExternal(evaluated, step, speciesIn, speciesOut,
                ref massIn, ref massOut, ref energyIn, ref energyOut,
                ref tracerIn, ref tracerOut);
            signedTransferEquivalentVolume += TransferEquivalentVolumeRate(state, flows, snapshot) * step;
            state = new(nextD, nextM, nextVolume);
            ValidateState(state);
            elapsed = step >= remaining - Math.Max(1e-15, durationSeconds * 1e-12)
                ? durationSeconds : elapsed + step;
        }

        var final = Snapshot(state);
        double[] beforeSpecies = SumSpecies(initial.Displacement.SpeciesKg, initial.Mixing.SpeciesKg);
        double[] afterSpecies = SumSpecies(state.Displacement.SpeciesKg, state.Mixing.SpeciesKg);
        double netMass = afterSpecies.Sum() - beforeSpecies.Sum() - (massIn - massOut);
        double netEnergy = state.Displacement.InternalEnergyJ + state.Mixing.InternalEnergyJ -
            initial.Displacement.InternalEnergyJ - initial.Mixing.InternalEnergyJ -
            (energyIn - energyOut - pistonWork);
        double netTracer = state.Displacement.FreshTracerKg + state.Mixing.FreshTracerKg -
            initial.Displacement.FreshTracerKg - initial.Mixing.FreshTracerKg - (tracerIn - tracerOut);
        double maxSpeciesResidual = 0;
        double maxSpeciesRelativeResidual = 0;
        for (int i = 0; i < afterSpecies.Length; i++)
        {
            double residual = Math.Abs(afterSpecies[i] - beforeSpecies[i] - (speciesIn[i] - speciesOut[i]));
            maxSpeciesResidual = Math.Max(maxSpeciesResidual, residual);
            double scale = Math.Max(beforeSpecies[i], speciesIn[i] + speciesOut[i]);
            if (scale > 0) maxSpeciesRelativeResidual = Math.Max(maxSpeciesRelativeResidual, residual / scale);
        }
        double initialMass = beforeSpecies.Sum();
        double initialEnergy = Math.Abs(initial.Displacement.InternalEnergyJ) + Math.Abs(initial.Mixing.InternalEnergyJ);
        double initialTracer = initial.Displacement.FreshTracerKg + initial.Mixing.FreshTracerKg;
        double massScale = Math.Max(initialMass, massIn + massOut);
        double energyScale = Math.Max(initialEnergy, energyIn + energyOut + Math.Abs(pistonWork));
        double tracerScale = Math.Max(initialTracer, tracerIn + tracerOut);
        var balance = new BlairBankBalance(massIn, massOut, energyIn, energyOut,
            tracerIn, tracerOut, speciesIn, speciesOut, pistonWork, signedTransferEquivalentVolume,
            displacementWork, mixingWork, netMass, netEnergy,
            netTracer, maxSpeciesResidual,
            massScale > 0 ? Math.Abs(netMass) / massScale : 0,
            energyScale > 0 ? Math.Abs(netEnergy) / energyScale : 0,
            tracerScale > 0 ? Math.Abs(netTracer) / tracerScale : 0,
            maxSpeciesRelativeResidual, substeps);
        return new(state, final, balance);
    }

    private sealed record EvaluatedRates(ScavengingZoneRate Displacement, ScavengingZoneRate Mixing,
        double ExternalMassInRate, double ExternalMassOutRate, double ExternalEnergyInRate,
        double ExternalEnergyOutRate, double ExternalTracerInRate, double ExternalTracerOutRate,
        double[] ExternalSpeciesInRate, double[] ExternalSpeciesOutRate,
        double DisplacementBirthPressureVolumeRate, double MixingBirthPressureVolumeRate);

    private sealed record RateClosure(double DisplacementEnergyRate, double MixingEnergyRate,
        double DisplacementVolumeRate, double MixingVolumeRate);

    private static EvaluatedRates EvaluateRates(BlairBankState state, IReadOnlyList<BlairBankFlow> flows)
    {
        var dSpecies = new double[SpeciesThermodynamics.ExtendedCount];
        var mSpecies = new double[SpeciesThermodynamics.ExtendedCount];
        double dEnergy = 0, mEnergy = 0, dTracer = 0, mTracer = 0;
        double dBirth = 0, mBirth = 0;
        double massIn = 0, massOut = 0, energyIn = 0, energyOut = 0;
        double tracerIn = 0, tracerOut = 0;
        var speciesIn = new double[SpeciesThermodynamics.ExtendedCount];
        var speciesOut = new double[SpeciesThermodynamics.ExtendedCount];
        var snap = Snapshot(state);

        foreach (var flow in flows)
        {
            if (flow.MassFlowKgPerS == 0) continue;
            double[] fractions;
            double temperature;
            double tracerFraction;
            if (flow.Source is BlairBankZoneId source)
            {
                BlairBankZone sourceZone = Get(state, source);
                double mass = sourceZone.MassKg;
                if (!(mass > 0))
                    throw new InvalidOperationException($"La corriente intenta salir de la zona vacía {source}.");
                fractions = sourceZone.SpeciesKg.Select(x => x / mass).ToArray();
                temperature = source == BlairBankZoneId.Displacement
                    ? snap.Displacement.TemperatureK : snap.Mixing.TemperatureK;
                tracerFraction = sourceZone.FreshTracerKg / mass;
                ApplySource(flow.MassFlowKgPerS, fractions, temperature, tracerFraction, source,
                    dSpecies, mSpecies, ref dEnergy, ref mEnergy, ref dTracer, ref mTracer);
            }
            else
            {
                double fractionSum = flow.ExternalMassFractions!.Sum();
                fractions = flow.ExternalMassFractions!.Select(x => x / fractionSum).ToArray();
                temperature = flow.ExternalTemperatureK;
                tracerFraction = flow.ExternalFreshTracerFraction;
            }

            double h = SpecificEnthalpy(fractions, temperature);
            if (flow.Target is BlairBankZoneId target)
            {
                ApplyTarget(flow.MassFlowKgPerS, fractions, temperature, tracerFraction, target,
                    state, dSpecies, mSpecies, ref dEnergy, ref mEnergy, ref dTracer, ref mTracer,
                    ref dBirth, ref mBirth);
            }
            if (flow.Source is null)
            {
                massIn += flow.MassFlowKgPerS;
                energyIn += flow.MassFlowKgPerS * h;
                tracerIn += flow.MassFlowKgPerS * tracerFraction;
                for (int i = 0; i < fractions.Length; i++) speciesIn[i] += flow.MassFlowKgPerS * fractions[i];
            }
            if (flow.Target is null)
            {
                massOut += flow.MassFlowKgPerS;
                energyOut += flow.MassFlowKgPerS * h;
                tracerOut += flow.MassFlowKgPerS * tracerFraction;
                for (int i = 0; i < fractions.Length; i++) speciesOut[i] += flow.MassFlowKgPerS * fractions[i];
            }
        }

        return new(new(dSpecies, dEnergy, dTracer), new(mSpecies, mEnergy, mTracer),
            massIn, massOut, energyIn, energyOut, tracerIn, tracerOut, speciesIn, speciesOut,
            dBirth, mBirth);
    }

    private static void ApplySource(double rate, double[] fractions, double temperature, double tracerFraction,
        BlairBankZoneId source, double[] dSpecies, double[] mSpecies, ref double dEnergy,
        ref double mEnergy, ref double dTracer, ref double mTracer)
    {
        var species = source == BlairBankZoneId.Displacement ? dSpecies : mSpecies;
        for (int i = 0; i < species.Length; i++) species[i] -= rate * fractions[i];
        double energy = -rate * SpecificEnthalpy(fractions, temperature);
        if (source == BlairBankZoneId.Displacement) { dEnergy += energy; dTracer -= rate * tracerFraction; }
        else { mEnergy += energy; mTracer -= rate * tracerFraction; }
    }

    private static void ApplyTarget(double rate, double[] fractions, double temperature,
        double tracerFraction, BlairBankZoneId target, BlairBankState state,
        double[] dSpecies, double[] mSpecies, ref double dEnergy, ref double mEnergy,
        ref double dTracer, ref double mTracer, ref double dBirth, ref double mBirth)
    {
        var species = target == BlairBankZoneId.Displacement ? dSpecies : mSpecies;
        for (int i = 0; i < species.Length; i++) species[i] += rate * fractions[i];
        double energy = rate * SpecificEnthalpy(fractions, temperature);
        if (target == BlairBankZoneId.Displacement)
        {
            dEnergy += energy; dTracer += rate * tracerFraction;
            if (state.Displacement.MassKg == 0) dBirth += rate * MixtureGasConstant(fractions) * temperature;
        }
        else
        {
            mEnergy += energy; mTracer += rate * tracerFraction;
            if (state.Mixing.MassKg == 0) mBirth += rate * MixtureGasConstant(fractions) * temperature;
        }
    }

    private static RateClosure CloseRates(BlairBankState state, EvaluatedRates rates,
        double volume, double volumeRate)
    {
        var d = ToScavengingZone(state.Displacement);
        var m = ToScavengingZone(state.Mixing);
        ScavengingRateClosure closure;
        if (state.Displacement.MassKg == 0 && state.Mixing.MassKg > 0)
            closure = ScavengingZones.CloseRates(d, m, rates.Displacement, rates.Mixing,
                volume, volumeRate, rates.DisplacementBirthPressureVolumeRate);
        else if (state.Mixing.MassKg == 0 && state.Displacement.MassKg > 0)
        {
            closure = ScavengingZones.CloseRates(m, d, rates.Mixing, rates.Displacement,
                volume, volumeRate, rates.MixingBirthPressureVolumeRate);
            return new(closure.BulkInternalEnergyJPerS, closure.JetInternalEnergyJPerS,
                closure.BulkVolumeM3PerS, closure.JetVolumeM3PerS);
        }
        else closure = ScavengingZones.CloseRates(d, m, rates.Displacement, rates.Mixing,
            volume, volumeRate);
        return new(closure.JetInternalEnergyJPerS, closure.BulkInternalEnergyJPerS,
            closure.JetVolumeM3PerS, closure.BulkVolumeM3PerS);
    }

    private static double FirstDepletionTime(BlairBankState state, double[] dRate, double dTracerRate,
        double[] mRate, double mTracerRate)
    {
        double time = double.PositiveInfinity;
        Limit(state.Displacement, dRate, dTracerRate, ref time);
        Limit(state.Mixing, mRate, mTracerRate, ref time);
        return time;
    }

    private static void Limit(BlairBankZone zone, double[] rates, double tracerRate, ref double time)
    {
        if (zone.MassKg > 0 && IsProportionalDrain(zone, new(rates, 0, tracerRate)))
        {
            double netMassRate = rates.Sum();
            time = Math.Min(time, zone.MassKg / -netMassRate);
            return;
        }
        for (int i = 0; i < rates.Length; i++)
            if (rates[i] < 0 && zone.SpeciesKg[i] > 0)
                time = Math.Min(time, zone.SpeciesKg[i] / -rates[i]);
        if (tracerRate < 0 && zone.FreshTracerKg > 0)
            time = Math.Min(time, zone.FreshTracerKg / -tracerRate);
    }

    private static bool IsProportionalDrain(BlairBankZone zone, ScavengingZoneRate rate)
    {
        double mass = zone.MassKg;
        if (!(mass > 0)) return false;
        double netMassRate = rate.SpeciesKgPerS.Sum();
        if (!(netMassRate < 0) || rate.SpeciesKgPerS.Any(x => x > 1e-18)) return false;
        for (int i = 0; i < rate.SpeciesKgPerS.Length; i++)
        {
            double expected = netMassRate * zone.SpeciesKg[i] / mass;
            if (Math.Abs(rate.SpeciesKgPerS[i] - expected) > Math.Max(1e-18, Math.Abs(expected) * 1e-10)) return false;
        }
        double expectedTracerRate = netMassRate * zone.FreshTracerKg / mass;
        return Math.Abs(rate.FreshTracerKgPerS - expectedTracerRate) <=
            Math.Max(1e-18, Math.Abs(expectedTracerRate) * 1e-10);
    }

    private static double AbsoluteRate(double[] rates)
    {
        double total = 0;
        foreach (double rate in rates) total += Math.Abs(rate);
        return total;
    }

    private static double TransferEquivalentVolumeRate(BlairBankState state,
        IReadOnlyList<BlairBankFlow> flows, BlairBankSnapshot snapshot)
    {
        double volumeRate = 0;
        foreach (var flow in flows)
        {
            if (!flow.CountsTowardScavengeRatio || flow.MassFlowKgPerS == 0) continue;
            double gasConstant, temperature, sign;
            if (flow.Source is null)
            {
                gasConstant = SpeciesThermodynamics.GasConstant(flow.ExternalMassFractions!);
                temperature = flow.ExternalTemperatureK;
                sign = 1;
            }
            else if (flow.Source is BlairBankZoneId source && flow.Target is null)
            {
                var zone = Get(state, source);
                gasConstant = SpeciesThermodynamics.GasConstant(zone.SpeciesKg);
                temperature = source == BlairBankZoneId.Displacement
                    ? snapshot.Displacement.TemperatureK : snapshot.Mixing.TemperatureK;
                sign = -1;
            }
            else throw new ArgumentException("Sólo corrientes externas entrantes o salientes del límite de transfers pueden cambiar SR.");
            volumeRate += sign * flow.MassFlowKgPerS * gasConstant * temperature / snapshot.PressurePa;
        }
        return volumeRate;
    }

    private static BlairBankZone AddRate(BlairBankZone zone, ScavengingZoneRate rate,
        double energyRate, double step)
    {
        var species = new double[zone.SpeciesKg.Length];
        for (int i = 0; i < species.Length; i++) species[i] = zone.SpeciesKg[i] + rate.SpeciesKgPerS[i] * step;
        return new(species, zone.InternalEnergyJ + energyRate * step,
            zone.FreshTracerKg + rate.FreshTracerKgPerS * step);
    }

    private static BlairBankZone EmptyZone() => new(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);

    private static void AccumulateExternal(EvaluatedRates rates, double step, double[] speciesIn, double[] speciesOut,
        ref double massIn, ref double massOut, ref double energyIn, ref double energyOut,
        ref double tracerIn, ref double tracerOut)
    {
        massIn += rates.ExternalMassInRate * step; massOut += rates.ExternalMassOutRate * step;
        energyIn += rates.ExternalEnergyInRate * step; energyOut += rates.ExternalEnergyOutRate * step;
        tracerIn += rates.ExternalTracerInRate * step; tracerOut += rates.ExternalTracerOutRate * step;
        for (int i = 0; i < speciesIn.Length; i++)
        {
            speciesIn[i] += rates.ExternalSpeciesInRate[i] * step;
            speciesOut[i] += rates.ExternalSpeciesOutRate[i] * step;
        }
    }

    private static void ValidateFlow(BlairBankFlow flow)
    {
        if (flow is null || !(flow.MassFlowKgPerS >= 0) || !double.IsFinite(flow.MassFlowKgPerS) ||
            flow.Source == flow.Target && flow.Source is not null ||
            flow.CountsTowardScavengeRatio && flow.Source is not null && flow.Target is not null)
            throw new ArgumentException("Corriente del banco termodinámico inválida.");
        if (flow.Source is null)
        {
            if (flow.ExternalMassFractions is null ||
                flow.ExternalMassFractions.Length != SpeciesThermodynamics.ExtendedCount ||
                !(flow.ExternalTemperatureK >= 200 && flow.ExternalTemperatureK <= 6000) ||
                flow.ExternalFreshTracerFraction is < 0 or > 1 ||
                !double.IsFinite(flow.ExternalTemperatureK + flow.ExternalFreshTracerFraction) ||
                flow.ExternalMassFractions.Any(x => !double.IsFinite(x) || x < 0) ||
                Math.Abs(flow.ExternalMassFractions.Sum() - 1) > 1e-12)
                throw new ArgumentException("El donante externo debe aportar composición, temperatura y trazador normalizados.");
        }
    }

    private static void ValidateState(BlairBankState state)
    {
        if (state is null || !(state.TotalVolumeM3 > 0) || !double.IsFinite(state.TotalVolumeM3))
            throw new ArgumentException("Volumen del banco termodinámico inválido.");
        ValidateZone(state.Displacement); ValidateZone(state.Mixing);
        if (!(state.Displacement.MassKg + state.Mixing.MassKg > 0))
            throw new ArgumentException("El banco requiere inventario positivo en al menos una zona.");
    }

    private static void ValidateZone(BlairBankZone zone)
    {
        if (zone?.SpeciesKg is null || zone.SpeciesKg.Length != SpeciesThermodynamics.ExtendedCount ||
            !double.IsFinite(zone.InternalEnergyJ + zone.FreshTracerKg) || zone.FreshTracerKg < 0 ||
            zone.SpeciesKg.Any(x => !double.IsFinite(x) || x < 0) ||
            zone.FreshTracerKg - zone.MassKg > 1e-12 * Math.Max(zone.MassKg, 1e-12))
            throw new ArgumentException($"Inventario zonal inválido: m={zone?.MassKg:G17}, tracer={zone?.FreshTracerKg:G17}, minY={zone?.SpeciesKg?.Min():G17}, tracerExcess={(zone is null ? double.NaN : zone.FreshTracerKg - zone.MassKg):G17}.");
        if (zone.MassKg > 0)
        {
            try { _ = SpeciesThermodynamics.Temperature(zone.SpeciesKg, zone.InternalEnergyJ); }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"Zona no realizable: masa={zone.MassKg:G17} kg, U={zone.InternalEnergyJ:G17} J, u={zone.InternalEnergyJ / zone.MassKg:G17} J/kg.", exception);
            }
        }
        else if (zone.InternalEnergyJ != 0 || zone.FreshTracerKg != 0)
            throw new ArgumentException("Una zona vacía no puede retener energía ni trazador.");
    }

    private static BlairBankZoneSnapshot ZoneSnapshot(BlairBankZone zone, double volume, double temperature)
    {
        double mass = zone.MassKg;
        return new(mass, (double[])zone.SpeciesKg.Clone(), zone.FreshTracerKg, zone.InternalEnergyJ,
            volume, temperature, volume > 0 ? mass / volume : 0, mass > 0 ? zone.FreshTracerKg / mass : 0);
    }

    private static ScavengingZoneState ToScavengingZone(BlairBankZone zone) =>
        new(zone.SpeciesKg, zone.InternalEnergyJ, zone.FreshTracerKg);

    private static BlairBankZone Get(BlairBankState state, BlairBankZoneId id) =>
        id == BlairBankZoneId.Displacement ? state.Displacement : state.Mixing;

    private static double SpecificEnthalpy(double[] fractions, double temperature) =>
        SpeciesThermodynamics.Enthalpy(fractions, temperature);

    private static double MixtureGasConstant(double[] fractions) => SpeciesThermodynamics.GasConstant(fractions);

    private static BlairBankZone Clone(BlairBankZone zone) =>
        new((double[])zone.SpeciesKg.Clone(), zone.InternalEnergyJ, zone.FreshTracerKg);

    private static double[] SumSpecies(double[] a, double[] b)
    {
        var result = new double[a.Length];
        for (int i = 0; i < result.Length; i++) result[i] = a[i] + b[i];
        return result;
    }
}
