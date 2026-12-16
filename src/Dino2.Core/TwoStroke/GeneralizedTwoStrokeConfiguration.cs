using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;

namespace Dino2.Core.TwoStroke;

/// <summary>One shared 2T exhaust group (primary duct + junction volume before the common expansion tail).</summary>
public sealed record TwoStrokeExhaustGroup(string Id, TwoStrokeSharedExhaust Exhaust);

/// <summary>
/// Generalized 2T multicylinder configuration (1.4 §8, §10): 360° architecture,
/// one full 2T configuration per physical cylinder (geometry, ports, intake
/// type, scavenging, exhaust system may differ), explicit intake/exhaust
/// manifold groups, simultaneous firing admitted, and an optional shared
/// crankcase whose instantaneous volume is the sum of the member pistons'
/// kinematic contributions plus a declared minimum volume.
/// Advanced exhausts (auxiliary ports + own header) are admitted per cylinder
/// only on individual (ungrouped) exhausts; grouped exhausts use the common
/// primary + junction + expansion tail of the group.
/// </summary>
public sealed record GeneralizedTwoStrokeConfiguration(
    GeneralizedArchitecture Architecture,
    IReadOnlyList<TwoStrokeConfiguration> Cylinders,
    IReadOnlyList<GasManifoldGroup> IntakeGroups,
    IReadOnlyList<TwoStrokeExhaustGroup> ExhaustGroups,
    IReadOnlyList<CylinderGasAssignment> Assignments,
    bool SharedCrankcase = false,
    double SharedCrankcaseMinimumM3 = 0)
{
    public const string ModelId = "two-stroke-generalized-network-v1";
    public int Count => Architecture.Count;
    public double DisplacementM3 => Cylinders.Sum(c => c.Geometry.DisplacementM3);
    public TwoStrokeConfiguration TemplateCylinder => Cylinders[0];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AcceleratePeriodicity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PeriodicVerificationCycles { get; init; }
    internal int RequiredVerificationCycles => PeriodicVerificationCycles != 0 ? PeriodicVerificationCycles :
        AcceleratePeriodicity ? 5 : 2;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TwoStrokeBlairProfile>? BlairProfilesByCylinder { get; init; }

    /// <summary>Minimum shared-crankcase volume over the cycle (0 when crankcases are separate).</summary>
    public double SharedCrankcaseMinimumOverCycleM3 => SharedCrankcase ? SharedVolumeExtremes().Minimum : 0;

    internal (double Minimum, double Maximum) SharedVolumeExtremes()
    {
        double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
        for (int step = 0; step < 720; step++)
        {
            double volume = SharedCrankcaseVolumeAt(step * .5);
            minimum = Math.Min(minimum, volume);
            maximum = Math.Max(maximum, volume);
        }
        return (minimum, maximum);
    }

    /// <summary>
    /// Total shared crankcase volume at global crank angle θ:
    /// Vmin + Σᵢ (dispᵢ + clearanceᵢ − Vcᵢ(θᵢ)). Each member term is the same
    /// contribution the single-piston law would give above its own minimum.
    /// </summary>
    public double SharedCrankcaseVolumeAt(double globalAngleDeg)
    {
        double volume = SharedCrankcaseMinimumM3;
        for (int i = 0; i < Count; i++)
        {
            var mech = Architecture.Cylinders[i];
            var geometry = Cylinders[i].Geometry;
            double psi = MulticylinderArchitecture.Wrap180(globalAngleDeg + mech.CrankPhaseDeg - mech.AxisFromVerticalDeg);
            double vc = SliderCrank.At(geometry, psi).VolumeM3;
            volume += geometry.DisplacementM3 + TwoStrokeGeometry.Clearance(geometry) - vc;
        }
        return volume;
    }

    public static string RestartFingerprint(GeneralizedTwoStrokeConfiguration configuration)
    {
        var normalized = configuration with
        {
            Cylinders = configuration.Cylinders.Select(c => c with
            {
                Numerics = c.Numerics with { MaximumCycles = 2000, MaximumStepAttempts = 0 }
            }).ToArray(),
            AcceleratePeriodicity = false,
            PeriodicVerificationCycles = 2
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        { Configuration = normalized, LayoutVersion = 1 })));
    }

    /// <summary>Template from one cylinder configuration replicated, with grouping applied.</summary>
    public static GeneralizedTwoStrokeConfiguration Template(GeneralizedArchitecture architecture,
        TwoStrokeConfiguration templateCylinder, GasGrouping intakeGrouping = GasGrouping.Individual,
        GasGrouping exhaustGrouping = GasGrouping.Individual, ManifoldSide? intakeSide = null,
        TwoStrokeSharedExhaust? exhaustGroup = null, bool sharedCrankcase = false,
        double sharedCrankcaseMinimumM3 = 0)
    {
        ArgumentNullException.ThrowIfNull(architecture);
        ArgumentNullException.ThrowIfNull(templateCylinder);
        intakeSide ??= new(new(.26, .058, .058, 8), .0012);
        exhaustGroup ??= new(new(.24, .036, .035, 12), .00055);
        var (intakeGroups, intakeIds) = BuildIntakeGroups(architecture, intakeGrouping, intakeSide);
        var (exhaustGroups, exhaustIds) = BuildExhaustGroups(architecture, exhaustGrouping, exhaustGroup);
        var assignments = architecture.Cylinders.Select(c => new CylinderGasAssignment(
            intakeIds?.Invoke(c), exhaustIds?.Invoke(c))).ToArray();
        return new(architecture, architecture.Cylinders.Select(_ => templateCylinder).ToArray(),
            intakeGroups, exhaustGroups, assignments, sharedCrankcase, sharedCrankcaseMinimumM3);
    }

    private static (IReadOnlyList<GasManifoldGroup> Groups, Func<GeneralizedCylinder, string>? IdFor)
        BuildIntakeGroups(GeneralizedArchitecture architecture, GasGrouping grouping, ManifoldSide side)
    {
        switch (grouping)
        {
            case GasGrouping.Individual: return ([], null);
            case GasGrouping.Common: return ([new("intake-all", side)], _ => "intake-all");
            case GasGrouping.ByBank:
                return (architecture.Cylinders.Select(c => c.BankId).Distinct()
                    .Select(b => new GasManifoldGroup($"intake-{b}", side)).ToArray(), c => $"intake-{c.BankId}");
            case GasGrouping.ByRow:
                return (architecture.Cylinders.Select(c => c.RowId).Distinct()
                    .Select(r => new GasManifoldGroup($"intake-{r}", side)).ToArray(), c => $"intake-{c.RowId}");
            default: throw new ArgumentOutOfRangeException(nameof(grouping));
        }
    }

    private static (IReadOnlyList<TwoStrokeExhaustGroup> Groups, Func<GeneralizedCylinder, string>? IdFor)
        BuildExhaustGroups(GeneralizedArchitecture architecture, GasGrouping grouping, TwoStrokeSharedExhaust side)
    {
        switch (grouping)
        {
            case GasGrouping.Individual: return ([], null);
            case GasGrouping.Common: return ([new("exhaust-all", side)], _ => "exhaust-all");
            case GasGrouping.ByBank:
                return (architecture.Cylinders.Select(c => c.BankId).Distinct()
                    .Select(b => new TwoStrokeExhaustGroup($"exhaust-{b}", side)).ToArray(), c => $"exhaust-{c.BankId}");
            case GasGrouping.ByRow:
                return (architecture.Cylinders.Select(c => c.RowId).Distinct()
                    .Select(r => new TwoStrokeExhaustGroup($"exhaust-{r}", side)).ToArray(), c => $"exhaust-{c.RowId}");
            default: throw new ArgumentOutOfRangeException(nameof(grouping));
        }
    }

    public GeneralizedTwoStrokeConfiguration WithCylinderConfig(int index, TwoStrokeConfiguration config) =>
        this with { Cylinders = Cylinders.Select((c, i) => i == index ? config : c).ToArray() };

    public GeneralizedTwoStrokeConfiguration WithAssignment(int index, CylinderGasAssignment assignment) =>
        this with { Assignments = Assignments.Select((a, i) => i == index ? assignment : a).ToArray() };

    public void Validate()
    {
        if (Architecture is null) throw new ArgumentException("Falta la arquitectura generalizada 2T.");
        Architecture.Validate();
        if (Architecture.CyclePeriodDeg != 360)
            throw new ArgumentException("La red gaseosa 2T generalizada requiere una arquitectura de ciclo 360°.");
        if (SharedCrankcase)
            throw new ArgumentException(
                "Cárter compartido 2T no implementado: el inventario termodinámico común aún no está acoplado; use cárteres individuales.");
        if (Cylinders is null || Cylinders.Count != Count || Assignments is null || Assignments.Count != Count ||
            IntakeGroups is null || ExhaustGroups is null)
            throw new ArgumentException("Se requieren una configuración 2T por cilindro físico y su asignación gaseosa.");
        var template = Cylinders[0];
        for (int i = 0; i < Cylinders.Count; i++)
        {
            var c = Cylinders[i] ?? throw new ArgumentException($"Falta la configuración del cilindro {i + 1}.");
            c.Validate();
            var mech = Architecture.Cylinders[i];
            if (c.Geometry.BoreM != mech.BoreM || c.Geometry.StrokeM != mech.StrokeM || c.Geometry.RodLengthM != mech.RodLengthM)
                throw new ArgumentException($"Cilindro {mech.Id}: la geometría gaseosa debe coincidir con la mecánica declarada.");
            if (c.Numerics.IntakeRadialMouth is not null || c.Numerics.ExhaustRadialMouth is not null)
                throw new ArgumentException("El exterior radial se admite actualmente en el monocilíndrico.");
            if (c.Combustion.PartialOxidation is not null)
                throw new ArgumentException("La oxidación UV parcial se admite actualmente en el monocilíndrico.");
            if (c.Numerics.Integrator != TwoStrokeIntegrator.Heun)
                throw new ArgumentException("La red 2T usa el integrador conjunto Heun.");
            if (c.Numerics != template.Numerics)
                throw new ArgumentException("Todos los cilindros comparten numerics en una simulación conjunta 2T.");
            if (!c.SpeedValues().SequenceEqual(template.SpeedValues()))
                throw new ArgumentException("Todos los cilindros comparten el barrido de RPM en una simulación conjunta 2T.");
            var assignment = Assignments[i];
            if (c.AdvancedExhaust is not null && assignment.ExhaustGroupId is not null)
                throw new ArgumentException($"Cilindro {mech.Id}: el escape avanzado (auxiliares) requiere escape individual, sin colector compartido.");
            if (assignment.ExhaustGroupId is not null && c.Expansion.Restriction is not null)
                throw new ArgumentException($"Cilindro {mech.Id}: la restricción localizada requiere el escape individual de cada cilindro.");
        }
        if (BlairProfilesByCylinder is { } profiles)
        {
            if (profiles.Count != Count || Cylinders.Any(c => !c.UsesBlairScavenging))
                throw new ArgumentException("Se requiere un perfil Blair por cilindro y el barrido Blair habilitado.");
            foreach (var profile in profiles)
            {
                profile.Validate();
                TwoStrokeConfiguration.ValidateScavengingOperatingProfile(profile);
            }
        }
        if (PeriodicVerificationCycles != 0 &&
            (PeriodicVerificationCycles < 2 || PeriodicVerificationCycles > template.Numerics.MaximumCycles))
            throw new ArgumentException("La verificación periódica requiere entre dos ciclos y el presupuesto total.");
        foreach (var (groups, label) in new[] { (IntakeGroups.Select(g => g.Id), "admisión"), (ExhaustGroups.Select(g => g.Id), "escape") })
            if (groups.Distinct(StringComparer.Ordinal).Count() != groups.Count())
                throw new ArgumentException($"Grupos de {label}: identificadores únicos requeridos.");
        foreach (var g in IntakeGroups) g.Side?.Validate();
        foreach (var g in ExhaustGroups)
        {
            if (g.Exhaust is not { } e)
                throw new ArgumentException("Grupo de escape incompleto.");
            if (e.Primary is null || !double.IsFinite(e.JunctionVolumeM3) || e.JunctionVolumeM3 is < .0001 or > .03)
                throw new ArgumentException("Escape por grupo: primario y volumen de unión de 0,1–30 L.");
            e.Primary.Validate();
            if (e.Radiation is { } radiation)
            {
                if (!template.Numerics.RadiatingExhaust) throw new ArgumentException("La radiación de boca requiere la frontera radiativa activa.");
                radiation.Validate();
            }
        }
        var intakeIds = IntakeGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        var exhaustIds = ExhaustGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var assignment in Assignments)
        {
            if (assignment.IntakeGroupId is { } intake && !intakeIds.Contains(intake))
                throw new ArgumentException($"Grupo de admisión inexistente: {intake}.");
            if (assignment.ExhaustGroupId is { } exhaust && !exhaustIds.Contains(exhaust))
                throw new ArgumentException($"Grupo de escape inexistente: {exhaust}.");
        }
    }
}

