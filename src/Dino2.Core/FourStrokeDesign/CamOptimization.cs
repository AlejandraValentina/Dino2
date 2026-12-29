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

    public static DesignParameterSpec ExhaustCenterDeg(CamLobeDesign template, double minimum, double maximum, double step = 1) =>
        ValveParameter("exhaust-center-crank-deg", "Centro de escape", "° cigüeñal", minimum, maximum, step, template, false,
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

/// <summary>Stable parameter IDs for rebuilding solver-backed 4T campaigns from a checkpoint.</summary>
public static class FourStrokeDesignParameters
{
    public const string IntakeLift = "cam:intake-lift-mm";
    public const string ExhaustLift = "cam:exhaust-lift-mm";
    public const string IntakeDuration = "cam:intake-duration-crank-deg";
    public const string ExhaustDuration = "cam:exhaust-duration-crank-deg";
    public const string IntakeCenter = "cam:intake-center-crank-deg";
    public const string ExhaustCenter = "cam:exhaust-center-crank-deg";
    public const string LobeSeparation = "cam:lobe-separation-cam-deg";
    public const string StudyPrefix = "study:";

    /// <summary>
    /// Rebuilds one parameter from stable ID and SI-aware configuration writers. Cam dimensions
    /// regenerate the sampled valve profile, so they change the actual flow areas used by the solver.
    /// Study parameters reuse the validated 4T study registry; duct dimensions require an active duct.
    /// </summary>
    public static DesignParameterSpec Create(string id, FourStrokeConfiguration configuration,
        CamLobeDesign intakeTemplate, CamLobeDesign exhaustTemplate, double minimum, double maximum, double step)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(intakeTemplate);
        ArgumentNullException.ThrowIfNull(exhaustTemplate);
        return id switch
        {
            IntakeLift => CamDesignParameters.IntakeLiftMm(intakeTemplate, minimum, maximum, step),
            ExhaustLift => CamDesignParameters.ExhaustLiftMm(exhaustTemplate, minimum, maximum, step),
            IntakeDuration => CamDesignParameters.IntakeDurationDeg(intakeTemplate, minimum, maximum, step),
            ExhaustDuration => CamDesignParameters.ExhaustDurationDeg(exhaustTemplate, minimum, maximum, step),
            IntakeCenter => CamDesignParameters.IntakeCenterDeg(intakeTemplate, minimum, maximum, step),
            ExhaustCenter => CamDesignParameters.ExhaustCenterDeg(exhaustTemplate, minimum, maximum, step),
            LobeSeparation => CamDesignParameters.LobeSeparationCamDeg(intakeTemplate, exhaustTemplate, minimum, maximum, step),
            _ when id.StartsWith(StudyPrefix, StringComparison.Ordinal) => CreateStudy(id, configuration, minimum, maximum, step),
            _ => throw new ArgumentException($"ID de parámetro 4T desconocido: '{id}'.", nameof(id))
        };
    }

    private static DesignParameterSpec CreateStudy(string id, FourStrokeConfiguration configuration,
        double minimum, double maximum, double step)
    {
        if (!Enum.TryParse(id[StudyPrefix.Length..], ignoreCase: false, out StudyParameter parameter) ||
            !Enum.IsDefined(parameter))
            throw new ArgumentException($"Parámetro de estudio desconocido: '{id}'.", nameof(id));
        var spec = StudyParameters.Get(parameter);
        if (spec.RequiresDucts && configuration.Ducts is null)
            throw new ArgumentException($"{spec.Label} requiere conductos 1D activos.", nameof(id));
        // Keep the stable campaign namespace in the actual parameter ID as well as the factory
        // input. The study registry's legacy enum name is not sufficient to rebuild checkpoints.
        return DesignParameterSpec.FromStudy(parameter, minimum, maximum, step) with { Id = id };
    }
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
        // EngineSimulation always tracks fuel mass for the 4T cylinder model, including the
        // prescribed Wiebe path; MinimumBsfc remains ineligible when a candidate has no net fuel.
        foreach (var objective in objectives) objective.Validate(speeds, tracksFuel: true);
        return new DesignCampaign(name, baseConfiguration, parameters, objectives, constraints, seed,
            sampleSize, maximumEvaluations, adaptiveProbe);
    }
}
