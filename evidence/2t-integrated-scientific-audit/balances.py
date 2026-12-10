"""Independent fresh-species balance closure from curva accumulators (not solver internals):
net fresh in (transfer delivered - returned + exhaust return - exhaust out) must equal
fresh species consumed by combustion (fuel + oxygen burned; N2 is inert in the reaction
ratios) plus change in fresh inventory (zero at the periodic boundary by construction of
the exported accumulators, verified as residual)."""
import csv, json, os

HERE = os.path.dirname(__file__)
audit = {r["case"]: r for r in csv.DictReader(open(os.path.join(HERE, "audit-results.csv")))}

def ev(r, k):
    try: return float(r.get(k))
    except Exception: return float("nan")

def extra(r, k):
    v = r.get(k)
    if v not in (None, ""):
        try: return float(v)
        except Exception: pass
    try: return float(json.loads(r.get("curva_extra") or "{}").get(k))
    except Exception: return float("nan")

# O2 consumed per unit fuel burned (stoichiometric, partial oxidation seed may leave CO/H2:
# oxygen consumed = fuel_burned * (oxygenPerFuel/fuelMoles) * MW_O2/MW_fuel; bounded by stoich 3.50 kg/kg)
C8H18 = 8 * 12.011 + 18 * 1.008
O2_PER_FUEL_STOICH = 12.5 * 31.998 / C8H18
print(f"{'case':34s} {'netIn-exhOut mg':>16s} {'trap mg':>8s} {'ledgerResid ug':>15s} {'burnedFreshUB mg':>17s}")
for case in sorted(audit):
    if "mesh" in case or "step" in case or "cd09" in case or "cd11" in case: continue
    r = audit[case]
    dele = ev(r, "fresh_delivered_kg"); tret = ev(r, "fresh_transfer_return_kg")
    eret = ev(r, "fresh_exhaust_return_kg"); eout = ev(r, "fresh_exhaust_out_kg")
    fb = extra(r, "fuel_burned_kg")
    net = dele - tret + eret - eout
    trap = ev(r, "fresh_trapped_kg")
    burned_fresh_ub = fb * (1 + O2_PER_FUEL_STOICH)  # fuel + stoichiometric oxygen (upper bound)
    print(f"{case:34s} {net*1e6:16.2f} {trap*1e6:8.1f} {(net-trap)*1e9:+15.3f} {burned_fresh_ub*1e6:17.2f}")
