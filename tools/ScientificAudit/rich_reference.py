"""Cantera UV comparison on the original restricted equilibrium audit states."""
import argparse
import csv
from pathlib import Path

import cantera as ct
import numpy as np


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("source", type=Path)
parser.add_argument("output", type=Path)
parser.add_argument("--dilution", type=Path, help="Save independent UV reference with frozen stoichiometric residual")
args = parser.parse_args()
data = {species.name: species for species in ct.Species.list_from_file("nasa_gas.yaml")}
fuel = "C8H18,isooctane"
products = ["O2", "N2", "CO2", "H2O", "CO", "H2"]


def phase(names):
    return ct.Solution(thermo="ideal-gas", species=[data[name] for name in names])


reactants = phase([fuel, *products])
restricted = phase(products)
expanded = phase([*products, "OH", "O", "H", "NO"])


def feasible_products(amounts):
    n_fuel, n_oxygen, n_nitrogen, carbon_dioxide, water, co_before, h2_before = amounts
    # Allocate newly formed partial products to hydrogen first, then carbon.
    deficit = max(0, 25 * n_fuel - 2 * n_oxygen)
    h2 = min(9 * n_fuel, deficit)
    co = deficit - h2
    return dict(zip(products, (max(0, n_oxygen - 12.5 * n_fuel), n_nitrogen,
                               carbon_dioxide + 8 * n_fuel - co, water + 9 * n_fuel - h2,
                               co_before + co, h2_before + h2)))


def solve_uv(reference, seed, seed_temperature, energy, density):
    reference.TDX = seed_temperature, density, seed
    reference.UV = energy, 1 / density
    reference.equilibrate("UV", solver="element_potential", rtol=1e-10)


with args.source.open(encoding="utf-8-sig") as source, args.output.open("w", newline="", encoding="utf-8") as output:
    writer = csv.writer(output)
    writer.writerow(("phi", "initial_T_K", "initial_Pa", "dino_T_K", "restricted_T_K", "extended_T_K", "delta_restricted_K",
                     "extended_minus_restricted_K", "relative_pressure_error", "co_kg_kg", "h2_kg_kg", "o2_kg_kg",
                     "limited_net_chemical_enthalpy_MJ_kg", "remaining_CO_H2_LHV_MJ_kg", "cantera_version"))
    for row in csv.DictReader(source):
        phi, t, p = (float(row[key]) for key in ("phi", "initial_t_k", "initial_p_pa"))
        reactants.set_equivalence_ratio(phi, fuel, "O2:21,N2:79")
        reactants.TP = t, p
        energy, density = reactants.int_energy_mass, reactants.density
        seed = feasible_products(reactants.Y / reactants.molecular_weights)
        for reference in (restricted, expanded):
            solve_uv(reference, seed, float(row["seed_t_k"]), energy, density)
        dt = float(row["equilibrium_t_k"]) - restricted.T
        dp = float(row["equilibrium_p_pa"]) / restricted.P - 1
        y = [restricted[name].Y[0] for name in ("CO", "H2", "O2")]
        dino_y = [float(row[name]) for name in ("co_kg", "h2_kg", "o2_kg")]
        if abs(dt) > .005 or abs(dp) > 1e-6 or max(np.abs(np.array(y) - dino_y)) > 1e-7:
            raise ValueError(f"Restricted UV comparison differs at {phi}, {t}, {p}: {dt}, {dp}, {y}, {dino_y}")
        reactants.TP = 298.15, 101325
        h_reactants = reactants.enthalpy_mass
        equilibrium_t, expanded_t = restricted.T, expanded.T
        restricted.TP = 298.15, 101325
        hs = dict(zip(products, restricted.standard_enthalpies_RT * ct.gas_constant * restricted.T))
        lhv_co = (hs["CO"] + .5 * hs["O2"] - hs["CO2"]) / restricted["CO"].molecular_weights[0]
        lhv_h2 = (hs["H2"] + .5 * hs["O2"] - hs["H2O"]) / restricted["H2"].molecular_weights[0]
        writer.writerow((phi, t, p, float(row["equilibrium_t_k"]), equilibrium_t, expanded_t, dt,
                         expanded_t - equilibrium_t, dp, *y, (h_reactants - restricted.enthalpy_mass) / 1e6,
                         (y[0] * lhv_co + y[1] * lhv_h2) / 1e6, ct.__version__))

if args.dilution:
    reactants.TPX = 650, 2e6, {"CO2": 8, "H2O": 9, "N2": 12.5 * 79 / 21}
    residual = reactants.Y.copy()
    with args.dilution.open("w", newline="", encoding="utf-8") as output:
        writer = csv.writer(output)
        writer.writerow(("phi_fresh", "residual_kg_kg", "initial_T_K", "initial_Pa", "T_UV_K", "p_UV_Pa",
                         "CO_kg_kg", "H2_kg_kg", "entropy_change_J_kg_K", "chemical_enthalpy_MJ_kg",
                         "temperature_change_from_fresh_K"))
        for phi in (.9, 1.0, 1.15, 1.30):
            reactants.set_equivalence_ratio(phi, fuel, "O2:21,N2:79")
            fresh = reactants.Y.copy()
            undiluted_t = None
            for fraction in (0, .1, .2, .3):
                reactants.TPY = 650, 2e6, (1 - fraction) * fresh + fraction * residual
                seed = feasible_products(reactants.Y / reactants.molecular_weights)
                initial_entropy = reactants.entropy_mass
                solve_uv(restricted, seed, 2200, reactants.int_energy_mass, reactants.density)
                final_t, final_p = restricted.T, restricted.P
                if undiluted_t is None:
                    undiluted_t = final_t
                entropy = restricted.entropy_mass - initial_entropy
                if entropy <= 0:
                    raise ValueError("Expected positive entropy generation in the reacting vessel")
                reactants.TP = restricted.TP = 298.15, 101325
                enthalpy = (reactants.enthalpy_mass - restricted.enthalpy_mass) / 1e6
                writer.writerow((phi, fraction, 650, 2e6, final_t, final_p, restricted["CO"].Y[0], restricted["H2"].Y[0],
                                 entropy, enthalpy, final_t - undiluted_t))
