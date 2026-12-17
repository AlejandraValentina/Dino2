using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;

namespace Dino2.Core.Multicylinder;

public enum GasNodeKind { Volume, Plenum, Collector, Junction, Boundary, Duct }
public enum GasNodePort { Mixed, Start, End }

public sealed record GasNode(string Id, GasNetworkSide Side, GasNodeKind Kind,
    double VolumeM3 = 0, DuctGeometry? Duct = null, Reservoir? Reservoir = null,
    ExteriorBoundary BoundaryMode = ExteriorBoundary.HistoricalRiemann, double? EntranceAreaRatio = null,
    double? BoundaryAirFuelRatio = null);

public sealed record GasPort(string NodeId, GasNodePort Port);
public sealed record GasLink(string Id, GasPort From, GasPort To)
{
    /// <summary>Optional physical component (compressor/intercooler/bypass) replacing the Riemann flux of this link.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GasLinkComponent? Component { get; init; }
}
public sealed record GasRunnerLink(string Id, string CylinderId, GasNetworkSide Side, string VolumeId);

/// <summary>
/// Physical 4T network outside the cylinder runners. A cylinder retains its
/// chamber, valves and two 1D runners. A mixed port can accept multiple ducts.
/// Duct coordinates increase toward the cylinder by convention on both sides.
/// </summary>
public sealed record PhysicalGasNetwork(IReadOnlyList<GasNode> Nodes, IReadOnlyList<GasLink> Links,
    IReadOnlyList<GasRunnerLink> Runners)
{
    public GeneralizedFourStrokeConfiguration Attach(GeneralizedFourStrokeConfiguration configuration)
    {
        var attached = configuration with
        {
            GasNetwork = null, PhysicalNetwork = this, IntakeGroups = [], ExhaustGroups = [],
            Assignments = configuration.Architecture.Cylinders.Select(_ => new CylinderGasAssignment(null, null)).ToArray()
        };
        attached.Validate();
        return attached;
    }

    internal static bool IsMixed(GasNode node) => node.Kind is not (GasNodeKind.Duct or GasNodeKind.Boundary);

    /// <summary>Expand existing shared groups into explicit boundaries, ducts and volumes.</summary>
    public static PhysicalGasNetwork FromGroups(GeneralizedFourStrokeConfiguration config)
    {
        config.Validate();
        if (config.PhysicalNetwork is not null) return config.PhysicalNetwork;
        var nodes = new List<GasNode>();
        var links = new List<GasLink>();
        var runners = new List<GasRunnerLink>();
        void AddSide(GasNetworkSide side, IReadOnlyList<GasManifoldGroup> groups)
        {
            bool intake = side == GasNetworkSide.Intake;
            foreach (var group in groups)
            {
                var members = Enumerable.Range(0, config.Count).Where(i => group.Id ==
                    (intake ? config.Assignments[i].IntakeGroupId : config.Assignments[i].ExhaustGroupId)).ToArray();
                if (members.Length == 0) throw new ArgumentException($"Grupo {group.Id} sin cilindros.");
                var first = config.Cylinders[members[0]];
                var ductPath = first.Ducts!;
                var mode = intake ? ductPath.IntakeBoundary : ductPath.ExhaustBoundary;
                double? ratio = intake ? ductPath.IntakeEntranceAreaRatio : ductPath.ExhaustEntranceAreaRatio;
                string id = $"{side}-{group.Id}";
                nodes.Add(new(id + "-boundary", side, GasNodeKind.Boundary,
                    Reservoir: intake ? first.Intake : first.Exhaust, BoundaryMode: mode, EntranceAreaRatio: ratio,
                    BoundaryAirFuelRatio: first.Combustion.AirFuelRatio));
                nodes.Add(new(id + "-duct", side, GasNodeKind.Duct, Duct: group.Side.Trunk));
                nodes.Add(new(id, side, intake ? GasNodeKind.Plenum : GasNodeKind.Collector,
                    group.Side.VolumeM3, BoundaryMode: mode));
                links.Add(new(id + "-mouth", new(id + "-boundary", GasNodePort.Mixed), new(id + "-duct", GasNodePort.Start)));
                links.Add(new(id + "-face", new(id + "-duct", GasNodePort.End), new(id, GasNodePort.Mixed)));
                foreach (int i in members)
                {
                    string cylinderId = config.Architecture.Cylinders[i].Id;
                    runners.Add(new($"{id}-{cylinderId}", cylinderId, side, id));
                }
            }
        }
        AddSide(GasNetworkSide.Intake, config.IntakeGroups);
        AddSide(GasNetworkSide.Exhaust, config.ExhaustGroups);
        return new(nodes, links, runners);
    }

    internal void Validate(GeneralizedFourStrokeConfiguration config)
    {
        if (Nodes is null || Links is null || Runners is null || Nodes.Count is < 3 or > 256)
            throw new ArgumentException("La red física requiere de 3 a 256 nodos y listas de conexiones.");
        var byId = new Dictionary<string, GasNode>(StringComparer.Ordinal);
        foreach (var node in Nodes)
        {
            if (node is null || string.IsNullOrWhiteSpace(node.Id) || !byId.TryAdd(node.Id, node) ||
                !Enum.IsDefined(node.Kind) || !Enum.IsDefined(node.Side))
                throw new ArgumentException("Nodo gaseoso inválido o ID duplicado.");
            if (node.BoundaryMode is not (ExteriorBoundary.HistoricalRiemann or ExteriorBoundary.PressureReservoir) ||
                (node.EntranceAreaRatio is { } ratio && (node.Kind != GasNodeKind.Boundary ||
                    node.BoundaryMode != ExteriorBoundary.PressureReservoir || !(ratio > 0 && ratio <= 1))) ||
                (node.BoundaryAirFuelRatio is { } afr && (node.Kind != GasNodeKind.Boundary ||
                    !(afr > 0 && double.IsFinite(afr)))))
                throw new ArgumentException($"Nodo {node.Id}: condición de interfaz inválida.");
            if (node.Kind == GasNodeKind.Duct)
            {
                if (node.Duct is null || node.Reservoir is not null || node.VolumeM3 != 0)
                    throw new ArgumentException($"Conducto {node.Id}: falta geometría o sobran propiedades.");
                node.Duct.Validate();
                if (node.Duct.Wall?.ThermalCapacity is not null)
                    throw new NotSupportedException($"Conducto {node.Id}: pared dinámica fuera del contrato 4T.");
            }
            else if (node.Kind == GasNodeKind.Boundary)
            {
                if (node.Duct is not null || node.VolumeM3 != 0 ||
                    node.Reservoir is not { PressurePa: > 0 and < double.PositiveInfinity,
                        TemperatureK: >= 200 and <= 5000 })
                    throw new ArgumentException($"Frontera {node.Id}: condiciones incompatibles.");
            }
            else if (!(node.VolumeM3 > 0 && double.IsFinite(node.VolumeM3)) ||
                node.Duct is not null || node.Reservoir is not null)
                throw new ArgumentException($"Volumen {node.Id}: se requiere volumen finito positivo.");
        }

        var neighbors = byId.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        var usedPorts = new HashSet<GasPort>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        GasNode Resolve(GasPort port, GasNodePort ductEnd, string id)
        {
            if (port is null || string.IsNullOrWhiteSpace(port.NodeId) || !byId.TryGetValue(port.NodeId, out var node) ||
                port.Port != (node.Kind == GasNodeKind.Duct ? ductEnd : GasNodePort.Mixed))
                throw new ArgumentException($"Conexión {id}: puerto incompatible o inexistente.");
            if (node.Kind == GasNodeKind.Duct && !usedPorts.Add(port))
                throw new ArgumentException($"Conexión {id}: el puerto de conducto {node.Id}/{port.Port} ya está ocupado.");
            return node;
        }
        foreach (var link in Links)
        {
            if (link is null || string.IsNullOrWhiteSpace(link.Id) || !ids.Add(link.Id))
                throw new ArgumentException("ID de conexión ausente o duplicado.");
            var from = Resolve(link.From, GasNodePort.End, link.Id);
            var to = Resolve(link.To, GasNodePort.Start, link.Id);
            if (link.Component is { } component)
            {
                component.Validate();
                bool exhaustActive = component.Kind is GasLinkComponentKind.Turbine or GasLinkComponentKind.Wastegate;
                bool compatible = exhaustActive
                    ? from.Side == GasNetworkSide.Exhaust && to.Side == GasNetworkSide.Exhaust &&
                      from.Kind is not (GasNodeKind.Duct or GasNodeKind.Boundary) && to.Kind == GasNodeKind.Boundary
                    : from.Side == GasNetworkSide.Intake && IsMixed(to);
                if (!compatible || from == to || from.Kind == GasNodeKind.Duct || to.Kind == GasNodeKind.Duct)
                    throw new ArgumentException(exhaustActive
                        ? $"Conexión {link.Id}: turbina y wastegate requieren una conexión desde un volumen de escape a una frontera de salida del escape."
                        : $"Conexión {link.Id}: el componente de admisión requiere una frontera/nodo fuente y un volumen mixto destino.");
            }
            else if (from == to || from.Side != to.Side || (from.Duct is null && to.Duct is null))
                throw new ArgumentException($"Conexión {link.Id}: se requiere un conducto y lados compatibles.");
            if (to.EntranceAreaRatio is not null)
                throw new ArgumentException($"Conexión {link.Id}: la corrección de entrada requiere el extremo Start del conducto.");
            if (from.Duct is { } a && to.Duct is { } b && a.ValveDiameterM != b.ReservoirDiameterM)
                throw new ArgumentException($"Conexión {link.Id}: tramos consecutivos requieren igual diámetro de contacto.");
            neighbors[from.Id].Add(to.Id);
            neighbors[to.Id].Add(from.Id);
        }
        var cylinderIds = config.Architecture.Cylinders.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var cylinderPorts = new HashSet<(string, GasNetworkSide)>();
        var runnerVolumes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var runner in Runners)
        {
            if (runner is null || string.IsNullOrWhiteSpace(runner.Id) || !ids.Add(runner.Id) ||
                !cylinderIds.Contains(runner.CylinderId) || !cylinderPorts.Add((runner.CylinderId, runner.Side)) ||
                string.IsNullOrWhiteSpace(runner.VolumeId) || !byId.TryGetValue(runner.VolumeId, out var node) ||
                !IsMixed(node) || node.Side != runner.Side)
                throw new ArgumentException("Conexión de ramal inválida o puerto de cilindro duplicado.");
            runnerVolumes.Add(node.Id);
        }
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in Nodes)
        {
            if (node.Duct is not null && neighbors[node.Id].Count != 2)
                throw new ArgumentException($"Conducto {node.Id} sin conexión en ambos extremos.");
            if (!visited.Add(node.Id)) continue;
            var pending = new Queue<string>();
            pending.Enqueue(node.Id);
            bool hasRunner = false, hasBoundary = false;
            while (pending.TryDequeue(out string? id))
            {
                hasRunner |= runnerVolumes.Contains(id);
                hasBoundary |= byId[id].Kind == GasNodeKind.Boundary;
                var current = byId[id];
                if (current.Duct is not null && neighbors[id].Count != 2)
                    throw new ArgumentException($"Conducto {id} sin conexión en ambos extremos.");
                foreach (string other in neighbors[id])
                    if (visited.Add(other)) pending.Enqueue(other);
            }
            if (!hasRunner || !hasBoundary)
                throw new ArgumentException($"Subred de {node.Id}: falta frontera o conexión con un cilindro.");
        }
    }
}

/// <summary>State sampled at a node. Duct pressure and temperature are measured in its central cell.</summary>
public sealed record GasNodeSample(double PressurePa, double TemperatureK, double? MassFlowKgPerS);
