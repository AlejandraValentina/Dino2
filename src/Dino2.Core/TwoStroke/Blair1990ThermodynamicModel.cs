using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Progress and reference state for the thermodynamic interpretation of Blair 1990.</summary>
public sealed record Blair1990ThermodynamicState(BlairBankState Bank,
    Blair1990Scavenging.Parameters Parameters, double ReferenceVolumeM3,
    double ReferencePressurePa, double FreshReferenceTemperatureK,
    double ScavengeRatio, double CumulativeBypassEquivalentVolumeM3,
    double CumulativeDisplacementEquivalentVolumeM3,
    double CumulativeMixingInputEquivalentVolumeM3,
    double CumulativeFreshExhaustEquivalentVolumeM3);

public sealed record Blair1990ThermodynamicStep(Blair1990ThermodynamicState State,
    BlairBankStepResult ThermodynamicStep, Blair1990Scavenging.MechanismIncrement Mechanism,
    double ExhaustFreshPurityVolume, double ScavengingEfficiencyVolume,
    double TrappingEfficiencyVolume, double ActualExhaustVolumeM3,
    double FreshSuppliedEquivalentVolumeM3, double FreshTrappedEquivalentVolumeM3,
    double FreshExhaustEquivalentVolumeM3);


/// <summary>
/// Conservative mapping of one Blair Prog. 3.2 increment onto two thermodynamic zones and
/// a direct bypass stream. Blair's Y and S laws remain empirical; mass and energy transfer
/// through each mechanism use the current donor composition, temperature and density.
/// </summary>
public static partial class Blair1990ThermodynamicModel
{
    public static Blair1990ThermodynamicState Start(BlairBankState initial,
        Blair1990Scavenging.Parameters parameters, double freshReferenceTemperatureK)
        => Start(initial, parameters, freshReferenceTemperatureK, initial.TotalVolumeM3);

    /// <summary>Starts progress on a fixed scavenging reference volume, typically swept volume.</summary>
    public static Blair1990ThermodynamicState Start(BlairBankState initial,
        Blair1990Scavenging.Parameters parameters, double freshReferenceTemperatureK,
        double referenceVolumeM3)
    {
        if (!(freshReferenceTemperatureK >= 200 && freshReferenceTemperatureK <= 6000) ||
            !double.IsFinite(freshReferenceTemperatureK) || !(referenceVolumeM3 > 0) ||
            !double.IsFinite(referenceVolumeM3))
            throw new ArgumentOutOfRangeException(nameof(freshReferenceTemperatureK));
        var snapshot = BlairThermodynamicBank.Snapshot(initial);
        return new(initial, parameters, referenceVolumeM3, snapshot.PressurePa,
            freshReferenceTemperatureK, 0, 0, 0, 0, 0);
    }

    /// <summary>
    /// Converts an actual fresh donor mass to the current-pressure equivalent volume of §5.1.5,
    /// then advances the published mechanism using that SR increment.
    /// </summary>
    public static Blair1990ThermodynamicStep AdvanceForFreshMass(Blair1990ThermodynamicState initial,
        double freshMassKg, double durationSeconds, double[] freshMassFractions,
        double freshTemperatureK, double finalCylinderVolumeM3,
        bool reproduceBasicRegularization = true,
        double maximumVolumeFractionPerSubstep = .01, double maximumMassFractionPerSubstep = .02)
    {
        ValidateState(initial);
        if (!(freshMassKg > 0) || !double.IsFinite(freshMassKg) || freshMassFractions is null ||
            freshMassFractions.Length != SpeciesThermodynamics.ExtendedCount ||
            freshMassFractions.Any(x => !double.IsFinite(x) || x < 0) ||
            Math.Abs(freshMassFractions.Sum() - 1) > 1e-12 ||
            !(freshTemperatureK >= 200 && freshTemperatureK <= 6000))
            throw new ArgumentException("Masa o estado del donante fresco inválido.");
        double gasConstant = SpeciesThermodynamics.GasConstant(freshMassFractions);
        double equivalentVolume = freshMassKg * gasConstant * freshTemperatureK /
            BlairThermodynamicBank.Snapshot(initial.Bank).PressurePa;
        double increment = equivalentVolume / initial.ReferenceVolumeM3;
        return Advance(initial, increment, durationSeconds, freshMassFractions,
            freshTemperatureK, finalCylinderVolumeM3, reproduceBasicRegularization,
            maximumVolumeFractionPerSubstep, maximumMassFractionPerSubstep);
    }

