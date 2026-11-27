"""Reconstruct factorial contrasts from the preserved Stage 15 runs."""
import csv
from itertools import combinations
from pathlib import Path


def main():
    evidence = Path(__file__).resolve().parents[1] / "evidence"
    sources = [
        "factorial-access-mix-wall-s1-t1.csv",
        "factorial-access-mix-wall-s2-t1.csv",
        "factorial-access-mix-wall-s2-t0_5.csv",
    ]
    names = ("access", "mixing", "wall")
    metrics = ("shaft_power_w", "fresh_retained_kg", "peak_pressure_pa", "peak_temperature_k",
               "ambient_wall_heat_j")
    contrasts = {}
    for source in sources:
        with (evidence / "stage15-final" / "campaigns" / source).open(newline="", encoding="utf-8-sig") as stream:
            rows = list(csv.DictReader(stream))
        levels = {
            (int(row["access_level"]), int(float(row["mixing_time_ms"]) > .2), int(row["wall_level"])): row
            for row in rows
        }
        if len(rows) != 8 or len(levels) != 8 or any(row["status"] != "Periodic" for row in rows):
            raise ValueError(f"Incomplete periodic factorial: {source}")
        for count in range(1, 4):
            for factors in combinations(range(3), count):
                label = "*".join(names[index] for index in factors)
                for metric in metrics:
                    # Differences of differences, averaged over the levels not in the contrast.
                    effect = sum((-1)**sum(level[index] == 0 for index in factors) * float(row[metric])
                                 for level, row in levels.items()) / 2**(3 - count)
                    contrasts.setdefault((label, metric), []).append(effect)
    output = evidence / "stage15-acoustic" / "factorial-interactions.csv"
    with output.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(("factor", "output", "space1_time1", "space2_time1", "space2_time0_5",
                         "envelope_min", "envelope_max", "spatial_change", "temporal_change"))
        for (label, metric), values in contrasts.items():
            coarse, spatial, temporal = values
            writer.writerow((label, metric, *values, min(values), max(values),
                             spatial - coarse, temporal - spatial))


if __name__ == "__main__":
    main()
