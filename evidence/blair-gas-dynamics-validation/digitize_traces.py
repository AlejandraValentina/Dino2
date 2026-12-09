"""Coarse digitization of Blair (1996) QUB-SP pressure traces, Figs. 2.29
(station 1, outflow) and 2.32 (station 1, inflow), from the scanned PDF
in docs/investigacion/pdf/2StrokeDesign.pdf (300 dpi renders).

Method: locate the plot box from long axis lines; calibrate axes from
tick strokes (linear fit); track the inked curve column-by-column with
slope prediction. The printed figures superimpose MEASURED and GPB
CALCULATED traces which nearly coincide; the extraction therefore
represents their envelope/centroid, NOT a separation of the two.
Uncertainties: pressure ratio +/-0.01 (line width ~3 px ~0.004, tick-fit
residuals, meas/calc separation <=0.01 in the return-wave region);
time +/-0.2 ms. Validate against text scalars printed in Blair:
outflow st1 peak 1.308 @0.00384 s, return extremum time 0.0382 s;
inflow st1 minimum 0.864 @0.004 s, return time 0.0383 s.
Box coordinates below were detected from axis-line projections on the
same renders (see 01-documentacion-blair.md).
"""
import csv, io, os
import numpy as np
import pymupdf
from PIL import Image

PDF = os.path.join(os.path.dirname(__file__), "..", "..", "docs", "investigacion", "pdf", "2StrokeDesign.pdf")
OUT = os.path.dirname(__file__)

def render(page_idx, cf):
    doc = pymupdf.open(PDF)
    page = doc[page_idx]; r = page.rect
    clip = pymupdf.Rect(r.width*cf[0], r.height*cf[1], r.width*cf[2], r.height*cf[3])
    pix = page.get_pixmap(dpi=300, clip=clip)
    return np.array(Image.open(io.BytesIO(pix.tobytes("png"))).convert("L"))

def linfit(xs, ys):
    A = np.vstack([np.asarray(xs, float), np.ones(len(xs))]).T
    m, b = np.linalg.lstsq(A, np.asarray(ys, float), rcond=None)[0]
    return m, b

def ticks_strip(dark, sl, axis, lo, hi, minrun=8):
    sums = dark[sl].sum(axis=1) if axis == "y" else dark[sl].sum(axis=0)
    idx = list(range(lo, hi)); out = []; i = 0
    # sums indexed over the strip's long dimension; slice window first
    w = sums[lo:hi]
    j = 0
    while j < len(w):
        if w[j] >= minrun:
            k = j
            while k < len(w) and w[k] >= minrun: k += 1
            out.append(lo + (j + k) // 2); j = k
        else:
            j += 1
    return out

def extract(name, page_idx, cf, box, ylab, x_major_cols, xlab, y0_guess_ratio=1.0):
    dark = render(page_idx, cf) < 180
    x0, x1, y0, y1 = box
    yt = ticks_strip(dark, (slice(None), slice(x0-30, x0-2)), "y", y0, y1)
    # tick labels include box edges; take the len(ylab) ticks with tick-like rows (edges included)
    yt = yt[:len(ylab)]
    my, by = linfit(yt, ylab)
    mx, bx = linfit(x_major_cols, xlab)
    y_one = (y0_guess_ratio - by) / my
    track = {}; ycur = y_one; slope = 0.0
    for x in range(x0+5, x1-2):
        col = np.where(dark[y0+3:y1-2, x])[0] + y0 + 3
        if len(col):
            d = np.abs(col - (ycur + slope))
            k = int(np.argmin(d))
            if d[k] <= 40:
                slope = 0.7*slope + 0.3*(float(col[k]) - ycur)
                ycur = float(col[k])
        track[x] = ycur
    ts = np.array([mx*x + bx for x in track]); rs = np.array([my*track[x] + by for x in track])
    knots = []
    for tc in np.arange(0, 0.0601, 0.0005):
        sel = np.abs(ts - tc) <= 0.00025
        if sel.sum(): knots.append((round(float(tc), 5), round(float(np.median(rs[sel])), 4)))
    path = os.path.join(OUT, name)
    with open(path, "w", newline="") as f:
        w = csv.writer(f); w.writerow(["t_s", "pressure_ratio_digitized_fig_superposition_meas_calc", "sigma_ratio", "sigma_t_s"])
        for t, p in knots: w.writerow([t, p, 0.01, 0.0002])
    imax = int(np.argmax(rs)); imin = int(np.argmin(rs))
    print(name, "yaxticks", yt, "fit my,by=", round(my,7), round(by,4), "mx,bx=", mx, bx)
    print("  max", round(float(rs[imax]),4), "at", round(float(ts[imax]),5), "| min", round(float(rs[imin]),4), "at", round(float(ts[imin]),5), "| wrote", path)
    return knots

if __name__ == "__main__":
    # Fig. 2.29 (printed p.173, PDF index 194, crop lower figure), box detected at 300 dpi
    extract("fig229-station1-outflow-digitized.csv", 194, (0.12, 0.50, 0.94, 0.90),
            box=(588, 1763, 631, 1134), ylab=[1.4,1.3,1.2,1.1,1.0,0.9,0.8,0.7],
            x_major_cols=[589,785,977,1176,1368,1568,1761], xlab=[0,0.01,0.02,0.03,0.04,0.05,0.06])
    # Fig. 2.32 (printed p.176, PDF index 196, crop lower figure);
    # x majors detected from tick strip at 564,763,954,1151,1344,1545,1736
    extract("fig232-station1-inflow-digitized.csv", 196, (0.12, 0.52, 0.94, 0.92),
            box=(563, 1738, 580, 1082), ylab=[1.2,1.1,1.0,0.9,0.8],
            x_major_cols=[564,763,954,1151,1344,1545,1736], xlab=[0,0.01,0.02,0.03,0.04,0.05,0.06])
