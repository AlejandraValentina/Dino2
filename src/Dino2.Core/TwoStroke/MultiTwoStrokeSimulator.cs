using System.Diagnostics;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Multicylinder;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

public sealed partial class TwoStrokeSimulator
{
    public static MultiTwoStrokeSweep Sweep(MultiTwoStrokeConfiguration configuration, bool trace = true,
        IProgress<MultiTwoStrokeRun>? progress = null, CancellationToken cancellation = default, IProgress<string>? activity = null)
        => SweepNetwork(configuration, trace, progress, cancellation, activity, 1, 1);

    public static MultiTwoStrokeRun Resume(MultiTwoStrokeConfiguration configuration,
        MultiTwoStrokeRestartState restart, bool trace = true, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(restart);
        configuration.Validate();
        if (!restart.IsCompatible(configuration, restart.Rpm))
            throw new ArgumentException("El reinicio conjunto no coincide con configuración, fases o RPM.", nameof(restart));
        configuration.Cylinder.ValidateOperatingPoint(restart.Rpm);
        var timer = Stopwatch.StartNew();
        JointCycle? cycle = null;
        try
        {
            cycle = new JointCycle(configuration, restart.Rpm, 1, 1, restart);
            var point = cycle.Run(trace, cancellation, null);
            return new(restart.Rpm, TwoStrokeRunStatus.Periodic, point, null, cycle.Diagnostic, timer.Elapsed.TotalMilliseconds);
        }
        catch (ArithmeticException ex)
        {
            var status = ex switch
            {
                CycleConvergenceException => TwoStrokeRunStatus.NonConverged,
                ModelDomainException => TwoStrokeRunStatus.OutsideDomain,
                WorkBudgetExceededException => TwoStrokeRunStatus.WorkBudgetExceeded,
                _ => TwoStrokeRunStatus.NumericalFailure
            };
            return new(restart.Rpm, status, null, ex.Message, cycle?.Diagnostic, timer.Elapsed.TotalMilliseconds)
            { RestartState = (ex as WorkBudgetExceededException)?.MultiRestartState };
        }
    }

    /// <summary>Starts a new radiating calibration from a certified default-load state.</summary>
    public static MultiTwoStrokeRun ResumeRadiationCalibration(MultiTwoStrokeConfiguration configuration,
        MultiTwoStrokeRestartState warmStart, CancellationToken cancellation = default)
    {
        if (!configuration.Cylinder.Numerics.RadiatingExhaust || configuration.SharedExhaust is not { Radiation: not null } exhaust)
            throw new ArgumentException("A calibrated active shared exhaust is required.", nameof(configuration));
        var defaultLoad = configuration with { SharedExhaust = exhaust with { Radiation = null } };
        if (!warmStart.IsCompatible(defaultLoad, warmStart.Rpm) || !configuration.Cylinder.SpeedValues().Contains(warmStart.Rpm))
            throw new ArgumentException("Radiation warm start is incompatible with the default load, geometry, operating point or phases.", nameof(warmStart));
        var initial = warmStart with
        {
            ConfigurationSha256 = MultiTwoStrokeConfiguration.RestartFingerprint(configuration),
            CompletedCycles = 0, StepAttempts = 0, AcceptedSteps = 0, RejectedSteps = 0
        };
        return Resume(configuration, initial, cancellation: cancellation);
    }

    // Controlled comparison on the same gas state at the same crank phase.
    // The only added physical state belongs to the new load.
    internal static (MultiTwoStrokeRun Control, MultiTwoStrokeRun? Radiating, MultiTwoStrokeRestartState? Checkpoint) CompareRadiation(
        MultiTwoStrokeConfiguration control, bool flanged, IProgress<string>? activity = null)
    {
        control.Validate();
        if (control.SharedExhaust is null || control.Cylinder.Numerics.RadiatingExhaust)
            throw new ArgumentException("La comparación requiere un escape común convencional.", nameof(control));
        int rpm = control.Cylinder.SpeedValues().Single();
        control.Cylinder.ValidateOperatingPoint(rpm);
        var timer = Stopwatch.StartNew();
        var cycle = new JointCycle(control, rpm, 1, 1);
        var reference = Run(cycle);
        if (reference.Status != TwoStrokeRunStatus.Periodic) return (reference, null, null);
        var radiating = control with { Cylinder = control.Cylinder with
        {
            Numerics = control.Cylinder.Numerics with { RadiatingExhaust = true, RadiationFlanged = flanged }
        } };
        radiating.Validate();
        var loaded = new JointCycle(radiating, rpm, 1, 1);
        timer.Restart();
        var response = Run(loaded, cycle);
        return (reference, response, response.Status == TwoStrokeRunStatus.Periodic ? loaded.LastCheckpoint : null);

        MultiTwoStrokeRun Run(JointCycle model, JointCycle? initial = null)
        {
            try
            {
                if (initial is not null) model.InitializeFromConventionalExhaust(initial);
                var point = model.Run(true, default, activity);
                return new(rpm, TwoStrokeRunStatus.Periodic, point, null, model.Diagnostic, timer.Elapsed.TotalMilliseconds);
            }
            catch (ArithmeticException error)
            {
                var status = error switch
                {
                    ModelDomainException => TwoStrokeRunStatus.OutsideDomain,
                    CycleConvergenceException => TwoStrokeRunStatus.NonConverged,
                    WorkBudgetExceededException => TwoStrokeRunStatus.WorkBudgetExceeded,
                    _ => TwoStrokeRunStatus.NumericalFailure
                };
                return new(rpm, status, null, error.Message, model.Diagnostic, timer.Elapsed.TotalMilliseconds);
            }
        }
    }

