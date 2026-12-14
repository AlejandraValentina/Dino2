using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

internal sealed class TwoStrokeDuct(DuctMesh mesh, GasEquation gas, double[] ghost, GasState reservoir,
    ExteriorBoundary boundaryMode, TwoStrokeProfile? profile, double reedWorkLength = 0,
    bool requireMapCertificate = false, ReactiveRadiationBoundary? radiation = null, ExteriorBoundary? mouthBoundary = null,
    double? entranceAreaRatio = null, RadialMouth? radial = null)
{
    internal int Size => mesh.Size + ExteriorSize;
    internal int GasSize => mesh.GasSize;
    internal int PipeSize => mesh.Size;
    internal int ExteriorSize => radial?.Size ?? 0;
    internal int ExteriorCells => radial?.Cells ?? 0;
    internal double ExteriorVolume(int cell) => radial!.Volume(cell);
    internal bool IsWallState(int index) => index >= GasSize && index < PipeSize;
    internal int GasField(int index) => (index < PipeSize ? index : index - PipeSize) % gas.Size;
    internal double StoredWallEnergy(ReadOnlySpan<double> tube) => mesh.StoredWallEnergy(tube);
    internal int Cells => mesh.Cells;
    internal double StepM => mesh.Dx;
    internal float[] ObservePressure(ReadOnlySpan<double> tube, bool reverse) => mesh.ObservePressure(tube, reverse);

    internal double? MeanWallTemperature(ReadOnlySpan<double> tube)
    {
        if (PipeSize == GasSize) return null;
        double sum = 0;
        foreach (double temperature in tube.Slice(GasSize, Cells)) sum += temperature;
        return sum / Cells;
    }

    private bool RequireMapCertificate { get; } = requireMapCertificate;
    internal ReactiveRadiationBoundary? Radiation { get; } = radiation;
    internal double Volume(int cell) => mesh.Volume(cell);
    internal (double Advective, double Acoustic) CourantNumbers(ReadOnlySpan<double> tube, double dt) =>
        mesh.CourantNumbers(tube[..GasSize], dt);
    internal void Validate(ReadOnlySpan<double> tube)
    {
        for (int i = 0; i < mesh.GasSize; i += gas.Size)
            gas.ValidateMixture(tube.Slice(i, gas.Size));
        mesh.ValidateWall(tube);
        for (int i = PipeSize; i < Size; i += gas.Size)
            gas.ValidateMixture(tube.Slice(i, gas.Size));
    }

    internal void Initialize(Span<double> values)
    {
        for (int cell = 0; cell < mesh.Cells; cell++)
            ghost.CopyTo(values.Slice(cell * gas.Size, gas.Size));
        mesh.InitializeWall(values);
        for (int i = PipeSize; i < Size; i += gas.Size)
            ghost.CopyTo(values.Slice(i, gas.Size));
    }

    internal static TwoStrokeDuct Intake(TwoStrokeConfiguration c, GasEquation gas, double[] fractions, TwoStrokeProfile? profile) =>
        Create(new(c.IntakeDuct, gas, c.Numerics.Scheme, boundedPassiveTag: true, dynamicWall: true), gas, fractions,
            c.Intake.PressurePa, c.Intake.TemperatureK, 1, c.Numerics.Exterior, profile, c.ReedWorkLengthM,
            c.Numerics.CdPolicy == CdMapPolicy.Certified, mouthBoundary: c.Numerics.IntakeMouth,
            entranceAreaRatio: c.Numerics.IntakeEntranceAreaRatio, radial: c.Numerics.IntakeRadialMouth);

    internal static TwoStrokeDuct Exhaust(TwoStrokeConfiguration c, GasEquation gas, TwoStrokeProfile? profile)
        => Create(ExpansionMesh(c.Expansion, gas, c.Numerics.Scheme, dynamicWall: true), gas, TailMixture(c), c.Tail.PressurePa,
            c.Tail.TemperatureK, 0, c.Numerics.Exterior, profile,
            requireMapCertificate: c.Numerics.CdPolicy == CdMapPolicy.Certified,
            radiating: c.Numerics.RadiatingExhaust, radiationFlanged: c.Numerics.RadiationFlanged,
            mouthBoundary: c.Numerics.ExhaustMouth, entranceAreaRatio: c.Numerics.ExhaustEntranceAreaRatio,
            radial: c.Numerics.ExhaustRadialMouth);

    internal static TwoStrokeDuct Primary(TwoStrokeConfiguration c, DuctGeometry primary, GasEquation gas) =>
        Create(new(primary, gas, c.Numerics.Scheme, boundedPassiveTag: true, dynamicWall: true), gas, TailMixture(c),
            c.Tail.PressurePa, c.Tail.TemperatureK, 0, c.Numerics.Exterior, null,
            requireMapCertificate: c.Numerics.CdPolicy == CdMapPolicy.Certified);

    internal static DuctMesh ExpansionMesh(ExpansionChamber e, GasEquation gas, DuctScheme scheme, bool dynamicWall = false) =>
        new(new DuctGeometry(e.LengthM, e.StingerDiameterM, e.InletDiameterM, e.Cells) { Wall = e.Wall }, gas,
            scheme, e.DiameterFromTail, e.MeshKnots(), boundedPassiveTag: true, dynamicWall: dynamicWall, restriction: e.Restriction);

    internal static double[] TailMixture(TwoStrokeConfiguration c)
    {
        var air = SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio);
        double fraction = 1 - air[0];
        return [0, air[1] / fraction, air[2] / fraction, 0, 0, 0, 0];
    }

    private static TwoStrokeDuct Create(DuctMesh mesh, GasEquation gas, double[] fractions, double p, double t, double tag,
        ExteriorBoundary boundaryMode, TwoStrokeProfile? profile, double reedWorkLength = 0,
        bool requireMapCertificate = false, bool radiating = false, bool radiationFlanged = false,
        ExteriorBoundary? mouthBoundary = null, double? entranceAreaRatio = null, RadialMouthOptions? radial = null)
    {
        var ghost = new double[gas.Size];
        var boundary = gas.Encode(ghost, fractions, p, t, 0, tag);
        ReactiveRadiationBoundary? radiationBoundary = radiating ? new(gas, mesh.ReservoirArea, fractions, p, t,
            boundary.Density, boundary.SoundSpeed, radiationFlanged) : null;
        return new(mesh, gas, ghost, boundary, boundaryMode, profile, reedWorkLength, requireMapCertificate, radiationBoundary,
            mouthBoundary, entranceAreaRatio, radial is null ? null : new(gas, mesh.ReservoirArea, radial));
    }

    // Positive flux enters the engine. The single port flux is also the duct right boundary.
    internal double Rates(ReadOnlySpan<double> tube, Span<double> rate, GasState plenum,
        ReadOnlySpan<double> donor, double portArea, Reed? reed, Span<double> outer, Span<double> inner,
        out double facePressure, out double wallHeat, out PortTrace? dischargeTrace,
        DuctBoundary? exterior = null, double dynamicReedLiftM = double.NaN,
        double dynamicReedVelocityMps = double.NaN, PistonPort? mappedPort = null,
        double pistonTravelM = double.NaN, Reed? mappedReed = null) =>
        Rates(tube, rate, plenum, donor, portArea, reed, outer, inner, out facePressure, out wallHeat,
            out _, 0, out _, out _, out _, out dischargeTrace, out _, exterior, dynamicReedLiftM, dynamicReedVelocityMps, mappedPort,
            pistonTravelM, mappedReed);

    internal double Rates(ReadOnlySpan<double> tube, Span<double> rate, GasState plenum,
        ReadOnlySpan<double> donor, double portArea, Reed? reed, Span<double> outer, Span<double> inner, out double facePressure,
        out double wallHeat, out double supportReactionForce, double radiationState,
        out double radiationStateRate, out double radiatedPower, out double acousticPowerOut, out PortTrace? dischargeTrace,
        DuctBoundary? exterior = null, double dynamicReedLiftM = double.NaN,
        double dynamicReedVelocityMps = double.NaN, PistonPort? mappedPort = null,
        double pistonTravelM = double.NaN, Reed? mappedReed = null) =>
        Rates(tube, rate, plenum, donor, portArea, reed, outer, inner, out facePressure, out wallHeat,
            out supportReactionForce, radiationState, out radiationStateRate, out radiatedPower, out acousticPowerOut,
            out dischargeTrace, out _, exterior, dynamicReedLiftM, dynamicReedVelocityMps, mappedPort, pistonTravelM, mappedReed);

    internal double Rates(ReadOnlySpan<double> tube, Span<double> rate, GasState plenum,
        ReadOnlySpan<double> donor, double portArea, Reed? reed, Span<double> outer, Span<double> inner, out double facePressure,
        out double wallHeat, out double supportReactionForce, double radiationState,
        out double radiationStateRate, out double radiatedPower, out double acousticPowerOut, out PortTrace? dischargeTrace,
        out double? effectiveAperture,
        DuctBoundary? exterior = null, double dynamicReedLiftM = double.NaN,
        double dynamicReedVelocityMps = double.NaN, PistonPort? mappedPort = null,
        double pistonTravelM = double.NaN, Reed? mappedReed = null, double forwardCd = 1, double reverseCd = 1)
    {
        dischargeTrace = null;
        effectiveAperture = 0;
        radiationStateRate = radiatedPower = acousticPowerOut = 0;
        Span<double> face = stackalloc double[gas.Size];
        Span<double> mouthFlux = stackalloc double[gas.Size];
        double exteriorDt = double.PositiveInfinity, exteriorSupport = 0;
        long start = profile is null ? 0 : TwoStrokeProfile.Timestamp();
        mesh.Prepare(tube);
        if (profile is not null)
        {
            long now = TwoStrokeProfile.Timestamp();
            profile.DuctPreparation += now - start;
            start = now;
        }
        var left = mesh.BoundaryState(tube, false, face);
        if (radial is not null)
            exteriorDt = radial.Rates(tube.Slice(PipeSize, ExteriorSize), rate.Slice(PipeSize, ExteriorSize),
                face, left, ghost, reservoir, outer, mouthFlux, out exteriorSupport);
        else if (Radiation is not null)
        {
            var acoustic = Radiation.Flux(face, left, outer, radiationState);
            radiationStateRate = acoustic.StateRateM3PerS2;
            radiatedPower = acoustic.RadiatedPowerW;
            acousticPowerOut = acoustic.AcousticPowerOutW;
        }
        else if (exterior is null)
            ReservoirBoundary.Flux(gas, mouthBoundary ?? boundaryMode, ghost, reservoir, face, left, outer,
                entranceAreaRatio: entranceAreaRatio);
        else
            exterior.ToRunner(gas, face, left, outer);
        if (radial is null)
        {
            for (int i = 0; i < outer.Length; i++) outer[i] *= mesh.ReservoirArea;
            outer.CopyTo(mouthFlux);
        }

        var right = mesh.BoundaryState(tube, true, face);
        double wall = gas.WallPressure(right, true);
        if (boundaryMode != ExteriorBoundary.PressureReservoir) wall = Math.Max(1, wall);
        bool dynamicReedActive = reed is not null && double.IsFinite(dynamicReedLiftM);
        double limit = plenum.Pressure + (reed?.OpeningPressurePa ?? 0);
        double instantaneousAperture = reed is null ? portArea : dynamicReedActive
            ? mappedReed is null ? reed.DynamicArea(dynamicReedLiftM) : reed.GeometricDynamicArea(dynamicReedLiftM)
            : mappedReed is null ? reed.EffectiveArea(wall - plenum.Pressure) : reed.GeometricEffectiveArea(wall - plenum.Pressure);
        inner.Clear();
        if (boundaryMode == ExteriorBoundary.PressureReservoir)
        {
            bool dynamicReed = dynamicReedActive;
            double reedArea = reed is null ? portArea : dynamicReed
                ? mappedReed is null ? reed.DynamicArea(dynamicReedLiftM) : reed.GeometricDynamicArea(dynamicReedLiftM)
                : mappedReed is null ? reed.EffectiveArea(wall - plenum.Pressure) : reed.GeometricEffectiveArea(wall - plenum.Pressure);
            double aperture = Math.Min(mesh.ValveArea, reedArea);
            if (mappedReed is not null)
            {
                var forwardMap = mappedReed.DischargeMap;
                var reverseMap = mappedReed.ReverseDischargeMap;
                double geometric = dynamicReed
                    ? mappedReed.GeometricDynamicArea(dynamicReedLiftM)
                    : mappedReed.GeometricEffectiveArea(wall - plenum.Pressure);
                facePressure = geometric <= 0
                    ? PortBoundary.Flux(gas, mesh.ValveArea, 0, donor, plenum, face, right, inner)
                    : PortBoundary.MappedFlux(gas, mesh.ValveArea, Math.Min(mesh.ValveArea, geometric), geometric,
                        geometric / mappedReed.ThroatM2, "reed_open_area", "ports-v4-equivalent-capacity-v1",
                        forwardMap, reverseMap, false, donor, plenum, face, right, inner, out dischargeTrace,
                        RequireMapCertificate);
                effectiveAperture = geometric <= 0 ? 0 : dischargeTrace?.MapEffectiveAreaM2;
            }
            else if (mappedPort is not null)
            {
                double geometric = mappedPort.GeometricArea(pistonTravelM);
                double opening = mappedPort.OpeningFraction(pistonTravelM);
                if (mappedPort.BlairCdaMap is not null || mappedPort.BlairCdaReverseMap is not null)
                {
                    facePressure = PortBoundary.BlairCdaFlux(gas, mesh.ValveArea,
                        Math.Min(mesh.ValveArea, geometric), geometric, mappedPort.Cd,
                        mappedPort.BlairCdaMap, mappedPort.BlairCdaReverseMap, true,
                        donor, plenum, face, right, inner, out dischargeTrace);
                    effectiveAperture = dischargeTrace?.MapEffectiveAreaM2;
                }
                else
                {
                    var forwardMap = mappedPort.DischargeMap;
                    var reverseMap = mappedPort.ReverseDischargeMap;
                    facePressure = geometric <= 0
                        ? PortBoundary.Flux(gas, mesh.ValveArea, 0, donor, plenum, face, right, inner)
                        : PortBoundary.MappedFlux(gas, mesh.ValveArea, Math.Min(mesh.ValveArea, geometric), geometric,
                            opening, "port_open_area", "ports-v4-equivalent-capacity-v1", forwardMap, reverseMap, true,
                            donor, plenum, face, right, inner, out dischargeTrace,
                            RequireMapCertificate);
                }
                effectiveAperture = geometric <= 0 ? 0 : dischargeTrace?.MapEffectiveAreaM2;
            }
            else
            {
                effectiveAperture = aperture;
                if (forwardCd != 1 || reverseCd != 1)
                {
                    facePressure = PortBoundary.DirectionalFlux(gas, mesh.ValveArea, aperture, donor, plenum,
                        face, right, inner, forwardCd, reverseCd, out var direction);
                    effectiveAperture = aperture * (direction?.FlowFromReservoir == true ? reverseCd : forwardCd);
                }
                else facePressure = reed is null
                    ? PortBoundary.Flux(gas, mesh.ValveArea, aperture, donor, plenum, face, right, inner)
                    : dynamicReed
                        ? PortBoundary.Flux(gas, mesh.ValveArea, aperture, donor, plenum, face, right, inner)
                        : PortBoundary.OneWayFlux(gas, mesh.ValveArea, aperture, donor, plenum, face, right, inner);
            }
        }
        else if (reed is not null && !dynamicReedActive ? wall <= limit : instantaneousAperture <= 0)
        {
            facePressure = wall;
            inner[gas.Momentum] = wall * mesh.ValveArea;
        }
        else
        {
            double low = Math.Min(wall, limit), high = Math.Max(wall, limit);
            double impedance = mesh.ValveArea / right.SoundSpeed;
            for (int iteration = 0; iteration < 20; iteration++)
            {
                double p = (low + high) * .5;
                double area = Math.Min(mesh.ValveArea, reed is null ? portArea : dynamicReedActive
                    ? reed.DynamicArea(dynamicReedLiftM) : reed.EffectiveArea(p - plenum.Pressure));
                double flow = ReactiveCylinder.Nozzle(area, p, right.Temperature, right.GasConstant, right.Gamma,
                    plenum.Pressure, plenum.Temperature, plenum.GasConstant, plenum.Gamma);
                if (impedance * (wall - p) > flow) low = p;
                else high = p;
            }
            facePressure = (low + high) * .5;
            double effectiveArea = Math.Min(mesh.ValveArea, reed is null ? portArea : dynamicReedActive
                ? reed.DynamicArea(dynamicReedLiftM) : reed.EffectiveArea(facePressure - plenum.Pressure));
            effectiveAperture = effectiveArea;
            double mass = ReactiveCylinder.Nozzle(effectiveArea, facePressure, right.Temperature, right.GasConstant, right.Gamma,
                plenum.Pressure, plenum.Temperature, plenum.GasConstant, plenum.Gamma);
            var source = mass >= 0 ? right : plenum;
            var values = mass >= 0 ? face : donor;
            for (int i = 0; i < gas.SpeciesCount; i++) inner[i] = mass * values[i] / source.Density;
            inner[gas.Energy] = mass * (source.Energy + source.Pressure) / source.Density;
            inner[gas.Tag] = mass * values[gas.Tag] / source.Density;
            inner[gas.Momentum] = facePressure * mesh.ValveArea + mass * mass / (right.Density * mesh.ValveArea);
        }

        if (profile is not null)
        {
            long now = TwoStrokeProfile.Timestamp();
            profile.InterfaceFlux += now - start;
            start = now;
        }
        double dt = mesh.Rates(tube[..PipeSize], rate[..PipeSize], mouthFlux, inner, out double wallForce, out wallHeat);
        supportReactionForce = -wallForce - exteriorSupport;
        if (dynamicReedActive && reed?.DynamicLeaf is { } leaf)
        {
            // A moving leaf performs pressure work on the intake-side control volume.
            // The crankcase receives its own p dV term in TwoStrokeSimulator.
            mesh.AddValvePower(rate, -facePressure * leaf.TotalPressureAreaM2 * dynamicReedVelocityMps,
                reedWorkLength);
        }
        if (profile is not null) profile.DuctBalance += TwoStrokeProfile.Timestamp() - start;
        return Math.Min(exteriorDt, Radiation is null ? dt : Math.Min(dt, Radiation.TimeConstant));
    }
}
