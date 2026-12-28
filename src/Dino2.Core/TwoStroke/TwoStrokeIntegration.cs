using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;
using Dino2.Core.GasDynamics;
using Dino2.Core.Combustion;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    private TwoStrokeSample WithPhysicalTrace(TwoStrokeSample sample, ReadOnlySpan<double> state)
    {
        GasState? exhaustCell = observeVisuals ? gas.Decode(state.Slice(outletOffset + (outlet.Cells - 1) * Width, Width)) : null;
        return sample with
        {
            IntakeWallMeanTemperatureK = inlet.MeanWallTemperature(state.Slice(IntakeOffset, inlet.Size)),
            ExpansionWallMeanTemperatureK = outlet.MeanWallTemperature(state.Slice(outletOffset, outlet.Size)),
            TransferBranches = c.Numerics.TraceCalibrationChannels ? transferDucts?.ObserveBranches(state[transferOffset..]) : null,
            EnergyRates = default,
            CdDiagnostics = null,
            TransferJets = transferDucts?.ObserveJets(),
            TransferFaceAreas = observeVisuals ? transferDucts?.ObserveAreas() : null,
            ExhaustCellTemperatureK = exhaustCell?.Temperature,
            ExhaustCellSoundSpeedMPerS = exhaustCell is { } cell ? cell.SoundSpeed : null
        };
    }

    private TwoStrokePoint Run(bool trace, CancellationToken token, double[]? seed,
        out double[]? periodicState, out TwoStrokeConvergence? diagnostic, int? cycleLimit = null,
        int requiredPeriodicCycles = 2, long initialStepAttempts = 0, int completedCycleOffset = 0,
        int initialAcceptedSteps = 0, int initialRejectedSteps = 0)
    {
        var state = new double[dimension];
        var previous = new double[dimension];
        var twoCyclesAgo = new double[dimension];
        var k1 = new double[dimension];
        var k2 = new double[dimension];
        var k3 = new double[dimension];
        var k4 = new double[dimension];
        var predictor = new double[dimension];
        var midpoint = new double[dimension];
        var candidate = new double[dimension];
        Span<double> inventory = stackalloc double[N], finalInventory = stackalloc double[N];
        Span<double> composition = stackalloc double[N], chemistry = stackalloc double[N], errors = stackalloc double[N];
        var physical = new double[N];
        periodicState = null;
        diagnostic = null;
        if (seed is null) Initialize(state);
        else seed.CopyTo(state, 0);
        var initialBoundary = (double[])state.Clone();
        periodicState = (double[])initialBoundary.Clone();
        double periodic = double.PositiveInfinity;
        bool haveTwoCycleState = false;
        int streak = 0, totalSteps = initialAcceptedSteps, rejected = initialRejectedSteps;
        long attempts = initialStepAttempts;
        var cycleHistory = new List<TwoStrokeCycleDiagnostic>(c.Numerics.MaximumCycles);
        int maximumCycles = cycleLimit ?? c.Numerics.MaximumCycles;
        int firstCycle = completedCycleOffset + 1;
        int lastCycle = completedCycleOffset + maximumCycles;
        for (int cycle = firstCycle; cycle <= lastCycle; cycle++)
        {
            token.ThrowIfCancellationRequested();
            state.AsSpan(Wc, IntakeOffset - Wc).Clear();
            if (cdFaceNames.Length > 0)
                for (int face = 0; face < cdFaceNames.Length; face++)
                    state.AsSpan(CdExposureOffset + face * 2 * CdExposureScopeWidth + CdExposureScopeWidth,
                        CdExposureScopeWidth).Clear();
            if (knockIndex >= 0) state[knockIndex] = 0;
            if (boostAccumulatorIndex >= 0) state[boostAccumulatorIndex] = 0;
            if (c.AdvancedExhaust is not null)
                state.AsSpan(headerOffset + Width, exhaustPathPorts.Count).Clear();
            if (HasRadiatingExhaust)
            {
                state[RadiationEnergyIndex] = 0;
                state[RadiationFluxEnergyIndex] = 0;
                state[RadiationCorrectionIndex] = 0;
            }
            if (c.Reed.DynamicLeaf is not null)
            {
                state[ReedDissipationIndex] = 0;
                state[ReedImpactDissipationIndex] = 0;
                state[ReedEnergyCorrectionIndex] = 0;
                state[ReedEnergySignedCorrectionIndex] = 0;
                state[ReedSeatImpulseIndex] = 0;
                state[ReedStopImpulseIndex] = 0;
            }
            state.CopyTo(previous, 0);
            var initial = Inventory(state, inventory, out double initialMarker);
            double angle = open, peakP = 0, peakT = 0, trap = 0, trapMass = 0, removedMarker = 0;
            double? socResidual = null;
            Galindo2011CombustionEstimate? galindoEstimate = null;
            double supportReactionImpulse = 0;
            var trappedSpecies = default(SpeciesMasses);
            var residualSpecies = default(SpeciesMasses);
            observeCycleEnergy = streak == requiredPeriodicCycles - 1;
            CycleFlux cycleFlux = default;
            double fuelAtIgnition = 0, oxygenAtIgnition = 0, chemicalAtIgnition = 0;
            bool record = trace && observeCycleEnergy;
            captureNumericalAudit = record && observeNumericalAudit;
            if (captureNumericalAudit) ResetZoneNumericalAudit();
            numericalEvaluateCalls = 0;
            int rejectedAtCycleStart = rejected;
            var numericalAudit = captureNumericalAudit ? new TwoStrokeNumericalAuditBuilder() : null;
            var ductCourantScratch = numericalAudit is null
                ? Array.Empty<(string Duct, double Advective, double Acoustic)>()
                : new (string Duct, double Advective, double Acoustic)[2 + (transferDucts is not null ? c.IndependentTransfers!.Paths.Count : 0) + (exhaustBranches?.Count ?? 0)];
            var samples = new List<TwoStrokeSample>();
            TwoZoneState? entrainmentState = null;
            TwoZoneReunionDiagnostics? entrainmentReunion = null;
            var entrainmentTrace = new List<EntrainmentTraceSample>();
            double[]? entrainmentInitialSpecies = null;
            double entrainmentInitialFuel = 0, entrainmentFuelLimit = 0, entrainmentResidual = 0;
            double[]? entrainmentReactionDelta = null;
            var cdDomain = observeCycleEnergy && cdFaceNames.Length > 0
                ? cdFaceNames.ToDictionary(face => face, face => new TwoStrokeCdDomain(face, 0, 0, false))
                : null;
            List<DuctPressureFrame>? pressure = record && observeVisuals ? [] : null;
            void ObservePressure(bool last = false)
            {
                if (pressure is null || (pressure.Count > 0 &&
                    !c.Numerics.PressureSampleDue(pressure[^1].AngleDeg, angle, last))) return;
                pressure.Add(new(angle, inlet.StepM, inlet.ObservePressure(state.AsSpan(IntakeOffset, inlet.Size), reverse: false),
                    outlet.StepM, outlet.ObservePressure(state.AsSpan(outletOffset, outlet.Size), reverse: true))
                    { Transfers = transferDucts?.ObservePressure(state.AsSpan(transferOffset)) });
            }
            double nextSample = open, lastSample = double.NaN;
            void ObserveSample(TwoStrokeSample sample)
            {
                if (lastSample == sample.AngleDeg) return;
                lastSample = sample.AngleDeg;
                if (record) samples.Add(WithPhysicalTrace(sample, state));
                if (cdDomain is null || sample.CdDiagnostics is not { } diagnostics) return;
                foreach (var face in diagnostics)
                {
                    if (!face.Queried) continue;
                    var count = cdDomain[face.Face];
                    bool outside = face.OutOfDomainSamples > 0;
                    cdDomain[face.Face] = count with
                    {
                        QueriedSamples = count.QueriedSamples + 1,
                        OutsideDomainSamples = count.OutsideDomainSamples + (outside ? 1 : 0),
                        PlateauUsed = count.PlateauUsed || (outside && face.Face == "exhaust" &&
                            (face.FlowFromReservoir ? c.Exhaust.BlairCdaMap : c.Exhaust.BlairCdaReverseMap)
                                ?.Metadata.OutsidePolicy == BlairCdaOutsidePolicy.Plateau)
                    };
                }
            }
            int steps = 0;
            burning = false;
            burnFuel = 0;
            duration = nominalDuration;
            activeWiebeExponent = c.Combustion.WiebeExponent;
            activeWiebe = c.Combustion.Wiebe ?? new TwoStrokeWiebe(6.908, true);
            foreach (double end in events)
            {
                while (angle < end - 1e-10)
                {
                    if ((steps & 63) == 0) token.ThrowIfCancellationRequested();
                    double limit = Evaluate(angle, state, k1, out var first);
                    if ((record || cdDomain is not null) && angle >= nextSample - 1e-9)
                    {
                        ObserveSample(first);
                        ObservePressure();
                        nextSample = angle + 1;
                    }

                    double mechanicalStep = c.Reed.DynamicLeaf is { } leaf
                        ? dps / (80 * leaf.NaturalFrequencyHz) : double.PositiveInfinity;
                    double h = Math.Min(end - angle, Math.Min(mechanicalStep,
                        Math.Min(c.Numerics.MaximumStepDeg, .98 * limit)));
                    if (burning && angle < soc + duration)
                        h = Math.Min(h, soc + duration - angle);
                    TwoStrokeSample last;
                    double supportImpulseIncrement = 0;
                    CycleFlux energyIncrement = default;
                    string? cause = null;
                    ModelDomainException? interfaceDomain = null;
                    TwoStrokeEntrainmentStep? entrainmentCandidate = null;
                    while (true)
                    {
                        entrainmentCandidate = null;
                        if (++attempts > c.Numerics.EffectiveMaximumStepAttempts)
                            throw new WorkBudgetExceededException(
                                $"Se agotó el presupuesto configurable de {c.Numerics.EffectiveMaximumStepAttempts:N0} intentos de paso 2T en {rpm} RPM, ciclo {cycle}, ángulo {angle:G7}°. Se conserva la última sección EVO completa.",
                                TwoStrokeRestart.Create(c, rpm, open, cycle - 1, attempts - 1, totalSteps, rejected,
                                    periodicState ?? initialBoundary));
                        if (!double.IsFinite(h) || h <= 0 || (h < 1e-10 && h < end - angle))
                        {
                            if (customBlairProfile is { } profile)
                            {
                                var zones = ReadScavengingState(state, first.CylinderVolumeM3);
                                double sr = state[BlairProgressIndex];
                                var (displacement, bypass) = profile.Route(sr);
                                string Describe(ScavengingZoneState z, double volume, double temperature) =>
                                    $"m={z.MassKg:G17}; U={z.InternalEnergyJ:G17}; V={volume:G17}; T={temperature:G17}; tag={z.FreshTracerKg:G17}; especies=[{string.Join("|", z.SpeciesKg.Select(x => x.ToString("G17", System.Globalization.CultureInfo.InvariantCulture)))}]";
                                cause += $" h={h:G17}° límite inicial={limit:G17}° SR={sr:G17} D={displacement:G17} solicitudBypass={bypass:G17}; Jet({Describe(zones.Jet, zones.Closure.JetVolumeM3, zones.Closure.JetTemperatureK)}); Bulk({Describe(zones.Bulk, zones.Closure.BulkVolumeM3, zones.Closure.BulkTemperatureK)})";
                            }
                            if (interfaceDomain is not null) throw new ModelDomainException($"{rpm} RPM, ciclo {cycle}, {angle:G7}°: {interfaceDomain.Message}");
                            throw new NumericalStateException($"Paso 2T insuficiente ciclo {cycle} a {angle:G7}°: {cause} [pc={first.CylinderPressurePa:G5},tc={first.CylinderTemperatureK:G5},pk={first.CrankcasePressurePa:G5},tk={first.CrankcaseTemperatureK:G5},e={first.ExhaustOutKgPerS:G6},t={first.TransferKgPerS:G6},work={state[Wc]:G6},q={state[Q]:G6}]");
                        }
                        try
                        {
                            if (c.Numerics.Integrator == TwoStrokeIntegrator.Heun)
                            {
                                for (int i = 0; i < dimension; i++) predictor[i] = state[i] + h * k1[i];
                                double stageLimit = Evaluate(angle + h, predictor, k2, out last);
                                if (h > stageLimit)
                                {
                                    cause = $"límite de la etapa Heun={stageLimit:G17}° frente a h={h:G17}°";
                                    h = Math.Min(h / 2, .98 * stageLimit);
                                    rejected++;
                                    continue;
                                }
                                if (observeCycleEnergy)
                                    energyIncrement = (h / (2 * dps)) * (first.EnergyRates + last.EnergyRates);
                                supportImpulseIncrement = h / dps * .5 *
                                    (first.SupportReactionForceN + last.SupportReactionForceN);
                                for (int i = 0; i < dimension; i++) candidate[i] = state[i] + h * .5 * (k1[i] + k2[i]);
                                if (ShortenReedImpact(state, candidate, ref h)) { rejected++; continue; }
                                if (c.Reed.DynamicLeaf is { } energyLeaf)
                                {
                                    double initialEnergy = energyLeaf.StoredEnergyTotalJ(
                                        new(state[ReedLiftIndex], state[ReedVelocityIndex]));
                                    double finalEnergy = energyLeaf.StoredEnergyTotalJ(
                                        new(candidate[ReedLiftIndex], candidate[ReedVelocityIndex]));
                                    double pressureWork = h * energyLeaf.TotalPressureAreaM2 / dps * .5 *
                                        ((first.IntakeValvePressurePa - first.CrankcasePressurePa) * state[ReedVelocityIndex] +
                                         (last.IntakeValvePressurePa - last.CrankcasePressurePa) * predictor[ReedVelocityIndex]);
                                    double damping = candidate[ReedDissipationIndex] - state[ReedDissipationIndex];
                                    double correction = finalEnergy - initialEnergy + damping - pressureWork;
                                    candidate[Uk] -= correction;
                                    candidate[ReedEnergyCorrectionIndex] += Math.Abs(correction);
                                    candidate[ReedEnergySignedCorrectionIndex] += correction;
                                }
                            }
                            else
                            {
                                for (int i = 0; i < dimension; i++) midpoint[i] = state[i] + .5 * h * k1[i];
                                double stageLimit = Evaluate(angle + .5 * h, midpoint, k2, out var stage2);
                                if (h > 2 * stageLimit) { h = Math.Min(h / 2, 1.96 * stageLimit); rejected++; continue; }
                                for (int i = 0; i < dimension; i++) midpoint[i] = state[i] + .5 * h * k2[i];
                                stageLimit = Math.Min(stageLimit, Evaluate(angle + .5 * h, midpoint, k3, out var stage3));
                                if (h > 2 * stageLimit) { h = Math.Min(h / 2, 1.96 * stageLimit); rejected++; continue; }
                                for (int i = 0; i < dimension; i++) predictor[i] = state[i] + h * k3[i];
                                stageLimit = Math.Min(stageLimit, Evaluate(angle + h, predictor, k4, out last));
                                if (h > stageLimit) { h = Math.Min(h / 2, .98 * stageLimit); rejected++; continue; }
                                for (int i = 0; i < dimension; i++)
                                    candidate[i] = state[i] + h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
                                if (ShortenReedImpact(state, candidate, ref h)) { rejected++; continue; }
                                if (observeCycleEnergy)
                                    energyIncrement = (h / (6 * dps)) * (first.EnergyRates +
                                        2 * stage2.EnergyRates + 2 * stage3.EnergyRates + last.EnergyRates);
                                supportImpulseIncrement = h / (6 * dps) *
                                    (first.SupportReactionForceN + 2 * stage2.SupportReactionForceN +
                                     2 * stage3.SupportReactionForceN + last.SupportReactionForceN);
                                if (c.Reed.DynamicLeaf is { } energyLeaf)
                                {
                                    double initialEnergy = energyLeaf.StoredEnergyTotalJ(
                                        new(state[ReedLiftIndex], state[ReedVelocityIndex]));
                                    double finalEnergy = energyLeaf.StoredEnergyTotalJ(
                                        new(candidate[ReedLiftIndex], candidate[ReedVelocityIndex]));
                                    double pressureWork = h * energyLeaf.TotalPressureAreaM2 / (6 * dps) *
                                        ((first.IntakeValvePressurePa - first.CrankcasePressurePa) * state[ReedVelocityIndex] +
                                         2 * (stage2.IntakeValvePressurePa - stage2.CrankcasePressurePa) *
                                             (state[ReedVelocityIndex] + .5 * h * k1[ReedVelocityIndex]) +
                                         2 * (stage3.IntakeValvePressurePa - stage3.CrankcasePressurePa) *
                                             (state[ReedVelocityIndex] + .5 * h * k2[ReedVelocityIndex]) +
                                         (last.IntakeValvePressurePa - last.CrankcasePressurePa) * predictor[ReedVelocityIndex]);
                                    double damping = candidate[ReedDissipationIndex] - state[ReedDissipationIndex];
                                    double correction = finalEnergy - initialEnergy + damping - pressureWork;
                                    candidate[Uk] -= correction;
                                    candidate[ReedEnergyCorrectionIndex] += Math.Abs(correction);
                                    candidate[ReedEnergySignedCorrectionIndex] += correction;
                                }
                            }
                            if (entrainmentState is not null)
                            {
                                if (Math.Max(Math.Abs(first.TransferKgPerS), Math.Abs(last.TransferKgPerS)) > 1e-10 ||
                                    Math.Max(Math.Abs(first.ExhaustOutKgPerS), Math.Abs(last.ExhaustOutKgPerS)) > 1e-10)
                                    throw new ModelDomainException("Entrainment 2T requiere flujo de transfer y escape nulo desde SOC hasta EVO.");
                                entrainmentCandidate = AdvanceEntrainment(entrainmentState, angle, h,
                                    entrainmentResidual, entrainmentInitialFuel);
                                if (entrainmentCandidate.Error > 1)
                                {
                                    cause = $"error local entrainment={entrainmentCandidate.Error:G5}";
                                    h *= Math.Clamp(.9 * Math.Pow(1 / entrainmentCandidate.Error, .2), .2, .8);
                                    rejected++;
                                    continue;
                                }
                                entrainmentCandidate.State.Validate();
                                for (int i = 0; i < N; i++)
                                {
                                    candidate[i] = 0;
                                    candidate[Old + i] = entrainmentCandidate.State.UnburnedSpeciesKg[i] +
                                        entrainmentCandidate.State.BurnedSpeciesKg[i];
                                }
                                candidate[Uc] = entrainmentCandidate.State.UnburnedInternalEnergyJ +
                                    entrainmentCandidate.State.BurnedInternalEnergyJ;
                                candidate[Wc] = state[Wc] + entrainmentCandidate.PistonWorkJ;
                                candidate[Q] = state[Q] + entrainmentCandidate.WallHeatJ;
                            }
                            if (HasRadiatingExhaust) CorrectRadiationEnergy(state, candidate);
                            ProjectReedContact(candidate);
                            ValidateAccepted(angle + h, candidate);
                            break;
                        }
                        catch (NumericalStateException ex) { cause = ex.Message; h /= 2; rejected++; }
                        catch (ModelDomainException ex) { interfaceDomain = ex; h /= 2; rejected++; }
                    }

                    (state, candidate) = (candidate, state);
                    if (entrainmentCandidate is not null)
                    {
                        entrainmentState = entrainmentCandidate.State;
                        entrainmentTrace.Add(entrainmentCandidate.Sample);
                        peakP = Math.Max(peakP, entrainmentCandidate.Sample.PressurePa);
                        peakT = Math.Max(peakT, Math.Max(entrainmentCandidate.Sample.UnburnedTemperatureK,
                            entrainmentCandidate.Sample.BurnedTemperatureK));
                    }
                    supportReactionImpulse += supportImpulseIncrement;
                    if (observeCycleEnergy) cycleFlux += energyIncrement;
                    peakP = Math.Max(peakP, Math.Max(first.CylinderPressurePa, last.CylinderPressurePa));
                    peakT = Math.Max(peakT, Math.Max(first.CylinderTemperatureK, last.CylinderTemperatureK));
                    angle += h;
                    if (numericalAudit is not null)
                    {
                        int ductCount = CopyDuctCourantNumbers(state, h / dps, ductCourantScratch);
                        numericalAudit.Add(h, dps, ductCourantScratch, ductCount);
                    }
                    steps++;
                    totalSteps++;
                }

                angle = end;
                if (end == close)
                {
                    trap = SpeciesThermodynamics.TotalMass(state.AsSpan(0, N));
                    trapMass = trap + SpeciesThermodynamics.TotalMass(state.AsSpan(Old, N));
                    for (int i = 0; i < N; i++) composition[i] = state[i] + state[Old + i];
                    trappedSpecies = SpeciesMasses.From(composition);
                    residualSpecies = SpeciesMasses.From(state.AsSpan(Old, N));
                }

                if (end == soc)
                {
                    MergeScavengingZones(state);
                    removedMarker = SpeciesThermodynamics.TotalMass(state.AsSpan(0, N));
                    for (int i = 0; i < N; i++)
                    {
                        state[Old + i] += state[i];
                        state[i] = 0;
                    }
                    fuelAtIgnition = state[Old];
                    oxygenAtIgnition = state[Old + 1];
                    if (observeCycleEnergy) chemicalAtIgnition = ProjectSpecies(state.AsSpan(Old, N), OxidationPotential);
                    burnFuel = c.Combustion.EffectiveBurnFraction * Math.Max(0,
                        Math.Min(state[Old], state[Old + 1] / -SpeciesThermodynamics.ReactionMassRatio(1)));
                    if (partialReaction is not null && c.Combustion.BurnFraction > 0)
                    {
                        double cylinderMass = SpeciesThermodynamics.TotalMass(state.AsSpan(Old, N));
                        double carryover = 1 - removedMarker * (1 - c.Combustion.PartialOxidation!.InletResidualMassFraction) / cylinderMass;
                        if (carryover is < -1e-10 or > .30)
                            throw new ModelDomainException($"{rpm} RPM: residual total al encendido {carryover:G5}; UV parcial admite 0–0,30.");
                        RestrictedOxidation.Reaction(state[Old], state[Old + 1], partialReaction);
                        burnFuel = c.Combustion.EffectiveBurnFraction * state[Old];
                        burnSeedHeatPerKg = RestrictedOxidation.FormationRelease(partialReaction);
                        socResidual = Math.Max(0, carryover);
                    }
                    if (c.TurbulentCombustion is { } turb)
                    {
                        // Duración reducida experimental desde el estado al encendido
                        // (Old ya contiene la carga atrapada fusionada en este punto).
                        var trapped = state.AsSpan(Old, N);
                        double trappedMass = SpeciesThermodynamics.TotalMass(trapped);
                        double tempSoc = SpeciesThermodynamics.Temperature(trapped, state[Uc]);
                        double volSoc = SliderCrank.At(c.Geometry, soc).VolumeM3;
                        double pressSoc = trappedMass * SpeciesThermodynamics.GasConstant(trapped) * tempSoc / volSoc;
                        double phiTrap = state[Old] > 0
                            ? SpeciesThermodynamics.StoichiometricAfr / Math.Max(1e-12, (state[Old + 1] / 0.2314) / state[Old])
                            : 1.0;
                        double residualEst = trappedMass > 0
                            ? Math.Clamp(1 - removedMarker / trappedMass, 0, 1) : 0;
                        duration = TurbulentBurn2T.Estimate(c.Geometry, rpm, tempSoc, pressSoc,
                            phiTrap, residualEst, turb).DurationDeg;
                    }
                    if (c.Combustion.Correlation == TwoStrokeCombustionCorrelation.Galindo2011Global &&
                        c.Combustion.BurnFraction > 0 && !c.DryMotoring)
                    {
                        double trappedMass = SpeciesThermodynamics.TotalMass(state.AsSpan(Old, N));
                        // The source correlation uses density at spark timing. Between spark
                        // and SOC this trapped charge is closed, so its mass is unchanged.
                        double sparkVolume = SliderCrank.At(c.Geometry, 360 - c.Combustion.AdvanceDeg).VolumeM3;
                        double densityAtSpark = trappedMass / sparkVolume;
                        double residualEst = trappedMass > 0
                            ? Math.Clamp(1 - removedMarker / trappedMass, 0, 1) : 0;
                        galindoEstimate = Galindo2011Combustion.Estimate(densityAtSpark, meanSpeed,
                            c.Combustion.AdvanceDeg, residualEst);
                        duration = galindoEstimate.DurationDeg;
                        activeWiebeExponent = galindoEstimate.WiebeExponent;
                        activeWiebe = new TwoStrokeWiebe(6.9, false);
                        burnFuel = c.Combustion.BurnFraction * activeWiebe.EndFraction * Math.Max(0,
                            Math.Min(state[Old], state[Old + 1] / -SpeciesThermodynamics.ReactionMassRatio(1)));
                    }
                    if (c.Knock is not null)
                    {
                        var trappedNow = state.AsSpan(Old, N);
                        knockSocT = SpeciesThermodynamics.Temperature(trappedNow, state[Uc]);
                        knockSocP = SpeciesThermodynamics.TotalMass(trappedNow) * SpeciesThermodynamics.GasConstant(trappedNow) *
                            knockSocT / SliderCrank.At(c.Geometry, soc).VolumeM3;
                        knockGammaU = SpeciesThermodynamics.Gamma(trappedNow, knockSocT);
                    }
                    if (c.TwoZoneEntrainment is { } zoneParameters)
                    {
                        var charge = state.AsSpan(Old, N);
                        double trappedMass = SpeciesThermodynamics.TotalMass(charge);
                        double temperature = SpeciesThermodynamics.Temperature(charge, state[Uc]);
                        double volume = SliderCrank.At(c.Geometry, soc).VolumeM3;
                        double height = volume / (Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4);
                        double kernel = zoneParameters.KernelRadiusToBore * c.Geometry.BoreM;
                        entrainmentInitialSpecies = charge.ToArray();
                        entrainmentInitialFuel = charge[0];
                        entrainmentFuelLimit = Math.Min(charge[0], charge[1] / -SpeciesThermodynamics.ReactionMassRatio(1));
                        entrainmentResidual = Math.Clamp((charge[3] + charge[4]) / Math.Max(1e-30, trappedMass), 0, .2);
                        entrainmentState = TwoZoneState.InitializeWithKernel(charge, temperature, volume,
                            new(c.Geometry.BoreM, height), Math.Max(0, height - Math.Min(kernel, .001)),
                            new(zoneParameters.TurbulenceToMeanPistonSpeed, zoneParameters.IntegralScaleToBore,
                                zoneParameters.KernelRadiusToBore, zoneParameters.GeometryIntervals));
                        entrainmentReactionDelta = new double[N];
                        burnFuel = entrainmentFuelLimit;
                        burning = false;
                    }
                    else burning = burnFuel > 0;
                }

                if (Math.Abs(end - (open + 360)) < 1e-9 && entrainmentState is not null)
                {
                    entrainmentState.Validate();
                    entrainmentReunion = TwoZoneThermodynamics.MeasureConservativeReunion(entrainmentState,
                        SliderCrank.At(c.Geometry, end).VolumeM3);
                    for (int i = 0; i < N; i++)
                        entrainmentReactionDelta![i] = state[Old + i] - entrainmentInitialSpecies![i];
                    burnFuel = Math.Max(0, entrainmentInitialFuel - state[Old]);
                    entrainmentState = null;
                    burning = false;
                }

                Evaluate(angle, state, k1, out var sample);
                if (record || cdDomain is not null)
                {
                    ObserveSample(sample);
                    ObservePressure(last: angle >= open + 360 - 1e-9);
                    nextSample = angle + 1;
                }
            }

            double finalVolume = SliderCrank.At(c.Geometry, open + 360).VolumeM3;
            CylinderComposition(open + 360, state, finalVolume, composition, out _);
            for (int i = 0; i < N; i++)
            {
                chemistry[i] = entrainmentReactionDelta is null ? composition[i] - state[Old + i] : entrainmentReactionDelta[i];
                state[Old + i] = composition[i];
            }
            double final = Inventory(state, finalInventory, out double finalMarker);
            var (residual, dominant) = PeriodicError(previous, state);
            var (periodTwoResidual, periodTwoDominant) = haveTwoCycleState
                ? PeriodicError(twoCyclesAgo, state) : (double.NaN, (string?)null);
            double exhaustEnergyDelta = 0, exhaustEnergyScale = 0, maxExhaustEnergyRelativeDelta = 0;
            double exhaustMassBefore = 0, exhaustMassAfter = 0, exhaustTemperatureBefore = 0, exhaustTemperatureAfter = 0;
            double exhaustPressureBefore = 0, exhaustPressureAfter = 0;
            int exhaustEnergyWorstCell = -1;
            for (int cell = 0; cell < outlet.Cells; cell++)
            {
                int cellOffset = outletOffset + cell * Width;
                int energyIndex = cellOffset + gas.Energy;
                double volume = outlet.Volume(cell);
                double beforeEnergy = previous[energyIndex] * volume, afterEnergy = state[energyIndex] * volume;
                exhaustEnergyDelta += afterEnergy - beforeEnergy;
                exhaustEnergyScale += Math.Max(Math.Abs(beforeEnergy), Math.Abs(afterEnergy));
                double relative = Math.Abs(afterEnergy - beforeEnergy) /
                    Math.Max(1e-8, Math.Max(Math.Abs(beforeEnergy), Math.Abs(afterEnergy)));
                if (relative > maxExhaustEnergyRelativeDelta)
                { maxExhaustEnergyRelativeDelta = relative; exhaustEnergyWorstCell = cell + 1; }
                var beforeGas = gas.Decode(previous.AsSpan(cellOffset, Width));
                var afterGas = gas.Decode(state.AsSpan(cellOffset, Width));
                double beforeMass = SpeciesThermodynamics.TotalMass(previous.AsSpan(cellOffset, N)) * volume;
                double afterMass = SpeciesThermodynamics.TotalMass(state.AsSpan(cellOffset, N)) * volume;
                exhaustMassBefore += beforeMass; exhaustMassAfter += afterMass;
                exhaustTemperatureBefore += beforeMass * beforeGas.Temperature;
                exhaustTemperatureAfter += afterMass * afterGas.Temperature;
                exhaustPressureBefore += volume * beforeGas.Pressure;
                exhaustPressureAfter += volume * afterGas.Pressure;
            }
            double exhaustMeanTemperatureBefore = exhaustMassBefore > 0 ? exhaustTemperatureBefore / exhaustMassBefore : 0;
            double exhaustMeanTemperatureAfter = exhaustMassAfter > 0 ? exhaustTemperatureAfter / exhaustMassAfter : 0;
            double exhaustVolume = 0;
            for (int cell = 0; cell < outlet.Cells; cell++) exhaustVolume += outlet.Volume(cell);
            double reedEnergyDelta = 0;
            if (c.Reed.DynamicLeaf is { } cycleLeaf)
                reedEnergyDelta = cycleLeaf.StoredEnergyTotalJ(
                    new(state[ReedLiftIndex], state[ReedVelocityIndex])) - cycleLeaf.StoredEnergyTotalJ(
                    new(previous[ReedLiftIndex], previous[ReedVelocityIndex]));
            double radiationClosure = HasRadiatingExhaust ? state[RadiationFluxEnergyIndex] + state[RadiationEnergyIndex] : 0;
            double cycleEnergyResidual = final - initial + state[Wc] + state[Wk] + state[Q] -
                state[OuterH] - state[DuctHeat] + (c.Reed.DynamicLeaf is null ? 0 :
                    state[ReedDissipationIndex] + state[ReedImpactDissipationIndex]) + radiationClosure;
            cycleHistory.Add(new(cycle, residual, double.IsFinite(periodTwoResidual) ? periodTwoResidual : null,
                dominant, exhaustEnergyDelta, exhaustEnergyScale > 0 ?
                    Math.Abs(exhaustEnergyDelta) / exhaustEnergyScale : 0, exhaustEnergyWorstCell,
                exhaustMassAfter - exhaustMassBefore,
                exhaustMeanTemperatureAfter - exhaustMeanTemperatureBefore,
                exhaustVolume > 0 ? (exhaustPressureAfter - exhaustPressureBefore) / exhaustVolume : 0,
                reedEnergyDelta,
                c.Reed.DynamicLeaf is null ? 0 : state[ReedDissipationIndex],
                c.Reed.DynamicLeaf is null ? 0 : state[ReedImpactDissipationIndex],
                c.Reed.DynamicLeaf is null ? 0 : state[ReedEnergyCorrectionIndex],
                c.Reed.DynamicLeaf is null ? 0 : state[ReedEnergySignedCorrectionIndex],
                state[OuterH], state[DuctHeat],
                cycleEnergyResidual + (c.Reed.DynamicLeaf is null ? 0 : state[ReedEnergySignedCorrectionIndex]),
                cycleEnergyResidual));
            // Preserve the last complete cycle boundary even when the finite run does not converge.
            // A validated diagnostic continuation can then distinguish a long transient from a
            // stationary attractor without silently reinitializing the coupled network.
            periodicState = (double[])state.Clone();
            diagnostic = new(cycle, residual, double.IsFinite(periodic) ? periodic : null, dominant, totalSteps, rejected)
            {
                PeriodTwoResidual = double.IsFinite(periodTwoResidual) ? periodTwoResidual : null,
                PeriodTwoDominant = periodTwoDominant,
                History = cycleHistory.ToArray()
            };
            previous.CopyTo(twoCyclesAgo, 0);
            haveTwoCycleState = true;
            periodic = residual;
            streak = periodic <= c.Numerics.PeriodicTolerance ? streak + 1 : 0;
            if (streak >= requiredPeriodicCycles)
            {
                // Compare every species independently against stoichiometric reaction extents.
                double co = (chemistry[5] - burnFuel * ReactionRatio(5)) /
                    SpeciesThermodynamics.MolecularWeight(5);
                double h2 = (chemistry[6] - burnFuel * ReactionRatio(6)) /
                    SpeciesThermodynamics.MolecularWeight(6);
                for (int i = 0; i < N; i++)
                {
                    double nu = i switch { 1 => .5 * (co + h2), 3 => -co, 4 => -h2, 5 => co, 6 => h2, _ => 0 };
                    double expected = burnFuel * ReactionRatio(i) +
                        nu * SpeciesThermodynamics.MolecularWeight(i);
                    errors[i] = finalInventory[i] - inventory[i] - state[Outer + i] - expected;
                    physical[i] = finalInventory[i] - inventory[i] - state[Outer + i];
                }

                double Element(int element)
                {
                    double sum = 0;
                    for (int i = 0; i < N; i++) sum += physical[i] * SpeciesThermodynamics.ElementMassFraction(i, element);
                    return sum;
                }
                var balance = new TwoStrokeBalance(physical.Sum(), SpeciesMasses.From(errors), Element(0), Element(1),
                    Element(2), Element(3), final - initial + state[Wc] + state[Wk] + state[Q] - state[OuterH] - state[DuctHeat] +
                        (c.Reed.DynamicLeaf is null ? 0 : state[ReedDissipationIndex] + state[ReedImpactDissipationIndex]) + radiationClosure,
                    finalMarker - initialMarker + removedMarker - state[OuterTag])
                {
                    ReedDissipatedEnergyJ = c.Reed.DynamicLeaf is null ? 0 : state[ReedDissipationIndex] + state[ReedImpactDissipationIndex],
                    ReedViscousDissipationJ = c.Reed.DynamicLeaf is null ? 0 : state[ReedDissipationIndex],
                    ReedImpactDissipationJ = c.Reed.DynamicLeaf is null ? 0 : state[ReedImpactDissipationIndex],
                    ReedEnergyProjectionJ = c.Reed.DynamicLeaf is null ? 0 : state[ReedEnergyCorrectionIndex],
                    ReedEnergyProjectionSignedJ = c.Reed.DynamicLeaf is null ? 0 : state[ReedEnergySignedCorrectionIndex],
                    ReedSeatImpulseNs = c.Reed.DynamicLeaf is null ? 0 : state[ReedSeatImpulseIndex],
                    ReedStopImpulseNs = c.Reed.DynamicLeaf is null ? 0 : state[ReedStopImpulseIndex],
                    SupportReactionImpulseNs = supportReactionImpulse,
                    RadiatedAcousticEnergyJ = HasRadiatingExhaust ? state[RadiationEnergyIndex] : 0,
                    AcousticEnergyQuadratureCorrectionJ = HasRadiatingExhaust ? state[RadiationCorrectionIndex] : 0,
                    DuctWallHeatJ = state[DuctHeat]
                };
                double work = state[Wc] + state[Wk], volume = c.Geometry.DisplacementM3;
                double shaft = work - c.FrictionMepPa(peakP, meanSpeed, rpm) * volume;
                double power = shaft * rpm / 60;
                double reference = volume * c.Intake.PressurePa /
                    (SpeciesThermodynamics.GasConstant(freshMixture) * c.Intake.TemperatureK);
                double supplied = state[Delivered] + state[ExhaustReturn];
                periodicState = state;
                return new TwoStrokePoint(rpm, work * rpm / 60, power, shaft / (2 * Math.PI), work / volume, shaft / volume,
                    state[Wc], state[Wk], state[Q], state[FuelIn], burnFuel,
                    power > 0 ? state[FuelIn] * rpm / 60 * 3.6e9 / power : null, state[Delivered], state[TransferReturn],
                    trap, state[Short], state[ExhaustReturn], state[Delivered] / reference,
                    supplied > 0 ? trap / supplied : null, trap / trapMass, trap / reference,
                    trapMass - trap, trappedSpecies, residualSpecies, peakP, peakT, cycle, steps, totalSteps, rejected, periodic, balance, samples.AsReadOnly())
                {
                    CdExposure = BuildCdExposure(state), DuctPressure = pressure?.AsReadOnly(),
                    CdDomain = cdDomain is null ? null : Array.AsReadOnly(cdDomain.Values.ToArray()),
                    NumericalAudit = numericalAudit?.Build(rejected - rejectedAtCycleStart, numericalEvaluateCalls,
                        zoneNegativeReadCount, zoneNegativeMassReadSumKg, zoneMaximumNegativeReadKg,
                        acceptedZoneProjectionCount, acceptedZoneProjectedMassKg, maximumAcceptedZoneProjectionKg,
                        projectedFreshMarkerKg, projectedZoneSpeciesKg),
                    CombustionPhases = burnFuel > 0 ? c.TwoZoneEntrainment is not null
                        ? EntrainmentPhaseAngles(entrainmentFuelLimit, entrainmentTrace)
                        : CombustionPhaseAngles() : null,
                    CombustionCorrelation = galindoEstimate is null ? null : new(
                        nameof(TwoStrokeCombustionCorrelation.Galindo2011Global), Galindo2011Combustion.Reference,
                        galindoEstimate.DensityAtSparkKgM3, galindoEstimate.MeanPistonSpeedMPerS,
                        galindoEstimate.ResidualFraction, galindoEstimate.DurationDeg,
                        galindoEstimate.WiebeExponent, galindoEstimate.Warnings),
                    EntrainmentTrace = c.TwoZoneEntrainment is null ? null : entrainmentTrace.AsReadOnly(),
                    EntrainmentReunion = entrainmentReunion,
                    KnockIntegral = knockIndex >= 0 ? state[knockIndex] : null,
                    ExhaustBranchMassKg = c.AdvancedExhaust is null ? null
                        : state.AsSpan(headerOffset + Width, exhaustPathPorts.Count).ToArray(),
                    BoostFreshMassKg = boostAccumulatorIndex >= 0 ? state[boostAccumulatorIndex] : null,
                    ChargeIndicators = new(reference, reference * (volume + clearance) / volume,
                        cycleFlux.FreshMetered, cycleFlux.FreshThroughReed,
                        transferDucts is null ? cycleFlux.TransferVolumeAtCylinder / volume : null,
                        cycleFlux.ExhaustOutMass > 0 ? cycleFlux.ExhaustOutMassTemperature / cycleFlux.ExhaustOutMass : null,
                        trap, state[Delivered], state[TransferReturn], state[Short], state[ExhaustReturn]),
                    CycleEnergy = BuildCycleEnergy(cycleFlux, state, inventory, finalInventory, chemistry,
                        final - initial, fuelAtIgnition, oxygenAtIgnition, chemicalAtIgnition,
                        balance.ReedDissipatedEnergyJ, radiationClosure, peakP),
                    TailSpecies = cycleFlux.TailSpecies,
                    Oxidation = socResidual is double carryover
                        ? new(carryover, burnFuel * burnSeedHeatPerKg,
                            RestrictedOxidation.FormationRelease(chemistry))
                        : null
                };
            }
        }
        throw new CycleConvergenceException($"2T a {rpm} RPM: cambio {periodic:E3} tras {maximumCycles} ciclos. Componente dominante: {diagnostic?.Dominant}.");
    }

    private void ValidateAccepted(double angle, Span<double> state)
    {
        if (HasRadiatingExhaust && (!double.IsFinite(state[RadiationStateIndex] + state[RadiationEnergyIndex] + state[RadiationFluxEnergyIndex]) ||
            state[RadiationEnergyIndex] < 0))
            throw new NumericalStateException("Estado de memoria o energía radiativa no finito/negativo.");
        if (HasRadiatingExhaust && !double.IsFinite(state[RadiationCorrectionIndex]))
            throw new NumericalStateException("Corrección de cuadratura acústica no finita.");
        if (cdFaceNames.Length > 0 && state.Slice(CdExposureOffset).ToArray().Any(value => !double.IsFinite(value) || value < 0))
            throw new NumericalStateException("La integración de exposición Cd produjo una cuenta negativa o no finita.");
        if (c.Reed.DynamicLeaf is { } leaf)
        {
            double lift = state[ReedLiftIndex], velocity = state[ReedVelocityIndex];
            if (!double.IsFinite(lift) || !double.IsFinite(velocity) || lift < 0 || lift > leaf.LimitM ||
                (lift == 0 && velocity < 0) || (lift == leaf.LimitM && velocity > 0))
                throw new NumericalStateException($"Contacto unilateral de lámina inválido en {angle:G7}°: q={lift:G7} m, v={velocity:G7} m/s.");
        }
        Span<double> masses = stackalloc double[N];
        CylinderComposition(angle, state, SliderCrank.At(c.Geometry, angle).VolumeM3, masses, out _);
        if (c.UsesBlairScavenging && !(state[BlairProgressIndex] >= 0 && double.IsFinite(state[BlairProgressIndex])))
            throw new NumericalStateException("Progreso de barrido Blair 1990 inválido.");
        if (HasScavengingZones)
        {
            ProjectZoneRoundoff(state);
            FuseDepletedBulkZone(state);
        }
        if (HasScavengingZones && !burning && angle <= soc)
            _ = ReadScavengingState(state, SliderCrank.At(c.Geometry, angle).VolumeM3);
        var crankcase = state.Slice(Case, N);
        SpeciesThermodynamics.Temperature(crankcase, state[Uk], c.Intake.TemperatureK);
        inlet.Validate(state.Slice(IntakeOffset, inlet.Size));
        outlet.Validate(state.Slice(outletOffset, outlet.Size));
        if (transferDucts is not null) transferDucts.Validate(state[transferOffset..]);
        if (exhaustBranches is not null)
            exhaustBranches.Validate(state.Slice(exhaustBranchOffset, exhaustBranches.Size));
        if (c.AdvancedExhaust is not null)
            gas.ValidateMixture(state.Slice(headerOffset, Width));
    }

    private void CorrectRadiationEnergy(ReadOnlySpan<double> initial, Span<double> final)
    {
        if (outlet.Radiation is not { } radiation) return;
        double acousticWork = -(final[RadiationFluxEnergyIndex] - initial[RadiationFluxEnergyIndex]);
        double storageChange = radiation.StoredEnergy(final[RadiationStateIndex]) -
            radiation.StoredEnergy(initial[RadiationStateIndex]);
        double radiated = initial[RadiationEnergyIndex] + acousticWork - storageChange;
        if (radiated < 0)
            throw new NumericalStateException($"La cuadratura acústica pasiva produce radiación negativa ({radiated:E6} J); reduzca el paso.");
        double quadratureCorrection = radiated - final[RadiationEnergyIndex];
        final[RadiationEnergyIndex] = radiated;
        final[RadiationCorrectionIndex] += quadratureCorrection;
    }

    private double Inventory(ReadOnlySpan<double> state, Span<double> species, out double marker)
    {
        for (int i = 0; i < N; i++) species[i] = state[i] + state[Old + i] + state[Case + i];
        double energy = state[Uc] + state[Uk], fresh = state[CaseTag] + SpeciesThermodynamics.TotalMass(state[..N]);
        AddDuct(inlet, state[IntakeOffset..], species, ref energy, ref fresh);
        AddDuct(outlet, state[outletOffset..], species, ref energy, ref fresh);
        transferDucts?.AddInventory(state[transferOffset..], species, ref energy, ref fresh);
        exhaustBranches?.AddInventory(state.Slice(exhaustBranchOffset, exhaustBranches.Size), species, ref energy, ref fresh);
        if (c.AdvancedExhaust is not null)
        {
            for (int i = 0; i < N; i++) species[i] += state[headerOffset + i];
            energy += state[headerOffset + gas.Energy];
            fresh += state[headerOffset + gas.Tag];
        }
        if (c.Reed.DynamicLeaf is { } leaf)
            energy += leaf.StoredEnergyTotalJ(new(state[ReedLiftIndex], state[ReedVelocityIndex]));
        if (outlet.Radiation is { } radiation) energy += radiation.StoredEnergy(state[RadiationStateIndex]);
        marker = fresh;
        return energy;
    }

    private void AddDuct(TwoStrokeDuct duct, ReadOnlySpan<double> tube, Span<double> species, ref double energy, ref double fresh)
    {
        for (int cell = 0; cell < duct.Cells; cell++)
        {
            double v = duct.Volume(cell);
            var state = tube.Slice(cell * Width, Width);
            for (int i = 0; i < N; i++) species[i] += state[i] * v;
            energy += state[gas.Energy] * v;
            fresh += state[gas.Tag] * v;
        }
        for (int cell = 0; cell < duct.ExteriorCells; cell++)
        {
            double v = duct.ExteriorVolume(cell);
            var state = tube.Slice(duct.PipeSize + cell * Width, Width);
            for (int i = 0; i < N; i++) species[i] += state[i] * v;
            energy += state[gas.Energy] * v;
            fresh += state[gas.Tag] * v;
        }
        energy += duct.StoredWallEnergy(tube);
    }

    private bool IsDuctWallState(int index) =>
        index < outletOffset ? inlet.IsWallState(index - IntakeOffset) :
        index < transferOffset ? outlet.IsWallState(index - outletOffset) :
        exhaustBranches is not null && index >= exhaustBranchOffset && index < headerOffset
            ? exhaustBranches.IsWallState(index - exhaustBranchOffset) :
        c.AdvancedExhaust is not null && index >= headerOffset && index < headerOffset + headerSize ? false :
        transferDucts?.IsWallState(index) == true;

    private int DuctGasField(int index) => index < outletOffset ? inlet.GasField(index - IntakeOffset) :
        index < transferOffset ? outlet.GasField(index - outletOffset) :
        exhaustBranches is not null && index >= exhaustBranchOffset && index < headerOffset
            ? exhaustBranches.GasField(index - exhaustBranchOffset) :
        c.AdvancedExhaust is not null && index >= headerOffset && index < headerOffset + Width
            ? (index - headerOffset) % Width :
        c.AdvancedExhaust is not null && index >= headerOffset + Width && index < ReedLiftIndex ? -1 :
        transferDucts!.GasField(index);

    private (double Error, string Dominant) PeriodicError(ReadOnlySpan<double> before, ReadOnlySpan<double> after)
    {
        double error = 0;
        int worst = 0;
        double referenceMass = c.Geometry.DisplacementM3 * c.Intake.PressurePa / (280 * c.Intake.TemperatureK);
        for (int i = 0; i < dimension; i++)
        {
            if (i >= CdExposureOffset) { i = dimension - 1; continue; }
            if (i >= Wc && i < IntakeOffset) { i = IntakeOffset - 1; continue; }
            if (c.AdvancedExhaust is not null && i >= headerOffset + Width && i < headerOffset + headerSize)
            { i = headerOffset + headerSize - 1; continue; }
            if (c.Reed.DynamicLeaf is not null && (i == ReedDissipationIndex || i == ReedImpactDissipationIndex ||
                i == ReedEnergyCorrectionIndex || i == ReedEnergySignedCorrectionIndex ||
                i == ReedSeatImpulseIndex || i == ReedStopImpulseIndex)) continue;
            if (HasRadiatingExhaust && (i == RadiationEnergyIndex || i == RadiationFluxEnergyIndex || i == RadiationCorrectionIndex)) continue;
            // Keep the stage 6 normalization to compare convergence under the same acceptance criterion.
            double floor = HasRadiatingExhaust && i == RadiationStateIndex ? 1e-4
                : c.UsesBlairScavenging && i == BlairProgressIndex ? 1
                : i >= JetOffset ? (i == JetEnergyIndex ? referenceMass * 1e6 : referenceMass)
                : i < Wc ? (i is Uc or Uk ? referenceMass * 1e6 : referenceMass)
                : i >= ReedLiftIndex ? ((i - IntakeOffset) % Width) switch { N => 350, N + 1 => 1e6, _ => 1 }
                : IsDuctWallState(i) ? 300
                : DuctGasField(i) switch { N => 350, N + 1 => 1e6, _ => 1 };
            double residual = Math.Abs(after[i] - before[i]) /
                Math.Max(floor, Math.Max(Math.Abs(after[i]), Math.Abs(before[i])));
            if (residual > error) { error = residual; worst = i; }
        }

        if (c.Reed.DynamicLeaf is { } leaf)
        {
            double liftError = RelativeStateError(before[ReedLiftIndex], after[ReedLiftIndex], leaf.LimitM);
            if (liftError > error) { error = liftError; worst = ReedLiftIndex; }
            double velocityScale = leaf.LimitM * 2 * Math.PI * leaf.NaturalFrequencyHz;
            double velocityError = RelativeStateError(before[ReedVelocityIndex], after[ReedVelocityIndex], velocityScale);
            if (velocityError > error) { error = velocityError; worst = ReedVelocityIndex; }
        }

        return (error, DominantComponent(worst));
    }

    private static double RelativeStateError(double before, double after, double scale) =>
        Math.Abs(after - before) / Math.Max(scale, Math.Max(Math.Abs(after), Math.Abs(before)));

    private string DominantComponent(int index)
    {
        if (HasRadiatingExhaust && index == RadiationStateIndex) return "memoria acústica causal";
        if (HasRadiatingExhaust && index == RadiationEnergyIndex) return "energía acústica radiada";
        if (HasRadiatingExhaust && index == RadiationFluxEnergyIndex) return "flujo energético en plano radiativo";
        if (HasRadiatingExhaust && index == RadiationCorrectionIndex) return "corrección de cuadratura acústica";
        if (c.Reed.DynamicLeaf is not null)
        {
            if (index == ReedLiftIndex) return "alzada de lámina";
            if (index == ReedVelocityIndex) return "velocidad de lámina";
        }
        if (index < N) return $"cilindro fresco · {SpeciesThermodynamics.Name(index)}";
        if (index < 2 * N) return $"cilindro residual · {SpeciesThermodynamics.Name(index - Old)}";
        if (index == Uc) return "energía del cilindro";
        if (index < Uk) return $"cárter · {SpeciesThermodynamics.Name(index - Case)}";
        if (index == Uk) return "energía del cárter";
        if (index == CaseTag) return "marcador fresco del cárter";
        if (c.UsesBlairScavenging && index == BlairProgressIndex) return "progreso SR Blair 1990";
        if (index >= JetOffset)
        {
            string zone = !c.UsesBlairScavenging ? "jet" : "desplazamiento Blair 1990";
            return index == JetEnergyIndex ? $"energía de zona {zone}" :
                $"zona {zone} · {(index - JetOffset < N ? "fresco" : "residual")} · {SpeciesThermodynamics.Name((index - JetOffset) % N)}";
        }
        if (index >= IntakeOffset && index < outletOffset)
            return DuctLocation("admisión", index - IntakeOffset, inlet);
        if (index >= outletOffset && index < transferOffset)
            return DuctLocation("escape", index - outletOffset, outlet);
        if (transferDucts is not null && index >= transferOffset && index < ReedLiftIndex)
        {
            int local = index - transferOffset;
            foreach (var (path, branch) in c.IndependentTransfers!.Paths.Select((path, branch) => (path, branch)))
            {
                int gasSize = path.Geometry.Cells * Width;
                int branchSize = gasSize + (path.Geometry.Wall?.ThermalCapacity is null ? 0 : path.Geometry.Cells);
                if (local < branchSize)
                    return DuctComponent($"transfer rama {branch + 1}", local, gasSize);
                local -= branchSize;
            }
        }
        if (exhaustBranches is not null && index >= exhaustBranchOffset && index < headerOffset)
            return $"escape avanzado · conducto auxiliar · celda {(index - exhaustBranchOffset) / Width + 1}";
        if (c.AdvancedExhaust is not null && index >= headerOffset && index < headerOffset + Width)
        {
            int local = index - headerOffset;
            return $"colector de escape · {(local < N ? SpeciesThermodynamics.Name(local) :
                local == gas.Momentum ? "momento (no usado)" : local == gas.Energy ? "energía" : "marcador fresco")}";
        }
        return $"estado {index}";

        string DuctLocation(string network, int local, TwoStrokeDuct duct) =>
            local >= duct.PipeSize
                ? DuctComponent($"{network} · exterior radial", local - duct.PipeSize, duct.ExteriorSize)
                : DuctComponent(network, local, duct.GasSize);

        string DuctComponent(string network, int local, int gasSize)
        {
            if (local >= gasSize) return $"{network} · celda {local - gasSize + 1} · temperatura de pared";
            int field = local % Width;
            string variable = field < N ? SpeciesThermodynamics.Name(field) :
                field == gas.Momentum ? "momento" : field == gas.Energy ? "energía" : "marcador fresco";
            return $"{network} · celda {local / Width + 1} · {variable}";
        }
    }

    internal static string DescribeStateComponent(TwoStrokeConfiguration configuration, int rpm, int index)
    {
        var simulator = new TwoStrokeSimulator(configuration, rpm);
        if (index < 0 || index >= simulator.dimension) throw new ArgumentOutOfRangeException(nameof(index));
        return simulator.DominantComponent(index);
    }
}