    internal static MultiTwoStrokeSweep SweepFromDensitySeed(MultiTwoStrokeConfiguration configuration, double factor)
    {
        if (!(factor is >= .8 and <= 1.2))
            throw new ArgumentOutOfRangeException(nameof(factor));
        return SweepNetwork(configuration, true, null, default, null, factor, 1);
    }

    internal static MultiTwoStrokeSweep SweepFromThermalSeed(MultiTwoStrokeConfiguration configuration, double factor)
    {
        if (!(factor is >= .8 and <= 1.2)) throw new ArgumentOutOfRangeException(nameof(factor));
        return SweepNetwork(configuration, true, null, default, null, 1, factor);
    }

    private static MultiTwoStrokeSweep SweepNetwork(MultiTwoStrokeConfiguration configuration, bool trace,
        IProgress<MultiTwoStrokeRun>? progress, CancellationToken cancellation, IProgress<string>? activity,
        double initialDensityFactor, double initialThermalFactor)
    {
        configuration.Validate();
        var results = new List<MultiTwoStrokeRun>();
        foreach (int rpm in configuration.Cylinder.SpeedValues())
        {
            cancellation.ThrowIfCancellationRequested();
            var timer = Stopwatch.StartNew();
            JointCycle? cycle = null;
            MultiTwoStrokeRun run;
            try
            {
                configuration.Cylinder.ValidateOperatingPoint(rpm);
                cycle = new JointCycle(configuration, rpm, initialDensityFactor, initialThermalFactor);
                var point = configuration.AcceleratePeriodicity
                    ? cycle.RunAccelerated(trace, cancellation, activity)
                    : cycle.Run(trace, cancellation, activity);
                run = new(rpm, TwoStrokeRunStatus.Periodic, point, null, cycle.Diagnostic, timer.Elapsed.TotalMilliseconds);
            }
            catch (ArithmeticException ex)
            {
                var status = ex switch
                {
                    CycleConvergenceException => TwoStrokeRunStatus.NonConverged,
                    ModelDomainException => TwoStrokeRunStatus.OutsideDomain,
                    WorkBudgetExceededException => TwoStrokeRunStatus.WorkBudgetExceeded,
                    _ => TwoStrokeRunStatus.NumericalFailure
                };
                run = new(rpm, status, null, ex.Message, cycle?.Diagnostic, timer.Elapsed.TotalMilliseconds)
                { RestartState = (ex as WorkBudgetExceededException)?.MultiRestartState };
            }
            results.Add(run);
            progress?.Report(run);
        }
        return new(configuration, results.AsReadOnly()) { Provenance = ResultProvenance.Capture(MultiTwoStrokeConfiguration.ModelId,
            configuration.Revision) };
    }

    private sealed partial class JointCycle
    {
        private sealed class Member(TwoStrokeSimulator cylinder, int offset, double phase)
        {
            internal TwoStrokeSimulator Cylinder { get; } = cylinder;
            internal double Phase { get; } = phase;
            internal Span<double> State(double[] vector) => vector.AsSpan(offset, Cylinder.dimension);
            internal Span<double> Boundary(double[] vector, bool intake) =>
                vector.AsSpan(offset + Cylinder.dimension + (intake ? 0 : Width), Width);
            internal double Local(double angle) => Cylinder.open + FiringPhases.Wrap(angle - Phase, 360);
            internal double SegmentStart, PeakP, PeakT, Trapped, TrappedMass, MarkerRemoved, Burned, Error, SupportReactionImpulse;
            internal double PreviousWork = double.NaN, InitialFuel;
            internal bool InitiallyBurning;
            internal double TwoCyclesAgoFuel, TwoCyclesAgoWork = double.NaN;
            internal bool TwoCyclesAgoBurning;
            internal SpeciesMasses Composition, Residual;
            internal double[] Chemistry { get; } = new double[N];
            internal List<TwoStrokeSample> Trace { get; } = [];
        }

        private readonly MultiTwoStrokeConfiguration configuration;
        private readonly TwoStrokeConfiguration c;
        private readonly int rpm, intakeOffset, exhaustOffset;
        private readonly Member[] members;
        private readonly ManifoldVolume? intake, exhaust;
        private readonly GasEquation gas = new(N);
        private readonly SortedDictionary<double, List<(Member Member, double Local)>> events = new() { [360] = [] };
        private double[] y, candidate;
        private readonly double[] before, twoCyclesAgo, k1, k2, stage;
        private readonly TwoStrokeSample[] first, second;
        private readonly List<MultiTwoStrokeSample> trace = [];
        private int accepted, rejected, steps, cycle;
        private int periodicStreak, continuousCycles;
        private long cellEvaluations;
        private MultiTwoStrokeRestartState? restartCheckpoint;
        internal TwoStrokeConvergence? Diagnostic { get; private set; }
        internal MultiTwoStrokeRestartState? LastCheckpoint => restartCheckpoint;

