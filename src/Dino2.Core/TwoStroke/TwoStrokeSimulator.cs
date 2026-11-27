using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;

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
    private readonly int rpm, outletOffset, dimension;
    private readonly int transferOffset;
    private readonly TransferDuctMeshSet? transferDucts;
    private int ReedLiftIndex => transferOffset + (transferDucts?.Size ?? 0);
    private int ReedVelocityIndex => ReedLiftIndex + 1;
    private int ReedDissipationIndex => ReedVelocityIndex + 1;
    private int ReedImpactDissipationIndex => ReedDissipationIndex + 1;
    private int ReedEnergyCorrectionIndex => ReedImpactDissipationIndex + 1;
    private int ReedEnergySignedCorrectionIndex => ReedEnergyCorrectionIndex + 1;
    private int JetOffset => ReedLiftIndex + (c.Reed.DynamicLeaf is null ? 0 : 6);
    private int JetEnergyIndex => JetOffset + 2 * N;
    private readonly double dps, clearance, pistonArea, meanSpeed, open, close, soc, duration;
    private readonly double[] events;
    private double burnFuel;
    private bool burning;

    private TwoStrokeSimulator(TwoStrokeConfiguration configuration, int rpm, TwoStrokeProfile? profile = null,
        DuctGeometry? exhaustPrimary = null)
    {
        c = configuration;
        this.profile = profile;
        this.rpm = rpm;
        dps = 6 * rpm;
        meanSpeed = 2 * c.Geometry.StrokeM * rpm / 60;
        clearance = TwoStrokeGeometry.Clearance(c.Geometry);
        pistonArea = c.Geometry.DisplacementM3 / c.Geometry.StrokeM;
        open = c.Exhaust.Opening(c.Geometry);
        close = 360 - open;
        soc = 360 - c.Combustion.AdvanceDeg + dps * c.Combustion.DelayS;
        duration = c.Combustion.CrankDuration(rpm);
        freshMixture = Extended(SpeciesThermodynamics.FreshMixture(c.Combustion.AirFuelRatio));
        inlet = TwoStrokeDuct.Intake(c, gas, freshMixture, profile);
        outlet = exhaustPrimary is null ? TwoStrokeDuct.Exhaust(c, gas, profile) : TwoStrokeDuct.Primary(c, exhaustPrimary, gas);
        outletOffset = IntakeOffset + inlet.Size;
        transferOffset = outletOffset + outlet.Size;
        transferDucts = c.IndependentTransfers is null ? null :
            new TransferDuctMeshSet(c.IndependentTransfers, gas, c.Numerics.Scheme, transferOffset, c.Geometry, c.Transfer);
        dimension = JetOffset + (c.Scavenging is null ? 0 : 2 * N + 1);
        var breaks = new List<double> { open, close, soc, soc + duration, open + 360 };
        foreach (var port in new[] { c.Exhaust, c.Transfer })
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
                AddFaceEvents(path.CrankcaseFace, path.CrankcasePhaseDeg);
                AddFaceEvents(path.CylinderFace, path.CylinderPhaseDeg);
            }
        }
        events = breaks.Distinct().Order().ToArray();

        void AddFaceEvents(PistonPort? face, double phaseDeg)
        {
            if (face is null) return;
            double opening = face.Opening(c.Geometry);
            foreach (double baseAngle in new[] { opening - phaseDeg, 360 - opening - phaseDeg })
                for (int turn = -2; turn <= 2; turn++)
                {
                    double eventAngle = baseAngle + 360 * turn;
                    if (eventAngle > open && eventAngle < open + 360) breaks.Add(eventAngle);
                }
        }
    }

    private static double[] Extended(double[] fractions) => [.. fractions, 0, 0];

    private void Initialize(Span<double> y) => Initialize(y, open);

    private void Initialize(Span<double> y, double angle)
    {
        Span<double> values = stackalloc double[Width];
        double volume = SliderCrank.At(c.Geometry, angle).VolumeM3;
        gas.Encode(values, Extended(SpeciesThermodynamics.ExhaustMixture(Math.Max(c.Combustion.AirFuelRatio, SpeciesThermodynamics.StoichiometricAfr))),
            c.Tail.PressurePa, Math.Max(500, c.Tail.TemperatureK), 0, 0);
        for (int i = 0; i < N; i++) y[Old + i] = values[i] * volume;
        y[Uc] = values[gas.Energy] * volume;
        volume = CrankcaseVolume(volume);
        var charge = gas.Encode(values, freshMixture, c.Intake.PressurePa, c.Intake.TemperatureK, 0, 1);
        for (int i = 0; i < N; i++) y[Case + i] = values[i] * volume;
        y[Uk] = values[gas.Energy] * volume;
        y[CaseTag] = charge.Density * volume;
        inlet.Initialize(y.Slice(IntakeOffset, inlet.Size));
        outlet.Initialize(y.Slice(outletOffset, outlet.Size));
        transferDucts?.Initialize(y[transferOffset..], freshMixture, c.Intake.PressurePa, c.Intake.TemperatureK);
    }

    private double CrankcaseVolume(double cylinderVolume) =>
        c.CrankcaseMinimumM3 + c.Geometry.DisplacementM3 + clearance - cylinderVolume;

    private void CylinderComposition(double angle, ReadOnlySpan<double> y, double volume, Span<double> masses, out double temperature)
    {
        double reacted = burning ? burnFuel * HeatRelease.Fraction((angle - soc) / duration, c.Combustion.WiebeExponent) : 0;
        for (int i = 0; i < N; i++)
        {
            masses[i] = y[i] + y[Old + i] + reacted * SpeciesThermodynamics.ReactionMassRatio(i);
            if (masses[i] < -1e-13 || !double.IsFinite(masses[i]))
                throw new NumericalStateException("Masa parcial no física en el cilindro 2T.");
        }
        temperature = burning && c.Combustion.ProductEquilibrium
            ? ProductEquilibrium.Solve(masses, y[Uc], volume, masses)
            : SpeciesThermodynamics.Temperature(masses, y[Uc]);
    }

    private double Evaluate(double angle, ReadOnlySpan<double> y, Span<double> rate, out TwoStrokeSample sample)
        => Evaluate(angle, y, rate, out sample, null, null, default, default);

    private double Evaluate(double angle, ReadOnlySpan<double> y, Span<double> rate, out TwoStrokeSample sample,
        DuctBoundary? intakeBoundary, DuctBoundary? exhaustBoundary, Span<double> intakeRate, Span<double> exhaustRate)
    {
        rate[..IntakeOffset].Clear();
        var piston = SliderCrank.At(c.Geometry, angle);
        double vc = piston.VolumeM3, vk = CrankcaseVolume(vc);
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
        var crankcase = y.Slice(Case, N);
        double mc = SpeciesThermodynamics.TotalMass(masses), mk = SpeciesThermodynamics.TotalMass(crankcase);
        double tk = SpeciesThermodynamics.Temperature(crankcase, y[Uk], c.Intake.TemperatureK);
        if (profile is not null) profile.CrankcaseThermo += TwoStrokeProfile.Timestamp() - start;
        double rc = SpeciesThermodynamics.GasConstant(masses), rk = SpeciesThermodynamics.GasConstant(crankcase);
        double pc = mc * rc * tc / vc, pk = mk * rk * tk / vk;
        double fresh = SpeciesThermodynamics.TotalMass(y[..N]), fc = Fraction(fresh, mc), fk = Fraction(y[CaseTag], mk);
        bool zoned = c.Scavenging is not null && !burning && angle <= soc;
        EngineScavengingState zones = default;
        if (zoned)
        {
            zones = ReadScavengingState(y, vc);
            pc = zones.Closure.PressurePa;
            tc = zones.Closure.BulkTemperatureK;
        }
        double extracted = ExhaustFreshFraction(fc, c.FreshExtractionRatio);
        if (zoned) extracted = zones.Closure.BulkFreshFraction;
        double jetExhaustShare = zoned && zones.Closure.JetVolumeM3 > 0
            ? ExhaustJetShare(c.Scavenging!.ExhaustJetAccess, zones.Jet.MassKg, zones.Bulk.MassKg)
            : 0;
        for (int i = 0; i < N; i++)
        {
            fractions[i] = crankcase[i] / mk;
            outFractions[i] = zoned ? zones.Bulk.SpeciesKg[i] / zones.Bulk.MassKg :
                fc <= 0 || fc >= 1 || c.FreshExtractionRatio == 1
                ? masses[i] / mc
                : extracted * y[i] / fresh + (1 - extracted) * y[Old + i] / (mc - fresh);
        }
        Span<double> caseDonor = stackalloc double[Width], cylinderDonor = stackalloc double[Width], transferDonor = stackalloc double[Width];
        var k = gas.EncodeFace(caseDonor, fractions, pk, tk, 0, fk);
        Span<double> cylinderFractions = stackalloc double[N];
        for (int i = 0; i < N; i++) cylinderFractions[i] = zoned ? outFractions[i] : masses[i] / mc;
        var transferCylinder = gas.EncodeFace(transferDonor, cylinderFractions, pc, tc, 0, zoned ? extracted : fc);
        double exhaustTemperature = tc;
        if (jetExhaustShare > 0)
        {
            exhaustTemperature = MixExhaustDonors(zones, jetExhaustShare, outFractions);
            extracted += jetExhaustShare * (zones.Closure.JetFreshFraction - extracted);
        }
        var e = gas.EncodeFace(cylinderDonor, outFractions, pc, exhaustTemperature, 0, extracted);
        Span<double> reedFlux = stackalloc double[Width], exhaustFlux = stackalloc double[Width];
        Span<double> outerIntake = stackalloc double[Width], outerExhaust = stackalloc double[Width];
        bool mappedReed = c.Reed.DischargeMap is not null || c.Reed.ReverseDischargeMap is not null;
        if (mappedReed && c.Numerics.Exterior != ExteriorBoundary.PressureReservoir)
            throw new InvalidOperationException("El mapa Cd de láminas requiere la interfaz de presión ports-v4.");
        double dtI = inlet.Rates(y.Slice(IntakeOffset, inlet.Size), rate.Slice(IntakeOffset, inlet.Size), k,
            caseDonor, 0, c.Reed, outerIntake, reedFlux, out double pReed, out double intakeHeat, out var reedMapTrace, intakeBoundary,
            c.Reed.DynamicLeaf is null ? double.NaN : y[ReedLiftIndex],
            c.Reed.DynamicLeaf is null ? double.NaN : y[ReedVelocityIndex], mappedReed: mappedReed ? c.Reed : null);
        bool mappedExhaust = c.Exhaust.DischargeMap is not null || c.Exhaust.ReverseDischargeMap is not null;
        if (mappedExhaust && c.Numerics.Exterior != ExteriorBoundary.PressureReservoir)
            throw new InvalidOperationException("El mapa Cd del escape 2T requiere la interfaz de presión ports-v4.");
        double exhaustOpeningArea = mappedExhaust ? c.Exhaust.GeometricArea(travel) : c.Exhaust.Area(travel);
        double dtE = outlet.Rates(y[outletOffset..], rate[outletOffset..], e, cylinderDonor,
            exhaustOpeningArea, null, outerExhaust, exhaustFlux, out double pExhaust, out double exhaustHeat, out var exhaustMapTrace, exhaustBoundary,
            mappedPort: mappedExhaust ? c.Exhaust : null, pistonTravelM: travel);
        for (int i = 0; i < intakeRate.Length; i++) intakeRate[i] = outerIntake[i] / dps;
        for (int i = 0; i < exhaustRate.Length; i++) exhaustRate[i] = outerExhaust[i] / dps;
        Span<double> transferCaseSource = stackalloc double[Width], transferCylinderSource = stackalloc double[Width];
        Span<double> deliveredFreshSpecies = stackalloc double[N];
        Span<double> incomingCylinderSource = stackalloc double[zoned ? Width : 0];
        double transferWallHeat = 0;
        double dtT = double.PositiveInfinity;
        double transfer;
        double transferTag;
        double transferH;
        double deliveredFresh, returnedFresh;
        if (transferDucts is null)
        {
            transfer = ReactiveCylinder.Nozzle(c.Transfer.Area(travel), pk, tk, rk, k.Gamma, pc, tc, rc,
                SpeciesThermodynamics.Gamma(masses, tc));
            transferTag = transfer * (transfer >= 0 ? fk : fc);
            deliveredFresh = Math.Max(0, transferTag);
            returnedFresh = Math.Max(0, -transferTag);
            transferH = transfer * (transfer >= 0
                ? SpeciesThermodynamics.Enthalpy(crankcase, tk) : SpeciesThermodynamics.Enthalpy(masses, tc));
            transferCaseSource.Clear();
            transferCylinderSource.Clear();
        }
        else
        {
            dtT = transferDucts.Rates(y[transferOffset..], rate[transferOffset..],
                angle, caseDonor, k, transferDonor, transferCylinder,
                transferCaseSource, transferCylinderSource, deliveredFreshSpecies, incomingCylinderSource, out deliveredFresh,
                out returnedFresh, out transferWallHeat);
            transfer = SpeciesThermodynamics.TotalMass(transferCylinderSource[..N]);
            transferTag = transferCylinderSource[gas.Tag];
            transferH = transferCylinderSource[gas.Energy];
        }
        double exhaustMass = SpeciesThermodynamics.TotalMass(exhaustFlux[..N]);
        double exhaustTag = exhaustFlux[gas.Tag];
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
            rate[ReedDissipationIndex] = leaf.ModalDampingNsPerM *
                y[ReedVelocityIndex] * y[ReedVelocityIndex];
            // All distributed states (ducts and the modal leaf appended after them)
            // are converted from per-second to per-degree once in the shared tail.
        }
        double enteringTag = exhaustMass > 0 ? Fraction(exhaustTag, exhaustMass) : 0;
        double signedBulkOut = zoned
            ? (transfer - SpeciesThermodynamics.TotalMass(incomingCylinderSource[..N]) +
                (1 - jetExhaustShare) * Math.Min(0, exhaustMass)) /
                zones.Bulk.MassKg
            : 0;
        double signedJetOut = jetExhaustShare > 0 ? jetExhaustShare * Math.Min(0, exhaustMass) / zones.Jet.MassKg : 0;
        for (int i = 0; i < N; i++)
        {
            double fromTransfer = transferDucts is null
                ? transfer * (transfer >= 0 ? fractions[i] : masses[i] / mc)
                : transferCylinderSource[i];
            double taggedTransfer = transferDucts is null
                ? transfer >= 0 ? fromTransfer * fk : transfer * y[i] / mc
                : deliveredFreshSpecies[i] - (fresh > 0 ? returnedFresh * y[i] / fresh : 0);
            double taggedExhaust = exhaustMass >= 0 ? exhaustFlux[i] * enteringTag
                : fresh > 0 ? exhaustTag * y[i] / fresh : 0;
            double tagged = zoned ? deliveredFreshSpecies[i] + exhaustFlux[i] * enteringTag +
                signedBulkOut * (y[i] - y[JetOffset + i]) + signedJetOut * y[JetOffset + i] : taggedTransfer + taggedExhaust;
            rate[i] = tagged / dps;
            rate[Old + i] = (zoned ? fromTransfer + exhaustFlux[i] - tagged :
                fromTransfer - taggedTransfer + exhaustFlux[i] - taggedExhaust) / dps;
            rate[Case + i] = transferDucts is null
                ? (reedFlux[i] - fromTransfer) / dps
                : (reedFlux[i] + transferCaseSource[i]) / dps;
            rate[Outer + i] = (outerIntake[i] + outerExhaust[i]) / dps;
        }
        double workC = pc * piston.VolumeDerivativeM3PerDeg, workK = -pk * piston.VolumeDerivativeM3PerDeg;
        double heat = c.Thermal.HohenbergMultiplier * LossModels.HeatTransferCoefficient(vc, pc, tc, meanSpeed)
            * piston.WettedAreaM2 * (tc - c.Thermal.WallTemperatureK) / dps;
        rate[Uc] = ((transferDucts is null ? transferH : transferCylinderSource[gas.Energy]) + exhaustFlux[gas.Energy]) / dps - workC - heat;
        double dtZone = double.PositiveInfinity;
        if (zoned)
            dtZone = ApplyScavengingRates(y, rate, zones, incomingCylinderSource, deliveredFreshSpecies,
                vc, piston.VolumeDerivativeM3PerDeg * dps, signedBulkOut, signedJetOut);
        else if (c.Scavenging is not null)
            rate[JetOffset..].Clear();
        rate[Uk] = (reedFlux[gas.Energy] + (transferDucts is null ? -transferH : transferCaseSource[gas.Energy])) / dps - workK +
            (c.Reed.DynamicLeaf is { } activeLeaf
                ? pk * activeLeaf.EffectivePressureAreaM2 * y[ReedVelocityIndex] / dps : 0);
        rate[CaseTag] = (reedFlux[gas.Tag] + (transferDucts is null ? -transferTag : transferCaseSource[gas.Tag])) / dps;
        rate[Wc] = workC;
        rate[Wk] = workK;
        rate[Q] = heat;
        rate[FuelIn] = reedFlux[0] / dps;
        rate[Delivered] = deliveredFresh / dps;
        rate[TransferReturn] = returnedFresh / dps;
        rate[ExhaustReturn] = Math.Max(0, exhaustTag) / dps;
        rate[Short] = Math.Max(0, -exhaustTag) / dps;
        rate[OuterH] = (outerIntake[gas.Energy] + outerExhaust[gas.Energy]) / dps;
        rate[OuterTag] = (outerIntake[gas.Tag] + outerExhaust[gas.Tag]) / dps;
        rate[DuctHeat] = (intakeHeat + exhaustHeat + transferWallHeat) / dps;
        for (int i = IntakeOffset; i < rate.Length; i++) rate[i] /= dps;
        sample = new(angle, pc, tc, pk, tk, inletMass, transfer, -exhaustMass, vc, vk, fresh, mc,
            pReed, pExhaust)
        {
            ReedLiftM = c.Reed.DynamicLeaf is null ? 0 : y[ReedLiftIndex],
            ReedMapCd = reedMapTrace?.MapCd,
            ReedMapMassResidualKgPerS = reedMapTrace?.MapMassResidualKgPerS,
            ReedMapCapacityLimited = reedMapTrace?.MapCapacityLimited ?? false,
            ExhaustMapCd = exhaustMapTrace?.MapCd,
            ExhaustMapMassResidualKgPerS = exhaustMapTrace?.MapMassResidualKgPerS,
            ExhaustMapCapacityLimited = exhaustMapTrace?.MapCapacityLimited ?? false,
            ReedMapOutOfDomainSamples = reedMapTrace?.MapOutOfDomainSamples ?? 0,
            ExhaustMapOutOfDomainSamples = exhaustMapTrace?.MapOutOfDomainSamples ?? 0,
            JetMassKg = zoned ? zones.Jet.MassKg : null,
            JetTemperatureK = zoned && zones.Closure.JetVolumeM3 > 0 ? zones.Closure.JetTemperatureK : null,
            JetFreshExhaustKgPerS = zoned && c.Scavenging!.ExhaustJetAccess > 0
                ? -signedJetOut * zones.Jet.FreshTracerKg : null
        };
        return Math.Min(Math.Min(dtI, dtE), Math.Min(dtT, dtZone)) * c.Numerics.Courant * dps;
    }

    private void ProjectReedContact(Span<double> state)
    {
        if (c.Reed.DynamicLeaf is not { } leaf) return;
        double x = state[ReedLiftIndex], v = state[ReedVelocityIndex];
        double energyBefore = ReedDynamics.StoredEnergy(leaf, new(x, v));
        if (x <= 0) { state[ReedLiftIndex] = 0; if (v < 0) state[ReedVelocityIndex] = 0; }
        else if (x >= leaf.LimitM) { state[ReedLiftIndex] = leaf.LimitM; if (v > 0) state[ReedVelocityIndex] = 0; }
        if (state[ReedLiftIndex] != x || state[ReedVelocityIndex] != v)
        {
            double energyAfter = ReedDynamics.StoredEnergy(leaf,
                new(state[ReedLiftIndex], state[ReedVelocityIndex]));
            state[ReedImpactDissipationIndex] += Math.Max(0, energyBefore - energyAfter);
        }
    }

    private bool ShortenReedImpact(ReadOnlySpan<double> initial, ReadOnlySpan<double> candidate, ref double step)
    {
        if (c.Reed.DynamicLeaf is not { } leaf) return false;
        double x0 = initial[ReedLiftIndex], x1 = candidate[ReedLiftIndex];
        double fraction = x1 < 0 && x1 < x0 ? (0 - x0) / (x1 - x0) :
            x1 > leaf.LimitM && x1 > x0 ? (leaf.LimitM - x0) / (x1 - x0) : 1;
        if (fraction >= 1 || fraction <= 0 || fraction < 1e-4) return false;
        if (fraction < 1) { step *= Math.Max(fraction, 1e-8); return true; }
        return false;
    }


    internal static double ExhaustFreshFraction(double freshFraction, double extractionRatio) =>
        freshFraction * extractionRatio / (1 - freshFraction + freshFraction * extractionRatio);

    private static double Fraction(double part, double whole) => Math.Clamp(part / whole, 0, 1);
}
