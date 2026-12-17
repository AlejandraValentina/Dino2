using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Dino2.Core.TwoStroke;

public sealed record TwoStrokeSharedExhaust(DuctGeometry Primary, double JunctionVolumeM3)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RadiationCoefficients? Radiation { get; init; }
}

public sealed record MultiTwoStrokeConfiguration(TwoStrokeConfiguration Cylinder, FiringPhases Phases,
    ManifoldSide? SharedIntake = null, TwoStrokeSharedExhaust? SharedExhaust = null)
{
    /// <summary>Optional per-cylinder Blair routes, indexed in firing-phase order.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TwoStrokeBlairProfile>? BlairProfilesByCylinder { get; init; }
    public static string RestartFingerprint(MultiTwoStrokeConfiguration configuration)
    {
        var normalized = configuration with
        {
            Cylinder = configuration.Cylinder with
            {
                Numerics = configuration.Cylinder.Numerics with { MaximumCycles = 2000, MaximumStepAttempts = 0 }
            },
            AcceleratePeriodicity = false,
            PeriodicVerificationCycles = 2
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        { Configuration = normalized, normalized.Revision, StateLayoutVersion = 2 })));
    }

    public const string ModelId = "two-stroke-inline-reed-expansion-isooctane-v1";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AcceleratePeriodicity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int PeriodicVerificationCycles { get; init; }
    internal int RequiredVerificationCycles => PeriodicVerificationCycles != 0 ? PeriodicVerificationCycles :
        AcceleratePeriodicity ? 5 : 2;
    public double DisplacementM3 => Cylinder.Geometry.DisplacementM3 * Phases.Count;
    [JsonIgnore]
    public string Revision => Cylinder.Revision + "-network-recovery-v1" +
        (Cylinder.Reed.DynamicLeaf is null ? "" : "-reed-member-work-v1") +
        (SharedIntake?.Trunk.Wall?.ThermalCapacity is not null || SharedExhaust?.Primary.Wall?.ThermalCapacity is not null
            ? "-shared-cell-wall-v1" : "");

    public static MultiTwoStrokeConfiguration Example(int cylinders = 2, ExteriorBoundary exterior = ExteriorBoundary.HistoricalRiemann)
    {
        var c = TwoStrokeConfiguration.Example;
        return new(c with
        {
            Expansion = c.Expansion with
            {
                InletDiameterM = .057, BellyDiameterM = .105, StingerDiameterM = .035
            },
            Speeds = new(4000, 5000, 1000),
            Numerics = c.Numerics with { PeriodicTolerance = .0002, Exterior = exterior }
        }, FiringPhases.Even(cylinders, 360),
            new(new(.26, .058, .058, 8), .0012),
            new(new(.24, .036, .035, 12), .00055));
    }

    public void Validate()
    {
        if (Cylinder is null || Phases is null) throw new ArgumentException("Falta la configuración 2T o sus fases.");
        Cylinder.Validate();
        if (Cylinder.Turbocharging is not null)
            throw new ArgumentException("El turbo medio 2T requiere el anfitrión monocilíndrico.");
        if (BlairProfilesByCylinder is { } profiles)
        {
            if (!Cylinder.UsesBlairScavenging || profiles.Count != Phases.Count)
                throw new ArgumentException("Se requiere un perfil Blair por cilindro y el barrido debe estar habilitado.");
            foreach (var profile in profiles)
            {
                profile.Validate();
                TwoStrokeConfiguration.ValidateScavengingOperatingProfile(profile);
            }
        }
        if (Cylinder.Numerics.IntakeRadialMouth is not null || Cylinder.Numerics.ExhaustRadialMouth is not null)
            throw new ArgumentException("El exterior radial se admite actualmente en el simulador monocilíndrico.");
        if (Cylinder.Combustion.PartialOxidation is not null)
            throw new ArgumentException("La oxidación UV parcial se admite actualmente en el simulador monocilíndrico.");
        if (Cylinder.Numerics.Integrator != TwoStrokeIntegrator.Heun)
            throw new ArgumentException("La red 2T usa el integrador conjunto Heun.");
        if (Cylinder.AdvancedExhaust is not null && SharedExhaust is not null)
            throw new ArgumentException("El escape avanzado (auxiliares+colector propio) requiere escapes individuales por cilindro, sin escape común compartido (admitido desde 1.4).");
        if (PeriodicVerificationCycles != 0 &&
            (PeriodicVerificationCycles < 2 || PeriodicVerificationCycles > Cylinder.Numerics.MaximumCycles))
            throw new ArgumentException("La verificación periódica requiere entre dos ciclos y el presupuesto total.");
        Phases.Validate(360);
        if (SharedExhaust is not null && Cylinder.Expansion.Restriction is not null)
            throw new ArgumentException("La restricción localizada requiere el escape individual de cada cilindro.");
        SharedIntake?.Validate();
        if (SharedExhaust is { } e)
        {
            if (e.Primary is null || !double.IsFinite(e.JunctionVolumeM3) || e.JunctionVolumeM3 is < .0001 or > .03)
                throw new ArgumentException("Escape compartido: primario y volumen de unión de 0,1–30 L.");
            e.Primary.Validate();
            if (e.Radiation is { } radiation)
            {
                if (!Cylinder.Numerics.RadiatingExhaust) throw new ArgumentException("Custom mouth radiation requires the active radiation boundary.");
                radiation.Validate();
            }
        }
    }
}

public readonly record struct MultiTwoStrokeSample(double AngleDeg, double? IntakeJunctionPa, double? ExhaustJunctionPa,
    double? IntakeTrunkPa, double? ExhaustTrunkPa, double GasTorqueNm)
{
    public double RadiatedAcousticPowerW { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? IncidentAcousticPressurePa { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMouthPressurePa { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExhaustMouthOutwardVelocityMps { get; init; }
}

public sealed record MultiTwoStrokeCylinder(int Number, double PhaseDeg, TwoStrokePoint Point);

public sealed record MultiTwoStrokePoint(int Rpm, double IndicatedPowerW, double ShaftPowerW, double IndicatedTorqueNm,
    double ShaftTorqueNm, double ImepPa, double BmepPa, double? BsfcGPerKwh,
    IReadOnlyList<MultiTwoStrokeCylinder> Cylinders, IReadOnlyList<MultiTwoStrokeSample> Cycle,
    TwoStrokeBalance Balance, double MaximumInterfaceSpeciesKg, double MaximumInterfaceEnergyJ, long CellEvaluations)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dino2.Core.Supercharging.EngineSuperchargingSummary? Supercharging { get; init; }
}

public sealed record MultiTwoStrokeRun(int Rpm, TwoStrokeRunStatus Status, MultiTwoStrokePoint? Point, string? Failure,
    TwoStrokeConvergence? Convergence, double Milliseconds)
{
    public MultiTwoStrokeRestartState? RestartState { get; init; }
}

public sealed record MultiTwoStrokeSweep(MultiTwoStrokeConfiguration Configuration, IReadOnlyList<MultiTwoStrokeRun> Runs)
{
    public ResultProvenance? Provenance { get; init; }
    public bool Complete => Runs.Count == Configuration.Cylinder.SpeedValues().Count() &&
        Runs.All(r => r.Status == TwoStrokeRunStatus.Periodic);
}
