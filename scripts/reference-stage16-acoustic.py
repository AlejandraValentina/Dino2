"""Reconstruct complex mouth reflection in the certified archived 2T trace."""
from argparse import ArgumentParser
import cmath
import csv
from hashlib import sha256
import json
import math
from pathlib import Path


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("trace", type=Path)
    parser.add_argument("--ka-per-order", type=float, required=True)
    args = parser.parse_args()
    body = args.trace.read_text(encoding="utf-8-sig")
    lines = body.splitlines()
    prefix = "# configuration_SI="
    configuration = json.loads(next(line[len(prefix):] for line in lines if line.startswith(prefix)))
    cylinder = configuration["cylinder"]
    assert cylinder["numerics"]["radiatingExhaust"]
    flanged = cylinder["numerics"]["radiationFlanged"]
    beta, delta = (.5, .8216) if flanged else (.25, .6133)
    base = cylinder["tail"]["pressurePa"]
    reader = csv.DictReader(line for line in lines if not line.startswith("#"))
    samples = []
    for row in reader:
        angle = float(row["angle_from_cylinder1_EVO_deg"])
        if row["cylinder"] != "1" or not 0 <= angle < 360:
            continue
        incident = float(row["incident_acoustic_pressure_Pa"])
        reflected = float(row["exhaust_mouth_pressure_Pa"]) - base - incident
        samples.append((angle, incident, reflected))
    samples.sort()
    wrapped_end = (samples[0][0] + 360, *samples[0][1:])

    def harmonic(channel, order):
        total = 0j
        for left, right in zip(samples, samples[1:] + [wrapped_end]):
            first = left[channel] * cmath.exp(-1j * math.radians(order * left[0]))
            last = right[channel] * cmath.exp(-1j * math.radians(order * right[0]))
            total += (right[0] - left[0]) * (first + last) / 720
        return total

    orders = []
    for order in range(1, math.floor(.25 / args.ka_per_order) + 1):
        incident = harmonic(1, order)
        gamma = harmonic(2, order) / incident
        ka = args.ka_per_order * order
        normalized = 1j * delta * ka / (1 + 1j * beta * ka / delta)
        expected = (normalized - 1) / (normalized + 1)
        orders.append(dict(order=order, ka=ka, incidentPeakPa=2 * abs(incident),
                           reflection=[gamma.real, gamma.imag], expected=[expected.real, expected.imag],
                           complexError=abs(gamma - expected), phaseErrorRad=cmath.phase(gamma / expected),
                           reflectedPowerFraction=abs(gamma)**2))
    threshold = .01 * max(order["incidentPeakPa"] for order in orders)
    for order in orders:
        order["resolvableInThisComparison"] = order["incidentPeakPa"] >= threshold
    print(json.dumps(dict(sourceSha256=sha256(args.trace.read_bytes()).hexdigest(),
                          incidenceThresholdPa=threshold, orders=orders), indent=2))
    assert all(order["complexError"] < 1e-3 and order["reflectedPowerFraction"] <= 1
               for order in orders if order["resolvableInThisComparison"])


if __name__ == "__main__":
    main()
