using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>
/// Ramas 1D independientes de escape entre el cilindro y el colector común
/// (1.3), análogas a los transfers independientes: cada rama tiene su malla
/// Euler distribuida, su lumbrera de cilindro con Cd/mapa propio y descarga en
/// el colector bien mezclado. Los flujos de la cara de cilindro salen con la
/// composición del donante del cilindro; los de la cara de colector, con la del
/// colector. La masa abandona el cilindro por la cara izquierda y entra al
/// colector por la derecha: la diferencia queda en el inventario de la rama.
/// </summary>
internal sealed class ExhaustBranchMeshSet
{
    private sealed record Branch(string Id, PistonPort Port, DuctMesh Mesh, int Offset,
        double[] LeftFlux, double[] RightFlux)
    {
        public double LeftMassKgPerS { get; set; }
        public double? LeftEffectiveAreaM2 { get; set; }
    }

    private readonly GasEquation gas;
    private readonly Branch[] branches;
    private readonly bool requireMapCertificate;
    internal int Size { get; }
    internal int Count => branches.Length;
    internal IReadOnlyList<string> Ids => branches.Select(b => b.Id).ToArray();

    internal ExhaustBranchMeshSet(IReadOnlyList<(string Id, PistonPort Port, DuctGeometry Geometry)> definitions,
        GasEquation gas, DuctScheme scheme, bool requireMapCertificate = false)
    {
        this.gas = gas;
        this.requireMapCertificate = requireMapCertificate;
        branches = new Branch[definitions.Count];
        int offset = 0;
        for (int i = 0; i < definitions.Count; i++)
        {
            var mesh = new DuctMesh(definitions[i].Geometry, gas, scheme, boundedPassiveTag: true, dynamicWall: true);
            branches[i] = new(definitions[i].Id, definitions[i].Port, mesh, offset, new double[gas.Size], new double[gas.Size]);
            offset += mesh.Size;
        }
        Size = offset;
    }

    internal void Initialize(Span<double> state, ReadOnlySpan<double> fractions, double pressurePa, double temperatureK)
    {
        Span<double> q = stackalloc double[gas.Size];
        gas.Encode(q, fractions, pressurePa, temperatureK, 0, 0);
        foreach (var branch in branches)
        {
            var tube = state.Slice(branch.Offset, branch.Mesh.Size);
            for (int cell = 0; cell < branch.Mesh.Cells; cell++)
                q.CopyTo(tube.Slice(cell * gas.Size, gas.Size));
            branch.Mesh.InitializeWall(tube);
        }
    }

