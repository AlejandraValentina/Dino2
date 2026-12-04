using System.Numerics;
using Dino2.Core.GasDynamics;

internal static class RadialBench
{
    private const double P0 = 100000, Radius = .02, Gamma = 1.4, R = 287;
    private static readonly GasEquation Gas = new(1);

    internal static void Run(string output)
    {
        using var csv = File.CreateText(Path.Combine(output, "radial-harmonics.csv"));
        csv.WriteLine("case,frequency_Hz,ka,amplitude_Pa,pipe_K,mean_m_s,pipe_cells,radial_cells,far_radii,cfl,R_abs,minus_R_phase_rad,weak_reference_R,weak_reference_phase_rad,far_pressure_ratio,reverse_fraction,mass_residual_kg,energy_residual_J");
        foreach (int frequency in new[] { 200, 400, 800 })
        {
            Compare(csv, "fixed", frequency, 50, 300, 0, 120, null, .40);
            Compare(csv, "cone", frequency, 50, 300, 0, 120, new(16, 16), .40);
            Compare(csv, "collar", frequency, 50, 300, 0, 120, new(16, 16, MatchMonopole: true), .40);
        }
        foreach (int cells in new[] { 8, 16, 32 })
            Compare(csv, "hot", 650, 6500, 650, -12, 120, new(cells, 8), .40);
        Compare(csv, "hot_time", 650, 6500, 650, -12, 120, new(16, 8), .20);
        Compare(csv, "hot_far", 650, 6500, 650, -12, 120, new(16, 16), .40);
    }

