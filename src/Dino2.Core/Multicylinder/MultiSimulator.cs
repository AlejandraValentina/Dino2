using System.Diagnostics;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Supercharging;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Multicylinder;

public static class MultiSimulator
{
    public static MultiResult Run(MultiConfiguration configuration, CancellationToken cancellation = default,
        IProgress<string>? progress = null) => Run(configuration, true, cancellation, progress);

    internal static MultiResult Run(MultiConfiguration configuration, bool captureTrace, CancellationToken cancellation,
        IProgress<string>? progress = null)
    {
        // Legacy path delegates to the generalized coupled cycle (single shared
        // intake/exhaust groups, identical cylinder template), preserving the
        // historical numerics; results are adapted back to the legacy types.
        var generalized = ToGeneralized(configuration);
        var result = RunGeneralized(generalized, captureTrace, cancellation, progress);
        var points = result.Points.Select(p => new MultiPoint(p.Rpm, p.Status, p.Detail, p.PeriodicError,
            p.Cycles, p.ElapsedMilliseconds, p.Metrics, p.Cylinders,
            p.Cycle.Select(s => LegacySample(s, configuration)).ToArray(), p.Balance,
            p.AcceptedSteps, p.RejectedSteps, p.CellEvaluations)).ToList();
        return new(configuration, points.AsReadOnly(), result.ElapsedMilliseconds) {
            Provenance = ResultProvenance.Capture(MultiConfiguration.ModelId, configuration.Cylinder.ModelIdentifier + "-network-recovery-v1") };
    }

    private static ManifoldSample LegacySample(GeneralizedManifoldSample sample, MultiConfiguration configuration)
    {
        double IntakeJunction() => sample.IntakeByGroup.Count > 0
            ? sample.IntakeByGroup.Values.First().JunctionPa : configuration.Cylinder.Intake.PressurePa;
        double IntakeTrunk() => sample.IntakeByGroup.Count > 0
            ? sample.IntakeByGroup.Values.First().TrunkPa : configuration.Cylinder.Intake.PressurePa;
        double ExhaustJunction() => sample.ExhaustByGroup.Count > 0
            ? sample.ExhaustByGroup.Values.First().JunctionPa : configuration.Cylinder.Exhaust.PressurePa;
        double ExhaustTrunk() => sample.ExhaustByGroup.Count > 0
            ? sample.ExhaustByGroup.Values.First().TrunkPa : configuration.Cylinder.Exhaust.PressurePa;
        return new(sample.CrankAngleDeg, IntakeJunction(), ExhaustJunction(), IntakeTrunk(), ExhaustTrunk(),
            sample.IndicatedTorqueNm);
    }

    internal static GeneralizedFourStrokeConfiguration ToGeneralized(MultiConfiguration configuration)
    {
        configuration.Validate();
        var phases = configuration.Phases.Values();
        var geometry = configuration.Cylinder.Geometry;
        var cylinders = phases.Select((phase, i) =>
        {
            double cyclePhase = Wrap(phase + 360);
            return new GeneralizedCylinder($"C{i + 1:00}", "B1", "R1", $"S{i + 1}", $"pin-{i + 1}",
                0, MulticylinderArchitecture.Wrap360(-cyclePhase), i * .06,
                geometry.BoreM, geometry.StrokeM, geometry.RodLengthM,
                .3, 0, cyclePhase);
        }).ToArray();
        var architecture = new GeneralizedArchitecture(GeneralizedLayout.Inline, 0, 0,
            PinMode.Independent, 720, 0, cylinders);
        bool shared = configuration.Manifolds is not null;
        return new GeneralizedFourStrokeConfiguration(architecture,
            phases.Select(_ => configuration.Cylinder).ToArray(),
            shared ? [new("intake-all", configuration.Manifolds!.Intake)] : [],
            shared ? [new("exhaust-all", configuration.Manifolds!.Exhaust)] : [],
            phases.Select(_ => new CylinderGasAssignment(shared ? "intake-all" : null,
                shared ? "exhaust-all" : null)).ToArray());
    }

    /// <summary>Generalized 4T network sweep (1.4): per-cylinder configs and manifold groups.</summary>
    public static GeneralizedMultiResult Run(GeneralizedFourStrokeConfiguration configuration,
        CancellationToken cancellation = default, IProgress<string>? progress = null) =>
        RunGeneralized(configuration, true, cancellation, progress);

