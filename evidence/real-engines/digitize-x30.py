"""Digitize the two measured lines in Ortenzi & Bossaglia Fig. 10."""
import argparse
import csv
import hashlib
import math
from pathlib import Path
from statistics import median

import pymupdf

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("pdf", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
digest = hashlib.sha256(args.pdf.read_bytes()).hexdigest()
with pymupdf.open(args.pdf) as document:
    raster = document[17].get_pixmap(matrix=pymupdf.Matrix(2, 2), alpha=False)
    # Axes calibration against the 6500/16500 RPM and 0/25 kW grid.
    x0, x1, y0, y1 = 425, 1012, 1032, 649
    series = {
        "Senior": lambda r, g, b: r > 200 and 80 < g < 220 and r - g > 32 and g - b > 25,
        "Junior": lambda r, g, b: b > 130 and g > 80 and b - r > 50 and g - r > 35,
    }
    with args.output.open("w", encoding="utf-8", newline="") as stream:
        out = csv.writer(stream, lineterminator="\n")
        out.writerow(["engine", "rpm", "bank_power_kw", "torque_derived_nm", "reading_bound_kw",
                      "pixel_x", "pixel_y", "doi", "figure", "source_pdf_sha256", "role"])
        for label, accepts in series.items():
            for rpm in range(6500, 16001, 500):
                x = round(x0 + (x1 - x0) * (rpm - 6500) / 10000)
                neighbors = range(x - 2, x + 3)
                samples = [y for y in range(y1, y0) for px in neighbors if accepts(*raster.pixel(px, y))]
                if not samples:
                    # At some abscissae the authors' model markers cover the measured trace.
                    flanks = []
                    for direction in [-1, 1]:
                        for offset in range(3, 18):
                            px = x + direction * offset
                            visible = [y for y in range(y1, y0) if accepts(*raster.pixel(px, y))]
                            if visible:
                                flanks.append((px, median(visible)))
                                break
                    if len(flanks) == 2:
                        (xa, ya), (xb, yb) = flanks
                        samples = [ya + (yb - ya) * (x - xa) / (xb - xa)]
                if not samples or max(samples) - min(samples) > 15:
                    raise RuntimeError(f"Ambiguous reading {label}: {rpm} RPM {samples}")
                y = median(samples)
                power = 25 * (y0 - y) / (y0 - y1)
                out.writerow([label, rpm, f"{power:.3f}", f"{power * 30000 / (math.pi * rpm):.3f}", .20,
                              x, y, "10.3390/en16134947", 10, digest,
                              "known_anchor" if rpm == 11500 else "held_for_comparison"])
