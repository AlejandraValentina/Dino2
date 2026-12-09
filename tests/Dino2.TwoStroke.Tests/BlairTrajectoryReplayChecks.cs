using System.Globalization;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

internal static class BlairTrajectoryReplayChecks
{
    private const double Afr = 12.77842460945;
    private const double BurnFraction = .96;
    private const double ReferenceFreshTemperatureK = 300;
    private const double BoreM = .054;
    private const double StrokeM = .054;
    private const double TargetAngleDeg = 180.2156;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed record Point(double[] X)
    {
        public double this[int i] => X[i];
    }

    public static void Run()
    {
        string repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
        string evidence = Path.Combine(repo, "evidence/blair1990-trajectory-validation");
        Directory.CreateDirectory(evidence);
        var summary = new List<string> { "rpm,profile,refinement,status,start_angle_deg,end_angle_deg,checkpoint_angle_deg,checkpoint_pressure_pa,reference_pressure_pa,checkpoint_pressure_relative_error,checkpoint_temperature_k,reference_temperature_k,checkpoint_temperature_relative_error,final_pressure_pa,final_reference_pressure_pa,final_pressure_relative_error,final_temperature_equivalent_k,final_reference_temperature_k,final_temperature_relative_error,max_pressure_reference_relative_error,max_temperature_reference_relative_error,final_temperature_displacement_k,final_temperature_mixing_k,final_scavenge_ratio,fresh_trapped_kg,residual_trapped_kg,scavenging_efficiency_mass,trapping_efficiency_mass,short_circuit_kg,short_circuit_requested_kg,short_circuit_unavailable_kg,transfer_reverse_kg,exhaust_return_kg,max_step_mass_relative,max_step_energy_relative,max_step_tracer_relative,whole_mass_relative,whole_energy_relative,whole_tracer_relative,species_relative_max,zone_work_sum_minus_piston_j,failure_angle_deg,failure" };
        var fresh = Extended(SpeciesThermodynamics.FreshMixture(Afr));
        var residual = RichBurnedMixture(Afr, BurnFraction);
        foreach (int rpm in new[] { 8500, 11500, 13500 })
        {
            string path = Path.Combine(evidence, $"x30-senior-{rpm}-replay-input.csv");
            Point[] points = ReadPoints(path);
            int start = Array.FindIndex(points, p => p[7] > 0);
            if (start < 0) throw new InvalidDataException($"No positive transfer start in {path}");
            int end = Array.FindLastIndex(points, p => p[1] <= 268.0);
            if (end <= start) throw new InvalidDataException($"No scavenging window in {path}");
            foreach (var (name, parameters) in new[]
            {
                ("SCRE", Blair1990Scavenging.Scre), ("YAM6", Blair1990Scavenging.Yamaha6)
            })
            foreach (int refinement in new[] { 1, 2, 4 })
            {
                string status = "BALANCED", failure = "";
                double failureAngle = double.NaN;
                var stateAndTotals = CreateInitial(points[start], parameters, fresh, residual);
                Blair1990ThermodynamicState state = stateAndTotals.State;
                double initialMass = state.Bank.Displacement.MassKg + state.Bank.Mixing.MassKg;
                double initialEnergy = state.Bank.Displacement.InternalEnergyJ + state.Bank.Mixing.InternalEnergyJ;
                double initialTracer = state.Bank.Displacement.FreshTracerKg + state.Bank.Mixing.FreshTracerKg;
                double massIn = 0, massOut = 0, energyIn = 0, energyOut = 0, tracerIn = 0, tracerOut = 0;
                double[] speciesIn = new double[SpeciesThermodynamics.ExtendedCount];
                double[] speciesOut = new double[SpeciesThermodynamics.ExtendedCount];
                double pistonWork = 0, zoneWork = 0;
                double grossFreshDelivered = 0, bypassMass = 0, bypassRequestedMass = 0, bypassUnavailableMass = 0;
                double transferReverseMass = 0, exhaustReturnMass = 0;
                double maxMassResidual = 0, maxEnergyResidual = 0, maxTracerResidual = 0;
                double checkpointPressure = double.NaN, checkpointReferencePressure = double.NaN;
                double checkpointTemperature = double.NaN, checkpointReferenceTemperature = double.NaN;
                double currentAngle = points[start][1];
                double maximumPressureReferenceError = 0, maximumTemperatureReferenceError = 0;
                var curvePath = Path.Combine(evidence, $"replay-{rpm}-{name}-ref{refinement}.csv");
                using var writer = new StreamWriter(curvePath, false, new System.Text.UTF8Encoding(false));
                writer.WriteLine("rpm,profile,refinement,angle_deg,time_s,volume_m3,pressure_pa,reference_pressure_pa,temperature_displacement_k,temperature_mixing_k,reference_temperature_k,temperature_energy_equivalent_k,mass_kg,fresh_tracer_kg,residual_mass_kg,se_mass,te_mass,sr,displacement_mass_kg,mixing_mass_kg,displacement_volume_m3,mixing_volume_m3,displacement_density_kg_m3,mixing_density_kg_m3,transfer_rate_kg_s,exhaust_rate_kg_s,bypass_requested_rate_kg_s,bypass_realized_rate_kg_s,bypass_requested_cumulative_kg,bypass_realized_cumulative_kg,bypass_unavailable_cumulative_kg,transfer_reverse_cumulative_kg,exhaust_return_cumulative_kg,mass_rel,energy_rel,tracer_rel,piston_work_j,displacement_pdv_j,mixing_pdv_j,p_closure_rel");
                WritePoint(writer, rpm, name, refinement, points[start], state, 0, 0, 0, 0,
                    grossFreshDelivered, bypassRequestedMass, bypassMass, bypassUnavailableMass,
                    transferReverseMass, exhaustReturnMass, null, null);
                try
                {
                    for (int i = start; i < end; i++)
                    {
                        double aAngle = points[i][1], bAngle = points[i + 1][1];
                        var cuts = Enumerable.Range(0, refinement + 1)
                            .Select(j => j / (double)refinement).ToList();
                        if (TargetAngleDeg > aAngle && TargetAngleDeg < bAngle)
                            cuts.Add((TargetAngleDeg - aAngle) / (bAngle - aAngle));
                        cuts = cuts.Distinct().Order().ToList();
                        for (int j = 0; j < cuts.Count - 1; j++)
                        {
                            double f0 = cuts[j], f1 = cuts[j + 1], fm = .5 * (f0 + f1);
                            Point mid = Interpolate(points[i], points[i + 1], fm);
                            Point next = Interpolate(points[i], points[i + 1], f1);
                            currentAngle = next[1];
                            double dt = (next[1] - Interpolate(points[i], points[i + 1], f0)[1]) / (6 * rpm);
                            double transfer = mid[7], exhaust = mid[8];
                            var snap = BlairThermodynamicBank.Snapshot(state.Bank);
                            double chargeMass = mid[11];
                            if (!(chargeMass > 0)) throw new InvalidOperationException("historical cylinder mass is not positive");
                            double historicalCylinderFreshShare = mid[10] / chargeMass;
                            double freshShare = transfer > 0 ? mid[14] : historicalCylinderFreshShare;
                            if (freshShare < 0 || freshShare > 1 || !double.IsFinite(freshShare))
                                throw new InvalidOperationException($"reconstructed transfer tracer fraction outside [0,1]: {freshShare:G8}");
                            double[] transferComposition = Blend(residual, fresh, freshShare);
                            double transferTemperature = mid[6];
                            var flows = new List<BlairBankFlow>(5);
                            double requestedBypassRate = 0, realizedBypassRate = 0;

                            if (transfer > 0)
                            {
                                double rIn = SpeciesThermodynamics.GasConstant(transferComposition);
                                double candidateSr = transfer * dt * rIn * transferTemperature /
                                    snap.PressurePa / state.ReferenceVolumeM3;
                                var plan = Blair1990Scavenging.PlanIncrement(parameters, state.ScavengeRatio,
                                    candidateSr);
                                requestedBypassRate = transfer * plan.ShortCircuitVolume / candidateSr;
                                realizedBypassRate = Math.Min(requestedBypassRate, Math.Max(exhaust, 0));
                                double storedRate = transfer - realizedBypassRate;
                                double displacementRate = storedRate * plan.DisplacementFraction;
                                double mixingRate = storedRate - displacementRate;
                                if (displacementRate > 0)
                                    flows.Add(new(displacementRate, null, BlairBankZoneId.Displacement,
                                        transferComposition, transferTemperature, freshShare,
                                        CountsTowardScavengeRatio: true));
                                if (mixingRate > 0)
                                    flows.Add(new(mixingRate, null, BlairBankZoneId.Mixing,
                                        transferComposition, transferTemperature, freshShare,
                                        CountsTowardScavengeRatio: true));
                                if (realizedBypassRate > 0)
                                    flows.Add(new(realizedBypassRate, null, null, transferComposition,
                                        transferTemperature, freshShare, CountsTowardScavengeRatio: true));
                                grossFreshDelivered += transfer * dt * freshShare;
                                bypassMass += realizedBypassRate * dt;
                                bypassRequestedMass += requestedBypassRate * dt;
                                bypassUnavailableMass += (requestedBypassRate - realizedBypassRate) * dt;
                            }
                            else if (transfer < 0)
                            {
                                BlairBankZoneId donor = state.Bank.Displacement.MassKg > 1e-14
                                    ? BlairBankZoneId.Displacement : BlairBankZoneId.Mixing;
                                flows.Add(new(-transfer, donor, null, CountsTowardScavengeRatio: true));
                                transferReverseMass += -transfer * dt;
                            }

                            if (exhaust > 0)
                            {
                                double zoneExhaust = exhaust - realizedBypassRate;
                                if (zoneExhaust > 0)
                                    flows.Add(new(zoneExhaust, BlairBankZoneId.Mixing, null));
                            }
                            else if (exhaust < 0)
                            {
                                // The trace has no exhaust-cell composition. Use the current
                                // cylinder-wide fresh marker share as an explicit return proxy.
                                double returnFreshShare = mid[15];
                                if (returnFreshShare < 0 || returnFreshShare > 1 || !double.IsFinite(returnFreshShare))
                                    throw new InvalidOperationException($"reconstructed exhaust-return tracer fraction outside [0,1]: {returnFreshShare:G8}");
                                double[] returnComposition = Blend(residual, fresh, returnFreshShare);
                                flows.Add(new(-exhaust, null, BlairBankZoneId.Mixing,
                                    returnComposition, mid[13], returnFreshShare));
                                exhaustReturnMass += -exhaust * dt;
                            }

                            double vBeforeD = snap.Displacement.VolumeM3, vBeforeM = snap.Mixing.VolumeM3;
                            var result = BlairThermodynamicBank.Advance(state.Bank, next[9], dt, flows,
                                maximumVolumeFractionPerSubstep: .01 / refinement,
                                maximumMassFractionPerSubstep: .02 / refinement);
                            state = state with
                            {
                                Bank = result.State,
                                ScavengeRatio = state.ScavengeRatio +
                                    result.Balance.SignedTransferEquivalentVolumeM3 / state.ReferenceVolumeM3,
                                CumulativeBypassEquivalentVolumeM3 = state.CumulativeBypassEquivalentVolumeM3 +
                                    realizedBypassRate * dt * SpeciesThermodynamics.GasConstant(transferComposition) * transferTemperature / snap.PressurePa,
                                CumulativeDisplacementEquivalentVolumeM3 = state.CumulativeDisplacementEquivalentVolumeM3,
                                CumulativeMixingInputEquivalentVolumeM3 = state.CumulativeMixingInputEquivalentVolumeM3,
                                CumulativeFreshExhaustEquivalentVolumeM3 = state.CumulativeFreshExhaustEquivalentVolumeM3
                            };
                            if (state.ScavengeRatio < 0)
                                throw new InvalidOperationException($"signed transfer progress became negative ({state.ScavengeRatio:G8})");
                            massIn += result.Balance.MassInKg; massOut += result.Balance.MassOutKg;
                            energyIn += result.Balance.EnergyInJ; energyOut += result.Balance.EnergyOutJ;
                            tracerIn += result.Balance.FreshTracerInKg; tracerOut += result.Balance.FreshTracerOutKg;
                            for (int k = 0; k < speciesIn.Length; k++)
                            {
                                speciesIn[k] += result.Balance.SpeciesInKg[k];
                                speciesOut[k] += result.Balance.SpeciesOutKg[k];
                            }
                            pistonWork += result.Balance.PistonWorkJ;
                            zoneWork += result.Balance.DisplacementPressureWorkJ + result.Balance.MixingPressureWorkJ;
                            maxMassResidual = Math.Max(maxMassResidual, result.Balance.MassRelativeResidual);
                            maxEnergyResidual = Math.Max(maxEnergyResidual, result.Balance.EnergyRelativeResidual);
                            maxTracerResidual = Math.Max(maxTracerResidual, result.Balance.FreshTracerRelativeResidual);
                            var finalSnap = result.Snapshot;
                            double[] stepSpecies = result.State.Displacement.SpeciesKg
                                .Select((m, k) => m + result.State.Mixing.SpeciesKg[k]).ToArray();
                            double stepEnergy = result.State.Displacement.InternalEnergyJ + result.State.Mixing.InternalEnergyJ;
                            double stepTemperature = SpeciesThermodynamics.Temperature(stepSpecies, stepEnergy);
                            maximumPressureReferenceError = Math.Max(maximumPressureReferenceError,
                                Math.Abs(finalSnap.PressurePa - next[3]) / next[3]);
                            maximumTemperatureReferenceError = Math.Max(maximumTemperatureReferenceError,
                                Math.Abs(stepTemperature - next[4]) / next[4]);
                            double closureRelative = Math.Abs(finalSnap.Displacement.VolumeM3 + finalSnap.Mixing.VolumeM3 - finalSnap.TotalVolumeM3) / finalSnap.TotalVolumeM3;
                            if (closureRelative > 2e-12 || !(finalSnap.PressurePa > 0) ||
                                result.State.Displacement.SpeciesKg.Any(x => x < 0) || result.State.Mixing.SpeciesKg.Any(x => x < 0))
                                throw new InvalidOperationException("volume closure, pressure or inventory positivity failed");
                            WritePoint(writer, rpm, name, refinement, next, state,
                                transfer, exhaust, requestedBypassRate, realizedBypassRate,
                                grossFreshDelivered, bypassRequestedMass, bypassMass, bypassUnavailableMass,
                                transferReverseMass, exhaustReturnMass,
                                result.Balance, closureRelative);
                            if (Math.Abs(next[1] - TargetAngleDeg) < 1e-9)
                            {
                                checkpointPressure = finalSnap.PressurePa;
                                checkpointReferencePressure = next[3];
                                checkpointTemperature = stepTemperature;
                                checkpointReferenceTemperature = next[4];
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    status = "FAIL"; failure = ex.GetType().Name + ": " + ex.Message;
                    failureAngle = currentAngle;
                }

                double finalMass = state.Bank.Displacement.MassKg + state.Bank.Mixing.MassKg;
                double finalEnergy = state.Bank.Displacement.InternalEnergyJ + state.Bank.Mixing.InternalEnergyJ;
                double finalTracer = state.Bank.Displacement.FreshTracerKg + state.Bank.Mixing.FreshTracerKg;
                double wholeMassRel = Math.Abs(finalMass - initialMass - (massIn - massOut)) / Math.Max(initialMass, massIn + massOut);
                double wholeEnergyRel = Math.Abs(finalEnergy - initialEnergy - (energyIn - energyOut - pistonWork)) /
                    Math.Max(Math.Abs(initialEnergy), energyIn + energyOut + Math.Abs(pistonWork));
                double wholeTracerRel = Math.Abs(finalTracer - initialTracer - (tracerIn - tracerOut)) /
                    Math.Max(initialTracer, tracerIn + tracerOut);
                double speciesRel = 0;
                for (int k = 0; k < speciesIn.Length; k++)
                {
                    double m0 = stateAndTotals.InitialSpecies[k];
                    double mf = state.Bank.Displacement.SpeciesKg[k] + state.Bank.Mixing.SpeciesKg[k];
                    double speciesScale = Math.Max(m0, speciesIn[k] + speciesOut[k]);
                    double speciesResidual = Math.Abs(mf - m0 - (speciesIn[k] - speciesOut[k]));
                    if (speciesScale > 0) speciesRel = Math.Max(speciesRel, speciesResidual / speciesScale);
                    else if (speciesResidual > 0) speciesRel = double.PositiveInfinity;
                }
                var final = BlairThermodynamicBank.Snapshot(state.Bank);
                double[] finalSpecies = state.Bank.Displacement.SpeciesKg
                    .Select((m, k) => m + state.Bank.Mixing.SpeciesKg[k]).ToArray();
                double finalTemperature = SpeciesThermodynamics.Temperature(finalSpecies, finalEnergy);
                Point finalReference = points[end];
                double checkpointPressureError = Math.Abs(checkpointPressure - checkpointReferencePressure) / checkpointReferencePressure;
                double checkpointTemperatureError = Math.Abs(checkpointTemperature - checkpointReferenceTemperature) / checkpointReferenceTemperature;
                double finalPressureError = Math.Abs(final.PressurePa - finalReference[3]) / finalReference[3];
                double finalTemperatureError = Math.Abs(finalTemperature - finalReference[4]) / finalReference[4];
                double freshTrapped = state.Bank.Displacement.FreshTracerKg + state.Bank.Mixing.FreshTracerKg;
                double etaSc = finalMass > 0 ? freshTrapped / finalMass : double.NaN;
                double etaTr = grossFreshDelivered > 0 ? freshTrapped / grossFreshDelivered : double.NaN;
                summary.Add(string.Join(',', new object[] { rpm, name, refinement, status,
                    points[start][1], points[end][1], TargetAngleDeg, checkpointPressure, checkpointReferencePressure,
                    checkpointPressureError, checkpointTemperature, checkpointReferenceTemperature,
                    checkpointTemperatureError, final.PressurePa, finalReference[3], finalPressureError,
                    finalTemperature, finalReference[4], finalTemperatureError,
                    maximumPressureReferenceError, maximumTemperatureReferenceError,
                    final.Displacement.TemperatureK, final.Mixing.TemperatureK, state.ScavengeRatio,
                    freshTrapped, finalMass-freshTrapped, etaSc, etaTr, bypassMass,
                    bypassRequestedMass, bypassUnavailableMass,
                    transferReverseMass, exhaustReturnMass, maxMassResidual, maxEnergyResidual, maxTracerResidual,
                    wholeMassRel, wholeEnergyRel, wholeTracerRel, speciesRel, zoneWork-pistonWork,
                    failureAngle, Quote(failure) }));
                Console.WriteLine($"TRAJECTORY,{rpm},{name},ref={refinement},{status},angle={points[start][1]:F3}-{points[end][1]:F3},sr={state.ScavengeRatio:F5},p={final.PressurePa:F0},Teq={finalTemperature:F1},errM={wholeMassRel:E2},errU={wholeEnergyRel:E2},errF={wholeTracerRel:E2},error={failure}");
            }
        }
        File.WriteAllLines(Path.Combine(evidence, "replay-summary.csv"), summary, new System.Text.UTF8Encoding(false));
        if (!summary.Skip(1).All(x => x.Contains(",BALANCED,"))) throw new InvalidOperationException("One or more historical replay cases failed.");
    }

    private static (Blair1990ThermodynamicState State, double[] InitialSpecies) CreateInitial(
        Point p, Blair1990Scavenging.Parameters parameters, double[] fresh, double[] residual)
    {
        double mass = p[11], freshMass = p[10], tracerFraction = freshMass / mass;
        double[] composition = Blend(residual, fresh, tracerFraction);
        double[] species = composition.Select(x => x * mass).ToArray();
        var empty = new BlairBankZone(new double[SpeciesThermodynamics.ExtendedCount], 0, 0);
        var mixing = new BlairBankZone(species, SpeciesThermodynamics.Energy(species, p[4]), freshMass);
        var bank = BlairThermodynamicBank.Create(empty, mixing, p[9]);
        double swept = Math.PI * BoreM * BoreM / 4 * StrokeM;
        return (Blair1990ThermodynamicModel.Start(bank, parameters, ReferenceFreshTemperatureK, swept), species);
    }

    private static double[] RichBurnedMixture(double afr, double burnedFraction)
    {
        double[] fresh = Extended(SpeciesThermodynamics.FreshMixture(afr));
        double oxygenPerFuel = Math.Min(12.5, fresh[1] / SpeciesThermodynamics.MolecularWeight(1) /
            (fresh[0] / SpeciesThermodynamics.MolecularWeight(0)));
        double deficit = 25 - 2 * oxygenPerFuel;
        double co = Math.Min(8, deficit), h2 = deficit - co;
        double mwFuel = SpeciesThermodynamics.MolecularWeight(0);
        double[] delta = [
            -1,
            -oxygenPerFuel * SpeciesThermodynamics.MolecularWeight(1) / mwFuel,
            0,
            (8 - co) * SpeciesThermodynamics.MolecularWeight(3) / mwFuel,
            (9 - h2) * SpeciesThermodynamics.MolecularWeight(4) / mwFuel,
            co * SpeciesThermodynamics.MolecularWeight(5) / mwFuel,
            h2 * SpeciesThermodynamics.MolecularWeight(6) / mwFuel
        ];
        double fuelMass = fresh[0];
        for (int i = 0; i < fresh.Length; i++) fresh[i] += fuelMass * burnedFraction * delta[i];
        if (fresh.Any(x => x < 0) || Math.Abs(fresh.Sum() - 1) > 1e-12)
            throw new InvalidOperationException("rich burned residual reconstruction is not a valid composition");
        return fresh;
    }

    private static double[] Extended(double[] x) => [.. x, 0, 0];
    private static double[] Blend(double[] residual, double[] fresh, double freshShare) =>
        residual.Select((x, i) => (1 - freshShare) * x + freshShare * fresh[i]).ToArray();

    private static Point[] ReadPoints(string path)
    {
        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2) throw new InvalidDataException($"empty replay data: {path}");
        string[] header = lines[0].Split(',');
        string[] names = ["rpm", "angle_from_tdc_deg", "time_from_trace_start_s", "p_cylinder_pa",
            "t_cylinder_k", "p_crankcase_pa", "t_crankcase_k", "transfer_kg_s", "exhaust_out_kg_s",
            "v_cylinder_m3", "fresh_cylinder_kg", "total_cylinder_kg", "fresh_exhaust_out_kg_s",
            "exhaust_first_cell_t_k", "transfer_fresh_fraction", "exhaust_return_fresh_fraction"];
        int[] columns = names.Select(n => Array.IndexOf(header, n)).ToArray();
        if (columns.Any(i => i < 0)) throw new InvalidDataException("replay trace schema lacks required columns");
        return lines.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x)).Select(line =>
        {
            string[] cells = line.Split(',');
            return new Point(columns.Select(i => string.IsNullOrWhiteSpace(cells[i])
                ? double.NaN : double.Parse(cells[i], Inv)).ToArray());
        }).ToArray();
    }

