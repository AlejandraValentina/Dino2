using Dino2.Core.FourStroke;

namespace Dino2.Core.Thermochemistry;

public sealed record OpenCycleEntropy(double StorageChangeJPerK, double IntakeNetJPerK,
    double ExhaustNetJPerK, double WallToGasJPerK, double HeatTransferProductionJPerK,
    double ClosedInternalProductionJPerK, double GasExchangeInternalProductionJPerK,
    double MassQuadratureResidualKg)
{
    public double TotalProductionJPerK => StorageChangeJPerK - IntakeNetJPerK - ExhaustNetJPerK - WallToGasJPerK;

    /// <summary>Postprocess the full reactive 0D trace. Incoming entropy is evaluated in the
    /// ideal supply reservoir, outgoing entropy in the homogeneous cylinder. The accounting
    /// volume includes the inlet mixing and the wall-to-gas thermal resistance. Exterior
    /// jet mixing and mechanical friction are outside this diagnostic.</summary>
    public static OpenCycleEntropy FromReservoirCycle(FourStrokeConfiguration configuration, FourStrokePoint point)
    {
        var samples = point.Trace;
        if (configuration.Ducts is not null || configuration.Thermochemistry is null || point.Chemistry is null ||
            point.Rpm <= 0 || !configuration.Speeds.Values().Contains(point.Rpm) ||
            samples.Count < 2 || samples[0].AngleDeg != 0 || Math.Abs(samples[^1].AngleDeg - 720) > 1e-8)
            throw new ArgumentException("Se requiere la traza 4T termoquímica 0D de un ciclo completo.");

        double Specific(Reservoir reservoir, double[] fractions) =>
            ThermodynamicDiagnostics.MixtureEntropy(fractions, reservoir.TemperatureK, reservoir.PressurePa) / fractions.Sum();
        var partial = configuration.Thermochemistry.PartialOxidation;
        double afr = configuration.Combustion.AirFuelRatio;
        double intake = Specific(configuration.Intake, partial is null ? SpeciesThermodynamics.FreshMixture(afr) :
            RestrictedOxidation.IntakeMixture(afr, partial));
        double exhaust = Specific(configuration.Exhaust, partial is null ? SpeciesThermodynamics.ExhaustMixture(afr) :
            RestrictedOxidation.ReservoirProducts(afr));
        double Entropy(CycleSample sample) => ThermodynamicDiagnostics.MixtureEntropy(
            sample.Composition.ToArray(true), sample.TemperatureK, sample.PressurePa);
        static double FlowEntropy(double massFlow, double reservoirEntropy, double cylinderEntropy) =>
            massFlow * (massFlow >= 0 ? reservoirEntropy : cylinderEntropy);

        double initialEntropy = Entropy(samples[0]), previousEntropy = initialEntropy;
        double si = 0, se = 0, sw = 0, thermal = 0, closed = 0, exchange = 0, mass = 0;
        double inverseWallT = 1 / configuration.Thermal.WallTemperatureK;
        for (int i = 1; i < samples.Count; i++)
        {
            var a = samples[i - 1];
            var b = samples[i];
            double dt = (b.AngleDeg - a.AngleDeg) / (6 * point.Rpm);
            if (!(dt > 0)) throw new ArgumentException("La traza 4T debe estar ordenada en ángulo.");
            double currentEntropy = Entropy(b);
            double sa = previousEntropy / a.MassKg, sb = currentEntropy / b.MassKg;
            double dsi = .5 * dt * (FlowEntropy(a.IntakeFlowKgPerS, intake, sa) + FlowEntropy(b.IntakeFlowKgPerS, intake, sb));
            double dse = .5 * dt * (FlowEntropy(a.ExhaustFlowKgPerS, exhaust, sa) + FlowEntropy(b.ExhaustFlowKgPerS, exhaust, sb));
            double heatOut = b.WallHeatJ - a.WallHeatJ;
            double dsw = -heatOut * inverseWallT;
            double heatProduction = heatOut * (inverseWallT - .5 * (1 / a.TemperatureK + 1 / b.TemperatureK));
            double internalProduction = currentEntropy - previousEntropy - dsi - dse - dsw - heatProduction;
            double mid = .5 * (a.AngleDeg + b.AngleDeg);
            if (mid >= configuration.IntakeValve.ClosesDeg && mid <= configuration.ExhaustValve.OpensDeg)
                closed += internalProduction;
            else
                exchange += internalProduction;
            si += dsi;
            se += dse;
            sw += dsw;
            thermal += heatProduction;
            mass += .5 * dt * (a.IntakeFlowKgPerS + a.ExhaustFlowKgPerS + b.IntakeFlowKgPerS + b.ExhaustFlowKgPerS);
            previousEntropy = currentEntropy;
        }
        return new(previousEntropy - initialEntropy, si, se, sw, thermal, closed, exchange,
            samples[^1].MassKg - samples[0].MassKg - mass);
    }
}
