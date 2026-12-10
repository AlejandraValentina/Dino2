"""Replica variant (volume-weighted outflow), peak-pressure phasing, and energy decomposition."""
import csv, glob, json, math, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
RUNS = os.path.join(HERE, "runs")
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

def plan_scre(sr):
    return (max(0.0, (0.74 - sr) / 0.7399) if sr < 0.74 else 0.0), 0.0

def replica(label, rule, fk=0.95):
    rows = read_trace(label)
    ang = [f(r, "angle_from_tdc_deg") for r in rows]
    dt = [(a - ang[0]) / 360.0 / (RPM / 60.0) for a in ang]
    tr = [f(r, "transfer_kg_s") for r in rows]; ex = [f(r, "exhaust_out_kg_s") for r in rows]
    fex = [f(r, "fresh_exhaust_out_kg_s") for r in rows]; sr = [f(r, "blair_sr") for r in rows]
    tk = [f(r, "t_crankcase_k") for r in rows]; tb = [f(r, "t_cylinder_k") for r in rows]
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
        def shares():
            if rule == "protected": return 1.0, 0.0
            if rule == "proportional":
                tot = Bf + Br + Df + Dr
                return ((Bf + Br) / tot, (Df + Dr) / tot) if tot > 0 else (1.0, 0.0)
            # volume-weighted: V ~ m/T at common pressure (displacement temp ~ crankcase tk)
            vb = (Bf + Br) / max(tb[i], 1.0); vd = (Df + Dr) / max(tk[i], 1.0)
            tot = vb + vd
            return (vb / tot, vd / tot) if tot > 0 else (1.0, 0.0)
        def deplete(rate):
            nonlocal Bf, Br, Df, Dr
            if rate <= 0: return
            sb, sd = shares()
            for amt, which in ((rate * dtt * sb, "B"), (rate * dtt * sd, "D")):
                pf = Bf if which == "B" else Df; pr = Br if which == "B" else Dr
                take = min(amt, pf + pr)
                tf = take * pf / (pf + pr) if pf + pr > 0 else 0.0
                if which == "B": Bf -= tf; Br -= (take - tf)
                else: Df -= tf; Dr -= (take - tf)
        deplete(tout); deplete(eout - bypass)
        Bf = max(Bf, 0.0); Br = max(Br, 0.0); Df = max(Df, 0.0); Dr = max(Dr, 0.0)
        if abs(ang[i] - 279) < 0.6: evc = Df + Bf
    return evc

print("=== Protection counterfactuals (same D-Scre flows) ===")
for fk in (0.95,):
    vals = {rule: replica("cart-D-Scre", rule, fk) for rule in ("protected", "proportional", "volume")}
    print(f"fk={fk}: " + "  ".join(f"{k}={v*1e6:.1f}mg" for k, v in vals.items()) +
          f"  prot-vs-vol={(vals['protected']/vals['volume']-1)*100:+.1f}%  prot-vs-prop={(vals['protected']/vals['proportional']-1)*100:+.1f}%")

print("\n=== Peak pressure angle (traza argmax) ===")
for label in ("cart-D-Historical", "cart-D-Scre", "cart-C-Scre"):
    rows = read_trace(label)
    imax = max(range(len(rows)), key=lambda i: f(rows[i], "p_cylinder_pa"))
    print(f"{label}: peak={f(rows[imax],'p_cylinder_pa')/1e5:.1f} bar at {f(rows[imax],'angle_from_tdc_deg')%360:.0f} deg ATDC")

print("\n=== Energy decomposition (curva ledgers, per cycle) ===")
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
for label in ("cart-D-Historical", "cart-D-Scre", "cart-D-Yamaha6", "cart-C-Scre", "x30-Senior-11500-Historical", "x30-Senior-11500-Scre"):
    r = audit.get(label)
    if not r: continue
    cyc_t = 60 / (11740 if label.startswith("cart") else 11500)
    print(f"{label}: Wcyl={extra(r,'work_cylinder_j'):.1f}J Wcrank={extra(r,'work_crankcase_j'):.1f}J "
          f"Qwall={extra(r,'wall_heat_j'):.1f}J Qduct={extra(r,'duct_wall_heat_into_system_j'):.1f}J "
          f"fuelBurn={extra(r,'fuel_burned_kg')*1e6:.2f}mg seedRel={extra(r,'cycle_seed_release_j'):.0f}J frozenRel={extra(r,'cycle_frozen_release_j'):.0f}J "
          f"chemIgn={extra(r,'chemical_at_ignition_j'):.0f}J exhSens={extra(r,'exhaust_port_sensible_net_j'):.0f}J "
          f"intakeSens={extra(r,'intake_sensible_net_j'):.0f}J tailSens={extra(r,'tail_sensible_net_j'):.0f}J "
          f"friction={(extra(r,'mechanical_constant_j')+extra(r,'mechanical_pressure_j')+extra(r,'mechanical_linear_j')+extra(r,'mechanical_quadratic_j')):.1f}J "
          f"Pi={ev(r,'pi_w')/1000:.2f}kW shaft={ev(r,'p_shaft_w')/1000:.2f}kW")
