"""Run an installed ports-v4 map with a correlated controlled/held node pair."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import subprocess


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("executable", nargs="+")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    root = args.output.resolve()
    root.mkdir(parents=True, exist_ok=False)
    examples = Path("examples").resolve()

    def call(*fields):
        result = subprocess.run([*args.executable, *map(str, fields)], capture_output=True, text=True)
        with (root / "run.log").open("a", encoding="utf-8") as log:
            log.write(result.stdout + result.stderr)
        if result.returncode not in (0, 3):
            raise RuntimeError((fields[0], result.returncode, result.stderr))

    readings = [
        dict(id=f"{direction}-{x}-{r}", apertureM=x, pressureRatio=r, direction=direction,
             face="crankcase", measuredCd=.52 + .1*x/.003 + .05*(1-r) - .04*(direction=="reverse"),
             standardUncertainty=.01)
        for direction in ("forward", "reverse") for x in (.001, .003) for r in (.05, 1)
    ]
    request = root / "request.json"
    write(request, dict(observations=readings, dataClass="synthetic", maximumEvaluations=400,
                        solverOpeningTransform=[dict(apertureM=.001, solverOpeningFraction=0),
                                                dict(apertureM=.003, solverOpeningFraction=1)]))
    fit = root / "map.json"
    forward = root / "forward.json"
    both = root / "both.json"
    call("--calibrate-cd-map", request, fit)
    call("--install-cd-map", fit, examples/"2t-transfer-faces.json", forward, "ports-v4-crankcase", "crankcase", "forward")
    call("--install-cd-map", fit, forward, both, "ports-v4-crankcase", "crankcase", "reverse")
    project = read(both)
    project.pop("integrity")
    project["format"] = "dino2-two-stroke-project-v1"
    current = project["project"]["current"]
    current["intakeDuct"]["cells"] = 8
    current["expansion"]["cells"] = 12
    branches = current["independentTransfers"]["paths"]
    for branch in branches:
        branch["geometry"]["cells"] = 8
    active = branches[0]["crankcaseFace"]["portsV4DischargeMap"]
    metadata = json.loads(active["metadata"]["nodeDiagnosticsJson"])
    # The controlled node is #3 with sigma .10. The held node #0 has
    # sigma .01 and correlation .6 with #3. The other two nodes are exact.
    covariance = [[0.0]*4 for _ in range(4)]
    covariance[0][0], covariance[3][3] = .0001, .01
    covariance[0][3] = covariance[3][0] = .0006
    key = next(key for key in metadata if key.casefold() == "covariance")
    metadata[key] = covariance
    active["metadata"]["nodeDiagnosticsJson"] = json.dumps(metadata)
    base = root / "base.json"
    write(base, project)

    name = "free_cd"
    mode = "independentTransfers.paths[0].crankcaseFace.portsV4DischargeMap"
    starting_cd = active["points"][3]["cd"]
    target = starting_cd + .175
    design = read(examples/"physical-2t-adapter-design.json")
    campaign = design["Campaign"]
    campaign.update(Name="conditional-cd-ports-v4", ConfigurationFile=base.name,
                    MaximumEvaluations=3, Starts=1, marginalizedCdMaps=[mode],
                    Parameters=[dict(Name=name, Initial=starting_cd, Lower=.2, Upper=.9)],
                    Bindings=[dict(Parameter=name, Block="D", Unit="1", JsonPath=mode+".points[3].cd")])
    design["KnownParameters"] = {name:target}
    design["NoiseStandardDeviations"] = 0
    design_path, campaign_path, truth_path, result_path = [root / (stem+".json")
        for stem in ("design","campaign","truth","result")]
    write(design_path, design)
    call("--generate-physical-synthetic", design_path, campaign_path, truth_path)
    call("--calibrate-physical", campaign_path, result_path)
    result = read(result_path)
    estimated = result["optimization"]["parameters"][0]["value"]
    propagated = result["inputUncertaintyPropagation"]
    projected = read(Path(result["calibratedConfigurationPath"]))["project"]["current"]
    out = projected["independentTransfers"]["paths"][0]["crankcaseFace"]["portsV4DischargeMap"]["points"][0]["cd"]
    reference = active["points"][0]["cd"] + .06*(estimated-starting_cd)
    assert abs(out-reference)<1e-10
    assert abs(estimated-target)<1e-9
    assert abs(abs(propagated["inputModes"][0][0])-.008)<1e-10
    print(json.dumps(dict(estimatedCd=estimated, truth=target, heldCd=out,
                         conditionalStandardDeviation=abs(propagated["inputModes"][0][0]),
                         sourceSha256=sha256(base.read_bytes()).hexdigest(),
                         differentialStatus=propagated["resolutionStatus"]), indent=2))


if __name__ == "__main__":
    main()
