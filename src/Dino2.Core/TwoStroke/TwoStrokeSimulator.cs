using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using System.Text.Json;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    private const int N = SpeciesThermodynamics.ExtendedCount, Width = N + 3;
    private const int Old = N, Uc = 2 * N, Case = Uc + 1, Uk = Case + N, CaseTag = Uk + 1;
    private const int Wc = CaseTag + 1, Wk = Wc + 1, Q = Wk + 1, FuelIn = Q + 1;
    private const int Delivered = FuelIn + 1, TransferReturn = Delivered + 1, ExhaustReturn = TransferReturn + 1;
    private const int Short = ExhaustReturn + 1, OuterH = Short + 1, OuterTag = OuterH + 1, Outer = OuterTag + 1,
        DuctHeat = Outer + N, IntakeOffset = DuctHeat + 1;

    private readonly TwoStrokeConfiguration c;
    private readonly TwoStrokeProfile? profile;
    private readonly GasEquation gas = new(N);
    private readonly TwoStrokeDuct inlet, outlet;
    private readonly double[] freshMixture;
    private readonly double[]? partialReaction;
    private readonly string[] cdFaceNames;
    internal bool HasRadiatingExhaust { get; }
    private const int CdExposureScopeWidth = 5;
    private int CdExposureOffset => RadiationStateIndex + (HasRadiatingExhaust ? 4 : 0);
    private readonly int rpm, outletOffset, dimension;
    private readonly int transferOffset;
    private readonly TransferDuctMeshSet? transferDucts;
    // Escape avanzado 1.3: ramas 1D + colector bien mezclado entre transfers y lámina.
    private readonly PistonPort exhaustPort;
    private readonly ExhaustBranchMeshSet? exhaustBranches;
    private readonly int exhaustBranchOffset;
    private readonly int headerOffset;
    private readonly int headerSize;
    private readonly IReadOnlyList<PistonPort> exhaustPathPorts = [];
    private readonly IReadOnlyList<string> exhaustPathIds = [];
    private readonly int[] exhaustPathBranchIndex = [];
    private readonly double[] exhaustPathMassScratch = [];
    private readonly int knockIndex = -1;
    private readonly int boostAccumulatorIndex = -1;
    private double activeWiebeExponent;
    private TwoStrokeWiebe activeWiebe = new(6.908, true);
    private double knockSocP, knockSocT = 1, knockGammaU = 1.35;
    private int ReedLiftIndex => headerOffset + headerSize;
    private int ReedVelocityIndex => ReedLiftIndex + 1;
    private int ReedDissipationIndex => ReedVelocityIndex + 1;
    private int ReedImpactDissipationIndex => ReedDissipationIndex + 1;
    private int ReedEnergyCorrectionIndex => ReedImpactDissipationIndex + 1;
    private int ReedEnergySignedCorrectionIndex => ReedEnergyCorrectionIndex + 1;
    private int ReedSeatImpulseIndex => ReedEnergySignedCorrectionIndex + 1;
    private int ReedStopImpulseIndex => ReedSeatImpulseIndex + 1;
    private int JetOffset => ReedLiftIndex + (c.Reed.DynamicLeaf is null ? 0 : 8);
    private int JetEnergyIndex => JetOffset + 2 * N;
    private readonly Blair1990Scavenging.Parameters? blairParameters;
    private readonly TwoStrokeBlairProfile? customBlairProfile;
    private bool HasScavengingZones => c.Scavenging is not null || c.UsesBlairScavenging;
    private int BlairProgressIndex => JetEnergyIndex + 1;
    private int RadiationStateIndex => JetOffset + (HasScavengingZones ? 2 * N + 1 : 0) +
        (c.UsesBlairScavenging ? 1 : 0);
    private int RadiationEnergyIndex => RadiationStateIndex + 1;
    private int RadiationFluxEnergyIndex => RadiationStateIndex + 2;
    private int RadiationCorrectionIndex => RadiationStateIndex + 3;
    private readonly double dps, clearance, pistonArea, meanSpeed, open, close, soc, nominalDuration;
    private double duration;
    private readonly double[] events;
    private double burnFuel;
    private double burnSeedHeatPerKg = SpeciesThermodynamics.LowerHeatingValue;
    private bool burning;
    private readonly bool observeVisuals;
    private readonly bool observeNumericalAudit;
    private bool captureNumericalAudit;
    private int numericalEvaluateCalls;
    private int zoneNegativeReadCount, acceptedZoneProjectionCount;
    private double zoneNegativeMassReadSumKg, zoneMaximumNegativeReadKg;
    private double acceptedZoneProjectedMassKg, maximumAcceptedZoneProjectionKg, projectedFreshMarkerKg;
    private readonly double[] projectedZoneSpeciesKg = new double[N];

    private TwoStrokeSimulator(TwoStrokeConfiguration configuration, int rpm, TwoStrokeProfile? profile = null,
        DuctGeometry? exhaustPrimary = null, bool observeVisuals = false, bool observeNumericalAudit = false)
    {
        c = configuration;
        customBlairProfile = c.ScavengingReference is { Model: not ScavengingReferenceModel.PerfectMixing } reference
            ? reference.BuildProfile() :
            (c.Blair1990Scavenging == Blair1990ScavengingProfile.Yamaha14
                ? TwoStrokeBlairProfile.Yamaha14 : c.CustomBlairProfile);
        blairParameters = c.Blair1990Scavenging switch
        {
            Blair1990ScavengingProfile.Scre => Blair1990Scavenging.Scre,
            Blair1990ScavengingProfile.Yamaha6 => Blair1990Scavenging.Yamaha6,
            _ => null
        };
        this.observeVisuals = observeVisuals;
        this.observeNumericalAudit = observeNumericalAudit;
        this.profile = profile;
        this.rpm = rpm;
        HasRadiatingExhaust = c.Numerics.RadiatingExhaust && exhaustPrimary is null;
        cdFaceNames = MapFaceNames(c);
        dps = 6 * rpm;
        meanSpeed = 2 * c.Geometry.StrokeM * rpm / 60;
        clearance = TwoStrokeGeometry.Clearance(c.Geometry);
        pistonArea = c.Geometry.DisplacementM3 / c.Geometry.StrokeM;
        exhaustPort = c.EffectiveExhaustPort(rpm);
        open = c.FirstExhaustOpening(rpm);
        close = 360 - open;
        soc = 360 - c.Combustion.AdvanceDeg + dps * c.Combustion.DelayS;
        nominalDuration = c.Combustion.CrankDuration(rpm);
        duration = nominalDuration;
        freshMixture = c.DryMotoring ? TwoStrokeDuct.TailMixture(c)
            : Extended(SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio));
        if (c.Combustion.PartialOxidation is { } partial)
        {
            freshMixture = RestrictedOxidation.IntakeMixture(c.Combustion.AirFuelRatio, partial);
            partialReaction = new double[N];
        }
        inlet = TwoStrokeDuct.Intake(c, gas, freshMixture, profile);
        outlet = exhaustPrimary is null ? TwoStrokeDuct.Exhaust(c, gas, profile) : TwoStrokeDuct.Primary(c, exhaustPrimary, gas);
        outletOffset = IntakeOffset + inlet.Size;
        transferOffset = outletOffset + outlet.Size;
        transferDucts = c.IndependentTransfers is null ? null :
            new TransferDuctMeshSet(c.IndependentTransfers, gas, c.Numerics.Scheme, transferOffset, c.Geometry, c.Transfer,
                c.Numerics.CdPolicy == CdMapPolicy.Certified);
        exhaustBranchOffset = transferOffset + (transferDucts?.Size ?? 0);
        if (c.AdvancedExhaust is { } advanced)
        {
            var ports = new List<PistonPort> { exhaustPort };
            var ids = new List<string> { "principal" };
            var branchIndex = new List<int> { -1 };
            var branchDefs = new List<(string, PistonPort, DuctGeometry)>();
            if (advanced.MainBranchDuct is { } mainDuct)
            {
                branchIndex[0] = 0;
                branchDefs.Add(("principal", exhaustPort, mainDuct));
            }
            foreach (var aux in advanced.Auxiliary.OrderBy(aux => aux.Id, StringComparer.Ordinal))
            {
                var port = c.Powervalve is { AppliesToAuxiliary: true } valve ? valve.ApplyTo(aux.Port, rpm) : aux.Port;
                ids.Add(aux.Id);
                ports.Add(port);
                if (aux.BranchDuct is { } duct)
                {
                    branchIndex.Add(branchDefs.Count);
                    branchDefs.Add((aux.Id, port, duct));
                }
                else branchIndex.Add(-1);
            }
            exhaustPathPorts = ports;
            exhaustPathIds = ids;
            exhaustPathBranchIndex = branchIndex.ToArray();
            exhaustPathMassScratch = new double[ports.Count];
            if (branchDefs.Count > 0)
                exhaustBranches = new(branchDefs, gas, c.Numerics.Scheme, c.Numerics.CdPolicy == CdMapPolicy.Certified);
            headerSize = Width + ports.Count;
        }
        headerOffset = exhaustBranchOffset + (exhaustBranches?.Size ?? 0);
        int appendedStates = CdExposureOffset + cdFaceNames.Length * 2 * CdExposureScopeWidth;
        knockIndex = c.Knock is null ? -1 : appendedStates++;
        boostAccumulatorIndex = c.BoostPorts is { Count: > 0 } ? appendedStates++ : -1;
        dimension = appendedStates;
        activeWiebeExponent = c.Combustion.WiebeExponent;
        activeWiebe = c.Combustion.Wiebe ?? new TwoStrokeWiebe(6.908, true);
        var breaks = new List<double> { open, close, soc, soc + duration, open + 360 };
        var eventPorts = new List<PistonPort> { exhaustPort, c.Transfer };
        eventPorts.AddRange(exhaustPathPorts.Skip(1));
        if (c.BoostPorts is { } boostPorts) eventPorts.AddRange(boostPorts.Select(b => b.Port));
        foreach (var port in eventPorts)
        {
            foreach (double roof in new[] { port.RoofM, port.RoofM + Math.Min(port.HeightM, port.ThroatM2 / port.WidthM) })
            {
                if (roof >= c.Geometry.StrokeM) continue;
                double angle = (port with { RoofM = roof }).Opening(c.Geometry);
                breaks.Add(angle);
                breaks.Add(360 - angle);
            }
        }
        if (c.IndependentTransfers is { } transferSet)
        {
            foreach (var path in transferSet.Paths)
            {
                AddFaceEvents(path.CrankcaseFace ?? c.Transfer, path.CrankcasePhaseDeg);
                AddFaceEvents(path.CylinderFace ?? c.Transfer, path.CylinderPhaseDeg);
            }
        }
        if (c.RotaryIntake is { } disk)
        {
            foreach (double edge in new[] { disk.OpensDeg, disk.OpensDeg + disk.WindowWidthDeg,
                disk.ClosesDeg - disk.WindowWidthDeg, disk.ClosesDeg, disk.OpensDeg + disk.DurationDeg / 2 })
                breaks.Add(open + RotaryIntake.Wrap(edge - open));
        }
        if (c.PistonIntake is { } piston)
        {
            // eventos de la falda: recorrido de corona = techo − falda (y techo+altura − falda)
            foreach (double roof in new[] { piston.Port.RoofM - piston.SkirtLengthM,
                         piston.Port.RoofM + piston.Port.HeightM - piston.SkirtLengthM })
            {
                if (roof < 0) { breaks.Add(open); continue; }
                if (roof >= c.Geometry.StrokeM) continue;
                double angle = (piston.Port with { RoofM = roof }).Opening(c.Geometry);
                breaks.Add(angle); breaks.Add(360 - angle);
            }
        }
        events = breaks.Distinct().Order().ToArray();

        void AddFaceEvents(PistonPort face, double phaseDeg)
        {
            var (opening,closing) = TwoStrokeConfiguration.TransferFaceWindow(c.Geometry,face,phaseDeg);
            foreach (double baseAngle in new[] { opening, closing })
                for (int turn = -2; turn <= 2; turn++)
                {
                    double eventAngle = baseAngle + 360 * turn;
                    if (eventAngle > open && eventAngle < open + 360) breaks.Add(eventAngle);
                }
        }
    }

    private static double[] Extended(double[] fractions) => [.. fractions, 0, 0];

    private static string[] MapFaceNames(TwoStrokeConfiguration configuration)
    {
        var names = new List<string>();
        if (configuration.Reed.DischargeMap is not null || configuration.Reed.ReverseDischargeMap is not null) names.Add("reed");
        if (configuration.Transfer.DischargeMap is not null || configuration.Transfer.ReverseDischargeMap is not null) names.Add("transfer");
        if (configuration.AdvancedExhaust is null &&
            (configuration.Exhaust.DischargeMap is not null || configuration.Exhaust.ReverseDischargeMap is not null ||
            configuration.Exhaust.BlairCdaMap is not null || configuration.Exhaust.BlairCdaReverseMap is not null)) names.Add("exhaust");
        if (configuration.IndependentTransfers is { } transfers)
            for (int i = 0; i < transfers.Paths.Count; i++)
            {
                var path = transfers.Paths[i];
                if (path.CrankcaseFace?.PortsV4DischargeMap is not null || path.CrankcaseFace?.PortsV4ReverseDischargeMap is not null)
                    names.Add($"transfer[{i + 1}].crankcase");
                if (path.CylinderFace?.PortsV4DischargeMap is not null || path.CylinderFace?.PortsV4ReverseDischargeMap is not null)
                    names.Add($"transfer[{i + 1}].cylinder");
            }
        return names.ToArray();
    }

    private IReadOnlyList<TwoStrokeCdExposure>? BuildCdExposure(ReadOnlySpan<double> state)
    {
        if (cdFaceNames.Length == 0) return null;
        var values = new TwoStrokeCdExposure[cdFaceNames.Length];
        for (int face = 0; face < cdFaceNames.Length; face++)
        {
            int lifetime = CdExposureOffset + face * 2 * CdExposureScopeWidth;
            int cycle = lifetime + CdExposureScopeWidth;
            double cycleDeficit = state[cycle], cycleFlow = state[cycle + 1], cycleSeconds = state[cycle + 2];
            double lifeDeficit = state[lifetime], lifeFlow = state[lifetime + 1], lifeSeconds = state[lifetime + 2];
            double cycleUnverified = state[cycle + 3], lifeUnverified = state[lifetime + 3];
            double preperiodSeconds = Math.Max(0, lifeSeconds - cycleSeconds);
            double preperiodPhaseMoment = state[lifetime + 4] - state[cycle + 4];
            values[face] = new(cdFaceNames[face], Math.Max(0, lifeDeficit - cycleDeficit), cycleDeficit,
                Math.Max(0, lifeFlow - cycleFlow), cycleFlow, preperiodSeconds, cycleSeconds,
                Math.Max(0, lifeUnverified - cycleUnverified), cycleUnverified,
                preperiodSeconds > 0 ? preperiodPhaseMoment / preperiodSeconds : 0,
                cycleSeconds > 0 ? state[cycle + 4] / cycleSeconds : 0);
        }
        return Array.AsReadOnly(values);
    }

    private void Initialize(Span<double> y) => Initialize(y, open);

    private void Initialize(Span<double> y, double angle)
    {
        Span<double> values = stackalloc double[Width];
        double volume = SliderCrank.At(c.Geometry, angle).VolumeM3;
        var initialMixture = c.DryMotoring ? freshMixture
            : partialReaction is not null ? RestrictedOxidation.ReservoirProducts(c.Combustion.AirFuelRatio)
            : Extended(SpeciesThermodynamics.ExhaustMixture(Math.Max(c.Combustion.AirFuelRatio, SpeciesThermodynamics.StoichiometricAfr)));
        gas.Encode(values, initialMixture, c.Tail.PressurePa,
            c.DryMotoring ? c.Tail.TemperatureK : Math.Max(500, c.Tail.TemperatureK), 0, 0);
        for (int i = 0; i < N; i++) y[Old + i] = values[i] * volume;
        y[Uc] = values[gas.Energy] * volume;
        volume = CrankcaseVolume(volume, angle);
        var charge = gas.Encode(values, freshMixture, c.Intake.PressurePa, c.Intake.TemperatureK, 0, 1);
        for (int i = 0; i < N; i++) y[Case + i] = values[i] * volume;
        y[Uk] = values[gas.Energy] * volume;
        y[CaseTag] = charge.Density * volume;
        inlet.Initialize(y.Slice(IntakeOffset, inlet.Size));
        outlet.Initialize(y.Slice(outletOffset, outlet.Size));
        transferDucts?.Initialize(y[transferOffset..], freshMixture, c.Intake.PressurePa, c.Intake.TemperatureK);
        if (exhaustBranches is not null)
            exhaustBranches.Initialize(y.Slice(exhaustBranchOffset, exhaustBranches.Size),
                TwoStrokeDuct.TailMixture(c), c.Tail.PressurePa, c.Tail.TemperatureK);
        if (c.AdvancedExhaust is { } advanced)
        {
            Span<double> headerValues = stackalloc double[Width];
            gas.Encode(headerValues, TwoStrokeDuct.TailMixture(c), c.Tail.PressurePa, c.Tail.TemperatureK, 0, 0);
            for (int i = 0; i < Width; i++) y[headerOffset + i] = headerValues[i] * advanced.JunctionVolumeM3;
            y[headerOffset + gas.Momentum] = 0;
        }
    }

    /// <summary>
    /// Optional shared-crankcase provider (1.4): receives this cylinder's local
    /// crank angle and returns the TOTAL instantaneous volume of the crankcase
    /// shared by several pistons, computed by the joint cycle from all piston
    /// contributions. Null (default) keeps the single-piston volume law.
    /// </summary>
    internal Func<double, double>? SharedCrankcaseVolumeProvider { get; set; }

    internal double[]? ExhaustBranchMasses(ReadOnlySpan<double> state) => c.AdvancedExhaust is null
        ? null
        : state.Slice(headerOffset + Width, exhaustPathPorts.Count).ToArray();

    private double CrankcaseVolume(double cylinderVolume, double angle) =>
        SharedCrankcaseVolumeProvider is { } provider ? provider(angle) :
        c.CrankcaseMinimumM3 + c.Geometry.DisplacementM3 + clearance - cylinderVolume;

    private double ReactionRatio(int species) => partialReaction?[species] ?? SpeciesThermodynamics.ReactionMassRatio(species);

    private void CylinderComposition(double angle, ReadOnlySpan<double> y, double volume, Span<double> masses, out double temperature)
    {
        double progress = (angle - soc) / duration;
        double reacted = burning ? burnFuel * activeWiebe.Shape(progress, activeWiebeExponent) : 0;
        for (int i = 0; i < N; i++)
        {
            masses[i] = y[i] + y[Old + i] + reacted * ReactionRatio(i);
            if (masses[i] < -1e-13 || !double.IsFinite(masses[i]))
                throw new NumericalStateException("Masa parcial no física en el cilindro 2T.");
        }
        temperature = burning && c.Combustion.ProductEquilibrium
            ? ProductEquilibrium.Solve(masses, y[Uc], volume, masses)
            : SpeciesThermodynamics.Temperature(masses, y[Uc]);
    }

    private static double TransferPacketTemperature(ReadOnlySpan<double> speciesFlow, double totalEnthalpyW)
    {
        double massFlow = SpeciesThermodynamics.TotalMass(speciesFlow);
        if (!(massFlow > 0) || !double.IsFinite(massFlow + totalEnthalpyW))
            throw new ModelDomainException("Paquete de transfer sin masa positiva o con entalpía no finita.");
        double lo = 200, hi = 6000;
        for (int iteration = 0; iteration < 64; iteration++)
        {
            double mid = (lo + hi) * .5, enthalpy = 0;
            for (int i = 0; i < speciesFlow.Length; i++)
                enthalpy += speciesFlow[i] * SpeciesThermodynamics.H(i, mid);
            if (enthalpy < totalEnthalpyW) lo = mid; else hi = mid;
        }
        return (lo + hi) * .5;
    }

    private static double SumFractions(ReadOnlySpan<double> fractions)
    {
        double sum = 0;
        for (int i = 0; i < fractions.Length; i++) sum += fractions[i];
        return sum;
    }

    private double Evaluate(double angle, ReadOnlySpan<double> y, Span<double> rate, out TwoStrokeSample sample)
        => Evaluate(angle, y, rate, out sample, null, null, default, default);

    internal double Evaluate(double angle, ReadOnlySpan<double> y, Span<double> rate, out TwoStrokeSample sample,
        DuctBoundary? intakeBoundary, DuctBoundary? exhaustBoundary, Span<double> intakeRate, Span<double> exhaustRate,
        ReadOnlySpan<double> sharedCase = default, Span<double> sharedCaseRate = default)
    {
        bool commonCase = !sharedCase.IsEmpty;
        if (commonCase && (sharedCase.Length != Width || sharedCaseRate.Length != Width))
            throw new ArgumentException("El estado y las tasas del cárter común deben contener especies, energía y trazador.");
        if (captureNumericalAudit) numericalEvaluateCalls++;
        rate[..IntakeOffset].Clear();
        var piston = SliderCrank.At(c.Geometry, angle);
        double vc = piston.VolumeM3, vk = CrankcaseVolume(vc, angle);
        double travel = (vc - clearance) / pistonArea;
        Span<double> masses = stackalloc double[N], fractions = stackalloc double[N], outFractions = stackalloc double[N];
        long start = profile is null ? 0 : TwoStrokeProfile.Timestamp();
        CylinderComposition(angle, y, vc, masses, out double tc);
        if (profile is not null)
        {
            long now = TwoStrokeProfile.Timestamp();
            profile.CylinderThermo += now - start;
            profile.Evaluations++;
            start = now;
        }
        var crankcase = commonCase ? sharedCase[..N] : y.Slice(Case, N);
        double mc = SpeciesThermodynamics.TotalMass(masses), mk = SpeciesThermodynamics.TotalMass(crankcase);
        double crankcaseEnergy = commonCase ? sharedCase[gas.Energy] : y[Uk];
        double crankcaseTag = commonCase ? sharedCase[gas.Tag] : y[CaseTag];
        double tk = SpeciesThermodynamics.Temperature(crankcase, crankcaseEnergy, c.Intake.TemperatureK);
        if (profile is not null) profile.CrankcaseThermo += TwoStrokeProfile.Timestamp() - start;
        double rc = SpeciesThermodynamics.GasConstant(masses), rk = SpeciesThermodynamics.GasConstant(crankcase);
        double pc = mc * rc * tc / vc, pk = mk * rk * tk / vk;
        double fresh = SpeciesThermodynamics.TotalMass(y[..N]), fc = Fraction(fresh, mc), fk = Fraction(crankcaseTag, mk);
        bool zoned = HasScavengingZones && !burning && angle <= soc;
        bool blair = zoned && c.UsesBlairScavenging;
        EngineScavengingState zones = default;
        if (zoned)
        {
            zones = ReadScavengingState(y, vc);
            pc = zones.Closure.PressurePa;
            tc = zones.Bulk.MassKg > 0 ? zones.Closure.BulkTemperatureK : zones.Closure.JetTemperatureK;
        }
        double extracted = ExhaustFreshFraction(fc, c.FreshExtractionRatio);
        if (zoned) extracted = zones.Bulk.MassKg > 0 ? zones.Closure.BulkFreshFraction : zones.Closure.JetFreshFraction;
        double jetExhaustShare = blair && zones.Bulk.MassKg == 0 ? 1 :
            c.Scavenging is not null && zoned && zones.Closure.JetVolumeM3 > 0
            ? ExhaustJetShare(c.Scavenging!.ExhaustJetAccess, zones.Jet.MassKg, zones.Bulk.MassKg)
            : 0;
        for (int i = 0; i < N; i++)
        {
            fractions[i] = crankcase[i] / mk;
            outFractions[i] = zoned ? zones.Bulk.MassKg > 0
                    ? zones.Bulk.SpeciesKg[i] / zones.Bulk.MassKg
                    : zones.Jet.SpeciesKg[i] / zones.Jet.MassKg :
                fc <= 0 || fc >= 1 || c.FreshExtractionRatio == 1
                ? masses[i] / mc
                : extracted * y[i] / fresh + (1 - extracted) * y[Old + i] / (mc - fresh);
        }
        Span<double> caseDonor = stackalloc double[Width], cylinderDonor = stackalloc double[Width], transferDonor = stackalloc double[Width];
        var k = gas.EncodeFace(caseDonor, fractions, pk, tk, 0, fk);
        Span<double> cylinderFractions = stackalloc double[N];
        for (int i = 0; i < N; i++) cylinderFractions[i] = zoned ? outFractions[i] : masses[i] / mc;
        if (zoned && Math.Abs(SumFractions(cylinderFractions) - 1) > 1e-9)
            throw new ModelDomainException($"El donante zonal de transfer no está normalizado: suma={SumFractions(cylinderFractions):G17}, masa_bulk={zones.Bulk.MassKg:G17} kg.");
        var transferCylinder = gas.EncodeFace(transferDonor, cylinderFractions, pc, tc, 0, zoned ? extracted : fc);
        Span<double> reedFlux = stackalloc double[Width], exhaustFlux = stackalloc double[Width];
        Span<double> outerIntake = stackalloc double[Width], outerExhaust = stackalloc double[Width];
        bool mappedReed = c.Reed.DischargeMap is not null || c.Reed.ReverseDischargeMap is not null;
        if (mappedReed && c.Numerics.Exterior != ExteriorBoundary.PressureReservoir)
            throw new InvalidOperationException("El mapa Cd de láminas requiere la interfaz de presión ports-v4.");
        var disk = c.RotaryIntake;
        var pistonIntake = c.PistonIntake;
        double intakeArea = pistonIntake is not null
            ? pistonIntake.GeometricAreaM2(travel)
            : disk?.GeometricAreaM2(angle) ?? 0;
        double dtI = inlet.Rates(y.Slice(IntakeOffset, inlet.Size), rate.Slice(IntakeOffset, inlet.Size), k,
            caseDonor, intakeArea, disk is null && pistonIntake is null ? c.Reed : null, outerIntake, reedFlux, out double pReed, out double intakeHeat, out double intakeSupportReaction,
            0, out _, out _, out _, out var reedMapTrace, out double? reedArea, intakeBoundary,
            c.Reed.DynamicLeaf is null ? double.NaN : y[ReedLiftIndex],
            c.Reed.DynamicLeaf is null ? double.NaN : y[ReedVelocityIndex], mappedReed: mappedReed ? c.Reed : null,
            forwardCd: disk?.ForwardCd ?? pistonIntake?.Port.Cd ?? 1,
            reverseCd: disk?.ReverseCd ?? pistonIntake?.ReverseCd ?? 1);
        bool mappedExhaust = c.AdvancedExhaust is null &&
            (exhaustPort.DischargeMap is not null || exhaustPort.ReverseDischargeMap is not null ||
            exhaustPort.BlairCdaMap is not null || exhaustPort.BlairCdaReverseMap is not null);
        if (mappedExhaust && c.Numerics.Exterior != ExteriorBoundary.PressureReservoir)
            throw new InvalidOperationException("El mapa Cd del escape 2T requiere la interfaz de presión ports-v4.");
        double exhaustOpeningArea = mappedExhaust ? exhaustPort.GeometricArea(travel) : exhaustPort.Area(travel);
        Span<double> transferCaseSource = stackalloc double[Width], transferCylinderSource = stackalloc double[Width];
        Span<double> deliveredFreshSpecies = stackalloc double[N];
        Span<double> blairDisplacementPacket = stackalloc double[Width];
        Span<double> blairBypassSpecies = stackalloc double[N];
        Span<double> blairBypassFreshSpecies = stackalloc double[N];
        blairDisplacementPacket.Clear();
        blairBypassSpecies.Clear();
        blairBypassFreshSpecies.Clear();
        Span<double> incomingCylinderSource = stackalloc double[zoned ? Width : 0];
        double transferWallHeat = 0, transferSupportReaction = 0;
        double dtT = double.PositiveInfinity;
        double transfer;
        double transferTag;
        double transferH;
        bool aggregateTransferMapQueried = false;
        double? aggregateTransferMapCd = null;
        double aggregateTransferArea = 0;
        double deliveredFresh, returnedFresh;
        if (transferDucts is null)
        {
            bool transferForward = pk >= pc;
            double transferArea = c.Transfer.Area(travel, pk, pc, transferForward);
            aggregateTransferArea = transferArea;
            aggregateTransferMapQueried = (c.Transfer.DischargeMap is not null || c.Transfer.ReverseDischargeMap is not null) &&
                pk != pc && c.Transfer.GeometricArea(travel) > 0;
            if (aggregateTransferMapQueried) aggregateTransferMapCd = transferArea / c.Transfer.GeometricArea(travel);
            transfer = ReactiveCylinder.Nozzle(transferArea, pk, tk, rk, k.Gamma, pc, tc,
                blair ? transferCylinder.GasConstant : rc,
                blair ? transferCylinder.Gamma : SpeciesThermodynamics.Gamma(masses, tc));
            transferTag = transfer * (transfer >= 0 ? fk : blair ? extracted : fc);
            deliveredFresh = Math.Max(0, transferTag);
            returnedFresh = Math.Max(0, -transferTag);
            transferH = transfer * (transfer >= 0
                ? SpeciesThermodynamics.Enthalpy(crankcase, tk)
                : blair ? SpeciesThermodynamics.Enthalpy(zones.Bulk.MassKg > 0 ? zones.Bulk.SpeciesKg : zones.Jet.SpeciesKg, tc)
                : SpeciesThermodynamics.Enthalpy(masses, tc));
            transferCaseSource.Clear();
            transferCylinderSource.Clear();
            if (transfer > 0)
            {
                for (int i = 0; i < N; i++) transferCylinderSource[i] = transfer * fractions[i];
                transferCylinderSource[gas.Energy] = transferH;
                transferCylinderSource[gas.Tag] = transferTag;
            }
        }
        else
        {
            dtT = transferDucts.Rates(y[transferOffset..], rate[transferOffset..],
                angle, caseDonor, k, transferDonor, transferCylinder,
                transferCaseSource, transferCylinderSource, deliveredFreshSpecies, incomingCylinderSource, out deliveredFresh,
                out returnedFresh, out transferWallHeat, out transferSupportReaction);
            transfer = SpeciesThermodynamics.TotalMass(transferCylinderSource[..N]);
            transferTag = transferCylinderSource[gas.Tag];
            transferH = transferCylinderSource[gas.Energy];
        }
        // Boost ports 1.3: cara 0D cárter→cilindro en paralelo (paquete conservado).
        double boostMass = 0, boostH = 0, boostTag = 0;
        bool boostEnabled = c.BoostPorts is { Count: > 0 };
        Span<double> boostSpecies = stackalloc double[N];
        boostSpecies.Clear();
        if (c.BoostPorts is { Count: > 0 } boosts)
        {
            double boostArea = 0;
            foreach (var boost in boosts) boostArea += boost.Port.Area(travel, pk, pc, pk >= pc);
            boostMass = ReactiveCylinder.Nozzle(boostArea, pk, tk, rk, k.Gamma, pc, tc,
                blair ? transferCylinder.GasConstant : rc,
                blair ? transferCylinder.Gamma : SpeciesThermodynamics.Gamma(masses, tc));
            for (int i = 0; i < N; i++)
                boostSpecies[i] = boostMass * (boostMass >= 0 ? fractions[i] :
                    blair ? zones.Bulk.MassKg > 0 ? zones.Bulk.SpeciesKg[i] / zones.Bulk.MassKg :
                        zones.Jet.SpeciesKg[i] / zones.Jet.MassKg : masses[i] / mc);
            boostH = boostMass * (boostMass >= 0
                ? SpeciesThermodynamics.Enthalpy(crankcase, tk)
                : blair ? SpeciesThermodynamics.Enthalpy(zones.Bulk.MassKg > 0 ? zones.Bulk.SpeciesKg : zones.Jet.SpeciesKg, tc)
                : SpeciesThermodynamics.Enthalpy(masses, tc));
            boostTag = boostMass * (boostMass >= 0 ? fk : blair ? extracted : fc);
        }
        double progressRate = 0, displacementFraction = 0, requestedBypass = 0;
        double displacementIn = 0, signedTransferOut = 0, blairBypassEnthalpy = 0, blairBypassFresh = 0;
        if (blair)
        {
            double sr = y[BlairProgressIndex];
            double shortCircuitFraction;
            if (customBlairProfile is { } custom)
                (displacementFraction, shortCircuitFraction) = custom.Route(sr);
            else
            {
                var mechanism = Blair1990Scavenging.PlanIncrement(blairParameters!.Value, sr, 1);
                displacementFraction = mechanism.DisplacementFraction;
                shortCircuitFraction = mechanism.ShortCircuitFraction;
            }
            if (transferDucts is null)
            {
                if (transfer > 0)
                {
                    progressRate = transfer * rk * tk / (pc * c.Geometry.DisplacementM3);
                    requestedBypass = shortCircuitFraction * transfer;
                    displacementIn = displacementFraction * (transfer - requestedBypass);
                    double share = transfer > 0 ? displacementIn / transfer : 0;
                    for (int i = 0; i < Width; i++) blairDisplacementPacket[i] = transferCylinderSource[i] * share;
                    for (int i = 0; i < N; i++)
                    {
                        double marker = transferTag / transfer;
                        blairBypassSpecies[i] = transferCylinderSource[i] * shortCircuitFraction;
                        blairBypassFreshSpecies[i] = blairBypassSpecies[i] * marker;
                    }
                    blairBypassFresh = transferTag * shortCircuitFraction;
                    blairBypassEnthalpy = transferH * shortCircuitFraction;
                }
            }
            else
            {
                var routed = BlairTransferFaceRouting.Route(transferDucts.LastCylinderFacePackets,
                    N, gas.Energy, gas.Tag, displacementFraction, shortCircuitFraction);
                routed.BypassSpeciesKgPerS.AsSpan().CopyTo(blairBypassSpecies);
                routed.BypassFreshSpeciesKgPerS.AsSpan().CopyTo(blairBypassFreshSpecies);
                routed.DisplacementSpeciesKgPerS.AsSpan().CopyTo(blairDisplacementPacket);
                blairDisplacementPacket[gas.Energy] = routed.DisplacementEnthalpyW;
                blairDisplacementPacket[gas.Tag] = routed.DisplacementFreshKgPerS;
                requestedBypass = routed.BypassMassKgPerS;
                displacementIn = routed.DisplacementMassKgPerS;
                blairBypassFresh = routed.BypassFreshKgPerS;
                blairBypassEnthalpy = routed.BypassEnthalpyW;
                signedTransferOut = routed.ReverseMassKgPerS;
                foreach (var packet in transferDucts.LastCylinderFacePackets.OrderBy(packet => packet.Id, StringComparer.Ordinal))
                {
                    double packetMass = packet.MassFlowKgPerS;
                    if (!(packetMass > 0)) continue;
                    var flux = packet.Flux.Span;
                    double temperature = packet.ThroatTemperatureK is > 0 and var throat
                        ? throat : TransferPacketTemperature(flux[..N], packet.TotalEnthalpyW);
                    double gasConstant = SpeciesThermodynamics.GasConstant(flux[..N]);
                    progressRate += packetMass * gasConstant * temperature / (pc * c.Geometry.DisplacementM3);
                }
            }
            if (boostMass > 0)
            {
                double displacementShare = displacementFraction * (1 - shortCircuitFraction);
                progressRate += boostMass * rk * tk / (pc * c.Geometry.DisplacementM3);
                requestedBypass += shortCircuitFraction * boostMass;
                displacementIn += displacementShare * boostMass;
                for (int i = 0; i < N; i++)
                {
                    blairDisplacementPacket[i] += boostSpecies[i] * displacementShare;
                    blairBypassSpecies[i] += boostSpecies[i] * shortCircuitFraction;
                    blairBypassFreshSpecies[i] += boostSpecies[i] * shortCircuitFraction * fk;
                }
                blairDisplacementPacket[gas.Energy] += boostH * displacementShare;
                blairDisplacementPacket[gas.Tag] += boostTag * displacementShare;
                blairBypassEnthalpy += boostH * shortCircuitFraction;
                blairBypassFresh += boostTag * shortCircuitFraction;
            }
        }

        if (blair && zones.Closure.JetVolumeM3 > 0 && c.BlairExtraction is { } extraction)
        {
            double access = extraction.ByVolume ? 1 : 0;
            if (extraction.JetReach is { } reach && transferDucts is not null)
            {
                // JetReach multicara 1.3: acceso por chorro con la ley de penetración
                // de BlairJetReach, ponderado por el caudal de cada runner. El azimuth
                // del chorro se mide desde el centro del escape (convención del diseñador).
                double weighted = 0, weights = 0;
                var orderedPaths = c.IndependentTransfers!.Paths.OrderBy(p => p.Jet!.Id, StringComparer.Ordinal).ToArray();
                var packets = transferDucts.LastCylinderFacePackets;
                double exhaustMid = exhaustPort.RoofM + exhaustPort.HeightM / 2;
                double rhoBulk = zones.Closure.BulkVolumeM3 > 0
                    ? zones.Bulk.MassKg / zones.Closure.BulkVolumeM3
                    : zones.Jet.MassKg / zones.Closure.JetVolumeM3;
                double elapsed = Math.Max(0, angle - c.Transfer.Opening(c.Geometry)) / dps;
                for (int i = 0; i < packets.Count && i < orderedPaths.Length; i++)
                {
                    var packet = packets[i];
                    if (!(packet.MassFlowKgPerS > 0) || packet.Jet is not { } jetSample || jetSample.VelocityMps is not double speed)
                        continue;
                    var face = orderedPaths[i].CylinderFace ?? c.Transfer;
                    var input = new ScavengingJetInput(jetSample.Geometry.AzimuthDeg,
                        face.RoofM + face.HeightM / 2, 1, jetSample.Geometry.ElevationDeg, jetSample.Geometry.YawDeg);
                    double pathLength = GeometricScavenging2T.JetPathLengthM(c.Geometry, input, exhaustMid);
                    double azimuth = ((jetSample.Geometry.AzimuthDeg % 360) + 360) % 360;
                    double angleToExhaust = Math.Min(azimuth, 360 - azimuth);
                    double momentum = jetSample.MomentumFluxN is { } mv
                        ? Math.Sqrt(mv.InwardRadial * mv.InwardRadial + mv.Tangential * mv.Tangential + mv.Axial * mv.Axial) : 0;
                    double aj = GeometricScavenging2T.JetAccess(pathLength, angleToExhaust, elapsed,
                        Math.Abs(speed), momentum, rhoBulk, reach.PenetrationCoefficient);
                    weighted += packet.MassFlowKgPerS * aj;
                    weights += packet.MassFlowKgPerS;
                }
                if (weights > 0) access = weighted / weights;
            }
            else if (extraction.JetReach is { } reachAggregate && progressRate > 0 && aggregateTransferArea > 0)
            {
                double jetSpeed = transfer / (k.Density * aggregateTransferArea);
                double elapsed = Math.Max(0, angle - c.Transfer.Opening(c.Geometry)) / dps;
                access = reachAggregate.Access(elapsed, jetSpeed, transfer * jetSpeed,
                    zones.Closure.BulkVolumeM3 > 0
                        ? zones.Bulk.MassKg / zones.Closure.BulkVolumeM3
                        : zones.Jet.MassKg / zones.Closure.JetVolumeM3);
            }
            jetExhaustShare = zones.Bulk.MassKg == 0 ? 1 : ExhaustJetShare(access, zones.Jet.MassKg, zones.Bulk.MassKg);
        }
        double exhaustTemperature = tc;
        if (jetExhaustShare > 0)
        {
            exhaustTemperature = MixExhaustDonors(zones, jetExhaustShare, outFractions);
            extracted += jetExhaustShare * (zones.Closure.JetFreshFraction - extracted);
        }
        Span<double> exhaustZoneFractions = stackalloc double[N];
        outFractions.CopyTo(exhaustZoneFractions);
        if (Math.Abs(SumFractions(outFractions) - 1) > 1e-9)
            throw new ModelDomainException($"El donante de escape Blair no está normalizado antes del cierre: suma={SumFractions(outFractions):G17}.");
        Span<double> bypassFractions = stackalloc double[N];
        double bypassTemperature = tk, bypassFreshFraction = 0;
        if (requestedBypass > 0)
        {
            for (int i = 0; i < N; i++) bypassFractions[i] = blairBypassSpecies[i] / requestedBypass;
            bypassTemperature = TransferPacketTemperature(blairBypassSpecies, blairBypassEnthalpy);
            bypassFreshFraction = Math.Clamp(blairBypassFresh / requestedBypass, 0, 1);
        }
        var e = gas.EncodeFace(cylinderDonor, outFractions, pc, exhaustTemperature, 0, extracted);

        // Find the bypass share against the outflow of the same thermodynamic
        // face donor that supplies the duct. Reverse flow uses the actual duct donor.
        double dtE = double.PositiveInfinity, pExhaust = 0, exhaustHeat = 0, exhaustSupportReaction = 0,
            radiationStateRate = 0, radiatedPower = 0, acousticPowerOut = 0;
        double? exhaustArea = null;
        PortTrace? exhaustMapTrace = null;
        double exhaustMass = 0, bypassShare = 0, lo = 0, hi = 1;
        // Escape avanzado 1.3: flujo cilindro→colector (positivo fuera del cilindro)
        // y entrada al colector; el conducto de expansión recibe del colector.
        Span<double> portFlux = stackalloc double[Width];
        portFlux.Clear();
        Span<double> junctionInflow = stackalloc double[Width];
        junctionInflow.Clear();
        Span<double> exhaustInFlux = stackalloc double[Width];
        exhaustInFlux.Clear();
        double junctionPressure = pc;
        double branchWallHeat = 0;
        double grossExhaustOut = 0, grossExhaustOutTag = 0, grossExhaustReturnTag = 0;
        Span<double> exhaustReturnFresh = stackalloc double[N];
        exhaustReturnFresh.Clear();
        if (c.AdvancedExhaust is { } advancedExhaust)
        {
            var headerMasses = y.Slice(headerOffset, N);
            double headerMass = SpeciesThermodynamics.TotalMass(headerMasses);
            double headerTemperature = SpeciesThermodynamics.Temperature(headerMasses, y[headerOffset + gas.Energy]);
            double headerR = SpeciesThermodynamics.GasConstant(headerMasses);
            junctionPressure = headerMass * headerR * headerTemperature / advancedExhaust.JunctionVolumeM3;
            Span<double> junctionFractions = stackalloc double[N];
            Span<double> junctionFace = stackalloc double[Width];
            double headerTagFraction = headerMass > 0 ? y[headerOffset + gas.Tag] / headerMass : 0;
            for (int i = 0; i < N; i++) junctionFractions[i] = headerMasses[i] / headerMass;
            var junctionState = gas.EncodeFace(junctionFace, junctionFractions, junctionPressure, headerTemperature, 0, headerTagFraction);
            double dtBranches = double.PositiveInfinity;
            Span<double> directFlux = stackalloc double[Width];
            double zoneEnthalpy = SpeciesThermodynamics.Enthalpy(exhaustZoneFractions, exhaustTemperature);
            double bypassEnthalpy = requestedBypass > 0
                ? SpeciesThermodynamics.Enthalpy(bypassFractions, bypassTemperature) : 0;
            for (int iteration = 0; ; iteration++)
            {
                junctionInflow.Clear();
                portFlux.Clear();
                exhaustReturnFresh.Clear();
                grossExhaustOut = grossExhaustOutTag = grossExhaustReturnTag = 0;
                exhaustBranches?.CylinderFaces(y[exhaustBranchOffset..], travel, cylinderDonor, e);
                for (int path = 0; path < exhaustPathPorts.Count; path++)
                {
                    int branch = exhaustPathBranchIndex[path];
                    double mass;
                    scoped ReadOnlySpan<double> face;
                    if (branch >= 0)
                    {
                        mass = exhaustBranches!.CylinderMassFlow(branch);
                        face = exhaustBranches!.CylinderFlux(branch);
                    }
                    else
                    {
                        var port = exhaustPathPorts[path];
                        double area = port.Area(travel, pc, junctionPressure, pc >= junctionPressure);
                        mass = ReactiveCylinder.Nozzle(area, pc, e.Temperature, e.GasConstant, e.Gamma,
                            junctionPressure, headerTemperature, junctionState.GasConstant, junctionState.Gamma);
                        directFlux.Clear();
                        for (int i = 0; i < N; i++)
                            directFlux[i] = mass * (mass >= 0 ? outFractions[i] : junctionFractions[i]);
                        directFlux[gas.Energy] = mass * (mass >= 0 ? SpeciesThermodynamics.Enthalpy(outFractions, e.Temperature)
                            : SpeciesThermodynamics.Enthalpy(junctionFractions, headerTemperature));
                        directFlux[gas.Tag] = mass * (mass >= 0 ? cylinderDonor[gas.Tag] / e.Density : headerTagFraction);
                        for (int i = 0; i < Width; i++) junctionInflow[i] += directFlux[i];
                        face = directFlux;
                    }
                    exhaustPathMassScratch[path] = mass;
                    for (int i = 0; i < Width; i++) portFlux[i] += face[i];
                    if (mass > 0)
                    {
                        grossExhaustOut += mass;
                        grossExhaustOutTag += face[gas.Tag];
                    }
                    else if (mass < 0)
                    {
                        grossExhaustReturnTag -= face[gas.Tag];
                        double marker = Fraction(face[gas.Tag], mass);
                        for (int i = 0; i < N; i++) exhaustReturnFresh[i] -= face[i] * marker;
                    }
                }
                if (requestedBypass <= 0 || (iteration == 0 && grossExhaustOut <= 0)) break;
                double residual = bypassShare * grossExhaustOut - requestedBypass;
                if (Math.Abs(residual) <= Math.Max(1e-12, requestedBypass * 1e-8) ||
                    (bypassShare == 1 && residual < 0)) break;
                if (iteration >= 40)
                    throw new ModelDomainException("Las caras de escape Blair no cerraron el reparto de cortocircuito.");
                if (residual < 0 && grossExhaustOut > 0) lo = bypassShare; else hi = bypassShare;
                bypassShare = iteration == 0 ? 1 : .5 * (lo + hi);
                for (int i = 0; i < N; i++)
                    outFractions[i] = (1 - bypassShare) * exhaustZoneFractions[i] + bypassShare * bypassFractions[i];
                double temperature = MixedDonorTemperature(outFractions, exhaustTemperature, bypassTemperature,
                    zoneEnthalpy, bypassEnthalpy, bypassShare);
                e = gas.EncodeFace(cylinderDonor, outFractions, pc, temperature, 0,
                    (1 - bypassShare) * extracted + bypassShare * bypassFreshFraction);
            }
            if (exhaustBranches is not null)
                dtBranches = exhaustBranches.Rates(y.Slice(exhaustBranchOffset, exhaustBranches.Size),
                    rate.Slice(exhaustBranchOffset, exhaustBranches.Size), junctionFace, junctionState, junctionInflow, out branchWallHeat);
            dtE = outlet.Rates(y[outletOffset..], rate[outletOffset..], junctionState, junctionFace,
                double.MaxValue, null, outerExhaust, exhaustFlux, out pExhaust, out exhaustHeat, out exhaustSupportReaction,
                0, out radiationStateRate, out radiatedPower, out acousticPowerOut,
                out exhaustMapTrace, out exhaustArea, exhaustBoundary);
            dtE = Math.Min(dtE, dtBranches);
            for (int i = 0; i < Width; i++) exhaustInFlux[i] = -portFlux[i];
            exhaustMass = SpeciesThermodynamics.TotalMass(exhaustInFlux[..N]);
        }
        for (int iteration = 0; c.AdvancedExhaust is null; iteration++)
        {
            dtE = outlet.Rates(y[outletOffset..], rate[outletOffset..], e, cylinderDonor,
                exhaustOpeningArea, null, outerExhaust, exhaustFlux, out pExhaust, out exhaustHeat, out exhaustSupportReaction,
                HasRadiatingExhaust ? y[RadiationStateIndex] : 0,
                out radiationStateRate, out radiatedPower, out acousticPowerOut,
                out exhaustMapTrace, out exhaustArea, exhaustBoundary,
                mappedPort: mappedExhaust ? exhaustPort : null, pistonTravelM: travel);
            exhaustMass = SpeciesThermodynamics.TotalMass(exhaustFlux[..N]);
            if (requestedBypass <= 0 || (iteration == 0 && exhaustMass >= 0)) break;
            if (transferDucts is null)
            {
                double target = exhaustMass < 0 ? Math.Min(1, requestedBypass / -exhaustMass) : 1;
                if (Math.Abs(bypassShare - target) <= 1e-8 && exhaustMass < 0) break;
                if (iteration == 32) throw new ModelDomainException("La cara de escape Blair 1990 no cerró el reparto de cortocircuito.");
                if (bypassShare < target) lo = bypassShare; else hi = bypassShare;
                bypassShare = iteration < 6 && target > lo && target <= hi ? target : (lo + hi) * .5;
                for (int i = 0; i < N; i++) outFractions[i] = (1 - bypassShare) * exhaustZoneFractions[i] + bypassShare * fractions[i];
                double aggregateTemperature = MixedDonorTemperature(outFractions, exhaustTemperature, tk,
                    SpeciesThermodynamics.Enthalpy(exhaustZoneFractions, exhaustTemperature),
                    SpeciesThermodynamics.Enthalpy(crankcase, tk), bypassShare);
                e = gas.EncodeFace(cylinderDonor, outFractions, pc, aggregateTemperature, 0,
                    (1 - bypassShare) * extracted + bypassShare * fk);
                continue;
            }
            double achievedBypass = bypassShare * Math.Max(0, -exhaustMass);
            double residualBypass = achievedBypass - requestedBypass;
            if (Math.Abs(residualBypass) <= Math.Max(1e-10, requestedBypass * 1e-8)) break;
            if (bypassShare == 1 && exhaustMass < 0 && residualBypass < 0) break;
            if (iteration >= 40)
                throw new ModelDomainException($"La cara de escape Blair no cerró el reparto: solicitado={requestedBypass:G6} kg/s, alcanzado={achievedBypass:G6} kg/s, share={bypassShare:G6}.");
            if (residualBypass < 0 && exhaustMass < 0) lo = bypassShare;
            else hi = bypassShare;
            bypassShare = iteration == 0 ? 1 : .5 * (lo + hi);
            for (int i = 0; i < N; i++)
                outFractions[i] = (1 - bypassShare) * exhaustZoneFractions[i] + bypassShare * bypassFractions[i];
            if (Math.Abs(SumFractions(outFractions) - 1) > 1e-9)
                throw new ModelDomainException($"La mezcla del donante de bypass no conserva la fracción total: suma={SumFractions(outFractions):G17}, base={SumFractions(exhaustZoneFractions):G17}, bypass={SumFractions(bypassFractions):G17}, solicitado={requestedBypass:G17}, especie_bypass={SpeciesThermodynamics.TotalMass(blairBypassSpecies):G17}, share={bypassShare:G17}.");
            double temperature = MixedDonorTemperature(outFractions, exhaustTemperature, bypassTemperature,
                SpeciesThermodynamics.Enthalpy(exhaustZoneFractions, exhaustTemperature),
                SpeciesThermodynamics.Enthalpy(bypassFractions, bypassTemperature), bypassShare);
            e = gas.EncodeFace(cylinderDonor, outFractions, pc, temperature, 0,
                (1 - bypassShare) * extracted + bypassShare * bypassFreshFraction);
        }
        if (c.AdvancedExhaust is null)
        {
            exhaustFlux.CopyTo(exhaustInFlux);
            grossExhaustOut = Math.Max(0, -exhaustMass);
            grossExhaustOutTag = Math.Max(0, -exhaustInFlux[gas.Tag]);
            grossExhaustReturnTag = Math.Max(0, exhaustInFlux[gas.Tag]);
        }
        for (int i = 0; i < intakeRate.Length; i++) intakeRate[i] = outerIntake[i] / dps;
        for (int i = 0; i < exhaustRate.Length; i++) exhaustRate[i] = outerExhaust[i] / dps;
        double bypassMass = bypassShare * grossExhaustOut;
        if (blair && requestedBypass > 0)
        {
            double bypassCoverage = Math.Clamp(bypassMass / requestedBypass, 0, 1);
            double reroutedDisplacement = displacementFraction * requestedBypass * (1 - bypassCoverage);
            if (reroutedDisplacement > 0)
            {
                double scale = reroutedDisplacement / requestedBypass;
                for (int i = 0; i < N; i++) blairDisplacementPacket[i] += blairBypassSpecies[i] * scale;
                blairDisplacementPacket[gas.Energy] += blairBypassEnthalpy * scale;
                blairDisplacementPacket[gas.Tag] += blairBypassFresh * scale;
                displacementIn += reroutedDisplacement;
            }
            for (int i = 0; i < N; i++)
            {
                blairBypassSpecies[i] *= bypassCoverage;
                blairBypassFreshSpecies[i] *= bypassCoverage;
            }
            blairBypassEnthalpy *= bypassCoverage;
            blairBypassFresh *= bypassCoverage;
        }
        double exhaustTag = exhaustInFlux[gas.Tag];
        double inletMass = SpeciesThermodynamics.TotalMass(reedFlux[..N]);
        if (c.Reed.DynamicLeaf is { } leaf)
        {
            // Mesh and structural derivatives are evaluated in seconds here; the
            // common tail conversion below converts each state rate to per-degree.
            rate[ReedLiftIndex] = y[ReedVelocityIndex];
            double acceleration = ReedDynamics.Acceleration(leaf,
                new(y[ReedLiftIndex], y[ReedVelocityIndex]), pReed - pk);
            if ((y[ReedLiftIndex] <= 0 && y[ReedVelocityIndex] <= 0 && acceleration < 0) ||
                (y[ReedLiftIndex] >= leaf.LimitM && y[ReedVelocityIndex] >= 0 && acceleration > 0)) acceleration = 0;
            rate[ReedVelocityIndex] = acceleration;
            rate[ReedDissipationIndex] = leaf.PetalCount * leaf.ModalDampingNsPerM *
                y[ReedVelocityIndex] * y[ReedVelocityIndex];
            // All distributed states (ducts and the modal leaf appended after them)
            // are converted from per-second to per-degree once in the shared tail.
        }
        double enteringTag = exhaustMass > 0 ? Fraction(exhaustTag, exhaustMass) : 0;
        double reverseCylinderOut = (transferDucts is null ? Math.Min(0, transfer) : signedTransferOut) + Math.Min(0, boostMass);
        double signedBulkOut = blair
            ? zones.Bulk.MassKg > 0
                ? (reverseCylinderOut - (1 - bypassShare) * (1 - jetExhaustShare) * grossExhaustOut) / zones.Bulk.MassKg
                : 0
            : zoned
            ? (transfer - SpeciesThermodynamics.TotalMass(incomingCylinderSource[..N]) +
                (1 - jetExhaustShare) * Math.Min(0, exhaustMass)) /
                zones.Bulk.MassKg
            : 0;
        double signedJetOut = jetExhaustShare > 0 ? (1 - bypassShare) * jetExhaustShare * -grossExhaustOut / zones.Jet.MassKg : 0;
        if (blair && zones.Bulk.MassKg == 0 && zones.Jet.MassKg > 0)
            signedJetOut += reverseCylinderOut / zones.Jet.MassKg;
        for (int i = 0; i < N; i++)
        {
            double fromTransfer = transferDucts is null
                ? transfer * (transfer >= 0 ? fractions[i] :
                    blair ? zones.Bulk.MassKg > 0 ? zones.Bulk.SpeciesKg[i] / zones.Bulk.MassKg :
                        zones.Jet.SpeciesKg[i] / zones.Jet.MassKg : masses[i] / mc)
                : transferCylinderSource[i];
            double taggedTransfer = transferDucts is null
                ? transfer >= 0 ? fromTransfer * fk : transfer * y[i] / mc
                : deliveredFreshSpecies[i] - (fresh > 0 ? returnedFresh * y[i] / fresh : 0);
            double taggedReturn = c.AdvancedExhaust is null
                ? exhaustInFlux[i] * enteringTag : exhaustReturnFresh[i];
            double taggedExhaust = taggedReturn - (fresh > 0 ? grossExhaustOutTag * y[i] / fresh : 0);
            double taggedTransferIn = transferDucts is null ? Math.Max(0, transfer) * fk * fractions[i] : deliveredFreshSpecies[i];
            double boostTagged = boostMass >= 0 ? boostSpecies[i] * fk : (mc > 0 ? boostMass * y[i] / mc : 0);
            double tagged = blair ? (transferDucts is null && !boostEnabled
                ? (Math.Max(0, transfer) - bypassMass) * fk * fractions[i]
                : taggedTransferIn + Math.Max(0, boostMass) * fk * fractions[i] - blairBypassFreshSpecies[i]) + taggedReturn +
                signedBulkOut * (y[i] - y[JetOffset + i]) + signedJetOut * y[JetOffset + i]
                : zoned ? deliveredFreshSpecies[i] + taggedReturn +
                signedBulkOut * (y[i] - y[JetOffset + i]) + signedJetOut * y[JetOffset + i]
                : taggedTransfer + taggedExhaust + boostTagged;
            rate[i] = tagged / dps;
            rate[Old + i] = (zoned ? fromTransfer + exhaustInFlux[i] + boostSpecies[i] - tagged :
                fromTransfer - taggedTransfer + exhaustInFlux[i] - taggedExhaust + boostSpecies[i] - boostTagged) / dps;
            double caseSpeciesRate = transferDucts is null
                ? (reedFlux[i] - fromTransfer - boostSpecies[i]) / dps
                : (reedFlux[i] + transferCaseSource[i] - boostSpecies[i]) / dps;
            if (commonCase) sharedCaseRate[i] += caseSpeciesRate;
            else rate[Case + i] = caseSpeciesRate;
            rate[Outer + i] = (outerIntake[i] + outerExhaust[i]) / dps;
            if (c.AdvancedExhaust is not null)
                rate[headerOffset + i] = junctionInflow[i] + exhaustFlux[i];
        }
        double workC = pc * piston.VolumeDerivativeM3PerDeg, workK = -pk * piston.VolumeDerivativeM3PerDeg;
        double areaShare = zoned && c.CylinderHeatTransfer?.SplitByZoneVolume == true
            ? zones.Closure.JetVolumeM3 / vc : 0;
        double meanTemperature = areaShare > 0
            ? (1 - areaShare) * tc + areaShare * zones.Closure.JetTemperatureK : tc;
        double wallCoefficient = c.Thermal.HohenbergMultiplier * CylinderWallCoefficient(vc, pc, meanTemperature,
            mc / vc);
        double displacementHeat = areaShare > 0
            ? wallCoefficient * areaShare * WallTemperatureArea(travel, piston.WettedAreaM2, zones.Closure.JetTemperatureK) / dps : 0;
        double heat = wallCoefficient * (1 - areaShare) * WallTemperatureArea(travel, piston.WettedAreaM2, tc) / dps
            + displacementHeat;
        rate[Uc] = ((transferDucts is null ? transferH : transferCylinderSource[gas.Energy]) + exhaustInFlux[gas.Energy]) / dps + boostH / dps - workC - heat;
        double dtZone = double.PositiveInfinity;
        if (blair)
        {
            dtZone = transferDucts is null && !boostEnabled
                ? ApplyBlairScavengingRates(y, rate, zones, fractions, fk, tk,
                    displacementFraction * (Math.Max(0, transfer) - bypassMass), vc,
                    piston.VolumeDerivativeM3PerDeg * dps, signedBulkOut, signedJetOut, displacementHeat * dps)
                : ApplyBlairScavengingRates(y, rate, zones, blairDisplacementPacket, displacementIn,
                    vc, piston.VolumeDerivativeM3PerDeg * dps, signedBulkOut, signedJetOut, displacementHeat * dps);
            rate[BlairProgressIndex] = progressRate;
        }
        else if (zoned)
            dtZone = ApplyScavengingRates(y, rate, zones, incomingCylinderSource, deliveredFreshSpecies,
                vc, piston.VolumeDerivativeM3PerDeg * dps, signedBulkOut, signedJetOut, displacementHeat * dps);
        else if (HasScavengingZones)
            rate.Slice(JetOffset, RadiationStateIndex - JetOffset).Clear();
        double caseEnergyRate = (reedFlux[gas.Energy] + (transferDucts is null ? -transferH : transferCaseSource[gas.Energy])) / dps - boostH / dps - workK +
            (c.Reed.DynamicLeaf is { } activeLeaf
                ? pk * activeLeaf.TotalPressureAreaM2 * y[ReedVelocityIndex] / dps : 0);
        if (commonCase) sharedCaseRate[gas.Energy] += caseEnergyRate;
        else rate[Uk] = caseEnergyRate;
        double caseTagRate = (reedFlux[gas.Tag] + (transferDucts is null ? -transferTag : transferCaseSource[gas.Tag]) - boostTag) / dps;
        if (commonCase) sharedCaseRate[gas.Tag] += caseTagRate;
        else rate[CaseTag] = caseTagRate;
        if (c.AdvancedExhaust is not null)
        {
            rate[headerOffset + gas.Energy] = junctionInflow[gas.Energy] + exhaustFlux[gas.Energy];
            rate[headerOffset + gas.Tag] = junctionInflow[gas.Tag] + exhaustFlux[gas.Tag];
            rate[headerOffset + gas.Momentum] = 0;
            for (int path = 0; path < exhaustPathPorts.Count; path++)
                rate[headerOffset + Width + path] = exhaustPathMassScratch[path];
        }
        rate[Wc] = workC;
        rate[Wk] = workK;
        rate[Q] = heat;
        rate[FuelIn] = reedFlux[0] / dps;
        rate[Delivered] = (deliveredFresh + Math.Max(0, boostTag)) / dps;
        rate[TransferReturn] = (returnedFresh + Math.Max(0, -boostTag)) / dps;
        if (boostAccumulatorIndex >= 0) rate[boostAccumulatorIndex] = Math.Max(0, boostTag);
        rate[ExhaustReturn] = grossExhaustReturnTag / dps;
        rate[Short] = grossExhaustOutTag / dps;
        rate[OuterH] = (outerIntake[gas.Energy] + outerExhaust[gas.Energy]) / dps;
        rate[OuterTag] = (outerIntake[gas.Tag] + outerExhaust[gas.Tag]) / dps;
        rate[DuctHeat] = (intakeHeat + exhaustHeat + transferWallHeat + branchWallHeat) / dps;
        if (HasRadiatingExhaust)
        {
            rate[RadiationStateIndex] = radiationStateRate;
            rate[RadiationEnergyIndex] = radiatedPower;
            rate[RadiationFluxEnergyIndex] = -acousticPowerOut;
        }
        var cdDiagnostics = BuildCdFaceDiagnostics(travel, pk, pc, pReed, pExhaust,
            c.Reed.DynamicLeaf is null ? double.NaN : y[ReedLiftIndex], reedMapTrace, exhaustMapTrace);
        if (c.Transfer.DischargeMap is not null || c.Transfer.ReverseDischargeMap is not null)
            cdDiagnostics = [.. cdDiagnostics, new TwoStrokePortMapDiagnostic("transfer", aggregateTransferMapQueried,
                aggregateTransferMapQueried, aggregateTransferMapQueried ? "isentropic-nozzle" : "no-flow",
                pk >= pc, c.Transfer.OpeningFraction(travel), Math.Min(pk, pc) / Math.Max(pk, pc), transfer,
                aggregateTransferMapQueried ? aggregateTransferArea : null, aggregateTransferMapCd, null, 0)];
        for (int face = 0; face < cdFaceNames.Length; face++)
        {
            var diagnostic = cdDiagnostics.FirstOrDefault(d => d.Face == cdFaceNames[face]);
            int lifetime = CdExposureOffset + face * 2 * CdExposureScopeWidth;
            int cycleExposure = lifetime + CdExposureScopeWidth;
            bool queried = diagnostic?.Queried ?? false;
            double deficit = Math.Abs(diagnostic?.CapacityDeficitKgPerS ?? 0);
            double flow = Math.Abs(diagnostic?.FlowKgPerS ?? 0);
            double unverified = queried && !(diagnostic?.UniquenessCertified ?? false) ? 1 : 0;
            foreach (int offset in new[] { lifetime, cycleExposure })
            {
                rate[offset] = deficit;
                rate[offset + 1] = flow;
                rate[offset + 2] = queried ? 1 : 0;
                rate[offset + 3] = unverified;
                rate[offset + 4] = queried ? angle : 0;
            }
        }
        if (knockIndex >= 0)
        {
            // Integral de Livengood–Wu sobre el gas no quemado durante la combustión prescrita:
            // presión actual del cilindro y temperatura no quemada por compresión isentrópica
            // desde el estado al encendido (aproximación estándar de los modelos 0D de knock).
            double knockRate = 0;
            if (burning && angle >= soc && angle < soc + duration)
            {
                double tu = knockSocT * Math.Pow(Math.Max(pc, 1) / knockSocP, (knockGammaU - 1) / knockGammaU);
                knockRate = 1 / KnockRisk2T.IgnitionDelaySeconds(pc, tu, c.Knock!.OctaneNumber);
            }
            rate[knockIndex] = knockRate;
        }
        for (int i = IntakeOffset; i < rate.Length; i++) rate[i] /= dps;
        CycleFlux energyRates = default;
        if (observeCycleEnergy)
        {
            double freshFuelOut = 0;
            if (grossExhaustOut > 0 && fresh > 0)
                freshFuelOut = blair
                    ? blairBypassFreshSpecies[0] + grossExhaustOut * (1 - bypassShare) * (1 - jetExhaustShare) *
                        (zones.Bulk.MassKg > 0 ? (y[0] - y[JetOffset]) / zones.Bulk.MassKg : 0) - signedJetOut * y[JetOffset]
                    : zoned
                    ? grossExhaustOut * (1 - jetExhaustShare) * (y[0] - y[JetOffset]) / zones.Bulk.MassKg
                        - signedJetOut * y[JetOffset]
                    : grossExhaustOutTag * y[0] / fresh;
            energyRates = new(Math.Max(0, reedFlux[0]), Math.Max(0, -reedFlux[0]),
                freshFuelOut, c.AdvancedExhaust is null ? exhaustFlux[0] * enteringTag : exhaustReturnFresh[0],
                ProjectSpecies(exhaustInFlux, FormationDatum) - exhaustInFlux[gas.Energy],
                outerIntake[gas.Energy] - ProjectSpecies(outerIntake, FormationDatum),
                ProjectSpecies(outerExhaust, FormationDatum) - outerExhaust[gas.Energy],
                ProjectSpecies(outerIntake, OxidationPotential), -ProjectSpecies(outerExhaust, OxidationPotential),
                outerIntake[gas.Tag], reedFlux[gas.Tag],
                ((transferDucts is null ? Math.Max(0, transfer) : 0) + Math.Max(0, boostMass)) * rk * tk / pc,
                grossExhaustOut, grossExhaustOut * e.Temperature,
                new(-outerExhaust[0], -outerExhaust[1], -outerExhaust[2], -outerExhaust[3], -outerExhaust[4],
                    -outerExhaust[5], -outerExhaust[6]));
        }
        IReadOnlyList<ExhaustBranchSample>? branchSamples = null;
        if (c.AdvancedExhaust is not null)
        {
            var observedBranches = exhaustBranches?.Observe();
            var list = new ExhaustBranchSample[exhaustPathPorts.Count];
            for (int path = 0; path < list.Length; path++)
            {
                int branchIndex = exhaustPathBranchIndex[path];
                double? area = branchIndex >= 0 ? observedBranches![branchIndex].EffectiveAreaM2
                    : exhaustPathPorts[path].Area(travel, pc, junctionPressure, pc >= junctionPressure);
                list[path] = new(exhaustPathIds[path], exhaustPathMassScratch[path], area);
            }
            branchSamples = list;
        }
        sample = new(angle, pc, tc, pk, tk, inletMass, transfer, -exhaustMass, vc, vk, fresh, mc,
            pReed, pExhaust)
        {
            CylinderSpeciesKg = c.Numerics.TraceCalibrationChannels ? SpeciesMasses.From(masses) : null,
            ReedLiftM = c.Reed.DynamicLeaf is null ? 0 : y[ReedLiftIndex],
            HeatReleaseJPerDegree = observeVisuals ? (burning ? burnFuel * burnSeedHeatPerKg *
                WiebeRate(angle) : 0) : null,
            FreshIntakeKgPerS = c.Numerics.ResearchHighSpeed ? reedFlux[gas.Tag] : null,
            FreshExhaustOutKgPerS = observeVisuals ? -exhaustTag : null,
            EnergyRates = energyRates,
            ReedEffectiveAreaM2 = observeVisuals ? reedArea : null,
            ExhaustEffectiveAreaM2 = observeVisuals ? exhaustArea : null,
            TransferEffectiveAreaM2 = observeVisuals && transferDucts is null ? aggregateTransferArea : null,
            SupportReactionForceN = intakeSupportReaction + exhaustSupportReaction + transferSupportReaction,
            RadiatedAcousticPowerW = radiatedPower,
            AcousticPowerOutW = acousticPowerOut,
            ReedMapCd = reedMapTrace?.MapCd,
            ReedMapMassResidualKgPerS = reedMapTrace?.MapMassResidualKgPerS,
            ReedMapCapacityLimited = reedMapTrace?.MapCapacityLimited ?? false,
            ExhaustMapCd = exhaustMapTrace?.MapCd,
            ExhaustMapMassResidualKgPerS = exhaustMapTrace?.MapMassResidualKgPerS,
            ExhaustMapCapacityLimited = exhaustMapTrace?.MapCapacityLimited ?? false,
            ReedMapOutOfDomainSamples = reedMapTrace?.MapOutOfDomainSamples ?? 0,
            ExhaustMapOutOfDomainSamples = exhaustMapTrace?.MapOutOfDomainSamples ?? 0,
            ReedSeatImpulseNs = c.Reed.DynamicLeaf is null ? 0 : y[ReedSeatImpulseIndex],
            ReedStopImpulseNs = c.Reed.DynamicLeaf is null ? 0 : y[ReedStopImpulseIndex],
            CdFacesJson = JsonSerializer.Serialize(cdDiagnostics),
            ExhaustBranches = branchSamples,
            BoostKgPerS = c.BoostPorts is { Count: > 0 } ? boostMass : null,
            KnockIntegral = knockIndex >= 0 ? y[knockIndex] : null,
            ExhaustJunctionPressurePa = c.AdvancedExhaust is null ? null : junctionPressure,
            CdDiagnostics = cdDiagnostics.Count > 0 ? cdDiagnostics : null,
            JetMassKg = zoned && !blair ? zones.Jet.MassKg : null,
            JetTemperatureK = zoned && !blair && zones.Closure.JetVolumeM3 > 0 ? zones.Closure.JetTemperatureK : null,
            JetFreshExhaustKgPerS = zoned && c.Scavenging?.ExhaustJetAccess > 0
                ? -signedJetOut * zones.Jet.FreshTracerKg : null,
            BlairScavengeRatio = blair ? y[BlairProgressIndex] : null,
            BlairDisplacementMassKg = blair ? zones.Jet.MassKg : null,
            BlairBypassKgPerS = blair ? bypassMass : null
        };
        return Math.Min(Math.Min(dtI, dtE), Math.Min(dtT, dtZone)) * c.Numerics.Courant * dps;
    }

    private int CopyDuctCourantNumbers(ReadOnlySpan<double> state, double dt,
        (string Duct, double Advective, double Acoustic)[] destination)
    {
        int at = 0;
        var intakeCfl = inlet.CourantNumbers(state.Slice(IntakeOffset, inlet.Size), dt);
        destination[at++] = ("intake", intakeCfl.Advective, intakeCfl.Acoustic);
        var exhaustCfl = outlet.CourantNumbers(state.Slice(outletOffset, outlet.Size), dt);
        destination[at++] = ("exhaust", exhaustCfl.Advective, exhaustCfl.Acoustic);
        if (transferDucts is not null)
            at += transferDucts.CopyCourantNumbers(state[transferOffset..], dt, destination.AsSpan(at));
        if (exhaustBranches is not null)
            at += exhaustBranches.CopyCourantNumbers(state.Slice(exhaustBranchOffset, exhaustBranches.Size), dt, destination.AsSpan(at));
        return at;
    }

    private double WallTemperatureArea(double travel, double wettedArea, double temperature) =>
        c.ChamberWalls is { } walls ? walls.AreaTemperatureDifference(c.Geometry.BoreM, travel, temperature)
            : wettedArea * (temperature - c.Thermal.WallTemperatureK);

    private double CylinderWallCoefficient(double volume, double pressure, double temperature, double density)
    {
        if (c.CylinderHeatTransfer?.AnnandCoefficient is not double annand)
            return LossModels.HeatTransferCoefficient(volume, pressure, temperature, meanSpeed);
        // Convective comparison in the independent bank, using its air transport surrogate.
        double bore = c.Geometry.BoreM;
        double reynolds = density * meanSpeed * bore / 1.8e-5;
        double conductivity = .026 * Math.Pow(temperature / 300, .8);
        return annand * Math.Pow(reynolds, .7) * conductivity / bore;
    }

    private double WiebeRate(double angle)
    {
        double m = activeWiebeExponent;
        var law = activeWiebe;
        double z = (angle - soc) / duration;
        return z <= 0 || z >= 1 ? 0 :
            law.A * (m + 1) * Math.Pow(z, m) * Math.Exp(-law.A * Math.Pow(z, m + 1)) / (duration * law.EndFraction);
    }

    private TwoStrokeCombustionPhases CombustionPhaseAngles()
    {
        var law = activeWiebe;
        double Angle(double fraction) => soc - 360 + duration * law.Phase(fraction, activeWiebeExponent);
        return new(Angle(.1), Angle(.5), Angle(.9));
    }

    private IReadOnlyList<TwoStrokePortMapDiagnostic> BuildCdFaceDiagnostics(double travel,
        double crankcasePressure, double cylinderPressure, double reedPressure, double exhaustPressure,
        double reedLift, PortTrace? reedTrace, PortTrace? exhaustTrace)
    {
        var diagnostics = new List<TwoStrokePortMapDiagnostic>();
        bool reedMapped = c.Reed.DischargeMap is not null || c.Reed.ReverseDischargeMap is not null;
        bool exhaustMapped = c.AdvancedExhaust is null &&
            (exhaustPort.DischargeMap is not null || exhaustPort.ReverseDischargeMap is not null ||
            exhaustPort.BlairCdaMap is not null || exhaustPort.BlairCdaReverseMap is not null);
        if (reedMapped)
            diagnostics.Add(MapDiagnostic("reed", reedTrace, c.Reed.DynamicLeaf is { } leaf
                ? Math.Clamp(reedLift / leaf.LimitM, 0, 1)
                : Math.Clamp(c.Reed.EffectiveArea(reedPressure - crankcasePressure) / c.Reed.ThroatM2, 0, 1),
                Math.Min(reedPressure, crankcasePressure) / Math.Max(reedPressure, crankcasePressure)));
        if (exhaustMapped)
            diagnostics.Add(MapDiagnostic("exhaust", exhaustTrace, exhaustPort.OpeningFraction(travel),
                Math.Min(exhaustPressure, cylinderPressure) / Math.Max(exhaustPressure, cylinderPressure)));
        if (transferDucts is not null)
            diagnostics.AddRange(transferDucts.LastMapDiagnostics);
        return diagnostics;
    }

    internal static TwoStrokePortMapDiagnostic MapDiagnostic(string face, PortTrace? trace,
        double opening, double pressureRatio) => trace is { } value
        ? new(face, value.MapCd is not null || value.MapEffectiveAreaM2 is not null,
            value.MapUniquenessCertified, value.Regime, value.FlowFromReservoir,
            Math.Clamp(opening, 0, 1), pressureRatio, value.ThroatMassKgPerS, value.MapEffectiveAreaM2,
            value.MapCd, value.MapCapacityLimited ? Math.Max(0, -(value.MapMassResidualKgPerS ?? 0)) : 0,
            value.MapOutOfDomainSamples)
        : new(face, false, false, "no-flow", false, Math.Clamp(opening, 0, 1), pressureRatio,
            0, null, null, 0, 0);

    private void ProjectReedContact(Span<double> state)
    {
        if (c.Reed.DynamicLeaf is not { } leaf) return;
        double x = state[ReedLiftIndex], v = state[ReedVelocityIndex];
        if ((x <= 0 && v < 0) || (x >= leaf.LimitM && v > 0))
        {
            bool stop = x >= leaf.LimitM;
            double energyBefore = leaf.StoredEnergyTotalJ(new(x, v));
            var impact = ReedDynamics.ResolveImpact(leaf, new(x, v), stop);
            double projectionCorrection = energyBefore - leaf.StoredEnergyTotalJ(impact.State) -
                leaf.PetalCount * impact.EnergyLossJ;
            state[ReedLiftIndex] = impact.State.LiftM;
            state[ReedVelocityIndex] = impact.State.VelocityMps;
            if (projectionCorrection != 0)
            {
                state[Uk] += projectionCorrection;
                state[ReedEnergyCorrectionIndex] += Math.Abs(projectionCorrection);
                state[ReedEnergySignedCorrectionIndex] += projectionCorrection;
            }
            if (stop) state[ReedStopImpulseIndex] += leaf.PetalCount * impact.ImpulseNs;
            else state[ReedSeatImpulseIndex] += leaf.PetalCount * impact.ImpulseNs;
            state[ReedImpactDissipationIndex] += leaf.PetalCount * impact.EnergyLossJ;
        }
        else if (x < 0) state[ReedLiftIndex] = 0;
        else if (x > leaf.LimitM) state[ReedLiftIndex] = leaf.LimitM;
    }

    private bool ShortenReedImpact(ReadOnlySpan<double> initial, ReadOnlySpan<double> candidate, ref double step)
    {
        if (c.Reed.DynamicLeaf is not { } leaf) return false;
        double x0 = initial[ReedLiftIndex], x1 = candidate[ReedLiftIndex];
        double fraction = ReedDynamics.FirstContactFraction(leaf, x0, x1);
        // Below the angular resolution of the integrator, handle the remaining
        // penetration with the existing contact projection and energy correction.
        const double minimumContactStepDeg = 1e-9;
        if (fraction <= 0 || fraction >= 1 - 1e-8 || step <= minimumContactStepDeg) return false;
        double shortened = Math.Max(minimumContactStepDeg, step * fraction);
        if (shortened >= step) return false;
        step = shortened;
        return true;
    }

    internal bool HasReedContactCrossing(ReadOnlySpan<double> initial, ReadOnlySpan<double> candidate) =>
        c.Reed.DynamicLeaf is { } leaf &&
        ReedDynamics.FirstContactFraction(leaf, initial[ReedLiftIndex], candidate[ReedLiftIndex]) < 1;


    internal static double ExhaustFreshFraction(double freshFraction, double extractionRatio) =>
        freshFraction * extractionRatio / (1 - freshFraction + freshFraction * extractionRatio);

    private static double Fraction(double part, double whole) => Math.Clamp(part / whole, 0, 1);
}