/// <summary>Generalized 2T cycle sample (per-group manifold pressures + acoustic mouth data when radiating).</summary>
public sealed record GeneralizedTwoStrokeSample(double AngleDeg, double GasTorqueNm,
    IReadOnlyDictionary<string, ManifoldPressures> IntakeByGroup,
    IReadOnlyDictionary<string, ManifoldPressures> ExhaustByGroup)
{
    public double RadiatedAcousticPowerW { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? IncidentAcousticPressurePa { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMouthPressurePa { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMouthOutwardVelocityMps { get; init; }
}

/// <summary>One operating point of the generalized 2T network.</summary>
public sealed record GeneralizedTwoStrokePoint(int Rpm, double IndicatedPowerW, double ShaftPowerW,
    double IndicatedTorqueNm, double ShaftTorqueNm, double ImepPa, double BmepPa, double? BsfcGPerKwh,
    IReadOnlyList<MultiTwoStrokeCylinder> Cylinders, IReadOnlyList<GeneralizedTwoStrokeSample> Cycle,
    TwoStrokeBalance Balance, double MaximumInterfaceSpeciesKg, double MaximumInterfaceEnergyJ, long CellEvaluations);

/// <summary>One generalized 2T run (periodic point or classified failure).</summary>
public sealed record GeneralizedTwoStrokeRun(int Rpm, TwoStrokeRunStatus Status, GeneralizedTwoStrokePoint? Point,
    string? Failure, TwoStrokeConvergence? Convergence, double Milliseconds)
{
    public MultiTwoStrokeRestartState? RestartState { get; init; }
}

/// <summary>Generalized 2T sweep result.</summary>
public sealed record GeneralizedTwoStrokeSweep(GeneralizedTwoStrokeConfiguration Configuration,
    IReadOnlyList<GeneralizedTwoStrokeRun> Runs)
{
    public ResultProvenance? Provenance { get; init; }
    public bool Complete => Runs.Count == Configuration.TemplateCylinder.SpeedValues().Count() &&
        Runs.All(r => r.Status == TwoStrokeRunStatus.Periodic);
}
