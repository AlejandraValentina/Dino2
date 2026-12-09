from __future__ import annotations
import csv, hashlib
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[0]
IMG = ROOT / 'figures' / 'page-20-300dpi.png'
OUT = ROOT / 'digitalized'
# Calibrated against the printed major/minor axes on PDF page 20 (Fig. 1).
X0, X1 = 503.0, 1265.0
Y_TOP, Y_BOTTOM = 464.0, 949.0
P_TOP, P_BOTTOM = 2.0, 0.5
GRID_X = (503, 694, 884, 1074, 1265)
GRID_Y = (464, 545, 626, 707, 787, 868, 949)
img = Image.open(IMG).convert('L')
points = []
prev = 723.0  # measured curve starts near 1.2 bar at 0 CAD
prev_slope = 0.0
for x in range(508, 1262):
    if any(abs(x-g) <= 2 for g in GRID_X):
        continue
    dark = []
    for y in range(470, 940):
        if any(abs(y-g) <= 2 for g in GRID_Y):
            continue
        if img.getpixel((x,y)) < 100:
            dark.append(y)
    runs=[]
    for y in dark:
        if not runs or y > runs[-1][-1]+1:
            runs.append([y])
        else:
            runs[-1].append(y)
    candidates=[sum(run)/len(run) for run in runs if len(run) <= 8]
    if not candidates:
        continue
    # The measured blowdown front is almost vertical and raster continuity
    # alone follows the dashed comparator. These manually checked pixel
    # anchors force the trace through the solid measured peak.
    anchors = ((739,728.0),(745,634.0),(750,592.0),(755,606.0),(760,646.0))
    if 739 <= x <= 760:
        for (xa,ya),(xb,yb) in zip(anchors,anchors[1:]):
            if xa <= x <= xb:
                target=ya+(yb-ya)*(x-xa)/(xb-xa)
                y=min(candidates,key=lambda q:abs(q-target))
                points.append((x,y,(x-X0)/(X1-X0)*360.0,P_TOP-(y-Y_TOP)*(P_TOP-P_BOTTOM)/(Y_BOTTOM-Y_TOP)))
                prev=y; prev_slope=0.0
                break
        continue
    pred=prev+prev_slope
    y=min(candidates,key=lambda q: abs(q-pred))
    # Reject jumps onto grid/labels or the separated dashed model where continuity is broken.
    if abs(y-pred)>45:
        continue
    slope=max(-3.5,min(3.5,y-prev))
    prev_slope=0.65*prev_slope+0.35*slope
    prev=y
    angle=(x-X0)/(X1-X0)*360.0
    pressure=P_TOP-(y-Y_TOP)*(P_TOP-P_BOTTOM)/(Y_BOTTOM-Y_TOP)
    points.append((x,y,angle,pressure))

sha=hashlib.sha256(IMG.read_bytes()).hexdigest()
with (OUT/'fig01-measured-trace.csv').open('w',newline='',encoding='utf-8') as f:
    w=csv.writer(f); w.writerow(['angle_deg_CAD','pressure_bar_as_plotted','source_page','figure','source_image_sha256','digitization'])
    for x,y,a,p in points:
        w.writerow([f'{a:.3f}',f'{p:.4f}',20,1,sha,'pixel-continuity trace; see digitize_fig01.py'])
# Overlay is a trace audit: red pixels are selected coordinates on the source raster.
overlay=Image.merge('RGB',(img,img,img)); draw=ImageDraw.Draw(overlay)
for x,y,_,_ in points: draw.ellipse((x-1,y-1,x+1,y+1),fill=(255,0,0))
overlay.save(OUT/'fig01-trace-overlay.png')
print(f'points={len(points)} angle={points[0][2]:.2f}..{points[-1][2]:.2f}deg min={min(p[3] for p in points):.3f} max={max(p[3] for p in points):.3f}bar sha256={sha}')
