"""Isolate the nonperiodic X30 Senior 11500 rpm Benson-Brandham case."""
import csv
import json
import os
import subprocess

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(HERE, "campaigns", "x30-ablation", "senior-11500-refinement")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
SOURCE = os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json")
VARIANTS = {
    "cycles300": {"maximumCycles": 300},
    "halfstep-cycles300": {"maximumCycles": 300, "maximumStepDeg": 0.325},
    "doublemesh-cycles300": {"maximumCycles": 300, "expansionCells": 64},
}


def main():
    os.makedirs(OUT, exist_ok=True)
    results = []
    for label, changes in VARIANTS.items():
        with open(SOURCE, encoding="utf-8-sig") as stream:
            data = json.load(stream)
        current = data["project"]["current"]
        current["speeds"] = {"start": 11500, "end": 11500, "step": 1}
        current["scavengingReference"] = {
            "model": "DisplacementThenMixing", "perfectDisplacementSr": 0.6, "maximumSr": 2.0
        }
        numerics = current.setdefault("numerics", {})
        numerics["maximumCycles"] = changes["maximumCycles"]
        if "maximumStepDeg" in changes:
            numerics["maximumStepDeg"] = changes["maximumStepDeg"]
        if "expansionCells" in changes:
            current["expansion"]["cells"] = changes["expansionCells"]
        project = os.path.join(OUT, label + ".dino2")
        curve = os.path.join(OUT, label + "-curve.csv")
        trace = os.path.join(OUT, label + "-trace.csv")
        with open(project, "w", encoding="utf-8") as stream:
            json.dump(data, stream, indent=2)
        proc = subprocess.run([CLI, "--2t", project, curve, trace], capture_output=True,
                              text=True, encoding="utf-8", errors="replace", timeout=7200)
        for suffix, content in (("stdout", proc.stdout), ("stderr", proc.stderr), ("exitcode", str(proc.returncode))):
            with open(os.path.join(OUT, label + "." + suffix + ".txt"), "w", encoding="utf-8") as stream:
                stream.write(content)
        row = {"case": label, "return_code": proc.returncode, "diagnostic": proc.stderr.strip()}
        if os.path.isfile(curve):
            with open(curve, encoding="utf-8-sig", errors="replace") as stream:
                points = list(csv.DictReader(line for line in stream if not line.startswith("#")))
            if points:
                for field in ("status", "p_shaft_w", "fresh_trapped_kg", "cycles", "periodic_error",
                              "energy_error_j", "mass_error_kg", "diagnostic"):
                    row[field] = points[0].get(field, "")
        results.append(row)
        print(row, flush=True)
    with open(os.path.join(OUT, "results.csv"), "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(results[0]))
        writer.writeheader()
        writer.writerows(results)


if __name__ == "__main__":
    main()
