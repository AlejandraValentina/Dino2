using Dino2.Core.FourStroke;
using Dino2.Core.Supercharging;

namespace Dino2.Core.Multicylinder;

/// <summary>How cylinders are grouped onto shared intake/exhaust manifolds.</summary>
public enum GasGrouping { Individual, Common, ByBank, ByRow }

/// <summary>One shared manifold (trunk duct + mixed junction volume) of the generalized gas network.</summary>
public sealed record GasManifoldGroup(string Id, ManifoldSide Side);

/// <summary>Gas-network membership of one cylinder; null group = own reservoirs/ducts (individual branch).</summary>
public sealed record CylinderGasAssignment(string? IntakeGroupId, string? ExhaustGroupId);

/// <summary>
/// Generalized 4T multicylinder gas configuration (1.4 §8–9, §11): a
/// <see cref="GeneralizedArchitecture"/> (720°), one full 4T cylinder
/// configuration per physical cylinder (geometry, valves, ducts, reservoirs
/// may differ per cylinder), and explicit intake/exhaust manifold groups.
/// Cylinders sharing a group exchange with the same mixed junction volume +
/// trunk duct; cylinders without a group keep their individual branches.
/// The exterior mixture/reservoir of a group is taken from its first member
/// (documented limitation; mixtures are not averaged silently).
/// </summary>
public sealed record GeneralizedFourStrokeConfiguration(
    GeneralizedArchitecture Architecture,
    IReadOnlyList<FourStrokeConfiguration> Cylinders,
    IReadOnlyList<GasManifoldGroup> IntakeGroups,
    IReadOnlyList<GasManifoldGroup> ExhaustGroups,
    IReadOnlyList<CylinderGasAssignment> Assignments)
{
    public const string ModelId = "four-stroke-generalized-network-v1";
    /// <summary>Optional stable-ID connection graph; when present it must resolve exactly to the executable groups below.</summary>
    public GeneralizedGasNetwork? GasNetwork { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PhysicalGasNetwork? PhysicalNetwork { get; init; }
    /// <summary>Prescribed intake boundary (reference mode, §5): imposes intake pressure/temperature; books no compressor work.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PrescribedBoost? PrescribedBoost { get; init; }
    public IReadOnlyList<TurboShaftConfiguration> TurboShafts { get; init; } = [];
    public bool HasSupercharging => PrescribedBoost is not null ||
        (PhysicalNetwork?.Links.Any(l => l.Component is not null) ?? false);
    public int Count => Architecture.Count;
    public double DisplacementM3 => Cylinders.Sum(c => c.Geometry.DisplacementM3);
    public FourStrokeConfiguration TemplateCylinder => Cylinders[0];

    /// <summary>Template from one cylinder configuration replicated, with grouping applied.</summary>
    public static GeneralizedFourStrokeConfiguration Template(GeneralizedArchitecture architecture,
        FourStrokeConfiguration templateCylinder, GasGrouping intakeGrouping = GasGrouping.ByBank,
        GasGrouping exhaustGrouping = GasGrouping.ByBank, ManifoldSide? intakeSide = null,
        ManifoldSide? exhaustSide = null)
    {
        ArgumentNullException.ThrowIfNull(architecture);
        ArgumentNullException.ThrowIfNull(templateCylinder);
        intakeSide ??= new(new(.38, .066, .070, 8), .0024);
        exhaustSide ??= new(new(.7, .060, .068, 8), .0014);
        var (intakeGroups, intakeIds) = BuildGroups(architecture, intakeGrouping, intakeSide, "intake");
        var (exhaustGroups, exhaustIds) = BuildGroups(architecture, exhaustGrouping, exhaustSide, "exhaust");
        var assignments = architecture.Cylinders.Select((c, i) => new CylinderGasAssignment(
            intakeIds is null ? null : intakeIds(i, c), exhaustIds is null ? null : exhaustIds(i, c))).ToArray();
        return new(architecture, architecture.Cylinders.Select(_ => templateCylinder).ToArray(),
            intakeGroups, exhaustGroups, assignments);
    }

    private static (IReadOnlyList<GasManifoldGroup> Groups, Func<int, GeneralizedCylinder, string>? IdFor)
        BuildGroups(GeneralizedArchitecture architecture, GasGrouping grouping, ManifoldSide side, string prefix)
    {
        switch (grouping)
        {
            case GasGrouping.Individual:
                return ([], null);
            case GasGrouping.Common:
                return ([new($"{prefix}-all", side)], (_, _) => $"{prefix}-all");
            case GasGrouping.ByBank:
            {
                var banks = architecture.Cylinders.Select(c => c.BankId).Distinct().ToArray();
                return (banks.Select(b => new GasManifoldGroup($"{prefix}-{b}", side)).ToArray(),
                    (_, c) => $"{prefix}-{c.BankId}");
            }
            case GasGrouping.ByRow:
            {
                var rows = architecture.Cylinders.Select(c => c.RowId).Distinct().ToArray();
                return (rows.Select(r => new GasManifoldGroup($"{prefix}-{r}", side)).ToArray(),
                    (_, c) => $"{prefix}-{c.RowId}");
            }
            default: throw new ArgumentOutOfRangeException(nameof(grouping));
        }
    }

    public GeneralizedFourStrokeConfiguration WithCylinderConfig(int index, FourStrokeConfiguration config) =>
        this with { Cylinders = Cylinders.Select((c, i) => i == index ? config : c).ToArray() };

    public GeneralizedFourStrokeConfiguration WithAssignment(int index, CylinderGasAssignment assignment) =>
        this with { Assignments = Assignments.Select((a, i) => i == index ? assignment : a).ToArray() };

    public GeneralizedFourStrokeConfiguration WithIntakeGroup(string id, ManifoldSide side) =>
        this with { IntakeGroups = IntakeGroups.Select(g => g.Id == id ? g with { Side = side } : g).ToArray() };

    public GeneralizedFourStrokeConfiguration WithExhaustGroup(string id, ManifoldSide side) =>
        this with { ExhaustGroups = ExhaustGroups.Select(g => g.Id == id ? g with { Side = side } : g).ToArray() };

    public void Validate()
    {
        if (Architecture is null) throw new ArgumentException("Falta la arquitectura generalizada.");
        Architecture.Validate();
        if (Architecture.CyclePeriodDeg != 720)
            throw new ArgumentException("La red gaseosa 4T generalizada requiere una arquitectura de ciclo 720°.");
        if (Cylinders is null || Cylinders.Count == 0 || Assignments is null || IntakeGroups is null || ExhaustGroups is null ||
            Cylinders.Count != Count || Assignments.Count != Count)
            throw new ArgumentException("Se requieren una configuración 4T y una asignación gaseosa por cilindro físico.");
        var template = Cylinders[0];
        foreach (var c in Cylinders)
        {
            if (c is null) throw new ArgumentException("Falta la configuración de un cilindro.");
            c.Validate(false);
            if (c.Ducts is null)
                throw new ArgumentException("La red multicilíndrica requiere ramales 1D por cilindro.");
            if (c.Thermochemistry?.PartialOxidation is not null)
                throw new ArgumentException("La oxidación UV parcial se admite actualmente en el monocilíndrico.");
            if (!c.Speeds.Values().SequenceEqual(template.Speeds.Values()) || c.Solver != template.Solver)
                throw new ArgumentException("Todos los cilindros comparten barrido de RPM y solver en una simulación conjunta.");
        }
        foreach (var (groups, label) in new[] { (IntakeGroups, "admisión"), (ExhaustGroups, "escape") })
        {
            if (groups.Select(g => g.Id).Distinct(StringComparer.Ordinal).Count() != groups.Count ||
                groups.Any(g => string.IsNullOrWhiteSpace(g.Id) || g.Side is null))
                throw new ArgumentException($"Grupos de {label}: identificadores únicos y lados completos requeridos.");
            foreach (var g in groups) g.Side.Validate();
        }
        var intakeIds = IntakeGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        var exhaustIds = ExhaustGroups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        var architectureIds = Architecture.Cylinders.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (architectureIds.Count != Count || Cylinders.Zip(Architecture.Cylinders).Any(p =>
                Math.Abs(p.First.Geometry.BoreM - p.Second.BoreM) > 0 ||
                Math.Abs(p.First.Geometry.StrokeM - p.Second.StrokeM) > 0 ||
                Math.Abs(p.First.Geometry.RodLengthM - p.Second.RodLengthM) > 0))
            throw new ArgumentException("La geometría gaseosa de cada cilindro debe coincidir con la mecánica declarada (diámetro, carrera, biela).");
        foreach (var assignment in Assignments)
        {
            if (assignment.IntakeGroupId is { } intake && !intakeIds.Contains(intake))
                throw new ArgumentException($"Grupo de admisión inexistente: {intake}.");
            if (assignment.ExhaustGroupId is { } exhaust && !exhaustIds.Contains(exhaust))
                throw new ArgumentException($"Grupo de escape inexistente: {exhaust}.");
        }
        PrescribedBoost?.Validate();
        if (TurboShafts is null || TurboShafts.Any(s => s is null) ||
            TurboShafts.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != TurboShafts.Count)
            throw new ArgumentException("Los ejes turbo requieren identificadores únicos y una lista válida.");
        foreach (var shaft in TurboShafts) shaft.Validate();
        if (PhysicalNetwork is null && TurboShafts.Count > 0)
            throw new ArgumentException("Los ejes turbo requieren una red gaseosa física explícita.");
        if (PrescribedBoost is not null && PhysicalNetwork?.Links.Any(l => l.Component is not null) == true)
            throw new ArgumentException("La admisión prescrita y los componentes físicos de sobrealimentación son modos excluyentes.");
        if (PhysicalNetwork is not null)
        {
            if (GasNetwork is not null || IntakeGroups.Count != 0 || ExhaustGroups.Count != 0)
                throw new ArgumentException("La red física y los grupos históricos son configuraciones excluyentes.");
            PhysicalNetwork.Validate(this);
            var shaftById = TurboShafts.ToDictionary(s => s.Id, StringComparer.Ordinal);
            foreach (var component in PhysicalNetwork.Links.Select(l => l.Component).Where(c => c is not null).Cast<GasLinkComponent>())
            {
                bool requiresTurboShaft = component.Kind == GasLinkComponentKind.Turbine ||
                    (component.Kind is GasLinkComponentKind.CompressorRoots or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal) &&
                    component.DriveSource == CompressorDriveSource.TurboShaft;
                if (requiresTurboShaft)
                    if (component.TurboShaftId is null || !shaftById.ContainsKey(component.TurboShaftId))
                        throw new ArgumentException($"El componente requiere un eje turbo declarado: {component.TurboShaftId ?? "(sin ID)"}.");
            }
            foreach (var shaft in TurboShafts)
            {
                int turbines = PhysicalNetwork.Links.Count(l => l.Component is { Kind: GasLinkComponentKind.Turbine, TurboShaftId: var id } && id == shaft.Id);
                int compressors = PhysicalNetwork.Links.Count(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft, TurboShaftId: var id } && id == shaft.Id);
                if (turbines != 1 || compressors != 1)
                    throw new ArgumentException($"El eje {shaft.Id} requiere exactamente una turbina y un compresor accionado por ese eje.");
            }
        }
        if (GasNetwork is not null)
        {
            var resolved = GasNetwork.Resolve(Architecture);
            if (!IntakeGroups.SequenceEqual(resolved.Intake) || !ExhaustGroups.SequenceEqual(resolved.Exhaust) ||
                !Assignments.SequenceEqual(resolved.Assignments))
                throw new ArgumentException("La topología ejecutable no coincide con los componentes y conexiones persistidos en GasNetwork.");
        }
    }
}

