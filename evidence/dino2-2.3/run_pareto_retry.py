"""Give the nonperiodic 5000 rpm Benson–Brandham refinement more cycles."""
import csv
import json
import os
import subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
OUT = os.path.join(HERE, "campaigns", "pareto-refinement")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")

for scale in (2, 4):
    source = os.path.join(OUT, f"DisplacementThenMixing-{scale}x.dino2")
    with open(source, encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": 5000, "end": 5000, "step": 1}
    current["numerics"]["maximumCycles"] = 1000
    label = f"DisplacementThenMixing-5000rpm-{scale}x-max1000"
    config = os.path.join(OUT, label + ".dino2")
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    result = subprocess.run([CLI, "--2t", config, curve, trace], capture_output=True,
                            text=True, encoding="utf-8", errors="replace", timeout=7200)
    with open(curve, encoding="utf-8-sig", errors="replace") as stream:
        rows = list(csv.DictReader(line for line in stream if not line.startswith("#")))
    print(label, "rc=", result.returncode,
          [(row["status"], row["diagnostic"], row["periodic_error"], row["pi_w"]) for row in rows], flush=True)
