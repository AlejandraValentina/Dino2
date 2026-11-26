using Dino2.Core.GasDynamics;
using Dino2.Core.FourStroke;

namespace Dino2.Core.TwoStroke;

/// <summary>Independent parallel transfer runners, each with a distributed Euler state and two moving ports.</summary>
internal sealed class TransferDuctMeshSet
{
    private sealed record Path(TransferDuctPath Definition, DuctMesh Mesh, int Offset,
        double[] LeftFlux, double[] RightFlux);
    private readonly GasEquation gas;
    private readonly Path[] paths;
    private readonly CylinderGeometry engineGeometry;
    private readonly PistonPort legacyWindow;
    internal int Size { get; }
    internal int Cells => paths.Sum(p => p.Mesh.Cells);
    internal double CellVolume(int index)
    {
        foreach (var path in paths)
        {
            if (index < path.Mesh.Cells) return path.Mesh.Volume(index);
            index -= path.Mesh.Cells;
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal TransferDuctMeshSet(TransferDuctSet definition, GasEquation gas, DuctScheme scheme, int offset,
        CylinderGeometry cylinder, PistonPort legacyWindow)
    {
        this.gas = gas;
        engineGeometry = cylinder;
        this.legacyWindow = legacyWindow;
        paths = new Path[definition.Paths.Count];
        int at = offset;
        for (int i = 0; i < paths.Length; i++)
        {
            var spec = definition.Paths[i];
            var mesh = new DuctMesh(spec.Geometry, gas, scheme, boundedPassiveTag: true);
            paths[i] = new(spec, mesh, at, new double[gas.Size], new double[gas.Size]);
            at += mesh.Size;
        }
        Size = at - offset;
    }

    internal void Initialize(Span<double> state, ReadOnlySpan<double> fractions, double pressurePa, double temperatureK)
    {
        Span<double> q = stackalloc double[gas.Size];
        gas.Encode(q, fractions, pressurePa, temperatureK, 0, 1);
        foreach (var path in paths)
        for (int cell = 0; cell < path.Mesh.Cells; cell++)
            q.CopyTo(state.Slice(path.Offset - paths[0].Offset + cell * gas.Size, gas.Size));
    }

    /// <summary>Flux sources are positive into their 0D volumes; both interfaces use the ports-v4 closure.</summary>
    internal double Rates(ReadOnlySpan<double> state, Span<double> rates, double angleDeg,
        ReadOnlySpan<double> caseDonor, GasState crankcase, ReadOnlySpan<double> cylinderDonor,
        GasState cylinder, Span<double> caseSource, Span<double> cylinderSource) =>
        Rates(state, rates, angleDeg, caseDonor, crankcase, cylinderDonor, cylinder,
            caseSource, cylinderSource, out _);

    internal double Rates(ReadOnlySpan<double> state, Span<double> rates, double angleDeg,
        ReadOnlySpan<double> caseDonor, GasState crankcase, ReadOnlySpan<double> cylinderDonor,
        GasState cylinder, Span<double> caseSource, Span<double> cylinderSource, out double wallHeat)
    {
        caseSource.Clear();
        cylinderSource.Clear();
        wallHeat = 0;
        double stableTime = double.PositiveInfinity;
        Span<double> leftEdge = stackalloc double[gas.Size];
        Span<double> rightEdge = stackalloc double[gas.Size];
        foreach (var path in paths)
        {
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            var rate = rates.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            path.Mesh.Prepare(tube);
            var leftPipe = path.Mesh.BoundaryState(tube, false, leftEdge);
            var rightPipe = path.Mesh.BoundaryState(tube, true, rightEdge);
            double leftTravel = TwoStrokeGeometry.Travel(engineGeometry, angleDeg + path.Definition.CrankcasePhaseDeg);
            double rightTravel = TwoStrokeGeometry.Travel(engineGeometry, angleDeg + path.Definition.CylinderPhaseDeg);
            var leftFace = path.Definition.CrankcaseFace;
            var rightFace = path.Definition.CylinderFace;
            double leftGeometric = (leftFace?.GeometricArea(leftTravel) ?? legacyWindow.GeometricArea(leftTravel)) * path.Definition.AreaFraction;
            double rightGeometric = (rightFace?.GeometricArea(rightTravel) ?? legacyWindow.GeometricArea(rightTravel)) * path.Definition.AreaFraction;
            double leftOpen = Math.Min(path.Mesh.ReservoirArea, leftGeometric * (leftFace?.PortsV4DischargeMap is null &&
                leftFace?.PortsV4ReverseDischargeMap is null ? leftFace?.Cd ?? legacyWindow.Cd : 1));
            double rightOpen = Math.Min(path.Mesh.ValveArea, rightGeometric * (rightFace?.PortsV4DischargeMap is null &&
                rightFace?.PortsV4ReverseDischargeMap is null ? rightFace?.Cd ?? legacyWindow.Cd : 1));
            if (leftFace?.PortsV4DischargeMap is not null || leftFace?.PortsV4ReverseDischargeMap is not null)
            {
                double referenceArea = Math.Max(1e-16, leftGeometric);
                PortBoundary.MappedFlux(gas, path.Mesh.ReservoirArea, Math.Min(path.Mesh.ReservoirArea, leftGeometric),
                    referenceArea, leftFace!.OpeningFraction(leftTravel), "port_open_area", "ports-v4-equivalent-capacity-v1",
                    leftFace.PortsV4DischargeMap, leftFace.PortsV4ReverseDischargeMap, true,
                    caseDonor, crankcase, leftEdge, leftPipe, path.LeftFlux, out _);
            }
            else PortBoundary.FluxAtLeft(gas, path.Mesh.ReservoirArea, leftOpen, caseDonor, crankcase,
                leftEdge, leftPipe, path.LeftFlux, out _);
            if (rightFace?.PortsV4DischargeMap is not null || rightFace?.PortsV4ReverseDischargeMap is not null)
            {
                double referenceArea = Math.Max(1e-16, rightGeometric);
                PortBoundary.MappedFlux(gas, path.Mesh.ValveArea, Math.Min(path.Mesh.ValveArea, rightGeometric),
                    referenceArea, rightFace!.OpeningFraction(rightTravel), "port_open_area", "ports-v4-equivalent-capacity-v1",
                    rightFace.PortsV4DischargeMap, rightFace.PortsV4ReverseDischargeMap, false,
                    cylinderDonor, cylinder, rightEdge, rightPipe, path.RightFlux, out _);
            }
            else PortBoundary.Flux(gas, path.Mesh.ValveArea, rightOpen, cylinderDonor, cylinder,
                rightEdge, rightPipe, path.RightFlux);
            stableTime = Math.Min(stableTime,
                path.Mesh.Rates(tube, rate, path.LeftFlux, path.RightFlux, out _, out double pathWallHeat));
            wallHeat += pathWallHeat;
            for (int i = 0; i < gas.Size; i++)
            {
                // The crankcase is outside the left face, the cylinder outside the right.
                caseSource[i] -= path.LeftFlux[i];
                cylinderSource[i] += path.RightFlux[i];
            }
        }
        return stableTime;
    }

    internal void Validate(ReadOnlySpan<double> state)
    {
        foreach (var path in paths)
        {
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            for (int i = 0; i < tube.Length; i += gas.Size) gas.ValidateMixture(tube.Slice(i, gas.Size));
        }
    }

    internal void AddInventory(ReadOnlySpan<double> state, Span<double> species, ref double energy, ref double fresh)
    {
        foreach (var path in paths)
        {
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            for (int cell = 0; cell < path.Mesh.Cells; cell++)
            {
                var q = tube.Slice(cell * gas.Size, gas.Size);
                double volume = path.Mesh.Volume(cell);
                for (int i = 0; i < gas.SpeciesCount; i++) species[i] += q[i] * volume;
                energy += q[gas.Energy] * volume;
                fresh += q[gas.Tag] * volume;
            }
        }
    }
}
