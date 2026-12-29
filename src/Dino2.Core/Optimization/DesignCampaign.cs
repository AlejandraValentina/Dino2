using System.Security.Cryptography;
using System.Text.Json;
using Dino2.Core.FourStroke;
using Dino2.Core.Studies;

namespace Dino2.Core.Optimization;

/// <summary>
/// Parámetro editable de una campaña de diseño: id, etiqueta, unidad, límites editables acotados
/// por los límites físicos de <see cref="StudyParameters"/>, paso de fabricación (0 = continuo) y
/// lectura/escritura sobre la configuración. Los límites son metadatos de la campaña (JSON),
/// no del proyecto original (misión, objetivo 4).
/// </summary>
public sealed record DesignParameterSpec(string Id, string Label, string Unit, double Minimum, double Maximum,
    double Step, Func<FourStrokeConfiguration, double> Read, Func<FourStrokeConfiguration, double, FourStrokeConfiguration> Write)
{
    /// <summary>Cota del diseño OPT-01: más dimensiones exigen muestreo mayor (justificación registrada).</summary>
    public const int MaximumFreeParameters = 6;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !double.IsFinite(Minimum) || !double.IsFinite(Maximum) || Minimum >= Maximum)
            throw new ArgumentException($"Parámetro '{Id}': límites inválidos.");
        if (!double.IsFinite(Step) || Step < 0)
            throw new ArgumentException($"Parámetro '{Id}': paso de fabricación inválido.");
        if (Read is null || Write is null)
            throw new ArgumentException($"Parámetro '{Id}': sin lectura/escritura sobre la configuración.");
    }

    /// <summary>Crea un spec con límites de campaña dentro de la cota física de <see cref="StudyParameters"/>.</summary>
    public static DesignParameterSpec FromStudy(StudyParameter parameter, double minimum, double maximum, double step)
    {
        var spec = StudyParameters.Get(parameter);
        if (!double.IsFinite(minimum) || !double.IsFinite(maximum) || minimum >= maximum ||
            minimum < spec.Minimum || maximum > spec.Maximum)
            throw new ArgumentException($"Los límites de {parameter} deben estar dentro de [{spec.Minimum}, {spec.Maximum}] y ser crecientes.");
        return new DesignParameterSpec(parameter.ToString(), spec.Label, spec.Unit, minimum, maximum, step, spec.Read, spec.Write);
    }
}

public enum DesignConstraintKind
{
    MaxPeakPressurePa, MaxPeakTemperatureK, MinMeanPowerW,
    MinValveContactForceN, MinSpringBlockMarginM
}

/// <summary>
/// Restricción física o de fabricación declarativa y serializable.
/// Dura (Hard=true): rechaza el candidato (se reporta como inválida con motivo estructurado,
/// mismo criterio que ModelDomainException → Inadmissible en StudyRunner.Solve).
/// Blanda (Hard=false): no rechaza; se registra y ordena en el frente (sin penalización arbitraria).
/// </summary>
public sealed record DesignConstraint(string Id, DesignConstraintKind Kind, double Limit, bool Hard)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !double.IsFinite(Limit) || !Enum.IsDefined(Kind))
            throw new ArgumentException($"Restricción '{Id}': tipo o límite inválido.");
    }
}

public sealed record DesignViolation(string ConstraintId, double Observed, double Limit);

/// <summary>
/// Resultado propio de restricciones del optimizador (diseño OPT-01, corrección 3 de OPT-01-implementation):
/// conserva separadamente el estado del solver y el veredicto de restricciones.
/// </summary>
public sealed record DesignFeasibility(bool Feasible, IReadOnlyList<DesignViolation> Violations)
{
    public static DesignFeasibility Ok { get; } = new(true, Array.Empty<DesignViolation>());
}

/// <summary>Evalúa restricciones duras/blandas sobre una curva. Sin fórmulas duplicadas: la potencia media
/// se obtiene reutilizando StudyObjective(MeanPower) con su promedio trapecial uniforme.</summary>
public static class DesignConstraintSet
{
    public static DesignFeasibility Evaluate(IReadOnlyList<DesignConstraint> constraints, IReadOnlyList<StudyPoint> points)
    {
        ArgumentNullException.ThrowIfNull(constraints);
        ArgumentNullException.ThrowIfNull(points);
        var violations = new List<DesignViolation>();
        if (points.Count == 0)
        {
            violations.Add(new DesignViolation("(curva)", double.NaN, 0));
            return new DesignFeasibility(false, violations);
        }

        // Falla cerrada (corrección de la revisión OPT-02): una observación no finita (NaN/Inf) no puede
        // considerarse satisfecha ni conforme; rechaza el candidato independientemente de la dureza.
        bool rejected = false;
        foreach (var constraint in constraints)
        {
            double observed = constraint.Kind switch
            {
                DesignConstraintKind.MaxPeakPressurePa => points.Max(p => p.PeakPressurePa),
                DesignConstraintKind.MaxPeakTemperatureK => points.Max(p => p.PeakTemperatureK),
                DesignConstraintKind.MinMeanPowerW => new StudyObjective(ObjectiveKind.MeanPower).Evaluate(points).Score ?? double.NaN,
                DesignConstraintKind.MinValveContactForceN => points.Min(p => p.MinimumValveContactForceN ?? double.NaN),
                DesignConstraintKind.MinSpringBlockMarginM => points.Min(p => p.MinimumSpringBlockMarginM ?? double.NaN),
                _ => double.NaN
            };
            if (!double.IsFinite(observed))
            {
                violations.Add(new DesignViolation(constraint.Id, observed, constraint.Limit));
                rejected = true;
                continue;
            }
            bool breached = constraint.Kind switch
            {
                DesignConstraintKind.MinMeanPowerW or DesignConstraintKind.MinValveContactForceN or
                    DesignConstraintKind.MinSpringBlockMarginM => observed < constraint.Limit,
                _ => observed > constraint.Limit
            };
            if (breached)
            {
                violations.Add(new DesignViolation(constraint.Id, observed, constraint.Limit));
                if (constraint.Hard) rejected = true;
            }
        }

        return new DesignFeasibility(!rejected, violations);
    }
}

