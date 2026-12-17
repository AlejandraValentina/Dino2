using Dino2.Core.FourStroke;
using Dino2.Core.Supercharging;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.TwoStroke;

public sealed record TwoStrokeTurbocharging(TurboShaftConfiguration Shaft, GasLinkComponent Compressor,
    GasLinkComponent Turbine, GasLinkComponent? Wastegate = null, GasLinkComponent? Intercooler = null,
    double InitialIntakePressureRatio = 1.2, double InitialExhaustPressureRatio = 1.2,
    double InitialCollectorTemperatureK = 700)
{
    internal void Validate(TwoStrokeConfiguration engine)
    {
        Shaft.Validate();
        new EngineSupercharging(Compressor, Intercooler).Validate();
        Turbine.Validate();
        Wastegate?.Validate();
        if (Compressor.DriveSource != CompressorDriveSource.TurboShaft || Compressor.TurboShaftId != Shaft.Id ||
            Turbine.Kind != GasLinkComponentKind.Turbine || Turbine.TurboShaftId != Shaft.Id ||
            Wastegate is { Kind: not GasLinkComponentKind.Wastegate })
            throw new ArgumentException("El turbo 2T requiere un compresor y una turbina en el mismo eje y una wastegate opcional.");
        if (engine.Numerics.RadiatingExhaust || engine.Supercharging is { Compressor.DriveSource: not CompressorDriveSource.Crankshaft })
            throw new ArgumentException("El turbo 2T requiere una boca de escape sin radiación acústica y accionamiento por cigüeñal para el compresor de barrido opcional.");
        if (!(InitialIntakePressureRatio > 1 && InitialIntakePressureRatio * engine.Intake.PressurePa < 290000 &&
            InitialExhaustPressureRatio > 1 && InitialExhaustPressureRatio * engine.Tail.PressurePa < 290000 &&
            InitialCollectorTemperatureK is > 250 and < 1800 && Shaft.InitialSpeedRpm > 0 && Shaft.InitialSpeedRpm < Shaft.MaximumSpeedRpm))
            throw new ArgumentException("La semilla del turbo 2T debe quedar dentro del dominio de búsqueda declarado.");
    }
}

/// <summary>Equilibrium of the cycle-mean intake, exhaust collector and common shaft.</summary>
public sealed record TwoStrokeTurboSummary(double ShaftSpeedRpm, double IntakePressurePa, double IntakeTemperatureK,
    double CollectorPressurePa, double CollectorTemperatureK, double IntakeMassFlowKgPerS,
    double ExhaustMassFlowKgPerS, double ExhaustSensiblePowerW, double TurbineMassFlowKgPerS,
    double WastegateMassFlowKgPerS, double WastegateOpening, double TurbinePowerW, double CompressorPowerW,
    double BearingLossW, double MechanicalLossW, double IntercoolerHeatW, double ShaftResidualW,
    double IntakeMassResidualKgPerS, double ExhaustMassResidualKgPerS, double CollectorTemperatureResidualK,
    double EnergyResidualW, int Evaluations, int Cycles, long AcceptedSteps, long RejectedSteps,
    CompressorDomainStatus CompressorDomain, CompressorDomainStatus TurbineDomain)
{
    public double? IntermediatePressurePa { get; init; }
    public double MechanicalCompressorPowerW { get; init; }
    public double? IntermediateMassResidualKgPerS { get; init; }
    public CompressorDomainStatus? MechanicalCompressorDomain { get; init; }
}

public sealed partial class TwoStrokeSimulator
{
    private sealed record MeanTurboTrial(TwoStrokeRun Run, double[]? State, TwoStrokeTurboSummary? Summary,
        double[]? Residual, MeanCoupledPoint? Mechanical = null);

