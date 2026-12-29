"""Revalidate selected 220 mm Pareto designs using Dino2 2.4 at 1x/2x/4x angular resolution."""
import csv
import json
import os
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
OUT = os.path.join(ROOT, "evidence", "dino2-2.4", "campaigns", "pareto-refinement")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
BASE = os.path.join(ROOT, "examples", "2t-125cc.json")
MODELS = {
    "PerfectDisplacement": {"model": "PerfectDisplacement", "maximumSr": 2.0},
    "DisplacementThenMixing": {"model": "DisplacementThenMixing", "perfectDisplacementSr": 0.6, "maximumSr": 2.0},
}


def run(job):
    model, scale = job
    with open(BASE, encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["scavengingReference"] = MODELS[model]
    current["numerics"]["exterior"] = 1
    current["numerics"]["maximumStepDeg"] /= scale
    current["numerics"]["maximumCycles"] = 300
    current["expansion"]["stingerM"] = 0.22
    label = f"{model}-{scale}x"
    os.makedirs(OUT, exist_ok=True)
    config = os.path.join(OUT, label + ".dino2")
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    p = subprocess.run([CLI, "--2t", config, curve, trace], capture_output=True,
                       text=True, encoding="utf-8", errors="replace", timeout=7200)
    row = {"case": label, "return_code": p.returncode, "stderr": p.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            rows = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if rows:
            row["status"] = "periodic" if all(item["status"] == "periodic" for item in rows) else "partial"
            row["nonperiodic_rpm"] = ",".join(item["rpm"] for item in rows if item["status"] != "periodic")
            row["rpm_results"] = json.dumps([
                {key: item.get(key, "") for key in ("rpm", "status", "pi_w", "fresh_trapped_kg", "periodic_error", "diagnostic")}
                for item in rows], ensure_ascii=False, separators=(",", ":"))
    print(row, flush=True)
    return row


def summarize_existing():
    rows = []
    for model in MODELS:
        for scale in (1, 2, 4):
            label = f"{model}-{scale}x"
            curve = os.path.join(OUT, label + "-curve.csv")
            if not os.path.exists(curve):
                continue
            with open(curve, encoding="utf-8-sig", errors="replace") as stream:
                rpm_rows = list(csv.DictReader(line for line in stream if not line.startswith("#")))
            rows.append({
                "case": label,
                "return_code": "0" if all(item["status"] == "periodic" for item in rpm_rows) else "1",
                "status": "periodic" if all(item["status"] == "periodic" for item in rpm_rows) else "partial",
                "nonperiodic_rpm": ",".join(item["rpm"] for item in rpm_rows if item["status"] != "periodic"),
                "rpm_results": json.dumps([
                    {key: item.get(key, "") for key in ("rpm", "status", "pi_w", "fresh_trapped_kg", "periodic_error", "diagnostic")}
                    for item in rpm_rows], ensure_ascii=False, separators=(",", ":")),
            })
    with open(os.path.join(OUT, "results.csv"), "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=sorted({key for row in rows for key in row}))
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__" and "--summarize-only" in sys.argv:
    summarize_existing()
elif __name__ == "__main__":
    jobs = [(model, scale) for model in MODELS for scale in (1, 2, 4)]
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows = list(pool.map(run, jobs))
    with open(os.path.join(OUT, "results.csv"), "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=sorted({key for row in rows for key in row}))
        writer.writeheader()
        writer.writerows(rows)