        internal JointCycle(MultiTwoStrokeConfiguration configuration, int rpm, double initialDensityFactor,
            double initialThermalFactor,
            MultiTwoStrokeRestartState? restart = null)
        {
            this.configuration = configuration;
            c = configuration.Cylinder;
            this.rpm = rpm;
            double[] phases = configuration.Phases.Values();
            members = new Member[phases.Length];
            int size = 0;
            for (int i = 0; i < phases.Length; i++)
            {
                var cylinderConfiguration = configuration.BlairProfilesByCylinder is { } profiles
                    ? c with { CustomBlairProfile = profiles[i], Blair1990Scavenging = null }
                    : c;
                var cylinder = new TwoStrokeSimulator(cylinderConfiguration, rpm, exhaustPrimary: configuration.SharedExhaust?.Primary);
                var member = new Member(cylinder, size, phases[i]);
                members[i] = member;
                size += cylinder.dimension + 2 * Width;
                foreach (double local in cylinder.events.Where(e => e > cylinder.open + 1e-9))
                {
                    double angle = Math.Round(FiringPhases.Wrap(local - cylinder.open + member.Phase, 360), 9);
                    if (angle == 0) angle = 360;
                    if (!events.TryGetValue(angle, out var group)) events.Add(angle, group = []);
                    group.Add((member, local));
                }
            }
            double Area(double diameter) => Math.PI * diameter * diameter / 4;
            intakeOffset = size;
            if (configuration.SharedIntake is { } a)
            {
                intake = new(new DuctMesh(a.Trunk, gas, c.Numerics.Scheme, boundedPassiveTag: true, dynamicWall: true), a.VolumeM3,
                    gas, c.Intake, members[0].Cylinder.freshMixture, 1,
                    Area(c.IntakeDuct.ReservoirDiameterM), members.Length, 6.0 * rpm, c.Numerics.Exterior,
                    mouthBoundary: c.Numerics.IntakeMouth, entranceAreaRatio: c.Numerics.IntakeEntranceAreaRatio);
                size += intake.Dimension;
            }
            exhaustOffset = size;
            if (configuration.SharedExhaust is { } e)
            {
                exhaust = new(TwoStrokeDuct.ExpansionMesh(c.Expansion, gas, c.Numerics.Scheme, dynamicWall: true), e.JunctionVolumeM3,
                    gas, c.Tail, TwoStrokeDuct.TailMixture(c), 0,
                    Area(e.Primary.ReservoirDiameterM), members.Length, 6.0 * rpm, c.Numerics.Exterior,
                    radiating: c.Numerics.RadiatingExhaust, radiationFlanged: c.Numerics.RadiationFlanged, coefficients: e.Radiation,
                    mouthBoundary: c.Numerics.ExhaustMouth, entranceAreaRatio: c.Numerics.ExhaustEntranceAreaRatio);
                size += exhaust.Dimension;
            }
            y = new double[size]; candidate = new double[size]; before = new double[size];
            twoCyclesAgo = new double[size]; k1 = new double[size];
            k2 = new double[size]; stage = new double[size];
            first = new TwoStrokeSample[members.Length]; second = new TwoStrokeSample[members.Length];
            foreach (var member in members) member.Cylinder.Initialize(member.State(y), member.Local(0));
            intake?.Initialize(Intake(y));
            exhaust?.Initialize(Exhaust(y));
            if (initialDensityFactor != 1)
            {
                foreach (var member in members)
                    member.Cylinder.ScaleInitialGas(member.State(y), initialDensityFactor);
                if (intake is not null) intake.ScaleInitialGas(Intake(y), initialDensityFactor);
                if (exhaust is not null) exhaust.ScaleInitialGas(Exhaust(y), initialDensityFactor);
            }
            if (initialThermalFactor != 1)
                foreach (var member in members)
                    member.Cylinder.ScaleInitialGasTemperature(member.State(y), initialThermalFactor);
            if (restart is not null)
            {
                if (restart.State.Length != y.Length + members.Length)
                    throw new ArgumentException("La dimensión del reinicio conjunto no coincide con la configuración.", nameof(restart));
                restart.State.AsSpan(0, y.Length).CopyTo(y);
                cycle = restart.CompletedCycles;
                accepted = restart.AcceptedSteps;
                rejected = restart.RejectedSteps;
                for (int i = 0; i < members.Length; i++)
                {
                    members[i].Cylinder.burnFuel = restart.State[y.Length + i];
                    members[i].Cylinder.burning = members[i].Cylinder.burnFuel > 0;
                    members[i].Cylinder.ValidateAccepted(members[i].Local(0), members[i].State(y));
                }
                if (intake is not null) intake.Validate(Intake(y));
                if (exhaust is not null) exhaust.Validate(Exhaust(y));
                restartCheckpoint = restart;
            }
            else restartCheckpoint = MakeRestartCheckpoint(cycle);
        }

        private Span<double> Intake(double[] vector) => vector.AsSpan(intakeOffset, intake!.Dimension);
        private Span<double> Exhaust(double[] vector) => vector.AsSpan(exhaustOffset, exhaust!.Dimension);

        internal void InitializeFromConventionalExhaust(JointCycle control)
        {
            control.y.AsSpan().CopyTo(y);
            for (int i = 0; i < members.Length; i++)
            {
                members[i].Cylinder.burnFuel = control.members[i].Cylinder.burnFuel;
                members[i].Cylinder.burning = control.members[i].Cylinder.burning;
            }
            exhaust!.InitializeRadiationMemory(Exhaust(y));
        }

        internal MultiTwoStrokePoint Run(bool capture, CancellationToken cancellation, IProgress<string>? activity)
            => RunBlock(Math.Max(0, c.Numerics.MaximumCycles - cycle), configuration.RequiredVerificationCycles, capture, cancellation, activity) ??
                throw NoConvergence();

        private CycleConvergenceException NoConvergence() =>
            new($"2T conjunto a {rpm} RPM: residual {Diagnostic?.Residual:E3}; {Diagnostic?.Dominant}.");

