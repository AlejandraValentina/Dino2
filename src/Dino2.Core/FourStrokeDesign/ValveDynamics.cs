namespace Dino2.Core.FourStrokeDesign;

public sealed record ValveSpringDesign(double ValveMassKg, double RetainerMassKg, double EffectiveSpringMassKg,
    double StiffnessNPerM, double PreloadN, double InstalledHeightM, double SolidHeightM,
    double DampingNsPerM, double GasForceN)
{
    public string Provenance { get; init; } = "estimación ingresada para análisis preliminar; no es medición de hardware";
    public double MovingMassKg => ValveMassKg + RetainerMassKg + EffectiveSpringMassKg;

    public void Validate()
    {
        static void Positive(double value, string label, bool allowZero = false)
        {
            if (!double.IsFinite(value) || value < 0 || (!allowZero && value == 0))
                throw new ArgumentException($"{label}: valor SI inválido.");
        }
        Positive(ValveMassKg, "Masa de válvula"); Positive(RetainerMassKg, "Masa de platillo", true);
        Positive(EffectiveSpringMassKg, "Masa efectiva de resorte", true);
        Positive(StiffnessNPerM, "Rigidez de resorte"); Positive(PreloadN, "Precarga", true);
        Positive(InstalledHeightM, "Altura instalada"); Positive(SolidHeightM, "Altura de bloqueo");
        Positive(DampingNsPerM, "Amortiguamiento", true);
        if (!double.IsFinite(GasForceN) || MovingMassKg <= 0 || SolidHeightM >= InstalledHeightM || string.IsNullOrWhiteSpace(Provenance))
            throw new ArgumentException("Masa total, fuerza de gas o alturas de resorte inválidas.");
    }
}

public sealed record ValveDynamicSample(double CrankAngleDeg, double LiftM, double SpringForceN,
    double InertialForceN, double DampingForceN, double GasForceN, double RequiredCamContactForceN,
    double SpringHeightM, double BlockMarginM);

public sealed record ValveDynamicsAnalysis(double Rpm, double NaturalFrequencyHz, double ValveEventFrequencyHz,
    double FrequencyRatio, double MinimumContactForceN, double MaximumContactForceN,
    double MaximumInertialForceN, double MinimumBlockMarginM, bool ContactLossPredicted,
    bool SpringBlockPredicted, IReadOnlyList<ValveDynamicSample> Samples,
    string ModelLimitations);

/// <summary>
/// Preliminary prescribed-cam, one-degree-of-freedom force balance. It is not a dynamic simulation
/// of a flexible spring or a multi-body valvetrain and is not a fatigue or safety certification.
/// </summary>
public static class ValveSpringModel
{
    public static ValveDynamicsAnalysis Evaluate(CamLobeDesign lobe, ValveSpringDesign spring, double rpm,
        double sampleStepCrankDeg = 1)
    {
        ArgumentNullException.ThrowIfNull(lobe); ArgumentNullException.ThrowIfNull(spring);
        lobe.Validate(); spring.Validate();
        if (!double.IsFinite(rpm) || rpm <= 0) throw new ArgumentOutOfRangeException(nameof(rpm));
        var kinematics = CamKinematics.Analyze(lobe, lobe, rpm, sampleStepCrankDeg);
        var samples = new ValveDynamicSample[kinematics.Samples.Count - 1];
        for (int i = 0; i < samples.Length; i++)
        {
            var motion = kinematics.Samples[i];
            double compression = motion.ValveLiftM;
            double springForce = spring.PreloadN + spring.StiffnessNPerM * compression;
            double inertia = spring.MovingMassKg * motion.ValveAccelerationMPerS2;
            double damping = spring.DampingNsPerM * motion.ValveVelocityMPerS;
            double contact = inertia + damping + springForce - spring.GasForceN;
            double height = spring.InstalledHeightM - motion.ValveLiftM;
            samples[i] = new(motion.CrankAngleDeg, motion.ValveLiftM, springForce, inertia, damping, spring.GasForceN,
                contact, height, height - spring.SolidHeightM);
        }
        double natural = Math.Sqrt(spring.StiffnessNPerM / spring.MovingMassKg) / (2 * Math.PI);
        double eventFrequency = rpm / 120.0;
        return new(rpm, natural, eventFrequency, eventFrequency / natural,
            samples.Min(p => p.RequiredCamContactForceN), samples.Max(p => p.RequiredCamContactForceN),
            samples.Max(p => Math.Abs(p.InertialForceN)), samples.Min(p => p.BlockMarginM),
            samples.Any(p => p.RequiredCamContactForceN < 0), samples.Any(p => p.BlockMarginM <= 0),
            Array.AsReadOnly(samples),
            "Modelo cuasiestático con leva prescrita, masa concentrada, resorte lineal y amortiguamiento viscoso. No incluye surge, modos distribuidos, elasticidad/contacto de cadena, impacto/ rebote, fricción variable ni fatiga. La fuerza de gas es constante y positiva en dirección de apertura.");
    }
}
