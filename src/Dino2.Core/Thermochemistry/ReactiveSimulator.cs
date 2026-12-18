using Dino2.Core.GasDynamics;
using System.Diagnostics;
using Dino2.Core.FourStroke;
using Dino2.Core.Numerics;
using Dino2.Core.Combustion;

namespace Dino2.Core.Thermochemistry;

public static class EngineSimulation
{
    public static FourStrokeResult Run(FourStrokeConfiguration c, CancellationToken cancellation = default,
        IProgress<string>? progress = null, bool observeDuctPressure = false) =>
        c.Supercharging is not null ? Supercharging.MeanCoupledFourStroke.Run(c, cancellation, progress, observeDuctPressure) :
        c.Thermochemistry is null ? FourStrokeSimulator.Run(c, cancellation, progress) :
            ReactiveSimulator.Run(c, cancellation, progress, observeDuctPressure);
}

public static class ReactiveSimulator
{
    public static FourStrokeResult Run(FourStrokeConfiguration c, CancellationToken cancellation = default,
        IProgress<string>? progress = null, bool observeDuctPressure = false)
    {
        c.Validate(false);
        if (c.Thermochemistry is null) throw new ArgumentException("El modelo reactivo requiere opciones explícitas.");
        return FourStrokeSweep.Execute(c, rpm => Simulate(c, rpm, cancellation, observeDuctPressure), cancellation, progress);
    }
    public static FourStrokePoint Simulate(FourStrokeConfiguration c, int rpm, CancellationToken cancellation = default,
        bool observeDuctPressure = false)
    {
        c.Validate(false);
        if (c.Thermochemistry is null || !c.Speeds.Values().Contains(rpm)) throw new ArgumentException("Configuración/RPM reactiva inválida.");
        if (c.OperatingPointError(rpm) is { } errorMessage) throw new ModelDomainException(errorMessage);
        var clock = Stopwatch.StartNew(); var eq = new ReactiveCylinder(c, rpm);
        OdeFunction derivative = eq.Evaluate;
        int n = eq.Dimension;
        var y = new double[n]; eq.Initialize(y);
        var full = new double[n]; var half = new double[n]; var refined = new double[n]; var workspace = new double[5 * n];
        Span<double> physical = stackalloc double[eq.SpeciesCount];
        Span<double> extents = stackalloc double[2];
        Span<double> ductFlux = stackalloc double[7];
        double[] scales = Enumerable.Range(0, n).Select(i => i is >= 5 and <= 9 ? 10.0 : 1e-7).ToArray();
        int accepted = 0, rejected = 0, consecutive = 0;
        double previousWork = double.NaN, periodic = double.PositiveInfinity;
        double ivo = (c.IntakeValve.OpensDeg + 720) % 720;
        var trace = new List<CycleSample>();
        for (int cycle = 1; cycle <= c.Solver.MaximumCycles; cycle++)
        {
            List<DuctPressureFrame>? pressureFrames = observeDuctPressure && consecutive == 1 && eq.Ducts is not null ? [] : null;
            cancellation.ThrowIfCancellationRequested();
            if (ivo == 0) y[11] = 0;
            var initial = (double[])y.Clone(); double initialTag = y[11];
            Array.Clear(y, 6, 5); Array.Clear(y, 12, 5);
            if (eq.SpeciesCount > 5) Array.Clear(y, 19, 2);
            extents.Clear();
            eq.Ducts?.StartCycle(y);
            trace.Clear(); trace.Add(eq.Sample(0, y, 0));
            if (pressureFrames is not null) pressureFrames.Add(eq.Ducts!.ObservePressure(0, y));
            double angle = 0, step = c.Solver.MaximumStepDeg, consumed = 0, freshAirRetained = 0;
            TwoZoneState? entrainmentState = null;
            TwoZoneReunionDiagnostics? entrainmentReunion = null;
            var entrainmentTrace = new List<EntrainmentTraceSample>();
            double entrainmentConsumed = 0, entrainmentFuelLimit = 0, entrainmentResidual = 0;
            double entrainmentInitialFuel = 0;
            double entrainmentSocT = 0, entrainmentSocP = 0;
            bool entrainmentExtrapolated = false;
            double nextSample = .5;
            double resolvedPeakPressure = 0, resolvedPeakTemperature = 0;
            bool measureEveryStep = c.Ducts?.Scheme == DuctScheme.Muscl;
            double burnEnd = double.PositiveInfinity;
            var events = new SortedSet<double>(new[] { 180.0, 360, 540, 720, ivo, c.IntakeValve.ClosesDeg,
                c.ExhaustValve.OpensDeg, c.ExhaustValve.ClosesDeg % 720, eq.BurnStart }.Where(a => a > 0 && a <= 720));
            while (events.Count > 0)
            {
                double boundary = events.Min; events.Remove(boundary);
                while (angle < boundary - 1e-9)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (accepted + rejected > 2_000_000) throw new ArithmeticException($"{rpm} RPM: exceso de pasos reactivos.");
                    step = Math.Min(step, boundary - angle);
                    eq.PumpingInterval = angle < 180 - 1e-9 || angle >= 540 - 1e-9;
                    double error = double.PositiveInfinity;
                    string? rejectedState = null;
                    ModelDomainException? interfaceDomain = null;
                    ReactiveEntrainmentStep? entrainmentCandidate = null;
                    try
                    {
                        if (entrainmentState is not null)
                        {
                            entrainmentCandidate = ReactiveEntrainmentAdapter.Advance(c, rpm, entrainmentState,
                                angle, step, c.Solver.RelativeTolerance, entrainmentResidual,
                                entrainmentInitialFuel);
                            error = entrainmentCandidate.Error;
                            if (error <= 1)
                            {
                                Array.Copy(y, refined, n);
                                for (int i = 0; i < eq.SpeciesCount; i++)
                                    refined[ReactiveCylinder.MassIndex(i)] = entrainmentCandidate.State.UnburnedSpeciesKg[i] +
                                        entrainmentCandidate.State.BurnedSpeciesKg[i];
                                refined[5] = entrainmentCandidate.State.UnburnedInternalEnergyJ +
                                    entrainmentCandidate.State.BurnedInternalEnergyJ;
                                refined[6] += entrainmentCandidate.PistonWorkJ;
                                refined[8] += entrainmentCandidate.WallHeatJ;
                            }
                        }
                        else if (eq.Ducts is not null)
                        {
                            if (CoupledStep(eq, angle, ref step, y, half, full, refined))
                            {
                                double volume = SliderCrank.At(c.Geometry, angle + step).VolumeM3;
                                double temperature = eq.Resolve(angle + step, volume, refined, physical);
                                eq.Ducts.ValidateState(refined);
                                if (measureEveryStep)
                                {
                                    double pressure = SpeciesThermodynamics.TotalMass(physical) *
                                        SpeciesThermodynamics.GasConstant(physical) * temperature / volume;
                                    resolvedPeakPressure = Math.Max(resolvedPeakPressure, pressure);
                                    resolvedPeakTemperature = Math.Max(resolvedPeakTemperature, temperature);
                                }
                                error = 0;
                            }
                        }
                        else
                        {
                            RungeKutta.Step(derivative, angle, y, step, full, workspace);
                            RungeKutta.Step(derivative, angle, y, step / 2, half, workspace);
                            RungeKutta.Step(derivative, angle + step / 2, half, step / 2, refined, workspace);
                            eq.Resolve(angle + step, SliderCrank.At(c.Geometry, angle + step).VolumeM3, refined, physical);
                            error = 0;
                            for (int i = 0; i < n; i++)
                            {
                                double e = Math.Abs(refined[i] - full[i]) / (15 * c.Solver.RelativeTolerance * (scales[i] + Math.Max(Math.Abs(y[i]), Math.Abs(refined[i]))));
                                error = Math.Max(error, double.IsFinite(e) ? e : double.PositiveInfinity);
                            }
                        }
                    }
                    catch (NumericalStateException exception) { rejectedState = exception.Message; }
                    catch (ArgumentException exception) when (entrainmentState is not null) { rejectedState = exception.Message; }
                    catch (ModelDomainException exception) when (eq.Ducts is not null) { interfaceDomain = exception; }
                    if (error <= 1)
                    {
                        if (entrainmentCandidate is not null)
                        {
                            entrainmentState = entrainmentCandidate.State;
                            entrainmentConsumed = entrainmentState.BurnedMassKg;
                            entrainmentTrace.Add(entrainmentCandidate.Sample);
                            resolvedPeakPressure = Math.Max(resolvedPeakPressure, entrainmentCandidate.Sample.PressurePa);
                            resolvedPeakTemperature = Math.Max(resolvedPeakTemperature,
                                Math.Max(entrainmentCandidate.Sample.UnburnedTemperatureK, entrainmentCandidate.Sample.BurnedTemperatureK));
                        }
                        (y, refined) = (refined, y); angle += step; accepted++;
                        if (eq.Ducts is null || angle >= nextSample - 1e-9 || angle >= boundary - 1e-9)
                        {
                            trace.Add(eq.Sample(angle, y, consumed));
                            if (pressureFrames is not null && (angle - pressureFrames[^1].AngleDeg >= 4 - 1e-9 || angle >= 720 - 1e-9))
                                pressureFrames.Add(eq.Ducts!.ObservePressure(angle, y));
                            if (angle >= nextSample - 1e-9) nextSample += .5;
                        }
                    }
                    else rejected++;
                    step = Math.Min(c.Solver.MaximumStepDeg, step * (error == 0 ? 2 : Math.Clamp(.9 * Math.Pow(1 / error, .2), .2, 2)));
                    if (step < 1e-7 && boundary - angle > 1e-8)
                    {
                        if (interfaceDomain is not null)
                            throw new ModelDomainException($"{rpm} RPM a {angle:F5}°: {interfaceDomain.Message}");
                        throw new ArithmeticException($"{rpm} RPM a {angle:F5}°: estado reactivo irresoluble. {rejectedState}");
                    }
                }
                angle = boundary;
                if (Math.Abs(boundary - c.IntakeValve.ClosesDeg) < 1e-8) freshAirRetained = y[11];
                if (boundary == eq.BurnStart)
                {
                    if (c.Thermochemistry!.UsesEntrainment)
                    {
                        if (eq.Ducts is not null) throw new ModelDomainException("Entrainment 4T no admite conductos durante la fase cerrada.");
                        var charge = new double[eq.SpeciesCount];
                        eq.PhysicalSpecies(boundary, y, charge);
                        double volume = SliderCrank.At(c.Geometry, boundary).VolumeM3;
                        double temperature = SpeciesThermodynamics.Temperature(charge, y[5]);
                        double chamberArea = Math.PI * c.Geometry.BoreM * c.Geometry.BoreM / 4;
                        double height = volume / chamberArea;
                        double kernel = c.Thermochemistry.Entrainment!.KernelRadiusToBore * c.Geometry.BoreM;
                        entrainmentState = TwoZoneState.InitializeWithKernel(charge, temperature, volume,
                            new(c.Geometry.BoreM, height), Math.Max(0, height - Math.Min(kernel, .001)), c.Thermochemistry.Entrainment);
                        entrainmentFuelLimit = Math.Min(charge[0], charge[1] / -SpeciesThermodynamics.ReactionMassRatio(1));
                        entrainmentInitialFuel = charge[0];
                        double mass = SpeciesThermodynamics.TotalMass(charge);
                        entrainmentResidual = Math.Clamp((charge[3] + charge[4]) / Math.Max(mass, 1e-30), 0, .2);
                        entrainmentSocT = temperature;
                        entrainmentSocP = mass * SpeciesThermodynamics.GasConstant(charge) * temperature / volume;
                        entrainmentExtrapolated = !ConditionedBurn.IsWithinPracticalRange(temperature,
                            entrainmentSocP, SpeciesThermodynamics.StoichiometricAfr / c.Combustion.AirFuelRatio,
                            entrainmentResidual);
                        if (entrainmentFuelLimit <= 0) throw new ModelDomainException("No existe inventario reactivo al encendido.");
                    }
                    else
                    {
                        eq.BeginReaction(y);
                        burnEnd = eq.BurnStart + eq.BurnDuration;
                        events.Add(burnEnd);
                        if (eq.Ducts is not null && eq.TargetFuel > 0) y[11] = 0;
                    }
                }
                if (boundary == burnEnd) consumed += eq.CommitReaction(y);
                if (Math.Abs(boundary - c.ExhaustValve.OpensDeg) < 1e-8 && entrainmentState is not null)
                {
                    // Conservative reunion: global masses and energy already equal the sums of both zones.
                    entrainmentState.Validate();
                    entrainmentReunion = TwoZoneThermodynamics.MeasureConservativeReunion(entrainmentState,
                        SliderCrank.At(c.Geometry, boundary).VolumeM3);
                    entrainmentState = null;
                }
                if (boundary == c.ExhaustValve.OpensDeg) eq.FreezeProducts(boundary, y, extents);
                if (boundary == ivo || (boundary == 720 && ivo == 0)) y[11] = 0;
            }
            if (c.Thermochemistry!.UsesEntrainment)
                consumed = Math.Max(0, initial[0] + y[ReactiveCylinder.FlowIndex(0)] - y[0]);
            periodic = Math.Abs(y[11] - initialTag) / (1e-7 + Math.Abs(y[11]));
            for (int i = 0; i < 6; i++) periodic = Math.Max(periodic, Math.Abs(y[i] - initial[i]) / (scales[i] + Math.Abs(y[i])));
            for (int i = 5; i < eq.SpeciesCount; i++)
            {
                int index = ReactiveCylinder.MassIndex(i);
                periodic = Math.Max(periodic, Math.Abs(y[index] - initial[index]) / (scales[index] + Math.Abs(y[index])));
            }
            periodic = Math.Max(periodic, double.IsNaN(previousWork) ? 1 : Math.Abs(y[6] - previousWork) / (10 + Math.Abs(y[6])));
            double ductPeriodicity = eq.Ducts?.PeriodicError(initial, y) ?? 0;
            periodic = Math.Max(periodic, ductPeriodicity);
            consecutive = cycle >= 3 && periodic < c.Solver.PeriodicTolerance ? consecutive + 1 : 0;
            previousWork = y[6]; if (consecutive < 2) continue;
            double[] speciesResiduals = new double[eq.SpeciesCount];
            for (int i = 0; i < eq.SpeciesCount; i++)
            {
                int index = ReactiveCylinder.MassIndex(i);
                double changeMoles = i switch
                {
                    1 => .5 * (extents[0] + extents[1]),
                    3 => -extents[0], 4 => -extents[1], 5 => extents[0], 6 => extents[1], _ => 0
                };
                speciesResiduals[i] = y[index] - initial[index] - y[ReactiveCylinder.FlowIndex(i)] -
                    consumed * eq.ReactionRatio(i) - changeMoles * SpeciesThermodynamics.MolecularWeight(i);
            }
            double maxElement = 0;
            for (int element = 0; element < 4; element++)
            {
                double residual = 0;
                for (int i = 0; i < eq.SpeciesCount; i++) residual += speciesResiduals[i] * SpeciesThermodynamics.ElementMassFraction(i, element);
                maxElement = Math.Max(maxElement, Math.Abs(residual));
            }
            DuctDiagnostics? ductDiagnostics = null;
            if (eq.Ducts is not null)
            {
                for (int i = 0; i < eq.SpeciesCount; i++) ductFlux[i] = y[ReactiveCylinder.FlowIndex(i)];
                var balance = eq.Ducts.Balance(initial, y, ductFlux, y[9]);
                ductDiagnostics = new(balance.Mass, balance.Species, balance.Energy, ductPeriodicity, eq.Ducts.CellEvaluations, balance.Momentum);
            }
            double peakP = Math.Max(resolvedPeakPressure, trace.Max(s => s.PressurePa));
            double peakT = Math.Max(resolvedPeakTemperature, trace.Max(s => s.TemperatureK));
            double friction = LossModels.FrictionMep(c.Friction, peakP, 2 * c.Geometry.StrokeM * rpm / 60) * c.Geometry.DisplacementM3;
            double brake = y[6] - friction, fuelEnergy = y[10] * SpeciesThermodynamics.LowerHeatingValue;
            double[] air = [0, 21 * SpeciesThermodynamics.MolecularWeight(1), 79 * SpeciesThermodynamics.MolecularWeight(2), 0, 0];
            double rhoAir = c.Intake.PressurePa / (SpeciesThermodynamics.GasConstant(air) * c.Intake.TemperatureK);
            double Phase(double fraction) => c.Thermochemistry!.UsesEntrainment
                ? EntrainmentPhase(entrainmentTrace, fraction * entrainmentFuelLimit)
                : eq.BurnStart + eq.BurnDuration * ConditionedBurn.PhaseAtFraction(fraction, c.Combustion.WiebeExponent);
            return new(rpm, y[6] * rpm / 120, brake * rpm / 120, y[6] / (4 * Math.PI), brake / (4 * Math.PI), y[6] - y[7], y[7], y[6], friction,
                brake / c.Geometry.DisplacementM3, freshAirRetained / (rhoAir * c.Geometry.DisplacementM3),
                fuelEnergy > 0 ? y[6] / fuelEnergy : double.NaN, fuelEnergy > 0 ? brake / fuelEnergy : double.NaN,
                y[10], peakP, peakT, consumed * eq.SeedHeatPerKg, y[8], y[9], speciesResiduals.Sum(),
                y[5] - initial[5] + y[8] - y[9] + y[6], periodic, cycle, accepted, rejected, eq.Evaluations,
                clock.Elapsed.TotalMilliseconds, Array.AsReadOnly(trace.ToArray()))
            {
                GasDynamics = ductDiagnostics,
                DuctPressure = pressureFrames?.AsReadOnly(),
                Chemistry = new(speciesResiduals.Max(Math.Abs), maxElement, consumed,
                    c.Thermochemistry.UsesEntrainment && entrainmentTrace.Count > 1
                        ? entrainmentTrace[^1].AngleDeg - entrainmentTrace[0].AngleDeg : eq.BurnDuration,
                    c.Thermochemistry.UsesEntrainment ? entrainmentSocT : eq.SocT,
                    c.Thermochemistry.UsesEntrainment ? entrainmentSocP : eq.SocP,
                    c.Thermochemistry.UsesEntrainment ? entrainmentResidual : eq.SocResidual,
                    Phase(.1), Phase(.5), Phase(.9), c.Thermochemistry.UsesEntrainment ? entrainmentExtrapolated : eq.ExtrapolatedCorrelation,
                    c.Thermochemistry.UsesEntrainment
                    ? "Dos zonas acopladas entre SOC y EVO; calor de pared Hohenberg repartido por fracción de volumen. Mezcla instantánea conservativa en EVO; correlación y geometría declaradas en evidencia."
                    : c.Thermochemistry.PartialOxidation is not null
                    ? "Oxidación parcial UV con fracción reaccionada Wiebe prescrita; energía de formación conservada. Fase y consumo requieren datos independientes."
                    : c.Thermochemistry.UsesEquilibrium
                    ? "Equilibrio UV reducido CO/H2 de inicio de combustión a apertura de escape; composición transportada fuera de ese intervalo. Sin radicales, NO ni cinética. Pérdidas requieren evidencia propia."
                    : "Productos congelados, sin disociación; iso-octano vaporizado; Wiebe prescrita o escalada, sin propagación de llama. Parámetros de pérdidas requieren evidencia propia."),
                EntrainmentTrace = c.Thermochemistry.UsesEntrainment ? entrainmentTrace.AsReadOnly() : null,
                EntrainmentReunion = entrainmentReunion
            };
        }
        throw new CycleConvergenceException($"{rpm} RPM: no convergió la composición y energía en {c.Solver.MaximumCycles} ciclos (residual {periodic:E3}).");
    }
    private static double EntrainmentPhase(IReadOnlyList<EntrainmentTraceSample> trace, double target)
    {
        if (target <= 0 || trace.Count == 0 || trace[^1].FuelConsumedKg < target) return double.NaN;
        for (int i = 1; i < trace.Count; i++)
            if (trace[i].FuelConsumedKg >= target)
            {
                double f = (target - trace[i - 1].FuelConsumedKg) /
                    Math.Max(1e-30, trace[i].FuelConsumedKg - trace[i - 1].FuelConsumedKg);
                return trace[i - 1].AngleDeg + f * (trace[i].AngleDeg - trace[i - 1].AngleDeg);
            }
        return double.NaN;
    }
    // Two FV stages use exactly the same valve flux for both subsystems.
    private static bool CoupledStep(ReactiveCylinder cylinder, double angle, ref double step,
        double[] state, double[] stage, double[] rate, double[] destination)
    {
        cylinder.Evaluate(angle, state, rate);
        step = Math.Min(step, .97 * cylinder.CflDegrees);
        for (int i = 0; i < state.Length; i++) stage[i] = state[i] + step * rate[i];
        cylinder.Evaluate(angle + step, stage, rate);
        if (step > cylinder.CflDegrees) return false;
        for (int i = 0; i < state.Length; i++)
            destination[i] = .5 * (state[i] + stage[i] + step * rate[i]);
        return true;
    }
}
