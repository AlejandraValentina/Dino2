using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;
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
    private readonly (string Id, Node From, Node To, double Area, GasLinkComponent? Component, int ComponentLedger)[] links;
    private readonly CompressorDomainStatus[] componentStatus;
    private readonly string?[] componentDetail;
    private readonly TurboShaftConfiguration[] turboShafts;
    private readonly TurboShaftModel[] turboShaftModels;
    private readonly int[] turboShaftOffsets;
    private readonly Dictionary<string, int> turboShaftById;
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
        Cells = nodes.Sum(n => n.Mesh?.Cells ?? 0);
        int ledgerCursor = offset;
        links = graph.Links.OrderBy(e => e.Id, StringComparer.Ordinal).Select(e =>
        {
            var from = byId[e.From.NodeId];
            var to = byId[e.To.NodeId];
            double area = from.Mesh?.ValveArea ?? to.Mesh?.ReservoirArea ?? 0;
            from.ConnectedArea += area;
            to.ConnectedArea += area;
            int componentLedger = -1;
            if (e.Component is not null)
            {
                componentLedger = ledgerCursor;
                ledgerCursor += gas.Size + 5;
            }
            return (e.Id, from, to, area, e.Component, componentLedger);
        }).ToArray();
        turboShafts = config.TurboShafts.OrderBy(s => s.Id, StringComparer.Ordinal).ToArray();
        turboShaftModels = turboShafts.Select(s => new TurboShaftModel(new(s.PolarInertiaKgM2,
            s.BearingLossTorqueNm, 0, s.MaximumSpeedRpm))).ToArray();
        turboShaftOffsets = new int[turboShafts.Length];
        turboShaftById = new(StringComparer.Ordinal);
        for (int i = 0; i < turboShafts.Length; i++)
        {
            turboShaftOffsets[i] = ledgerCursor++;
            turboShaftById.Add(turboShafts[i].Id, i);
        }
        dimension = ledgerCursor;
        componentStatus = new CompressorDomainStatus[links.Length];
        componentDetail = new string?[links.Length];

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
        foreach (var (_, from, to, _, _, _) in links)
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
            if (intake && config.PrescribedBoost is { } prescribed)
                reservoir = new Reservoir(prescribed.PressurePa * (1 - prescribed.IntakePressureLossFraction),
                    prescribed.TemperatureK);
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

    private double TurboSpeed(int index, double energy)
    {
        try { return turboShaftModels[index].SpeedAtEnergy(energy); }
        catch (Exception error) when (error is TurboShaftLimitException or ArgumentOutOfRangeException)
        { throw new ModelDomainException($"Eje turbo {turboShafts[index].Id}: {error.Message}"); }
    }

    internal void Initialize(double[] state)
    {
        foreach (var node in nodes)
        {
            for (int i = 0; i < node.StateSize; i += gas.Size)
                node.Seed.CopyTo(state, node.Offset + i);
        }
        for (int i = 0; i < turboShafts.Length; i++)
            state[turboShaftOffsets[i]] = turboShaftModels[i].EnergyAt(turboShafts[i].InitialSpeedRpm);
    }

    internal void StartCycle(double[] state)
    {
        foreach (var node in nodes)
            if (node.Mesh is not null) state.AsSpan(node.Ledger, 2 * gas.Size + 1).Clear();
        for (int i = 0; i < links.Length; i++)
        {
            componentStatus[i] = CompressorDomainStatus.Inside;
            componentDetail[i] = null;
            if (links[i].ComponentLedger >= 0)
                state.AsSpan(links[i].ComponentLedger, gas.Size + 5).Clear();
        }
    }

    private static int StatusRank(CompressorDomainStatus status) => status switch
    {
        CompressorDomainStatus.Inside => 0,
        CompressorDomainStatus.ReverseFlow => 1,
        CompressorDomainStatus.Surge or CompressorDomainStatus.Choke => 2,
        _ => 3
    };

    internal CompressorDomainStatus WorstComponentStatus => componentStatus.Length == 0
        ? CompressorDomainStatus.Inside
        : componentStatus.MaxBy(StatusRank);

    /// <summary>Per-cycle component ledger summaries (mass, work into gas, heat into gas) at the converged state.</summary>
    internal IReadOnlyList<CompressorLinkSummary> ComponentSummaries(double[] finalState)
    {
        var summaries = new List<CompressorLinkSummary>();
        for (int i = 0; i < links.Length; i++)
        {
            var link = links[i];
            if (link.Component is not { } component || link.ComponentLedger < 0) continue;
            int ledger = link.ComponentLedger;
            double mass = 0;
            for (int k = 0; k < gas.SpeciesCount; k++) mass += finalState[ledger + k];
            double workGas = finalState[ledger + gas.Size];
            double heatGas = finalState[ledger + gas.Size + 1];
            bool isCompressor = component.Kind is GasLinkComponentKind.CompressorRoots
                or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal;
            double compressorShaftWork = isCompressor ? finalState[ledger + gas.Size + 2] : 0;
            double turbineShaftWork = component.Kind == GasLinkComponentKind.Turbine ? finalState[ledger + gas.Size + 3] : 0;
            double mechanicalLoss = finalState[ledger + gas.Size + 4];
            summaries.Add(new CompressorLinkSummary(links[i].Id, component.Kind, mass, mass * degreesPerSecond / 720,
                workGas, compressorShaftWork, heatGas, componentStatus[i], componentDetail[i])
            {
                TurbineShaftWorkJPerCycle = turbineShaftWork,
                MechanicalLossJPerCycle = mechanicalLoss,
                DriveSource = component.DriveSource,
                TurboShaftId = component.TurboShaftId,
                EndOfCycle = SampleComponent(component, link.From, link.To, finalState)
            });
        }
        return summaries;
    }

    private double? ShaftSpeed(GasLinkComponent component, double[] state) =>
        component.TurboShaftId is { } id && turboShaftById.TryGetValue(id, out int index)
            ? TurboSpeed(index, state[turboShaftOffsets[index]]) : null;

    private static CompressorInlet ComponentInlet(GasState value) => new(value.Pressure,
        value.Temperature, value.Density, value.Gamma, value.GasConstant);

    private GasComponentOperatingSample SampleComponent(GasLinkComponent component, Node from, Node to, double[] state)
    {
        GasState Decode(Node node) => node.StateSize == 0 ? node.SeedState :
            gas.Decode(state.AsSpan(node.Offset, gas.Size));
        var up = Decode(from);
        var down = Decode(to);
        var evaluation = GasLinkComponentEvaluator.Evaluate(component, ComponentInlet(up), ComponentInlet(down),
            degreesPerSecond / 6, ShaftSpeed(component, state));
        var compressor = evaluation.Compressor;
        var turbine = evaluation.Turbine;
        var turbineMap = evaluation.TurbineMapPoint;
        return new(up.Pressure, down.Pressure, up.Temperature, down.Temperature, evaluation.MassFlowKgPerS,
            evaluation.DomainStatus, compressor?.CorrectedSpeedRpm ?? turbineMap?.CorrectedSpeedRpm,
            compressor?.CorrectedMassFlowKgPerS ?? (turbineMap?.MassFlowKgPerS is not null ? turbineMap.CorrectedMassFlowKgPerS : null),
            compressor is not null ? down.Pressure / up.Pressure : turbine?.ExpansionRatio,
            compressor?.IsentropicEfficiency ?? turbine?.TotalToTotalEfficiency, evaluation.Bypass?.OpeningFraction);
    }

    internal IReadOnlyList<TurboShaftOperatingSummary> TurboShaftSummaries(double[] initial, double[] final)
    {
        var summaries = new TurboShaftOperatingSummary[turboShafts.Length];
        for (int i = 0; i < turboShafts.Length; i++)
        {
            double energy = final[turboShaftOffsets[i]];
            double change = energy - initial[turboShaftOffsets[i]];
            double compressorWork = links.Where(link => link.Component?.TurboShaftId == turboShafts[i].Id)
                .Sum(link => final[link.ComponentLedger + gas.Size + 2]);
            double turbineWork = links.Where(link => link.Component is { Kind: GasLinkComponentKind.Turbine } component &&
                    component.TurboShaftId == turboShafts[i].Id)
                .Sum(link => final[link.ComponentLedger + gas.Size + 3]);
            summaries[i] = new TurboShaftOperatingSummary(turboShafts[i].Id, TurboSpeed(i, energy), energy, change,
                change * degreesPerSecond / 720)
            { BearingLossJPerCycle = turbineWork - compressorWork - change };
        }
        return summaries;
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

    /// <summary>
    /// Zero-state component link: signed conservative advection with the donor state plus an
    /// explicit work/heat source on the downstream mixed volume, booked to the link ledger.
    /// Called inside every integrator stage, hence pure and deterministic per stage state.
    /// </summary>
    private void EvaluateComponent(int linkIndex, GasLinkComponent component, int ledger,
        Node from, Node to, double[] state, double[] rates, ref double stable)
    {
        var upValues = from.Mesh is not null ? from.RightState : from.Mixed.Values;
        var upState = from.Mesh is not null ? from.Right : from.Mixed.State;
        var downValues = to.Mixed.Values;
        var downState = to.Mixed.State;
        var evaluation = GasLinkComponentEvaluator.Evaluate(component, ComponentInlet(upState), ComponentInlet(downState),
            degreesPerSecond / 6, ShaftSpeed(component, state));
        if (StatusRank(evaluation.DomainStatus) > StatusRank(componentStatus[linkIndex]))
        {
            componentStatus[linkIndex] = evaluation.DomainStatus;
            componentDetail[linkIndex] = evaluation.Detail;
        }
        double mdot = evaluation.MassFlowKgPerS;
        bool forward = mdot >= 0;
        var donorValues = forward ? upValues : downValues;
        var donorState = forward ? upState : downState;
        Span<double> flux = stackalloc double[gas.Size];
        Span<double> perDegree = stackalloc double[gas.Size];
        for (int k = 0; k < gas.Size; k++) flux[k] = 0;
        for (int k = 0; k < gas.SpeciesCount; k++)
            flux[k] = mdot * donorValues[k] / donorState.Density;
        flux[gas.Tag] = mdot * donorValues[gas.Tag] / donorState.Density;
        flux[gas.Energy] = mdot * (donorState.Energy + donorState.Pressure) / donorState.Density;
        for (int k = 0; k < gas.Size; k++) perDegree[k] = flux[k] / degreesPerSecond;
        Exchange(from, perDegree, -1, rates);
        Exchange(to, perDegree, 1, rates);
        double externalPerDegree = (evaluation.WorkIntoGasW + evaluation.HeatIntoGasW) / degreesPerSecond;
        if (PhysicalGasNetwork.IsMixed(to.Definition))
            rates[to.Offset + gas.Energy] += externalPerDegree / to.Definition.VolumeM3;
        for (int k = 0; k < gas.Size; k++) rates[ledger + k] = perDegree[k];
        rates[ledger + gas.Size] = evaluation.WorkIntoGasW / degreesPerSecond;
        rates[ledger + gas.Size + 1] = evaluation.HeatIntoGasW / degreesPerSecond;
        rates[ledger + gas.Size + 2] = evaluation.CompressorShaftPowerW / degreesPerSecond;
        rates[ledger + gas.Size + 3] = evaluation.TurbineShaftPowerW / degreesPerSecond;
        rates[ledger + gas.Size + 4] = evaluation.MechanicalLossPowerW / degreesPerSecond;
        if (component.TurboShaftId is { } shaft && turboShaftById.TryGetValue(shaft, out int shaftState))
            rates[turboShaftOffsets[shaftState]] +=
                (evaluation.TurbineShaftPowerW - evaluation.CompressorShaftPowerW) / degreesPerSecond;
        if (mdot != 0)
        {
            double equivalentArea = Math.Abs(mdot) / (donorState.Density * donorState.SoundSpeed);
            if (PhysicalGasNetwork.IsMixed(to.Definition) && equivalentArea > 0)
                stable = Math.Min(stable, to.Definition.VolumeM3 / (equivalentArea * downState.SoundSpeed));
            if (PhysicalGasNetwork.IsMixed(from.Definition) && equivalentArea > 0)
                stable = Math.Min(stable, from.Definition.VolumeM3 / (equivalentArea * upState.SoundSpeed));
        }
    }

    internal double Evaluate(double[] state, double[] rates)
    {
        Evaluations++;
        double stable = double.PositiveInfinity;
        foreach (int offset in turboShaftOffsets) rates[offset] = 0;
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
        for (int linkIndex = 0; linkIndex < links.Length; linkIndex++)
        {
            var (linkId, from, to, area, component, componentLedger) = links[linkIndex];
            if (component is not null)
            {
                EvaluateComponent(linkIndex, component, componentLedger, from, to, state, rates, ref stable);
                continue;
            }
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
        for (int i = 0; i < turboShafts.Length; i++)
        {
            int offset = turboShaftOffsets[i];
            double energy = state[offset];
            double speed = TurboSpeed(i, energy);
            double lossPower = turboShafts[i].BearingLossTorqueNm * speed * (2 * Math.PI / 60);
            double netPower = rates[offset] * degreesPerSecond - lossPower;
            if (energy <= 0 && netPower < 0) netPower = 0;
            rates[offset] = netPower / degreesPerSecond;
            double maximumEnergy = turboShaftModels[i].EnergyAt(turboShafts[i].MaximumSpeedRpm);
            if (netPower > 0)
            {
                double margin = maximumEnergy - energy;
                if (margin <= 0)
                    throw new ModelDomainException($"Eje turbo {turboShafts[i].Id} alcanzó el límite de régimen.");
                stable = Math.Min(stable, .8 * margin / netPower);
            }
            else if (netPower < 0 && energy > 0)
                stable = Math.Min(stable, .8 * energy / -netPower);
        }
        return stable * degreesPerSecond * courant;
    }

    internal void Validate(double[] state)
    {
        foreach (var node in nodes)
            for (int i = 0; i < node.StateSize; i += gas.Size)
                gas.ValidateMixture(state.AsSpan(node.Offset + i, gas.Size));
        for (int i = 0; i < turboShafts.Length; i++) _ = TurboSpeed(i, state[turboShaftOffsets[i]]);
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
        for (int i = 0; i < turboShafts.Length; i++)
        {
            int offset = turboShaftOffsets[i];
            double scale = turboShaftModels[i].EnergyAt(turboShafts[i].MaximumSpeedRpm);
            error = Math.Max(error, Math.Abs(initial[offset] - final[offset]) / (scale + Math.Abs(final[offset])));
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
        foreach (var (_, from, to, _, component, componentLedger) in links)
        {
            if (component is not null)
            {
                for (int k = 0; k < gas.Size; k++)
                {
                    double transfer = final[componentLedger + k];
                    if (from.StateSize == 0) global[k] -= transfer;
                    if (to.StateSize == 0) global[k] += transfer;
                    local[from][k] += transfer;
                    local[to][k] -= transfer;
                }
                // External work/heat booked on the destination volume (duct-heat pattern):
                // excluded from the gas-only residual so the audit closes without ad-hoc terms.
                double external = final[componentLedger + gas.Size] + final[componentLedger + gas.Size + 1];
                local[to][gas.Energy] -= external;
                if (component.Kind == GasLinkComponentKind.Turbine)
                {
                    if (to.StateSize == 0) global[gas.Energy] += external;
                }
                else if (component.DriveSource != CompressorDriveSource.TurboShaft)
                    global[gas.Energy] -= external;
                if (component.TurboShaftId is not null)
                    global[gas.Energy] += final[componentLedger + gas.Size + 4];
                continue;
            }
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
        for (int i = 0; i < turboShafts.Length; i++)
        {
            double energyChange = final[turboShaftOffsets[i]] - initial[turboShaftOffsets[i]];
            global[gas.Energy] += energyChange;
            double compressorWork = links.Where(link => link.Component?.TurboShaftId == turboShafts[i].Id)
                .Sum(link => final[link.ComponentLedger + gas.Size + 2]);
            double turbineWork = links.Where(link => link.Component is { Kind: GasLinkComponentKind.Turbine } component &&
                    component.TurboShaftId == turboShafts[i].Id)
                .Sum(link => final[link.ComponentLedger + gas.Size + 3]);
            global[gas.Energy] += turbineWork - compressorWork - energyChange;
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
