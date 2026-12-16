using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Multicylinder;

/// <summary>Conservative component states integrated in the same stages as the chambers.</summary>
internal sealed class PhysicalGasCycle
{
    private sealed class Node(GasNode definition, GasEquation gas, DuctMesh? mesh, int offset)
    {
        internal GasNode Definition { get; } = definition;
        internal DuctMesh? Mesh { get; } = mesh;
        internal int Offset { get; } = offset;
        internal DuctBoundary Mixed { get; } = new(new double[gas.Size], definition.BoundaryMode);
        internal double[] LeftState { get; } = new double[gas.Size];
        internal double[] RightState { get; } = new double[gas.Size];
        internal GasState Left, Right;
        internal double[] LeftFlux { get; } = new double[gas.Size];
        internal double[] RightFlux { get; } = new double[gas.Size];
        internal double[] Seed { get; } = new double[gas.Size];
        internal GasState SeedState;
        internal double ConnectedArea;
        internal int StateSize => Mesh?.Size ?? (PhysicalGasNetwork.IsMixed(Definition) ? gas.Size : 0);
        internal int Ledger => Offset + StateSize;
    }

    private readonly GasEquation gas;
    private readonly double degreesPerSecond, courant;
    private readonly Node[] nodes;
    private readonly (Node From, Node To, double Area)[] links;
    private readonly (Node? Intake, Node? Exhaust)[] runners;
    private readonly int dimension;
    internal int EndOffset => dimension;
    internal int Cells { get; }
    internal long Evaluations { get; private set; }

    internal PhysicalGasCycle(GeneralizedFourStrokeConfiguration config, GasEquation gas,
        double degreesPerSecond, int startOffset)
    {
        this.gas = gas;
        this.degreesPerSecond = degreesPerSecond;
        var graph = config.PhysicalNetwork!;
        var orderedCylinders = config.Architecture.Cylinders.Select((c, i) => (c.Id, Config: config.Cylinders[i]))
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        courant = orderedCylinders.Min(c => c.Config.Ducts!.Courant);
        var prototype = orderedCylinders[0].Config;
        var byId = new Dictionary<string, Node>(StringComparer.Ordinal);
        int offset = startOffset;
        foreach (var definition in graph.Nodes.OrderBy(n => n.Id, StringComparer.Ordinal))
        {
            var mesh = definition.Duct is { } geometry ? new DuctMesh(geometry, gas, prototype.Ducts!.Scheme) : null;
            var node = new Node(definition, gas, mesh, offset);
            byId.Add(definition.Id, node);
            offset += node.StateSize + (mesh is null ? 0 : 2 * gas.Size + 1);
        }
        nodes = byId.Values.ToArray();
        dimension = offset;
        Cells = nodes.Sum(n => n.Mesh?.Cells ?? 0);
        links = graph.Links.OrderBy(e => e.Id, StringComparer.Ordinal).Select(e =>
        {
            var from = byId[e.From.NodeId];
            var to = byId[e.To.NodeId];
            double area = from.Mesh?.ValveArea ?? to.Mesh!.ReservoirArea;
            from.ConnectedArea += area;
            to.ConnectedArea += area;
            return (from, to, area);
        }).ToArray();

        var byRunner = graph.Runners.ToDictionary(e => (e.CylinderId, e.Side), e => byId[e.VolumeId]);
        runners = new (Node?, Node?)[config.Count];
        for (int i = 0; i < runners.Length; i++)
        {
            string id = config.Architecture.Cylinders[i].Id;
            var ducts = config.Cylinders[i].Ducts!;
            byRunner.TryGetValue((id, GasNetworkSide.Intake), out var intake);
            byRunner.TryGetValue((id, GasNetworkSide.Exhaust), out var exhaust);
            runners[i] = (intake, exhaust);
            if (intake is not null) intake.ConnectedArea += Area(ducts.Intake.ReservoirDiameterM);
            if (exhaust is not null) exhaust.ConnectedArea += Area(ducts.Exhaust.ReservoirDiameterM);
        }

        var adjacent = nodes.ToDictionary(n => n, _ => new List<Node>());
        foreach (var (from, to, _) in links)
        {
            adjacent[from].Add(to);
            adjacent[to].Add(from);
        }
        var seedBoundary = new Dictionary<Node, Node>();
        var queue = new Queue<Node>();
        foreach (var boundary in nodes.Where(n => n.Definition.Kind == GasNodeKind.Boundary))
        {
            seedBoundary.Add(boundary, boundary);
            queue.Enqueue(boundary);
        }
        while (queue.TryDequeue(out var at))
            foreach (var other in adjacent[at])
                if (seedBoundary.TryAdd(other, seedBoundary[at])) queue.Enqueue(other);

        foreach (var node in nodes)
        {
            bool intake = node.Definition.Side == GasNetworkSide.Intake;
            var boundary = seedBoundary[node].Definition;
            var reservoir = boundary.Reservoir!;
            double afr = boundary.BoundaryAirFuelRatio ?? prototype.Combustion.AirFuelRatio;
            var mixture = intake ? SpeciesThermodynamics.FreshMixture(afr) : SpeciesThermodynamics.ExhaustMixture(afr);
            Array.Resize(ref mixture, gas.SpeciesCount);
            node.SeedState = gas.Encode(node.Seed, mixture, reservoir.PressurePa, reservoir.TemperatureK,
                0, intake ? 1 - mixture[0] : 0);
            if (node.Definition.Kind == GasNodeKind.Boundary)
            {
                node.Seed.CopyTo(node.Mixed.Values, 0);
                node.Mixed.State = node.SeedState;
            }
        }
    }

