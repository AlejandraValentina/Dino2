"""Second-stage trace analysis: zone inventory extremes (incl. X30), indicator harmonisation
candidates from curva ledgers, and Hohenberg heat-allocation estimate (bulk-only vs
volume-weighted mean temperature)."""
import csv, glob, json, math, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
RUNS = os.path.join(HERE, "runs")

def read_trace(label):
    fs = glob.glob(os.path.join(RUNS, f"{label}-traza*.csv"))
    if not fs: return []
    out = []
    for r in csv.DictReader(open(fs[0], encoding="utf-8")):
        try: float(r.get("angle_from_tdc_deg"))
        except Exception: continue
        out.append(r)
    return out

def f(r, k):
    try: return float(r.get(k))
    except Exception: return float("nan")

print("=== Zone inventory extremes ===")
for label in ("cart-D-Scre", "cart-D-Yamaha6", "cart-C-Scre", "x30-Senior-11500-Scre", "x30-Senior-8500-Scre",
              "x30-Senior-13500-Scre", "x30-Junior-11500-Scre", "x30-Senior-11500-Yamaha6"):
    rows = read_trace(label)
    if not rows: print(label, "NO TRACE"); continue
    ang = [f(r, "angle_from_tdc_deg") for r in rows]
    disp = [f(r, "blair_displacement_mass_kg") for r in rows]
    tot = [f(r, "total_cylinder_kg") for r in rows]
    pairs = [(a, d, t) for a, d, t in zip(ang, disp, tot) if not math.isnan(d)]
    if not pairs: print(label, "no blair columns"); continue
    mono = all(pairs[i + 1][1] >= pairs[i][1] - 1e-12 for i in range(len(pairs) - 1))
    bulkmin = min((t - d, a) for a, d, t in pairs)
    dispmax = max((d, a) for a, d, t in pairs)
    print(f"{label}: mono={mono} dispPeak={dispmax[0]*1e6:.1f}mg@{dispmax[1]:.0f} bulkMin={bulkmin[0]*1e6:.1f}mg@{bulkmin[1]:.0f} disp@last={pairs[-1][1]*1e6:.1f}mg n={len(pairs)}")

print("\n=== Indicator harmonisation (from curva ledgers) ===")
audit = {r["case"]: r for r in csv.DictReader(open(os.path.join(HERE, "audit-results.csv")))}
def ev(r, k):
    try: return float(r.get(k))
    except Exception: return float("nan")
def extra(r, k):
    v = r.get(k)
    if v not in (None, ""):
        try: return float(v)
        except Exception: pass
    try: return float(json.loads(r.get("curva_extra") or "{}").get(k))
    except Exception: return float("nan")

ENG = {"cart": (11.5, 17.714770), "x30-Senior": (12.77842460945, 13.749684165073793),
       "x30-Junior": (12.77842460945, 13.749684165073793)}
def engine_of(case):
    if case.startswith("cart"): return "cart"
    return "-".join(case.split("-")[:2])
out_rows = []
cases = [c for c in sorted(audit) if ("Historical" not in c and "mesh" not in c and "step" not in c)]
for case in cases:
    r = audit[case]
    afr, cr = ENG[engine_of(case)]
    trap = ev(r, "fresh_trapped_kg"); dele = ev(r, "fresh_delivered_kg")
    tret = ev(r, "fresh_transfer_return_kg"); eret = ev(r, "fresh_exhaust_return_kg")
    eout = ev(r, "fresh_exhaust_out_kg"); fuel = extra(r, "fuel_supplied_kg")
    metered = fuel * (1 + afr) if not math.isnan(fuel) else float("nan")
    cand = {
        "TE_exported": ev(r, "trapping_efficiency"),
        "TE_per_transfer": ev(r, "trapping_per_transfer_delivery"),
        "TE_netSupply": trap / (dele - tret + eret) if dele - tret + eret > 0 else float("nan"),
        "TE_metered": trap / metered if metered > 0 else float("nan"),
        "TE_O2analogue": 1 - (eout - eret) / metered if metered > 0 else float("nan"),
        "CE_exported": ev(r, "charging_efficiency"),
        "CE_book15": ev(r, "charging_efficiency") * (cr - 1) / cr,
        "SE": ev(r, "scavenging_efficiency"),
        "DR": ev(r, "delivery_ratio"),
    }
    out_rows.append({"case": case, **{k: round(v, 4) for k, v in cand.items()}})
    print(f"{case:34s} " + " ".join(f"{k}={v:.3f}" for k, v in cand.items()))
with open(os.path.join(HERE, "indicators.csv"), "w", newline="") as fh:
    w = csv.DictWriter(fh, fieldnames=list(out_rows[0].keys())); w.writeheader(); w.writerows(out_rows)

print("\n=== Hohenberg heat allocation estimate (Cartwright D-Scre) ===")
rows = read_trace("cart-D-Scre")
Vd = math.pi / 4 * 0.056 ** 2 * 0.0506
Vc = Vd / (17.714770 - 1)
Ap = math.pi / 4 * 0.056 ** 2
B = 0.056
Tw = 473.0
mean_speed = 2 * 0.0506 * 11740 / 60
def hcoef(V, p, T):
    return 130 * V ** -0.06 * (p / 1e5) ** 0.8 * T ** -0.4 * (mean_speed + 1.4) ** 0.8
def wetted(V):
    x = max(0.0, (V - Vc) / Ap)
    return 2 * Ap + math.pi * B * (x + Vc / Ap)
ang = [f(r, "angle_from_tdc_deg") for r in rows]
dt = [(a - ang[0]) / 360.0 / (11740 / 60.0) for a in ang]
Qb = Qm = 0.0
for i in range(1, len(rows)):
    if not (81 <= ang[i] <= 342): continue
    V = f(rows[i], "v_cylinder_m3"); p = f(rows[i], "p_cylinder_pa")
    tb = f(rows[i], "t_cylinder_k"); tk = f(rows[i], "t_crankcase_k")
    disp = f(rows[i], "blair_displacement_mass_kg"); tot = f(rows[i], "total_cylinder_kg")
    if math.isnan(disp) or tot <= 0: continue
    mb = tot - disp
    vd_frac = (disp / tk) / (disp / tk + mb / tb)
    tmean = vd_frac * tk + (1 - vd_frac) * tb
    A = wetted(V); dtt = dt[i] - dt[i - 1]
    Qb += hcoef(V, p, tb) * A * (tb - Tw) * dtt
    Qm += hcoef(V, p, tmean) * A * (tmean - Tw) * dtt
r = audit["cart-D-Scre"]
print(f"Q with T_bulk over EVO..SOC = {Qb:.1f} J (solver wall_heat_j = {extra(r,'wall_heat_j'):.1f} J)")
print(f"Q with T_mean(volume-weighted) = {Qm:.1f} J   ratio mean/bulk = {Qm/Qb if Qb else float('nan'):.3f}")
print("(proxy: displacement temperature approximated by crankcase temperature; h same Hohenberg form)")
