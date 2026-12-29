using Dino2.Core.FourStroke;
using Dino2.Core.Optimization;
using Dino2.Core.Studies;

namespace Dino2.Core.FourStrokeDesign;

/// <summary>Design-engine parameters whose writes regenerate the same lift trace used by the 4T solver.</summary>
public static class CamDesignParameters
{
    public static DesignParameterSpec IntakeLiftMm(CamLobeDesign template, double minimumMm, double maximumMm, double stepMm = .1) =>
        ValveParameter("intake-lift-mm", "Alzada máxima de admisión", "mm", minimumMm, maximumMm, stepMm, template, true,
            (lobe, value) => lobe with { MaximumValveLiftM = value / 1000 });

    public static DesignParameterSpec ExhaustLiftMm(CamLobeDesign template, double minimumMm, double maximumMm, double stepMm = .1) =>
        ValveParameter("exhaust-lift-mm", "Alzada máxima de escape", "mm", minimumMm, maximumMm, stepMm, template, false,
            (lobe, value) => lobe with { MaximumValveLiftM = value / 1000 });

    public static DesignParameterSpec IntakeDurationDeg(CamLobeDesign template, double minimum, double maximum, double step = 1) =>
        ValveParameter("intake-duration-crank-deg", "Duración de admisión", "° cigüeñal", minimum, maximum, step, template, true,
            (lobe, value) => lobe with { DurationCrankDeg = value });

    public static DesignParameterSpec ExhaustDurationDeg(CamLobeDesign template, double minimum, double maximum, double step = 1) =>
        ValveParameter("exhaust-duration-crank-deg", "Duración de escape", "° cigüeñal", minimum, maximum, step, template, false,
            (lobe, value) => lobe with { DurationCrankDeg = value });

    public static DesignParameterSpec IntakeCenterDeg(CamLobeDesign template, double minimum, double maximum, double step = 1) =>
        ValveParameter("intake-center-crank-deg", "Centro de admisión", "° cigüeñal", minimum, maximum, step, template, true,
            (lobe, value) => lobe with { CenterCrankDeg = value });

    public static DesignParameterSpec LobeSeparationCamDeg(CamLobeDesign intakeTemplate, CamLobeDesign exhaustTemplate,
        double minimum, double maximum, double step = 1)
    {
        ValidateRange(minimum, maximum, step);
        return new("lobe-separation-cam-deg", "Separación entre centros de leva", "° árbol de levas", minimum, maximum, step,
            c => CamKinematics.LobeSeparationCamDeg(Current(c.IntakeValve, intakeTemplate).CenterCrankDeg,
                Current(c.ExhaustValve, exhaustTemplate).CenterCrankDeg),
            (c, value) =>
            {
                var current = Current(c.ExhaustValve, exhaustTemplate);
                double center = PositiveModulo(Current(c.IntakeValve, intakeTemplate).CenterCrankDeg - 2 * value, 720);
                return c with { ExhaustValve = (current with { CenterCrankDeg = center }).ApplyTo(c.ExhaustValve) };
            });
    }

    private static DesignParameterSpec ValveParameter(string id, string label, string unit, double minimum,
        double maximum, double step, CamLobeDesign template, bool intake,
        Func<CamLobeDesign, double, CamLobeDesign> update)
    {
        ArgumentNullException.ThrowIfNull(template);
        template.Validate(); ValidateRange(minimum, maximum, step);
        PoppetValve Valve(FourStrokeConfiguration c) => intake ? c.IntakeValve : c.ExhaustValve;
        return new(id, label, unit, minimum, maximum, step,
            c => id.Contains("lift", StringComparison.Ordinal) ? Valve(c).MaximumLiftM * 1000 :
                id.Contains("duration", StringComparison.Ordinal) ? Valve(c).ClosesDeg - Valve(c).OpensDeg :
                (Valve(c).OpensDeg + Valve(c).ClosesDeg) / 2,
            (c, value) =>
            {
                var valve = Valve(c);
                var current = update(Current(valve, template), value);
                var changed = current.ApplyTo(valve);
                return intake ? c with { IntakeValve = changed } : c with { ExhaustValve = changed };
            });
    }

    private static CamLobeDesign Current(PoppetValve valve, CamLobeDesign template) => template with
    {
        MaximumValveLiftM = valve.MaximumLiftM,
        DurationCrankDeg = valve.ClosesDeg - valve.OpensDeg,
        CenterCrankDeg = (valve.OpensDeg + valve.ClosesDeg) / 2
    };

    private static void ValidateRange(double minimum, double maximum, double step)
    {
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || minimum >= maximum ||
            !double.IsFinite(step) || step < 0)
            throw new ArgumentException("Parámetro de leva: límites o paso inválidos.");
    }

    private static double PositiveModulo(double value, double modulus) => (value % modulus + modulus) % modulus;
}

public static class FourStrokeCamCampaign
{
    public static DesignCampaign Create(string name, FourStrokeConfiguration baseConfiguration,
        IReadOnlyList<DesignParameterSpec> parameters, IReadOnlyList<StudyObjective> objectives,
        IReadOnlyList<DesignConstraint> constraints, long seed, int sampleSize, int maximumEvaluations,
        bool adaptiveProbe = true)
    {
        ArgumentNullException.ThrowIfNull(baseConfiguration);
        var speeds = baseConfiguration.Speeds.Values().ToArray();
        foreach (var objective in objectives) objective.Validate(speeds, baseConfiguration.Thermochemistry is not null);
        return new DesignCampaign(name, baseConfiguration, parameters, objectives, constraints, seed,
            sampleSize, maximumEvaluations, adaptiveProbe);
    }
}
