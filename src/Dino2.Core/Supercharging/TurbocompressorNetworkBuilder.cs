using Dino2.Core.FourStroke;
using Dino2.Core.Multicylinder;

namespace Dino2.Core.Supercharging;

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
}
