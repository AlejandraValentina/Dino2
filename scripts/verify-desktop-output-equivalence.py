"""Compare scientific exports from certified and redesigned Desktop runs."""
from argparse import ArgumentParser
import csv
import json
from pathlib import Path


def payload(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        header, *rows = csv.reader(line for line in stream if not line.startswith("#"))
    columns = [index for index, name in enumerate(header) if name != "elapsed_ms"]
    return [[row[index] for index in columns] for row in [header, *rows]]


def physical(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def scientific(value):
    if isinstance(value, dict):
        volatile = {"elapsedMilliseconds", "calibratedConfigurationPath", "inputSha256"}
        return {key: scientific(item) for key, item in value.items() if key not in volatile}
    if isinstance(value, list):
        return [scientific(item) for item in value]
    return value


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("baseline_desktop", type=Path)
    parser.add_argument("redesign_desktop", type=Path)
    parser.add_argument("baseline_portable", type=Path)
    parser.add_argument("redesign_portable", type=Path)
    args = parser.parse_args()
    data = {}
    csv_files = ("ui-results.csv", "4t-ui.csv", "4t-ui.comparison.csv", "muscl.trace.csv", "audit-export.csv",
                 "audit-export.trace.csv", "multi-ui-cycle.csv", "multi2t-ui-cycle.csv")
    for name in csv_files:
        original, current = [payload(root / name) for root in (args.baseline_desktop, args.redesign_desktop)]
        assert len(original) > 1 and original == current, name
        data[name] = {"rows": len(current) - 1, "exact": True}
    name = "calibration-physical-ui.json"
    original, current = [physical(root / name) for root in (args.baseline_desktop, args.redesign_desktop)]
    assert scientific(original) == scientific(current), name
    data[name] = {"objective": current["optimization"]["weightedObjective"], "solverRuns": current["solverEvaluations"]}
    for case in ("physical-2t-adapter", "physical-4t-friction", "physical-multi-2t-adapter", "physical-multi-4t-adapter"):
        for kind in ("truth", "result", "refinement"):
            name = f"{case}-{kind}.json"
            original, current = [physical(root / name) for root in (args.baseline_portable, args.redesign_portable)]
            assert scientific(original) == scientific(current), name
        data[case] = {"truth": "exact", "result": "exact", "refinement": "exact"}
    print(json.dumps(data, indent=2))


if __name__ == "__main__":
    main()
