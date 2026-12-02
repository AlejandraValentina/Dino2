using System.Globalization;
using Dino2.Core.Thermochemistry;
using Dino2.Core.TwoStroke;

namespace Dino2.Core.Calibration;

public static class PhysicalTraceObservations
{
    public static bool IsSpecies(string observable) =>
        observable is "cylinder_o2_mole_fraction" or "cylinder_co2_mole_fraction" or "cylinder_co_mole_fraction";

    public static bool IsBranch(string observable) =>
        observable is "transfer_branch_pressure_pa" or "transfer_branch_mass_flow_kg_s" or
            "transfer_branch_fresh_flow_kg_s" or "transfer_branch_wall_mean_temperature_k";

    public static bool IsDuctWall(string observable) =>
        observable is "intake_duct_wall_temperature_k" or "exhaust_expansion_wall_temperature_k";

    public static bool IsCycleLedger(string observable) =>
        observable is "reed_cycle_seat_impulse_ns" or "reed_cycle_stop_impulse_ns" or
            "reed_cycle_impact_loss_j" or "local_duct_cycle_heat_j";

    public static bool IsSpecialized(string observable) => IsSpecies(observable) || IsBranch(observable) ||
        IsDuctWall(observable) || IsCycleLedger(observable);

    public static void Validate(PhysicalObservation observation, string route)
    {
        if (IsCycleLedger(observation.Observable))
        {
            string component = observation.Observable == "local_duct_cycle_heat_j" ? "local-ducts" : "reed";
            if (!route.Contains("two-stroke", StringComparison.Ordinal) || observation.Route != route ||
                route.StartsWith("multi-", StringComparison.Ordinal) != (observation.Cylinder is not null) ||
                observation.Component != component || observation.Plane != "component-cycle-ledger" ||
                observation.OperatorId != "cycle-ledger-v1" || observation.Reduction != "complete-cycle-integral" ||
                observation.AngleDeg is not null || observation.PositionM is not null || observation.SensorResponse is not null)
                throw new ArgumentException($"{observation.Id}: this integral requires a full-cycle 2T component ledger and explicit local cylinder in a network.");
            return;
        }
        if (observation.AngleDeg is null || observation.Route != route || observation.SensorResponse is null ||
            route.StartsWith("multi-", StringComparison.Ordinal) != (observation.Cylinder is not null))
            throw new ArgumentException($"{observation.Id}: physical trace channels require a route, angle, sensor model and network cylinder where applicable.");
        observation.SensorResponse.Validate();
        if (IsDuctWall(observation.Observable))
        {
            string component = observation.Observable == "intake_duct_wall_temperature_k" ? "intake-duct" : "exhaust-expansion";
            if (!route.Contains("two-stroke", StringComparison.Ordinal) || observation.Component != component ||
                observation.Plane != "duct-wall-axial-average" || observation.PositionM is not null ||
                observation.OperatorId != "duct-wall-temperature-v1")
                throw new ArgumentException($"{observation.Id}: expected the mean wall temperature of the specified local 2T duct.");
            return;
        }
        if (IsSpecies(observation.Observable))
        {
            if (observation.Plane != "cylinder-bulk" || observation.Component != "cylinder" || observation.PositionM is not null ||
                observation.OperatorId != "bulk-wet-mole-fraction-v1")
                throw new ArgumentException($"{observation.Id}: chemical trace requires a wet bulk cylinder fraction.");
            return;
        }

        if (!route.Contains("two-stroke", StringComparison.Ordinal) || observation.Component != "transfer" ||
            !int.TryParse(observation.Branch, NumberStyles.None, CultureInfo.InvariantCulture, out int branch) || branch <= 0)
            throw new ArgumentException($"{observation.Id}: this transfer operator requires a one-based 2T branch.");
        bool wall = observation.Observable == "transfer_branch_wall_mean_temperature_k";
        if (wall ? observation.Plane != "transfer-wall-axial-average" || observation.Face != "wall" ||
            observation.PositionM is not null || observation.OperatorId != "transfer-wall-temperature-v1" :
            observation.Plane != "transfer-duct-interface" || observation.Face is not ("crankcase" or "cylinder") ||
            observation.PositionM is not 0 || observation.OperatorId != "transfer-interface-v1")
            throw new ArgumentException($"{observation.Id}: incompatible transfer face, plane or instrument.");
        if (observation.Observable is "transfer_branch_mass_flow_kg_s" or "transfer_branch_fresh_flow_kg_s" &&
            observation.Direction is not ("forward" or "reverse"))
            throw new ArgumentException($"{observation.Id}: transfer flux requires an explicit positive direction.");
    }

    public static double CycleLedger(string observable, TwoStrokeBalance balance, bool dynamicReed)
    {
        if (observable == "local_duct_cycle_heat_j") return balance.DuctWallHeatJ;
        if (!dynamicReed)
            throw new CalibrationEvaluationException("ObservableUnavailable", "A static reed has no dynamic impact ledger.");
        return observable switch
        {
            "reed_cycle_seat_impulse_ns" => balance.ReedSeatImpulseNs,
            "reed_cycle_stop_impulse_ns" => balance.ReedStopImpulseNs,
            "reed_cycle_impact_loss_j" => balance.ReedImpactDissipationJ,
            _ => throw new ArgumentException($"Unknown ledger: {observable}.")
        };
    }

    public static double Species(string observable, SpeciesMasses? measurement)
    {
        if (measurement is not { } masses || !(masses.Sum > 0)) return double.NaN;
        int index = observable switch { "cylinder_o2_mole_fraction" => 1, "cylinder_co2_mole_fraction" => 3, _ => 5 };
        double[] species = masses.ToArray(extended: true);
        for (int i = 0; i < species.Length; i++) species[i] /= SpeciesThermodynamics.MolecularWeight(i);
        return species[index] / species.Sum();
    }

    public static double Branch(PhysicalObservation observation, TwoStrokeSample sample)
    {
        int index = int.Parse(observation.Branch!, CultureInfo.InvariantCulture) - 1;
        if (sample.TransferBranches is not { } branches || index >= branches.Count) return double.NaN;
        var state = branches[index];
        bool left = observation.Face == "crankcase";
        int sign = observation.Direction == "reverse" ? -1 : 1;
        return observation.Observable switch
        {
            "transfer_branch_pressure_pa" => left ? state.CrankcaseFacePressurePa : state.CylinderFacePressurePa,
            "transfer_branch_mass_flow_kg_s" => sign * (left ? state.CrankcaseMassKgPerS : state.CylinderMassKgPerS),
            "transfer_branch_fresh_flow_kg_s" => sign * (left ? state.CrankcaseFreshKgPerS : state.CylinderFreshKgPerS),
            "transfer_branch_wall_mean_temperature_k" => state.MeanWallTemperatureK ?? double.NaN,
            _ => double.NaN
        };
    }
}
