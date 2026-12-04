using System.Globalization;
using System.Numerics;
using Dino2.Core.FourStroke;
using Dino2.Core.GasDynamics;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

internal static class Bench
{
    private const double P0 = 100000, T0 = 300, Peak = 25, Center = .55, Width = .033;
    private static readonly GasEquation Gas = new(1);
    private static readonly double[] Pure = [1];
    private static readonly double Rho = P0 / (287 * T0), Sound = Math.Sqrt(1.4 * 287 * T0);

    internal static void Run(string output, bool fixedProbes = false)
    {
        Thermodynamics(output);
        AcousticImpedance(output);
        CombustionDomain(output);
        using var summary = File.CreateText(Path.Combine(output, "wave_summary.csv"));
        using var traces = File.CreateText(Path.Combine(output, "wave_probes.csv"));
        summary.WriteLine("axis,mode,scheme,cells,cfl,pulse_pa,reference_R,observed_R,incident_speed_m_s,reflected_speed_m_s,reference_arrival_s,observed_arrival_s,phase_delay_s,mass_rel,energy_rel,reference_T,observed_T");
        traces.WriteLine("axis,mode,scheme,cells,cfl,time_s,probe_m,left_pa,right_pa");
        foreach (var scheme in new[] { DuctScheme.FirstOrder, DuctScheme.Muscl })
            foreach (int cells in new[] { 48, 96, 192 })
                foreach (string mode in new[] { "fixed_pressure", "matched_legacy", "rigid" })
                    Wave("mesh", mode, scheme, cells, .4, summary, traces, fixedProbes);
        foreach (double cfl in new[] { .4, .2, .1 })
            Wave("time", "fixed_pressure", DuctScheme.Muscl, 144, cfl, summary, traces, fixedProbes);
        foreach (int cells in new[] { 48, 96, 192, 384, 768, 1536 })
            Wave("mesh", "compact_expansion", DuctScheme.Muscl, cells, .4, summary, traces, fixedProbes);
        Console.WriteLine("Bancos independientes completados. Consultar discrepancias, no sólo código de salida.");
    }

    private static void CombustionDomain(string output)
    {
        var standard = ThermochemicalOptions.EquilibriumExample;
        var configuration = standard with
        {
            Ducts = null,
            Combustion = standard.Combustion with { AirFuelRatio = SpeciesThermodynamics.StoichiometricAfr }
        };
        var fresh = SpeciesThermodynamics.FreshMixture(configuration.Combustion.AirFuelRatio);
        var exhaust = SpeciesThermodynamics.ExhaustMixture(configuration.Combustion.AirFuelRatio);
        using var file = File.CreateText(Path.Combine(output, "combustion_domain.csv"));
        file.WriteLine("target_residual,temperature_K,pressure_Pa,outcome,solver_residual,duration_deg");
        foreach (var (residual, temperature, pressure) in new[]
                 {
                     (.05, 500d, 5 * 101325d), (.199, 500d, 5 * 101325d), (.201, 500d, 5 * 101325d),
                     (.05, 325d, 5 * 101325d), (.05, 500d, .6 * 101325d), (.05, 725d, 5 * 101325d)
                 })
        {
            var cylinder = new ReactiveCylinder(configuration, 3000);
            double[] fractions = [.. fresh.Zip(exhaust, (a, b) => a * (1 - residual) + b * residual), 0, 0];
            double volume = SliderCrank.At(configuration.Geometry, cylinder.BurnStart).VolumeM3;
            double mass = pressure * volume / (SpeciesThermodynamics.GasConstant(fractions) * temperature);
            double[] state = new double[cylinder.Dimension];
            for (int i = 0; i < fractions.Length; i++)
                state[ReactiveCylinder.MassIndex(i)] = fractions[i] * mass;
            state[5] = SpeciesThermodynamics.Energy(fractions, temperature) * mass;
            state[11] = mass * (1 - residual) * configuration.Combustion.AirFuelRatio / (configuration.Combustion.AirFuelRatio + 1);
            string outcome;
            try
            {
                cylinder.BeginReaction(state);
                outcome = cylinder.ExtrapolatedCorrelation ? "Extrapolated" : "Accepted";
            }
            catch (ModelDomainException error) { outcome = error.Message; }
            file.WriteLine(string.Join(",", new object[] { residual, temperature, pressure, outcome, cylinder.SocResidual,
                cylinder.BurnDuration }.Select(AuditRow.Cell)));
        }
    }

