"""Check Cd propagation against one joint perturbation in the installed 0D solver."""
from argparse import ArgumentParser
import copy
import json
import math
from pathlib import Path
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
    portable = args.portable.resolve()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    cli = portable / "Cli" / "Dino2.Cli.exe"
    examples = portable / "examples"

    def call(command, *paths):
        result = subprocess.run([str(cli), command, *map(str, paths)], capture_output=True, text=True, errors="replace")
        if result.returncode not in (0, 3):
            raise RuntimeError((command, result.returncode, result.stdout, result.stderr))

    request = output / "request.json"
    readings = [dict(id=f"transfer-{direction}-{aperture:g}-{ratio:g}", apertureM=aperture,
                     pressureRatio=ratio, direction=direction, face="transfer",
                     measuredCd=.52+.1*aperture/.003+.05*(1-ratio)-(.04 if direction == "reverse" else 0),
                     standardUncertainty=.01)
                for direction in ("forward", "reverse") for aperture in (.001, .003) for ratio in (.05, 1)]
    write(request, dict(observations=readings, dataClass="synthetic", maximumEvaluations=400,
                        solverOpeningTransform=[dict(apertureM=.001, solverOpeningFraction=0),
                                                dict(apertureM=.003, solverOpeningFraction=1)]))
    fit = output / "directional-fit.json"
    call("--calibrate-cd-map", request, fit)
    forward = output / "forward.json"
    both = output / "forward-and-reverse.json"
    call("--install-cd-map", fit, examples / "2t-125cc.json", forward, "aggregate-transfer-0d", "transfer", "forward")
    call("--install-cd-map", fit, forward, both, "aggregate-transfer-0d", "transfer", "reverse")
    project = read(both)
    project.pop("integrity")
    project["format"] = "dino2-two-stroke-project-v1"
    config = project["project"]["current"]
    config["intakeDuct"]["cells"] = 8
    config["expansion"]["cells"] = 12
    base = output / "base.json"
    write(base, project)
    points = config["transfer"]["dischargeMap"]["points"]
    initial = points[3]["cd"]
    path = "transfer.dischargeMap.points"
    design = read(examples / "physical-2t-adapter-design.json")
    campaign = design["Campaign"]
    sigma = campaign["Observations"][0]["StandardUncertainty"]
    width = min(.2, initial * .5)
    step = width / 2
    standards = [.0004, .0007]
    indices = [0, 2]
    campaign.update(Name="rank-one-fixed-cd-0d", ConfigurationFile=base.name, MaximumEvaluations=3,
                    Parameters=[dict(Name="free_cd", Initial=initial, Lower=initial-width, Upper=initial+width)],
                    Bindings=[dict(Parameter="free_cd", Unit="1", Block="D", JsonPath=path+"[3].cd")],
                    MeasuredInputs=[dict(name=f"fixed-{i}", unit="1", jsonPath=f"{path}[{i}].cd", value=points[i]["cd"])
                                    for i in indices],
                    MeasuredInputCovariance=[[i*j for j in standards] for i in standards])
    design["KnownParameters"] = {"free_cd": initial + step}
    design["NoiseStandardDeviations"] = 0

    def generate(stem, case):
        design_file, campaign_file, truth_file = (output / f"{stem}-{suffix}.json" for suffix in ("design", "campaign", "truth"))
        write(design_file, case)
        call("--generate-physical-synthetic", design_file, campaign_file, truth_file)
        return campaign_file, read(truth_file)

    physical, _ = generate("center", design)
    result_path = output / "result.json"
    call("--calibrate-physical", physical, result_path)
    result = read(result_path)
    propagation = result["inputUncertaintyPropagation"]
    predicted = propagation["predictedObservableCovariance"][0][0]
    objective = result["optimization"]
    parameter = objective["parameters"][0]["value"]
    residual = objective["residuals"][0]["residual"]
    reference_objective = residual**2 / (sigma**2 + predicted) + math.log(sigma**2 + predicted)

    independent = copy.deepcopy(design)
    del independent["Campaign"]["MeasuredInputs"]
    del independent["Campaign"]["MeasuredInputCovariance"]
    independent["KnownParameters"]["free_cd"] = parameter
    def joint_variance(scale):
        extrema = []
        for sign in [-1, 1]:
            for i, u, measurement in zip(indices, standards, campaign["MeasuredInputs"]):
                points[i]["cd"] = measurement["value"] + sign * scale * u
            stem = f"joint-{scale:g}-{sign}"
            changed = output / f"{stem}-project.json"
            write(changed, project)
            independent["Campaign"]["ConfigurationFile"] = changed.name
            _, prediction = generate(stem, independent)
            extrema.append(next(iter(prediction["solverPredictions"].values())))
        return ((extrema[1] - extrema[0]) / (2 * scale))**2

    local_variance = joint_variance(.01)
    full_scale_variance = joint_variance(1)
    comparison = dict(inputRank=propagation["inputRank"], optimizedCd=parameter, targetCd=initial+step,
                      propagatedVariance=predicted, jointLocalVariance=local_variance,
                      jointFullSigmaVariance=full_scale_variance,
                      localRelativeDifference=abs(predicted / local_variance - 1),
                      fullSigmaRelativeDifference=abs(predicted / full_scale_variance - 1),
                      objective=objective["weightedObjective"], referenceObjective=reference_objective)
    write(output / "comparison.json", comparison)
    print(json.dumps(comparison, indent=2), flush=True)
    assert propagation["inputRank"] == 1
    assert abs(parameter - initial - step) < 1e-9
    assert abs(predicted / local_variance - 1) < .035
    assert abs(objective["weightedObjective"] - reference_objective) < 1e-10


if __name__ == "__main__":
    main()
