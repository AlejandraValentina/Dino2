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
            cycle = LegacyJointCycle(configuration, restart.Rpm, 1, 1, restart);
            var point = ToLegacy(cycle.Run(trace, cancellation, null), configuration);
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
        var cycle = LegacyJointCycle(control, rpm, 1, 1);
        var reference = Run(cycle);
        if (reference.Status != TwoStrokeRunStatus.Periodic) return (reference, null, null);
        var radiating = control with { Cylinder = control.Cylinder with
        {
            Numerics = control.Cylinder.Numerics with { RadiatingExhaust = true, RadiationFlanged = flanged }
        } };
        radiating.Validate();
        var loaded = LegacyJointCycle(radiating, rpm, 1, 1);
        timer.Restart();
        var response = Run(loaded, cycle);
        return (reference, response, response.Status == TwoStrokeRunStatus.Periodic ? loaded.LastCheckpoint : null);

        MultiTwoStrokeRun Run(JointCycle model, JointCycle? initial = null)
        {
            try
            {
                if (initial is not null) model.InitializeFromConventionalExhaust(initial);
                var point = ToLegacy(model.Run(true, default, activity), control);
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

    private static Supercharging.CompressorInlet AmbientInlet(TwoStrokeConfiguration template)
    {
        double[] fresh = SpeciesThermodynamics.FreshMixture(template.Combustion.AirFuelRatio);
        double gamma = SpeciesThermodynamics.Gamma(fresh, template.Intake.TemperatureK);
        double r = SpeciesThermodynamics.GasConstant(fresh);
        return new(template.Intake.PressurePa, template.Intake.TemperatureK,
            template.Intake.PressurePa / (r * template.Intake.TemperatureK), gamma, r);
    }

    private static double MeanFreshFlowKgPerS(GeneralizedTwoStrokePoint point, int rpm) =>
        point.Cylinders.Sum(c => c.Point.FreshDeliveredKg - c.Point.FreshTransferReturnKg
            + c.Point.FreshExhaustOutKg - c.Point.FreshExhaustReturnKg) * rpm / 60;

    private static GeneralizedTwoStrokePoint AdjustGeneralized(GeneralizedTwoStrokePoint point,
        Supercharging.EngineSupercharging chain, Supercharging.MeanCoupledPoint coupled, double mdot, int iterations, bool converged, int rpm, double totalDisplacement)
    {
        double shaftPower = coupled.Compressor.ShaftPowerW;
        double compWork = shaftPower * 60 / rpm;
        double newShaftPower = point.ShaftPowerW - shaftPower;
        return point with
        {
            ShaftPowerW = newShaftPower,
            ShaftTorqueNm = (point.BmepPa * totalDisplacement - compWork) / (2 * Math.PI),
            BmepPa = (point.BmepPa * totalDisplacement - compWork) / totalDisplacement,
            BsfcGPerKwh = newShaftPower > 0 && point.Cylinders.Sum(c => c.Point.FuelMassKg) > 0
                ? point.Cylinders.Sum(c => c.Point.FuelMassKg) * rpm / 60 * 3.6e9 / newShaftPower : null,
            Supercharging = new(chain.Compressor.Kind, coupled.OutletPressurePa, coupled.OutletTemperatureK,
                mdot, shaftPower, coupled.Compressor.GasPowerW, coupled.Intercooler?.HeatExtractedW ?? 0,
                coupled.DomainStatus, iterations, converged)
        };
    }

    private static MultiTwoStrokeRun SolveLegacyMeanCoupled(MultiTwoStrokeConfiguration configuration, int rpm,
        bool trace, CancellationToken cancellation, IProgress<string>? activity, Stopwatch timer)
    {
        if (configuration.SharedIntake is null)
            return new(rpm, TwoStrokeRunStatus.OutsideDomain, null,
                "La sobrealimentación 2T multicilíndrica física de 1.5 requiere admisión común compartida (SharedIntake).",
                null, timer.Elapsed.TotalMilliseconds);
        var chain = configuration.Cylinder.Supercharging!;
        var inlet = AmbientInlet(configuration.Cylinder);
        double mdot = inlet.DensityKgM3 * configuration.Cylinder.Geometry.DisplacementM3
            * configuration.Phases.Count * rpm / 60;
        double p3 = Math.Min(Supercharging.MeanCoupledCompressor.EstimateOutlet(chain, inlet, rpm, mdot).OutletPressurePa, 290000);
        GeneralizedTwoStrokePoint? point = null;
        bool converged = false;
        int iterations = 0;
        Supercharging.MeanCoupledPoint? coupled = null;
        JointCycle? previousCycle = null;
        double bestRelError = double.PositiveInfinity;
        GeneralizedTwoStrokePoint? bestPoint = null;
        Supercharging.MeanCoupledPoint? bestCoupled = null;
        double bestMdot = mdot;
        int bestIteration = 0;
        for (iterations = 1; iterations <= 16; iterations++)
        {
            var atPressure = Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            var boosted = configuration with
            {
                Cylinder = configuration.Cylinder with { Intake = new Reservoir(p3, atPressure.OutletTemperatureK), Supercharging = null }
            };
            var cycle = LegacyJointCycle(boosted, rpm, 1, 1);
            if (previousCycle is not null)
            {
                try { cycle.InitializeFromConventionalExhaust(previousCycle); }
                catch (Exception ex) when (ex is IndexOutOfRangeException or InvalidOperationException) { }
            }
            previousCycle = cycle;
            point = configuration.AcceleratePeriodicity
                ? cycle.RunAccelerated(trace, cancellation, activity)
                : cycle.Run(trace, cancellation, activity);
            mdot = Math.Max(0, MeanFreshFlowKgPerS(point, rpm));
            coupled = Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            double error = coupled.Compressor.MassFlowKgPerS - mdot;
            double relError = Math.Abs(error) / Math.Max(mdot, 1e-12);
            if (relError < bestRelError) { bestRelError = relError; bestPoint = point; bestCoupled = coupled; bestMdot = mdot; bestIteration = iterations; }
            if (relError <= .02 && iterations > 1) { converged = true; break; }
            double step = Math.Clamp(p3 * .18 * error / Math.Max(mdot, 1e-12), -.08 * p3, .08 * p3);
            p3 = Math.Clamp(p3 + step, inlet.PressurePa * .95, 290000);
        }
        if (!converged && bestPoint is not null) { point = bestPoint; coupled = bestCoupled; mdot = bestMdot; iterations = bestIteration; }
        var finalEval = coupled ?? Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
        double totalDisplacement = configuration.Phases.Count * configuration.Cylinder.Geometry.DisplacementM3;
        var generalized = AdjustGeneralized(point!, chain, finalEval, mdot, iterations, converged, rpm, totalDisplacement);
        var legacy = ToLegacy(generalized, configuration) with { Supercharging = generalized.Supercharging };
        return CoupledLegacyRun(rpm, legacy, finalEval, converged, iterations, timer);
    }

    private static GeneralizedTwoStrokeRun SolveGeneralizedMeanCoupled(GeneralizedTwoStrokeConfiguration configuration, int rpm,
        bool trace, CancellationToken cancellation, IProgress<string>? activity, Stopwatch timer)
    {
        if (configuration.IntakeGroups.Count != 1)
            return new(rpm, TwoStrokeRunStatus.OutsideDomain, null,
                "La sobrealimentación 2T generalizada de 1.5 requiere un único grupo de admisión común.", null, timer.Elapsed.TotalMilliseconds);
        var chain = configuration.Supercharging!;
        var template = configuration.TemplateCylinder;
        var inlet = AmbientInlet(template);
        double mdot = inlet.DensityKgM3 * configuration.DisplacementM3 * rpm / 60;
        double p3 = Math.Min(Supercharging.MeanCoupledCompressor.EstimateOutlet(chain, inlet, rpm, mdot).OutletPressurePa, 290000);
        GeneralizedTwoStrokePoint? point = null;
        bool converged = false;
        int iterations = 0;
        Supercharging.MeanCoupledPoint? coupled = null;
        JointCycle? previousCycle = null;
        for (iterations = 1; iterations <= 32; iterations++)
        {
            var atPressure = Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            var boosted = configuration with
            {
                Cylinders = configuration.Cylinders.Select(c => c with
                { Intake = new Reservoir(p3, atPressure.OutletTemperatureK), Supercharging = null }).ToArray(),
                Supercharging = null
            };
            var cycle = GeneralizedJointCycle(boosted, rpm);
            if (previousCycle is not null)
            {
                try { cycle.InitializeFromConventionalExhaust(previousCycle); }
                catch (Exception ex) when (ex is IndexOutOfRangeException or InvalidOperationException) { }
            }
            previousCycle = cycle;
            point = configuration.AcceleratePeriodicity
                ? cycle.RunAccelerated(trace, cancellation, activity)
                : cycle.Run(trace, cancellation, activity);
            mdot = Math.Max(0, MeanFreshFlowKgPerS(point, rpm));
            coupled = Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            double error = coupled.Compressor.MassFlowKgPerS - mdot;
            if (Math.Abs(error) <= .02 * Math.Max(mdot, 1e-12) && iterations > 1) { converged = true; break; }
            double step = Math.Clamp(p3 * .18 * error / Math.Max(mdot, 1e-12), -.08 * p3, .08 * p3);
            p3 = Math.Clamp(p3 + step, inlet.PressurePa * .95, 290000);
        }
        var finalEval = coupled ?? Supercharging.MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
        var adjusted = AdjustGeneralized(point!, chain, finalEval, mdot, iterations, converged, rpm, configuration.DisplacementM3);
        return CoupledRun(rpm, adjusted, finalEval, converged, iterations, timer);
    }

    private static GeneralizedTwoStrokeRun CoupledRun(int rpm, GeneralizedTwoStrokePoint point,
        Supercharging.MeanCoupledPoint coupled, bool converged, int iterations, Stopwatch timer)
    {
        if (!converged)
            return new(rpm, TwoStrokeRunStatus.NonConverged, point,
                $"El acoplamiento medio compresor↔motor no cerró en {iterations} iteraciones; el punto no se acepta como resultado físico.",
                null, timer.Elapsed.TotalMilliseconds);
        if (coupled.DomainStatus != Supercharging.CompressorDomainStatus.Inside)
            return new(rpm, TwoStrokeRunStatus.OutsideDomain, point,
                $"Compresor fuera de dominio ({coupled.DomainStatus}); el punto no se acepta como resultado físico.",
                null, timer.Elapsed.TotalMilliseconds);
        return new(rpm, TwoStrokeRunStatus.Periodic, point, null, null, timer.Elapsed.TotalMilliseconds);
    }

    private static MultiTwoStrokeRun CoupledLegacyRun(int rpm, MultiTwoStrokePoint point,
        Supercharging.MeanCoupledPoint coupled, bool converged, int iterations, Stopwatch timer)
    {
        if (!converged)
            return new(rpm, TwoStrokeRunStatus.NonConverged, point,
                $"El acoplamiento medio compresor↔motor no cerró en {iterations} iteraciones; el punto no se acepta como resultado físico.",
                null, timer.Elapsed.TotalMilliseconds);
        if (coupled.DomainStatus != Supercharging.CompressorDomainStatus.Inside)
            return new(rpm, TwoStrokeRunStatus.OutsideDomain, point,
                $"Compresor fuera de dominio ({coupled.DomainStatus}); el punto no se acepta como resultado físico.",
                null, timer.Elapsed.TotalMilliseconds);
        return new(rpm, TwoStrokeRunStatus.Periodic, point, null, null, timer.Elapsed.TotalMilliseconds);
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
                if (configuration.Cylinder.Supercharging is not null)
                {
                    run = SolveLegacyMeanCoupled(configuration, rpm, trace, cancellation, activity, timer);
                }
                else
                {
                    cycle = LegacyJointCycle(configuration, rpm, initialDensityFactor, initialThermalFactor);
                    var point = configuration.AcceleratePeriodicity
                        ? cycle.RunAccelerated(trace, cancellation, activity)
                        : cycle.Run(trace, cancellation, activity);
                    run = new(rpm, TwoStrokeRunStatus.Periodic, ToLegacy(point, configuration), null, cycle.Diagnostic, timer.Elapsed.TotalMilliseconds);
                }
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


    private static JointCycle LegacyJointCycle(MultiTwoStrokeConfiguration configuration, int rpm,
        double initialDensityFactor, double initialThermalFactor, MultiTwoStrokeRestartState? restart = null)
    {
        var phases = configuration.Phases.Values();
        var configs = phases.Select((_, i) => configuration.BlairProfilesByCylinder is { } profiles
            ? configuration.Cylinder with { CustomBlairProfile = profiles[i], Blair1990Scavenging = null }
            : configuration.Cylinder).ToArray();
        GasManifoldGroup[] intakeGroups = configuration.SharedIntake is { } a ? [new("intake-all", a)] : [];
        TwoStrokeExhaustGroup[] exhaustGroups = configuration.SharedExhaust is { } e ? [new("exhaust-all", e)] : [];
        var assignments = phases.Select(_ => new CylinderGasAssignment(
            configuration.SharedIntake is null ? null : "intake-all",
            configuration.SharedExhaust is null ? null : "exhaust-all")).ToArray();
        return new JointCycle(configs, phases, intakeGroups, exhaustGroups, assignments, false, 0,
            configuration.RequiredVerificationCycles, MultiTwoStrokeConfiguration.RestartFingerprint(configuration),
            rpm, initialDensityFactor, initialThermalFactor, restart);
    }

    private static JointCycle GeneralizedJointCycle(GeneralizedTwoStrokeConfiguration configuration, int rpm,
        double initialDensityFactor = 1, double initialThermalFactor = 1, MultiTwoStrokeRestartState? restart = null)
    {
        var configs = configuration.Cylinders.Select((config, i) =>
            configuration.BlairProfilesByCylinder is { } profiles
                ? config with { CustomBlairProfile = profiles[i], Blair1990Scavenging = null }
                : config).ToArray();
        double[] opens = configs.Select(config => new TwoStrokeSimulator(config, rpm).open).ToArray();
        double[] phases = configuration.Architecture.SimulatorPhases2T(opens);
        return new JointCycle(configs, phases, configuration.IntakeGroups, configuration.ExhaustGroups,
            configuration.Assignments, configuration.SharedCrankcase, configuration.SharedCrankcaseMinimumM3,
            configuration.RequiredVerificationCycles, GeneralizedTwoStrokeConfiguration.RestartFingerprint(configuration),
            rpm, initialDensityFactor, initialThermalFactor, restart);
    }

    private static MultiTwoStrokePoint ToLegacy(GeneralizedTwoStrokePoint point, MultiTwoStrokeConfiguration legacy)
    {
        _ = legacy;
        return new(point.Rpm, point.IndicatedPowerW, point.ShaftPowerW, point.IndicatedTorqueNm,
            point.ShaftTorqueNm, point.ImepPa, point.BmepPa, point.BsfcGPerKwh, point.Cylinders,
            point.Cycle.Select(s => new MultiTwoStrokeSample(s.AngleDeg,
                s.IntakeByGroup.Count > 0 ? s.IntakeByGroup.Values.First().JunctionPa : null,
                s.ExhaustByGroup.Count > 0 ? s.ExhaustByGroup.Values.First().JunctionPa : null,
                s.IntakeByGroup.Count > 0 ? s.IntakeByGroup.Values.First().TrunkPa : null,
                s.ExhaustByGroup.Count > 0 ? s.ExhaustByGroup.Values.First().TrunkPa : null,
                s.GasTorqueNm)
            {
                RadiatedAcousticPowerW = s.RadiatedAcousticPowerW,
                IncidentAcousticPressurePa = s.IncidentAcousticPressurePa,
                ExhaustMouthPressurePa = s.ExhaustMouthPressurePa,
                ExhaustMouthOutwardVelocityMps = s.ExhaustMouthOutwardVelocityMps
            }).ToArray(),
            point.Balance, point.MaximumInterfaceSpeciesKg, point.MaximumInterfaceEnergyJ, point.CellEvaluations);
    }

    /// <summary>Generalized 2T network sweep (1.4): per-cylinder configs, manifold groups, optional shared crankcase.</summary>
    public static GeneralizedTwoStrokeSweep Sweep(GeneralizedTwoStrokeConfiguration configuration, bool trace = true,
        IProgress<GeneralizedTwoStrokeRun>? progress = null, CancellationToken cancellation = default,
        IProgress<string>? activity = null)
    {
        configuration.Validate();
        var results = new List<GeneralizedTwoStrokeRun>();
        foreach (int rpm in configuration.TemplateCylinder.SpeedValues())
        {
            cancellation.ThrowIfCancellationRequested();
            var timer = Stopwatch.StartNew();
            JointCycle? cycle = null;
            GeneralizedTwoStrokeRun run;
            try
            {
                foreach (var memberConfig in configuration.Cylinders) memberConfig.ValidateOperatingPoint(rpm);
                if (configuration.Supercharging is not null)
                {
                    run = SolveGeneralizedMeanCoupled(configuration, rpm, trace, cancellation, activity, timer);
                }
                else
                {
                    cycle = GeneralizedJointCycle(configuration, rpm);
                    var point = configuration.AcceleratePeriodicity
                        ? cycle.RunAccelerated(trace, cancellation, activity)
                        : cycle.Run(trace, cancellation, activity);
                    run = new(rpm, TwoStrokeRunStatus.Periodic, point, null, cycle.Diagnostic, timer.Elapsed.TotalMilliseconds);
                }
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
        return new(configuration, results.AsReadOnly())
        {
            Provenance = ResultProvenance.Capture(GeneralizedTwoStrokeConfiguration.ModelId,
                "generalized-network-v1")
        };
    }

    /// <summary>Resume a generalized 2T joint run from a checkpoint of the same configuration.</summary>
    public static GeneralizedTwoStrokeRun Resume(GeneralizedTwoStrokeConfiguration configuration,
        MultiTwoStrokeRestartState restart, bool trace = true, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(restart);
        configuration.Validate();
        if (!restart.IsCompatible(configuration, restart.Rpm))
            throw new ArgumentException("El reinicio conjunto no coincide con configuración, fases o RPM.", nameof(restart));
        foreach (var memberConfig in configuration.Cylinders) memberConfig.ValidateOperatingPoint(restart.Rpm);
        var timer = Stopwatch.StartNew();
        JointCycle? cycle = null;
        try
        {
            cycle = GeneralizedJointCycle(configuration, restart.Rpm, 1, 1, restart);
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

    private sealed partial class JointCycle
    {
        private sealed class Member(TwoStrokeSimulator cylinder, int offset, double phase, int intakeGroup, int exhaustGroup)
        {
            internal TwoStrokeSimulator Cylinder { get; } = cylinder;
            internal double Phase { get; } = phase;
            internal int IntakeGroup { get; } = intakeGroup;
            internal int ExhaustGroup { get; } = exhaustGroup;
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

        private readonly TwoStrokeConfiguration c;
        private readonly int rpm;
        private readonly int requiredVerificationCycles;
        private readonly string restartFingerprintValue;
        private readonly double[] memberPhases;
        private readonly bool sharedCrankcase;
        private readonly double sharedCrankcaseMinimumM3;
        private double segmentGlobalStart, ratesGlobalAngle;
        private readonly Member[] members;
        private readonly ManifoldVolume[] intakeVolumes, exhaustVolumes;
        private readonly int[] intakeOffsets, exhaustOffsets;
        private readonly int sharedCaseOffset;
        private readonly string[] intakeGroupIds, exhaustGroupIds;
        private readonly GasEquation gas = new(N);
        private readonly SortedDictionary<double, List<(Member Member, double Local)>> events = new() { [360] = [] };
        private double[] y, candidate;
        private readonly double[] before, twoCyclesAgo, k1, k2, stage;
        private readonly TwoStrokeSample[] first, second;
        private readonly List<GeneralizedTwoStrokeSample> trace = [];
        private int accepted, rejected, steps, cycle;
        private int periodicStreak, continuousCycles;
        private long cellEvaluations;
        private MultiTwoStrokeRestartState? restartCheckpoint;
        internal TwoStrokeConvergence? Diagnostic { get; private set; }
        internal MultiTwoStrokeRestartState? LastCheckpoint => restartCheckpoint;

        internal JointCycle(IReadOnlyList<TwoStrokeConfiguration> memberConfigs, double[] simulatorPhases,
            IReadOnlyList<GasManifoldGroup> intakeGroups, IReadOnlyList<TwoStrokeExhaustGroup> exhaustGroups,
            IReadOnlyList<CylinderGasAssignment> assignments, bool sharedCrankcase, double sharedCrankcaseMinimumM3,
            int requiredVerificationCycles, string restartFingerprint,
            int rpm, double initialDensityFactor, double initialThermalFactor,
            MultiTwoStrokeRestartState? restart = null)
        {
            c = memberConfigs[0];
            this.rpm = rpm;
            this.requiredVerificationCycles = requiredVerificationCycles;
            restartFingerprintValue = restartFingerprint;
            memberPhases = simulatorPhases;
            this.sharedCrankcase = sharedCrankcase;
            this.sharedCrankcaseMinimumM3 = sharedCrankcaseMinimumM3;
            intakeGroupIds = intakeGroups.Select(g => g.Id).ToArray();
            exhaustGroupIds = exhaustGroups.Select(g => g.Id).ToArray();
            members = new Member[simulatorPhases.Length];
            int size = 0;
            for (int i = 0; i < simulatorPhases.Length; i++)
            {
                var assignment = assignments[i];
                int intakeGroup = assignment.IntakeGroupId is null ? -1 : Array.IndexOf(intakeGroupIds, assignment.IntakeGroupId);
                int exhaustGroup = assignment.ExhaustGroupId is null ? -1 : Array.IndexOf(exhaustGroupIds, assignment.ExhaustGroupId);
                var cylinder = new TwoStrokeSimulator(memberConfigs[i], rpm,
                    exhaustPrimary: exhaustGroup >= 0 ? exhaustGroups[exhaustGroup].Exhaust.Primary : null);
                if (sharedCrankcase)
                    cylinder.SharedCrankcaseVolumeProvider = _ => SharedCrankcaseVolumeAt(ratesGlobalAngle);
                var member = new Member(cylinder, size, simulatorPhases[i], intakeGroup, exhaustGroup);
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
            intakeVolumes = new ManifoldVolume[intakeGroups.Count];
            intakeOffsets = new int[intakeGroups.Count];
            for (int g = 0; g < intakeGroups.Count; g++)
            {
                intakeOffsets[g] = size;
                var groupMembers = members.Where(m => m.IntakeGroup == g).ToArray();
                var firstConfig = groupMembers[0].Cylinder.c;
                double runnerArea = groupMembers.Average(m => Area(m.Cylinder.c.IntakeDuct.ReservoirDiameterM));
                var side = intakeGroups[g].Side;
                intakeVolumes[g] = new(new DuctMesh(side.Trunk, gas, firstConfig.Numerics.Scheme, boundedPassiveTag: true, dynamicWall: true), side.VolumeM3,
                    gas, firstConfig.Intake, groupMembers[0].Cylinder.freshMixture, 1,
                    runnerArea, groupMembers.Length, 6.0 * rpm, firstConfig.Numerics.Exterior,
                    mouthBoundary: firstConfig.Numerics.IntakeMouth, entranceAreaRatio: firstConfig.Numerics.IntakeEntranceAreaRatio);
                size += intakeVolumes[g].Dimension;
            }
            exhaustVolumes = new ManifoldVolume[exhaustGroups.Count];
            exhaustOffsets = new int[exhaustGroups.Count];
            for (int g = 0; g < exhaustGroups.Count; g++)
            {
                exhaustOffsets[g] = size;
                var groupMembers = members.Where(m => m.ExhaustGroup == g).ToArray();
                var firstConfig = groupMembers[0].Cylinder.c;
                var e = exhaustGroups[g].Exhaust;
                exhaustVolumes[g] = new(TwoStrokeDuct.ExpansionMesh(firstConfig.Expansion, gas, firstConfig.Numerics.Scheme, dynamicWall: true), e.JunctionVolumeM3,
                    gas, firstConfig.Tail, TwoStrokeDuct.TailMixture(firstConfig), 0,
                    Area(e.Primary.ReservoirDiameterM), groupMembers.Length, 6.0 * rpm, firstConfig.Numerics.Exterior,
                    radiating: firstConfig.Numerics.RadiatingExhaust, radiationFlanged: firstConfig.Numerics.RadiationFlanged, coefficients: e.Radiation,
                    mouthBoundary: firstConfig.Numerics.ExhaustMouth, entranceAreaRatio: firstConfig.Numerics.ExhaustEntranceAreaRatio);
                size += exhaustVolumes[g].Dimension;
            }
            sharedCaseOffset = sharedCrankcase ? size : -1;
            if (sharedCrankcase) size += Width;
            y = new double[size]; candidate = new double[size]; before = new double[size];
            twoCyclesAgo = new double[size]; k1 = new double[size];
            k2 = new double[size]; stage = new double[size];
            first = new TwoStrokeSample[members.Length]; second = new TwoStrokeSample[members.Length];
            foreach (var member in members) member.Cylinder.Initialize(member.State(y), member.Local(0));
            for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].Initialize(Intake(y, g));
            for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].Initialize(Exhaust(y, g));
            if (initialDensityFactor != 1)
            {
                foreach (var member in members)
                    member.Cylinder.ScaleInitialGas(member.State(y), initialDensityFactor);
                for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].ScaleInitialGas(Intake(y, g), initialDensityFactor);
                for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].ScaleInitialGas(Exhaust(y, g), initialDensityFactor);
            }
            if (initialThermalFactor != 1)
                foreach (var member in members)
                    member.Cylinder.ScaleInitialGasTemperature(member.State(y), initialThermalFactor);
            if (sharedCrankcase)
                CopyMemberCaseToShared(members[0].State(y), SharedCase(y));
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
                for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].Validate(Intake(y, g));
                for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].Validate(Exhaust(y, g));
                restartCheckpoint = restart;
            }
            else restartCheckpoint = MakeRestartCheckpoint(cycle);
        }

        /// <summary>Total shared crankcase volume at a global angle (sum of member contributions + declared minimum).</summary>
        private double SharedCrankcaseVolumeAt(double globalAngleDeg)
        {
            double volume = sharedCrankcaseMinimumM3;
            foreach (var member in members)
            {
                var geometry = member.Cylinder.c.Geometry;
                double vc = SliderCrank.At(geometry, member.Local(globalAngleDeg)).VolumeM3;
                volume += geometry.DisplacementM3 + member.Cylinder.clearance - vc;
            }
            return volume;
        }

        private Span<double> Intake(double[] vector, int group) => vector.AsSpan(intakeOffsets[group], intakeVolumes[group].Dimension);
        private Span<double> Exhaust(double[] vector, int group) => vector.AsSpan(exhaustOffsets[group], exhaustVolumes[group].Dimension);
        private Span<double> SharedCase(double[] vector) => vector.AsSpan(sharedCaseOffset, Width);
        private static void CopyMemberCaseToShared(ReadOnlySpan<double> member, Span<double> common)
        {
            member.Slice(TwoStrokeSimulator.Case, N).CopyTo(common);
            common[N] = 0;
            common[N + 1] = member[TwoStrokeSimulator.Uk];
            common[N + 2] = member[TwoStrokeSimulator.CaseTag];
        }

        internal void InitializeFromConventionalExhaust(JointCycle control)
        {
            control.y.AsSpan().CopyTo(y);
            for (int i = 0; i < members.Length; i++)
            {
                members[i].Cylinder.burnFuel = control.members[i].Cylinder.burnFuel;
                members[i].Cylinder.burning = control.members[i].Cylinder.burning;
            }
            exhaustVolumes[0].InitializeRadiationMemory(Exhaust(y, 0));
        }

        internal GeneralizedTwoStrokePoint Run(bool capture, CancellationToken cancellation, IProgress<string>? activity)
            => RunBlock(Math.Max(0, c.Numerics.MaximumCycles - cycle), requiredVerificationCycles, capture, cancellation, activity) ??
                throw NoConvergence();

        private CycleConvergenceException NoConvergence() =>
            new($"2T conjunto a {rpm} RPM: residual {Diagnostic?.Residual:E3}; {Diagnostic?.Dominant}.");

        private GeneralizedTwoStrokePoint? RunBlock(int budget, int verification, bool capture,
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
                    for (int g = 0; g < exhaustVolumes.Length; g++)
                        activity.Report(exhaustVolumes[g].CycleDiagnostic(Exhaust(before, g), Exhaust(y, g)));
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
            for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].StartCycle(Intake(y, g));
            for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].StartCycle(Exhaust(y, g));
            y.CopyTo(before, 0);
            restartCheckpoint = MakeRestartCheckpoint(cycle - 1);
        }

        private MultiTwoStrokeRestartState MakeRestartCheckpoint(int completedCycles) =>
            new(restartFingerprintValue, rpm, memberPhases,
                completedCycles, (long)accepted + rejected, accepted, rejected, CaptureShootingState());

        private void Integrate(bool capture, CancellationToken token)
        {
            double start = 0, nextSample = 0;
            foreach (var (end, ending) in events)
            {
                segmentGlobalStart = start;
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

                    double mechanicalStep = double.PositiveInfinity;
                    foreach (var member in members)
                        if (member.Cylinder.c.Reed.DynamicLeaf is { } leaf)
                            mechanicalStep = Math.Min(mechanicalStep, 6.0 * rpm / (80 * leaf.NaturalFrequencyHz));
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
                                for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].CorrectRadiationEnergy(Exhaust(y, g), Exhaust(candidate, g));
                                {
                                    for (int memberIndex = 0; memberIndex < members.Length; memberIndex++)
                                    {
                                        var member = members[memberIndex];
                                        if (member.Cylinder.c.Reed.DynamicLeaf is not { } energyLeaf) continue;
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
                                for (int g = 0; g < intakeVolumes.Length; g++) intakeVolumes[g].Validate(Intake(candidate, g));
                                for (int g = 0; g < exhaustVolumes.Length; g++) exhaustVolumes[g].Validate(Exhaust(candidate, g));
                                if (sharedCrankcase) ValidateSharedCase(SharedCase(candidate), ratesGlobalAngle);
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
                    segmentGlobalStart = end;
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
            ratesGlobalAngle = segmentGlobalStart + elapsed;
            if (sharedCrankcase) SharedCase(rate).Clear();
            for (int g = 0; g < intakeVolumes.Length; g++)
                limit = Math.Min(limit, angularCfl * intakeVolumes[g].Evaluate(Intake(values, g), Intake(rate, g)));
            for (int g = 0; g < exhaustVolumes.Length; g++)
                limit = Math.Min(limit, angularCfl * exhaustVolumes[g].Evaluate(Exhaust(values, g), Exhaust(rate, g)));
            cellEvaluations += intakeVolumes.Sum(v => v.Cells) + exhaustVolumes.Sum(v => v.Cells);
            for (int i = 0; i < members.Length; i++)
            {
                var m = members[i];
                var ir = m.Boundary(rate, true);
                var er = m.Boundary(rate, false);
                limit = Math.Min(limit, m.Cylinder.Evaluate(m.SegmentStart + elapsed, m.State(values), m.State(rate),
                    out samples[i],
                    m.IntakeGroup >= 0 ? intakeVolumes[m.IntakeGroup].Junction : null,
                    m.ExhaustGroup >= 0 ? exhaustVolumes[m.ExhaustGroup].Junction : null, ir, er,
                    sharedCrankcase ? SharedCase(values) : default,
                    sharedCrankcase ? SharedCase(rate) : default));
                if (m.IntakeGroup >= 0) intakeVolumes[m.IntakeGroup].ExchangeWithRunner(ir, Intake(rate, m.IntakeGroup));
                if (m.ExhaustGroup >= 0) exhaustVolumes[m.ExhaustGroup].ExchangeWithRunner(er, Exhaust(rate, m.ExhaustGroup));
                cellEvaluations += m.Cylinder.inlet.Cells + m.Cylinder.outlet.Cells;
            }
            return limit;
        }

        private void ValidateSharedCase(ReadOnlySpan<double> common, double globalAngleDeg)
        {
            double mass = SpeciesThermodynamics.TotalMass(common[..N]);
            bool invalidSpecies = false;
            for (int i = 0; i < N; i++) invalidSpecies |= !double.IsFinite(common[i]) || common[i] < -1e-13;
            if (!(mass > 0) || invalidSpecies || !double.IsFinite(common[gas.Energy]) || !double.IsFinite(common[gas.Tag]))
                throw new NumericalStateException("Inventario de masa/especies/trazador no físico en el cárter común.");
            _ = SpeciesThermodynamics.Temperature(common[..N], common[gas.Energy], c.Intake.TemperatureK);
            double volume = SharedCrankcaseVolumeAt(globalAngleDeg);
            if (!double.IsFinite(volume) || volume <= 0) throw new ModelDomainException("El volumen del cárter compartido dejó de ser positivo.");
        }

        private void Record(double angle, TwoStrokeSample[] states)
        {
            double torque = 0;
            for (int i = 0; i < members.Length; i++)
            {
                var s = states[i];
                torque += (s.CylinderPressurePa - s.CrankcasePressurePa) *
                    SliderCrank.At(members[i].Cylinder.c.Geometry, s.AngleDeg).VolumeDerivativeM3PerDeg * 180 / Math.PI;
                if (c.Numerics.TraceCalibrationChannels)
                    s = members[i].Cylinder.WithPhysicalTrace(s, members[i].State(y));
                members[i].Trace.Add(s with { AngleDeg = angle });
            }
            var intakePressures = new Dictionary<string, ManifoldPressures>(StringComparer.Ordinal);
            for (int g = 0; g < intakeVolumes.Length; g++)
            {
                var p = intakeVolumes[g].Pressures(Intake(y, g));
                intakePressures[intakeGroupIds[g]] = new(p.JunctionPa, p.TrunkPa);
            }
            var exhaustPressures = new Dictionary<string, ManifoldPressures>(StringComparer.Ordinal);
            for (int g = 0; g < exhaustVolumes.Length; g++)
            {
                var p = exhaustVolumes[g].Pressures(Exhaust(y, g));
                exhaustPressures[exhaustGroupIds[g]] = new(p.JunctionPa, p.TrunkPa);
            }
            var mouth = exhaustVolumes.Select(v => v.RadiationFace).FirstOrDefault(face => face is not null);
            trace.Add(new GeneralizedTwoStrokeSample(angle, torque, intakePressures, exhaustPressures)
            {
                RadiatedAcousticPowerW = exhaustVolumes.Sum(v => v.RadiatedPowerW),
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

            double volume = SliderCrank.At(model.c.Geometry, local).VolumeM3;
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
            for (int g = 0; g < intakeVolumes.Length; g++)
                Worst(intakeVolumes[g].PeriodicError(Intake(before, g), Intake(y, g)), "colector y tronco de admisión");
            for (int g = 0; g < exhaustVolumes.Length; g++)
                Worst(exhaustVolumes[g].PeriodicError(Exhaust(before, g), Exhaust(y, g)), "colector y expansión común");
            if (sharedCrankcase)
                Worst(SharedCasePeriodicError(SharedCase(before), SharedCase(y)), "inventario termodinámico del cárter común");
            if (compareTwo)
            {
                for (int g = 0; g < intakeVolumes.Length; g++)
                    WorstTwo(intakeVolumes[g].PeriodicError(Intake(twoCyclesAgo, g), Intake(y, g)), "colector y tronco de admisión");
                for (int g = 0; g < exhaustVolumes.Length; g++)
                    WorstTwo(exhaustVolumes[g].PeriodicError(Exhaust(twoCyclesAgo, g), Exhaust(y, g)), "colector y expansión común");
                if (sharedCrankcase)
                    WorstTwo(SharedCasePeriodicError(SharedCase(twoCyclesAgo), SharedCase(y)), "inventario termodinámico del cárter común");
            }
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

        private double SharedCasePeriodicError(ReadOnlySpan<double> a, ReadOnlySpan<double> b)
        {
            double referenceMass = Math.Max(1e-7, members.Sum(m => m.Cylinder.c.Geometry.DisplacementM3) *
                c.Intake.PressurePa / (287 * c.Intake.TemperatureK));
            double error = 0;
            for (int i = 0; i < Width; i++)
            {
                double floor = i == gas.Energy ? referenceMass * 1e6 : i == gas.Momentum ? 1 : referenceMass;
                error = Math.Max(error, Math.Abs(b[i] - a[i]) / Math.Max(floor, Math.Max(Math.Abs(a[i]), Math.Abs(b[i]))));
            }
            return error;
        }

        private GeneralizedTwoStrokePoint Finish()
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
            if (sharedCrankcase)
            {
                var a = SharedCase(before);
                var b = SharedCase(y);
                for (int i = 0; i < N; i++) total[i] += b[i] - a[i];
                total[gas.Energy] += b[gas.Energy] - a[gas.Energy];
                total[gas.Tag] += b[gas.Tag] - a[gas.Tag];
            }

            var intakeError = defaultValue();
            var exhaustError = defaultValue();
            for (int g = 0; g < intakeVolumes.Length; g++)
            {
                var error = JunctionResidual(intakeVolumes[g], Intake(before, g), Intake(y, g),
                    members.Where(m => m.IntakeGroup == g), true, total);
                intakeError = (Math.Max(intakeError.Species, error.Species), Math.Max(intakeError.Energy, error.Energy));
            }
            for (int g = 0; g < exhaustVolumes.Length; g++)
            {
                var error = JunctionResidual(exhaustVolumes[g], Exhaust(before, g), Exhaust(y, g),
                    members.Where(m => m.ExhaustGroup == g), false, total);
                exhaustError = (Math.Max(exhaustError.Species, error.Species), Math.Max(exhaustError.Energy, error.Energy));
            }
            static (double Species, double Energy) defaultValue() => default;
            double intakeSupport = 0, exhaustSupport = 0;
            double? intakeMomentumResidual = null, exhaustMomentumResidual = null;
            for (int g = 0; g < intakeVolumes.Length; g++)
            {
                var momentum = intakeVolumes[g].MomentumBalance(Intake(before, g), Intake(y, g),
                    members.Where(m => m.IntakeGroup == g).Sum(member => member.Boundary(y, true)[gas.Momentum]));
                intakeSupport += momentum.SupportImpulse;
                if (intakeVolumes.Length == 1) intakeMomentumResidual = momentum.Residual;
            }
            for (int g = 0; g < exhaustVolumes.Length; g++)
            {
                var momentum = exhaustVolumes[g].MomentumBalance(Exhaust(before, g), Exhaust(y, g),
                    members.Where(m => m.ExhaustGroup == g).Sum(member => member.Boundary(y, false)[gas.Momentum]));
                exhaustSupport += momentum.SupportImpulse;
                if (exhaustVolumes.Length == 1) exhaustMomentumResidual = momentum.Residual;
            }
            var global = MakeBalance(total, chemistry) with
            {
                DuctWallHeatJ = results.Sum(r => r.Point.Balance.DuctWallHeatJ) +
                    intakeVolumes.Select((v, g) => v.WallHeatIntegral(Intake(y, g))).Sum() +
                    exhaustVolumes.Select((v, g) => v.WallHeatIntegral(Exhaust(y, g))).Sum(),
                SupportReactionImpulseNs = results.Sum(r => r.Point.Balance.SupportReactionImpulseNs) +
                    intakeSupport + exhaustSupport,
                SharedIntakeMomentumResidualNs = intakeMomentumResidual,
                SharedExhaustMomentumResidualNs = exhaustMomentumResidual,
                RadiatedAcousticEnergyJ = exhaustVolumes.Length == 0 ? results.Sum(r => r.Point.Balance.RadiatedAcousticEnergyJ) :
                    exhaustVolumes.Select((v, g) => v.RadiatedEnergy(Exhaust(y, g))).Sum(),
                AcousticEnergyQuadratureCorrectionJ = exhaustVolumes.Length == 0 ? results.Sum(r => r.Point.Balance.AcousticEnergyQuadratureCorrectionJ) :
                    exhaustVolumes.Select((v, g) => v.RadiationQuadratureCorrection(Exhaust(y, g))).Sum()
            };
            double totalDisplacement = members.Sum(m => m.Cylinder.c.Geometry.DisplacementM3);
            double wsk = results.Sum(r => r.Point.CylinderWorkJ + r.Point.CrankcaseWorkJ);
            double shaftPower = results.Sum(r => r.Point.ShaftPowerW);
            double shaftWork = shaftPower * 60 / rpm;
            double fuel = results.Sum(r => r.Point.FuelMassKg);
            return new(rpm, wsk * rpm / 60, shaftPower, wsk / (2 * Math.PI), shaftWork / (2 * Math.PI),
                wsk / totalDisplacement, shaftWork / totalDisplacement,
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

        private (double Species, double Energy) JunctionResidual(ManifoldVolume network, Span<double> initialSide,
            Span<double> finalSide, IEnumerable<Member> groupMembers, bool inlet, Span<double> total)
        {
            Span<double> residual = stackalloc double[Width];
            residual.Clear();
            network.AccumulateResidual(initialSide, finalSide, residual);
            foreach (var member in groupMembers)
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
            var memberConfig = m.Cylinder.c;
            double work = s[Wc] + s[Wk], displacement = memberConfig.Geometry.DisplacementM3;
            double shaft = work - memberConfig.FrictionMepPa(m.PeakP, m.Cylinder.meanSpeed, rpm) * displacement;
            double power = shaft * rpm / 60;
            double reference = displacement * memberConfig.Intake.PressurePa /
                (SpeciesThermodynamics.GasConstant(m.Cylinder.freshMixture) * memberConfig.Intake.TemperatureK);
            double supplied = s[Delivered] + s[ExhaustReturn];
            return new(rpm, work * rpm / 60, power, shaft / (2 * Math.PI), work / displacement, shaft / displacement,
                s[Wc], s[Wk], s[Q], s[FuelIn], m.Burned, power > 0 && s[FuelIn] > 0 ? s[FuelIn] * rpm / 60 * 3.6e9 / power : null,
                s[Delivered], s[TransferReturn], m.Trapped, s[Short], s[ExhaustReturn], s[Delivered] / reference,
                supplied > 0 ? m.Trapped / supplied : null, m.Trapped / m.TrappedMass, m.Trapped / reference,
                m.TrappedMass - m.Trapped, m.Composition, m.Residual, m.PeakP, m.PeakT, cycle, steps, accepted, rejected,
                m.Error, balance, Array.AsReadOnly(m.Trace.ToArray()))
            {
                CdExposure = m.Cylinder.BuildCdExposure(s),
                ExhaustBranchMassKg = m.Cylinder.ExhaustBranchMasses(s)
            };
        }
    }
}
