"""Check whether the Benson–Brandham 5000 rpm fixed point depends on scheme."""
import csv
import json
import os
import subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
OUT = os.path.join(HERE, "campaigns", "pareto-refinement")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
SOURCE = os.path.join(OUT, "DisplacementThenMixing-2x.dino2")


def main():
    with open(SOURCE, encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": 5000, "end": 5000, "step": 1}
    current["numerics"]["scheme"] = 0
    current["numerics"]["maximumCycles"] = 300
    config = os.path.join(OUT, "DisplacementThenMixing-5000rpm-2x-scheme0.dino2")
    curve = os.path.join(OUT, "DisplacementThenMixing-5000rpm-2x-scheme0-curve.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    proc = subprocess.run([CLI, "--2t", config, curve], capture_output=True, text=True,
                          encoding="utf-8", errors="replace", timeout=3600)
    row = {"return_code": proc.returncode, "stderr": proc.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            points = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if points:
            point = points[0]
            row.update({key: point.get(key, "") for key in
                        ("status", "cycles", "periodic_error", "diagnostic", "pi_w", "p_shaft_w",
                         "fresh_trapped_kg", "mass_error_kg", "energy_error_j", "accepted_steps_diagnostic")})
    path = os.path.join(OUT, "scheme-alternative.csv")
    with open(path, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(row))
        writer.writeheader(); writer.writerow(row)
    print(row)


if __name__ == "__main__":
    main()
