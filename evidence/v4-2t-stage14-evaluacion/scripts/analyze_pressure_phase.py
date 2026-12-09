import csv
import json
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

ROOT = Path(__file__).resolve().parents[3]
RUNS = ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-pressure" / "runs"
OUT = ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-pressure" / "analysis"
REFERENCE = "E192-P1"
VARIANTS = ["Base-P1", "E96-P1", "E192-P1", "J192-96-32-P1"]
GRID_STEP_DEG = 0.25
EVO_DEG = 82.371658768201
WINDOWS = {
    0.10: ((EVO_DEG + 20, EVO_DEG + 45), (EVO_DEG + 5, EVO_DEG + 20)),
    0.23: ((EVO_DEG + 30, EVO_DEG + 55), (EVO_DEG + 10, EVO_DEG + 35)),
    0.30: ((EVO_DEG + 38, EVO_DEG + 55), (EVO_DEG + 25, EVO_DEG + 50)),
}
CURVE_PAIRS = {
    "Base-P1": (
        ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-reference" / "baseline-15000-curve.csv",
        RUNS / "L40mm-15000rpm-Base-P1-curve.csv",
    ),
    "E96-P1": (
        ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-refinement" / "runs" / "L40mm-15000rpm-E96-curve.csv",
        RUNS / "L40mm-15000rpm-E96-P1-curve.csv",
    ),
    "E192-P1": (
        ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-refinement" / "runs" / "L40mm-15000rpm-E192-curve.csv",
        RUNS / "L40mm-15000rpm-E192-P1-curve.csv",
    ),
    "J192-96-32-P1": (
        ROOT / "evidence" / "v4-2t-stage14-evaluacion" / "e0-refinement" / "runs" / "L40mm-15000rpm-J192-96-32-curve.csv",
        RUNS / "L40mm-15000rpm-J192-96-32-P1-curve.csv",
    ),
}


def load(path):
    by_angle = {}
    with path.open(encoding="utf-8") as stream:
        rows = csv.DictReader(line for line in stream if not line.startswith("#"))
        for row in rows:
            angle = float(row["angle_from_tdc_deg"])
            by_angle.setdefault(angle, []).append(
                (float(row["distance_from_exhaust_port_m"]), float(row["pressure_pa"]))
            )
    angles = np.array(sorted(by_angle))
    frames = [np.array(sorted(by_angle[angle])) for angle in angles]
    distances = frames[0][:, 0]
    pressures = np.array([frame[:, 1] for frame in frames])
    return angles, distances, pressures


def station_signal(data, target, grid):
    angles, distances, pressures = data
    if not distances[0] <= target <= distances[-1]:
        raise ValueError(f"station {target} outside {distances[0]}..{distances[-1]}")
    values = np.array([np.interp(target, distances, frame) for frame in pressures])
    return np.interp(grid, angles, values)


def extreme(grid, signal, window, maximum):
    mask = (grid >= window[0]) & (grid <= window[1])
    values = signal[mask]
    index = int(np.argmax(values) if maximum else np.argmin(values))
    return float(grid[mask][index]), float(values[index])


def data_lines(path):
    return [line for line in path.read_text(encoding="utf-8").splitlines() if not line.startswith("#")]