        private MultiTwoStrokePoint? RunBlock(int budget, int verification, bool capture,
            CancellationToken cancellation, IProgress<string>? activity, bool shooting = false)
        {
            double? previous = continuousCycles > 0 ? Diagnostic?.Residual : null;
            int lastCycle = cycle + budget;
            while (cycle < lastCycle)
            {
                cycle++;
                cancellation.ThrowIfCancellationRequested();
                StartCycle();
                Integrate(capture && periodicStreak == verification - 1, cancellation);
                continuousCycles++;
                var (error, dominant, periodTwo, periodTwoDominant) = Periodicity(continuousCycles > 1);
                Diagnostic = new(cycle, error, previous, dominant, accepted, rejected)
                {
                    PeriodTwoResidual = periodTwo,
                    PeriodTwoDominant = periodTwoDominant
                };
                if (cycle % 10 == 0 && activity is not null)
                {
                    activity.Report($"{rpm} RPM · ciclo {cycle} · periodicidad {error:E2} · {dominant}");
                    if (exhaust is not null)
                        activity.Report(exhaust.CycleDiagnostic(Exhaust(before), Exhaust(y)));
                }
                previous = error;
                periodicStreak = error <= c.Numerics.PeriodicTolerance ? periodicStreak + 1 : 0;
                if (shooting)
                    alternatingStreak = periodTwo <= Math.Min(c.Numerics.PeriodicTolerance, .25 * error) &&
                        error > 2 * c.Numerics.PeriodicTolerance
                        ? alternatingStreak + 1 : 0;
                if (periodicStreak >= verification) return Finish();
                before.CopyTo(twoCyclesAgo, 0);
            }
            return null;
        }

        private void StartCycle()
        {
            steps = 0;
            trace.Clear();
            foreach (var member in members)
            {
                member.State(y).Slice(Wc, IntakeOffset - Wc).Clear();
                if (member.Cylinder.cdFaceNames.Length > 0)
                    for (int face = 0; face < member.Cylinder.cdFaceNames.Length; face++)
                        member.State(y).Slice(member.Cylinder.CdExposureOffset +
                            face * 2 * TwoStrokeSimulator.CdExposureScopeWidth + TwoStrokeSimulator.CdExposureScopeWidth,
                            TwoStrokeSimulator.CdExposureScopeWidth).Clear();
                if (member.Cylinder.c.Reed.DynamicLeaf is not null)
                {
                    var state = member.State(y);
                    state[member.Cylinder.ReedDissipationIndex] = 0;
                    state[member.Cylinder.ReedImpactDissipationIndex] = 0;
                    state[member.Cylinder.ReedEnergyCorrectionIndex] = 0;
                    state[member.Cylinder.ReedEnergySignedCorrectionIndex] = 0;
                    state[member.Cylinder.ReedSeatImpulseIndex] = 0;
                    state[member.Cylinder.ReedStopImpulseIndex] = 0;
                }
                member.Boundary(y, true).Clear();
                member.Boundary(y, false).Clear();
                member.PeakP = member.PeakT = member.MarkerRemoved = member.Burned = 0;
                member.SupportReactionImpulse = 0;
                member.InitiallyBurning = member.Cylinder.burning;
                member.InitialFuel = member.Cylinder.burnFuel;
                Array.Clear(member.Chemistry);
                member.Trace.Clear();
            }
            intake?.StartCycle(Intake(y));
            exhaust?.StartCycle(Exhaust(y));
            y.CopyTo(before, 0);
            restartCheckpoint = MakeRestartCheckpoint(cycle - 1);
        }

        private MultiTwoStrokeRestartState MakeRestartCheckpoint(int completedCycles) =>
            new(MultiTwoStrokeConfiguration.RestartFingerprint(configuration), rpm, configuration.Phases.Values(),
                completedCycles, (long)accepted + rejected, accepted, rejected, CaptureShootingState());