    private static Point Interpolate(Point a, Point b, double f) =>
        new(a.X.Select((x, i) => x + f * (b.X[i] - x)).ToArray());

    private static void WritePoint(StreamWriter w, int rpm, string profile, int refinement,
        Point input, Blair1990ThermodynamicState state, double transfer, double exhaust,
        double bypassRequested, double bypassRealized, double grossFreshDelivered,
        double bypassRequestedCumulative, double bypassCumulative, double bypassUnavailable,
        double transferReverse, double exhaustReturn,
        BlairBankBalance? balance, double? closure)
    {
        var s = BlairThermodynamicBank.Snapshot(state.Bank);
        double mass = state.Bank.Displacement.MassKg + state.Bank.Mixing.MassKg;
        double fresh = state.Bank.Displacement.FreshTracerKg + state.Bank.Mixing.FreshTracerKg;
        double[] combinedSpecies = state.Bank.Displacement.SpeciesKg
            .Select((m, k) => m + state.Bank.Mixing.SpeciesKg[k]).ToArray();
        double combinedEnergy = state.Bank.Displacement.InternalEnergyJ + state.Bank.Mixing.InternalEnergyJ;
        double equivalentTemperature = SpeciesThermodynamics.Temperature(combinedSpecies, combinedEnergy);
        double te = grossFreshDelivered > 0 ? fresh / grossFreshDelivered : double.NaN;
        w.WriteLine(string.Join(',', new object[] { rpm, profile, refinement, input[1], input[2],
            s.TotalVolumeM3, s.PressurePa, input[3], s.Displacement.TemperatureK, s.Mixing.TemperatureK,
            input[4], equivalentTemperature, mass, fresh, mass-fresh, mass > 0 ? fresh/mass : double.NaN, te,
            state.ScavengeRatio, state.Bank.Displacement.MassKg, state.Bank.Mixing.MassKg,
            s.Displacement.VolumeM3, s.Mixing.VolumeM3, s.Displacement.DensityKgPerM3,
            s.Mixing.DensityKgPerM3, transfer, exhaust, bypassRequested, bypassRealized,
            bypassRequestedCumulative, bypassCumulative, bypassUnavailable, transferReverse, exhaustReturn,
            balance?.MassRelativeResidual ?? 0, balance?.EnergyRelativeResidual ?? 0,
            balance?.FreshTracerRelativeResidual ?? 0, balance?.PistonWorkJ ?? 0,
            balance?.DisplacementPressureWorkJ ?? 0, balance?.MixingPressureWorkJ ?? 0,
            closure ?? 0 }));
    }

    private static string Quote(string x) => "\"" + x.Replace("\"", "\"\"") + "\"";
}