    private static TwoStrokeRun SolveMeanTurbo(TwoStrokeConfiguration configuration, int rpm, bool trace,
        CancellationToken cancellation, bool observeDuctPressure = false, bool observeNumericalAudit = false)
    {
        const double maximumPressurePa = 290000;
        const double tolerance = .001;
        const int maximumEvaluations = 65;
        var turbo = configuration.Turbocharging!;
        if (turbo.Turbine.TurbineMap is { } map && map.MinimumCorrectedSpeedRpm >=
            turbo.Shaft.MaximumSpeedRpm * Math.Sqrt(map.Metadata.ReferenceTemperatureK / 250))
            return new(rpm, null, $"Mapa de turbina fuera de cobertura: su primera línea ({map.MinimumCorrectedSpeedRpm:G6} RPM corregidas) supera la cobertura alcanzable con Tesc ≥ 250 K y eje ≤ {turbo.Shaft.MaximumSpeedRpm:G6} RPM.",
                TwoStrokeRunStatus.OutsideDomain);
        var baseEngine = configuration with { Turbocharging = null, Supercharging = null };
        var mechanical = configuration.Supercharging;
        var baseline = Solve(baseEngine, rpm, false, cancellation, null, out var initial);
        if (baseline.Point is not { } atmospheric) return baseline with { RestartState = null };
        var ambient = configuration.Intake;
        var discharge = configuration.Tail;
        var fresh = SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
        double freshR = SpeciesThermodynamics.GasConstant(fresh);
        var inlet = new CompressorInlet(ambient.PressurePa, ambient.TemperatureK,
            ambient.PressurePa / (freshR * ambient.TemperatureK), SpeciesThermodynamics.Gamma(fresh, ambient.TemperatureK), freshR);
        var chain = new EngineSupercharging(turbo.Compressor, turbo.Intercooler);
        var shaft = new TurboShaftModel(new(turbo.Shaft.PolarInertiaKgM2, turbo.Shaft.BearingLossTorqueNm,
            0, turbo.Shaft.MaximumSpeedRpm));
        double frequency = rpm / 60.0;
        double massScale = Math.Max(1e-6, atmospheric.ChargeIndicators!.FreshMeteredNetKg * frequency);
        double powerScale = massScale * 100000;
        int evaluations = 1, cycles = atmospheric.Cycles;
        long steps = atmospheric.TotalAcceptedSteps, rejected = atmospheric.TotalRejectedSteps;
        double[] lower = [1, 1, 0, .25];
        double[] upper = [maximumPressurePa / ambient.PressurePa, maximumPressurePa / discharge.PressurePa, 1, 1.8];
        double[] x = [turbo.InitialIntakePressureRatio, turbo.InitialExhaustPressureRatio,
            turbo.Shaft.InitialSpeedRpm / turbo.Shaft.MaximumSpeedRpm, turbo.InitialCollectorTemperatureK / 1000];
        if (mechanical is not null)
        {
            lower = [.. lower, 0];
            upper = [.. upper, 1];
            x = [.. x, .65];
        }
        MeanTurboTrial Evaluate(double[] coordinates, double[]? seed, bool capture = false)
        {
            cancellation.ThrowIfCancellationRequested();
            evaluations++;
            double intakePa = coordinates[0] * ambient.PressurePa, exhaustPa = coordinates[1] * discharge.PressurePa;
            double shaftRpm = coordinates[2] * turbo.Shaft.MaximumSpeedRpm, exhaustBoundaryK = coordinates[3] * 1000;
            double intermediatePa = mechanical is null ? intakePa : ambient.PressurePa + coordinates[4] * (intakePa - ambient.PressurePa);
            var compression = MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, intermediatePa, massScale, shaftRpm);
            double hotK = compression.OutletTemperatureK;
            var mechanicalPoint = mechanical is null ? null : MeanCoupledCompressor.EvaluateAtPressure(mechanical,
                new(intermediatePa, hotK, intermediatePa / (freshR * hotK), SpeciesThermodynamics.Gamma(fresh, hotK), freshR),
                rpm, intakePa, massScale);
            double intakeK = mechanicalPoint?.OutletTemperatureK ?? hotK;
            var engine = baseEngine with { Intake = new(intakePa, intakeK), Tail = new(exhaustPa, exhaustBoundaryK) };
            var run = Solve(engine, rpm, capture && trace, cancellation, seed, out var state,
                observeDuctPressure: capture && observeDuctPressure, observeNumericalAudit: capture && observeNumericalAudit);
            cycles += run.Convergence?.Cycles ?? 0;
            steps += run.Convergence?.AcceptedSteps ?? 0;
            rejected += run.Convergence?.RejectedSteps ?? 0;
            if (run.Point is not { CycleEnergy: { } energy, ChargeIndicators: { } charge } point)
                return new(run, state, null, null);
            double intakeMass = charge.FreshMeteredNetKg * frequency;
            var exhaustSpecies = point.TailSpecies.ToArray();
            double exhaustMassPerCycle = SpeciesThermodynamics.TotalMass(exhaustSpecies);
            if (!(intakeMass > 0 && exhaustMassPerCycle > 0) || exhaustSpecies.Any(m => m < -1e-13))
                return new(run with { Failure = "El ciclo no entrega un caudal neto positivo de admisión y escape." }, state, null, null);
            double exhaustMass = exhaustMassPerCycle * frequency;
            double h = energy.TailSensibleNetJ / exhaustMassPerCycle + SpeciesThermodynamics.Enthalpy(exhaustSpecies, 298.15);
            double lo = lower[3] * 1000, hi = upper[3] * 1000;
            if (!(h >= SpeciesThermodynamics.Enthalpy(exhaustSpecies, lo) && h <= SpeciesThermodynamics.Enthalpy(exhaustSpecies, hi)))
                return new(run with { Failure = "La entalpía neta de escape queda fuera de 250–1800 K." }, state, null, null);
            for (int i = 0; i < 42; i++)
            {
                double mid = (hi + lo) * .5;
                if (SpeciesThermodynamics.Enthalpy(exhaustSpecies, mid) < h) lo = mid; else hi = mid;
            }
            double exhaustK = (lo + hi) * .5;
            double gasR = SpeciesThermodynamics.GasConstant(exhaustSpecies);
            double gamma = SpeciesThermodynamics.Gamma(exhaustSpecies, exhaustK);
            var hot = new CompressorInlet(exhaustPa, exhaustK, exhaustPa / (gasR * exhaustK), gamma, gasR);
            var cold = new CompressorInlet(discharge.PressurePa, discharge.TemperatureK,
                discharge.PressurePa / (gasR * discharge.TemperatureK), gamma, gasR);
            var expansion = GasLinkComponentEvaluator.Evaluate(turbo.Turbine, hot, cold, rpm, shaftRpm);
            var gate = turbo.Wastegate is { } wastegate
                ? BypassValveModel.Evaluate(wastegate.BypassParameters, hot, cold, rpm) : null;
            var balance = shaft.Balance(shaftRpm, expansion.TurbineShaftPowerW, compression.Compressor.ShaftPowerW);
            double gateMass = gate?.MassFlowKgPerS ?? 0;
            double engineSupply = mechanicalPoint?.Compressor.MassFlowKgPerS ?? compression.Compressor.MassFlowKgPerS;
            double intakeResidual = engineSupply - intakeMass;
            double intermediateResidual = compression.Compressor.MassFlowKgPerS - engineSupply;
            double exhaustResidual = expansion.MassFlowKgPerS + gateMass - exhaustMass;
            double temperatureResidual = exhaustK - exhaustBoundaryK;
            double energyResidual = energy.TailSensibleNetJ * frequency -
                (expansion.MassFlowKgPerS + gateMass) * (h - SpeciesThermodynamics.Enthalpy(exhaustSpecies, 298.15)) +
                point.Balance.EnergyJ * frequency;
            var summary = new TwoStrokeTurboSummary(shaftRpm, intakePa, intakeK, exhaustPa, exhaustK,
                intakeMass, exhaustMass, energy.TailSensibleNetJ * frequency, expansion.MassFlowKgPerS, gateMass,
                gate?.OpeningFraction ?? 0, expansion.TurbineShaftPowerW, compression.Compressor.ShaftPowerW,
                balance.BearingLossPowerW, expansion.MechanicalLossPowerW + compression.Compressor.MechanicalLossW,
                compression.Intercooler?.HeatExtractedW ?? 0, balance.NetPowerW, intakeResidual, exhaustResidual,
                temperatureResidual, energyResidual, evaluations, cycles, steps, rejected, compression.DomainStatus, expansion.DomainStatus)
            {
                IntermediatePressurePa = mechanicalPoint is null ? null : intermediatePa,
                MechanicalCompressorPowerW = mechanicalPoint?.Compressor.ShaftPowerW ?? 0,
                IntermediateMassResidualKgPerS = mechanicalPoint is null ? null : intermediateResidual,
                MechanicalCompressorDomain = mechanicalPoint?.DomainStatus
            };
            double[] residuals = [intakeResidual / massScale, exhaustResidual / massScale,
                balance.NetPowerW / powerScale, temperatureResidual / 1000];
            if (mechanicalPoint is not null) residuals = [.. residuals, intermediateResidual / massScale];
            return new(run, state, summary, residuals, mechanicalPoint);
        }