        private void Integrate(bool capture, CancellationToken token)
        {
            double start = 0, nextSample = 0;
            foreach (var (end, ending) in events)
            {
                foreach (var member in members) member.SegmentStart = member.Local(start);
                double angle = start;
                while (angle < end - 1e-10)
                {
                    if ((steps & 31) == 0) token.ThrowIfCancellationRequested();
                    if ((long)accepted + rejected >= c.Numerics.EffectiveMaximumStepAttempts)
                        throw new WorkBudgetExceededException(
                            $"Se agotó el presupuesto configurable de {c.Numerics.EffectiveMaximumStepAttempts:N0} intentos de paso acoplados; se conserva la última sección EVO completa.",
                            multiRestartState: restartCheckpoint is null ? null : restartCheckpoint with
                            { StepAttempts = (long)accepted + rejected, AcceptedSteps = accepted, RejectedSteps = rejected });
                    double time = Rates(angle - start, y, k1, first);
                    if (capture && angle >= nextSample)
                    {
                        Record(angle, first);
                        nextSample = angle + c.Numerics.EffectiveTraceSampleStepDeg;
                    }

                    double mechanicalStep = c.Reed.DynamicLeaf is { } leaf
                        ? 6.0 * rpm / (80 * leaf.NaturalFrequencyHz) : double.PositiveInfinity;
                    double step = Math.Min(end - angle, Math.Min(mechanicalStep,
                        Math.Min(c.Numerics.MaximumStepDeg, .98 * time)));
                    string? lastError = null;
                    ModelDomainException? interfaceDomain = null;
                    while (true)
                    {
                        if ((long)accepted + rejected >= c.Numerics.EffectiveMaximumStepAttempts)
                            throw BudgetExceeded();
                        if (!double.IsFinite(step) || step <= 0 || (step < 1e-10 && step < end - angle))
                        {
                            if (interfaceDomain is not null) throw new ModelDomainException($"Ciclo {cycle}, {angle:F5}°: {interfaceDomain.Message}");
                            throw new NumericalStateException($"Paso conjunto insuficiente en ciclo {cycle}, {angle:F5}°. {lastError}");
                        }
                        // Charge every attempted integration before evaluating it. A successful
                        // external step moves this provisional charge from rejected to accepted.
                        rejected++;
                        for (int i = 0; i < y.Length; i++) stage[i] = y[i] + step * k1[i];
                        try
                        {
                            double limit = Rates(angle + step - start, stage, k2, second);
                            if (step <= limit)
                            {
                                for (int i = 0; i < y.Length; i++) candidate[i] = y[i] + step * .5 * (k1[i] + k2[i]);
                                // Locate every member's event against the same Heun candidate.
                                // Sequentially shortening `step` makes simultaneous contacts
                                // depend on member order (e.g. 0.5 then 0.8 incorrectly gives 0.4).
                                bool contactCrossed = false;
                                foreach (var member in members)
                                {
                                    if (member.Cylinder.HasReedContactCrossing(member.State(y), member.State(candidate)))
                                    { contactCrossed = true; break; }
                                }
                                if (contactCrossed)
                                {
                                    // Solve the first contact in the same Heun discretization.
                                    // A linear secant followed by repeated reintegration can converge
                                    // asymptotically at grazing contact and collapse the accepted step.
                                    double low = 0, high = step;
                                    for (int root = 0; root < 16; root++)
                                    {
                                        if ((long)accepted + rejected >= c.Numerics.EffectiveMaximumStepAttempts)
                                            throw BudgetExceeded();
                                        rejected++;
                                        double trial = .5 * (low + high);
                                        for (int i = 0; i < y.Length; i++) stage[i] = y[i] + trial * k1[i];
                                        Rates(angle + trial - start, stage, k2, second);
                                        for (int i = 0; i < y.Length; i++) candidate[i] = y[i] + trial * .5 * (k1[i] + k2[i]);
                                        bool crossed = false;
                                        foreach (var member in members)
                                            if (member.Cylinder.HasReedContactCrossing(member.State(y), member.State(candidate)))
                                            { crossed = true; break; }
                                        if (crossed) high = trial; else low = trial;
                                    }
                                    step = high;
                                    if ((long)accepted + rejected >= c.Numerics.EffectiveMaximumStepAttempts)
                                        throw BudgetExceeded();
                                    rejected++;
                                    for (int i = 0; i < y.Length; i++) stage[i] = y[i] + step * k1[i];
                                    Rates(angle + step - start, stage, k2, second);
                                    for (int i = 0; i < y.Length; i++) candidate[i] = y[i] + step * .5 * (k1[i] + k2[i]);
                                }
                                if (exhaust is not null) exhaust.CorrectRadiationEnergy(Exhaust(y), Exhaust(candidate));
                                if (c.Reed.DynamicLeaf is { } energyLeaf)
                                {
                                    for (int memberIndex = 0; memberIndex < members.Length; memberIndex++)
                                    {
                                        var member = members[memberIndex];
                                        var a = member.State(y);
                                        var b = member.State(candidate);
                                        int lift = member.Cylinder.ReedLiftIndex;
                                        int velocity = member.Cylinder.ReedVelocityIndex;
                                        int dissipation = member.Cylinder.ReedDissipationIndex;
                                        int correctionIndex = member.Cylinder.ReedEnergyCorrectionIndex;
                                        int signedCorrectionIndex = member.Cylinder.ReedEnergySignedCorrectionIndex;
                                        double initialEnergy = energyLeaf.StoredEnergyTotalJ(new(a[lift], a[velocity]));
                                        double finalEnergy = energyLeaf.StoredEnergyTotalJ(new(b[lift], b[velocity]));
                                        double pressureWork = step * energyLeaf.TotalPressureAreaM2 / (6.0 * rpm) * .5 *
                                            ((first[memberIndex].IntakeValvePressurePa - first[memberIndex].CrankcasePressurePa) * a[velocity] +
                                             (second[memberIndex].IntakeValvePressurePa - second[memberIndex].CrankcasePressurePa) *
                                             (a[velocity] + step * member.State(k1)[velocity]));
                                        double damping = b[dissipation] - a[dissipation];
                                        double energyResidual = finalEnergy - initialEnergy + damping - pressureWork;
                                        b[Uk] -= energyResidual;
                                        b[correctionIndex] += Math.Abs(energyResidual);
                                        b[signedCorrectionIndex] += energyResidual;
                                        member.Cylinder.ProjectReedContact(b);
                                    }
                                }
                                foreach (var member in members)
                                    member.Cylinder.ValidateAccepted(member.SegmentStart + angle + step - start, member.State(candidate));
                                intake?.Validate(Intake(candidate));
                                exhaust?.Validate(Exhaust(candidate));
                                for (int memberIndex = 0; memberIndex < members.Length; memberIndex++)
                                    members[memberIndex].SupportReactionImpulse += step / (12.0 * rpm) *
                                        (first[memberIndex].SupportReactionForceN + second[memberIndex].SupportReactionForceN);
                                break;
                            }
                            step = Math.Min(step / 2, .98 * limit);
                        }
                        catch (NumericalStateException ex) { lastError = ex.Message; step *= .5; }
                        catch (ModelDomainException ex) { interfaceDomain = ex; step *= .5; }
                    }
                    rejected--;
                    (y, candidate) = (candidate, y);
                    for (int i = 0; i < members.Length; i++)
                    {
                        members[i].PeakP = Math.Max(members[i].PeakP, Math.Max(first[i].CylinderPressurePa, second[i].CylinderPressurePa));
                        members[i].PeakT = Math.Max(members[i].PeakT, Math.Max(first[i].CylinderTemperatureK, second[i].CylinderTemperatureK));
                    }
                    angle += step;
                    steps++;
                    accepted++;
                }
                foreach (var (member, local) in ending) ApplyEvent(member, local);
                if (capture && end == 360)
                {
                    foreach (var member in members) member.SegmentStart = member.Local(360);
                    Rates(0, y, k1, first);
                    Record(360, first);
                }
                start = end;
            }
        }

