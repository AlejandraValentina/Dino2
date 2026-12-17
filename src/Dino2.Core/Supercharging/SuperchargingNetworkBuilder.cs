using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;

namespace Dino2.Core.Supercharging;

public enum SuperchargingPresetMode { Atmospheric, Prescribed, Roots, Screw, Centrifugal }

/// <summary>Basic-mode preset applied per intake group by the network builder.</summary>
public sealed record SuperchargingPreset(SuperchargingPresetMode Mode,
    GasLinkComponent? Compressor = null, bool Intercooler = false, GasLinkComponent? IntercoolerComponent = null,
    bool Bypass = false, GasLinkComponent? BypassComponent = null, PrescribedBoost? Prescribed = null)
{
    public void Validate()
    {
        if (Mode == SuperchargingPresetMode.Prescribed)
        {
            if (Prescribed is null) throw new ArgumentException("El modo prescrito requiere presión y temperatura de admisión.");
            Prescribed.Validate();
            return;
        }
        if (Mode == SuperchargingPresetMode.Atmospheric) return;
        if (Compressor is null) throw new ArgumentException("El modo físico requiere un componente de compresor.");
        Compressor.Validate();
        if (Bypass && !Intercooler)
            throw new ArgumentException("El bypass de este preset conecta en paralelo con el intercooler; activá también el intercooler.");
        var expected = Mode switch
        {
            SuperchargingPresetMode.Roots => GasLinkComponentKind.CompressorRoots,
            SuperchargingPresetMode.Screw => GasLinkComponentKind.CompressorScrew,
            SuperchargingPresetMode.Centrifugal => GasLinkComponentKind.CompressorCentrifugal,
            _ => throw new ArgumentOutOfRangeException(nameof(Mode))
        };
        if (Compressor.Kind != expected)
            throw new ArgumentException($"El modo {Mode} requiere un compresor {expected}.");
        if (Intercooler)
        {
            if (IntercoolerComponent is null) throw new ArgumentException("Intercooler activado sin componente declarado.");
            IntercoolerComponent.Validate();
        }
        if (Bypass)
        {
            if (BypassComponent is null) throw new ArgumentException("Bypass activado sin componente declarado.");
            BypassComponent.Validate();
        }
    }
}

/// <summary>
/// Builds basic supercharging topologies on the physical gas network: per intake
/// boundary/plenum it replaces the trunk duct with compressor (+ optional intercooler
/// and parallel bypass) links, or restores the trunk for atmospheric/prescribed modes.
/// Idempotent on graphs produced by FromGroups or by this builder (canonical IDs
/// `comp-{plenum}`, `ic-{plenum}`, `bp-{plenum}`, `boost-{plenum}`); hand-drawn exotic
/// intake topologies are edited link-by-link in the gas network editor instead.
/// Restoring a trunk after it was replaced uses the first cylinder runner duct
/// geometry as the trunk (documented approximation in the Desktop editor).
/// </summary>
public static class SuperchargingNetworkBuilder
{
    public static GeneralizedFourStrokeConfiguration ApplyPreset(GeneralizedFourStrokeConfiguration configuration,
        SuperchargingPreset preset)
    {
        preset.Validate();
        var graph = PhysicalGasNetwork.FromGroups(configuration);
        var nodes = graph.Nodes.ToList();
        var links = graph.Links.ToList();
        var plenums = graph.Nodes.Where(n => n.Kind == GasNodeKind.Plenum && n.Side == GasNetworkSide.Intake).ToArray();
        if (plenums.Length == 0)
            throw new ArgumentException("La red no contiene plenum de admisión donde colocar la sobrealimentación.");
        foreach (var plenum in plenums)
        {
            string boundaryId = plenum.Id + "-boundary";
            string ductId = plenum.Id + "-duct";
            string boostId = "boost-" + plenum.Id;
            var capturedDuct = nodes.FirstOrDefault(n => n.Id == ductId)?.Duct;
            nodes.RemoveAll(n => n.Id == ductId || n.Id == boostId);
            links.RemoveAll(l => l.To.NodeId == ductId || l.From.NodeId == ductId
                || l.Id == $"comp-{plenum.Id}" || l.Id == $"ic-{plenum.Id}" || l.Id == $"bp-{plenum.Id}"
                || l.From.NodeId == boostId || l.To.NodeId == boostId);
            if (preset.Mode is SuperchargingPresetMode.Atmospheric or SuperchargingPresetMode.Prescribed)
            {
                var trunk = capturedDuct ?? configuration.TemplateCylinder.Ducts!.Intake;
                nodes.Add(new GasNode(ductId, GasNetworkSide.Intake, GasNodeKind.Duct, Duct: trunk));
                links.Add(new GasLink(plenum.Id + "-mouth", new(boundaryId, GasNodePort.Mixed), new(ductId, GasNodePort.Start)));
                links.Add(new GasLink(plenum.Id + "-face", new(ductId, GasNodePort.End), new(plenum.Id, GasNodePort.Mixed)));
                continue;
            }
            string compressorTarget = preset.Intercooler ? boostId : plenum.Id;
            if (preset.Intercooler)
                nodes.Add(new GasNode(boostId, GasNetworkSide.Intake, GasNodeKind.Volume, plenum.VolumeM3));
            links.Add(new GasLink($"comp-{plenum.Id}", new(boundaryId, GasNodePort.Mixed),
                new(compressorTarget, GasNodePort.Mixed)) { Component = preset.Compressor! with { } });
            if (preset.Intercooler)
            {
                links.Add(new GasLink($"ic-{plenum.Id}", new(boostId, GasNodePort.Mixed),
                    new(plenum.Id, GasNodePort.Mixed)) { Component = preset.IntercoolerComponent! with { } });
                if (preset.Bypass)
                    links.Add(new GasLink($"bp-{plenum.Id}", new(boostId, GasNodePort.Mixed),
                        new(plenum.Id, GasNodePort.Mixed)) { Component = preset.BypassComponent! with { } });
            }
        }
        var rebuilt = new PhysicalGasNetwork(nodes, links, graph.Runners);
        var attached = rebuilt.Attach(configuration);
        var result = attached with { PrescribedBoost = preset.Mode == SuperchargingPresetMode.Prescribed ? preset.Prescribed : null };
        result.Validate();
        return result;
    }
}
