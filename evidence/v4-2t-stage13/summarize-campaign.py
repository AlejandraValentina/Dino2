import csv
from pathlib import Path

root = Path(__file__).resolve().parent


def row_for(path):
    with path.open(newline="", encoding="utf-8-sig") as f:
        return next(csv.DictReader(line for line in f if not line.startswith("#")))


def number(row, name):
    return float(row[name].replace(",", "."))


def result(path, label):
    r = row_for(path)
    friction_j = sum(number(r, k) for k in (
        "mechanical_constant_j", "mechanical_pressure_j", "mechanical_linear_j", "mechanical_quadratic_j"))
    return {
        "case": label,
        "rpm": r["rpm"],
        "status": r["status"],
        "fresh_air_delivered_estimate_kg": number(r, "fresh_delivered_kg") - number(r, "fuel_admitted_kg"),
        "fresh_delivered_kg": r["fresh_delivered_kg"],
        "fresh_transfer_return_kg": r["fresh_transfer_return_kg"],
        "fresh_exhaust_out_kg": r["fresh_exhaust_out_kg"],
        "fresh_exhaust_return_kg": r["fresh_exhaust_return_kg"],
        "fresh_trapped_kg": r["fresh_trapped_kg"],
        "fuel_supplied_kg": r["fuel_supplied_kg"],
        "fuel_burned_kg": r["fuel_burned_kg"],
        "admitted_fuel_energy_j": r["admitted_fuel_energy_j"],
        "seed_chemical_release_j": r["seed_chemical_release_j"],
        "frozen_chemical_release_j": r["frozen_chemical_release_j"],
        "chemical_inventory_change_j": r["chemical_inventory_change_j"],
        "wall_heat_j": r["wall_heat_j"],
        "exhaust_port_sensible_net_j": r["exhaust_port_sensible_net_j"],
        "intake_sensible_net_j": r["intake_sensible_net_j"],
        "tail_sensible_net_j": r["tail_sensible_net_j"],
        "work_cylinder_j": r["work_cylinder_j"],
        "work_crankcase_j": r["work_crankcase_j"],
        "mechanical_friction_total_j": friction_j,
        "shaft_power_w": r["p_shaft_w"],
        "shaft_torque_nm": r["t_shaft_nm"],
        "imep_pa": r["imep_pa"],
        "bmep_pa": r["bmep_pa"],
        "fmep_derived_pa": number(r, "imep_pa") - number(r, "bmep_pa"),
        "bsfc_g_kwh": r["bsfc_g_kwh"],
        "delivery_ratio": r["delivery_ratio"],
        "trapping_efficiency": r["trapping_efficiency"],
        "scavenging_efficiency": r["scavenging_efficiency"],
        "charging_efficiency": r["charging_efficiency"],
        "peak_pressure_pa": r["peak_p_pa"],
        "peak_temperature_k": r["peak_t_k"],
        "cycles": r["cycles"],
        "periodic_error": r["periodic_error"],
        "mass_error_kg": r["mass_error_kg"],
        "energy_error_j": r["energy_error_j"],
        "sensible_closure_j": r["sensible_closure_j"],
        "radiated_acoustic_energy_j": r["radiated_acoustic_energy_j"],
        "source_class": "simulated; configuration assumptions; no V4 measurement uncertainty",
    }


base = root / "reproduction"
rows = [
    result(base / "V4-mono-reservoir.csv", "reservoir_reference"),
    result(base / "V4-mono-5T-jet.csv", "five_transfer_jet_reference"),
]
with (root / "balance-summary.csv").open("w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=rows[0].keys())
    writer.writeheader()
    writer.writerows(rows)

geo = root / "geometry" / "geometric-sensitivity-summary.csv"
with geo.open(newline="", encoding="utf-8-sig") as f:
    cases = list(csv.DictReader(f))
uncertainty = []
for case in cases:
    uncertainty.append({
        "factor": case["case"], "simulated_power_kw": case["power_kW"].replace(",", "."),
        "simulated_torque_nm": case["torque_Nm"].replace(",", "."), "simulated_trapped_fresh_mg": case["trapped_mg"].replace(",", "."),
        "periodic_error": case["periodic"].replace(",", "."), "experimental_uncertainty": "unknown; no matching V4 bench measurement",
        "interpretation": "one-factor conditional sensitivity; not a confidence interval or validated physical range",
    })
uncertainty.extend([
    {"factor": "transfer_length_40_to_100mm", "simulated_power_kw": "22.637-26.580", "simulated_torque_nm": "15.441-18.130", "simulated_trapped_fresh_mg": "113.45-129.53", "periodic_error": "all periodic", "experimental_uncertainty": "unknown; geometry is assumed", "interpretation": "conditional model sensitivity, not statistical uncertainty"},
    {"factor": "spatial_temporal_radial_refinement", "simulated_power_kw": "not estimable", "simulated_torque_nm": "not estimable", "simulated_trapped_fresh_mg": "not estimable", "periodic_error": "not periodic for second-order refined cases", "experimental_uncertainty": "not applicable", "interpretation": "no converged refinement envelope; numerical uncertainty unresolved"},
    {"factor": "V4 experimental repeatability", "simulated_power_kw": "not available", "simulated_torque_nm": "not available", "simulated_trapped_fresh_mg": "not available", "periodic_error": "not available", "experimental_uncertainty": "unknown", "interpretation": "no independent V4 raw session/trace supplied or recovered"},
])
with (root / "uncertainty-matrix.csv").open("w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=uncertainty[0].keys())
    writer.writeheader()
    writer.writerows(uncertainty)
print("balance-summary.csv; uncertainty-matrix.csv")
