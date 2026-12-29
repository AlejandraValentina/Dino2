"""Re-run frozen X30 Senior/Junior points with the 2.4 MUSCL area source.

Each job preserves the original geometry and operating point. Outputs and process
stdout/stderr/return codes are stored below this 2.4 evidence directory.
"""
import csv
import json
import os
import subprocess
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(HERE, "campaigns", "x30-ablation")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
SOURCES = {
    "Senior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json"),
    "Junior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Junior-trazado-fig9-sweep.json"),
}
MODELS = {
    "Legacy": None,
    "PerfectDisplacement": {"model": "PerfectDisplacement", "maximumSr": 2.0},
    "DisplacementThenMixing": {"model": "DisplacementThenMixing", "perfectDisplacementSr": 0.6, "maximumSr": 2.0},
}
FIELDS = ("status", "pi_w", "p_shaft_w", "bmep_pa", "delivery_ratio", "trapping_efficiency",
          "scavenging_efficiency", "charging_efficiency", "fresh_trapped_kg", "cycles",
          "periodic_error", "mass_error_kg", "energy_error_j", "diagnostic")


def read_point(path):
    with open(path, encoding="utf-8-sig", errors="replace") as stream:
        points = list(csv.DictReader(line for line in stream if not line.startswith("#")))
    return points[0] if points else {}


def run(job):
    engine, rpm, model = job
    label = f"{engine}-{rpm}-{model}"
    source = SOURCES[engine]
    with open(source, encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": rpm, "end": rpm, "step": 1}
    if MODELS[model] is None:
        current.pop("scavengingReference", None)
    else:
        current["scavengingReference"] = MODELS[model]
    project = os.path.join(OUT, label + ".dino2")
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    with open(project, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    proc = subprocess.run([CLI, "--2t", project, curve, trace], capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=3600)
    for suffix, content in (("stdout", proc.stdout), ("stderr", proc.stderr), ("exitcode", str(proc.returncode))):
        with open(os.path.join(OUT, label + "." + suffix + ".txt"), "w", encoding="utf-8") as stream:
            stream.write(content)
    point = read_point(curve) if os.path.exists(curve) else {}
    row = {"engine": engine, "rpm": rpm, "model": model, "return_code": proc.returncode}
    row.update({field: point.get(field, "") for field in FIELDS})
    print(row, flush=True)
    return row


def main():
    if not os.path.isfile(CLI):
        raise SystemExit(f"Missing Release CLI: {CLI}")
    os.makedirs(OUT, exist_ok=True)
    jobs = [(engine, rpm, model) for engine in ("Senior", "Junior")
            for rpm in (8500, 11500, 13500) for model in MODELS]
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows = list(pool.map(run, jobs))
    result = os.path.join(OUT, "results.csv")
    with open(result, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
    print(f"wrote {result}")


if __name__ == "__main__":
    main()
