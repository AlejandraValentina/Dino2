"""Regenerate the independent RPM runs, boundary comparisons and factorial screening."""
import argparse
import copy
import csv
import itertools
import json
import math
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
CONFIG = HERE.parent / "configurations"


def cases():
    def load(stem):
        return json.loads((CONFIG / f"{stem}.json").read_text(encoding="utf-8-sig"))

    rpm_grid = range(6500, 16001, 500)
    for label in ("Senior", "Junior"):
        base = load(f"X30-{label}-trazado-fig9")
        for rpm in rpm_grid:
            for variant in ("base", "walls"):
                case = copy.deepcopy(base)
                c = case["project"]["current"]
                c["speeds"] = dict(start=rpm, end=rpm, step=1)
                if variant == "walls":
                    g = c["geometry"]
                    area = math.pi * g["boreM"]**2 / 4
                    # Synthetic flat areas and a 1 mm exposed liner at TDC.
                    # Wall temperatures are hypotheses shared by both engines.
                    c["chamberWalls"] = dict(headAreaM2=area, pistonAreaM2=area,
                                             linerAtTdcM2=math.pi*g["boreM"]*.001,
                                             headTemperatureK=420, pistonTemperatureK=465, linerTemperatureK=385)
                yield f"X30-{label}-{variant}-{rpm}", case, variant == "base", False

        for variant in ("PROXY-uv", "PROXY-uv-radial"):
            yield f"X30-{label}-{variant}", load(f"X30-{label}-{variant}"), True, False

        # Resolution IV design: E=ABC, F=ABD, G=ACD, H=BCD.
        for index, (a, b, c, d) in enumerate(itertools.product((-1, 1), repeat=4)):
            effects = (a, b, c, d, a*b*c, a*b*d, a*c*d, b*c*d)
            case = copy.deepcopy(base)
            p = case["project"]["current"]
            p["expansion"]["diffuserM"] *= 1 + .08*a
            if "restriction" in p["expansion"] and p["expansion"]["restriction"]:
                p["expansion"]["restriction"]["positionFromReservoirM"] += .08*a * base["project"]["current"]["expansion"]["diffuserM"]
            p["transfer"]["cd"] *= 1 + .12*b
            p["crankcaseMinimumM3"] *= 1 + .12*c
            p["intakeDuct"]["lengthM"] *= 1 + .15*d
            p["freshExtractionRatio"] *= 1 + .18*effects[4]
            p["combustion"]["durationDeg"] *= 1 + .18*effects[5]
            p["thermal"]["hohenbergMultiplier"] *= 1 + .25*effects[6]
            p["friction"] = {key: val * (1 + .25*effects[7]) for key, val in p["friction"].items()}
            yield f"X30-{label}-factor-{index:02}", case, False, False

    for stem in ("RSA125-disco", "RSA125-disco-radial", "RSA125-ramales", "RSA125-ramales-mezcla",
                 "RSA125-ramales-jet"):
        yield stem, load(stem), True, False
    yield "LJ465Q-sweep", load("LJ465Q-sweep"), False, True


def run(item, cli, out, resume):
    name, case, waves, four_stroke = item
    source = out / f"{name}.json"
    curve = out / f"{name}.csv"
    if resume and curve.is_file() and source.is_file() and json.loads(source.read_text(encoding="utf-8")) == case:
        with curve.open(encoding="utf-8-sig", newline="") as stream:
            rows = list(csv.DictReader(line for line in stream if not line.startswith("#")))
        if rows and (not waves or (out / f"{name}-map.csv").is_file()):
            return name, int(any(row["status"].lower() not in ("periodic","converged") for row in rows))
    source.write_text(json.dumps(case, indent=2), encoding="utf-8")
    command = [str(cli), "--multi" if four_stroke else "--2t", str(source), str(out / f"{name}.csv")]
    if waves:
        command += [str(out / f"{name}-trace.csv"), str(out / f"{name}-map.csv")]
    with (out / f"{name}.log").open("w", encoding="utf-8") as log:
        code = subprocess.run(command, stdout=log, stderr=subprocess.STDOUT, check=False).returncode
    if not (out / f"{name}.csv").is_file():
        raise RuntimeError(f"{name} exited {code} without a curve")
    return name, code


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cli", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--resume", action="store_true", help="reuse identical completed inputs and outputs")
    args = parser.parse_args()
    cli, out = args.cli.resolve(strict=True), args.output.resolve()
    out.mkdir(parents=True, exist_ok=True)
    work = list(cases())
    # Interleave matched configurations and start the longer sweeps first.
    work.sort(key=lambda item: (not item[3], item[0].split("-")[-1], item[0]))
    with ThreadPoolExecutor(max_workers=args.workers) as pool, (out/"runs.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(("case", "exit"))
        for name, code in pool.map(lambda item: run(item, cli, out, args.resume), work):
            writer.writerow((name, code))
            stream.flush()


if __name__ == "__main__":
    main()
