"""Run Blair 1990 and historical controls from the frozen engine specifications."""

import argparse
import csv
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / "2t-physical-domain-discharge-development"))
from build_cartwright import build

FIELDS = ("status", "diagnostic", "p_shaft_w", "delivery_ratio", "trapping_efficiency",
          "scavenging_efficiency", "charging_efficiency", "fresh_trapped_kg",
          "fresh_delivered_kg", "fresh_transfer_return_kg", "fresh_exhaust_return_kg",
          "fresh_exhaust_out_kg", "trapping_per_transfer_delivery", "fresh_accounting_residual_kg",
          "peak_p_pa", "peak_t_k", "periodic_error", "cycles", "steps", "rejected_steps",
          "mass_error_kg", "energy_error_j", "fresh_marker_error_kg")
DOTNET = ROOT / ".tools/dotnet/dotnet.exe"
CLI = ROOT / "src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll"


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(row for row in stream if not row.startswith("#")))


def run(job, out, step, cli):
    engine, profile = job
    if engine in ("C", "D"):
        project = build(engine)
    else:
        model, rpm = engine.split("-")
        source = ROOT / f"evidence/real-engines/configurations/X30-{model}-trazado-fig9-sweep.json"
        project = json.loads(source.read_text(encoding="utf-8-sig"))
        project["project"]["current"]["speeds"] = dict(start=int(rpm), end=int(rpm), step=500)
    config = project["project"]["current"]
    if profile != "Historical":
        config["blair1990Scavenging"] = profile
    if step is not None:
        config["numerics"]["maximumStepDeg"] = step
    stem = out / f"{engine}-{profile}"
    stem.with_suffix(".json").write_text(json.dumps(project, indent=2), encoding="utf-8")
    curve, trace = [stem.with_suffix(ext) for ext in (".curve.csv", ".trace.csv")]
    curve.unlink(missing_ok=True)
    trace.unlink(missing_ok=True)
    result = subprocess.run(
        [str(DOTNET), str(cli), "--2t", str(stem.with_suffix(".json")), str(curve), str(trace)],
        capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=3600)
    stem.with_suffix(".log").write_text(result.stdout + result.stderr, encoding="utf-8")
    summary = dict(case=engine, profile=profile, step_deg=config["numerics"]["maximumStepDeg"],
                   returncode=result.returncode)
    if curve.exists() and (rows := read_csv(curve)):
        summary.update({field: rows[0].get(field, "") for field in FIELDS})
    if trace.exists():
        rows = read_csv(trace)
        blair = [row for row in rows if row.get("blair_sr")]
        mapped = [row for row in rows if row.get("exhaust_map_cd")]
        if blair:
            for row in blair:
                bypass = float(row["blair_bypass_kg_s"])
                bound = max(0, min(float(row["transfer_kg_s"]), float(row["exhaust_out_kg_s"])))
                if not 0 <= bypass <= bound + 1e-10:
                    raise ValueError(f"{engine} {profile}: bypass incompatible with port flows")
                if not 0 <= float(row["blair_displacement_mass_kg"]) <= float(row["total_cylinder_kg"]):
                    raise ValueError(f"{engine} {profile}: invalid displacement inventory")
            summary.update(
                blair_sr=max(float(row["blair_sr"]) for row in blair),
                peak_bypass_kg_s=max(float(row["blair_bypass_kg_s"]) for row in blair),
                transfer_reverse_samples=sum(float(row["transfer_kg_s"]) < 0 for row in blair),
                exhaust_return_samples=sum(float(row["exhaust_out_kg_s"]) < 0 for row in blair))
        if mapped:
            summary["cda_plateau_fraction"] = sum(
                int(row["exhaust_map_out_of_domain_samples"]) > 0 for row in mapped) / len(mapped)
    print(summary, flush=True)
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--engine", nargs="+", default=["D", "C"])
    parser.add_argument("--profile", nargs="+", choices=["Historical", "Scre", "Yamaha6"],
                        default=["Historical", "Scre", "Yamaha6"])
    parser.add_argument("--step", type=float)
    parser.add_argument("--cli", type=Path, default=CLI)
    parser.add_argument("--workers", type=int, default=2)
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    jobs = [(engine, profile) for engine in args.engine for profile in args.profile]
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        rows = list(pool.map(lambda job: run(job, args.out, args.step, args.cli), jobs))
    fields = list(dict.fromkeys(key for row in rows for key in row))
    with (args.out / "summary.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fields)
        writer.writeheader()
        writer.writerows(rows)


if __name__ == "__main__":
    main()
