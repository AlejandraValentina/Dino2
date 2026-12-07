using System.Diagnostics;
using Dino2.Core.GasDynamics;
using Dino2.Core.TwoStroke;

internal static class RealDuctBench
{
    internal static void Run(string output)
    {
        VerifyDiskAndRestriction();
        using var csv = new StreamWriter(Path.Combine(output, "real-duct.csv"));
        csv.WriteLine("length_m,cells,cfl_target,cfl_max,plate,max_reflected_pa,max_transmitted_pa,mass_error_kg,energy_error_j,steps,elapsed_ms");
        foreach (double length in new[] { .0723, .20 })
        foreach (int cells in new[] { 36, 72, 144 })
        foreach (double courant in new[] { .3, .15 })
        foreach (bool restricted in new[] { false, true })
            Pulse(length, cells, courant, restricted, csv);
    }

    private static void VerifyDiskAndRestriction()
    {
        var disk = new RotaryIntake(-142.5, 88, .021, .061, 43, .75, .55);
        disk.Validate();
        double expected = Math.PI / 360 * (.061 * .061 - .021 * .021) * 43;
        Require(Math.Abs(disk.GeometricAreaM2(0) - expected) < 1e-15 &&
            Math.Abs(disk.GeometricAreaM2(217.5 + 21.5) - .5 * expected) < 1e-15 &&
            disk.GeometricAreaM2(88) == 0 && disk.GeometricAreaM2(-142.5) == 0 &&
            disk.GeometricAreaM2(180) == 0, "disco: fases, área y vuelta por PMS");

        var gas = new GasEquation(1);
        const double area = .001;
        var plate = new DuctRestriction(.1, .0227, .004, .74, .74);
        var a = new double[gas.Size];
        var b = new double[gas.Size];
        var ab = new double[gas.Size];
        var ba = new double[gas.Size];
        var high = gas.Encode(a, [1], 120000, 400, 0, 1);
        var low = gas.Encode(b, [1], 80000, 350, 0, 0);
        double downstream = plate.Flux(gas, area, a, high, b, low, ab);
        plate.Flux(gas, area, b, low, a, high, ba);
        Require(ab[0] > 0 && Math.Abs(ab[0] + ba[0]) < 1e-13 &&
            Math.Abs(ab[gas.Energy] + ba[gas.Energy]) < 1e-8 &&
            ab[gas.Tag] == ab[0] && ba[gas.Tag] == ba[0] &&
            downstream < ab[gas.Momentum], "placa: simetría, donación y pérdida de momento");
        (plate with { ReverseCd = .55 }).Flux(gas, area, a, high, b, low, ba);
        Require(ba[0] < ab[0], "placa: Cd direccional");
        (plate with { ThicknessM = .012 }).Flux(gas, area, a, high, b, low, ba);
        Require(ba[0] < ab[0], "placa: pérdida adicional del taladro");
        double rest = plate.Flux(gas, area, a, high, a, high, ba);
        Require(ba[0] == 0 && ba[gas.Energy] == 0 && rest == ba[gas.Momentum],
            "placa: equilibrio estático");
        Console.WriteLine("PASS cinemática del disco y simetría, trazador, fuerza, dirección y espesor de la placa");
    }

    private static void Pulse(double length, int cells, double courant, bool restricted, StreamWriter csv)
    {
        var timer = Stopwatch.StartNew();
        var gas = new GasEquation(1);
        const double p0 = 100000, t0 = 340, diameter = .039;
        double density = p0 / (287 * t0);
        double acousticSpeed = Math.Sqrt(1.4 * 287 * t0);
        var mesh = new DuctMesh(new(length, diameter, diameter, cells), gas, DuctScheme.Muscl,
            _ => diameter, [], boundedPassiveTag: true,
            restriction: restricted ? new(length / 2, .0227, .004, .74, .74) : null);
        var q = new double[mesh.Size];
        var stage = new double[q.Length];
        var k1 = new double[q.Length];
        var k2 = new double[q.Length];
        var wallLeft = new double[gas.Size];
        var wallRight = new double[gas.Size];
        var edge = new double[gas.Size];
        for (int i = 0; i < cells; i++)
        {
            double x = (i + .5) / cells;
            double p = 1200 * Math.Exp(-.5 * Math.Pow((x - .24) / .043, 2));
            gas.Encode(q.AsSpan(i * gas.Size, gas.Size), [1], p0 + p,
                t0 * Math.Pow(1 + p / p0, 2.0 / 7), p / (density * acousticSpeed), .4);
        }

        double Inventory(int field)
        {
            double sum = 0;
            for (int i = 0; i < cells; i++) sum += q[i * gas.Size + field] * mesh.Volume(i);
            return sum;
        }

        double Rates(double[] state, double[] rates)
        {
            mesh.Prepare(state);
            var left = mesh.BoundaryState(state, false, edge);
            var right = mesh.BoundaryState(state, true, edge);
            wallLeft[gas.Momentum] = gas.WallPressure(left, false) * mesh.ReservoirArea;
            wallRight[gas.Momentum] = gas.WallPressure(right, true) * mesh.ValveArea;
            return mesh.Rates(state, rates, wallLeft, wallRight);
        }

        double mass = Inventory(0), energy = Inventory(gas.Energy);
        double time = 0, end = length * .62 / acousticSpeed, cflMax = 0, reflected = 0, transmitted = 0;
        int steps = 0;
        while (time < end)
        {
            double limit = Rates(q, k1);
            double dt = Math.Min(end - time, courant * limit);
            for (int k = 0; k < q.Length; k++) stage[k] = q[k] + dt * k1[k];
            cflMax = Math.Max(cflMax, dt / Math.Min(limit, Rates(stage, k2)));
            for (int k = 0; k < q.Length; k++) q[k] += dt * .5 * (k1[k] + k2[k]);
            for (int i = 0; i < cells; i++) gas.ValidateMixture(q.AsSpan(i * gas.Size, gas.Size));
            var left = gas.Decode(q.AsSpan((int)(.34 * cells) * gas.Size, gas.Size));
            var right = gas.Decode(q.AsSpan((int)(.66 * cells) * gas.Size, gas.Size));
            reflected = Math.Max(reflected, .5 * (left.Pressure - p0 - density * acousticSpeed * left.Velocity));
            transmitted = Math.Max(transmitted, .5 * (right.Pressure - p0 + density * acousticSpeed * right.Velocity));
            time += dt;
            steps++;
        }
        double massError = Inventory(0) - mass, energyError = Inventory(gas.Energy) - energy;
        Require(Math.Abs(massError) < 2e-14 && Math.Abs(energyError) < 1e-9 && cflMax < .5,
            "pulso: conservación y CFL");
        csv.WriteLine(FormattableString.Invariant(
            $"{length:R},{cells},{courant:R},{cflMax:R},{restricted},{reflected:R},{transmitted:R},{massError:R},{energyError:R},{steps},{timer.Elapsed.TotalMilliseconds:R}"));
    }

    private static void Require(bool ok, string caseName)
    {
        if (!ok) throw new InvalidOperationException(caseName);
    }
}