    /// <summary>
    /// Flujos por rama. `junctionInflow` acumula los flujos que entran al colector
    /// (especies, energía y trazador); `leftMassKgPerS` devuelve el flujo másico
    /// que abandona el cilindro en cada rama (positivo fuera del cilindro).
    /// </summary>
    internal double Rates(ReadOnlySpan<double> state, Span<double> rates, double pistonTravelM,
        ReadOnlySpan<double> cylinderFractions, GasState cylinder,
        ReadOnlySpan<double> junctionFractions, GasState junction,
        Span<double> junctionInflow, Span<double> cylinderOutflow, double[] leftMassKgPerS, out double wallHeat)
    {
        junctionInflow.Clear();
        cylinderOutflow.Clear();
        wallHeat = 0;
        double stableTime = double.PositiveInfinity;
        Span<double> leftEdge = stackalloc double[gas.Size];
        Span<double> rightEdge = stackalloc double[gas.Size];
        for (int i = 0; i < branches.Length; i++)
        {
            var branch = branches[i];
            var tube = state.Slice(branch.Offset, branch.Mesh.Size);
            var rate = rates.Slice(branch.Offset, branch.Mesh.Size);
            branch.Mesh.Prepare(tube);
            var leftPipe = branch.Mesh.BoundaryState(tube, false, leftEdge);
            var rightPipe = branch.Mesh.BoundaryState(tube, true, rightEdge);
            double geometric = branch.Port.GeometricArea(pistonTravelM);
            if (branch.Port.PortsV4DischargeMap is not null || branch.Port.PortsV4ReverseDischargeMap is not null)
            {
                double referenceArea = Math.Max(1e-16, geometric);
                PortBoundary.MappedFluxAtLeft(gas, branch.Mesh.ReservoirArea,
                    Math.Min(branch.Mesh.ReservoirArea, geometric), referenceArea,
                    branch.Port.OpeningFraction(pistonTravelM), "port_open_area", "ports-v4-equivalent-capacity-v1",
                    branch.Port.PortsV4DischargeMap, branch.Port.PortsV4ReverseDischargeMap, true,
                    cylinderFractions, cylinder, leftEdge, leftPipe, branch.LeftFlux, out var trace, requireMapCertificate);
                branch.LeftEffectiveAreaM2 = geometric == 0 ? 0 : trace?.MapEffectiveAreaM2;
            }
            else
            {
                double openArea = Math.Min(branch.Mesh.ReservoirArea,
                    branch.Port.Area(pistonTravelM, cylinder.Pressure, leftPipe.Pressure, cylinder.Pressure >= leftPipe.Pressure));
                branch.LeftEffectiveAreaM2 = openArea;
                PortBoundary.FluxAtLeft(gas, branch.Mesh.ReservoirArea, openArea, cylinderFractions, cylinder,
                    leftEdge, leftPipe, branch.LeftFlux, out _);
            }
            PortBoundary.Flux(gas, branch.Mesh.ValveArea, branch.Mesh.ValveArea, junctionFractions, junction,
                rightEdge, rightPipe, branch.RightFlux, out _);
            stableTime = Math.Min(stableTime,
                branch.Mesh.Rates(tube, rate, branch.LeftFlux, branch.RightFlux, out _, out double branchWallHeat));
            wallHeat += branchWallHeat;
            double mass = 0;
            for (int k = 0; k < gas.SpeciesCount; k++) mass += branch.LeftFlux[k];
            branch.LeftMassKgPerS = mass;
            leftMassKgPerS[i] = mass;
            for (int k = 0; k < gas.Size; k++)
            {
                junctionInflow[k] += branch.RightFlux[k];
                cylinderOutflow[k] += branch.LeftFlux[k];
            }
        }
        return stableTime;
    }

    internal ExhaustBranchSample[] Observe() =>
        branches.Select(b => new ExhaustBranchSample(b.Id, b.LeftMassKgPerS, b.LeftEffectiveAreaM2)).ToArray();

    internal int CopyCourantNumbers(ReadOnlySpan<double> state, double dt,
        Span<(string Duct, double Advective, double Acoustic)> destination)
    {
        for (int i = 0; i < branches.Length; i++)
        {
            var values = branches[i].Mesh.CourantNumbers(state.Slice(branches[i].Offset, branches[i].Mesh.GasSize), dt);
            destination[i] = ($"escape-rama:{branches[i].Id}", values.Advective, values.Acoustic);
        }
        return branches.Length;
    }

    internal bool IsWallState(int localIndex)
    {
        foreach (var branch in branches)
        {
            int local = localIndex - branch.Offset;
            if (local >= 0 && local < branch.Mesh.Size) return local >= branch.Mesh.GasSize;
        }
        return false;
    }

    internal int GasField(int localIndex)
    {
        foreach (var branch in branches)
        {
            int local = localIndex - branch.Offset;
            if (local >= 0 && local < branch.Mesh.GasSize) return local % gas.Size;
        }
        throw new ArgumentOutOfRangeException(nameof(localIndex));
    }

    internal void Validate(ReadOnlySpan<double> state)
    {
        foreach (var branch in branches)
        {
            var tube = state.Slice(branch.Offset, branch.Mesh.Size);
            for (int i = 0; i < branch.Mesh.GasSize; i += gas.Size) gas.ValidateMixture(tube.Slice(i, gas.Size));
            branch.Mesh.ValidateWall(tube);
        }
    }

    internal void AddInventory(ReadOnlySpan<double> state, Span<double> species, ref double energy, ref double fresh)
    {
        foreach (var branch in branches)
        {
            var tube = state.Slice(branch.Offset, branch.Mesh.Size);
            for (int cell = 0; cell < branch.Mesh.Cells; cell++)
            {
                var q = tube.Slice(cell * gas.Size, gas.Size);
                double volume = branch.Mesh.Volume(cell);
                for (int i = 0; i < gas.SpeciesCount; i++) species[i] += q[i] * volume;
                energy += q[gas.Energy] * volume;
                fresh += q[gas.Tag] * volume;
            }
            energy += branch.Mesh.StoredWallEnergy(tube);
        }
    }
}
