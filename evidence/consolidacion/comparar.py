"""Compare the CLI outputs of identical inputs, excluding execution time and build metadata."""

import argparse
import csv
import json
from pathlib import Path


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        lines = source.readlines()
    metadata = dict(line[2:].rstrip("\r\n").split("=", 1) for line in lines
                    if line.startswith("# ") and "=" in line)
    return metadata, list(csv.DictReader(line for line in lines if not line.startswith("#")))


def compare(current, reference, case, kind):
    current_meta, current_rows = read(current)
    reference_meta, reference_rows = read(reference)
    if len(current_rows) != len(reference_rows) or not current_rows:
        raise ValueError(f"Different row counts for {case} {kind}")
    first = current_rows[0]
    keys = first.keys() & reference_rows[0].keys() - {"elapsed_ms", "wall_clock_ms"}
    field_diff = set()
    for actual, prior in zip(current_rows, reference_rows):
        field_diff.update(key for key in keys if actual[key] != prior[key])
    only_current = first.keys() - reference_rows[0].keys()
    only_reference = reference_rows[0].keys() - first.keys()
    if "provenance" in current_meta and "provenance" in reference_meta:
        new = json.loads(current_meta["provenance"])
        old = json.loads(reference_meta["provenance"])
        identity = ("physicsModel", "physicsRevision", "numericalRevision", "resultSchema", "persistenceFormat", "stateLayoutVersion")
        revisions_match = all(new.get(key) == old.get(key) for key in identity)
    else:
        revisions_match = ""
        new, old = {}, {}
    result = {
        "case": case, "output": kind, "rows": len(current_rows),
        "different_common_fields": " ".join(sorted(field_diff)),
        "current_only_fields": " ".join(sorted(only_current)),
        "reference_only_fields": " ".join(sorted(only_reference)),
        "same_provenance_contract": revisions_match,
        "current_build": new.get("build"), "reference_build": old.get("build"),
    }
    if kind == "curve":
        for metric, fields in {
            "power_w": ("p_shaft_w", "brake_power_W", "Pb_W"),
            "torque_nm": ("t_shaft_nm", "brake_torque_Nm", "Tb_Nm"),
            "energy_j": ("energy_error_j", "energy_residual_J"),
            "wall_heat_j": ("wall_heat_j",),
            "trapping": ("trapping_efficiency",),
            "periodic_error": ("periodic_error",),
        }.items():
            field = next((key for key in fields if key in keys), None)
            pairs = [(float(b[field]), float(a[field])) for b, a in zip(current_rows, reference_rows)
                     if field and b[field] and a[field]]
            result[metric] = pairs[0][0] if pairs else None
            result[f"max_delta_{metric}"] = max((abs(b - a) for b, a in pairs), default=None)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("current", type=Path)
    parser.add_argument("reference", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--reference-label", default="science")
    args = parser.parse_args()
    outputs = []
    for reference in sorted(args.reference.glob(f"*-{args.reference_label}.csv")):
        case = reference.stem.removesuffix(f"-{args.reference_label}")
        current = args.current / f"{case}-integrated.csv"
        outputs.append(compare(current, reference, case, "curve"))
        for path in sorted(args.reference.glob(f"{reference.stem}-*.csv")):
            suffix = path.name.removeprefix(reference.stem)
            paired = current.with_name(current.stem + suffix)
            if paired.exists():
                outputs.append(compare(paired, path, case, "trace" if "trace" in suffix else suffix[1:-4]))
    if not outputs:
        raise ValueError("No matching comparison inputs")
    keys = list(dict.fromkeys(key for row in outputs for key in row))
    with args.output.open("w", encoding="utf-8", newline="") as file:
        writer = csv.DictWriter(file, keys, lineterminator="\n")
        writer.writeheader()
        writer.writerows(outputs)


if __name__ == "__main__":
    main()