    internal static GeneralizedMultiResult RunGeneralized(GeneralizedFourStrokeConfiguration configuration,
        bool captureTrace, CancellationToken cancellation, IProgress<string>? progress = null)
    {
        configuration.Validate();
        var clock = Stopwatch.StartNew();
        var points = new List<GeneralizedMultiPoint>();
        foreach (int rpm in configuration.TemplateCylinder.Speeds.Values())
        {
            cancellation.ThrowIfCancellationRequested();
            progress?.Report($"{rpm} RPM · {configuration.Count} cilindros");
            string? error = configuration.Cylinders
                .Select((c, i) => c.OperatingPointError(rpm) is { } e ? $"Cilindro {i + 1}: {e}" : null)
                .FirstOrDefault(e => e is not null);
            if (error is not null)
                points.Add(new(rpm, MultiStatus.OutsideDomain, error, 1, 0, 0, null, [], [], null));
            else
                points.Add(new CoupledCycle(configuration, rpm, captureTrace, progress).Run(cancellation));
        }
        return new(configuration, points.AsReadOnly(), clock.Elapsed.TotalMilliseconds)
        {
            Provenance = ResultProvenance.Capture(GeneralizedFourStrokeConfiguration.ModelId,
                configuration.TemplateCylinder.ModelIdentifier + (configuration.PhysicalNetwork is null
                    ? "-generalized-network-v1" : "-physical-network-v1"))
        };
    }

    internal static double Wrap(double angle) => FiringPhases.Wrap(angle, 720);

    private sealed class CoupledCycle
    {
        private enum EventKind { Boundary, ResetTag, IntakeClose, Fire, EndBurn, Freeze }
        private sealed record Event(Chamber Chamber, EventKind Kind);

        private sealed class Chamber
        {
            internal Chamber(ReactiveCylinder model, FourStrokeConfiguration config, int offset, double phase,
                int intakeGroup, int exhaustGroup)
            {
                Model = model;
                Config = config;
                Offset = offset;
                Phase = phase;
                IntakeGroup = intakeGroup;
                ExhaustGroup = exhaustGroup;
                Ivo = Wrap(config.IntakeValve.OpensDeg);
            }
            internal ReactiveCylinder Model { get; }
            internal FourStrokeConfiguration Config { get; }
            internal int Offset { get; }
            internal double Phase { get; }
            internal int IntakeGroup { get; }
            internal int ExhaustGroup { get; }
            internal double Ivo { get; }
            internal double IntervalStart, PeakPressure, PeakTemperature, PreviousWork = double.NaN;
            internal double InitialFuelTarget, InitialDuration, FreshAtClose, Consumed, Periodic;
            internal bool InitiallyBurning, InitiallyEquilibrating;
            internal List<CycleSample> Trace { get; } = [];
            internal double Local(double angle) => Wrap(angle - Phase);
            internal Span<double> At(double[] values) => values.AsSpan(Offset, Model.Dimension);
            internal Span<double> IntakeTotals(double[] values) => values.AsSpan(Offset + Model.Dimension, 2);
        }

        private readonly GeneralizedFourStrokeConfiguration config;
        private readonly FourStrokeConfiguration cylinder;
        private readonly int rpm;
        private readonly bool captureTrace;
        private readonly IProgress<string>? progress;
        private readonly double degreesPerSecond;
        private readonly Chamber[] chambers;
        private readonly GasEquation gas = new(SpeciesThermodynamics.ExtendedCount);
        private readonly ManifoldVolume[] intakeVolumes, exhaustVolumes;
        private readonly int[] intakeOffsets, exhaustOffsets;
        private readonly string[] intakeGroupIds, exhaustGroupIds;
        private readonly PhysicalGasCycle? physicalNetwork;
        private readonly double[] initial, stage, rate;
        private double[] state, next;
        private readonly List<GeneralizedManifoldSample> samples = [];
        private readonly SortedDictionary<double, List<Event>> events = [];
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long accepted, rejected;
        private int cycles;
        private double residual = 1;

