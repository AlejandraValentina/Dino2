"""Read fixed pixel picks from the TS125 figures and reproduce travel-time contrasts."""
import argparse
import csv
import hashlib
from pathlib import Path


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("thesis", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
digest = hashlib.sha256(args.thesis.read_bytes()).hexdigest()
if digest != "8f039370320f971ce5e5edf851b3df62bdb2f275d566f97339d97e4bd8a21b4c":
    raise ValueError("Different PDF revision from the one used to pick the points")

# Manual picks from pages 79 and 81 (zero based), rendered at 1.25 pixels per point.
# A 2 px half-width bounds reading/line thickness; it excludes instrument and
# cycle variation. Use the dashed curves exclusively.
axis = {13: (186, 368, 10), 14: (188, 479, 4)}
picks = [
    (14, "rising_105", .10, 206.5, 286.5, 105, 286.5, 7.2),
    (14, "rising_105", .84, 308, 485.5, 105, 485.5, 7.1),
    (14, "rising_105", 1.12, 345, 682, 105, 682, 7.1),
    (14, "incident_crest", .10, 239, 203, 105, 286.5, 7.2),
    (14, "incident_crest", .84, 334, 417, 105, 485.5, 7.1),
    (14, "incident_crest", 1.12, 388, 627, 105, 682, 7.1),
    (13, "returned_A_minimum", .10, 287, 409, 100, 320.5, 3.6),
    (13, "returned_A_minimum", .84, 256, 559, 100, 517.5, 3.65),
]
measurements = {}
with (args.output / "suzuki-figure-points.csv").open("w", newline="", encoding="utf-8") as stream:
    writer = csv.writer(stream)
    writer.writerow(("figure", "feature", "x_m", "x_px", "y_px", "time_ms", "pressure_kPa", "reading_ms", "reading_kPa"))
    for fig, feature, x, xp, yp, p0, yp0, scale_p in picks:
        xp0, xp_tick, tick_ms = axis[fig]
        scale_t = tick_ms / (xp_tick - xp0)
        t = (xp - xp0) * scale_t
        pressure = p0 - (yp - yp0) / scale_p
        measurements[(feature, x)] = (t, pressure)
        writer.writerow((fig, feature, x, xp, yp, t, pressure, 2 * scale_t, 2 / scale_p))


def observed(feature, x):
    return measurements[feature, x][0]


def speed(feature, x0, x1):
    return 1000 * (x1 - x0) / (observed(feature, x1) - observed(feature, x0))


c_forward = speed("rising_105", .10, .84)
c_back = abs(speed("returned_A_minimum", .84, .10))
held_prediction = observed("rising_105", .84) + 1000 * (1.12 - .84) / c_forward
incident_near = observed("incident_crest", .10)
return_at_mouth = incident_near + 1000 * (1.30 - .10) * (1 / c_forward + 1 / c_back)
delta_t_quiet = 1000 * (.6133 * .02) * (1 / c_forward + 1 / c_back)
with (args.output / "suzuki-propagation.csv").open("w", newline="", encoding="utf-8") as stream:
    writer = csv.writer(stream)
    writer.writerow(("metric", "observed", "calculated", "calculated_minus_observed", "unit", "scope"))
    for name, measurement, prediction, scope in (
        ("incident_105_at_1.12m", observed("rising_105", 1.12), held_prediction, "position held out"),
        ("return_A_at_0.10m_geometric", observed("returned_A_minimum", .10), return_at_mouth,
         "conditional on upstream propagation speed; different pulse landmarks"),
        ("return_A_at_0.10m_quiet_increment", observed("returned_A_minimum", .10), return_at_mouth + delta_t_quiet,
         "sensitivity to cold no-flow end correction; not a hot-flow prediction"),
    ):
        writer.writerow((name, measurement, prediction, prediction - measurement, "ms", scope))
    writer.writerow(("forward_speed", "", c_forward, "", "m/s", "two near probes used to identify effective propagation"))
    writer.writerow(("backward_speed", "", c_back, "", "m/s", "two return minima used to identify effective propagation"))
    for x in (.84, 1.12):
        reference = measurements["incident_crest", .10][1]
        actual = measurements["incident_crest", x][1]
        writer.writerow((f"crest_at_{x:.2f}m", actual, reference, reference - actual, "kPa",
                         "unchanged crest as a lossless, pre-shock reference"))
