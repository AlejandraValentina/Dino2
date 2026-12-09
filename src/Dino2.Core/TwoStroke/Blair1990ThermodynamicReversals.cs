namespace Dino2.Core.TwoStroke;

public sealed record Blair1990AuxiliaryFlowStep(Blair1990ThermodynamicState State,
    BlairBankStepResult ThermodynamicStep, double ScavengeRatioDelta);

public static partial class Blair1990ThermodynamicModel
{
    /// <summary>
    /// Applies prescribed return and recirculation streams between Blair mechanism increments.
    /// Only streams explicitly marked as crossing transfers change SR. Their signed equivalent
    /// volume is integrated at the current cylinder pressure and the actual donor composition and
    /// temperature. Exhaust return keeps its tracer and enthalpy but does not become transfer flow
    /// or fresh charge by assumption. Progress is never reset at a cycle boundary.
    /// </summary>
    public static Blair1990AuxiliaryFlowStep ApplyAuxiliaryFlows(Blair1990ThermodynamicState initial,
        double finalCylinderVolumeM3, double durationSeconds, IReadOnlyList<BlairBankFlow> flows,
        double maximumVolumeFractionPerSubstep = .01, double maximumMassFractionPerSubstep = .02)
    {
        ValidateState(initial);
        var result = BlairThermodynamicBank.Advance(initial.Bank, finalCylinderVolumeM3,
            durationSeconds, flows, maximumVolumeFractionPerSubstep, maximumMassFractionPerSubstep);
        double signedScavengeRatioDelta = result.Balance.SignedTransferEquivalentVolumeM3 /
            initial.ReferenceVolumeM3;
        double nextRatio = initial.ScavengeRatio + signedScavengeRatioDelta;
        if (nextRatio < 0)
            throw new ArgumentOutOfRangeException(nameof(flows),
                "El retorno no puede reducir SR por debajo de cero; el progreso no se reinicia ni se recorta.");
        return new(initial with { Bank = result.State, ScavengeRatio = nextRatio }, result,
            signedScavengeRatioDelta);
    }
}
