"""Verify narrow physical contracts against independent references on a Dino2 CLI."""
from argparse import ArgumentParser
import cmath
from copy import deepcopy
import json
import math
from pathlib import Path
import subprocess


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("cli", type=Path)
    parser.add_argument("case", choices=("cd-stable", "cd-unresolved", "acoustic", "components"))
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    cli = str(args.cli.resolve())
    out = args.output.resolve()
    out.mkdir(parents=True)
    evidence = Path(__file__).resolve().parents[1] / "evidence"
    r10 = evidence / "stage16-r10-partial"
    r6 = evidence / "stage16-r6-partial"

    def run(label, *command, expected=(0,)):
        proc = subprocess.run([cli, *map(str, command)], capture_output=True, text=True, errors="replace")
        (out / f"{label}.log").write_text(proc.stdout + proc.stderr, encoding="utf-8")
        if proc.returncode not in expected:
            raise RuntimeError(f"{label}: {proc.returncode} {proc.stderr}")
        return proc

    def generate(label, design):
        path = out / f"{label}-design.json"
        truth = out / f"{label}-truth.json"
        write(path, design)
        run(label, "--generate-physical-synthetic", path, out / f"{label}-campaign.json", truth)
        return read(truth)["solverPredictions"]

    if args.case.startswith("cd-"):
        stable = args.case == "cd-stable"
        source = (r6 / "science/cd-rank-one/center-campaign.json" if stable else
                  r10 / "cd/Cd-second-level-campaign.json")
        campaign = read(source)
        campaign["configurationFile"] = str(source.parent / campaign["configurationFile"])
        if not stable:
            # Hold the archived adverse vector as the proposal, then audit its local uncertainty.
            campaign["maximumEvaluations"] = 1
        path = out / "campaign.json"
        fit = out / "fit.json"
        audit = out / "audit.json"
        write(path, campaign)
        run("fit", "--calibrate-physical", path, fit, expected=(0, 3))
        run("audit", "--refine-physical", path, audit, fit)
        result = read(audit)
        assessment = "WithinNumericalBudget" if stable else "NumericallyUnresolved"
        assert result["numericalIdentificationStatus"] == assessment, result["numericalIdentificationStatus"]
        assert result["observablesWithUnresolvedCd"] == ([] if stable else ["power-5000"])
        assert not result["observablesExceedingNumericalBudget"]
        assert result["solverEvaluations"] == 25
        if not stable:
            audited = result["auditedFit"]["optimization"]
            assert audited["jointCovariance"] is None and audited["parameters"][0]["standardUncertainty95"] is None
            assert audited["parameters"][0]["status"] == "Indeterminate"
        print(assessment, result["solverEvaluations"])
        return

    if args.case == "acoustic":
        source = r10 / "acoustic/A-joint-replay-design.json"
        design = read(source)
        campaign = design["Campaign"]
        campaign["ConfigurationFile"] = str(source.parent / campaign["ConfigurationFile"])
        observations = []
        for original in campaign["Observations"]:
            row = {key.lower(): value for key, value in original.items()}
            for plane, position in (("mouth", 0), ("uniform-reciprocal-lossy-stinger-probe", .04)):
                measurement = dict(row, id=f"{plane}-{row['harmonicorder']}-{row['observable']}",
                                   plane=plane, positionm=position)
                measurement["sensorresponse"] = dict(gain=1, timeConstantS=0, delayS=0)
                if position > 0:
                    measurement["acousticpropagation"] = dict(attenuationNpPerM=2.8,
                                                               phaseWavenumberRadPerM=2 * row["harmonicorder"])
                observations.append(measurement)
        campaign["Observations"] = observations
        predicted = generate("acoustic", design)

        def ratio(plane, harmonic):
            prefix = f"{plane}-{harmonic}-reflection_"
            return complex(predicted[prefix + "real"], predicted[prefix + "imag"])

        report = {}
        for order in sorted({row["harmonicorder"] for row in observations}):
            mouth = ratio("mouth", order)
            observed = ratio("uniform-reciprocal-lossy-stinger-probe", order)
            # ABCD matrix acting on pressure and characteristic-normalized volume velocity.
            length = complex(2.8, 2 * order) * .04
            pressure = cmath.cosh(length) * (1 + mouth) + cmath.sinh(length) * (1 - mouth)
            velocity = cmath.sinh(length) * (1 + mouth) + cmath.cosh(length) * (1 - mouth)
            reference = (pressure - velocity) / (pressure + velocity)
            difference = abs(observed - reference)
            assert difference < 1e-10 and abs(observed) < abs(mouth)
            report[order] = dict(mouthMagnitude=abs(mouth), probeMagnitude=abs(observed), complexError=difference)
        invalid = deepcopy(design)
        invalid["Campaign"]["Observations"][-1]["plane"] = "tapered-stinger"
        bad = out / "rejected-design.json"
        write(bad, invalid)
        rejected = run("rejected", "--generate-physical-synthetic", bad, out / "rejected.json",
                       out / "rejected-truth.json", expected=(1,))
        assert "invalid complex mouth reflection contract" in rejected.stderr
        write(out / "comparison.json", report)
        return

    campaigns = r6 / "campaigns"
    reed = read(campaigns / "L-2t-design.json")
    reed_campaign = reed["Campaign"]
    reed_campaign["ConfigurationFile"] = str(campaigns / reed_campaign["ConfigurationFile"])
    sample = {key.lower(): value for key, value in reed_campaign["Observations"][0].items()}
    sample.pop("angledeg")
    sample.update(plane="component-cycle-ledger", operatorid="cycle-ledger-v1", route="two-stroke",
                  component="reed", reduction="complete-cycle-integral")
    reed_campaign["Observations"] = [dict(sample, id=label, observable=observable, unit=unit)
        for label, observable, unit in (("seat", "reed_cycle_seat_impulse_ns", "N*s"),
                                        ("stop", "reed_cycle_stop_impulse_ns", "N*s"),
                                        ("loss", "reed_cycle_impact_loss_j", "J"))]
    observed = generate("reed", reed)
    known = read(campaigns / "r6-L-2t-truth.json")["solverPredictions"]
    assert observed["seat"] > 0 and math.isclose(observed["seat"], known["seat"], rel_tol=1e-8)
    assert observed["stop"] == known["stop"] and observed["loss"] >= 0
    wall = read(campaigns / "thermal-2t-capacity-design.json")
    wall_campaign = wall["Campaign"]
    wall_campaign["ConfigurationFile"] = str(campaigns / wall_campaign["ConfigurationFile"])
    row = {key.lower(): value for key, value in wall_campaign["Observations"][0].items()}
    wall_campaign["Observations"] = [
        dict(row, id="wall", observable="exhaust_expansion_wall_temperature_k",
             plane="duct-wall-axial-average", operatorid="duct-wall-temperature-v1", route="two-stroke",
             component="exhaust-expansion", sensorresponse=dict(gain=1, timeConstantS=0, delayS=0)),
        dict(sample, id="ductHeat", observable="local_duct_cycle_heat_j", unit="J", component="local-ducts")
    ]
    thermal = generate("wall", wall)
    known_wall = read(campaigns / "r6-wall-capacity-truth.json")["solverPredictions"]
    assert math.isclose(thermal["wall"], known_wall["wall-at-10"], rel_tol=1e-8)
    assert math.isclose(thermal["ductHeat"], known_wall["external-heat"], rel_tol=1e-8)
    write(out / "comparison.json", dict(reed=observed, localDuct=thermal))


if __name__ == "__main__":
    main()