    private static double Area(double diameter) => Math.PI * diameter * diameter / 4;
    private Node? Runner(int index, bool intake) => intake ? runners[index].Intake : runners[index].Exhaust;
    internal DuctBoundary? RunnerBoundary(int index, bool intake) => Runner(index, intake)?.Mixed;

    internal void Initialize(double[] state)
    {
        foreach (var node in nodes)
        {
            for (int i = 0; i < node.StateSize; i += gas.Size)
                node.Seed.CopyTo(state, node.Offset + i);
        }
    }

    internal void StartCycle(double[] state)
    {
        foreach (var node in nodes)
            if (node.Mesh is not null) state.AsSpan(node.Ledger, 2 * gas.Size + 1).Clear();
    }

    private void Exchange(Node node, ReadOnlySpan<double> fluxPerDegree, double sign, double[] rates)
    {
        if (!PhysicalGasNetwork.IsMixed(node.Definition)) return;
        double scale = sign / node.Definition.VolumeM3;
        for (int k = 0; k < gas.Size; k++)
            if (k != gas.Momentum) rates[node.Offset + k] += scale * fluxPerDegree[k];
    }

    internal void ExchangeRunner(int index, bool intake, ReadOnlySpan<double> fluxPerDegree, double[] rates)
    {
        if (Runner(index, intake) is { } volume) Exchange(volume, fluxPerDegree, -1, rates);
    }

    internal double Evaluate(double[] state, double[] rates)
    {
        Evaluations++;
        double stable = double.PositiveInfinity;
        foreach (var node in nodes)
        {
            var values = state.AsSpan(node.Offset, node.StateSize);
            if (node.Mesh is { } mesh)
            {
                mesh.Prepare(values);
                node.Left = mesh.BoundaryState(values, false, node.LeftState);
                node.Right = mesh.BoundaryState(values, true, node.RightState);
            }
            else if (PhysicalGasNetwork.IsMixed(node.Definition))
            {
                rates.AsSpan(node.Offset, node.StateSize).Clear();
                values.CopyTo(node.Mixed.Values);
                node.Mixed.State = gas.Decode(values);
                stable = Math.Min(stable, node.Definition.VolumeM3 /
                    (node.ConnectedArea * node.Mixed.State.SoundSpeed));
            }
        }

        Span<double> flux = stackalloc double[gas.Size];
        Span<double> perDegree = stackalloc double[gas.Size];
        foreach (var (from, to, area) in links)
        {
            if (from.Mesh is null)
                ReservoirBoundary.Flux(gas, from.Definition.BoundaryMode, from.Mixed.Values, from.Mixed.State,
                    to.LeftState, to.Left, flux, entranceAreaRatio: from.Definition.EntranceAreaRatio);
            else if (to.Mesh is null && to.Definition.BoundaryMode == ExteriorBoundary.PressureReservoir)
                ReservoirBoundary.RightFlux(gas, to.Mixed.Values, to.Mixed.State, from.RightState, from.Right, flux);
            else
                gas.Flux(from.Mesh is null ? from.Mixed.Values : from.RightState,
                    from.Mesh is null ? from.Mixed.State : from.Right,
                    to.Mesh is null ? to.Mixed.Values : to.LeftState,
                    to.Mesh is null ? to.Mixed.State : to.Left, flux);
            for (int k = 0; k < gas.Size; k++)
            {
                flux[k] *= area;
                perDegree[k] = flux[k] / degreesPerSecond;
            }
            if (from.Mesh is not null) flux.CopyTo(from.RightFlux);
            else Exchange(from, perDegree, -1, rates);
            if (to.Mesh is not null) flux.CopyTo(to.LeftFlux);
            else Exchange(to, perDegree, 1, rates);
        }
        foreach (var node in nodes)
        {
            if (node.Mesh is not { } mesh) continue;
            var change = rates.AsSpan(node.Offset, node.StateSize);
            double time = mesh.Rates(state.AsSpan(node.Offset, node.StateSize), change,
                node.LeftFlux, node.RightFlux, out _, out double heat);
            stable = Math.Min(stable, time);
            for (int i = 0; i < change.Length; i++) change[i] /= degreesPerSecond;
            for (int k = 0; k < gas.Size; k++)
            {
                rates[node.Ledger + k] = node.LeftFlux[k] / degreesPerSecond;
                rates[node.Ledger + gas.Size + k] = node.RightFlux[k] / degreesPerSecond;
            }
            rates[node.Ledger + 2 * gas.Size] = heat / degreesPerSecond;
        }
        return stable * degreesPerSecond * courant;
    }

