"""Trace the same signed Cd covariance mode on separate intake and exhaust grids."""
import argparse
from bisect import bisect_right
import concurrent.futures
import csv
import json
from pathlib import Path
import subprocess


def read_rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(row for row in stream if not row.startswith("#")))


def summarize(output):
    """Reduce the periodic traces to common phase intervals and compare signed mode responses."""
    def sample(rows, column, angle):
        angles = [float(row["angle_from_tdc_deg"]) for row in rows]
        phase = (angle - angles[0]) % 360 + angles[0]
        high = min(bisect_right(angles, phase), len(angles) - 1)
        low = high - 1
        fraction = (phase - angles[low]) / (angles[high] - angles[low])
        return (1 - fraction) * float(rows[low][column]) + fraction * float(rows[high][column])

    def integrate(plus, minus, pressure, volume, start, end, step):
        def derivative(angle):
            return (sample(plus, pressure, angle) - sample(minus, pressure, angle)) / (2 * step)
        phases = range(start, end + 1)
        inputs = [(derivative(angle), sample(plus, volume, angle)) for angle in phases]
        return sum(.5 * (pa + pb) * (vb - va) for (pa, va), (pb, vb) in zip(inputs, inputs[1:])) * 5000 / 60

    report = {}
    for intake, exhaust in [(27, 41), (41, 41), (27, 62), (41, 62)]:
        for step in (.25, .5):
            positive = f"{intake}-{exhaust}-{step:+.2f}"
            negative = f"{intake}-{exhaust}-{-step:+.2f}"
            if not (output / f"{positive}-trace.csv").exists():
                continue
            plus, minus = [read_rows(output / f"{label}-trace.csv") for label in (positive, negative)]
            p, m = [read_rows(output / f"{label}-sweep.csv")[0] for label in (positive, negative)]
            faces = [json.loads(row["cd_face_diagnostics_json"])[0] for row in plus]
            queried = [face for face in faces if face["Queried"]]
            report[f"{intake}/{exhaust} h={step}"] = {
                "differentialPowerW": (float(p["pi_w"]) - float(m["pi_w"])) / (2 * step),
                "periodicErrors": [float(row["periodic_error"]) for row in (p, m)],
                "cycleCounts": [int(row["cycles"]) for row in (p, m)],
                "rejectedSteps": [int(row["rejected_steps"]) for row in (p, m)],
                "dominantPeriodicComponent": [row["dominant_component"] for row in (p, m)],
                "queriedTraceSamples": len(queried),
                "observedNozzleRegimes": sorted({face["Regime"] for face in queried}),
                "flowReversalsPresent": len({face["FlowFromReservoir"] for face in queried}) > 1,
                "openingRange": [min(face["OpeningFraction"] for face in queried), max(face["OpeningFraction"] for face in queried)],
                "pressureRatioRange": [min(face["PressureRatio"] for face in queried), max(face["PressureRatio"] for face in queried)],
                "traceWorkResponseWByPhase": [
                    {"startDeg": start, "endDeg": start + 30,
                     "cylinder": integrate(plus, minus, "p_cylinder_pa", "v_cylinder_m3", start, start + 30, step),
                     "crankcase": integrate(plus, minus, "p_crankcase_pa", "v_crankcase_m3", start, start + 30, step)}
                    for start in range(0, 360, 30)]
            }
    (output / "summary.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cli", type=Path)
    parser.add_argument("base", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--summary-only", action="store_true")
    parser.add_argument("--first-order", action="store_true", help="Repeat the endpoint probes with first-order transport.")
    args = parser.parse_args()
    if args.summary_only:
        summarize(args.output)
        return
    args.output.mkdir(parents=True)
    cli = str(args.cli.resolve())

    def run(job):
        intake, exhaust, step = job
        label = f"{intake}-{exhaust}-{step:+.2f}"
        document = json.loads(args.base.read_text(encoding="utf-8-sig"))
        config = document["project"]["current"]
        config["speeds"] = dict(start=5000, end=5000, step=1000)
        config["intakeDuct"]["cells"] = intake
        config["expansion"]["cells"] = exhaust
        if args.first_order:
            config["numerics"]["scheme"] = 0
        points = config["transfer"]["dischargeMap"]["points"]
        points[0]["cd"] += step * .0004
        points[2]["cd"] += step * .0007
        project = args.output / f"{label}.json"
        project.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")
        with (args.output / f"{label}.log").open("w", encoding="utf-8") as log:
            subprocess.run([cli, "--2t", str(project), str(args.output / f"{label}-sweep.csv"),
                            str(args.output / f"{label}-trace.csv")], stdout=log, stderr=subprocess.STDOUT, check=True)
        print(label, flush=True)

    grids = [(27, 41), (41, 41), (27, 62), (41, 62)]
    jobs = [(i, e, h) for i, e in grids for h in (-.25, .25)]
    jobs += [(i, e, h) for i, e in (grids[0], grids[-1]) for h in (-.5, .5)]
    if args.first_order:
        jobs = [(i, e, h) for i, e in (grids[0], grids[-1]) for h in (-.25, .25)]
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as executor:
        list(executor.map(run, jobs))
    summarize(args.output)


if __name__ == "__main__":
    main()
