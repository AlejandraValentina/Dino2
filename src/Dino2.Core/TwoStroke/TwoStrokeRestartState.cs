using System.Security.Cryptography;
using System.Text.Json;

namespace Dino2.Core.TwoStroke;

/// <summary>Serializable conventional 2T restart point at the fixed EVO section.</summary>
public sealed record TwoStrokeRestartState(string ConfigurationSha256, int Rpm, double EvoAngleDeg,
    int CompletedCycles, long StepAttempts, int AcceptedSteps, int RejectedSteps, double[] State)
{
    public bool IsCompatible(TwoStrokeConfiguration configuration, int rpm) =>
        ConfigurationSha256 == TwoStrokeConfiguration.RestartFingerprint(configuration) && Rpm == rpm &&
        EvoAngleDeg == configuration.EffectiveExhaustPort(rpm).Opening(configuration.Geometry) && CompletedCycles >= 0 &&
        StepAttempts >= 0 && AcceptedSteps >= 0 && RejectedSteps >= 0 && State is not null &&
        State.All(double.IsFinite);
}

internal static class TwoStrokeRestart
{
    internal static TwoStrokeRestartState Create(TwoStrokeConfiguration configuration, int rpm, double evo,
        int completedCycles, long attempts, int accepted, int rejected, ReadOnlySpan<double> state) =>
        new(TwoStrokeConfiguration.RestartFingerprint(configuration), rpm, evo, completedCycles, attempts,
            accepted, rejected, state.ToArray());
}

/// <summary>Serializable joint network restart at its global 0–360 degree section.</summary>
public sealed record MultiTwoStrokeRestartState(string ConfigurationSha256, int Rpm, double[] PhasesDeg,
    int CompletedCycles, long StepAttempts, int AcceptedSteps, int RejectedSteps, double[] State)
{
    public bool IsCompatible(MultiTwoStrokeConfiguration configuration, int rpm) =>
        ConfigurationSha256 == MultiTwoStrokeConfiguration.RestartFingerprint(configuration) && Rpm == rpm &&
        PhasesDeg is not null && PhasesDeg.SequenceEqual(configuration.Phases.Values()) && CompletedCycles >= 0 &&
        StepAttempts >= 0 && AcceptedSteps >= 0 && RejectedSteps >= 0 && State is not null && State.All(double.IsFinite);

    public bool IsCompatible(GeneralizedTwoStrokeConfiguration configuration, int rpm) =>
        ConfigurationSha256 == GeneralizedTwoStrokeConfiguration.RestartFingerprint(configuration) && Rpm == rpm &&
        PhasesDeg is not null && PhasesDeg.Length == configuration.Count && CompletedCycles >= 0 &&
        StepAttempts >= 0 && AcceptedSteps >= 0 && RejectedSteps >= 0 && State is not null &&
        State.All(double.IsFinite);
}
