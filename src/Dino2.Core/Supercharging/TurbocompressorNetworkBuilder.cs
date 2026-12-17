using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;

namespace Dino2.Core.Supercharging;

public sealed record TurbochargerPair(TurboShaftConfiguration Shaft, GasLinkComponent Compressor,
    GasLinkComponent Turbine, GasLinkComponent? Wastegate = null);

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
        GasLinkComponent? sharedIntercooler = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(turbos);
        configuration.Validate();
        if (configuration.PrescribedBoost is not null)
            throw new ArgumentException("Turbo y admisión prescrita son modos excluyentes.");
        if (turbos.Count < 2 || turbos.Any(t => t is null || t.Shaft is null || t.Compressor is null || t.Turbine is null))
            throw new ArgumentException("La topología paralela requiere al menos dos pares turbo completos.");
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
        }
        sharedIntercooler?.Validate();
        if (sharedIntercooler is { Kind: not GasLinkComponentKind.Intercooler })
            throw new ArgumentException("El componente compartido debe ser un intercooler.");

        var graph = PhysicalGasNetwork.FromGroups(configuration);
        if (graph.Links.Any(l => l.Component is not null))
            throw new ArgumentException("La red paralela requiere una red física sin componentes activos previos.");
        var intakeGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Intake && n.Kind == GasNodeKind.Plenum).ToArray();
        var exhaustGroups = graph.Nodes.Where(n => n.Side == GasNetworkSide.Exhaust && n.Kind == GasNodeKind.Collector).ToArray();
        if (intakeGroups.Length != 1 || exhaustGroups.Length != 1)
            throw new ArgumentException("La topología paralela asistida requiere un grupo común de admisión y escape.");

        var nodes = graph.Nodes.ToList();
        var links = graph.Links.ToList();
        string intakeId = intakeGroups[0].Id, exhaustId = exhaustGroups[0].Id;
        string intakeBoundary = intakeId + "-boundary", intakeDuct = intakeId + "-duct";
        string exhaustBoundary = exhaustId + "-boundary", exhaustDuct = exhaustId + "-duct";
        links.RemoveAll(l => l.From.NodeId == intakeDuct || l.To.NodeId == intakeDuct ||
            l.From.NodeId == exhaustDuct || l.To.NodeId == exhaustDuct);
        nodes.RemoveAll(n => n.Id == intakeDuct || n.Id == exhaustDuct);

        string chargeNode = intakeId;
        if (sharedIntercooler is not null)
        {
            chargeNode = "charge-" + intakeId;
            nodes.Add(new GasNode(chargeNode, GasNetworkSide.Intake, GasNodeKind.Volume, intakeGroups[0].VolumeM3));
            links.Add(new GasLink("turbo-intercooler-shared-" + intakeId,
                new(chargeNode, GasNodePort.Mixed), new(intakeId, GasNodePort.Mixed)) { Component = sharedIntercooler });
        }
        foreach (var turbo in turbos)
        {
            string id = turbo.Shaft.Id;
            var compressor = turbo.Compressor with { DriveSource = CompressorDriveSource.TurboShaft, TurboShaftId = id };
            var turbine = turbo.Turbine with { TurboShaftId = id };
            links.Add(new GasLink("turbo-compressor-" + id,
                new(intakeBoundary, GasNodePort.Mixed), new(chargeNode, GasNodePort.Mixed)) { Component = compressor });
            links.Add(new GasLink("turbo-turbine-" + id,
                new(exhaustId, GasNodePort.Mixed), new(exhaustBoundary, GasNodePort.Mixed)) { Component = turbine });
            if (turbo.Wastegate is { } wastegate)
                links.Add(new GasLink("turbo-wastegate-" + id,
                    new(exhaustId, GasNodePort.Mixed), new(exhaustBoundary, GasNodePort.Mixed)) { Component = wastegate });
        }
        var physical = new PhysicalGasNetwork(nodes, links, graph.Runners);
        var attached = physical.Attach(configuration with { TurboShafts = turbos.Select(t => t.Shaft).ToArray() });
        attached.Validate();
        return attached;
    }
}