        internal CoupledCycle(GeneralizedFourStrokeConfiguration config, int rpm, bool captureTrace, IProgress<string>? progress)
        {
            this.config = config;
            this.rpm = rpm;
            this.captureTrace = captureTrace;
            this.progress = progress;
            cylinder = config.TemplateCylinder;
            degreesPerSecond = rpm * 6.0;
            var phases = config.Architecture.SimulatorPhases4T();
            intakeGroupIds = config.IntakeGroups.Select(g => g.Id).ToArray();
            exhaustGroupIds = config.ExhaustGroups.Select(g => g.Id).ToArray();
            int GroupIndex(string[] ids, string? id) => id is null ? -1 : Array.IndexOf(ids, id);
            chambers = new Chamber[phases.Length];
            int size = 0;
            for (int i = 0; i < chambers.Length; i++)
            {
                var memberConfig = config.Cylinders[i];
                var assignment = config.Assignments[i];
                chambers[i] = new(new ReactiveCylinder(memberConfig, rpm), memberConfig, size, phases[i],
                    GroupIndex(intakeGroupIds, assignment.IntakeGroupId),
                    GroupIndex(exhaustGroupIds, assignment.ExhaustGroupId));
                size += chambers[i].Model.Dimension + 2;
            }
            double Area(double diameter) => Math.PI * diameter * diameter / 4;
            ManifoldVolume[] BuildVolumes(IReadOnlyList<GasManifoldGroup> groups, bool intakeSide, out int[] offsets)
            {
                var volumes = new ManifoldVolume[groups.Count];
                offsets = new int[groups.Count];
                for (int g = 0; g < groups.Count; g++)
                {
                    offsets[g] = size;
                    var members = chambers.Where(c => intakeSide ? c.IntakeGroup == g : c.ExhaustGroup == g).ToArray();
                    var first = members[0].Config;
                    var ducts = first.Ducts!;
                    double[] mixture = intakeSide
                        ? SpeciesThermodynamics.FreshMixture(first.Combustion.AirFuelRatio)
                        : SpeciesThermodynamics.ExhaustMixture(first.Combustion.AirFuelRatio);
                    Array.Resize(ref mixture, gas.SpeciesCount);
                    double tag = intakeSide ? 1 - mixture[0] : 0;
                    // ManifoldVolume scales a per-runner area by the member count,
                    // so pass the mean runner area (total = sum of member areas).
                    double runnerArea = members.Sum(c => Area(intakeSide
                        ? c.Config.Ducts!.Intake.ReservoirDiameterM
                        : c.Config.Ducts!.Exhaust.ReservoirDiameterM)) / members.Length;
                    var reservoir = intakeSide ? first.Intake : first.Exhaust;
                    if (intakeSide && config.PrescribedBoost is { } prescribed)
                        reservoir = new Reservoir(prescribed.PressurePa * (1 - prescribed.IntakePressureLossFraction),
                            prescribed.TemperatureK);
                    volumes[g] = new(groups[g].Side, gas, ducts.Scheme,
                        reservoir, mixture, tag, runnerArea,
                        members.Length, degreesPerSecond,
                        intakeSide ? ducts.IntakeBoundary : ducts.ExhaustBoundary,
                        entranceAreaRatio: intakeSide ? ducts.IntakeEntranceAreaRatio : ducts.ExhaustEntranceAreaRatio);
                    size += volumes[g].Dimension;
                }
                return volumes;
            }
            intakeVolumes = BuildVolumes(config.IntakeGroups, true, out intakeOffsets);
            exhaustVolumes = BuildVolumes(config.ExhaustGroups, false, out exhaustOffsets);
            if (config.PhysicalNetwork is not null)
            {
                physicalNetwork = new(config, gas, degreesPerSecond, size);
                size = physicalNetwork.EndOffset;
            }
            state = new double[size]; next = new double[size]; initial = new double[size];
            stage = new double[size]; rate = new double[size];
            foreach (var chamber in chambers) chamber.Model.Initialize(chamber.At(state), chamber.Local(0));
            for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].Initialize(IntakeAt(state, g));
            for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].Initialize(ExhaustAt(state, g));
            physicalNetwork?.Initialize(state);
        }

        private Span<double> IntakeAt(double[] y, int group) => y.AsSpan(intakeOffsets[group], intakeVolumes[group].Dimension);
        private Span<double> ExhaustAt(double[] y, int group) => y.AsSpan(exhaustOffsets[group], exhaustVolumes[group].Dimension);

        internal GeneralizedMultiPoint Run(CancellationToken cancellation)
        {
            try
            {
                int consecutive = 0;
                for (cycles = 1; cycles <= cylinder.Solver.MaximumCycles; cycles++)
                {
                    cancellation.ThrowIfCancellationRequested();
                    StartCycle();
                    Integrate(cancellation);
                    residual = PeriodicError();
                    if (cycles % 5 == 0)
                        progress?.Report($"{rpm} RPM · ciclo {cycles} · periodicidad {residual:E2}");
                    consecutive = cycles >= 3 && residual < cylinder.Solver.PeriodicTolerance ? consecutive + 1 : 0;
                    if (consecutive == 2) return Finish();
                }
                cycles = cylinder.Solver.MaximumCycles;
                return Incomplete(MultiStatus.NotPeriodic, "El estado conjunto de cilindros y colectores no alcanzó periodicidad.");
            }
            catch (ModelDomainException ex) { return Incomplete(MultiStatus.OutsideDomain, ex.Message); }
            catch (ArithmeticException ex) { return Incomplete(MultiStatus.NumericalFailure, ex.Message); }
        }

        private void StartCycle()
        {
            Array.Copy(state, initial, state.Length);
            samples.Clear();
            events.Clear();
            events.Add(720, []);
            foreach (var chamber in chambers)
            {
                var y = chamber.At(state);
                y.Slice(6, 5).Clear();
                y.Slice(12, 5).Clear();
                y.Slice(19, 2).Clear();
                chamber.Model.Ducts!.StartCycle(y);
                chamber.IntakeTotals(state).Clear();
                chamber.PeakTemperature = chamber.PeakPressure = chamber.Consumed = 0;
                chamber.InitiallyBurning = chamber.Model.ReactionActive;
                chamber.InitiallyEquilibrating = chamber.Model.IsEquilibrating;
                chamber.InitialDuration = chamber.Model.BurnDuration;
                chamber.InitialFuelTarget = chamber.Model.TargetFuel;
                chamber.Trace.Clear();
                Add(chamber, 0, EventKind.Boundary);
                Add(chamber, 180, EventKind.Boundary);
                Add(chamber, 540, EventKind.Boundary);
                Add(chamber, chamber.Ivo, EventKind.ResetTag);
                Add(chamber, chamber.Config.IntakeValve.ClosesDeg, EventKind.IntakeClose);
                Add(chamber, chamber.Config.ExhaustValve.OpensDeg, EventKind.Freeze);
                Add(chamber, chamber.Config.ExhaustValve.ClosesDeg, EventKind.Boundary);
                Add(chamber, chamber.Model.BurnStart, EventKind.Fire);
                if (chamber.InitiallyBurning)
                    Add(chamber, chamber.Model.BurnStart + chamber.InitialDuration, EventKind.EndBurn);
            }
            for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].StartCycle(IntakeAt(state, g));
            for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].StartCycle(ExhaustAt(state, g));
            physicalNetwork?.StartCycle(state);
            Sample(0);
        }

        private void Add(Chamber chamber, double local, EventKind kind, double after = 0)
        {
            double angle = Math.Round(Wrap(local + chamber.Phase), 9);
            if (angle == 0) angle = 720;
            if (angle <= after) return; // The end of a burn can fall in the next global cycle.
            if (!events.TryGetValue(angle, out var list)) events.Add(angle, list = []);
            list.Add(new(chamber, kind));
        }

        private void Integrate(CancellationToken cancellation)
        {
            double angle = 0, step = cylinder.Solver.MaximumStepDeg, nextSample = 1;
            Span<double> extents = stackalloc double[2];
            while (events.Count > 0)
            {
                var (boundary, ending) = events.First();
                events.Remove(boundary);
                foreach (var chamber in chambers)
                {
                    chamber.IntervalStart = chamber.Local(angle);
                    chamber.Model.PumpingInterval = chamber.IntervalStart < 180 - 1e-8 || chamber.IntervalStart >= 540 - 1e-8;
                }
                double start = angle;
                while (angle < boundary - 1e-9)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (accepted + rejected > 2_000_000) throw new ArithmeticException("Se excedió el límite de pasos acoplados.");
                    step = Math.Min(step, boundary - angle);
                    if (Advance(angle - start, ref step, out var invalid))
                    {
                        angle += step;
                        accepted++;
                        step = Math.Min(2 * step, cylinder.Solver.MaximumStepDeg);
                        if (angle >= nextSample && angle < boundary - 1e-9)
                        {
                            Sample(angle);
                            nextSample = Math.Floor(angle) + 1;
                        }
                    }
                    else
                    {
                        rejected++;
                        step *= .5;
                        if (step < 1e-7)
                        {
                            if (invalid is ModelDomainException)
                                throw new ModelDomainException($"{rpm} RPM a {angle:F5}°: {invalid.Message}");
                            throw new ArithmeticException($"Estado irresoluble a {angle:F5}° de cigüeñal. {invalid?.Message}");
                        }
                    }
                }
                angle = boundary;
                foreach (var (chamber, kind) in ending)
                {
                    var y = chamber.At(state);
                    switch (kind)
                    {
                        case EventKind.ResetTag: y[11] = 0; break;
                        case EventKind.IntakeClose: chamber.FreshAtClose = y[11]; break;
                        case EventKind.Fire:
                            chamber.Model.BeginReaction(y);
                            if (chamber.Model.TargetFuel > 0) y[11] = 0;
                            Add(chamber, chamber.Model.BurnStart + chamber.Model.BurnDuration, EventKind.EndBurn, boundary);
                            break;
                        case EventKind.EndBurn: chamber.Consumed += chamber.Model.CommitReaction(y); break;
                        case EventKind.Freeze:
                            extents.Clear();
                            chamber.Model.FreezeProducts(chamber.Config.ExhaustValve.OpensDeg, y, extents);
                            break;
                    }
                }
                Sample(angle);
                if (angle >= nextSample) nextSample = Math.Floor(angle) + 1;
            }
        }

        private bool Advance(double elapsedAngle, ref double step, out ArithmeticException? invalid)
        {
            invalid = null;
            try
            {
                step = Math.Min(step, .97 * Evaluate(elapsedAngle, state));
                for (int i = 0; i < state.Length; i++) stage[i] = state[i] + step * rate[i];
                if (step > Evaluate(elapsedAngle + step, stage)) return false;
                for (int i = 0; i < state.Length; i++) next[i] = .5 * (state[i] + stage[i] + step * rate[i]);
                for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].Validate(IntakeAt(next, g));
                for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].Validate(ExhaustAt(next, g));
                physicalNetwork?.Validate(next);
                Span<double> species = stackalloc double[gas.SpeciesCount];
                Span<double> peaks = stackalloc double[2 * chambers.Length];
                for (int i = 0; i < chambers.Length; i++)
                {
                    var chamber = chambers[i];
                    double angle = chamber.IntervalStart + elapsedAngle + step;
                    double volume = SliderCrank.At(chamber.Config.Geometry, angle).VolumeM3;
                    var y = chamber.At(next);
                    chamber.Model.Ducts!.ValidateState(y);
                    double t = chamber.Model.Resolve(angle, volume, y, species);
                    peaks[2 * i] = t;
                    peaks[2 * i + 1] = SpeciesThermodynamics.TotalMass(species) *
                        SpeciesThermodynamics.GasConstant(species) * t / volume;
                }
                for (int i = 0; i < chambers.Length; i++)
                {
                    chambers[i].PeakTemperature = Math.Max(chambers[i].PeakTemperature, peaks[2 * i]);
                    chambers[i].PeakPressure = Math.Max(chambers[i].PeakPressure, peaks[2 * i + 1]);
                }
                (state, next) = (next, state);
                return true;
            }
            catch (ArithmeticException ex) when (ex is NumericalStateException or ModelDomainException)
            {
                invalid = ex;
                return false;
            }
        }

        private double Evaluate(double elapsedAngle, double[] y)
        {
            double step = physicalNetwork?.Evaluate(y, rate) ?? double.PositiveInfinity;
            for (int g = 0; g < intakeVolumes.Length; g++)
                step = Math.Min(step, intakeVolumes[g].Evaluate(IntakeAt(y, g), IntakeAt(rate, g)) *
                    chambers.First(c => c.IntakeGroup == g).Config.Ducts!.Courant * degreesPerSecond);
            for (int g = 0; g < exhaustVolumes.Length; g++)
                step = Math.Min(step, exhaustVolumes[g].Evaluate(ExhaustAt(y, g), ExhaustAt(rate, g)) *
                    chambers.First(c => c.ExhaustGroup == g).Config.Ducts!.Courant * degreesPerSecond);
            for (int i = 0; i < chambers.Length; i++)
            {
                var chamber = chambers[i];
                var change = chamber.At(rate);
                var model = chamber.Model;
                model.Evaluate(chamber.IntervalStart + elapsedAngle, chamber.At(y), change,
                    chamber.IntakeGroup >= 0 ? intakeVolumes[chamber.IntakeGroup].Junction : physicalNetwork?.RunnerBoundary(i, true),
                    chamber.ExhaustGroup >= 0 ? exhaustVolumes[chamber.ExhaustGroup].Junction : physicalNetwork?.RunnerBoundary(i, false));
                step = Math.Min(step, model.CflDegrees);
                double massRate = model.Ducts!.IntakeMassRatePerDegree(change);
                var totals = chamber.IntakeTotals(rate);
                totals[0] = Math.Max(0, massRate);
                totals[1] = massRate;
                if (chamber.IntakeGroup >= 0)
                    intakeVolumes[chamber.IntakeGroup].ExchangeWithRunner(
                        model.Ducts.OuterFlux(change, true), IntakeAt(rate, chamber.IntakeGroup));
                if (chamber.ExhaustGroup >= 0)
                    exhaustVolumes[chamber.ExhaustGroup].ExchangeWithRunner(
                        model.Ducts.OuterFlux(change, false), ExhaustAt(rate, chamber.ExhaustGroup));
                if (physicalNetwork is { } network)
                {
                    network.ExchangeRunner(i, true, model.Ducts.OuterFlux(change, true), rate);
                    network.ExchangeRunner(i, false, model.Ducts.OuterFlux(change, false), rate);
                }
            }
            return step;
        }

        private void Sample(double angle)
        {
            if (!captureTrace) return;
            double gasTorque = 0;
            foreach (var chamber in chambers)
            {
                var sample = chamber.Model.Sample(chamber.Local(angle), chamber.At(state), chamber.Consumed);
                gasTorque += sample.PressurePa * SliderCrank.At(chamber.Config.Geometry, sample.AngleDeg).VolumeDerivativeM3PerDeg * 180 / Math.PI;
                chamber.Trace.Add(sample with { AngleDeg = angle });
            }
            var intakePressures = new Dictionary<string, ManifoldPressures>(StringComparer.Ordinal);
            for (int g = 0; g < intakeVolumes.Length; g++)
            {
                var p = intakeVolumes[g].Pressures(IntakeAt(state, g));
                intakePressures[intakeGroupIds[g]] = new(p.JunctionPa, p.TrunkPa);
            }
            var exhaustPressures = new Dictionary<string, ManifoldPressures>(StringComparer.Ordinal);
            for (int g = 0; g < exhaustVolumes.Length; g++)
            {
                var p = exhaustVolumes[g].Pressures(ExhaustAt(state, g));
                exhaustPressures[exhaustGroupIds[g]] = new(p.JunctionPa, p.TrunkPa);
            }
            samples.Add(new(angle, gasTorque, intakePressures, exhaustPressures)
                { NetworkNodes = physicalNetwork?.Sample(state) });
        }

        private double PeriodicError()
        {
            double maximum = 0;
            foreach (var chamber in chambers)
            {
                var a = chamber.At(initial);
                var b = chamber.At(state);
                double error = Normalized(a[5], b[5], 10);
                for (int i = 0; i < gas.SpeciesCount; i++)
                {
                    int index = ReactiveCylinder.MassIndex(i);
                    error = Math.Max(error, Normalized(a[index], b[index], 1e-7));
                }
                error = Math.Max(error, Normalized(a[11], b[11], 1e-7));
                if (chamber.InitiallyBurning != chamber.Model.ReactionActive) error = Math.Max(error, 1);
                if (chamber.InitiallyEquilibrating != chamber.Model.IsEquilibrating) error = Math.Max(error, 1);
                else if (chamber.InitiallyBurning)
                {
                    error = Math.Max(error, Normalized(chamber.InitialDuration, chamber.Model.BurnDuration, 1));
                    error = Math.Max(error, Normalized(chamber.InitialFuelTarget, chamber.Model.TargetFuel, 1e-7));
                }
                error = Math.Max(error, chamber.Model.Ducts!.PeriodicError(a, b));
                error = Math.Max(error, double.IsNaN(chamber.PreviousWork) ? 1 : Normalized(chamber.PreviousWork, b[6], 10));
                chamber.PreviousWork = b[6];
                chamber.Periodic = error;
                maximum = Math.Max(maximum, error);
            }
            for (int g = 0; g < intakeVolumes.Length; g++)
                maximum = Math.Max(maximum, intakeVolumes[g].PeriodicError(IntakeAt(initial, g), IntakeAt(state, g)));
            for (int g = 0; g < exhaustVolumes.Length; g++)
                maximum = Math.Max(maximum, exhaustVolumes[g].PeriodicError(ExhaustAt(initial, g), ExhaustAt(state, g)));
            return Math.Max(maximum, physicalNetwork?.PeriodicError(initial, state) ?? 0);
        }

        private static double Normalized(double a, double b, double scale) => Math.Abs(a - b) / (scale + Math.Abs(b));

        private static int StatusRank(Supercharging.CompressorDomainStatus status) => status switch
        {
            Supercharging.CompressorDomainStatus.Inside => 0,
            Supercharging.CompressorDomainStatus.ReverseFlow => 1,
            Supercharging.CompressorDomainStatus.Surge or Supercharging.CompressorDomainStatus.Choke => 2,
            _ => 3
        };

        private long CellEvaluations => chambers.Sum(c => c.Model.Ducts!.CellEvaluations) +
            ((intakeVolumes.Sum(v => v.Cells)) + (exhaustVolumes.Sum(v => v.Cells))) * (long)chambers[0].Model.Evaluations +
            (physicalNetwork is { } network ? network.Cells * network.Evaluations : 0);

        private GeneralizedMultiPoint Incomplete(MultiStatus status, string detail) => new(rpm, status, detail, residual,
            cycles, clock.Elapsed.TotalMilliseconds, null, [], [], null, accepted, rejected, CellEvaluations);

        private GeneralizedMultiPoint Finish()
        {
            var contributions = new CylinderContribution[chambers.Length];
            // Compressor shaft work (once per compressor, from its ledger) is allocated to
            // cylinders in proportion to their net work so per-cylinder brakes sum to the
            // aggregate brake; the aggregate identity is work - friction - compressor.
            var componentSummaries = physicalNetwork?.ComponentSummaries(state) ?? [];
            double compressorShaftWork = componentSummaries.Where(s => s.Kind is
                    GasLinkComponentKind.CompressorRoots or GasLinkComponentKind.CompressorScrew or GasLinkComponentKind.CompressorCentrifugal)
                .Sum(s => s.ShaftWorkJPerCycle);
            double crankCompressorWork = componentSummaries.Where(s => s.DriveSource == CompressorDriveSource.Crankshaft)
                .Sum(s => s.ShaftWorkJPerCycle);
            double turboCompressorWork = componentSummaries.Where(s => s.DriveSource == CompressorDriveSource.TurboShaft)
                .Sum(s => s.ShaftWorkJPerCycle);
            double turbineShaftWork = componentSummaries.Sum(s => s.TurbineShaftWorkJPerCycle);
            var shaftSummaries = physicalNetwork?.TurboShaftSummaries(initial, state) ?? [];
            double turboMechanicalLoss = componentSummaries.Sum(s => s.MechanicalLossJPerCycle) +
                shaftSummaries.Sum(s => s.BearingLossJPerCycle);
            double totalNetWork = chambers.Sum(c => c.At(state)[6]);
            double work = 0, friction = 0, fresh = 0, fuel = 0, runnerMomentum = 0;
            double interfaceSpecies = 0, interfaceEnergy = 0;
            Span<double> inventory = stackalloc double[gas.Size];
            Span<double> transported = stackalloc double[gas.SpeciesCount];
            inventory.Clear();
            for (int i = 0; i < chambers.Length; i++)
            {
                var chamber = chambers[i];
                var a = chamber.At(initial);
                var b = chamber.At(state);
                double loss = LossModels.FrictionMep(chamber.Config.Friction, chamber.PeakPressure,
                    2 * chamber.Config.Geometry.StrokeM * rpm / 60) * chamber.Config.Geometry.DisplacementM3;
                var totals = chamber.IntakeTotals(state);
                double compressorShare = compressorShaftWork == 0 ? 0
                    : Math.Abs(totalNetWork) > 0 ? compressorShaftWork * b[6] / totalNetWork
                    : compressorShaftWork / chambers.Length;
                contributions[i] = new(i + 1, chamber.Phase, b[6], b[7], loss, b[6] * rpm / 120,
                    (b[6] - loss - compressorShare) * rpm / 120, chamber.FreshAtClose, totals[0], totals[1], chamber.Model.SocResidual,
                    chamber.PeakPressure, chamber.PeakTemperature, chamber.Periodic, chamber.Model.ExtrapolatedCorrelation,
                    Array.AsReadOnly(chamber.Trace.ToArray()));
                work += b[6]; friction += loss; fresh += chamber.FreshAtClose; fuel += b[10];
                var ducts = chamber.Model.Ducts!;
                ducts.AccumulateStorageChange(a, b, inventory);
                if (chamber.IntakeGroup < 0 && physicalNetwork?.RunnerBoundary(i, true) is null)
                {
                    var outerA = ducts.OuterFlux(b, true);
                    for (int k = 0; k < gas.Size; k++) inventory[k] -= outerA[k];
                }
                if (chamber.ExhaustGroup < 0 && physicalNetwork?.RunnerBoundary(i, false) is null)
                {
                    var outerB = ducts.OuterFlux(b, false);
                    for (int k = 0; k < gas.Size; k++) inventory[k] -= outerB[k];
                }
                for (int k = 0; k < gas.SpeciesCount; k++)
                {
                    int index = ReactiveCylinder.MassIndex(k);
                    inventory[k] += b[index] - a[index];
                    transported[k] = b[ReactiveCylinder.FlowIndex(k)];
                }
                inventory[gas.Energy] += b[5] - a[5] + b[8] + b[6] - ducts.Heat(b);
                var balance = ducts.Balance(a, b, transported, b[9]);
                runnerMomentum = Math.Max(runnerMomentum, balance.Momentum);
                interfaceSpecies = Math.Max(interfaceSpecies, balance.Species);
                interfaceEnergy = Math.Max(interfaceEnergy, balance.Energy);
            }
            {
                Span<double> sideBalance = stackalloc double[gas.Size];
                for (int g = 0; g < intakeVolumes.Length; g++)
                {
                    sideBalance.Clear();
                    intakeVolumes[g].AccumulateResidual(IntakeAt(initial, g), IntakeAt(state, g), sideBalance);
                    for (int k = 0; k < gas.Size; k++) inventory[k] += sideBalance[k];
                    foreach (var chamber in chambers.Where(c => c.IntakeGroup == g))
                    {
                        var outer = chamber.Model.Ducts!.OuterFlux(chamber.At(state), true);
                        for (int k = 0; k < gas.Size; k++) sideBalance[k] += outer[k];
                    }
                    for (int k = 0; k < gas.SpeciesCount; k++)
                        interfaceSpecies = Math.Max(interfaceSpecies, Math.Abs(sideBalance[k]));
                    interfaceEnergy = Math.Max(interfaceEnergy, Math.Abs(sideBalance[gas.Energy]));
                }
                for (int g = 0; g < exhaustVolumes.Length; g++)
                {
                    sideBalance.Clear();
                    exhaustVolumes[g].AccumulateResidual(ExhaustAt(initial, g), ExhaustAt(state, g), sideBalance);
                    for (int k = 0; k < gas.Size; k++) inventory[k] += sideBalance[k];
                    foreach (var chamber in chambers.Where(c => c.ExhaustGroup == g))
                    {
                        var outer = chamber.Model.Ducts!.OuterFlux(chamber.At(state), false);
                        for (int k = 0; k < gas.Size; k++) sideBalance[k] += outer[k];
                    }
                    for (int k = 0; k < gas.SpeciesCount; k++)
                        interfaceSpecies = Math.Max(interfaceSpecies, Math.Abs(sideBalance[k]));
                    interfaceEnergy = Math.Max(interfaceEnergy, Math.Abs(sideBalance[gas.Energy]));
                }
            }
            if (physicalNetwork is { } network)
            {
                var networkBalance = network.AccumulateResidual(initial, state, inventory,
                    (index, intake) => chambers[index].Model.Ducts!.OuterFlux(chambers[index].At(state), intake).ToArray());
                interfaceSpecies = Math.Max(interfaceSpecies, networkBalance.Species);
                interfaceEnergy = Math.Max(interfaceEnergy, networkBalance.Energy);
            }
            double mass = 0, maxElement = 0;
            for (int k = 0; k < gas.SpeciesCount; k++) mass += inventory[k];
            for (int element = 0; element < 4; element++)
            {
                double amount = 0;
                for (int k = 0; k < gas.SpeciesCount; k++)
                    amount += inventory[k] * SpeciesThermodynamics.ElementMassFraction(k, element);
                maxElement = Math.Max(maxElement, Math.Abs(amount));
            }
            double brake = work - friction - crankCompressorWork, displacement = config.DisplacementM3;
            double[] air = [0, 21 * SpeciesThermodynamics.MolecularWeight(1), 79 * SpeciesThermodynamics.MolecularWeight(2), 0, 0];
            double referenceMass = chambers.Sum(c => c.Config.Intake.PressurePa /
                (c.Config.Intake.TemperatureK * SpeciesThermodynamics.GasConstant(air)) *
                c.Config.Geometry.DisplacementM3);
            var supercharging = config.PrescribedBoost is not null
                ? SuperchargingPointSummary.Prescribed()
                : componentSummaries.Count > 0
                    ? new SuperchargingPointSummary(compressorShaftWork, compressorShaftWork * rpm / 120,
                        (crankCompressorWork + turboCompressorWork) * rpm / 120, componentSummaries,
                        componentSummaries.MaxBy(s => StatusRank(s.DomainStatus))!.DomainStatus, false)
                    {
                        CrankshaftCompressorWorkJPerCycle = crankCompressorWork,
                        TurboCompressorWorkJPerCycle = turboCompressorWork,
                        TurbineShaftWorkJPerCycle = turbineShaftWork,
                        MechanicalLossJPerCycle = turboMechanicalLoss,
                        TurboShafts = shaftSummaries
                    }
                    : null;
            var outsideComponentDomain = componentSummaries.Where(s => s.DomainStatus != Supercharging.CompressorDomainStatus.Inside).ToArray();
            var runStatus = outsideComponentDomain.Length == 0 ? MultiStatus.Converged : MultiStatus.OutsideDomain;
            string? runDetail = outsideComponentDomain.Length == 0 ? null :
                "No se acepta como punto físico: " + string.Join("; ", outsideComponentDomain.Select(s =>
                    $"{s.LinkId}={s.DomainStatus}{(string.IsNullOrWhiteSpace(s.Detail) ? "" : $" ({s.Detail})")}"));
            return new(rpm, runStatus, runDetail, residual, cycles, clock.Elapsed.TotalMilliseconds,
                new(work * rpm / 120, brake * rpm / 120, work / (4 * Math.PI), brake / (4 * Math.PI),
                    work / displacement, brake / displacement, fresh / referenceMass, work, friction, fuel)
                { CompressorWorkJ = compressorShaftWork, CompressorPowerW = compressorShaftWork * rpm / 120,
                    CrankCompressorWorkJ = crankCompressorWork, TurboCompressorWorkJ = turboCompressorWork,
                    TurbineShaftWorkJ = turbineShaftWork, TurboMechanicalLossJ = turboMechanicalLoss },
                Array.AsReadOnly(contributions), Array.AsReadOnly(samples.ToArray()),
                new(mass, maxElement, inventory[gas.Energy], Math.Abs(inventory[2]), interfaceSpecies, interfaceEnergy, runnerMomentum),
                accepted, rejected, CellEvaluations)
            { Supercharging = supercharging };
        }
    }
}
