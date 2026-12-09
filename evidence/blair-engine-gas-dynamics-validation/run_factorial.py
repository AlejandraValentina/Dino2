"""X30 Senior factorial: duct-wall friction (DuctWall) x exhaust mouth model.

Base: historical fig9-traced configuration (homogeneous scavenging,
freshExtractionRatio=1, legacy friction) — only the factor under study
changes. Wall temperature null => adiabatic wall (friction source only,
no heat-transfer change). 'null' wall = historic inviscid duct.

Runs the Dino2 CLI per (variant, rpm), parses curva.csv metrics and
angle-trace (cylinder/exhaust-face pressure extrema), appends to results.csv.
Usage: python run_factorial.py [subset ...]   subsets: A1 A2 A3 B BX
"""
import copy, csv, json, os, subprocess, sys, tempfile, time

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
BASE = os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json")
OUT = os.path.join(HERE, "results.csv")
TMP = tempfile.mkdtemp(prefix="x30fact-")

def wall(um):
    return None if um == 0 else {"roughnessM": um * 1e-6, "temperatureK": None}

def build(rpm, exhaust_um=0, intake_um=0, mouth="reservoir"):
    d = json.load(open(BASE))
    c = d["project"]["current"]
    c["speeds"] = {"start": rpm, "end": rpm, "step": 500}
    c["expansion"]["wall"] = wall(exhaust_um)
    c["intakeDuct"]["wall"] = wall(intake_um)
    num = c["numerics"]
    num.pop("exhaustRadialMouth", None); num.pop("radiatingExhaust", None); num.pop("radiationFlanged", None)
    if mouth == "radial":
        num["exhaustRadialMouth"] = {"cells": 12, "farRadiusRatio": 8,
                                      "endCorrectionRatio": 0.6133, "matchMonopole": False, "secondOrder": True}
    elif mouth == "radiating":
        num["radiatingExhaust"] = True
    return d

def trace_metrics(path):
    rows = []
    for r in csv.DictReader(open(path, encoding="utf-8", errors="replace")):
        try:
            float(r["angle_from_tdc_deg"]); float(r["p_cylinder_pa"])
        except Exception:
            continue
        rows.append(r)
    def ang(r): return float(r["angle_from_tdc_deg"])
    pc = [(float(r["p_cylinder_pa"]), ang(r)) for r in rows]
    pe = [(float(r["exhaust_face_pressure_pa"]), ang(r)) for r in rows if r["exhaust_face_pressure_pa"]]
    pk = max(pc); 
    late = [(p, a) for p, a in pe if 240 <= a <= 360]
    ret = max(late) if late else (float("nan"), float("nan"))
    dip = min(pe) if pe else (float("nan"), float("nan"))
    return dict(peak_p_cyl_kpa=pk[0] / 1000, peak_p_cyl_angle=pk[1],
                exh_face_max_late_kpa=ret[0] / 1000, exh_face_max_late_angle=ret[1],
                exh_face_min_kpa=dip[0] / 1000, exh_face_min_angle=dip[1])

def run_one(label, rpm, **kw):
    cfg = os.path.join(TMP, "cfg.json")
    json.dump(build(rpm, **kw), open(cfg, "w"), indent=1)
    curva = os.path.join(TMP, "curva.csv"); traza = os.path.join(TMP, "traza.csv"); pres = os.path.join(TMP, "pres.csv")
    t0 = time.time()
    p = subprocess.run([CLI, "--2t", cfg, curva, traza, pres], capture_output=True, text=True, timeout=1800)
    el = round(time.time() - t0, 1)
    row = dict(variant=label, rpm=rpm, exhaust_um=kw.get("exhaust_um", 0), intake_um=kw.get("intake_um", 0),
               mouth=kw.get("mouth", "reservoir"), elapsed_s=el, cli_rc=p.returncode,
               stderr=(p.stderr or "")[-300:].replace("\n", " "))
    if os.path.exists(curva):
        lines = [l for l in open(curva, encoding="utf-8", errors="replace") if not l.startswith("#")]
        if len(lines) >= 2:
            r = list(csv.DictReader(lines))[0]
            keep = ["status", "pi_w", "p_shaft_w", "bmep_pa", "imep_pa", "bsfc_g_kwh", "delivery_ratio",
                    "trapping_efficiency", "scavenging_efficiency", "charging_efficiency",
                    "fresh_delivered_kg", "fresh_trapped_kg", "fresh_exhaust_out_kg", "fresh_exhaust_return_kg",
                    "residual_kg", "peak_p_pa", "periodic_error", "mass_error_kg", "energy_error_j", "cycles"]
            for k in keep: row[k] = r.get(k, "")
            tp = os.path.join(TMP, f"traza.{rpm}.csv")
            if os.path.exists(tp): row.update(trace_metrics(tp))
    print(row, flush=True)
    return row

def main():
    subsets = sys.argv[1:] or ["A1", "A2", "A3", "B", "BX"]
    rows = []
    if os.path.exists(OUT):
        rows = list(csv.DictReader(open(OUT)))
    done = {(r["variant"], r["rpm"]) for r in rows}
    def go(label, rpm, **kw):
        if (label, str(rpm)) in done: return
        rows.append(run_one(label, rpm, **kw))
        fields = list(rows[0].keys())
        with open(OUT, "w", newline="") as f:
            w = csv.DictWriter(f, fieldnames=fields); w.writeheader(); w.writerows(rows)
    if "A1" in subsets:
        for um in (0, 2, 10, 20, 50):
            for rpm in (8500, 11500, 13500): go(f"A1-exh{um}", rpm, exhaust_um=um)
    if "A2" in subsets:
        for um in (20, 50):
            for rpm in (8500, 11500, 13500): go(f"A2-int{um}", rpm, intake_um=um)
    if "A3" in subsets:
        for rpm in (8500, 11500, 13500): go("A3-both20", rpm, exhaust_um=20, intake_um=20)
    if "B" in subsets:
        for mouth in ("radial", "radiating"):
            for rpm in (8500, 11500, 13500): go(f"B-{mouth}", rpm, mouth=mouth)
    if "BX" in subsets:
        for rpm in (8500, 11500, 13500): go("BX-radial-exh20", rpm, exhaust_um=20, mouth="radial")
    print("wrote", OUT, len(rows), "rows")

if __name__ == "__main__":
    main()