def sampling_stats(path):
    rows = 0
    angles = set()
    distances = set()
    with path.open(encoding="utf-8") as stream:
        for row in csv.DictReader(line for line in stream if not line.startswith("#")):
            rows += 1
            angles.add(float(row["angle_from_tdc_deg"]))
            distances.add(float(row["distance_from_exhaust_port_m"]))
    ordered = sorted(angles)
    gaps = np.diff(ordered)
    return {
        "rows": rows,
        "frames": len(ordered),
        "stations": len(distances),
        "min_gap_deg": float(gaps.min()),
        "median_gap_deg": float(np.median(gaps)),
        "max_gap_deg": float(gaps.max()),
    }


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    grid = np.arange(EVO_DEG + 1, EVO_DEG + 359, GRID_STEP_DEG)
    data = {
        name: load(RUNS / f"L40mm-15000rpm-{name}-pressure.csv") for name in VARIANTS
    }
    sampling = {
        name: sampling_stats(RUNS / f"L40mm-15000rpm-{name}-pressure.csv")
        for name in VARIANTS
    }
    consistency = {
        name: {
            "identical": data_lines(reference_path) == data_lines(candidate_path),
            "data_lines": len(data_lines(candidate_path)),
        }
        for name, (reference_path, candidate_path) in CURVE_PAIRS.items()
    }
    metrics = {}
    for name in VARIANTS:
        metrics[name] = {}
        for target, (peak_window, trough_window) in WINDOWS.items():
            signal = station_signal(data[name], target, grid)
            peak_angle, peak_pa = extreme(grid, signal, peak_window, True)
            trough_angle, trough_pa = extreme(grid, signal, trough_window, False)
            metrics[name][target] = {
                "peak_angle_deg": peak_angle,
                "peak_pa": peak_pa,
                "trough_angle_deg": trough_angle,
                "trough_pa": trough_pa,
                "peak_to_peak_pa": peak_pa - trough_pa,
                "rms_vs_E192_pa": float(
                    np.sqrt(np.mean(
                        (signal[(grid >= EVO_DEG + 5) & (grid <= EVO_DEG + 100)] -
                         station_signal(data[REFERENCE], target, grid)[
                             (grid >= EVO_DEG + 5) & (grid <= EVO_DEG + 100)
                         ]) ** 2
                    ))
                ),
            }
    reference = metrics[REFERENCE]
    rows = []
    for name in VARIANTS:
        for target, item in metrics[name].items():
            rows.append({
                "variant": name,
                "distance_m": target,
                **item,
                "peak_shift_vs_E192_deg": item["peak_angle_deg"] - reference[target]["peak_angle_deg"],
                "trough_shift_vs_E192_deg": item["trough_angle_deg"] - reference[target]["trough_angle_deg"],
                "peak_pa_ratio_vs_E192": item["peak_pa"] / reference[target]["peak_pa"],
                "trough_pa_ratio_vs_E192": item["trough_pa"] / reference[target]["trough_pa"],
            })
    with (OUT / "pressure_phase_metrics.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        for row in rows:
            writer.writerow(row)
    with (OUT / "pressure_sampling.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=["variant", *sampling[REFERENCE]])
        writer.writeheader()
        for name, item in sampling.items():
            writer.writerow({"variant": name, **item})
    with (OUT / "curve_consistency.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["variant", "identical", "data_lines"])
        for name, item in consistency.items():
            writer.writerow([name, item["identical"], item["data_lines"]])
    for target in WINDOWS:
        fig, axis = plt.subplots(figsize=(9, 4.5))
        for name in VARIANTS:
            signal = station_signal(data[name], target, grid)
            axis.plot(grid, signal / 1000, label=name, linewidth=1.2)
        axis.set_xlim(EVO_DEG, EVO_DEG + 180)
        axis.set_xlabel("angle from TDC (deg)")
        axis.set_ylabel("pressure (kPa)")
        axis.set_title(f"Exhaust pressure at {target:.2f} m")
        axis.grid(True, alpha=0.3)
        axis.legend()
        fig.tight_layout()
        fig.savefig(OUT / f"pressure_overlay_{target:.2f}m.png", dpi=150)
        plt.close(fig)
    summary = {
        name: {
            "max_abs_peak_shift_deg": max(
                abs(row["peak_shift_vs_E192_deg"]) for row in rows if row["variant"] == name
            ),
            "max_abs_trough_shift_deg": max(
                abs(row["trough_shift_vs_E192_deg"]) for row in rows if row["variant"] == name
            ),
            "max_rms_pa": max(
                row["rms_vs_E192_pa"] for row in rows if row["variant"] == name
            ),
        }
        for name in VARIANTS
    }
    with (OUT / "pressure_phase_summary.json").open("w", encoding="utf-8") as stream:
        json.dump(summary, stream, indent=2)
        stream.write("\n")
    for name, item in summary.items():
        print(name, json.dumps(item, sort_keys=True))


if __name__ == "__main__":
    main()
