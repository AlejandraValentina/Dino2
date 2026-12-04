namespace Dino2.Core.GasDynamics;

/// <summary>Optional read-only visualization of accepted cell-center pressures. Never serialized in projects.</summary>
public sealed record DuctPressureFrame(double AngleDeg, double IntakeStepM, float[] IntakePa,
    double ExhaustStepM, float[] ExhaustPa);
