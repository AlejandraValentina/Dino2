"""Trace-level audit analysis (independent of solver internals beyond exported traces):
SR definitions, zone inventories, protection counterfactual replica (same trace flows,
different outflow routing), wall-heat allocation estimate, ∫p dV / flow cross-checks,
cylinder pressure vs digitized Fig. 5.33, and cycle energy decomposition from curva ledgers.
"""
import csv, glob, json, math, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
RUNS = os.path.join(HERE, "runs")
Vd = math.pi / 4 * 0.056 ** 2 * 0.0506
CR_G = 17.714770
RPM = 11740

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

def trapz(xs, ys):
    return sum(0.5 * (ys[i] + ys[i + 1]) * (xs[i + 1] - xs[i]) for i in range(len(xs) - 1) if not (math.isnan(xs[i]) or math.isnan(ys[i])))

def seconds(rows):
    t0 = f(rows[0], "angle_from_tdc_deg")
    return [(f(r, "angle_from_tdc_deg") - t0) / 360.0 / (RPM / 60.0) for r in rows]

def cross(angles, vals, level):
    for a, v in zip(angles, vals):
        if not math.isnan(v) and v >= level: return a
    return float("nan")

print("=== SR definitions and zone inventories ===")
for label in ("cart-D-Scre", "cart-D-Yamaha6", "cart-D-Historical", "cart-C-Scre"):
    rows = read_trace(label)
    if not rows: print(label, "NO TRACE"); continue
    ang = [f(r, "angle_from_tdc_deg") for r in rows]
    dt = seconds(rows)
    tr = [f(r, "transfer_kg_s") for r in rows]
    tk = [f(r, "t_crankcase_k") for r in rows]
    sr_dino = [f(r, "blair_sr") for r in rows]
    sr_alt = [0.0]
    for i in range(1, len(rows)):
        sr_alt.append(sr_alt[-1] + max(0.0, 0.5 * (tr[i] + tr[i - 1])) * (dt[i] - dt[i - 1]) * 287 * tk[i] / (101325 * Vd))
    disp = [f(r, "blair_displacement_mass_kg") for r in rows]
    tot = [f(r, "total_cylinder_kg") for r in rows]
    fresh = [f(r, "fresh_cylinder_kg") for r in rows]
    evc = min(range(len(rows)), key=lambda i: abs(ang[i] - 279))
    have_disp = any(not math.isnan(v) for v in disp)
    if have_disp:
        bulk = [tot[i] - disp[i] for i in range(len(rows))]
        mono = all(disp[i + 1] >= disp[i] - 1e-12 for i in range(len(disp) - 1))
        print(f"{label}: SRdino={max(v for v in sr_dino if not math.isnan(v)):.3f} SRalt={sr_alt[-1]:.3f} SR1.5={(CR_G-1)/CR_G*sr_alt[-1]:.3f} "
              f"a@0.74 dino={cross(ang, sr_dino, 0.74):.0f} alt={cross(ang, sr_alt, 0.74):.0f} "
              f"disp@EVC={disp[evc]*1e6:.1f}mg dispPk={max(disp)*1e6:.1f}mg bulkMin={min(bulk)*1e6:.1f}mg fresh@EVC={fresh[evc]*1e6:.1f}mg mono={mono}")
    else:
        print(f"{label}: (historical, no zones) SRalt={sr_alt[-1]:.3f} SR1.5={(CR_G-1)/CR_G*sr_alt[-1]:.3f} fresh@EVC={fresh[evc]*1e6:.1f}mg")
    ex = [f(r, "exhaust_out_kg_s") for r in rows]
    pc = [f(r, "p_cylinder_pa") for r in rows]
    vc = [f(r, "v_cylinder_m3") for r in rows]
    print(f"   net flow integral={ (trapz(dt,tr)-trapz(dt,ex))*1e6:+.2f} mg (expect ~0)   int_p_dV={trapz(vc,pc):.2f} J")

print("\n=== Protection counterfactual replica (same trace flows, SCRE) ===")
def plan_scre(sr):
    return (max(0.0, (0.74 - sr) / 0.7399) if sr < 0.74 else 0.0), 0.0