    private static void Thermodynamics(string output)
    {
        using var file = File.CreateText(Path.Combine(output, "identities.csv"));
        file.WriteLine("test,condition,observed,reference,unit");
        void Row(string id, string condition, double value, double expected, string unit) =>
            file.WriteLine(string.Join(",", new object[] { id, condition, value, expected, unit }.Select(AuditRow.Cell)));
        for (int i = 0; i < 7; i++)
        {
            int species = i;
            foreach (double t in new[] { 300d, 700d, 999d, 1001d, 2000d, 4000d })
            {
                const double dt = .02;
                double cp = SpeciesThermodynamics.Cp(species, t);
                double cpDerivative = (SpeciesThermodynamics.H(species, t + dt) - SpeciesThermodynamics.H(species, t - dt)) / (2 * dt);
                Row("cp_dh_dT", $"{SpeciesThermodynamics.Name(species)} {t} K", cpDerivative, cp, "J/kg/K");
                Row("h_u_rt", $"{SpeciesThermodynamics.Name(species)} {t} K",
                    SpeciesThermodynamics.H(species, t) - SpeciesThermodynamics.U(species, t),
                    8.31446261815324 * t / SpeciesThermodynamics.MolecularWeight(species), "J/kg");
            }
            Row("cp_join", SpeciesThermodynamics.Name(species), SpeciesThermodynamics.Cp(species, 1000.00001),
                SpeciesThermodynamics.Cp(species, 999.99999), "J/kg/K");
        }
        for (int element = 0; element < 4; element++)
            Row("iso_octane_element_balance", "element " + element, Enumerable.Range(0, 7).Sum(i =>
                SpeciesThermodynamics.ReactionMassRatio(i) * SpeciesThermodynamics.ElementMassFraction(i, element)), 0, "kg/kg fuel");
        var four = ThermochemicalOptions.EquilibriumExample;
        var two = TwoStrokeConfiguration.RecoveryExample;
        foreach (var (name, geometry) in new[] { ("4T", four.Geometry), ("2T", two.Geometry) })
        {
            double volume(double angle) => SliderCrank.At(geometry, angle).VolumeM3;
            Row("geometry_compression", name, volume(180) / volume(0), geometry.CompressionRatio, "1");
            foreach (double angle in new[] { 35d, 95d, 160d, 235d, 310d })
            {
                const double step = .001;
                Row("geometry_volume_derivative", $"{name}, {angle} deg", SliderCrank.At(geometry, angle).VolumeDerivativeM3PerDeg,
                    (volume(angle + step) - volume(angle - step)) / (2 * step), "m3/deg");
            }
        }
        Row("geometry_crankcase_precompression", "2T, PMS/PMI",
            TwoStrokeGeometry.CrankcaseVolume(two.Geometry, two.CrankcaseMinimumM3, 0) /
            TwoStrokeGeometry.CrankcaseVolume(two.Geometry, two.CrankcaseMinimumM3, 180), two.PrimaryCompressionRatio, "1");
        var intake = four.IntakeValve with { LiftProfile = null };
        double middle = (intake.OpensDeg + intake.ClosesDeg) / 2;
        Row("geometry_valve_midpoint_lift", "4T, perfil sintético", ValveFlow.Lift(intake, middle + 720), intake.MaximumLiftM, "m");
        Row("geometry_valve_closed_area", "4T, cierre", ValveFlow.EffectiveArea(intake, intake.ClosesDeg), 0, "m2");
        foreach (double exponent in new[] { 1d, 2d, 5d })
        {
            const int n = 10000;
            double sum = Enumerable.Range(0, n).Sum(i => HeatRelease.RatePerDegree((i + .5) * 60 / n, 0, 60, exponent) * 60 / n);
            Row("wiebe_rate_integral", $"m={exponent}", sum, 1, "1");
        }
        foreach (double phi in new[] { .8, 1d, 1.13 })
        {
            Row("MK1982_table3A", $"298 K, phi={phi}", ConditionedBurn.LaminarSpeed(298, 101325, phi, 0),
                (.2632 - .8472 * Math.Pow(phi - 1.13, 2)), "m/s");
            Row("MK1982_table3B", $"298 K, phi={phi}", ConditionedBurn.LaminarSpeed(298, 101325, phi, 0),
                (.3372 - 1.1082 * Math.Pow(phi - 1.13, 2)), "m/s");
        }
        double[] mix = [.. SpeciesThermodynamics.FreshMixture(SpeciesThermodynamics.StoichiometricAfr), 0, 0];
        double r = SpeciesThermodynamics.GasConstant(mix);
        // A reversible frozen ideal-gas compression. Independent inverse quadrature from ds=cp dT/T-R dp/p.
        double target = SpeciesThermodynamics.FrozenEntropy(mix, 300, 100000), lo = 300, hi = 1300;
        double P(double t) => 100000 * 10 * t / 300;
        double Integral(double t)
        {
            const int n = 4096;
            return (t - 300) / n * Enumerable.Range(0, n).Sum(i =>
            {
                double x = 300 + (t - 300) * (i + .5) / n;
                return mix.Select((y, species) => y * SpeciesThermodynamics.Cp(species, x)).Sum() / x;
            }) - r * Math.Log(P(t) / 100000);
        }
        double left = lo, right = hi;
        for (int i = 0; i < 32; i++)
        {
            double mid = (left + right) / 2;
            if (Integral(mid) < 0) left = mid; else right = mid;
        }
        for (int i = 0; i < 40; i++)
        {
            double mid = (lo + hi) / 2;
            if (SpeciesThermodynamics.FrozenEntropy(mix, mid, P(mid)) < target) lo = mid; else hi = mid;
        }
        Row("isentropic_entropy_root", "r=10 from 300 K", (lo + hi) / 2, (left + right) / 2, "K");
    }

