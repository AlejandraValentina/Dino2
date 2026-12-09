import copy
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
BASE = ROOT / "evidence" / "v4-2t-stage13" / "speed-sweep" / "L40mm-15000rpm.dino2"
OUT = ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-refinement" / "configs"

VARIANTS = {
    "E96": {"expansion_cells": 96},
    "E192": {"expansion_cells": 192},
    "I48": {"intake_cells": 48},
    "I96": {"intake_cells": 96},
    "T16": {"transfer_cells": 16},
    "T32": {"transfer_cells": 32},
    "J192-96-32": {"expansion_cells": 192, "intake_cells": 96, "transfer_cells": 32},
    "DT2": {"step_scale": 0.5},
    "DT4": {"step_scale": 0.25},
    "J192-96-32-DT2": {
        "expansion_cells": 192,
        "intake_cells": 96,
        "transfer_cells": 32,
        "step_scale": 0.5,
    },
}


def apply(project, spec):
    current = project["project"]["current"]
    if "expansion_cells" in spec:
        current["expansion"]["cells"] = spec["expansion_cells"]
    if "intake_cells" in spec:
        current["intakeDuct"]["cells"] = spec["intake_cells"]
    if "transfer_cells" in spec:
        for path in current["independentTransfers"]["paths"]:
            path["geometry"]["cells"] = spec["transfer_cells"]
    if "step_scale" in spec:
        current["numerics"]["maximumStepDeg"] = round(
            current["numerics"]["maximumStepDeg"] * spec["step_scale"], 12
        )
    current["speeds"] = {"start": 15000, "end": 15000, "step": 1000}


def main():
    base = json.loads(BASE.read_text(encoding="utf-8"))
    OUT.mkdir(parents=True, exist_ok=True)
    manifest = []
    for name, spec in VARIANTS.items():
        project = copy.deepcopy(base)
        apply(project, spec)
        path = OUT / f"L40mm-15000rpm-{name}.dino2"
        path.write_text(json.dumps(project, indent=2) + "\n", encoding="utf-8")
        current = project["project"]["current"]
        manifest.append(
            {
                "variant": name,
                "file": path.name,
                "expansion_cells": current["expansion"]["cells"],
                "intake_cells": current["intakeDuct"]["cells"],
                "transfer_cells": current["independentTransfers"]["paths"][0]["geometry"]["cells"],
                "maximum_step_deg": current["numerics"]["maximumStepDeg"],
                "courant": current["numerics"]["courant"],
            }
        )
    manifest_path = OUT / "manifest.csv"
    keys = list(manifest[0])
    with manifest_path.open("w", encoding="utf-8", newline="") as f:
        f.write(",".join(keys) + "\n")
        for row in manifest:
            f.write(",".join(str(row[k]) for k in keys) + "\n")
    print(f"wrote {len(manifest)} variants to {OUT}")


if __name__ == "__main__":
    main()
