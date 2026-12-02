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

    public static bool IsSpecialized(string observable) => IsSpecies(observable) || IsBranch(observable);

    public static void Validate(PhysicalObservation observation, string route)
    {
        if (observation.AngleDeg is null || observation.Route != route || observation.SensorResponse is null ||
            route.StartsWith("multi-", StringComparison.Ordinal) != (observation.Cylinder is not null))
            throw new ArgumentException($"{observation.Id}: physical trace channels require a route, angle, sensor model and network cylinder where applicable.");
        observation.SensorResponse.Validate();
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