    private static void AcousticImpedance(string output)
    {
        using var file = File.CreateText(Path.Combine(output, "impedance.csv"));
        file.WriteLine("ka,flanged,R_real,R_imag,R_modulus,phase_minus_R_rad,acoustic_transmission,end_correction_radius");
        foreach (bool flanged in new[] { false, true })
            foreach (double ka in new[] { .01, .05, .1, .2, .3 })
            {
                Complex z = AcousticModels.LowFrequencyRadiationImpedance(ka, flanged);
                Complex r = AcousticModels.PressureReflectionCoefficient(z);
                file.WriteLine(string.Join(",", new object[] { ka, flanged, r.Real, r.Imaginary, r.Magnitude,
                    (-r).Phase, AcousticModels.PowerTransmission(z), -(-r).Phase / (2 * ka) }.Select(AuditRow.Cell)));
            }
    }

    // A right-going/left-going characteristic separates the overlapping tails of the input and reflection.
    // Coordinates originate at the tested left boundary. Legacy runs use cell centres;
    // fixed probes linearly interpolate primitive observations between adjacent centres.
    private static void Wave(string axis, string mode, DuctScheme scheme, int n, double cfl, TextWriter summary, TextWriter traces, bool fixedProbes)
    {
        bool expansion = mode == "compact_expansion";
        const double junction = .125;
        double diameterAt(double x) => .04 + .04 * Math.Clamp((junction + .001 - x) / .002, 0, 1);
        var mesh = expansion
            ? new DuctMesh(new DuctGeometry(1, .08, .04, n), Gas, scheme, diameterAt, [junction - .001, junction + .001])
            : new DuctMesh(new DuctGeometry(1, .04, .04, n), Gas, scheme);
        int size = Gas.Size;
        var state = new double[mesh.Size];
        var stage = new double[mesh.Size];
        var k1 = new double[mesh.Size];
        var k2 = new double[mesh.Size];
        var exterior = new double[size];
        var leftFace = new double[size];
        var rightFace = new double[size];
        var fluxL = new double[size];
        var fluxR = new double[size];
        var ambient = Gas.Encode(exterior, Pure, P0, T0, 0, .3);
        double WavePressure(double x) => Peak * Math.Exp(-.5 * Math.Pow((x - Center) / Width, 2));
        for (int i = 0; i < n; i++)
        {
            double x = (i + .5) / n, p = WavePressure(x);
            Gas.Encode(state.AsSpan(i * size, size), Pure, P0 + p, T0 * Math.Pow(1 + p / P0, 2.0 / 7), -p / (Rho * Sound), .3);
        }
        (double M, double E) Integral() => (Enumerable.Range(0, n).Sum(i => mesh.Volume(i) * state[i * size]),
            Enumerable.Range(0, n).Sum(i => mesh.Volume(i) * state[i * size + Gas.Energy]));
        var begin = Integral();
        double massFlux = 0, energyFlux = 0;
        (double Stable, double M, double E) Rate(double[] q, double[] rates)
        {
            mesh.Prepare(q);
            var left = mesh.BoundaryState(q, false, leftFace);
            if (mode == "rigid")
            {
                Array.Clear(fluxL);
                fluxL[Gas.Momentum] = Gas.WallPressure(left, false);
            }
            else ReservoirBoundary.Flux(Gas, mode == "fixed_pressure" ? ExteriorBoundary.PressureReservoir :
                ExteriorBoundary.HistoricalRiemann, exterior, ambient, leftFace, left, fluxL);
            var right = mesh.BoundaryState(q, true, rightFace);
            Gas.PhysicalFlux(rightFace, right, fluxR);
            for (int i = 0; i < size; i++) { fluxL[i] *= mesh.ReservoirArea; fluxR[i] *= mesh.ValveArea; }
            return (mesh.Rates(q, rates, fluxL, fluxR), fluxL[0] - fluxR[0], fluxL[Gas.Energy] - fluxR[Gas.Energy]);
        }

        int[] probes = expansion ? [(int)(n * .24), (int)(n * .34), (int)(n * .065)]
                                 : [(int)(n * .24), (int)(n * .34)];
        double[] xProbe = fixedProbes
            ? (expansion ? [.24, .34, .065] : [.24, .34])
            : probes.Select(p => (p + .5) / n).ToArray();
        (double Pressure, double Velocity) Observe(int index)
        {
            if (!fixedProbes)
            {
                var local = Gas.Decode(state.AsSpan(probes[index] * size, size));
                return (local.Pressure, local.Velocity);
            }
            double coordinate = xProbe[index] / mesh.Dx - .5;
            int left = (int)Math.Floor(coordinate);
            if (left < 0 || left + 1 >= mesh.Cells)
                throw new ArgumentOutOfRangeException(nameof(index), "Probe must lie between cell centres.");
            // No interpolation across the compact transition itself.
            if (expansion && (left + .5) * mesh.Dx < junction + .001 &&
                (left + 1.5) * mesh.Dx > junction - .001)
                throw new InvalidOperationException("Probe stencil intersects the area transition.");
            double w = coordinate - left;
            var a = Gas.Decode(state.AsSpan(left * size, size));
            var b = Gas.Decode(state.AsSpan((left + 1) * size, size));
            return (a.Pressure + w * (b.Pressure - a.Pressure), a.Velocity + w * (b.Velocity - a.Velocity));
        }
        var readings = probes.Select(_ => new List<(double T, double Incoming, double Returning)>()).ToArray();
        double time = 0, end = 1.13 / Sound;
        int sampleIndex = 0;
        while (time < end - 1e-12)
        {
            var start = Rate(state, k1);
            double dt = Math.Min(end - time, cfl * start.Stable);
            for (int j = 0; j < stage.Length; j++) stage[j] = state[j] + dt * k1[j];
            var finish = Rate(stage, k2);
            for (int j = 0; j < stage.Length; j++) state[j] = .5 * (state[j] + stage[j] + dt * k2[j]);
            massFlux += .5 * dt * (start.M + finish.M);
            energyFlux += .5 * dt * (start.E + finish.E);
            time += dt;
            for (int p = 0; p < probes.Length; p++)
            {
                var local = Observe(p);
                double incoming = .5 * (local.Pressure - P0 - Rho * Sound * local.Velocity);
                double returning = .5 * (local.Pressure - P0 + Rho * Sound * local.Velocity);
                readings[p].Add((time, incoming, returning));
                if (sampleIndex % Math.Max(1, n / 40) == 0)
                    traces.WriteLine(FormattableString.Invariant($"{axis},{mode},{scheme},{n},{cfl:R},{time:R},{xProbe[p]:R},{incoming:R},{returning:R}"));
            }
            sampleIndex++;
        }

        var incident = readings.Take(2).Select((r, i) => r.Where(p => Math.Abs(p.T * Sound - Center + xProbe[i]) < .13)
            .MaxBy(p => p.Incoming)).ToArray();
        double returnPlane = expansion ? junction : 0;
        var reflected = readings.Take(2).Select((r, i) => r.Where(p =>
                Math.Abs(p.T * Sound - (Center + xProbe[i] - 2 * returnPlane)) < .13)
            .MaxBy(p => Math.Abs(p.Returning))).ToArray();
        double refR = mode == "rigid" ? 1 : mode == "fixed_pressure" ? -1 : expansion ? -.6 : 0;
        double arrival = (Center + xProbe[0] - 2 * returnPlane) / Sound;
        double transmitted = expansion ? readings[2].Where(p => Math.Abs(p.T * Sound - Center + xProbe[2]) < .13)
            .Max(p => p.Incoming) / incident[0].Incoming : double.NaN;
        double dx = xProbe[1] - xProbe[0];
        double rSpeed = mode == "matched_legacy" ? double.NaN : dx / (reflected[1].T - reflected[0].T);
        var final = Integral();
        summary.WriteLine(string.Join(",", new object[] { axis, mode, scheme, n, cfl, incident[0].Incoming, refR,
            reflected[0].Returning / incident[0].Incoming, dx / (incident[0].T - incident[1].T), rSpeed,
            arrival, reflected[0].T, mode == "matched_legacy" ? double.NaN : reflected[0].T - arrival,
            (final.M - begin.M - massFlux) / begin.M, (final.E - begin.E - energyFlux) / begin.E,
            expansion ? .4 : double.NaN, transmitted }.Select(AuditRow.Cell)));
    }
}