/// <summary>
/// Campaña de diseño: línea base inmutable (captura + hash SHA256 de la configuración serializada,
/// patrón ResultProvenance/PhysicalCalibrationService), parámetros y límites editables, objetivos,
/// restricciones, semilla, tamaño de muestra y presupuesto de evaluaciones.
/// </summary>
public sealed record DesignCampaign
{
    /// <summary>Tope de muestra inicial (precedente: presupuesto y tope de variantes de Studies).</summary>
    public const int MaximumSampleSize = 64;

    /// <summary>Presupuesto inicial propuesto por OPT-01 (precedente StudyPlan.MaximumVariants=96); editable.</summary>
    public const int DefaultBudget = 128;

    public string Name { get; }
    public FourStrokeConfiguration Base { get; }
    public IReadOnlyList<DesignParameterSpec> Parameters { get; }
    public IReadOnlyList<StudyObjective> Objectives { get; }
    public IReadOnlyList<DesignConstraint> Constraints { get; }
    public long Seed { get; }
    public int SampleSize { get; }
    public int MaximumEvaluations { get; }
    public bool AdaptiveProbe { get; }

    /// <summary>Huella SHA256 de la campaña (configuración base + specs + objetivos + restricciones + semilla + presupuesto).</summary>
    public string CampaignHash { get; }

    public DesignCampaign(string name, FourStrokeConfiguration baseConfiguration, IReadOnlyList<DesignParameterSpec> parameters,
        IReadOnlyList<StudyObjective> objectives, IReadOnlyList<DesignConstraint> constraints,
        long seed, int sampleSize, int maximumEvaluations, bool adaptiveProbe = true)
    {
        ArgumentNullException.ThrowIfNull(baseConfiguration);
        if (parameters is null || parameters.Count is < 1 or > DesignParameterSpec.MaximumFreeParameters ||
            parameters.Any(p => p is null) || parameters.Select(p => p.Id).Distinct().Count() != parameters.Count)
            throw new ArgumentException($"Elegí entre uno y {DesignParameterSpec.MaximumFreeParameters} parámetros distintos.");
        if (objectives is null || objectives.Count < 1 || objectives.Any(o => o is null))
            throw new ArgumentException("La campaña requiere al menos un objetivo.");
        if (constraints is null || constraints.Any(c => c is null) ||
            constraints.Select(c => c.Id).Distinct().Count() != constraints.Count)
            throw new ArgumentException("Las restricciones deben tener ids distintos.");
        foreach (var parameter in parameters) parameter.Validate();
        foreach (var constraint in constraints) constraint.Validate();
        if (sampleSize < 1 || sampleSize > MaximumSampleSize)
            throw new ArgumentException($"La muestra inicial debe estar entre 1 y {MaximumSampleSize}.");
        if (maximumEvaluations < sampleSize + 1)
            throw new ArgumentException("El presupuesto debe cubrir la línea base y al menos una muestra.");
        baseConfiguration.Validate(false);

        Name = name;
        Base = baseConfiguration;
        Parameters = Array.AsReadOnly(parameters.ToArray());
        Objectives = Array.AsReadOnly(objectives.ToArray());
        Constraints = Array.AsReadOnly(constraints.ToArray());
        Seed = seed;
        SampleSize = sampleSize;
        MaximumEvaluations = maximumEvaluations;
        AdaptiveProbe = adaptiveProbe;
        CampaignHash = ComputeHash();
    }

    private string ComputeHash()
    {
        var payload = new List<string>
        {
            JsonSerializer.Serialize(Base),
            string.Join('|', Parameters.Select(p => $"{p.Id}:{p.Minimum:R}:{p.Maximum:R}:{p.Step:R}")),
            string.Join('|', Objectives.Select(o => $"{o.Kind}:{o.Band?.Start}:{o.Band?.End}:{o.LowBand?.Start}:{o.LowBand?.End}:{o.AllowedLowLossNm:R}")),
            string.Join('|', Constraints.Select(c => $"{c.Id}:{c.Kind}:{c.Limit:R}:{c.Hard}")),
            Seed.ToString(), SampleSize.ToString(), MaximumEvaluations.ToString(), AdaptiveProbe.ToString()
        };
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', payload))));
    }
}