        static double Norm(double[]? residual) => residual is null ? double.PositiveInfinity : residual.Max(Math.Abs);
        var current = Evaluate(x, initial);
        while (current.Residual is { } residual && Norm(residual) > tolerance && evaluations <= maximumEvaluations - x.Length - 6)
        {
            var jacobian = new double[x.Length, x.Length];
            bool differentiable = true;
            for (int column = 0; column < x.Length; column++)
            {
                double[] adjacent = (double[])x.Clone();
                double step = x[column] + .003 < upper[column] ? .003 : -.003;
                adjacent[column] += step;
                if (Evaluate(adjacent, current.State).Residual is not { } neighbor)
                {
                    differentiable = false;
                    break;
                }
                for (int row = 0; row < x.Length; row++) jacobian[row, column] = (neighbor[row] - residual[row]) / step;
            }
            if (!differentiable || NewtonDirection(jacobian, residual) is not { } direction) break;
            bool improved = false;
            for (double damping = 1; damping >= .0625; damping *= .5)
            {
                double[] candidate = x.Select((value, i) => Math.Clamp(value + damping * direction[i], lower[i] + 1e-6, upper[i] - 1e-6)).ToArray();
                var trial = Evaluate(candidate, current.State);
                if (Norm(trial.Residual) >= Norm(residual)) continue;
                x = candidate;
                current = trial;
                improved = true;
                break;
            }
            if (!improved) break;
        }

