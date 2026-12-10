"""Controlled 2T comparisons from audited input projects."""
from argparse import ArgumentParser
from bisect import bisect_left
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import csv
import hashlib
import json
import math
import subprocess

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
AUDIT = HERE.parent / "2t-integrated-scientific-audit/runs"

def table(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(line for line in stream if not line.startswith("#")))

def export_angular(out):
    fields = ("angle_from_tdc_deg", "p_cylinder_pa", "t_cylinder_k", "p_crankcase_pa",
              "exhaust_face_pressure_pa", "transfer_kg_s", "exhaust_out_kg_s", "fresh_cylinder_kg", "blair_sr")
    with (out / "angular.csv").open("w", encoding="utf8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(("case", *fields))
        for path in sorted(out.glob("*.trace.csv")):
            samples = table(path)
            for i, sample in enumerate(samples):
                if i % 4 == 0 or i == len(samples) - 1:
                    writer.writerow((path.name.removesuffix(".trace.csv"),
                                     *(sample.get(field, "") for field in fields)))

def variants(label, c):
    if label == "Historical":
        return
    c["blair1990Scavenging"] = "Yamaha14" if label == "Yamaha14" else "Scre"
    if label == "Wiebe":
        c["combustion"].update(wiebe={"a": 5.25, "normalize": False}, wiebeExponent=1.25, burnFraction=.85)
    elif label in ("Zonal", "Annand"):
        c["cylinderHeatTransfer"] = {"splitByZoneVolume": True}
        if label == "Annand":
            c["cylinderHeatTransfer"]["annandCoefficient"] = .26
    elif label == "Volume":
        c["blairExtraction"] = {"byVolume": True}

def run(job, out, executable, step):
    engine, rpm, variant = job
    stem = out / f"{engine}-{rpm}-{variant}"
    if engine.startswith("Cartwright-"):
        base = AUDIT / f"cart-{engine[-1]}-Historical.json"
    else:
        base = HERE.parent / "real-engines/configurations" / f"X30-{engine}-trazado-fig9-sweep.json"
    baseline_bytes = base.read_bytes()
    document = json.loads(baseline_bytes)
    config = document["project"]["current"]
    config["speeds"] = dict(start=rpm, end=rpm, step=500)
    variants(variant, config)
    if step is not None:
        config["numerics"]["maximumStepDeg"] = step
    project = stem.with_suffix(".json")
    project.write_text(json.dumps(document, indent=2) + "\n", encoding="utf8")
    curve, trace = stem.with_suffix(".curve.csv"), stem.with_suffix(".trace.csv")
    curve.unlink(missing_ok=True)
    trace.unlink(missing_ok=True)
    result = subprocess.run([str(ROOT / ".tools/dotnet/dotnet.exe"), str(executable), "--2t",
                            str(project), str(curve), str(trace)], capture_output=True, timeout=2400)
    stem.with_suffix(".log").write_bytes(result.stdout + result.stderr)
    row = dict(engine=engine, rpm=rpm, variant=variant, returncode=result.returncode,
               step_deg=config["numerics"]["maximumStepDeg"],
               baseline_sha256=hashlib.sha256(baseline_bytes).hexdigest(),
               input_sha256=hashlib.sha256(project.read_bytes()).hexdigest())
    if curve.exists():
        fields = ("status", "diagnostic", "p_shaft_w", "bmep_pa", "delivery_ratio", "dr_metered_swept",
                  "sr_transfer_at_cylinder", "sr_fresh_transfer_at_inlet", "trapping_efficiency",
                  "te_gross_transfer", "te_net_supply", "te_including_exhaust_return", "te_metered",
                  "fresh_metered_net_kg", "fresh_reed_net_kg", "fresh_delivered_kg",
                  "fresh_transfer_return_kg", "fresh_exhaust_out_kg", "fresh_exhaust_return_kg",
                  "scavenging_efficiency", "charging_efficiency", "ce_blair", "fresh_trapped_kg",
                  "fresh_accounting_residual_kg", "ca10_deg_atdc", "ca50_deg_atdc", "ca90_deg_atdc", "peak_p_pa",
                  "exhaust_donor_temperature_mass_weighted_k", "wall_heat_j", "energy_error_j",
                  "mass_error_kg", "fresh_marker_error_kg", "periodic_error", "cycles")
        values = table(curve)[0]
        row.update((key, values[key]) for key in fields)
        if values["status"] == "periodic":
            net = float(values["fresh_delivered_kg"]) - float(values["fresh_transfer_return_kg"])
            net -= float(values["fresh_exhaust_out_kg"]) - float(values["fresh_exhaust_return_kg"])
            assert abs(net - float(values["fresh_trapped_kg"])) < 1e-13, row
            assert abs(float(values["energy_error_j"])) < 1e-7, row
    if trace.exists() and engine.startswith("Cartwright-"):
        angle_pressure = [(float(r["angle_from_tdc_deg"]), float(r["p_cylinder_pa"]) / 1e5) for r in table(trace)]
        angles = [a for a, _ in angle_pressure]
        def pressure(a):
            i = bisect_left(angles, a)
            if i == 0 or i == len(angles):
                return angle_pressure[min(i, len(angles) - 1)][1]
            x, p = angle_pressure[i - 1]
            y, q = angle_pressure[i]
            return p + (q - p) * (a - x) / (y - x)
        source = HERE.parent / "blair-engine-gas-dynamics-validation/cartwright-digitized.csv"
        for phase in ("expansion", "compression"):
            data = [r for r in table(source) if r["quantity"] == f"fig533_cylinder_{phase}_measured"]
            angles_ = [float(r["angle_deg_atdc"]) for r in data]
            errors = [pressure(a if a >= 81 else a + 360) - float(r["value"]) for a, r in zip(angles_, data)]
            row[f"{phase}_bias_bar"] = sum(errors) / len(errors)
            row[f"{phase}_rmse_bar"] = math.sqrt(sum(e * e for e in errors) / len(errors))
    print(engine, rpm, variant, row.get("status"), row.get("p_shaft_w"), row.get("diagnostic", ""), flush=True)
    return row

def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("campaign", choices=["cartwright", "x30"])
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--variant", nargs="+")
    parser.add_argument("--step", type=float)
    parser.add_argument("--cli", type=Path, default=ROOT / "src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll")
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    if args.campaign == "cartwright":
        jobs = [(f"Cartwright-{v}", 11740, variant) for variant in
                ("Historical", "Scre", "Wiebe", "Zonal", "Annand", "Volume", "Yamaha14") for v in "DC"]
    else:
        jobs = [(engine, rpm, variant) for rpm in range(6500, 16001, 500)
                for engine in ("Senior", "Junior") for variant in ("Historical", "Scre")]
    if args.variant:
        jobs = [job for job in jobs if job[2] in args.variant]
    if not jobs:
        parser.error("The variant selection produced no jobs.")
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        rows = list(pool.map(lambda job: run(job, args.out, args.cli, args.step), jobs))
    fields = list(dict.fromkeys(key for row in rows for key in row))
    with (args.out / "summary.csv").open("w", encoding="utf8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)
    if args.campaign == "cartwright":
        export_angular(args.out)

if __name__ == "__main__":
    main()