    private static void Compare(TextWriter csv, string name, double frequency, double amplitude, double temperature,
        double mean, int cells, RadialMouthOptions? spec, double cfl)
    {
        var duct = new DuctMesh(new(.24, 2 * Radius, 2 * Radius, cells), Gas, DuctScheme.Muscl);
        var mouth = spec is null ? null : new RadialMouth(Gas, duct.ReservoirArea, spec);
        int size = duct.Size + (mouth?.Size ?? 0);
        var state = new double[size];
        var stage = new double[size];
        var rate = new double[size];
        var nextRate = new double[size];
        var ambient = new double[Gas.Size];
        var initial = new double[Gas.Size];
        var ambientState = Gas.Encode(ambient, [1], P0, 300, 0, 0);
        var inside = Gas.Encode(initial, [1], P0, temperature, mean, 0);
        for (int i = 0; i < state.Length; i += Gas.Size)
            (i < duct.Size ? initial : ambient).CopyTo(state, i);

        (double Mass, double Energy) Inventory(double[] y)
        {
            double mass = 0, energy = 0;
            for (int i = 0; i < size / Gas.Size; i++)
            {
                double volume = i < cells ? duct.Volume(i) : mouth!.Volume(i - cells);
                mass += volume * y[i * Gas.Size];
                energy += volume * y[i * Gas.Size + Gas.Energy];
            }
            return (mass, energy);
        }

        (double Step, double Mass, double Energy, double LeftMass) Evaluate(double time, double[] y, double[] dy)
        {
            Span<double> outer = stackalloc double[Gas.Size], inner = stackalloc double[Gas.Size];
            Span<double> interfaceFlux = stackalloc double[Gas.Size], face = stackalloc double[Gas.Size];
            Span<double> drive = stackalloc double[Gas.Size];
            duct.Prepare(y);
            var mouthEdge = duct.BoundaryState(y, false, face);
            double outsideDt = double.PositiveInfinity;
            if (mouth is not null)
                outsideDt = mouth.Rates(y.AsSpan(duct.Size), dy.AsSpan(duct.Size),
                    face, mouthEdge, ambient, ambientState, outer, interfaceFlux, out _);
            else
            {
                ReservoirBoundary.Flux(Gas, ExteriorBoundary.PressureReservoir, ambient, ambientState, face, mouthEdge, outer);
                for (int i = 0; i < Gas.Size; i++) interfaceFlux[i] = outer[i] *= duct.ReservoirArea;
            }
            var sourceEdge = duct.BoundaryState(y, true, face);
            double dp = amplitude * Math.Sin(2 * Math.PI * frequency * time);
            double pressureRatio = 1 + dp / P0;
            double cRatio = Math.Pow(pressureRatio, (Gamma - 1) / (2 * Gamma));
            var source = Gas.Encode(drive, [1], P0 + dp, temperature * cRatio * cRatio,
                mean - 2 * inside.SoundSpeed * (cRatio - 1) / (Gamma - 1), 0);
            Gas.Flux(face, sourceEdge, drive, source, inner);
            for (int i = 0; i < Gas.Size; i++) inner[i] *= duct.ValveArea;
            double insideDt = duct.Rates(y, dy, interfaceFlux, inner);
            return (Math.Min(outsideDt, insideDt), outer[0] - inner[0], outer[Gas.Energy] - inner[Gas.Energy], interfaceFlux[0]);
        }

        double end = 16 / frequency, start = 8 / frequency, angle = 2 * Math.PI * frequency;
        double massSum = 0, energySum = 0, returnTime = 0, sampled = 0;
        int probeCell = (int)(.05 / duct.Dx);
        double probeX = (probeCell + .5) * duct.Dx;
        var before = Inventory(state);
        Complex pressureMode = Complex.Zero, velocityMode = Complex.Zero, farMode = Complex.Zero;
        for (double time = 0; time < end;)
        {
            var a = Evaluate(time, state, rate);
            double dt = Math.Min(end - time, cfl * a.Step);
            if (time < start && time + dt > start) dt = start - time;
            for (int i = 0; i < size; i++) stage[i] = state[i] + dt * rate[i];
            var b = Evaluate(time + dt, stage, nextRate);
            if (dt > b.Step)
                throw new InvalidOperationException("Radial bench stage violated its CFL bound.");
            if (time >= start)
            {
                var x = Gas.Decode(state.AsSpan(probeCell * Gas.Size, Gas.Size));
                Complex mode = Complex.FromPolarCoordinates(dt, -angle * time);
                pressureMode += (x.Pressure - P0) * mode;
                velocityMode += (x.Velocity - mean) * mode;
                if (mouth is not null) farMode += (Gas.Decode(state.AsSpan(duct.Size, Gas.Size)).Pressure - P0) * mode;
                if (a.LeftMass > 0) returnTime += dt;
                sampled += dt;
            }
            massSum += .5 * dt * (a.Mass + b.Mass);
            energySum += .5 * dt * (a.Energy + b.Energy);
            for (int i = 0; i < size; i++) state[i] = .5 * (state[i] + stage[i] + dt * nextRate[i]);
            time += dt;
        }
        var after = Inventory(state);
        double massResidual = after.Mass - before.Mass - massSum;
        double energyResidual = after.Energy - before.Energy - energySum;
        if (Math.Abs(massResidual) > 1e-10 || Math.Abs(energyResidual) > 1e-4)
            throw new InvalidOperationException("Radial bench conservation identities failed.");
        Complex incident = .5 * (pressureMode - inside.Density * inside.SoundSpeed * velocityMode);
        Complex reflected = .5 * (pressureMode + inside.Density * inside.SoundSpeed * velocityMode);
        Complex reflection = reflected / incident * Complex.FromPolarCoordinates(1,
            probeX * angle * (1 / (inside.SoundSpeed - mean) + 1 / (inside.SoundSpeed + mean)));
        double ka = angle * Radius / inside.SoundSpeed;
        var reference = AcousticModels.PressureReflectionCoefficient(AcousticModels.LowFrequencyRadiationImpedance(ka, false));
        csv.WriteLine(FormattableString.Invariant($"{name},{frequency:R},{ka:R},{amplitude:R},{temperature:R},{mean:R},{cells},{spec?.Cells},{spec?.FarRadiusRatio},{cfl:R},{reflection.Magnitude:R},{(-reflection).Phase:R},{reference.Magnitude:R},{(-reference).Phase:R},{farMode.Magnitude / incident.Magnitude:R},{returnTime / sampled:R},{massResidual:R},{energyResidual:R}"));
    }
}
