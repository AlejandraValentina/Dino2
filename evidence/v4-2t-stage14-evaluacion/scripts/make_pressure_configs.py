import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
REFINE = ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-refinement" / "configs"
OUT = ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-pressure" / "configs"

SOURCES = {
    "Base-P1": ROOT / "evidence" / "v4-2t-stage13" / "speed-sweep" / "L40mm-15000rpm.dino2",
    "E96-P1": REFINE / "L40mm-15000rpm-E96.dino2",
    "E192-P1": REFINE / "L40mm-15000rpm-E192.dino2",
    "J192-96-32-P1": REFINE / "L40mm-15000rpm-J192-96-32.dino2",
}

PRESSURE_STEP_DEG = 1.0


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    manifest = []
    for name, source in SOURCES.items():
        project = json.loads(source.read_text(encoding="utf-8"))
        current = project["project"]["current"]
        current["numerics"]["pressureSampleStepDeg"] = PRESSURE_STEP_DEG
        path = OUT / f"L40mm-15000rpm-{name}.dino2"
        path.write_text(json.dumps(project, indent=2) + "\n", encoding="utf-8")
        manifest.append(
            {
                "variant": name,
                "file": path.name,
                "source": str(source.relative_to(ROOT)).replace("\\", "/"),
                "source_sha256": digest(source),
                "config_sha256": digest(path),
                "expansion_cells": current["expansion"]["cells"],
                "intake_cells": current["intakeDuct"]["cells"],
                "transfer_cells": current["independentTransfers"]["paths"][0]["geometry"]["cells"],
                "maximum_step_deg": current["numerics"]["maximumStepDeg"],
                "courant": current["numerics"]["courant"],
                "pressure_sample_step_deg": PRESSURE_STEP_DEG,
            }
        )
    manifest_path = OUT / "manifest.csv"
    keys = list(manifest[0])
    with manifest_path.open("w", encoding="utf-8", newline="") as f:
        f.write(",".join(keys) + "\n")
        for row in manifest:
            f.write(",".join(str(row[k]) for k in keys) + "\n")
    print(f"wrote {len(manifest)} configs to {OUT}")


if __name__ == "__main__":
    main()
