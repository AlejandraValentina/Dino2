using Dino2.Core.FourStroke;
using Dino2.Core.Numerics;
using Dino2.Core.Thermochemistry;

internal static class DarmstadtBench
{
    internal static void Run(string output)
    {
        var observed = File.ReadLines(Path.Combine(output, "darmstadt-digitized.csv")).Skip(1)
            .Select(line => line.Split(',')).Select(c => (Angle: double.Parse(c[0]), Pressure: double.Parse(c[1]) * 1e5)).ToArray();
        if (observed.Length < 2 || observed[0].Angle < -125 || observed[^1].Angle > 105)
            throw new ArgumentException("Measured-pressure window must stay within closed valves.");
        // Bore/stroke/CR and temperatures from the Workshop. Rod length is
        // taken from the documented numerical layout and varied as an input.
        double[] air = [0, .21 * SpeciesThermodynamics.MolecularWeight(1), .79 * SpeciesThermodynamics.MolecularWeight(2), 0, 0];
        double gasConstant = SpeciesThermodynamics.GasConstant(air);
        using var traces = File.CreateText(Path.Combine(output, "darmstadt-comparison.csv"));
        using var summary = File.CreateText(Path.Combine(output, "darmstadt-metrics.csv"));
        traces.WriteLine("case,angle_deg_atdc,digitized_Pa,predicted_Pa,error_Pa");
        summary.WriteLine("case,step_deg,initial_T_K,initial_Pa,rod_m,wall_K,hohenberg_multiplier,observed_peak_Pa,predicted_peak_Pa,rmse_Pa");

        void Evaluate(string name, double multiplier, double step, double startT = 330, double startOffset = 0,
            double rod = .148, double wallT = 333.15)
        {
            var geometry = new CylinderGeometry(.086, .086, rod, 8.7);
            double startP = observed[0].Pressure + startOffset;
            double mass = startP * SliderCrank.At(geometry, 360 + observed[0].Angle).VolumeM3 / (gasConstant * startT);
            var species = air.Select(x => mass * x / air.Sum()).ToArray();
            double angle = observed[0].Angle;
            double[] state = [SpeciesThermodynamics.Energy(species, startT)], next = new double[1], workspace = new double[5];
            void Rate(double at, ReadOnlySpan<double> current, Span<double> rate)
            {
                var position = SliderCrank.At(geometry, 360 + at);
                double t = SpeciesThermodynamics.Temperature(species, current[0]);
                double p = mass * gasConstant * t / position.VolumeM3;
                double wallLoss = multiplier * LossModels.HeatTransferCoefficient(position.VolumeM3, p, t, 2 * .086 * 800 / 60)
                    * position.WettedAreaM2 * (t - wallT);
                rate[0] = -p * position.VolumeDerivativeM3PerDeg - wallLoss / (6 * 800);
            }
            double squared = 0, peak = 0;
            foreach (var sample in observed)
            {
                while (angle < sample.Angle - 1e-10)
                {
                    double advance = Math.Min(step, sample.Angle - angle);
                    RungeKutta.Step(Rate, angle, state, advance, next, workspace);
                    (state, next) = (next, state);
                    angle += advance;
                }
                double t = SpeciesThermodynamics.Temperature(species, state[0]);
                double p = mass * gasConstant * t / SliderCrank.At(geometry, 360 + sample.Angle).VolumeM3;
                peak = Math.Max(peak, p);
                squared += Math.Pow(p - sample.Pressure, 2);
                traces.WriteLine(FormattableString.Invariant($"{name},{sample.Angle:R},{sample.Pressure:R},{p:R},{p-sample.Pressure:R}"));
            }
            summary.WriteLine(FormattableString.Invariant($"{name},{step:R},{startT:R},{startP:R},{rod:R},{wallT:R},{multiplier:R},{observed.Max(x => x.Pressure):R},{peak:R},{Math.Sqrt(squared / observed.Length):R}"));
        }
        Evaluate("adiabatic", 0, .25);
        Evaluate("hohenberg", 1, .25);
        Evaluate("hohenberg_dt_half", 1, .125);
        Evaluate("hohenberg_dt_double", 1, .5);
        Evaluate("initial_temperature_low", 1, .25, startT: 300);
        Evaluate("initial_temperature_high", 1, .25, startT: 360);
        Evaluate("anchor_pressure_low", 1, .25, startOffset: -15000);
        Evaluate("anchor_pressure_high", 1, .25, startOffset: 15000);
        Evaluate("rod_low", 1, .25, rod: .144);
        Evaluate("rod_high", 1, .25, rod: .152);
        Evaluate("wall_hot", 1, .25, wallT: 393.15);
    }
}
