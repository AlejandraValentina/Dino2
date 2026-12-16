using System.Text.Json.Serialization;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;

namespace Dino2.Core.Multicylinder;

// Offsets of firing TDC from cylinder 1, in physical cylinder numbering.
// Dino2 1.4: <see cref="AllPhases"/> carries the general N-cylinder list
// (2–32 structurally; templates verify up to 16). Duplicate offsets are
// admitted: simultaneous firing (e.g. a shared-pin V4 2T pair) is a physical
// configuration the coupled integrator resolves as one event group, with no
// artificial angular offset. Legacy 2–4 cylinder payloads keep working.
public sealed record FiringPhases(double Cylinder2Deg, double? Cylinder3Deg = null, double? Cylinder4Deg = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<double>? AllPhases { get; init; }

    public int Count => AllPhases?.Count ?? (Cylinder4Deg.HasValue ? 4 : Cylinder3Deg.HasValue ? 3 : 2);
    public double[] Values() => AllPhases is not null ? AllPhases.ToArray() : Count switch
    {
        2 => [0, Cylinder2Deg],
        3 => [0, Cylinder2Deg, Cylinder3Deg!.Value],
        _ => [0, Cylinder2Deg, Cylinder3Deg ?? double.NaN, Cylinder4Deg!.Value]
    };

    /// <summary>General N-cylinder phase list (index 0 is cylinder 1, normally 0°).</summary>
    public static FiringPhases FromList(IReadOnlyList<double> phases)
    {
        ArgumentNullException.ThrowIfNull(phases);
        if (phases.Count is < 2 or > 32)
            throw new ArgumentOutOfRangeException(nameof(phases), "Se requieren 2–32 fases (alcance verificado: hasta 16 cilindros).");
        return new(phases[1]) { AllPhases = phases.ToArray() };
    }

    /// <summary>Even firing for any count: cylinder i+1 fires at i·period/n (physical numbering).</summary>
    public static FiringPhases EvenGeneral(int cylinders, int period)
    {
        if (cylinders is < 2 or > 32) throw new ArgumentOutOfRangeException(nameof(cylinders));
        return FromList(Enumerable.Range(0, cylinders).Select(i => i * (double)period / cylinders).ToArray());
    }

    public bool Equals(FiringPhases? other) =>
        other is not null && Values().SequenceEqual(other.Values());

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (double phase in Values()) hash.Add(phase);
        return hash.ToHashCode();
    }

    public static FiringPhases Inline(int cylinders) => cylinders switch
    {
        2 => new(360),
        3 => new(240, 480),
        4 => new(540, 180, 360),
        _ => throw new ArgumentOutOfRangeException(nameof(cylinders))
    };

    public int[] FiringOrder() => Values().Select((phase, i) => (phase, i))
        .OrderBy(cylinder => cylinder.phase).Select(cylinder => cylinder.i + 1).ToArray();

    internal void Validate(double period = 720)
    {
        var phases = Values();
        // Duplicates are admitted since 1.4: simultaneous firing is resolved
        // as a single event group by the coupled integrator (no angular nudging).
        if (phases.Length is < 2 or > 32 ||
            phases.Any(p => !double.IsFinite(p) || p < 0 || p >= period))
            throw new ArgumentException($"Los desfases de combustión deben estar en [0, {period}) grados (duplicados admitidos: encendido simultáneo).");
    }

    /// <summary>True when at least two cylinders share a firing offset (simultaneous firing).</summary>
    public bool HasSimultaneousFiring => Values().GroupBy(p => Math.Round(p, 9)).Any(g => g.Count() > 1);

    public static FiringPhases Even(int cylinders, int period) => (cylinders, period) switch
    {
        (_, 720) => Inline(cylinders),
        (2, 360) => new(180),
        (3, 360) => new(120, 240),
        (4, 360) => new(270, 90, 180),
        _ => throw new ArgumentOutOfRangeException(nameof(cylinders))
    };

    internal static double Wrap(double angle, double period)
    {
        angle = (angle % period + period) % period;
        return angle < 1e-9 || period - angle < 1e-9 ? 0 : angle;
    }
}

public sealed record ManifoldSide(DuctGeometry Trunk, double VolumeM3)
{
    internal void Validate()
    {
        if (Trunk is null || !double.IsFinite(VolumeM3) || VolumeM3 is < .0001 or > .03)
            throw new ArgumentException("Se requiere un conducto común y un volumen de unión de 0,1–30 L.");
        Trunk.Validate();
    }
}

public sealed record SharedManifolds(ManifoldSide Intake, ManifoldSide Exhaust);

public sealed record MultiConfiguration(FourStrokeConfiguration Cylinder, FiringPhases Phases, SharedManifolds? Manifolds)
{
    public const string ModelId = "four-stroke-inline-isooctane-manifolds-v1";
    public double DisplacementM3 => Phases.Count * Cylinder.Geometry.DisplacementM3;

    public static MultiConfiguration Example(int count = 2, ExteriorBoundary exterior = ExteriorBoundary.HistoricalRiemann) => new(
        Thermochemistry.ThermochemicalOptions.EquilibriumExample with
        {
            Thermochemistry = Thermochemistry.ThermochemicalOptions.EquilibriumExample.Thermochemistry!
                with { BurnLaw = Thermochemistry.BurnLaw.PrescribedWiebe },
            Ducts = new(new(.38, .040, .036, 8), new(.52, .038, .034, 8), .45, DuctScheme.Muscl) { Exterior = exterior },
            Speeds = new(3000, 5000, 1000),
            Solver = new(.5, 2e-7, .0004, 40)
        }, FiringPhases.Inline(count),
        new(new(new(.38, .066, .070, 8), .0024), new(new(.7, .060, .068, 8), .0014)));

    public void Validate()
    {
        if (Cylinder is null || Phases is null || Cylinder.Ducts is null)
            throw new ArgumentException("Se requieren fases y un modelo 4T termoquímico con ramales 1D.");
        Phases.Validate();
        Cylinder.Validate(false);
        if (Cylinder.Thermochemistry?.PartialOxidation is not null)
            throw new ArgumentException("La oxidación UV parcial se admite actualmente en el simulador monocilíndrico.");
        if (Manifolds is { } network)
        {
            if (network.Intake is null || network.Exhaust is null)
                throw new ArgumentException("La red necesita colectores de admisión y escape.");
            network.Intake.Validate();
            network.Exhaust.Validate();
        }
    }
}