        static bool InDomain(MeanTurboTrial trial) => trial.Summary is
            { CompressorDomain: CompressorDomainStatus.Inside, TurbineDomain: CompressorDomainStatus.Inside,
              MechanicalCompressorDomain: null or CompressorDomainStatus.Inside, TurbinePowerW: > 0, CompressorPowerW: > 0 };
        static bool ClosesEnergy(MeanTurboTrial trial) => trial.Summary is { } result &&
            Math.Abs(result.EnergyResidualW) <= tolerance * Math.Max(1, Math.Abs(result.ExhaustSensiblePowerW));
        if (InDomain(current) && Norm(current.Residual) <= tolerance)
        {
            var final = Evaluate(x, current.State, capture: true);
            if (InDomain(final) && Norm(final.Residual) <= tolerance && ClosesEnergy(final) && final.Summary is { } result)
            {
                var point = final.Run.Point! with { Turbocharging = result };
                if (final.Mechanical is { } blower)
                {
                    double power = blower.Compressor.ShaftPowerW;
                    double work = power / frequency;
                    double brakePower = point.ShaftPowerW - power;
                    point = point with
                    {
                        ShaftPowerW = brakePower, ShaftTorqueNm = point.ShaftTorqueNm - work / (2 * Math.PI),
                        BmepPa = point.BmepPa - work / configuration.Geometry.DisplacementM3,
                        BsfcGPerKwh = brakePower > 0 && point.FuelMassKg > 0 ? point.FuelMassKg * frequency * 3.6e9 / brakePower : null,
                        Supercharging = new(mechanical!.Compressor.Kind, result.IntakePressurePa, result.IntakeTemperatureK,
                            result.IntakeMassFlowKgPerS, power, blower.Compressor.GasPowerW, blower.Intercooler?.HeatExtractedW ?? 0,
                            blower.DomainStatus, evaluations, true)
                    };
                }
                return final.Run with { Point = point };
            }
            current = final;
        }
        var status = current.Summary is not null && !InDomain(current) ? TwoStrokeRunStatus.OutsideDomain :
            current.Run.Status == TwoStrokeRunStatus.Periodic ? TwoStrokeRunStatus.NonConverged : current.Run.Status;
        string detail = FormattableString.Invariant($"Turbo 2T medio: {evaluations} evaluaciones, dominio pAdm={ambient.PressurePa:G6}–290000 Pa, pEsc={discharge.PressurePa:G6}–290000 Pa, eje=0–{turbo.Shaft.MaximumSpeedRpm:G6} RPM, Tesc=250–1800 K.");
        var summary = current.Summary;
        detail += summary is null ? $" {current.Run.Failure}" : FormattableString.Invariant(
            $" Último intento {summary.IntakePressurePa:G6}/{summary.CollectorPressurePa:G6} Pa, {summary.ShaftSpeedRpm:G6} RPM. Compresor {summary.CompressorDomain}, turbina {summary.TurbineDomain}; residuo de caudal admisión {summary.IntakeMassResidualKgPerS:G6} kg/s, escape {summary.ExhaustMassResidualKgPerS:G6} kg/s, eje {summary.ShaftResidualW:G6} W, temperatura {summary.CollectorTemperatureResidualK:G6} K.");
        return new(rpm, null, detail, status, current.Run.Convergence);
    }

    private static double[]? NewtonDirection(double[,] matrix, double[] residual)
    {
        double[] result = residual.Select(value => -value).ToArray();
        for (int column = 0; column < result.Length; column++)
        {
            int pivot = column;
            for (int row = column + 1; row < result.Length; row++)
                if (Math.Abs(matrix[row, column]) > Math.Abs(matrix[pivot, column])) pivot = row;
            if (Math.Abs(matrix[pivot, column]) < 1e-10) return null;
            (result[column], result[pivot]) = (result[pivot], result[column]);
            for (int j = column; j < result.Length; j++)
                (matrix[column, j], matrix[pivot, j]) = (matrix[pivot, j], matrix[column, j]);
            for (int row = column + 1; row < result.Length; row++)
            {
                double factor = matrix[row, column] / matrix[column, column];
                for (int j = column + 1; j < result.Length; j++) matrix[row, j] -= factor * matrix[column, j];
                result[row] -= factor * result[column];
            }
        }
        for (int row = result.Length - 1; row >= 0; row--)
        {
            for (int j = row + 1; j < result.Length; j++) result[row] -= matrix[row, j] * result[j];
            result[row] /= matrix[row, row];
        }
        return result.All(double.IsFinite) ? result : null;
    }
}
