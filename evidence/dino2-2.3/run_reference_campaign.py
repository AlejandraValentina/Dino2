"""Run ideal scavenging-reference bounds on frozen X30 Senior/Junior cases.

The reference laws are numerical/physical limits, not X30 calibration. Outputs stay
under campaigns/reference-x30 and include every solver curve and transient trace.
"""
import csv
import json
import os
import subprocess
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(os.path.dirname(__file__), "campaigns", "reference-x30")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
SOURCES = {
    "Senior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json"),
    "Junior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Junior-trazado-fig9-sweep.json"),
}
MODELS = {
    "PerfectDisplacement": {"model": "PerfectDisplacement", "maximumSr": 2.0},
    "DisplacementThenMixing": {"model": "DisplacementThenMixing", "perfectDisplacementSr": 0.6, "maximumSr": 2.0},
}


def make_config(engine, rpm, model, half_step=False):
    with open(SOURCES[engine], encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": rpm, "end": rpm, "step": 1}
    current["scavengingReference"] = MODELS[model]
    if half_step:
        current.setdefault("numerics", {})["maximumStepDeg"] = current.get("numerics", {}).get("maximumStepDeg", 0.5) / 2
    label = f"{engine}-{rpm}-{model}" + ("-halfstep" if half_step else "")
    path = os.path.join(OUT, label + ".json")
    with open(path, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    return label, path


def run(job):
    label, config = job
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    result = subprocess.run([CLI, "--2t", config, curve, trace], capture_output=True,
                            text=True, encoding="utf-8", errors="replace", timeout=3600)
    row = {"case": label, "return_code": result.returncode, "diagnostic": result.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            rows = [r for r in csv.DictReader(line for line in stream if not line.startswith("#"))]
        if rows:
            for key in ("status", "pi_w", "p_shaft_w", "bmep_pa", "delivery_ratio", "trapping_efficiency",
                        "scavenging_efficiency", "charging_efficiency", "fresh_trapped_kg", "cycles",
                        "periodic_error", "mass_error_kg", "energy_error_j", "diagnostic"):
                if key in rows[0]:
                    row[key] = rows[0][key]
    print(row, flush=True)
    return row


def main():
    os.makedirs(OUT, exist_ok=True)
    jobs = []
    for engine in ("Senior", "Junior"):
        for rpm in (8500, 11500, 13500):
            for model in MODELS:
                jobs.append(make_config(engine, rpm, model))
    for engine in ("Senior", "Junior"):
        jobs.append(make_config(engine, 11500, "DisplacementThenMixing", half_step=True))
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows = list(pool.map(run, jobs))
    path = os.path.join(OUT, "results.csv")
    fields = sorted({key for row in rows for key in row})
    with open(path, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
    print("wrote", path)


if __name__ == "__main__":
    main()
