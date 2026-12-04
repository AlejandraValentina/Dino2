using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;

internal static class MouthBench
{
    internal static void Run(string output)
    {
        using var csv = File.CreateText(Path.Combine(output, "entrance-bench.csv"));
        csv.WriteLine("pipe_Pa,area_ratio,face_Pa,face_Mach,mass_kg_m2_s,entropy_rise_J_kg_K,enthalpy_residual_J_kg,K_stagnation,K_Borda");
        const double p0 = 101325, t0 = 300, r = 287, cp = 3.5 * r;
        var gas = new GasEquation(1);
        var reservoir = new double[gas.Size];
        var edge = new double[gas.Size];
        var flow = new double[gas.Size];
        var ambient = gas.Encode(reservoir, [1], p0, t0, 0, .75);
        foreach (double dp in new[] { 100.0, 1000, 10000, 45000 })
        {
            var interior = gas.Encode(edge, [1], p0 - dp, t0, 0, .25);
            double unrestricted = double.NaN;
            foreach (double alpha in new[] { 1.0, .65, .6, .55 })
            {
                double p = ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, reservoir, ambient,
                    edge, interior, flow, entranceAreaRatio: alpha);
                double j = flow[0], u = (flow[gas.Momentum] - p) / j, rho = j / u;
                double t = p / (r * rho);
                double hError = flow[gas.Energy] / j - cp * t0;
                double stateHError = cp * t + .5 * u * u - cp * t0;
                double s = cp * Math.Log(t / t0) - r * Math.Log(p / p0);
                double stagnation = p * Math.Pow(t0 / t, cp / r);
                double k = (p0 - stagnation) / (.5 * rho * u * u);
                double borda = Math.Pow(1 / alpha - 1, 2);
                if (alpha == 1) unrestricted = j;
                Require(j > 0 && j <= unrestricted && s >= -1e-7 && Math.Abs(hError) < .01 &&
                    Math.Abs(stateHError) < .01 && Math.Abs(flow[gas.Tag] / j - .75) < 1e-12,
                    "inward characteristic, tag, passive mixing and total enthalpy");
                if (dp == 100 && alpha < 1) Require(Math.Abs(k - borda) < .01, "weak-flow Borda–Carnot limit");
                csv.WriteLine(FormattableString.Invariant($"{interior.Pressure:R},{alpha:R},{p:R},{u / Math.Sqrt(1.4 * r * t):R},{j:R},{s:R},{stateHError:R},{k:R},{borda:R}"));
            }
        }
        foreach (var (pressure, velocity) in new[] { (p0, 0.0), (p0 + 30000, 0.0), (p0 + 30000, -450.0) })
        {
            var interior = gas.Encode(edge, [1], pressure, 550, velocity, .25);
            ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, reservoir, ambient, edge, interior, flow);
            var baseFlux = flow.ToArray();
            ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, reservoir, ambient, edge, interior, flow,
                entranceAreaRatio: .6);
            Require(baseFlux.SequenceEqual(flow) && flow[0] <= 0, "rest, subsonic and supersonic discharge identities");
            if (flow[0] < 0) Require(Math.Abs(flow[gas.Tag] / flow[0] - .25) < 1e-12, "outward donor tag");
        }
        CheckReactiveGas(output);
        Console.WriteLine("ENTRANCE_BENCH=PASS");
    }

    private static void CheckReactiveGas(string output)
    {
        const double p0 = 101325, t0 = 300;
        var gas = new GasEquation(SpeciesThermodynamics.ExtendedCount);
        double[] air = [0, .232, .768, 0, 0, 0, 0];
        double[] hot = [.. SpeciesThermodynamics.ExhaustMixture(SpeciesThermodynamics.StoichiometricAfr), 0, 0];
        var reservoir = new double[gas.Size];
        var edge = new double[gas.Size];
        var flow = new double[gas.Size];
        var ambient = gas.Encode(reservoir, air, p0, t0, 0, .88);
        using var csv = File.CreateText(Path.Combine(output, "entrance-reactive.csv"));
        csv.WriteLine("interior_Pa,interior_T_K,interior_u_m_s,ratio,face_Pa,face_T_K,mass_flux_kg_m2_s,enthalpy_error_J_kg,entropy_rise_inlet_J_kg_K");
        foreach (var (p, t, u) in new[] { (91000.0, 750.0, 0.0), (78000.0, 900.0, 25.0), (141000.0, 1050.0, -40.0) })
        {
            var interior = gas.Encode(edge, hot, p, t, u, .05);
            double[] unrestricted = new double[gas.Size];
            ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, reservoir, ambient, edge, interior, unrestricted);
            foreach (double alpha in new[] { 1.0, .6 })
            {
                double faceP = ReservoirBoundary.Flux(gas, ExteriorBoundary.PressureReservoir, reservoir, ambient,
                    edge, interior, flow, entranceAreaRatio: alpha);
                double j = flow.Take(gas.SpeciesCount).Sum();
                double faceU = (flow[gas.Momentum] - faceP) / j, faceDensity = j / faceU;
                double[] fractions = flow.Take(gas.SpeciesCount).Select(m => m / j).ToArray();
                double faceT = faceP / (faceDensity * SpeciesThermodynamics.GasConstant(fractions));
                double excessH = SpeciesThermodynamics.Enthalpy(fractions, faceT) + .5 * faceU * faceU - flow[gas.Energy] / j;
                double? excessS = j > 0 ? ThermodynamicDiagnostics.MixtureEntropy(fractions, faceT, faceP) -
                    ThermodynamicDiagnostics.MixtureEntropy(air, t0, p0) : null;
                var expected = j > 0 ? air : hot;
                Require(fractions.Zip(expected).Max(pair => Math.Abs(pair.First - pair.Second)) < 1e-10 &&
                    Math.Abs(excessH) < .1 && excessS is not < -1e-6 &&
                    (j > 0 || unrestricted.SequenceEqual(flow)), "reactive-gas donor and energy across flow reversal");
                csv.WriteLine(FormattableString.Invariant($"{p:R},{t:R},{u:R},{alpha:R},{faceP:R},{faceT:R},{j:R},{excessH:R},{excessS:R}"));
            }
        }
    }

    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Mouth bench: " + name);
    }
}
