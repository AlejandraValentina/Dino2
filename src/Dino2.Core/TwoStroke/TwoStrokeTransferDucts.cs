using Dino2.Core.GasDynamics;
using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

/// <summary>Signed accepted cylinder-face stream. Species, tracer and total-enthalpy rates stay tied to one runner.</summary>
internal readonly record struct TransferCylinderFacePacket(string Id, ReadOnlyMemory<double> Flux,
    double MassFlowKgPerS, double FreshTracerKgPerS, double TotalEnthalpyW,
    double CylinderPressurePa, double? ThroatTemperatureK, double GeometricAreaM2,
    TransferJetSample? Jet);

internal sealed record BlairFaceRoute(double[] BypassSpeciesKgPerS, double[] BypassFreshSpeciesKgPerS,
    double[] DisplacementSpeciesKgPerS, double[] MixingSpeciesKgPerS, double[] ReverseSpeciesKgPerS,
    double BypassMassKgPerS, double BypassFreshKgPerS, double BypassEnthalpyW,
    double DisplacementMassKgPerS, double DisplacementFreshKgPerS, double DisplacementEnthalpyW,
    double MixingMassKgPerS, double MixingFreshKgPerS, double MixingEnthalpyW,
    double ReverseMassKgPerS, double ReverseFreshKgPerS, double ReverseEnthalpyW);

internal static class BlairTransferFaceRouting
{
    internal static BlairFaceRoute Route(IReadOnlyList<TransferCylinderFacePacket> packets,
        int speciesCount, int energyIndex, int tagIndex, double displacementFraction, double bypassFraction)
    {
        if (speciesCount <= 0 || energyIndex < speciesCount || tagIndex <= energyIndex ||
            displacementFraction is < 0 or > 1 || bypassFraction is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(displacementFraction), "Fracciones o índices de paquete Blair inválidos.");
        var bypass = new double[speciesCount];
        var bypassFreshSpecies = new double[speciesCount];
        var displacement = new double[speciesCount];
        var mixing = new double[speciesCount];
        var reverse = new double[speciesCount];
        double bypassMass = 0, bypassFresh = 0, bypassEnthalpy = 0;
        double displacementMass = 0, displacementFresh = 0, displacementEnthalpy = 0;
        double mixingMass = 0, mixingFresh = 0, mixingEnthalpy = 0;
        double reverseMass = 0, reverseFresh = 0, reverseEnthalpy = 0;
        foreach (var packet in packets.OrderBy(packet => packet.Id, StringComparer.Ordinal))
        {
            var flux = packet.Flux.Span;
            if (string.IsNullOrWhiteSpace(packet.Id) || flux.Length <= tagIndex ||
                !double.IsFinite(packet.MassFlowKgPerS + packet.FreshTracerKgPerS + packet.TotalEnthalpyW))
                throw new ModelDomainException("Paquete TransferJet inválido en la ruta Blair.");
            if (packet.MassFlowKgPerS < 0)
            {
                reverseMass += packet.MassFlowKgPerS;
                reverseFresh += packet.FreshTracerKgPerS;
                reverseEnthalpy += packet.TotalEnthalpyW;
                for (int i = 0; i < speciesCount; i++) reverse[i] += flux[i];
                continue;
            }
            if (packet.MassFlowKgPerS == 0) continue;
            double bypassShare = bypassFraction;
            double displacementShare = displacementFraction * (1 - bypassFraction);
            double mixingShare = 1 - bypassShare - displacementShare;
            double markerFraction = packet.FreshTracerKgPerS / packet.MassFlowKgPerS;
            double bypassFlow = packet.MassFlowKgPerS * bypassShare;
            double displacementFlow = packet.MassFlowKgPerS * displacementShare;
            double mixingFlow = packet.MassFlowKgPerS * mixingShare;
            bypassMass += bypassFlow;
            bypassFresh += packet.FreshTracerKgPerS * bypassShare;
            bypassEnthalpy += packet.TotalEnthalpyW * bypassShare;
            displacementMass += displacementFlow;
            displacementFresh += packet.FreshTracerKgPerS * displacementShare;
            displacementEnthalpy += packet.TotalEnthalpyW * displacementShare;
            mixingMass += mixingFlow;
            mixingFresh += packet.FreshTracerKgPerS * mixingShare;
            mixingEnthalpy += packet.TotalEnthalpyW * mixingShare;
            for (int i = 0; i < speciesCount; i++)
            {
                double bypassSpecies = flux[i] * bypassShare;
                bypass[i] += bypassSpecies;
                bypassFreshSpecies[i] += bypassSpecies * markerFraction;
                displacement[i] += flux[i] * displacementShare;
                mixing[i] += flux[i] * mixingShare;
            }
        }
        return new(bypass, bypassFreshSpecies, displacement, mixing, reverse,
            bypassMass, bypassFresh, bypassEnthalpy, displacementMass, displacementFresh, displacementEnthalpy,
            mixingMass, mixingFresh, mixingEnthalpy, reverseMass, reverseFresh, reverseEnthalpy);
    }
}

