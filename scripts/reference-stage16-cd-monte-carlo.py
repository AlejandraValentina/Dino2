"""Sample the rank-one Cd input distribution with independent physical solver runs."""
import argparse
from copy import deepcopy
import json
import math
from pathlib import Path
import random
import re
import statistics
import subprocess
from concurrent.futures import ThreadPoolExecutor


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cli", nargs="+")
    parser.add_argument("--design", type=Path, required=True)
    parser.add_argument("--fit", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=False)

    design = read(args.design)
    config = read(args.design.parent / design["Campaign"]["ConfigurationFile"])
    campaign = design["Campaign"]
    uncertain = campaign.pop("MeasuredInputs")
    covariance = campaign.pop("MeasuredInputCovariance")
    direction = [entry / math.sqrt(covariance[0][0]) for entry in covariance[0]]
    assert all(math.isclose(covariance[i][j], a * b, rel_tol=1e-12)
               for i, a in enumerate(direction) for j, b in enumerate(direction))
    indices = [int(re.fullmatch(r"transfer\.dischargeMap\.points\[(\d+)\]\.cd",
                               item["jsonPath"]).group(1)) for item in uncertain]

    rng = random.Random(16016)
    draws = [rng.gauss(0, 1) for _ in range(8)]
    draws += [-value for value in draws]
    scale = statistics.stdev(draws)

    def solve(job):
        i, value = job
        label = f"{i:02}"
        project = deepcopy(config)
        points = project["project"]["current"]["transfer"]["dischargeMap"]["points"]
        for node, std in zip(indices, direction):
            points[node]["cd"] += std * value / scale
        base = out / f"{label}-base.json"
        write(base, project)
        case = deepcopy(design)
        case["Campaign"]["ConfigurationFile"] = base.name
        design_file, campaign_file, truth_file = [out / f"{label}-{suffix}.json"
            for suffix in ("design", "campaign", "truth")]
        write(design_file, case)
        subprocess.run([*args.cli, "--generate-physical-synthetic", str(design_file), str(campaign_file), str(truth_file)],
                       check=True, capture_output=True)
        return read(truth_file)["solverPredictions"]["power-5000"]

    with ThreadPoolExecutor(max_workers=2) as pool:
        power = list(pool.map(solve, enumerate(draws)))
    sampled = statistics.variance(power)
    propagated = read(args.fit)["inputUncertaintyPropagation"]["predictedObservableCovariance"][0][0]
    report = dict(draws=len(draws), sampledVariance=sampled, linearVariance=propagated,
                  relativeDisagreement=abs(propagated/sampled-1), power=power)
    write(out/"comparison.json", report)
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
