"""X30 contrast after the physical-domain changes (see INFORME.md).

Senior/Junior fig9 configurations at 8500/11500/13500 rpm (single-point runs from the
sweep files), plus Senior@11500 with (a) the diffuser split into two segments on the
identical linear profile and (b) doubled expansion cells. Cartwright Cd maps and
segmented A2 geometry are NOT applied to the X30: its own geometry and scalar Cd stay.
Usage: python run_x30.py
"""
import csv, json, os, subprocess
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
OUT = os.path.join(HERE, "runs"); os.makedirs(OUT, exist_ok=True)
SRC = {
    "Senior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json"),
    "Junior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Junior-trazado-fig9-sweep.json"),
}

def make(engine, rpm, tag, mutate=None):
    d = json.load(open(SRC[engine]))
    c = d["project"]["current"]
    c["speeds"] = {"start": rpm, "end": rpm, "step": 500}
    if mutate: mutate(c)
    cfg = os.path.join(OUT, f"x30-{tag}.json")
    json.dump(d, open(cfg, "w"), indent=2)
    return cfg

def split_diffuser(c):
    e = c["expansion"]
    mid = 0.5 * (e["inletDiameterM"] + e["bellyDiameterM"])
    half = e["diffuserM"] / 2
    e["diffuserSegments"] = [{"lengthM": half, "endDiameterM": mid},
                             {"lengthM": half, "endDiameterM": e["bellyDiameterM"]}]

def mesh64(c):
    c["expansion"]["cells"] = 64

JOBS = []
for rpm in (8500, 11500, 13500):
    JOBS.append((f"Senior-{rpm}", make("Senior", rpm, f"senior-{rpm}")))
    JOBS.append((f"Junior-{rpm}", make("Junior", rpm, f"junior-{rpm}")))
JOBS.append(("Senior-11500-segmented", make("Senior", 11500, "senior-11500-segmented", split_diffuser)))
JOBS.append(("Senior-11500-mesh64", make("Senior", 11500, "senior-11500-mesh64", mesh64)))

def run(job):
    label, cfg = job
    curva = os.path.join(OUT, f"x30-{label}-curva.csv")
    traza = os.path.join(OUT, f"x30-{label}-traza.csv")
    p = subprocess.run([CLI, "--2t", cfg, curva, traza], capture_output=True, text=True, timeout=3600)
    row = {"case": label, "rc": p.returncode}
    if os.path.exists(curva):
        lines = [l for l in open(curva, encoding="utf-8", errors="replace") if not l.startswith("#")]
        if len(lines) >= 2:
            r = list(csv.DictReader(lines))[0]
            for k in ["status", "pi_w", "p_shaft_w", "bmep_pa", "delivery_ratio", "trapping_efficiency",
                      "charging_efficiency", "fresh_trapped_kg", "periodic_error", "cycles",
                      "mass_error_kg", "energy_error_j"]:
                row[k] = r.get(k, "")
            row["diagnostic"] = r.get("diagnostic", "")
    print(row, flush=True)
    return row

if __name__ == "__main__":
    with ThreadPoolExecutor(max_workers=4) as pool:
        rows = list(pool.map(run, JOBS))
    path = os.path.join(HERE, "x30-results.csv")
    fields = sorted({k for r in rows for k in r})
    with open(path, "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields); w.writeheader(); w.writerows(rows)
    print("wrote", path)
