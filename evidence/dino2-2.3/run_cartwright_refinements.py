"""Retest Cartwright dynamic-reed integration with smaller steps and both schemes."""
import csv
import json
import os
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
OUT = os.path.join(HERE, "campaigns", "cartwright-refinements")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
sys.path.insert(0, os.path.join(ROOT, "evidence", "2t-physical-domain-discharge-development"))
from build_cartwright import build


def run(job):
    variant, scheme = job
    data = build(variant)
    current = data["project"]["current"]
    current["numerics"].update({"maximumStepDeg": 0.25, "courant": 0.22, "scheme": scheme})
    label = f"{variant}-step025-courant022-scheme{scheme}"
    os.makedirs(OUT, exist_ok=True)
    config = os.path.join(OUT, label + ".json")
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    result = subprocess.run([CLI, "--2t", config, curve, trace], capture_output=True,
                            text=True, encoding="utf-8", errors="replace", timeout=3600)
    row = {"case": label, "return_code": result.returncode, "stderr": result.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            rows = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if rows:
            row.update({key: rows[0].get(key, "") for key in
                        ("status", "cycles", "periodic_error", "diagnostic", "pi_w", "p_shaft_w", "mass_error_kg", "energy_error_j")})
    print(row, flush=True)
    return row


if __name__ == "__main__":
    jobs = [(variant, scheme) for variant in (sys.argv[1:] or ["E", "F"]) for scheme in (0, 1)]
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows = list(pool.map(run, jobs))
    with open(os.path.join(OUT, "results.csv"), "w", encoding="utf-8", newline="") as stream:
        fields = sorted({key for row in rows for key in row})
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