        private WorkBudgetExceededException BudgetExceeded() => new(
            $"Se agotó el presupuesto configurable de {c.Numerics.EffectiveMaximumStepAttempts:N0} intentos de integración acoplados (incluye reintegraciones de localización de contacto); se conserva la última sección EVO completa.",
            multiRestartState: restartCheckpoint is null ? null : restartCheckpoint with
            { StepAttempts = (long)accepted + rejected, AcceptedSteps = accepted, RejectedSteps = rejected });

        private double Rates(double elapsed, double[] values, double[] rate, TwoStrokeSample[] samples)
        {
            double limit = double.PositiveInfinity;
            double angularCfl = c.Numerics.Courant * 6 * rpm;
            if (intake is not null) limit = Math.Min(limit, angularCfl * intake.Evaluate(Intake(values), Intake(rate)));
            if (exhaust is not null) limit = Math.Min(limit, angularCfl * exhaust.Evaluate(Exhaust(values), Exhaust(rate)));
            cellEvaluations += (intake?.Cells ?? 0) + (exhaust?.Cells ?? 0);
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                var ir = m.Boundary(rate, true);
                var er = m.Boundary(rate, false);
                limit = Math.Min(limit, m.Cylinder.Evaluate(m.SegmentStart + elapsed, m.State(values), m.State(rate),
                    out samples[i], intake?.Junction, exhaust?.Junction, ir, er));
                intake?.ExchangeWithRunner(ir, Intake(rate));
                exhaust?.ExchangeWithRunner(er, Exhaust(rate));
                cellEvaluations += m.Cylinder.inlet.Cells + m.Cylinder.outlet.Cells;
            }
            return limit;
        }

        private void Record(double angle, TwoStrokeSample[] states)
        {
            double torque = 0;
            for (int i = 0; i < members.Length; i++)
            {
                var s = states[i];
                torque += (s.CylinderPressurePa - s.CrankcasePressurePa) *
                    SliderCrank.At(c.Geometry, s.AngleDeg).VolumeDerivativeM3PerDeg * 180 / Math.PI;
                if (c.Numerics.TraceCalibrationChannels)
                    s = members[i].Cylinder.WithPhysicalTrace(s, members[i].State(y));
                members[i].Trace.Add(s with { AngleDeg = angle });
            }
            var a = intake?.Pressures(Intake(y));
            var b = exhaust?.Pressures(Exhaust(y));
            var mouth = exhaust?.RadiationFace;
            trace.Add(new(angle, a?.JunctionPa, b?.JunctionPa, a?.TrunkPa, b?.TrunkPa, torque)
            {
                RadiatedAcousticPowerW = mouth?.RadiatedPowerW ?? 0,
                IncidentAcousticPressurePa = mouth?.IncidentPressurePa,
                ExhaustMouthPressurePa = mouth?.BoundaryPressurePa,
                ExhaustMouthOutwardVelocityMps = mouth?.OutwardVelocityMPerS
            });
        }

        private void ApplyEvent(Member m, double local)
        {
            var model = m.Cylinder;
            var s = m.State(y);
            Span<double> composition = stackalloc double[N];
            if (local == model.close)
            {
                m.Trapped = SpeciesThermodynamics.TotalMass(s[..N]);
                m.TrappedMass = m.Trapped + SpeciesThermodynamics.TotalMass(s.Slice(Old, N));
                m.Residual = SpeciesMasses.From(s.Slice(Old, N));
                for (int i = 0; i < N; i++) composition[i] = s[i] + s[Old + i];
                m.Composition = SpeciesMasses.From(composition);
            }
            if (local == model.soc)
            {
                model.MergeScavengingZones(s);
                m.MarkerRemoved = SpeciesThermodynamics.TotalMass(s[..N]);
                for (int i = 0; i < N; i++)
                {
                    s[Old + i] += s[i];
                    s[i] = 0;
                }
                model.burnFuel = c.Combustion.EffectiveBurnFraction * Math.Max(0,
                    Math.Min(s[Old], s[Old + 1] / -SpeciesThermodynamics.ReactionMassRatio(1)));
                model.burning = model.burnFuel > 0;
            }
            if (local != model.open + 360 || !model.burning) return;

            double volume = SliderCrank.At(c.Geometry, local).VolumeM3;
            model.CylinderComposition(local, s, volume, composition, out _);
            double co = (composition[5] - s[5] - s[Old + 5]) / SpeciesThermodynamics.MolecularWeight(5);
            double h2 = (composition[6] - s[6] - s[Old + 6]) / SpeciesThermodynamics.MolecularWeight(6);
            for (int i = 0; i < N; i++)
            {
                double nu = i switch { 1 => .5 * (co + h2), 3 => -co, 4 => -h2, 5 => co, 6 => h2, _ => 0 };
                m.Chemistry[i] += model.burnFuel * SpeciesThermodynamics.ReactionMassRatio(i) + nu * SpeciesThermodynamics.MolecularWeight(i);
                s[Old + i] = composition[i] - s[i];
            }
            m.Burned += model.burnFuel;
            model.burning = false;
            model.burnFuel = 0;
        }

