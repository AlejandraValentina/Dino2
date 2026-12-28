"""Pareto stinger study for ideal scavenging-reference limits, not calibration."""
import json
import os
import subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
HERE = os.path.dirname(__file__)
OUT = os.path.join(HERE, "campaigns", "pareto-reference")
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
BASE = os.path.join(ROOT, "examples", "2t-125cc.json")


def main():
    os.makedirs(OUT, exist_ok=True)
    for model, parameters in (
        ("PerfectDisplacement", {"model": "PerfectDisplacement", "maximumSr": 2.0}),
        ("DisplacementThenMixing", {"model": "DisplacementThenMixing", "perfectDisplacementSr": 0.6, "maximumSr": 2.0}),
    ):
        with open(BASE, encoding="utf-8-sig") as stream:
            project = json.load(stream)
        project["project"]["current"]["scavengingReference"] = parameters
        project["project"]["current"].setdefault("numerics", {})["exterior"] = 1
        project["project"]["current"]["numerics"]["maximumCycles"] = 300
        project_path = os.path.join(OUT, f"125cc-{model}.dino2")
        with open(project_path, "w", encoding="utf-8") as stream:
            json.dump(project, stream, indent=2)
        request = {
            "project": os.path.basename(project_path), "workers": 2,
            "checkpoint": f"{model}-max300.checkpoint.json",
            "axes": [{"parameter": "StingerLength", "minimum": 180, "maximum": 220, "step": 20}],
            "objectives": [
                {"kind": "PeakPower", "rpmStart": 4000, "rpmEnd": 6000},
                {"kind": "FreshShortCircuitMass", "rpmStart": 4000, "rpmEnd": 6000},
            ],
        }
        request_path = os.path.join(OUT, f"{model}.request.json")
        with open(request_path, "w", encoding="utf-8") as stream:
            json.dump(request, stream, indent=2)
        result_path = os.path.join(OUT, f"{model}-max300.result.json")
        command = [CLI, "--design-2t-pareto", request_path, result_path]
        print("running", model, flush=True)
        result = subprocess.run(command, text=True, encoding="utf-8", errors="replace", timeout=7200)
        if result.returncode:
            raise SystemExit(f"{model} Pareto failed with {result.returncode}")


if __name__ == "__main__":
    main()