/// <summary>Independent parallel transfer runners, each with a distributed Euler state and two moving ports.</summary>
internal sealed class TransferDuctMeshSet
{
    private sealed record Path(TransferDuctPath Definition, DuctMesh Mesh, int Offset,
        double[] LeftFlux, double[] RightFlux)
    {
        public double LeftPressurePa { get; set; }
        public double RightPressurePa { get; set; }
        public double? LeftEffectiveAreaM2 { get; set; }
        public double? RightEffectiveAreaM2 { get; set; }
        public TransferJetSample? JetSample { get; set; }
    }
    private readonly GasEquation gas;
    private readonly Path[] paths;
    private readonly TransferCylinderFacePacket[] cylinderFacePackets;
    private readonly CylinderGeometry engineGeometry;
    private readonly PistonPort legacyWindow;
    private readonly bool requireMapCertificate;
    internal int Size { get; }
    internal IReadOnlyList<TwoStrokePortMapDiagnostic> LastMapDiagnostics { get; private set; } = [];
    internal int Cells => paths.Sum(p => p.Mesh.Cells);
    internal IReadOnlyList<TransferCylinderFacePacket> LastCylinderFacePackets => cylinderFacePackets;
    internal int CopyCourantNumbers(ReadOnlySpan<double> state, double dt,
        Span<(string Duct, double Advective, double Acoustic)> destination)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            var values = path.Mesh.CourantNumbers(
                state.Slice(path.Offset - paths[0].Offset, path.Mesh.GasSize), dt);
            destination[i] = ($"transfer:{path.Definition.Jet?.Id ?? $"{i + 1}"}",
                values.Advective, values.Acoustic);
        }
        return paths.Length;
    }
    internal bool IsWallState(int index)
    {
        foreach (var path in paths)
        {
            int local = index - path.Offset;
            if (local >= 0 && local < path.Mesh.Size) return local >= path.Mesh.GasSize;
        }
        return false;
    }

    internal int GasField(int index)
    {
        foreach (var path in paths)
        {
            int local = index - path.Offset;
            if (local >= 0 && local < path.Mesh.GasSize) return local % gas.Size;
        }
        throw new ArgumentOutOfRangeException(nameof(index));
    }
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
        CylinderGeometry cylinder, PistonPort legacyWindow, bool requireMapCertificate = false)
    {
        this.gas = gas;
        engineGeometry = cylinder;
        this.legacyWindow = legacyWindow;
        this.requireMapCertificate = requireMapCertificate;
        TransferDuctPath[] ordered = definition.Paths.Count > 1 && definition.Paths.All(path => path.Jet is not null)
            ? definition.Paths.OrderBy(path => path.Jet!.Id, StringComparer.Ordinal).ToArray()
            : definition.Paths.ToArray();
        paths = new Path[ordered.Length];
        cylinderFacePackets = new TransferCylinderFacePacket[ordered.Length];
        int at = offset;
        for (int i = 0; i < paths.Length; i++)
        {
            var spec = ordered[i];
            var mesh = new DuctMesh(spec.Geometry, gas, scheme, boundedPassiveTag: true, dynamicWall: true);
            paths[i] = new(spec, mesh, at, new double[gas.Size], new double[gas.Size]);
            at += mesh.Size;
        }
        Size = at - offset;
    }

    internal void Initialize(Span<double> state, ReadOnlySpan<double> fractions, double pressurePa, double temperatureK)
    {
        Span<double> q = stackalloc double[gas.Size];
        gas.Encode(q, fractions, pressurePa, temperatureK, 0, 1);
        for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
        {
            var path = paths[pathIndex];
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            for (int cell = 0; cell < path.Mesh.Cells; cell++)
                q.CopyTo(tube.Slice(cell * gas.Size, gas.Size));
            path.Mesh.InitializeWall(tube);
        }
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
        Span<double> deliveredSpecies = stackalloc double[gas.SpeciesCount];
        return Rates(state, rates, angleDeg, caseDonor, crankcase, cylinderDonor, cylinder,
            caseSource, cylinderSource, deliveredSpecies, default, out _, out _, out wallHeat, out _);
    }

    /// <summary>Accumulates each oriented face before forming net flux; delivery and return are positive magnitudes.</summary>
    internal double Rates(ReadOnlySpan<double> state, Span<double> rates, double angleDeg,
        ReadOnlySpan<double> caseDonor, GasState crankcase, ReadOnlySpan<double> cylinderDonor,
        GasState cylinder, Span<double> caseSource, Span<double> cylinderSource,
        Span<double> deliveredFreshSpecies, Span<double> incomingCylinderSource,
        out double deliveredFresh, out double returnedFresh, out double wallHeat, out double supportReactionForce)
    {
        caseSource.Clear();
        cylinderSource.Clear();
        deliveredFreshSpecies.Clear();
        incomingCylinderSource.Clear();
        deliveredFresh = returnedFresh = 0;
        wallHeat = 0;
        supportReactionForce = 0;
        var mapDiagnostics = new List<TwoStrokePortMapDiagnostic>();
        double stableTime = double.PositiveInfinity;
        Span<double> leftEdge = stackalloc double[gas.Size];
        Span<double> rightEdge = stackalloc double[gas.Size];
        Span<double> jetComposition = stackalloc double[gas.SpeciesCount];
        for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
        {
            var path = paths[pathIndex];
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            var rate = rates.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            path.Mesh.Prepare(tube);
            var leftPipe = path.Mesh.BoundaryState(tube, false, leftEdge);
            var rightPipe = path.Mesh.BoundaryState(tube, true, rightEdge);
            path.LeftPressurePa = leftPipe.Pressure;
            path.RightPressurePa = rightPipe.Pressure;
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
            path.LeftEffectiveAreaM2 = leftOpen;
            path.RightEffectiveAreaM2 = rightOpen;
            if (leftFace?.PortsV4DischargeMap is not null || leftFace?.PortsV4ReverseDischargeMap is not null)
            {
                double referenceArea = Math.Max(1e-16, leftGeometric);
                PortBoundary.MappedFluxAtLeft(gas, path.Mesh.ReservoirArea, Math.Min(path.Mesh.ReservoirArea, leftGeometric),
                    referenceArea, leftFace!.OpeningFraction(leftTravel), "port_open_area", "ports-v4-equivalent-capacity-v1",
                    leftFace.PortsV4DischargeMap, leftFace.PortsV4ReverseDischargeMap, true,
                    caseDonor, crankcase, leftEdge, leftPipe, path.LeftFlux, out var leftTrace, requireMapCertificate);
                // A zero opening is known; a mapped no-flow state without an identified equivalent
                // area is not a measurement of zero area.
                path.LeftEffectiveAreaM2 = leftGeometric == 0 ? 0 : leftTrace?.MapEffectiveAreaM2;
                mapDiagnostics.Add(TwoStrokeSimulator.MapDiagnostic($"transfer[{Array.IndexOf(paths, path) + 1}].crankcase",
                    leftTrace, leftFace.OpeningFraction(leftTravel),
                    Math.Min(crankcase.Pressure, leftPipe.Pressure) / Math.Max(crankcase.Pressure, leftPipe.Pressure)));
            }
            else PortBoundary.FluxAtLeft(gas, path.Mesh.ReservoirArea, leftOpen, caseDonor, crankcase,
                leftEdge, leftPipe, path.LeftFlux, out _);
            PortTrace? rightTrace;
            if (rightFace?.PortsV4DischargeMap is not null || rightFace?.PortsV4ReverseDischargeMap is not null)
            {
                double referenceArea = Math.Max(1e-16, rightGeometric);
                PortBoundary.MappedFlux(gas, path.Mesh.ValveArea, Math.Min(path.Mesh.ValveArea, rightGeometric),
                    referenceArea, rightFace!.OpeningFraction(rightTravel), "port_open_area", "ports-v4-equivalent-capacity-v1",
                    rightFace.PortsV4DischargeMap, rightFace.PortsV4ReverseDischargeMap, false,
                    cylinderDonor, cylinder, rightEdge, rightPipe, path.RightFlux, out rightTrace, requireMapCertificate);
                path.RightEffectiveAreaM2 = rightGeometric == 0 ? 0 : rightTrace?.MapEffectiveAreaM2;
                mapDiagnostics.Add(TwoStrokeSimulator.MapDiagnostic($"transfer[{Array.IndexOf(paths, path) + 1}].cylinder",
                    rightTrace, rightFace.OpeningFraction(rightTravel),
                    Math.Min(cylinder.Pressure, rightPipe.Pressure) / Math.Max(cylinder.Pressure, rightPipe.Pressure)));
            }
            else PortBoundary.Flux(gas, path.Mesh.ValveArea, rightOpen, cylinderDonor, cylinder,
                rightEdge, rightPipe, path.RightFlux, out rightTrace);
            stableTime = Math.Min(stableTime,
                path.Mesh.Rates(tube, rate, path.LeftFlux, path.RightFlux, out double pathWallForce, out double pathWallHeat));
            supportReactionForce -= pathWallForce;
            wallHeat += pathWallHeat;
            double mass = 0;
            for (int i = 0; i < gas.SpeciesCount; i++) mass += path.RightFlux[i];
            double marker = path.RightFlux[gas.Tag];
            if (path.Definition.Jet is { } jet)
            {
                double? density = null, speed = null;
                if (rightTrace is { } throat && mass != 0)
                {
                    var species = path.RightFlux.AsSpan(0, gas.SpeciesCount);
                    for (int i = 0; i < gas.SpeciesCount; i++) jetComposition[i] = species[i] / mass;
                    double gasConstant = SpeciesThermodynamics.GasConstant(jetComposition);
                    density = throat.ThroatPressurePa / (gasConstant * throat.ThroatTemperatureK);
                    double gamma = SpeciesThermodynamics.Gamma(jetComposition, throat.ThroatTemperatureK);
                    speed = Math.CopySign(Math.Abs(throat.ThroatMach) *
                        Math.Sqrt(gamma * gasConstant * throat.ThroatTemperatureK), mass);
                }
                path.JetSample = new(jet, rightGeometric, path.RightEffectiveAreaM2, mass, marker,
                    path.RightFlux[gas.Energy], rightTrace?.ThroatPressurePa, rightTrace?.ThroatTemperatureK,
                    density, speed, speed is double u ? jet.Direction.Scale(Math.Abs(mass) * u) : null,
                    cylinder.Pressure, rightPipe.Pressure)
                { SpeciesKgPerS = path.RightFlux.AsSpan(0, gas.SpeciesCount).ToArray() };
            }
            cylinderFacePackets[pathIndex] = new(path.Definition.Jet?.Id ?? $"transfer-{pathIndex + 1}",
                path.RightFlux, mass, marker, path.RightFlux[gas.Energy], cylinder.Pressure,
                rightTrace?.ThroatTemperatureK, rightGeometric, path.JetSample);
            if (mass > 0)
            {
                deliveredFresh += marker;
                for (int i = 0; i < incomingCylinderSource.Length; i++)
                    incomingCylinderSource[i] += path.RightFlux[i];
                double fraction = marker / mass;
                for (int i = 0; i < gas.SpeciesCount; i++)
                    deliveredFreshSpecies[i] += path.RightFlux[i] * fraction;
            }
            else if (mass < 0) returnedFresh -= marker;
            for (int i = 0; i < gas.Size; i++)
            {
                // The crankcase is outside the left face, the cylinder outside the right.
                caseSource[i] -= path.LeftFlux[i];
                cylinderSource[i] += path.RightFlux[i];
            }
        }
        LastMapDiagnostics = mapDiagnostics;
        return stableTime;
    }

    internal IReadOnlyList<TransferJetSample>? ObserveJets() =>
        paths.Any(path => path.JetSample is not null)
            ? paths.Select(path => path.JetSample).OfType<TransferJetSample>().ToArray()
            : null;

    internal IReadOnlyList<TransferFaceArea> ObserveAreas() =>
        paths.Select((path,i) => new TransferFaceArea(i + 1, path.LeftEffectiveAreaM2, path.RightEffectiveAreaM2)).ToArray();

    internal IReadOnlyList<TransferPressureProfile> ObservePressure(ReadOnlySpan<double> state)
    {
        var result = new TransferPressureProfile[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            result[i] = new(i + 1, path.Mesh.Dx, path.Mesh.ObservePressure(tube));
        }
        return result;
    }

    internal IReadOnlyList<TransferBranchSample> ObserveBranches(ReadOnlySpan<double> state)
    {
        var result = new TransferBranchSample[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            double? wall = null;
            if (path.Mesh.Size > path.Mesh.GasSize)
            {
                var temperatures = state.Slice(path.Offset - paths[0].Offset + path.Mesh.GasSize, path.Mesh.Cells);
                double sum = 0;
                foreach (double temperature in temperatures) sum += temperature;
                wall = sum / temperatures.Length;
            }
            result[i] = new(path.LeftPressurePa, path.RightPressurePa,
                SpeciesThermodynamics.TotalMass(path.LeftFlux.AsSpan(0, gas.SpeciesCount)),
                SpeciesThermodynamics.TotalMass(path.RightFlux.AsSpan(0, gas.SpeciesCount)),
                path.LeftFlux[gas.Tag], path.RightFlux[gas.Tag], wall);
        }
        return result;
    }

    internal void Validate(ReadOnlySpan<double> state)
    {
        foreach (var path in paths)
        {
            var tube = state.Slice(path.Offset - paths[0].Offset, path.Mesh.Size);
            for (int i = 0; i < path.Mesh.GasSize; i += gas.Size) gas.ValidateMixture(tube.Slice(i, gas.Size));
            path.Mesh.ValidateWall(tube);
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
            energy += path.Mesh.StoredWallEnergy(tube);
        }
    }
}
