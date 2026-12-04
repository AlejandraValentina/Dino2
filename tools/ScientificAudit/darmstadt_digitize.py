"""Digitize TU Darmstadt's mean cylinder pressure trace from Workshop Figure 1."""
import argparse
import csv
import hashlib
from pathlib import Path
from statistics import median

from PIL import Image


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("figure", type=Path)
parser.add_argument("output", type=Path)
args = parser.parse_args()
digest = hashlib.sha256(args.figure.read_bytes()).hexdigest()
if digest != "f98803d3a4ecc6a5ef72cfef1e30be3da693764ffc5f78804c8bd36a8a0d36cf":
    raise ValueError("Figure differs from the raster used to calibrate the axes")

figure = Image.open(args.figure).convert("RGB")
x_left, x_right = 554.5, 820.0
y_zero, y_fifteen = 133.5, 34.0
with args.output.open("w", newline="", encoding="utf-8") as stream:
    writer = csv.writer(stream)
    writer.writerow(("angle_deg_atdc", "pressure_bar", "raster_reading_bar", "raster_angle_deg"))
    for x in range(644, 723):
        candidates = [y for y in range(40, 130) if max(figure.getpixel((x, y))) < 120]
        if not candidates:
            raise ValueError(f"No dark trace pixels in column {x}")
        y = median(candidates)
        angle = 720 * (x - x_left) / (x_right - x_left) - 360
        pressure = 15 * (y_zero - y) / (y_zero - y_fifteen)
        writer.writerow((f"{angle:.6f}", f"{pressure:.6f}", "0.15", "1.4"))
