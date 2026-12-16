using Dino2.Core.FourStroke;

namespace Dino2.Core.Multicylinder;

/// <summary>Thermodynamic side of a cylinder port and its connected manifold.</summary>
public enum GasNetworkSide { Intake, Exhaust }

/// <summary>
/// Component kinds reserved by the persistent graph contract. Only MixedManifold
/// is currently executable; the remaining kinds are explicit extension points
/// and are rejected by the 4T graph compiler until their conservation equations
/// are implemented.
/// </summary>
public enum GasNetworkComponentKind
{
    MixedManifold,
    Compressor,
    Intercooler,
    Turbine,
    Wastegate,
    Bypass
}

/// <summary>A stable-ID component in a generalized gas graph.</summary>
public sealed record GasNetworkComponent(string Id, GasNetworkComponentKind Kind,
    GasNetworkSide Side, ManifoldSide? Manifold = null, string? ModelId = null);

/// <summary>
/// A signed physical connection from one cylinder port to a component. The
/// current executable topology is cylinder-branch → mixed manifold → exterior
/// reservoir; orientation is owned by the cylinder duct convention and supports
/// reverse flow without a second edge.
/// </summary>
public sealed record GasNetworkConnection(string Id, string CylinderId,
    GasNetworkSide CylinderPort, string ComponentId);

/// <summary>
/// Persistable 4T gas graph for the currently coupled solver. Arbitrary cylinder
/// subsets can share each intake/exhaust manifold, including non-contiguous and
/// asymmetric groups. Component and connection order has no physical meaning.
/// </summary>
public sealed record GeneralizedGasNetwork(
    IReadOnlyList<GasNetworkComponent> Components,
    IReadOnlyList<GasNetworkConnection> Connections)
{
    internal (IReadOnlyList<GasManifoldGroup> Intake, IReadOnlyList<GasManifoldGroup> Exhaust,
        IReadOnlyList<CylinderGasAssignment> Assignments) Resolve(GeneralizedArchitecture architecture)
    {
        ArgumentNullException.ThrowIfNull(architecture);
        architecture.Validate();
        if (Components is null || Connections is null)
            throw new ArgumentException("El grafo gaseoso requiere componentes y conexiones.");
        if (Components.Any(c => c is null) || Connections.Any(c => c is null))
            throw new ArgumentException("El grafo no admite componentes ni conexiones nulos.");
        static bool Unique(IEnumerable<string> values) =>
            values.All(v => !string.IsNullOrWhiteSpace(v)) &&
            values.Distinct(StringComparer.Ordinal).Count() == values.Count();
        if (!Unique(Components.Select(c => c.Id)) || !Unique(Connections.Select(c => c.Id)))
            throw new ArgumentException("Los componentes y conexiones requieren IDs estables, no vacíos y únicos dentro de cada clase.");
        var componentById = Components.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var cylinderIds = architecture.Cylinders.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var occupiedPorts = new HashSet<(string Cylinder, GasNetworkSide Side)>();
        var referenced = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in Connections)
        {
            if (edge is null || !cylinderIds.Contains(edge.CylinderId))
                throw new ArgumentException($"La conexión {edge?.Id ?? "(nula)"} referencia un cilindro inexistente.");
            if (!Enum.IsDefined(edge.CylinderPort) || !occupiedPorts.Add((edge.CylinderId, edge.CylinderPort)))
                throw new ArgumentException($"Puerto {edge.CylinderPort} del cilindro {edge.CylinderId}: conexión duplicada o tipo inválido.");
            if (!componentById.TryGetValue(edge.ComponentId, out var component))
                throw new ArgumentException($"La conexión {edge.Id} referencia el componente inexistente {edge.ComponentId}.");
            if (component.Kind != GasNetworkComponentKind.MixedManifold)
                throw new NotSupportedException($"Componente {component.Id} ({component.Kind}) todavía no tiene ecuaciones de red; no se compila a un colector ficticio.");
            if (component.Side != edge.CylinderPort || component.Manifold is null)
                throw new ArgumentException($"La conexión {edge.Id} cruza puertos incompatibles o el colector no tiene geometría.");
            component.Manifold.Validate();
            referenced.Add(component.Id);
        }
        if (Components.Any(c => !Enum.IsDefined(c.Kind) || !Enum.IsDefined(c.Side)))
            throw new ArgumentException("El grafo contiene un componente nulo o un tipo inválido.");
        var disconnected = Components.Where(c => !referenced.Contains(c.Id)).Select(c => c.Id).ToArray();
        if (disconnected.Length > 0)
            throw new ArgumentException($"Componentes sin conexiones: {string.Join(", ", disconnected)}.");

        GasManifoldGroup[] Groups(GasNetworkSide side) => Components
            .Where(c => c.Side == side && referenced.Contains(c.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => new GasManifoldGroup(c.Id, c.Manifold!)).ToArray();
        var intake = Groups(GasNetworkSide.Intake);
        var exhaust = Groups(GasNetworkSide.Exhaust);
        var connectionsByPort = Connections.ToDictionary(c => (c.CylinderId, c.CylinderPort));
        var assignments = architecture.Cylinders.Select(c => new CylinderGasAssignment(
            connectionsByPort.TryGetValue((c.Id, GasNetworkSide.Intake), out var i) ? i.ComponentId : null,
            connectionsByPort.TryGetValue((c.Id, GasNetworkSide.Exhaust), out var e) ? e.ComponentId : null)).ToArray();
        return (intake, exhaust, assignments);
    }

    /// <summary>Compile the graph into the conservative coupled 4T solver contracts.</summary>
    public GeneralizedFourStrokeConfiguration Compile(GeneralizedArchitecture architecture,
        IReadOnlyList<FourStrokeConfiguration> cylinders)
    {
        ArgumentNullException.ThrowIfNull(cylinders);
        var resolved = Resolve(architecture);
        var config = new GeneralizedFourStrokeConfiguration(architecture, cylinders,
            resolved.Intake, resolved.Exhaust, resolved.Assignments) { GasNetwork = this };
        config.Validate();
        return config;
    }
}