def replica(label, rule, fk=0.95):
    rows = read_trace(label)
    dt = seconds(rows)
    ang = [f(r, "angle_from_tdc_deg") for r in rows]
    tr = [f(r, "transfer_kg_s") for r in rows]
    ex = [f(r, "exhaust_out_kg_s") for r in rows]
    fex = [f(r, "fresh_exhaust_out_kg_s") for r in rows]
    sr = [f(r, "blair_sr") for r in rows]
    Df = Dr = 0.0
    Bf = f(rows[0], "fresh_cylinder_kg"); Br = f(rows[0], "total_cylinder_kg") - Bf
    evc = None
    for i in range(1, len(rows)):
        dtt = dt[i] - dt[i - 1]
        if dtt <= 0: continue
        tin = 0.5 * (max(0.0, tr[i]) + max(0.0, tr[i - 1])); tout = 0.5 * (max(0.0, -tr[i]) + max(0.0, -tr[i - 1]))
        eout = 0.5 * (max(0.0, ex[i]) + max(0.0, ex[i - 1])); ein = 0.5 * (max(0.0, -ex[i]) + max(0.0, -ex[i - 1]))
        fr_in = 0.5 * (max(0.0, -fex[i]) + max(0.0, -fex[i - 1])) if not math.isnan(fex[i]) else 0.0
        y, s = plan_scre(sr[i - 1] if not math.isnan(sr[i - 1]) else 0.0)
        bypass = min(s * tin, eout)
        disp_rate = y * (tin - bypass)
        Df += disp_rate * fk * dtt; Dr += disp_rate * (1 - fk) * dtt
        bulk_in = (tin - bypass) - disp_rate
        Bf += bulk_in * fk * dtt + fr_in * dtt
        Br += bulk_in * (1 - fk) * dtt + max(0.0, ein - fr_in) * dtt
        def deplete(rate):
            nonlocal Bf, Br, Df, Dr
            if rate <= 0: return
            if rule == "protected":
                pools = ["B"]
            else:
                pools = ["B", "D"]
            tot = (Bf + Br) if rule == "protected" else (Bf + Br + Df + Dr)
            if tot <= 0: return
            for p in pools:
                pm = (Bf + Br) if p == "B" else (Df + Dr)
                share = 1.0 if rule == "protected" else pm / tot
                take = min(rate * dtt * share, pm)
                if pm > 0:
                    pf = Bf if p == "B" else Df
                    tf = take * pf / pm
                else:
                    tf = 0.0
                if p == "B": Bf -= tf; Br -= (take - tf)
                else: Df -= tf; Dr -= (take - tf)
        deplete(tout)
        deplete(eout - bypass)
        Bf = max(Bf, 0.0); Br = max(Br, 0.0); Df = max(Df, 0.0); Dr = max(Dr, 0.0)
        if abs(ang[i] - 279) < 0.6: evc = Df + Bf
    return evc

for fk in (0.90, 0.95, 1.0):
    a = replica("cart-D-Scre", "protected", fk); b = replica("cart-D-Scre", "proportional", fk)
    print(f"D-Scre fk={fk}: protected@EVC={a*1e6:.1f}mg proportional={b*1e6:.1f}mg delta={(a-b)*1e6:+.1f}mg ({(a/b-1)*100:+.1f}%)")

print("\n=== Wall-heat allocation estimate (D-Scre trace) ===")
rows = read_trace("cart-D-Scre")
Tw = 473.0
num_bulk = den_mean = 0.0
for r in rows:
    a = f(r, "angle_from_tdc_deg")
    if not (115 <= a <= 340): continue
    tb = f(r, "t_cylinder_k"); tk = f(r, "t_crankcase_k")
    disp = f(r, "blair_displacement_mass_kg"); tot = f(r, "total_cylinder_kg")
    if math.isnan(disp) or tot <= 0: continue
    mb = tot - disp
    vd_frac = (disp / tk) / (disp / tk + mb / tb) if tk > 0 and tb > 0 else 0.0
    tmean = vd_frac * tk + (1 - vd_frac) * tb
    num_bulk += (tb - Tw); den_mean += (tmean - Tw)
print(f"integrated (Tbulk-Tw) vs (Tmean-Tw) ratio over scavenging = {num_bulk/max(den_mean,1e-30):.3f}  (heat-rate proxy, same h)")

print("\n=== Cylinder pressure vs digitized Fig5.33 expansion ===")
dig = [r for r in csv.DictReader(open(os.path.join(ROOT, "evidence/blair-engine-gas-dynamics-validation/cartwright-digitized.csv")))
       if r["quantity"] == "fig533_cylinder_expension_measured" or r["quantity"] == "fig533_cylinder_expansion_measured"]
for label in ("cart-D-Historical", "cart-D-Scre", "cart-D-Yamaha6", "cart-C-Scre"):
    rows = read_trace(label)
    if not rows: continue
    errs = []
    for drow in dig:
        a = float(drow["angle_deg_atdc"]); target = a if a >= 81 else a + 360
        sim = min(rows, key=lambda r: abs(f(r, "angle_from_tdc_deg") - target))
        errs.append(f(sim, "p_cylinder_pa") / 1e5 - float(drow["value"]))
    print(f"{label}: bias={sum(errs)/len(errs):+.2f} bar errs={[round(e, 1) for e in errs]}")

print("\n=== Energy decomposition from curva ledgers ===")
audit = {r["case"]: r for r in csv.DictReader(open(os.path.join(HERE, "audit-results.csv")))}
for label in ("cart-D-Historical", "cart-D-Scre", "cart-C-Scre", "x30-Senior-11500-Scre", "x30-Senior-11500-Historical"):
    r = audit.get(label)
    if not r: continue
    extra = json.loads(r.get("curva_extra") or "{}")
    def e(k):
        try: return float(extra.get(k) or r.get(k) or 0)
        except Exception: return 0.0
    print(f"{label}: Pi={e('pi_w')/1000:.2f}kW shaft={e('p_shaft_w')/1000:.2f}kW Wcyl={e('work_cylinder_j'):.1f}J Wcrank={e('work_crankcase_j'):.1f}J "
          f"wallQ={e('wall_heat_j'):.1f}J fuelSup={e('fuel_supplied_kg')*1e3:.2f}mg fuelBurn={e('fuel_burned_kg')*1e3:.2f}mg "
          f"seedRel={e('cycle_seed_release_j'):.1f}J frozenRel={e('cycle_frozen_release_j'):.1f}J chemIgn={e('chemical_at_ignition_j'):.1f}J "
          f"exhSensNet={e('exhaust_port_sensible_net_j'):.1f}J ductWall={e('duct_wall_heat_into_system_j'):.2f}J sensClos={e('sensible_closure_j'):.2e} "
          f"mechSum={e('mechanical_constant_j')+e('mechanical_pressure_j')+e('mechanical_linear_j')+e('mechanical_quadratic_j'):.1f}J")