    public static Blair1990ThermodynamicStep Advance(Blair1990ThermodynamicState initial,
        double scavengeRatioIncrement, double durationSeconds, double[] freshMassFractions,
        double freshTemperatureK, double finalCylinderVolumeM3,
        bool reproduceBasicRegularization = true,
        double maximumVolumeFractionPerSubstep = .01, double maximumMassFractionPerSubstep = .02)
    {
        ValidateState(initial);
        if (!(scavengeRatioIncrement > 0) || !(durationSeconds > 0) ||
            !(freshTemperatureK >= 200 && freshTemperatureK <= 6000) ||
            freshMassFractions is null || freshMassFractions.Length != SpeciesThermodynamics.ExtendedCount ||
            freshMassFractions.Any(x => !double.IsFinite(x) || x < 0) ||
            Math.Abs(freshMassFractions.Sum() - 1) > 1e-12)
            throw new ArgumentException("Incremento Blair o estado de entrada no válido.");

        var plan = Blair1990Scavenging.PlanIncrement(initial.Parameters, initial.ScavengeRatio,
            scavengeRatioIncrement, reproduceBasicRegularization);
        var before = BlairThermodynamicBank.Snapshot(initial.Bank);
        double compositionSum = freshMassFractions.Sum();
        var freshFractions = freshMassFractions.Select(x => x / compositionSum).ToArray();
        double freshR = SpeciesThermodynamics.GasConstant(freshFractions);
        double freshDensity = before.PressurePa / (freshR * freshTemperatureK);
        double suppliedVolume = scavengeRatioIncrement * initial.ReferenceVolumeM3;
        double bypassVolume = plan.ShortCircuitVolume * initial.ReferenceVolumeM3;
        double displacementVolume = plan.DisplacementVolume * initial.ReferenceVolumeM3;
        double mixingInputVolume = plan.MixingInputVolume * initial.ReferenceVolumeM3;
        double remainingVolume = plan.RemainingVolume * initial.ReferenceVolumeM3;

        double bypassMass = freshDensity * bypassVolume;
        double displacementMass = freshDensity * displacementVolume;
        double mixingInputMass = freshDensity * mixingInputVolume;
        double mixDensity = before.Mixing.DensityKgPerM3;
        if (remainingVolume > 0 && !(mixDensity > 0))
            throw new InvalidOperationException("El mecanismo de mezcla requiere inventario donante en la zona de mezcla.");
        double mixingOutMass = mixDensity * remainingVolume;
        var flows = new List<BlairBankFlow>(4);
        if (displacementMass > 0)
            flows.Add(new(displacementMass / durationSeconds, null, BlairBankZoneId.Displacement,
                freshFractions, freshTemperatureK, 1));
        if (mixingInputMass > 0)
            flows.Add(new(mixingInputMass / durationSeconds, null, BlairBankZoneId.Mixing,
                freshFractions, freshTemperatureK, 1));
        if (mixingOutMass > 0)
            flows.Add(new(mixingOutMass / durationSeconds, BlairBankZoneId.Mixing, null));
        if (bypassMass > 0)
            flows.Add(new(bypassMass / durationSeconds, null, null, freshFractions,
                freshTemperatureK, 1));

        var result = BlairThermodynamicBank.Advance(initial.Bank, finalCylinderVolumeM3,
            durationSeconds, flows, maximumVolumeFractionPerSubstep, maximumMassFractionPerSubstep);
        double freshOutOfMix = mixingOutMass * before.Mixing.FreshTracerFraction;
        double bypassEquivalentOut = bypassMass / (initial.ReferencePressurePa /
            (freshR * initial.FreshReferenceTemperatureK));
        double mixedFreshPartialVolume = freshOutOfMix * freshR * before.Mixing.TemperatureK /
            before.PressurePa;
        double actualExhaustVolume = remainingVolume + bypassMass / freshDensity;
        double exhaustFreshPurity = actualExhaustVolume > 0
            ? (mixedFreshPartialVolume + bypassMass / freshDensity) / actualExhaustVolume : 0;
        double trappedEquivalent = (result.State.Displacement.FreshTracerKg +
            result.State.Mixing.FreshTracerKg) / (initial.ReferencePressurePa /
            (freshR * initial.FreshReferenceTemperatureK));
        double freshExhaustEquivalent = freshOutOfMix / (initial.ReferencePressurePa /
            (freshR * initial.FreshReferenceTemperatureK)) + bypassEquivalentOut;
        double sr = initial.ScavengeRatio + scavengeRatioIncrement;
        double se = trappedEquivalent / initial.ReferenceVolumeM3;
        var nextState = initial with
        {
            Bank = result.State,
            ScavengeRatio = sr,
            CumulativeBypassEquivalentVolumeM3 = initial.CumulativeBypassEquivalentVolumeM3 + bypassEquivalentOut,
            CumulativeDisplacementEquivalentVolumeM3 = initial.CumulativeDisplacementEquivalentVolumeM3 + displacementVolume,
            CumulativeMixingInputEquivalentVolumeM3 = initial.CumulativeMixingInputEquivalentVolumeM3 + mixingInputVolume,
            CumulativeFreshExhaustEquivalentVolumeM3 = initial.CumulativeFreshExhaustEquivalentVolumeM3 + freshExhaustEquivalent
        };
        return new(nextState, result, plan, exhaustFreshPurity, se, sr > 0 ? se / sr : 0,
            actualExhaustVolume, suppliedVolume, trappedEquivalent, freshExhaustEquivalent);
    }

    private static void ValidateState(Blair1990ThermodynamicState state)
    {
        if (state is null || !(state.ReferenceVolumeM3 > 0) || !(state.ReferencePressurePa > 0) ||
            !(state.FreshReferenceTemperatureK >= 200 && state.FreshReferenceTemperatureK <= 6000) ||
            state.ScavengeRatio < 0 || !double.IsFinite(state.ReferenceVolumeM3 + state.ReferencePressurePa +
                state.FreshReferenceTemperatureK + state.ScavengeRatio + state.CumulativeBypassEquivalentVolumeM3 +
                state.CumulativeDisplacementEquivalentVolumeM3 + state.CumulativeMixingInputEquivalentVolumeM3 +
                state.CumulativeFreshExhaustEquivalentVolumeM3))
            throw new ArgumentException("Estado de progreso Blair termodinámico inválido.");
        _ = BlairThermodynamicBank.Snapshot(state.Bank);
    }
}
