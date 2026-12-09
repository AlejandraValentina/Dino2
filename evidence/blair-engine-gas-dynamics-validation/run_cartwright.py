"""Frozen Cartwright 11740 prediction + labelled sensitivities.

Base variant is PREDICTED FIRST with parameters from the ficha only
(domain caps documented there); sensitivities afterwards are diagnostics,
never fitted to Figs.5.28-5.33. Outputs cartwright-results.csv and keeps
per-variant curve/trace files.
Usage: python run_cartwright.py [variant ...]
"""
import csv, json, math, os, subprocess, sys
sys.path.insert(0, os.path.dirname(__file__))
from build_cartwright import build

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
OUTDIR = os.path.join(HERE, "runs"); os.makedirs(OUTDIR, exist_ok=True)

MEAS = dict(power_kw=26.0, bmep_bar=10.4, DR=1.13, TE=0.68, CE=0.77)  # digitised Figs.5.28/5.29 @11740

def run(variant):
    cfg = os.path.join(OUTDIR, f"cartwright-{variant}.json")
    json.dump(build(variant), open(cfg, "w"), indent=2)
    curva = os.path.join(OUTDIR, f"cartwright-{variant}-curva.csv")
    traza = os.path.join(OUTDIR, f"cartwright-{variant}-traza.csv")
    pres = os.path.join(OUTDIR, f"cartwright-{variant}-presion.csv")
    p = subprocess.run([CLI, "--2t", cfg, curva, traza, pres], capture_output=True, text=True, timeout=3600)
    row = dict(variant=variant, rc=p.returncode)
    if os.path.exists(curva):
        lines = [l for l in open(curva, encoding="utf-8", errors="replace") if not l.startswith("#")]
        if len(lines) >= 2:
            r = list(csv.DictReader(lines))[0]
            for k in ["status", "pi_w", "p_shaft_w", "bmep_pa", "bsfc_g_kwh", "delivery_ratio",
                      "trapping_efficiency", "scavenging_efficiency", "charging_efficiency",
                      "fresh_trapped_kg", "peak_p_pa", "peak_t_k", "periodic_error", "cycles"]:
                row[k] = r.get(k, "")
            if r.get("p_shaft_w"):
                row["err_power_pct"] = 100 * (float(r["p_shaft_w"]) / 1000 - MEAS["power_kw"]) / MEAS["power_kw"]
                row["err_bmep_pct"] = 100 * (float(r["bmep_pa"]) / 1e5 - MEAS["bmep_bar"]) / MEAS["bmep_bar"]
                row["err_DR_pct"] = 100 * (float(r["delivery_ratio"]) - MEAS["DR"]) / MEAS["DR"]
                row["err_TE_pct"] = 100 * (float(r["trapping_efficiency"]) - MEAS["TE"]) / MEAS["TE"]
                row["err_CE_pct"] = 100 * (float(r["charging_efficiency"]) - MEAS["CE"]) / MEAS["CE"]
    print(row, flush=True)
    return row

def _num(x):
    try: return float(x)
    except Exception: return None

def compare_traces(variant):
    """RMSE vs digitised measured knots.

    Cylinder: traza angles run 81..441 deg (EVO-based); digitised ATDC
    angles map a -> a if a>=81 else a+360.
    Exhaust: Fig.5.32 transducer is 100 mm from the port plane; use the
    pressure-map row nearest 0.1 m (cell centre 109.6 mm for 64 cells)
    — NOT the port-face pressure.
    """
    import glob
    tp = (glob.glob(os.path.join(OUTDIR, f"cartwright-{variant}-traza*.csv")) or [None])[0]
    pp = os.path.join(OUTDIR, f"cartwright-{variant}-presion.csv")
    if not tp or not os.path.exists(pp): return {}
    cyl = []
    for r in csv.DictReader(open(tp, encoding="utf-8", errors="replace")):
        a, p = _num(r.get("angle_from_tdc_deg")), _num(r.get("p_cylinder_pa"))
        if a is not None and p is not None: cyl.append((a, p))
    prows = [r for r in csv.DictReader(open(pp, encoding="utf-8", errors="replace")) if _num(r.get("distance_from_exhaust_port_m")) is not None]
    dists = sorted(set(float(r["distance_from_exhaust_port_m"]) for r in prows))
    d100 = min(dists, key=lambda d: abs(d - 0.1))
    exh = [(float(r["angle_from_tdc_deg"]), float(r["pressure_pa"])) for r in prows if float(r["distance_from_exhaust_port_m"]) == d100]
    def interp_series(series, angle):
        for (a0, p0), (a1, p1) in zip(series, series[1:]):
            if a0 <= angle <= a1:
                f = 0 if a1 == a0 else (angle - a0) / (a1 - a0)
                return p0 + f * (p1 - p0)
        return float("nan")
    dig = list(csv.DictReader(open(os.path.join(HERE, "cartwright-digitized.csv"))))
    out = {"exhaust_plane_distance_m": d100}
    for q in ["fig532_exhaust_at_transducer_100mm", "fig533_cylinder_expansion_measured", "fig533_cylinder_compression_measured"]:
        errs = []
        for d in dig:
            if d["quantity"] != q: continue
            a = float(d["angle_deg_atdc"])
            if q.startswith("fig532"):
                sim = interp_series(exh, a if a >= 81 else a + 360) / 101325.0
            else:
                sim = interp_series(cyl, a if a >= 81 else a + 360) / 1e5
            if sim == sim: errs.append(sim - float(d["value"]))
        if errs:
            out[q + "_rmse"] = round(math.sqrt(sum(e * e for e in errs) / len(errs)), 4)
            out[q + "_bias"] = round(sum(errs) / len(errs), 4)
            out[q + "_n"] = len(errs)
    return out

if __name__ == "__main__":
    variants = sys.argv[1:] or ["base"]
    rows = []
    for v in variants:
        r = run(v); r.update(compare_traces(v)); rows.append(r)
    path = os.path.join(HERE, "cartwright-results.csv")
    old = list(csv.DictReader(open(path))) if os.path.exists(path) else []
    old = [r for r in old if r["variant"] not in variants]
    fields = sorted({k for r in old + rows for k in r})
    with open(path, "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields); w.writeheader(); w.writerows(old + rows)
    print("wrote", path)
