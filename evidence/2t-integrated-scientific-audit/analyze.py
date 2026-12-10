"""Summarize audit-results.csv: reproduction vs Codex, mesh/step convergence, X30 vs measured."""
import csv, json, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))

def g(r, k):
    try: return float(r.get(k) or "nan")
    except Exception: return float("nan")

rows = list(csv.DictReader(open(os.path.join(HERE, "audit-results.csv"))))
by = {r["case"]: r for r in rows}

print("=== Cartwright base mesh/step (reproduction) ===")
for case in sorted(c for c in by if c.startswith("cart-") and "mesh" not in c and "step" not in c):
    r = by[case]
    print(f"{case:28s} P={g(r,'p_shaft_w')/1000:6.2f} DR={g(r,'delivery_ratio'):.3f} TE={g(r,'trapping_efficiency'):.3f} "
          f"TEt={g(r,'trapping_per_transfer_delivery'):.3f} CE={g(r,'charging_efficiency'):.3f} SE={g(r,'scavenging_efficiency'):.3f} "
          f"fresh={g(r,'fresh_trapped_kg')*1e3:.1f}mg peakP={g(r,'peak_p_pa')/1e5:.1f}bar SR={r.get('trace_sr_max','')[:7]} "
          f"dispPk={g(r,'trace_disp_peak_kg')*1e3:.1f}mg bulkMin={g(r,'trace_bulk_min_kg')*1e3:.1f}mg mono={r.get('trace_disp_monotonic','')} "
          f"plateau={r.get('cda_plateau_fraction','')[:5]}")

print("\n=== Mesh refinement (L1 exh32/int8, L2 base, L3 exh128/int32) ===")
for base in ("cart-D-Historical", "cart-D-Scre", "cart-C-Scre"):
    for lvl, suf in (("L1", "-meshL1"), ("L2", ""), ("L3", "-meshL3")):
        r = by.get(base + suf)
        if r: print(f"{base+suf:28s} P={g(r,'p_shaft_w')/1000:7.3f} DR={g(r,'delivery_ratio'):.4f} TE={g(r,'trapping_efficiency'):.4f} fresh={g(r,'fresh_trapped_kg')*1e3:.2f}mg peakP={g(r,'peak_p_pa')/1e5:.2f}")

print("\n=== Step refinement D-Scre ===")
for case in ("cart-D-Scre", "cart-D-Scre-step0.25", "cart-D-Scre-step0.1"):
    r = by.get(case)
    if r: print(f"{case:28s} P={g(r,'p_shaft_w')/1000:7.3f} DR={g(r,'delivery_ratio'):.4f} TE={g(r,'trapping_efficiency'):.4f} fresh={g(r,'fresh_trapped_kg')*1e3:.2f}mg rejected={r.get('rejected_steps')}")

print("\n=== X30 vs measured (Energies 2023 digitized, x30-measured.csv) ===")
meas = {}
for r in csv.DictReader(open(os.path.join(ROOT, "evidence/real-engines/x30-measured.csv"))):
    meas[(r["engine"], int(r["rpm"]))] = float(r["bank_power_kw"])
for engine in ("Senior", "Junior"):
    print(f"-- {engine} --")
    for rpm in (8500, 10000, 11500, 12500, 13500):
        m = meas.get((engine, rpm))
        cells = []
        for prof in ("Historical", "Scre", "Yamaha6"):
            r = by.get(f"x30-{engine}-{rpm}-{prof}")
            cells.append(f"{prof[:4]}={g(r,'p_shaft_w')/1000:5.2f}({g(r,'p_shaft_w')/1000/m*100-100:+.0f}%)" if r and m else f"{prof[:4]}=  -  ")
        print(f" {rpm} meas={m if m else float('nan'):.2f}kW  " + "  ".join(cells))