    internal void Validate(double[] state)
    {
        foreach (var node in nodes)
            for (int i = 0; i < node.StateSize; i += gas.Size)
                gas.ValidateMixture(state.AsSpan(node.Offset + i, gas.Size));
    }

    internal double PeriodicError(double[] initial, double[] final)
    {
        double error = 0;
        foreach (var node in nodes)
            for (int i = 0; i < node.StateSize; i++)
            {
                int index = node.Offset + i;
                double scale = i % gas.Size == gas.Energy ? node.SeedState.Pressure :
                    i % gas.Size == gas.Momentum ? node.SeedState.Density * node.SeedState.SoundSpeed : node.SeedState.Density;
                error = Math.Max(error, Math.Abs(initial[index] - final[index]) / (scale + Math.Abs(final[index])));
            }
        return error;
    }

    internal Dictionary<string, GasNodeSample> Sample(double[] state)
    {
        var result = new Dictionary<string, GasNodeSample>(StringComparer.Ordinal);
        foreach (var node in nodes)
        {
            int cell = (node.Mesh?.Cells ?? 0) / 2;
            var value = node.StateSize == 0 ? node.SeedState :
                gas.Decode(state.AsSpan(node.Offset + cell * gas.Size, gas.Size));
            double? flow = node.Mesh is { } mesh ? value.Density * value.Velocity * mesh.Volume(cell) / mesh.Dx : null;
            result.Add(node.Definition.Id, new(value.Pressure, value.Temperature, flow));
        }
        return result;
    }

    internal (double Species, double Energy) AccumulateResidual(double[] initial, double[] final,
        Span<double> global, Func<int, bool, double[]> runnerIntegral)
    {
        var local = nodes.ToDictionary(n => n, _ => new double[gas.Size]);
        foreach (var node in nodes)
        {
            if (node.StateSize == 0) continue;
            var balance = local[node];
            for (int i = 0; i < node.StateSize; i++)
            {
                double volume = node.Mesh?.Volume(i / gas.Size) ?? node.Definition.VolumeM3;
                balance[i % gas.Size] += volume * (final[node.Offset + i] - initial[node.Offset + i]);
            }
            if (node.Mesh is not null)
                balance[gas.Energy] -= final[node.Ledger + 2 * gas.Size];
            for (int k = 0; k < gas.Size; k++) global[k] += balance[k];
        }
        foreach (var (from, to, _) in links)
        {
            int ledger = from.Mesh is not null ? from.Ledger + gas.Size : to.Ledger;
            for (int k = 0; k < gas.Size; k++)
            {
                double transfer = final[ledger + k];
                if (from.StateSize == 0) global[k] -= transfer;
                if (to.StateSize == 0) global[k] += transfer;
                local[from][k] += transfer;
                local[to][k] -= transfer;
            }
        }
        for (int i = 0; i < runners.Length; i++)
        {
            Add(i, true, runners[i].Intake);
            Add(i, false, runners[i].Exhaust);
        }
        void Add(int index, bool intake, Node? volume)
        {
            if (volume is null) return;
            var flux = runnerIntegral(index, intake);
            for (int k = 0; k < gas.Size; k++) local[volume][k] += flux[k];
        }
        return (local.Where(p => p.Key.StateSize > 0).Max(p =>
                Math.Max(p.Value.Take(gas.SpeciesCount).Max(Math.Abs), Math.Abs(p.Value[gas.Tag]))),
            local.Where(p => p.Key.StateSize > 0).Max(p => Math.Abs(p.Value[gas.Energy])));
    }
}
