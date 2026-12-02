"""Compare actual 4T Monte Carlo pressure/power covariance to campaign linearization."""
from argparse import ArgumentParser
import json
from pathlib import Path
import random
import statistics
import subprocess


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("portable", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    source = args.portable.resolve()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    cli = source / "Cli" / "Dino2.Cli.exe"
    design = read(source / "examples" / "physical-4t-friction-design.json")
    original = source / "examples" / design["Campaign"]["ConfigurationFile"]
    project = read(original)
    geometry = project["project"]["current"]["geometry"]
    bore = geometry["boreM"]
    sigma = bore * .001
    campaign = design["Campaign"]
    parameter = campaign["Parameters"][0]
    parameter["isFixed"] = True
    design["KnownParameters"][parameter["Name"]] = parameter["Initial"]
    design["NoiseStandardDeviations"] = 0
    campaign["MaximumEvaluations"] = 1
    observation = campaign["Observations"][0]
    campaign["Observations"] = [
        observation,
        dict(observation, Id="pressure-4500-370", Rpm=4500, Measured=0, StandardUncertainty=1000,
             Observable="cylinder_pressure_pa", Unit="Pa", AngleDeg=370,
             conditionId="steady-4500-rpm", channel="cylinder_pressure_pa")]

    def call(command, *paths):
        run = subprocess.run([str(cli), command, *map(str, paths)], text=True, capture_output=True, errors="replace")
        if run.returncode not in (0, 3):
            raise RuntimeError((command, run.returncode, run.stdout, run.stderr))

    def generate(stem):
        files = [output / f"{stem}-{label}.json" for label in ("design", "campaign", "truth")]
        write(files[0], design)
        call("--generate-physical-synthetic", *files)
        return files[1], read(files[2])["solverPredictions"]

    campaign["ConfigurationFile"] = str(original)
    campaign["MeasuredInputs"] = [dict(name="bore", unit="m", jsonPath="geometry.boreM", value=bore)]
    campaign["MeasuredInputCovariance"] = [[sigma * sigma]]
    physical, _ = generate("center")
    fit = output / "result.json"
    call("--calibrate-physical", physical, fit)
    prediction = read(fit)["inputUncertaintyPropagation"]
    del campaign["MeasuredInputs"]
    del campaign["MeasuredInputCovariance"]

    # Antithetic, moment-matched draws isolate curvature from finite-sample
    # variation of the input variance. They use a separate solver run per draw.
    rng = random.Random(16016)
    half = [rng.gauss(0, 1) for _ in range(16)]
    draws = half + [-z for z in half]
    scale = statistics.stdev(draws)
    samples = []
    channels = prediction["observationIds"]
    for i, draw in enumerate(draws):
        geometry["boreM"] = bore + sigma * draw / scale
        configuration = output / f"sample-{i:02d}-base.json"
        write(configuration, project)
        campaign["ConfigurationFile"] = str(configuration)
        _, values = generate(f"sample-{i:02d}")
        samples.append([values[name] for name in channels])

    columns = list(zip(*samples))
    empirical = [[statistics.covariance(i, j) for j in columns] for i in columns]
    linear = prediction["predictedObservableCovariance"]
    errors = [[abs(empirical[i][j] / linear[i][j] - 1) for j in range(2)] for i in range(2)]
    report = dict(channels=channels, draws=len(draws), inputSigmaM=sigma, linearized=linear,
                  sampled=empirical, relativeErrors=errors)
    write(output / "comparison.json", report)
    print(json.dumps(report, indent=2))
    assert max(map(max, errors)) < .03


if __name__ == "__main__":
    main()
