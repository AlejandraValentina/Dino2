"""Probe spatial resolution and cycle convergence for two retained hard cases."""
import csv
import json
import os
import subprocess
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
OUT = os.path.join(HERE, "campaigns", "nonperiodic-refinements")
JOBS = [
    ("Cartwright-E", 32), ("Cartwright-E", 64), ("Cartwright-E", 128),
    ("Pareto-BB-5000", 32), ("Pareto-BB-5000", 64), ("Pareto-BB-5000", 128),
]


def source(case):
    if case == "Cartwright-E":
        return os.path.join(HERE, "campaigns", "cartwright-refinements", "E-step025-courant022-scheme1.json"), 11740
    return os.path.join(HERE, "campaigns", "pareto-refinement", "DisplacementThenMixing-1x.dino2"), 5000


def run(job):
    case, cells = job
    config_source, rpm = source(case)
    with open(config_source, encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": rpm, "end": rpm, "step": 1}
    current["numerics"]["maximumCycles"] = 300 if case == "Cartwright-E" else 50
    if case == "Cartwright-E":
        current["expansion"]["cells"] = cells
        current["numerics"]["maximumStepDeg"] = 0.25
        current["numerics"]["courant"] = 0.22
        current["numerics"]["scheme"] = 1
    else:
        current["intakeDuct"]["cells"] = round(cells * 12 / 32)
        current["expansion"]["cells"] = cells
        current["numerics"]["maximumStepDeg"] = 0.65
        current["numerics"]["courant"] = 0.44
    label = f"{case}-cells{cells}"
    config = os.path.join(OUT, label + ".dino2")
    curve = os.path.join(OUT, label + "-curve.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    proc = subprocess.run([CLI, "--2t", config, curve], capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=7200)
    row = {"case": label, "mesh_cells": cells, "return_code": proc.returncode,
           "stderr": proc.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            points = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if points:
            point = points[0]
            row.update({key: point.get(key, "") for key in
                        ("status", "cycles", "periodic_error", "diagnostic", "pi_w", "p_shaft_w",
                         "fresh_trapped_kg", "mass_error_kg", "energy_error_j", "accepted_steps_diagnostic")})
    print(row, flush=True)
    return row


def main():
    os.makedirs(OUT, exist_ok=True)
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = list(pool.map(run, JOBS))
    path = os.path.join(OUT, "results.csv")
    with open(path, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=sorted({key for row in results for key in row}))
        writer.writeheader(); writer.writerows(results)
    print("wrote", path)


if __name__ == "__main__":
    main()
