"""Exhaust pressure at the Fig. 5.32 transducer plane (100 mm) vs digitized measured knots."""
import csv, glob, math, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
RUNS = os.path.join(HERE, "runs")

def num(x):
    try: return float(x)
    except Exception: return None

dig = [r for r in csv.DictReader(open(os.path.join(ROOT, "evidence/blair-engine-gas-dynamics-validation/cartwright-digitized.csv")))
       if r["quantity"] == "fig532_exhaust_at_transducer_100mm"]

def interp(series, angle):
    for (a0, p0), (a1, p1) in zip(series, series[1:]):
        if a0 <= angle <= a1:
            f = 0 if a1 == a0 else (angle - a0) / (a1 - a0)
            return p0 + f * (p1 - p0)
    return float("nan")

for label in ("cart-D-Historical", "cart-D-Scre", "cart-D-Yamaha6", "cart-C-Scre", "cart-C-Historical"):
    pp = os.path.join(RUNS, f"{label}-presion.csv")
    if not os.path.exists(pp): print(label, "NO PRESION"); continue
    prows = [r for r in csv.DictReader(open(pp, encoding="utf-8", errors="replace")) if num(r.get("distance_from_exhaust_port_m")) is not None]
    dists = sorted(set(float(r["distance_from_exhaust_port_m"]) for r in prows))
    d100 = min(dists, key=lambda d: abs(d - 0.1))
    exh = [(float(r["angle_from_tdc_deg"]), float(r["pressure_pa"])) for r in prows if float(r["distance_from_exhaust_port_m"]) == d100]
    errs = []
    for drow in dig:
        a = float(drow["angle_deg_atdc"])
        sim = interp(exh, a if a >= 81 else a + 360) / 101325.0
        if sim == sim: errs.append(sim - float(drow["value"]))
    rmse = math.sqrt(sum(e * e for e in errs) / len(errs))
    print(f"{label}: plane={d100*1000:.0f}mm bias={sum(errs)/len(errs):+.3f} RMSE={rmse:.3f} n={len(errs)} (pressure ratio units, sigma~0.08)")
