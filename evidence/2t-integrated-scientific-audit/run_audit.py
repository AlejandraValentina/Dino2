"""Independent audit campaign: Cartwright C/D x {Historical,Scre,Yamaha6} with mesh/step
refinement, and X30 Senior/Junior x profiles at 8500/10000/11500/12500/13500 rpm.
Nothing is fitted; profiles are applied as-is. Outputs runs/<case>.* and audit-results.csv.
Usage: python run_audit.py [cartwright|x30|all]
"""
import csv, json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
OUT = os.path.join(HERE, "runs"); os.makedirs(OUT, exist_ok=True)
sys.path.insert(0, os.path.join(ROOT, "evidence", "2t-physical-domain-discharge-development"))
from build_cartwright import build as cartwright_build  # noqa: E402

def cartwright(variant, profile):
    d = cartwright_build(variant)
    if profile != "Historical":
        d["project"]["current"]["blair1990Scavenging"] = profile
    return d

def x30(engine, rpm, profile):
    src = os.path.join(ROOT, "evidence", "real-engines", "configurations", f"X30-{engine}-trazado-fig9-sweep.json")
    d = json.load(open(src))
    c = d["project"]["current"]
    c["speeds"] = {"start": rpm, "end": rpm, "step": 500}
    if profile != "Historical":
        c["blair1990Scavenging"] = profile
    return d

def mesh(c, intake_cells, exhaust_cells):
    c["intakeDuct"]["cells"] = intake_cells
    c["expansion"]["cells"] = exhaust_cells

JOBS = []  # (label, project, mutate)
for variant in ("C", "D"):
    for profile in ("Historical", "Scre", "Yamaha6"):
        JOBS.append((f"cart-{variant}-{profile}", cartwright(variant, profile), None))
        if variant == "D" and profile in ("Historical", "Scre"):
            JOBS.append((f"cart-D-{profile}-meshL1", cartwright(variant, profile),
                         lambda c: mesh(c, 8, 32)))
            JOBS.append((f"cart-D-{profile}-meshL3", cartwright(variant, profile),
                         lambda c: mesh(c, 32, 128)))
        if variant == "C" and profile == "Scre":
            JOBS.append((f"cart-C-{profile}-meshL1", cartwright(variant, profile),
                         lambda c: mesh(c, 8, 32)))
            JOBS.append((f"cart-C-{profile}-meshL3", cartwright(variant, profile),
                         lambda c: mesh(c, 32, 128)))
for step in (0.25, 0.1):
    JOBS.append((f"cart-D-Scre-step{step}", cartwright("D", "Scre"),
                 lambda c, s=step: c["numerics"].update(maximumStepDeg=s)))
for engine in ("Senior", "Junior"):
    for rpm in (8500, 11500, 13500):
        for profile in ("Historical", "Scre", "Yamaha6"):
            JOBS.append((f"x30-{engine}-{rpm}-{profile}", x30(engine, rpm, profile), None))
    for rpm in (10000, 12500):
        for profile in ("Historical", "Scre", "Yamaha6"):
            if engine == "Senior":
                JOBS.append((f"x30-{engine}-{rpm}-{profile}", x30(engine, rpm, profile), None))

FIELDS = ("status", "diagnostic", "pi_w", "p_shaft_w", "bmep_pa", "imep_pa", "bsfc_g_kwh",
          "delivery_ratio", "trapping_efficiency", "scavenging_efficiency", "charging_efficiency",
          "fresh_delivered_kg", "fresh_transfer_return_kg", "fresh_exhaust_return_kg",
          "fresh_exhaust_out_kg", "fresh_trapped_kg", "trapping_per_transfer_delivery",
          "fresh_accounting_residual_kg", "peak_p_pa", "peak_t_k", "periodic_error", "cycles",
          "steps", "rejected_steps", "mass_error_kg", "energy_error_j", "fresh_marker_error_kg",
          "work_cylinder_j", "work_crankcase_j", "wall_heat_j", "fuel_supplied_kg", "fuel_burned_kg",
          "net_fresh_exhaust_kg", "residual_kg")

def run(job):
    label, project, mutate = job
    if mutate: mutate(project["project"]["current"])
    cfg = os.path.join(OUT, f"{label}.json")
    json.dump(project, open(cfg, "w"), indent=2)
    curva = os.path.join(OUT, f"{label}-curva.csv")
    traza = os.path.join(OUT, f"{label}-traza.csv")
    pres = os.path.join(OUT, f"{label}-presion.csv")
    p = subprocess.run([CLI, "--2t", cfg, curva, traza, pres], capture_output=True, text=True, timeout=3600)
    row = {"case": label, "rc": p.returncode}
    if os.path.exists(curva):
        lines = [l for l in open(curva, encoding="utf-8", errors="replace") if not l.startswith("#")]
        if len(lines) >= 2:
            r = list(csv.DictReader(lines))[0]
            for k in FIELDS: row[k] = r.get(k, "")
            row["curva_extra"] = json.dumps({k: r.get(k, "") for k in r if k not in FIELDS and k not in ("model", "rpm", "numerical_revision")})
    # trace-derived diagnostics: SR end value, displacement peak, bulk minimum, plateau share
    tp = traza
    if os.path.exists(tp):
        rows = [r for r in csv.DictReader(open(tp, encoding="utf-8", errors="replace")) if r.get("angle_from_tdc_deg")]
        def f(r, k):
            try: return float(r.get(k) or "nan")
            except Exception: return float("nan")
        srs = [f(r, "blair_sr") for r in rows if r.get("blair_sr")]
        disp = [f(r, "blair_displacement_mass_kg") for r in rows if r.get("blair_displacement_mass_kg")]
        bulk = [f(r, "total_cylinder_kg") - f(r, "blair_displacement_mass_kg") for r in rows if r.get("blair_displacement_mass_kg")]
        bypass = [f(r, "blair_bypass_kg_s") for r in rows if r.get("blair_bypass_kg_s")]
        if srs:
            row["trace_sr_max"] = max(srs)
            row["trace_disp_peak_kg"] = max(disp) if disp else ""
            row["trace_bulk_min_kg"] = min(bulk) if bulk else ""
            row["trace_disp_monotonic"] = all(disp[i + 1] >= disp[i] - 1e-12 for i in range(len(disp) - 1)) if disp else ""
            row["trace_bypass_peak_kg_s"] = max(bypass) if bypass else ""
        mapped = [r for r in rows if r.get("exhaust_map_cd") not in (None, "", "null")]
        if mapped:
            row["cda_plateau_fraction"] = sum(float(r.get("exhaust_map_out_of_domain_samples") or 0) > 0 for r in mapped) / len(mapped)
            cds = [float(r["exhaust_map_cd"]) for r in mapped]
            row["cda_mean"] = sum(cds) / len(cds)
    print(label, row.get("status"), row.get("p_shaft_w"), flush=True)
    return row

if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else "all"
    jobs = [j for j in JOBS if mode == "all" or (mode == "cartwright" and j[0].startswith("cart-")) or (mode == "x30" and j[0].startswith("x30-"))]
    with ThreadPoolExecutor(max_workers=6) as pool:
        rows = list(pool.map(run, jobs))
    path = os.path.join(HERE, "audit-results.csv")
    old = list(csv.DictReader(open(path))) if os.path.exists(path) and mode != "all" else []
    old = [r for r in old if r["case"] not in {r2["case"] for r2 in rows}]
    fields = sorted({k for r in old + rows for k in r})
    with open(path, "w", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=fields); w.writeheader(); w.writerows(old + rows)
    print("wrote", path, len(rows), "runs")
