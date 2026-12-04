namespace Dino2.Core.GasDynamics;

/// <summary>Optional read-only visualization of accepted cell-center pressures. Never serialized in projects.</summary>
public sealed record DuctPressureFrame(double AngleDeg, double IntakeStepM, float[] IntakePa,
    double ExhaustStepM, float[] ExhaustPa)
{
    public IReadOnlyList<TransferPressureProfile>? Transfers { get; init; }
}

/// <summary>Cell centres measured from the crankcase toward the cylinder, in metres and absolute Pa.</summary>
public sealed record TransferPressureProfile(int Branch, double StepM, float[] PressurePa);