        private (double Error, string Dominant, double? PeriodTwo, string? PeriodTwoDominant) Periodicity(bool compareTwo)
        {
            double error = 0;
            string dominant = "estado conjunto";
            double periodTwo = 0;
            string periodTwoDominant = "estado conjunto";
            foreach (var (m, i) in members.Select((m, i) => (m, i)))
            {
                var (residual, field) = m.Cylinder.PeriodicError(m.State(before), m.State(y));
                double work = m.State(y)[Wc] + m.State(y)[Wk];
                double workError = double.IsNaN(m.PreviousWork) ? 1 :
                    Math.Abs(work - m.PreviousWork) / Math.Max(10, Math.Abs(work));
                if (workError > residual) (residual, field) = (workError, "trabajo");
                double burnError = BurnDifference(m, m.InitiallyBurning, m.InitialFuel);
                if (burnError > residual) (residual, field) = (burnError, "fase química");
                m.Error = residual;
                Worst(residual, $"cilindro {i + 1} · {field}");
                if (compareTwo)
                {
                    var (r, f) = m.Cylinder.PeriodicError(m.State(twoCyclesAgo), m.State(y));
                    double burnTwo = BurnDifference(m, m.TwoCyclesAgoBurning, m.TwoCyclesAgoFuel);
                    if (burnTwo > r) (r, f) = (burnTwo, "fase química");
                    if (double.IsFinite(m.TwoCyclesAgoWork))
                    {
                        double workTwo = Math.Abs(work - m.TwoCyclesAgoWork) / Math.Max(10, Math.Abs(work));
                        if (workTwo > r) (r, f) = (workTwo, "trabajo");
                    }
                    WorstTwo(r, $"cilindro {i + 1} · {f}");
                }
                m.TwoCyclesAgoBurning = m.InitiallyBurning;
                m.TwoCyclesAgoFuel = m.InitialFuel;
                m.TwoCyclesAgoWork = m.PreviousWork;
                m.PreviousWork = work;
            }
            if (intake is not null) Worst(intake.PeriodicError(Intake(before), Intake(y)), "colector y tronco de admisión");
            if (exhaust is not null) Worst(exhaust.PeriodicError(Exhaust(before), Exhaust(y)), "colector y expansión común");
            if (compareTwo && intake is not null)
                WorstTwo(intake.PeriodicError(Intake(twoCyclesAgo), Intake(y)), "colector y tronco de admisión");
            if (compareTwo && exhaust is not null)
                WorstTwo(exhaust.PeriodicError(Exhaust(twoCyclesAgo), Exhaust(y)), "colector y expansión común");
            return (error, dominant, compareTwo ? periodTwo : null, compareTwo ? periodTwoDominant : null);
            void Worst(double residual, string label)
            {
                if (residual > error) (error, dominant) = (residual, label);
            }
            void WorstTwo(double residual, string label)
            {
                if (residual > periodTwo) (periodTwo, periodTwoDominant) = (residual, label);
            }
            static double BurnDifference(Member member, bool burning, double fuel) =>
                burning != member.Cylinder.burning ? 1 : burning
                    ? Math.Abs(fuel - member.Cylinder.burnFuel) / (1e-7 + Math.Abs(member.Cylinder.burnFuel)) : 0;
        }

        private MultiTwoStrokePoint Finish()
        {
            var results = new MultiTwoStrokeCylinder[members.Length];
            Span<double> total = stackalloc double[Width], chemistry = stackalloc double[N], delta = stackalloc double[Width];
            total.Clear(); chemistry.Clear();
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                var balance = Balance(m, delta);
                for (int j = 0; j < Width; j++) total[j] += delta[j];
                for (int j = 0; j < N; j++) chemistry[j] += m.Chemistry[j];
                results[i] = new(i + 1, m.Phase, Summarize(m, balance));
            }

