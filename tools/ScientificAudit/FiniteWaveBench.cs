using Dino2.Core.GasDynamics;

internal static class FiniteWaveBench
{
    private const double Gamma = 1.4, Temperature = 300, Pressure = 100000, R = 287;
    private const double Centre = .4, HalfWidth = .14, End = .00027;
    private static readonly GasEquation Gas = new(1);
    private static readonly double Sound = Math.Sqrt(Gamma * R * Temperature);
    private static readonly double[] Nodes = [-Math.Sqrt(3.0 / 5), 0, Math.Sqrt(3.0 / 5)];
    private static readonly double[] Weights = [5.0 / 18, 4.0 / 9, 5.0 / 18];

    internal static void Run(string output)
    {
        using var summary = File.CreateText(Path.Combine(output, "finite-wave.csv"));
        using var profile = File.CreateText(Path.Combine(output, "finite-wave-profile.csv"));
        summary.WriteLine("amplitude_m_s,mean_m_s,scheme,cells,cfl,shock_time_s,relative_L1_p,peak_error_Pa,mass_rel,energy_rel");
        profile.WriteLine("amplitude_m_s,mean_m_s,scheme,cells,x_m,exact_p_Pa,numerical_p_Pa");
        foreach (var (amplitude, mean) in new[] { (35.0, 0.0), (80.0, 20.0), (80.0, -35.0) })
        {
            foreach (DuctScheme scheme in Enum.GetValues<DuctScheme>())
            foreach (int n in new[] { 64, 128, 256, 512 })
                Compare(amplitude, mean, scheme, n, .4, summary, profile);
            foreach (double cfl in new[] { .2, .1 })
                Compare(amplitude, mean, DuctScheme.Muscl, 256, cfl, summary, profile);
        }
    }

    private static double Disturbance(double x, double amplitude) => Math.Abs(x - Centre) >= HalfWidth ? 0 :
        .5 * amplitude * (1 + Math.Cos(Math.PI * (x - Centre) / HalfWidth));

    private static void State(double x, double time, double amplitude, double mean, Span<double> state)
    {
        double x0 = x - (Sound + mean) * time;
        double lo = x0 - 1.2 * amplitude * time, hi = x0;
        for (int i = 0; i < 45; i++)
        {
            double mid = (lo + hi) / 2;
            if (mid + 1.2 * Disturbance(mid, amplitude) * time > x0) hi = mid;
            else lo = mid;
        }
        double du = Disturbance((lo + hi) / 2, amplitude);
        double soundRatio = 1 + .2 * du / Sound;
        Gas.Encode(state, [1], Pressure * Math.Pow(soundRatio, 7), Temperature * soundRatio * soundRatio, mean + du, 0);
    }

    private static void CellAverage(double x, double dx, double time, double amplitude, double mean, Span<double> cell)
    {
        Span<double> point = stackalloc double[Gas.Size];
        cell.Clear();
        for (int i = 0; i < Nodes.Length; i++)
        {
            State(x + Nodes[i] * dx / 2, time, amplitude, mean, point);
            for (int j = 0; j < cell.Length; j++) cell[j] += Weights[i] * point[j];
        }
    }

    private static void Compare(double amplitude, double mean, DuctScheme scheme, int n, double cfl,
        TextWriter summary, TextWriter profile)
    {
        double shockTime = 2 * HalfWidth / (1.2 * Math.PI * amplitude);
        if (!(End < shockTime)) throw new InvalidOperationException("Simple-wave characteristics crossed.");
        var mesh = new DuctMesh(new(1, .04, .04, n), Gas, scheme);
        var initial = new double[mesh.Size];
        var stage = new double[mesh.Size];
        var rate = new double[mesh.Size];
        var state = new double[mesh.Size];
        Span<double> edge = stackalloc double[Gas.Size];
        Span<double> flux = stackalloc double[Gas.Size];
        State(0, 0, amplitude, mean, edge);
        Gas.PhysicalFlux(edge, Gas.Decode(edge), flux);
        for (int k = 0; k < flux.Length; k++) flux[k] *= mesh.ReservoirArea;
        for (int j = 0; j < n; j++) CellAverage((j + .5) * mesh.Dx, mesh.Dx, 0, amplitude, mean, initial.AsSpan(j * Gas.Size, Gas.Size));
        initial.CopyTo(state, 0);
        for (double time = 0; time < End;)
        {
            double dt = Math.Min(End - time, cfl * mesh.Dx / (Sound + Math.Abs(mean) + 1.2 * amplitude));
            mesh.Prepare(state);
            mesh.Rates(state, rate, flux, flux, out _, out _);
            for (int k = 0; k < state.Length; k++) stage[k] = state[k] + dt * rate[k];
            mesh.Prepare(stage);
            mesh.Rates(stage, rate, flux, flux, out _, out _);
            for (int k = 0; k < state.Length; k++) state[k] = .5 * (state[k] + stage[k] + dt * rate[k]);
            time += dt;
        }
        double l1 = 0, signal = 0, exactPeak = Pressure, computedPeak = Pressure;
        double Mass(double[] values, int index) => Enumerable.Range(0, n).Sum(j => values[j * Gas.Size + index] * mesh.Volume(j));
        for (int j = 0; j < n; j++)
        {
            double x = (j + .5) * mesh.Dx;
            CellAverage(x, mesh.Dx, End, amplitude, mean, edge);
            double expect = Gas.Decode(edge).Pressure, result = Gas.Decode(state.AsSpan(j * Gas.Size, Gas.Size)).Pressure;
            l1 += Math.Abs(result - expect);
            signal += Math.Abs(expect - Pressure);
            exactPeak = Math.Max(exactPeak, expect);
            computedPeak = Math.Max(computedPeak, result);
            if (cfl == .4 && n == 256)
                profile.WriteLine(FormattableString.Invariant($"{amplitude:R},{mean:R},{scheme},{n},{x:R},{expect:R},{result:R}"));
        }
        double massError = Mass(state, 0) / Mass(initial, 0) - 1;
        double energyError = Mass(state, Gas.Energy) / Mass(initial, Gas.Energy) - 1;
        if (Math.Abs(massError) > 1e-12 || Math.Abs(energyError) > 1e-12)
            throw new InvalidOperationException("Finite-wave conservation residual exceeds tolerance.");
        summary.WriteLine(FormattableString.Invariant($"{amplitude:R},{mean:R},{scheme},{n},{cfl:R},{shockTime:R},{l1 / signal:R},{computedPeak - exactPeak:R},{massError:R},{energyError:R}"));
    }
}
