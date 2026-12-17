using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;

namespace Dino2.Core.Supercharging;

public sealed record TurbochargerPair(TurboShaftConfiguration Shaft, GasLinkComponent Compressor,
    GasLinkComponent Turbine, GasLinkComponent? Wastegate = null, GasLinkComponent? Intercooler = null);

/// <summary>Builds the first explicit single-turbo 4T topology from one intake and exhaust group.</summary>
public static class TurbocompressorNetworkBuilder
{
    public static GeneralizedFourStrokeConfiguration ApplySingleTurbo(
        GeneralizedFourStrokeConfiguration configuration, TurboShaftConfiguration shaft,
        GasLinkComponent compressor, GasLinkComponent turbine,
        GasLinkComponent? intercooler = null, GasLinkComponent? bypass = null,
        GasLinkComponent? wastegate = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(shaft);
        ArgumentNullException.ThrowIfNull(compressor);
        ArgumentNullException.ThrowIfNull(turbine);
        configuration.Validate();
        shaft.Validate();
        if (configuration.PrescribedBoost is not null)
            throw new ArgumentException("Turbo y admisión prescrita son modos excluyentes.");
        var graph = PhysicalGasNetwork.FromGroups(configuration);
        if (graph.Links.Any(l => l.Component is not null))
            throw new ArgumentException("ApplySingleTurbo requiere una red física sin componentes de sobrealimentación previos.");
        var intakeGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Intake && n.Kind == GasNodeKind.Plenum).ToArray();
        var exhaustGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Exhaust && n.Kind == GasNodeKind.Collector).ToArray();
        if (intakeGroups.Length != 1 || exhaustGroups.Length != 1)
            throw new ArgumentException("El turbo simple requiere un grupo de admisión y un colector de escape; use redes generalizadas para más bancadas.");
        if (compressor.Kind is not (GasLinkComponentKind.CompressorRoots or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal))
            throw new ArgumentException("El lado de admisión del turbo requiere un modelo de compresor existente.");
        if (turbine.Kind != GasLinkComponentKind.Turbine)
            throw new ArgumentException("El componente de escape debe ser una turbina.");
        if (intercooler is not null && intercooler.Kind != GasLinkComponentKind.Intercooler)
            throw new ArgumentException("El componente opcional de carga debe ser un intercooler.");
        if (bypass is not null && bypass.Kind != GasLinkComponentKind.BypassRecirculation)
            throw new ArgumentException("El componente opcional paralelo debe ser un bypass.");
        if (wastegate is not null && wastegate.Kind != GasLinkComponentKind.Wastegate)
            throw new ArgumentException("La derivación de escape debe ser una wastegate.");

        compressor = compressor with { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = shaft.Id };
        turbine = turbine with { TurboShaftId = shaft.Id };
        compressor.Validate();
        turbine.Validate();
        intercooler?.Validate();
        bypass?.Validate();
        wastegate?.Validate();

        var nodes = graph.Nodes.ToList();
        var links = graph.Links.ToList();
        string intakeId = intakeGroups[0].Id, exhaustId = exhaustGroups[0].Id;
        string intakeBoundary = intakeId + "-boundary", intakeDuct = intakeId + "-duct";
        string exhaustBoundary = exhaustId + "-boundary", exhaustDuct = exhaustId + "-duct";
        var plenum = intakeGroups[0];
        links.RemoveAll(l => l.From.NodeId == intakeDuct || l.To.NodeId == intakeDuct ||
            l.From.NodeId == exhaustDuct || l.To.NodeId == exhaustDuct);
        nodes.RemoveAll(n => n.Id == intakeDuct || n.Id == exhaustDuct);

        string chargeNode = plenum.Id;
        if (intercooler is not null)
        {
            chargeNode = "charge-" + plenum.Id;
            nodes.Add(new GasNode(chargeNode, GasNetworkSide.Intake, GasNodeKind.Volume, plenum.VolumeM3));
        }
        links.Add(new GasLink("turbo-compressor-" + plenum.Id,
            new(intakeBoundary, GasNodePort.Mixed), new(chargeNode, GasNodePort.Mixed)) { Component = compressor });
        if (intercooler is not null)
        {
            links.Add(new GasLink("turbo-intercooler-" + plenum.Id,
                new(chargeNode, GasNodePort.Mixed), new(plenum.Id, GasNodePort.Mixed)) { Component = intercooler });
            if (bypass is not null)
                links.Add(new GasLink("turbo-bypass-" + plenum.Id,
                    new(chargeNode, GasNodePort.Mixed), new(plenum.Id, GasNodePort.Mixed)) { Component = bypass });
        }
        else if (bypass is not null)
            throw new ArgumentException("El bypass de carga requiere un intercooler paralelo en esta topología.");
        links.Add(new GasLink("turbo-turbine-" + exhaustId,
            new(exhaustId, GasNodePort.Mixed), new(exhaustBoundary, GasNodePort.Mixed)) { Component = turbine });
        if (wastegate is not null)
            links.Add(new GasLink("turbo-wastegate-" + exhaustId,
                new(exhaustId, GasNodePort.Mixed), new(exhaustBoundary, GasNodePort.Mixed)) { Component = wastegate });

        var configuredGraph = new PhysicalGasNetwork(nodes, links, graph.Runners);
        var attached = configuredGraph.Attach(configuration with { TurboShafts = [shaft] });
        attached.Validate();
        return attached;
    }

    /// <summary>Builds parallel turbochargers sharing one intake plenum and exhaust collector.</summary>
    public static GeneralizedFourStrokeConfiguration ApplyParallelTurbos(
        GeneralizedFourStrokeConfiguration configuration, IReadOnlyList<TurbochargerPair> turbos,
        GasLinkComponent? sharedIntercooler = null) => Build(configuration, turbos, sharedIntercooler, grouped: false);

    /// <summary>One independent turbo per matching pair of intake and exhaust groups, ordered by first cylinder.</summary>
    public static GeneralizedFourStrokeConfiguration ApplyGroupedTurbos(
        GeneralizedFourStrokeConfiguration configuration, IReadOnlyList<TurbochargerPair> turbos) =>
        Build(configuration, turbos, null, grouped: true);

    /// <summary>Replace one shaft and the components it drives in the existing gas graph.</summary>
    public static GeneralizedFourStrokeConfiguration ReplaceTurbo(GeneralizedFourStrokeConfiguration configuration,
        TurbochargerPair replacement)
    {
        configuration.Validate();
        string id = replacement.Shaft.Id;
        if (configuration.PhysicalNetwork is not { } graph || !configuration.TurboShafts.Any(s => s.Id == id))
            throw new ArgumentException($"El eje {id} no pertenece a la red actual.");
        var compressor = graph.Links.Single(l => l.Component is { DriveSource: CompressorDriveSource.TurboShaft } c && c.TurboShaftId == id);
        var turbine = graph.Links.Single(l => l.Component is { Kind: GasLinkComponentKind.Turbine } c && c.TurboShaftId == id);
        var wastegate = FindWastegate(graph, turbine);
        var cooler = graph.Links.FirstOrDefault(l => l.From == compressor.To && l.Component?.Kind == GasLinkComponentKind.Intercooler);
        var links = graph.Links.Select(l => l == compressor
            ? l with { Component = replacement.Compressor with { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = id } }
            : l == turbine ? l with { Component = replacement.Turbine with { TurboShaftId = id } }
            : l == cooler && replacement.Intercooler is not null ? l with { Component = replacement.Intercooler } : l).ToList();
        if (wastegate is not null) links.Remove(wastegate);
        if (replacement.Wastegate is { } gate)
        {
            if (gate.Kind != GasLinkComponentKind.Wastegate) throw new ArgumentException("La rama de derivación debe ser una wastegate.");
            links.Add(new GasLink(wastegate?.Id ?? "turbo-wastegate-" + id, turbine.From, turbine.To) { Component = gate });
        }
        return (graph with { Links = links }).Attach(configuration with
            { TurboShafts = configuration.TurboShafts.Select(s => s.Id == id ? replacement.Shaft : s).ToArray() });
    }

    public static GasLink? FindWastegate(PhysicalGasNetwork graph, GasLink turbine)
    {
        string suffix = turbine.Id.StartsWith("turbo-turbine-", StringComparison.Ordinal)
            ? turbine.Id["turbo-turbine-".Length..] : turbine.Component?.TurboShaftId ?? "";
        return graph.Links.FirstOrDefault(l => l.Component?.Kind == GasLinkComponentKind.Wastegate && l.From == turbine.From &&
            l.To == turbine.To && l.Id == "turbo-wastegate-" + suffix);
    }

    private static GeneralizedFourStrokeConfiguration Build(GeneralizedFourStrokeConfiguration configuration,
        IReadOnlyList<TurbochargerPair> turbos, GasLinkComponent? sharedIntercooler, bool grouped)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(turbos);
        configuration.Validate();
        if (configuration.PrescribedBoost is not null)
            throw new ArgumentException("Turbo y admisión prescrita son modos excluyentes.");
        if (turbos.Count < 2 || turbos.Any(t => t is null || t.Shaft is null || t.Compressor is null || t.Turbine is null))
            throw new ArgumentException("La topología multiturbo requiere al menos dos pares completos.");
        if (turbos.Select(t => t.Shaft.Id).Distinct(StringComparer.Ordinal).Count() != turbos.Count)
            throw new ArgumentException("Cada turbocompresor paralelo requiere un identificador de eje independiente.");
        foreach (var turbo in turbos)
        {
            turbo.Shaft.Validate();
            if (turbo.Compressor.Kind is not (GasLinkComponentKind.CompressorRoots or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal))
                throw new ArgumentException("Cada eje requiere un compresor admitido por la red 4T.");
            if (turbo.Turbine.Kind != GasLinkComponentKind.Turbine)
                throw new ArgumentException("Cada turbocompresor requiere una turbina.");
            if (turbo.Wastegate is { Kind: not GasLinkComponentKind.Wastegate })
                throw new ArgumentException("La rama derivada de escape debe ser una wastegate.");
            (turbo.Compressor with { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = turbo.Shaft.Id }).Validate();
            (turbo.Turbine with { TurboShaftId = turbo.Shaft.Id }).Validate();
            turbo.Wastegate?.Validate();
            if (turbo.Intercooler is { Kind: not GasLinkComponentKind.Intercooler } ||
                turbo.Intercooler is not null && sharedIntercooler is not null)
                throw new ArgumentException("Seleccione intercoolers individuales o un intercooler compartido.");
            turbo.Intercooler?.Validate();
        }
        sharedIntercooler?.Validate();
        if (sharedIntercooler is { Kind: not GasLinkComponentKind.Intercooler })
            throw new ArgumentException("El componente compartido debe ser un intercooler.");

        var graph = PhysicalGasNetwork.FromGroups(configuration);
        if (graph.Links.Any(l => l.Component is not null))
            throw new ArgumentException("La red paralela requiere una red física sin componentes activos previos.");
        var intakeGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Intake && n.Kind == GasNodeKind.Plenum).ToArray();
        var exhaustGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Exhaust && n.Kind == GasNodeKind.Collector).ToArray();
        var groupPairs = grouped ? ConfigGroups() : [(Intake: intakeGroups.FirstOrDefault()?.Id, Exhaust: exhaustGroups.FirstOrDefault()?.Id)];
        if (groupPairs.Length != (grouped ? turbos.Count : 1) || groupPairs.Any(p => p.Intake is null || p.Exhaust is null) ||
            groupPairs.Select(p => p.Intake).Distinct().Count() != intakeGroups.Length ||
            groupPairs.Select(p => p.Exhaust).Distinct().Count() != exhaustGroups.Length ||
            grouped && (intakeGroups.Length != turbos.Count || exhaustGroups.Length != turbos.Count))
            throw new ArgumentException(grouped ? "Cada grupo de cilindros requiere un plenum y un colector exclusivos y un turbo."
                : "La topología paralela asistida requiere un grupo común de admisión y escape.");

        (string? Intake, string? Exhaust)[] ConfigGroups() => configuration.Architecture.Cylinders.Select(c =>
            (graph.Runners.SingleOrDefault(r => r.CylinderId == c.Id && r.Side == GasNetworkSide.Intake)?.VolumeId,
             graph.Runners.SingleOrDefault(r => r.CylinderId == c.Id && r.Side == GasNetworkSide.Exhaust)?.VolumeId)).Distinct().ToArray();

        var nodes = graph.Nodes.ToList();
        var links = graph.Links.ToList();
        var ducts = groupPairs.SelectMany(p => new[] { p.Intake + "-duct", p.Exhaust + "-duct" }).ToHashSet(StringComparer.Ordinal);
        if (ducts.Any(id => !nodes.Any(n => n.Id == id && n.Kind == GasNodeKind.Duct)))
            throw new ArgumentException("La topología asistida requiere los conductos principales creados por los grupos del motor.");
        links.RemoveAll(l => ducts.Contains(l.From.NodeId) || ducts.Contains(l.To.NodeId));
        nodes.RemoveAll(n => ducts.Contains(n.Id));

        string? sharedChargeNode = null;
        if (sharedIntercooler is not null)
        {
            string intake = groupPairs[0].Intake!;
            sharedChargeNode = AddIntercooler(intake, "charge-" + intake, "shared-" + intake, sharedIntercooler);
        }
        string AddIntercooler(string intake, string charge, string id, GasLinkComponent cooler)
        {
            nodes.Add(new(charge, GasNetworkSide.Intake, GasNodeKind.Volume, intakeGroups.Single(g => g.Id == intake).VolumeM3));
            links.Add(new GasLink("turbo-intercooler-" + id, new(charge, GasNodePort.Mixed), new(intake, GasNodePort.Mixed)) { Component = cooler });
            return charge;
        }
        for (int index = 0; index < turbos.Count; index++)
        {
            var turbo = turbos[index];
            string id = turbo.Shaft.Id;
            var (intake, exhaust) = groupPairs[grouped ? index : 0];
            string chargeNode = sharedChargeNode ?? (turbo.Intercooler is { } cooler
                ? AddIntercooler(intake!, "charge-" + id, id, cooler) : intake!);
            var compressor = turbo.Compressor with { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = id };
            var turbine = turbo.Turbine with { TurboShaftId = id };
            links.Add(new GasLink("turbo-compressor-" + id,
                new(intake + "-boundary", GasNodePort.Mixed), new(chargeNode, GasNodePort.Mixed)) { Component = compressor });
            links.Add(new GasLink("turbo-turbine-" + id,
                new(exhaust!, GasNodePort.Mixed), new(exhaust + "-boundary", GasNodePort.Mixed)) { Component = turbine });
            if (turbo.Wastegate is { } wastegate)
                links.Add(new GasLink("turbo-wastegate-" + id,
                    new(exhaust!, GasNodePort.Mixed), new(exhaust + "-boundary", GasNodePort.Mixed)) { Component = wastegate });
        }
        var physical = new PhysicalGasNetwork(nodes, links, graph.Runners);
        var attached = physical.Attach(configuration with { TurboShafts = turbos.Select(t => t.Shaft).ToArray() });
        attached.Validate();
        return attached;
    }
}