            var intakeError = JunctionResidual(intake, true, total);
            var exhaustError = JunctionResidual(exhaust, false, total);
            var intakeMomentum = intake is null ? default : intake.MomentumBalance(Intake(before), Intake(y),
                members.Sum(member => member.Boundary(y, true)[gas.Momentum]));
            var momentum = exhaust is null ? default : exhaust.MomentumBalance(Exhaust(before), Exhaust(y),
                members.Sum(member => member.Boundary(y, false)[gas.Momentum]));
            var global = MakeBalance(total, chemistry) with
            {
                DuctWallHeatJ = results.Sum(r => r.Point.Balance.DuctWallHeatJ) +
                    (intake is null ? 0 : intake.WallHeatIntegral(Intake(y))) + (exhaust is null ? 0 : exhaust.WallHeatIntegral(Exhaust(y))),
                SupportReactionImpulseNs = results.Sum(r => r.Point.Balance.SupportReactionImpulseNs) +
                    intakeMomentum.SupportImpulse + momentum.SupportImpulse,
                SharedIntakeMomentumResidualNs = intake is null ? null : intakeMomentum.Residual,
                SharedExhaustMomentumResidualNs = exhaust is null ? null : momentum.Residual,
                RadiatedAcousticEnergyJ = exhaust is null ? results.Sum(r => r.Point.Balance.RadiatedAcousticEnergyJ) : exhaust.RadiatedEnergy(Exhaust(y)),
                AcousticEnergyQuadratureCorrectionJ = exhaust is null ? results.Sum(r => r.Point.Balance.AcousticEnergyQuadratureCorrectionJ) : exhaust.RadiationQuadratureCorrection(Exhaust(y))
            };
            double wsk = results.Sum(r => r.Point.CylinderWorkJ + r.Point.CrankcaseWorkJ);
            double shaftPower = results.Sum(r => r.Point.ShaftPowerW);
            double shaftWork = shaftPower * 60 / rpm;
            double fuel = results.Sum(r => r.Point.FuelMassKg);
            return new(rpm, wsk * rpm / 60, shaftPower, wsk / (2 * Math.PI), shaftWork / (2 * Math.PI),
                wsk / configuration.DisplacementM3, shaftWork / configuration.DisplacementM3,
                shaftPower > 0 && fuel > 0 ? fuel * rpm / 60 * 3.6e9 / shaftPower : null,
                Array.AsReadOnly(results), Array.AsReadOnly(trace.ToArray()), global,
                Math.Max(intakeError.Species, exhaustError.Species), Math.Max(intakeError.Energy, exhaustError.Energy), cellEvaluations);
        }

        private TwoStrokeBalance Balance(Member member, Span<double> delta)
        {
            Span<double> initial = stackalloc double[N], final = stackalloc double[N];
            var a = member.State(before);
            var b = member.State(y);
            double ua = member.Cylinder.Inventory(a, initial, out double ta);
            double ub = member.Cylinder.Inventory(b, final, out double tb);
            delta.Clear();
            for (int i = 0; i < N; i++) delta[i] = final[i] - initial[i] - b[Outer + i];
            delta[gas.Energy] = ub - ua + b[Wc] + b[Wk] + b[Q] - b[OuterH] - b[DuctHeat] +
                (member.Cylinder.c.Reed.DynamicLeaf is null ? 0 : b[member.Cylinder.ReedDissipationIndex] + b[member.Cylinder.ReedImpactDissipationIndex]);
            delta[gas.Tag] = tb - ta + member.MarkerRemoved - b[OuterTag];
            var balance = MakeBalance(delta, member.Chemistry) with
            {
                DuctWallHeatJ = b[DuctHeat],
                SupportReactionImpulseNs = member.SupportReactionImpulse
            };
            return member.Cylinder.c.Reed.DynamicLeaf is null ? balance : balance with
            {
                ReedDissipatedEnergyJ = b[member.Cylinder.ReedDissipationIndex] + b[member.Cylinder.ReedImpactDissipationIndex],
                ReedViscousDissipationJ = b[member.Cylinder.ReedDissipationIndex],
                ReedImpactDissipationJ = b[member.Cylinder.ReedImpactDissipationIndex],
                ReedEnergyProjectionJ = b[member.Cylinder.ReedEnergyCorrectionIndex],
                ReedEnergyProjectionSignedJ = b[member.Cylinder.ReedEnergySignedCorrectionIndex],
                ReedSeatImpulseNs = b[member.Cylinder.ReedSeatImpulseIndex],
                ReedStopImpulseNs = b[member.Cylinder.ReedStopImpulseIndex]
            };
        }

        private (double Species, double Energy) JunctionResidual(ManifoldVolume? network, bool inlet, Span<double> total)
        {
            if (network is null) return default;
            Span<double> residual = stackalloc double[Width];
            residual.Clear();
            network.AccumulateResidual(inlet ? Intake(before) : Exhaust(before), inlet ? Intake(y) : Exhaust(y), residual);
            foreach (var member in members)
            {
                var outer = member.Boundary(y, inlet);
                for (int i = 0; i < Width; i++) residual[i] += outer[i];
            }
            double max = 0;
            for (int i = 0; i < Width; i++)
            {
                total[i] += residual[i];
                if (i < N) max = Math.Max(max, Math.Abs(residual[i]));
            }
            return (max, Math.Abs(residual[gas.Energy]));
        }

        private TwoStrokeBalance MakeBalance(ReadOnlySpan<double> delta, ReadOnlySpan<double> expected)
        {
            Span<double> elements = stackalloc double[4], species = stackalloc double[N];
            elements.Clear();
            double mass = 0;
            for (int i = 0; i < N; i++)
            {
                mass += delta[i];
                species[i] = delta[i] - expected[i];
                for (int e = 0; e < 4; e++) elements[e] += delta[i] * SpeciesThermodynamics.ElementMassFraction(i, e);
            }
            return new(mass, SpeciesMasses.From(species), elements[0], elements[1], elements[2], elements[3],
                delta[gas.Energy], delta[gas.Tag]);
        }

        private TwoStrokePoint Summarize(Member m, TwoStrokeBalance balance)
        {
            var s = m.State(y);
            double work = s[Wc] + s[Wk], displacement = c.Geometry.DisplacementM3;
            double shaft = work - c.FrictionMepPa(m.PeakP, m.Cylinder.meanSpeed, rpm) * displacement;
            double power = shaft * rpm / 60;
            double reference = displacement * c.Intake.PressurePa /
                (SpeciesThermodynamics.GasConstant(m.Cylinder.freshMixture) * c.Intake.TemperatureK);
            double supplied = s[Delivered] + s[ExhaustReturn];
            return new(rpm, work * rpm / 60, power, shaft / (2 * Math.PI), work / displacement, shaft / displacement,
                s[Wc], s[Wk], s[Q], s[FuelIn], m.Burned, power > 0 && s[FuelIn] > 0 ? s[FuelIn] * rpm / 60 * 3.6e9 / power : null,
                s[Delivered], s[TransferReturn], m.Trapped, s[Short], s[ExhaustReturn], s[Delivered] / reference,
                supplied > 0 ? m.Trapped / supplied : null, m.Trapped / m.TrappedMass, m.Trapped / reference,
                m.TrappedMass - m.Trapped, m.Composition, m.Residual, m.PeakP, m.PeakT, cycle, steps, accepted, rejected,
                m.Error, balance, Array.AsReadOnly(m.Trace.ToArray()))
            { CdExposure = m.Cylinder.BuildCdExposure(s) };
        }
    }
}
