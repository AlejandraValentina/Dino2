#!/usr/bin/env python3
"""Compare angular traces and spatial pressure fields for 12/24/48-cell runs."""
import csv
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parent / "runs"
OUT = Path(__file__).resolve().parent / "CONVERGENCIA_ONDAS.csv"
LEVELS = (12, 24, 48, 96)


def load_rows(path):
    with path.open(newline="", encoding="utf-8-sig") as f:
        return list(csv.DictReader(f))


def interp(xs, ys, x):
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    lo, hi = 0, len(xs) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        if xs[mid] <= x:
            lo = mid
        else:
            hi = mid
    q = (x - xs[lo]) / (xs[hi] - xs[lo])
    return ys[lo] * (1 - q) + ys[hi] * q


def pressure_data(n):
    groups = {}
    for row in load_rows(ROOT / f"all-cfl-{n}-cfl-0.44-presion-conductos.csv"):
        groups.setdefault((float(row["angle_deg"]), row["duct"]), []).append(
            (float(row["x_m"]), float(row["pressure_pa"]))
        )
    result = {}
    for (angle, duct), values in groups.items():
        result.setdefault(angle, {})[duct] = sorted(values)
    return result


def trace_data(n):
    rows = load_rows(ROOT / f"all-cfl-{n}-cfl-0.44-traza-cilindro.csv")
    return {float(r["angle_deg"]): r for r in rows}


def bracket(values, x):
    lo, hi = 0, len(values) - 1
    while hi - lo > 1:
        mid = (lo + hi) // 2
        if values[mid] <= x:
            lo = mid
        else:
            hi = mid
    q = (x - values[lo]) / (values[hi] - values[lo]) if values[hi] != values[lo] else 0
    return values[lo], values[hi], q


def pressure_at(data, angle, duct, x):
    angles = sorted(data)
    a0, a1, q = bracket(angles, angle)
    def at_frame(a):
        points = data[a][duct]
        return interp([v[0] for v in points], [v[1] for v in points], x)
    return at_frame(a0) * (1 - q) + at_frame(a1) * q


def rms(values):
    return math.sqrt(sum(v * v for v in values) / len(values)) if values else math.nan


out = []
for low, high in zip(LEVELS, LEVELS[1:]):
    a, b = pressure_data(low), pressure_data(high)
    low_angles, high_angles = sorted(a), sorted(b)
    common_angles = [angle for angle in low_angles if high_angles[0] <= angle <= high_angles[-1]]
    for duct in sorted(set.intersection(*(set(frames) for frames in a.values())) &
                       set.intersection(*(set(frames) for frames in b.values()))):
        errors, reference = [], []
        for angle in common_angles:
            coarse = a[angle][duct]
            for x, p in coarse:
                errors.append(pressure_at(b, angle, duct, x) - p)
                reference.append(p)
        center_x = sum(v[0] for v in a[common_angles[0]][duct]) / len(a[common_angles[0]][duct])
        wave_a = [interp([v[0] for v in a[angle][duct]], [v[1] for v in a[angle][duct]], center_x)
                  for angle in common_angles]
        wave_b = [pressure_at(b, angle, duct, center_x) for angle in common_angles]
        peak_a, peak_b = common_angles[wave_a.index(max(wave_a))], common_angles[wave_b.index(max(wave_b))]
        phase_lag = peak_b - peak_a
        while phase_lag > 180:
            phase_lag -= 360
        while phase_lag < -180:
            phase_lag += 360
        out.append({"comparison": f"{low}-{high}", "quantity": f"pressure:{duct}",
                    "samples": len(errors), "rms_difference": rms(errors),
                    "rms_relative_percent": 100 * rms(errors) / rms(reference),
                    "max_abs_difference": max(map(abs, errors)) if errors else math.nan,
                    "angular_peak_lag_deg": phase_lag})

    ta, tb = trace_data(low), trace_data(high)
    angles = [x for x in sorted(ta) if min(tb) <= x <= max(tb)]
    for field in ("cylinder_pressure_pa", "crankcase_pressure_pa", "transfer_A_kg_s",
                  "transfer_B_kg_s", "sr", "displacement_zone_kg"):
        va = [float(ta[x][field]) for x in angles]
        other_angles = sorted(tb)
        vb = []
        for x in angles:
            x0, x1, q = bracket(other_angles, x)
            y0, y1 = float(tb[x0][field]), float(tb[x1][field])
            vb.append(y0 * (1 - q) + y1 * q)
        err = [y - x for x, y in zip(va, vb)]
        scale = rms(va)
        out.append({"comparison": f"{low}-{high}", "quantity": field, "samples": len(err),
                    "rms_difference": rms(err),
                    "rms_relative_percent": 100 * rms(err) / scale if scale else math.nan,
                    "max_abs_difference": max(map(abs, err)) if err else math.nan,
                    "angular_peak_lag_deg": angles[max(range(len(vb)), key=vb.__getitem__)] -
                        angles[max(range(len(va)), key=va.__getitem__)] if field.endswith("pressure_pa") else ""})

with OUT.open("w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=out[0].keys())
    writer.writeheader()
    writer.writerows(out)
print(f"Wrote {OUT} ({len(out)} comparisons)")
