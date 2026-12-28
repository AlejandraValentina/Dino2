"""Run X30 Senior/Junior at the Dino2 2.2 release baseline and compare 2.3 closures.

The 2.2 CLI path is intentionally explicit so the historical baseline cannot
silently become the current build. All six cases use the frozen fig. 9 input
files and identical single-RPM operating points.
"""
import csv
import json
import os
import subprocess

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI_22 = os.path.join(ROOT, "artifacts", "dino2-2.2-baseline", "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
BASELINE_COMMIT = "cf6ddcaa1f2715373d819f20566f6247cb05c8c7"
SOURCES = {
    "Senior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json"),
    "Junior": os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Junior-trazado-fig9-sweep.json"),
}
OUT = os.path.join(HERE, "campaigns", "x30-2.2-baseline")
FIELDS = ("status", "pi_w", "p_shaft_w", "trapping_efficiency", "fresh_trapped_kg", "periodic_error", "cycles")


def run(engine, rpm):
    with open(SOURCES[engine], encoding="utf-8-sig") as stream:
        data = json.load(stream)
    current = data["project"]["current"]
    current["speeds"] = {"start": rpm, "end": rpm, "step": 1}
    current.pop("scavengingReference", None)
    label = f"{engine}-{rpm}"
    config = os.path.join(OUT, label + ".dino2")
    curve = os.path.join(OUT, label + "-curve.csv")
    trace = os.path.join(OUT, label + "-trace.csv")
    with open(config, "w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2)
    proc = subprocess.run([CLI_22, "--2t", config, curve, trace], capture_output=True,
                          text=True, encoding="utf-8", errors="replace", timeout=3600)
    row = {"engine": engine, "rpm": rpm, "baseline_commit": BASELINE_COMMIT,
           "return_code": proc.returncode, "diagnostic": proc.stderr.strip()}
    if os.path.exists(curve):
        with open(curve, encoding="utf-8-sig", errors="replace") as stream:
            points = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if points:
            row.update({key: points[0].get(key, "") for key in FIELDS})
    print(row, flush=True)
    return row


def main():
    if not os.path.exists(CLI_22):
        worktree = os.path.join(ROOT, "artifacts", "dino2-2.2-baseline")
        if not os.path.isdir(worktree):
            subprocess.run(["git", "worktree", "add", "--detach", worktree, BASELINE_COMMIT],
                           cwd=ROOT, check=True)
        dotnet = os.path.join(ROOT, ".tools", "dotnet", "dotnet.exe")
        subprocess.run([dotnet, "build", "src/Dino2.Cli", "-c", "Release"],
                       cwd=worktree, check=True)
    os.makedirs(OUT, exist_ok=True)
    baseline = [run(engine, rpm) for engine in ("Senior", "Junior") for rpm in (8500, 11500, 13500)]
    baseline_path = os.path.join(OUT, "baseline-2.2.csv")
    with open(baseline_path, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=sorted({key for row in baseline for key in row}))
        writer.writeheader(); writer.writerows(baseline)

    references = os.path.join(HERE, "campaigns", "reference-x30", "results.csv")
    with open(references, encoding="utf-8-sig") as stream:
        models = list(csv.DictReader(stream))
    baseline_by_case = {(row["engine"], int(row["rpm"])): row for row in baseline}
    compared = []
    for row in models:
        case = row["case"].split("-")
        engine, rpm = case[0], int(case[1])
        if case[-1] not in ("PerfectDisplacement", "DisplacementThenMixing"):
            continue
        old = baseline_by_case[(engine, rpm)]
        new_power = float(row["p_shaft_w"])
        old_power = float(old["p_shaft_w"])
        new_trapped = float(row["fresh_trapped_kg"])
        old_trapped = float(old["fresh_trapped_kg"])
        compared.append({
            "engine": engine, "rpm": rpm, "model_2_3": case[-1],
            "baseline_commit": BASELINE_COMMIT,
            "status_2_2": old["status"], "status_2_3": row["status"],
            "shaft_2_2_w": old_power, "shaft_2_3_w": new_power,
            "shaft_delta_w": new_power - old_power, "shaft_delta_pct": 100 * (new_power / old_power - 1),
            "fresh_trapped_2_2_kg": old_trapped, "fresh_trapped_2_3_kg": new_trapped,
            "fresh_delta_mg": 1e6 * (new_trapped - old_trapped),
            "te_2_2": old["trapping_efficiency"], "te_2_3": row["trapping_efficiency"],
        })
    result_path = os.path.join(OUT, "comparison.csv")
    with open(result_path, "w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(compared[0]))
        writer.writeheader(); writer.writerows(compared)
    print("wrote", baseline_path, result_path)


if __name__ == "__main__":
    main()