/// <summary>Junction/trunk pressures of one manifold group at a sample angle.</summary>
public sealed record ManifoldPressures(double JunctionPa, double TrunkPa);

/// <summary>Generalized cycle sample: total indicated torque plus per-group manifold pressures.</summary>
public sealed record GeneralizedManifoldSample(double CrankAngleDeg, double IndicatedTorqueNm,
    IReadOnlyDictionary<string, ManifoldPressures> IntakeByGroup,
    IReadOnlyDictionary<string, ManifoldPressures> ExhaustByGroup)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, GasNodeSample>? NetworkNodes { get; init; }
}

/// <summary>One operating point of the generalized 4T network (metrics/balances as in the legacy multi model).</summary>
public sealed record GeneralizedMultiPoint(int Rpm, MultiStatus Status, string? Detail, double PeriodicError,
    int Cycles, double ElapsedMilliseconds, MultiMetrics? Metrics, IReadOnlyList<CylinderContribution> Cylinders,
    IReadOnlyList<GeneralizedManifoldSample> Cycle, MultiBalance? Balance, long AcceptedSteps = 0,
    long RejectedSteps = 0, long CellEvaluations = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SuperchargingPointSummary? Supercharging { get; init; }
}

/// <summary>Result of a generalized 4T multicylinder sweep.</summary>
public sealed record GeneralizedMultiResult(GeneralizedFourStrokeConfiguration Configuration,
    IReadOnlyList<GeneralizedMultiPoint> Points, double ElapsedMilliseconds)
{
    public ResultProvenance? Provenance { get; init; }
}
