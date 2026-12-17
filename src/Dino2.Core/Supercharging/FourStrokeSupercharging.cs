using Dino2.Core.FourStroke;
using Dino2.Core.Thermochemistry;

namespace Dino2.Core.Supercharging;

/// <summary>
/// Cycle-mean coupled supercharging for the single-cylinder 4T solvers (0D reference and
/// reactive/duct paths). The internal periodic solve is unchanged (its balances close
/// exactly); the compressor/engine intersection is iterated at mean level:
///   boosted intake (p3,t3) → periodic solve → mean mixture flow → compressor at p3
///   → proportional pressure update, until |ṁcomp − ṁeng| ≤ 2 % of ṁeng.
/// Shaft power is subtracted once from brake power/torque/BMEP/efficiency.
/// `Intake` in the configuration is the ambient (compressor inlet) in this mode.
/// Intra-cycle compressor pulsations are not resolved (documented limitation);
/// the generalized multicylinder path resolves them inside the gas network.
/// </summary>
public static class MeanCoupledFourStroke
{
    public static FourStrokeResult Run(FourStrokeConfiguration configuration, CancellationToken cancellation = default,
        IProgress<string>? progress = null, bool observeDuctPressure = false)
    {
        configuration.Validate(false);
        if (configuration.Supercharging is null)
            throw new ArgumentException("El acoplamiento medio requiere una cadena de sobrealimentación declarada.");
        return FourStrokeSweep.Execute(configuration,
            rpm => SolvePoint(configuration, rpm, cancellation, observeDuctPressure), cancellation, progress);
    }

    private static CompressorInlet InletOf(FourStrokeConfiguration configuration)
    {
        var ambient = configuration.Intake;
        if (configuration.Thermochemistry is null)
            return new(ambient.PressurePa, ambient.TemperatureK,
                ambient.PressurePa / (AirProperties.R * ambient.TemperatureK), 1.4, AirProperties.R);
        double[] fresh = SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
        double gamma = SpeciesThermodynamics.Gamma(fresh, ambient.TemperatureK);
        double r = SpeciesThermodynamics.GasConstant(fresh);
        return new(ambient.PressurePa, ambient.TemperatureK, ambient.PressurePa / (r * ambient.TemperatureK), gamma, r);
    }

    private static FourStrokePoint SolvePlain(FourStrokeConfiguration configuration, int rpm,
        CancellationToken cancellation, bool observeDuctPressure)
    {
        var boosted = configuration with { Supercharging = null };
        return boosted.Thermochemistry is null
            ? FourStrokeSimulator.Simulate(boosted, rpm, cancellation)
            : ReactiveSimulator.Simulate(boosted, rpm, cancellation, observeDuctPressure);
    }

    private static FourStrokePoint SolvePoint(FourStrokeConfiguration configuration, int rpm,
        CancellationToken cancellation, bool observeDuctPressure)
    {
        var chain = configuration.Supercharging!;
        var inlet = InletOf(configuration);
        double MixtureFlow(FourStrokePoint point) =>
            point.FuelMassKg * (configuration.Combustion.AirFuelRatio + 1) * rpm / 120;
        var atmospheric = SolvePlain(configuration, rpm, cancellation, observeDuctPressure);
        double mdot = MixtureFlow(atmospheric);
        double p3 = Math.Min(MeanCoupledCompressor.EstimateOutlet(chain, inlet, rpm, mdot).OutletPressurePa, 290000);
        FourStrokePoint? point = atmospheric;
        MeanCoupledPoint? coupled = null;
        bool converged = false;
        int iterations = 0;
        for (iterations = 1; iterations <= 12; iterations++)
        {
            var atPressure = MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            var boostedConfig = configuration with
            {
                Intake = new Reservoir(p3, atPressure.OutletTemperatureK), Supercharging = null
            };
            point = boostedConfig.Thermochemistry is null
                ? FourStrokeSimulator.Simulate(boostedConfig, rpm, cancellation)
                : ReactiveSimulator.Simulate(boostedConfig, rpm, cancellation, observeDuctPressure);
            mdot = MixtureFlow(point);
            coupled = MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
            double error = coupled.Compressor.MassFlowKgPerS - mdot;
            if (Math.Abs(error) <= .02 * Math.Max(mdot, 1e-12) && iterations > 1) { converged = true; break; }
            double step = Math.Clamp(p3 * .35 * error / Math.Max(mdot, 1e-12), -.15 * p3, .15 * p3);
            p3 = Math.Clamp(p3 + step, inlet.PressurePa * .95, 290000);
        }
        var finalEval = coupled ?? MeanCoupledCompressor.EvaluateAtPressure(chain, inlet, rpm, p3, mdot);
        if (finalEval.DomainStatus != CompressorDomainStatus.Inside)
            throw new ModelDomainException($"{rpm} RPM: compresor fuera de dominio ({finalEval.DomainStatus}); el punto no se acepta como resultado físico. {finalEval.Compressor.Detail}");
        if (!converged)
            throw new CycleConvergenceException($"{rpm} RPM: el acoplamiento medio compresor↔motor no cerró en 12 iteraciones; el punto no se acepta como resultado físico.");
        double shaftPower = finalEval.Compressor.ShaftPowerW;
        double compWork = shaftPower * 120 / rpm;
        double displacement = configuration.Geometry.DisplacementM3;
        double brakeWorkOld = point!.BrakePowerW * 120 / rpm;
        double newBrakeWork = brakeWorkOld - compWork;
        return point with
        {
            BrakePowerW = point.BrakePowerW - shaftPower,
            BrakeTorqueNm = newBrakeWork / (4 * Math.PI),
            BmepPa = newBrakeWork / displacement,
            BrakeEfficiency = brakeWorkOld != 0 && double.IsFinite(point.BrakeEfficiency)
                ? point.BrakeEfficiency * newBrakeWork / brakeWorkOld : point.BrakeEfficiency,
            Supercharging = new EngineSuperchargingSummary(chain.Compressor.Kind,
                finalEval.OutletPressurePa, finalEval.OutletTemperatureK, mdot, shaftPower,
                finalEval.Compressor.GasPowerW, finalEval.Intercooler?.HeatExtractedW ?? 0,
                finalEval.DomainStatus, iterations, converged)
        };
    }
}
