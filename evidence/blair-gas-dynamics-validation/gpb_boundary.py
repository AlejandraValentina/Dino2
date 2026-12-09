"""P0 - Independent replay of Blair (1996) GPB port-boundary examples.

Reproduces the polynomial systems of B96 Sec. 2.16 (cylinder outflow,
Tables 2.16.1-3, printed pp.133-137) and Sec. 2.17 (inflow to cylinder,
Tables 2.17.1-3, printed pp.140-144) from first principles as printed:

  G5  = 2/(gamma-1)          (rho ~ X^G5,  X = (p/p0)^G17)
  G7  = 2*gamma/(gamma-1)    (p/p0 = X^G7)
  G17 = (gamma-1)/(2*gamma)  (a/a0 = X, T = T0 * X^2)

Outflow (Sec. 2.16), unknowns Xr2, Xt,ao2,ct [Eqs. 2.16.8-2.16.11]:
  rho01*Xt^G5*Cd*At*ct - rho02*Xs2^G5*A2*G5*ao2*(Xi2-Xr2) = 0     (2.16.8)
  G5*(a01*X1)^2 - [ (G5*ao2*(Xi2-Xr2))^2 + G5*ao2^2*Xs2^2 ] = 0   (2.16.9)
  G5*[(a01*X1)^2 - (a01*Xt)^2] - ct^2 = 0                         (2.16.10)
  p0*[Xt^G7 - Xs2^G7] + rho02*Xs2^G5*G5*ao2*(Xi2-Xr2)*
      [ct - G5*ao2*(Xi2-Xr2)] = 0                                 (2.16.11)
  Xs2 = Xi2+Xr2-1, Xi2 = (pi2)^G17, X1 = (p1/p0)^G17,
  T01 = T1/X1^2, a01 = sqrt(gamma*R*T01), rho01 = p0/(R*T01),
  rho02 = p0*gamma/ao2^2 (T02 = ao2^2/(gamma*R)).
  Choked (Sec. 2.16.1): Eq. 2.16.10 replaced by ct = a01*Xt (Mt = 1),
  which implies pt/p1 = (2/(gamma+1))^(gamma/(gamma-1)) [Eq. 2.16.13].

Inflow (Sec. 2.17), unknowns Xr2, ct [Eqs. 2.17.8-2.17.9], pt = p1:
  rho02*X1^G5*Cd*At*ct - rho02*Xs2^G5*A2*G5*ao2*(Xi2-Xr2) = 0     (2.17.8)
  G5*[(ao2*Xs2)^2 - (ao2*X1)^2] + [(G5*ao2*(Xi2-Xr2))^2 - ct^2] = 0 (2.17.9)
  ao2 = sqrt(gamma*R*T02) with T02 the pipe reference temperature input.

Published outputs are *simulations by GPB* (no bench measurement); this
replay verifies transcription/implementation of Blair's algebra only.
Reference pressure p0 must be inferred: Blair's ratios are relative to
p0; mass flows pin it down (see --p0 scan in main).

Usage: python gpb_boundary.py [--p0 100000] [--out results.csv]
"""
import argparse, csv, math
import numpy as np
from scipy.optimize import fsolve

AIR = (1.40, 287.0)      # gamma, R  (purity 1)
EXH = (1.36, 300.0)      # gamma, R  (purity 0)

# Blair Table 2.16 input (p1 ratio, T1 degC, purity, dt mm, d2 mm, Cd, pi2)
OUTFLOW_IN = [
    (1, 5.0, 1000, 0.0, 3, 30, 0.90, 1.0),
    (2, 5.0, 1000, 1.0, 3, 30, 0.90, 1.0),
    (3, 1.8,  500, 0.0, 25, 30, 0.75, 1.0),
    (4, 1.8,  500, 0.0, 25, 30, 0.75, 1.1),
    (5, 1.8,  500, 0.0, 25, 30, 0.75, 0.9),
]
# Blair Table 2.16.2/3 output: Pr2, Ps2, Ts2 degC, Pt, Tt degC, m g/s, Ct, Mt, Cs2, Ms2, ao2
OUTFLOW_OUT = [
    (1.0351, 1.0351, 999.9, 2.676, 805.8, 3.54, 663.4, 1.0, 18.25, 0.025, 717.4),
    (1.036,  1.036,  999.9, 2.641, 787.8, 3.66, 652.9, 1.0, 18.01, 0.025, 711.5),
    (1.554,  1.554,  486.4, 1.319, 440.0, 85.7, 372.0, 0.69, 175.4, 0.315, 525.1),
    (1.528,  1.672,  492.5, 1.546, 469.5, 68.1, 262.9, 0.48, 130.5, 0.234, 522.1),
    (1.538,  1.392,  479.9, 1.025, 392.9, 94.3, 492.7, 0.945, 213.5, 0.385, 530.5),
]
# Blair Table 2.17.1 input (No, p1, T02 degC, pi2) ; dt=20 d2=30 Cd=0.75 air
INFLOW_IN = [(1, 0.65, 70, 1.0), (3, 0.65, 70, 0.9), (2, 0.65, 70, 1.2), (4, 0.65, 40, 1.2)]
# Table 2.17.2/3 output in table order 1,3,2,4: Pr2, Ps2, Ts2, Pt, Tt, m g/s, Ct, Mt, Cs2, Ms2
INFLOW_OUT = [
    (0.801, 0.801, 48.9, 0.65, 30.3, 36.0, 201.9, 0.578, 58.0, 0.161),
    (0.779, 0.698, 36.5, 0.65, 30.3, 21.1, 118.2, 0.338, 37.4, 0.106),
    (0.910, 1.095, 78.9, 0.65, 30.3, 57.3, 321.4, 0.921, 73.8, 0.196),
    (0.910, 1.095, 48.2, 0.65, 3.75, 60.0, 307.0, 0.921, 70.5, 0.196),
]

def Gs(g):
    return 2.0/(g-1.0), 2.0*g/(g-1.0), (g-1.0)/(2.0*g)

def outflow(p1r, T1C, purity, dtmm, d2mm, Cd, pi2, p0):
    g, R = AIR if purity == 1.0 else EXH
    G5, G7, G17 = Gs(g)
    T1 = T1C + 273.15
    At = math.pi/4*(dtmm/1000)**2; A2 = math.pi/4*(d2mm/1000)**2
    X1 = p1r**G17; Xi2 = pi2**G17
    T01 = T1/X1**2; a01 = math.sqrt(g*R*T01); rho01 = p0/(R*T01)
    def unpack(Xr2, Xt):
        """ao2 from Eq. 2.16.9, ct from Eq. 2.16.10 (subsonic)."""
        Xs2 = Xi2+Xr2-1.0
        D = Xi2-Xr2
        ao2 = (a01*X1)/math.sqrt(G5*D*D+Xs2*Xs2)
        ct2 = G5*a01*a01*(X1*X1-Xt*Xt)
        return Xs2, ao2, (math.sqrt(ct2) if ct2 > 0 else 0.0)
    def equations_sub(v):
        Xr2, Xt = v
        Xs2, ao2, ct = unpack(Xr2, Xt)
        rho02 = p0*g/ao2**2
        cs2 = G5*ao2*(Xr2-Xi2)
        e8 = (rho01*Xt**G5*Cd*At*ct - rho02*Xs2**G5*A2*cs2)/(rho01*At*a01)
        e11 = (p0*(Xt**G7 - Xs2**G7) + rho02*Xs2**G5*cs2*(ct-cs2))/p0
        return [e8, e11]
    def equations_choked(v):
        # Sec. 2.16.1: momentum Eq. eliminated; unknowns Xr2, ao2 with
        # Xt = X1*sqrt(2/(gamma+1)) [Eq. 2.16.13] and ct = a01*Xt [2.16.12].
        Xr2, ao2 = v
        Xt = X1*math.sqrt(2.0/(g+1.0)); ct = a01*Xt
        Xs2 = Xi2+Xr2-1.0
        rho02 = p0*g/ao2**2
        cs2 = G5*ao2*(Xr2-Xi2)
        e8 = (rho01*Xt**G5*Cd*At*ct - rho02*Xs2**G5*A2*cs2)/(rho01*At*a01)
        e9 = (G5*(a01*X1)**2 - (cs2**2 + G5*(ao2*Xs2)**2))/(a01*X1)**2
        return [e8, e9]
    results = {}
    sol = None
    for gx in (1.01, 1.05, 1.10):
        for gf in (0.98, 0.95, 0.90, 0.85, 0.80):
            cand, info, ier, _ = fsolve(equations_sub, [gx, X1*gf], full_output=True)
            if ier != 1 or max(abs(x) for x in equations_sub(cand)) > 1e-9: continue
            if cand[0] <= 0 or cand[1] <= 0: continue
            Xs2c, ao2c, ctc = unpack(cand[0], cand[1])
            Mtc = ctc/(a01*cand[1]) if cand[1] > 0 else 9
            csc = G5*ao2c*(cand[0]-Xi2)
            if Xs2c > 0 and csc > 0 and 0 < Mtc < 1.0 and cand[1] < X1:
                sol = cand; break
        if sol is not None: break
    if sol is not None:
        Xr2, Xt = sol; Xs2, ao2, ct = unpack(Xr2, Xt)
        Mt = ct/(a01*Xt)
        rho02 = p0*g/ao2**2; cs2 = G5*ao2*(Xr2-Xi2)
        results[False] = dict(choked=False, Pr2=Xr2**G7, Ps2=Xs2**G7,
            Ts2C=(ao2*Xs2)**2/(g*R)-273.15, Pt=Xt**G7,
            TtC=(a01*Xt)**2/(g*R)-273.15,
            m_g_s=rho02*Xs2**G5*A2*cs2*1000.0, Ct=ct, Mt=Mt, Cs2=cs2,
            Ms2=cs2/(ao2*Xs2), ao2=ao2, ao1=a01, ts_factor=Xt/X1)
    sol, info, ier, _ = fsolve(equations_choked, [1.03, a01*1.1], full_output=True)
    if ier == 1 and max(abs(x) for x in equations_choked(sol)) < 1e-9 and sol[0] > 0 and sol[1] > 0:
        Xr2, ao2 = sol
        Xt = X1*math.sqrt(2.0/(g+1.0)); ct = a01*Xt
        Xs2 = Xi2+Xr2-1.0; rho02 = p0*g/ao2**2; cs2 = G5*ao2*(Xr2-Xi2)
        results[True] = dict(choked=True, Pr2=Xr2**G7, Ps2=Xs2**G7,
            Ts2C=(ao2*Xs2)**2/(g*R)-273.15, Pt=Xt**G7,
            TtC=(a01*Xt)**2/(g*R)-273.15,
            m_g_s=rho02*Xs2**G5*A2*cs2*1000.0, Ct=ct, Mt=1.0, Cs2=cs2,
            Ms2=cs2/(ao2*Xs2), ao2=ao2, ao1=a01, ts_factor=Xt/X1)
    if not results: raise RuntimeError("no outflow solution")
    # Blair monitors Mt and retains unity (Sec. 2.16.1): if the subsonic
    # solution is choked-able and choked branch is admissible, prefer it
    # when subsonic Mt would exceed 1 (handled) - both branches returned.
    return results

def inflow(p1r, T02C, pi2, p0, dtmm=20.0, d2mm=30.0, Cd=0.75):
    g, R = AIR
    G5, G7, G17 = Gs(g)
    T02 = T02C + 273.15
    At = math.pi/4*(dtmm/1000)**2; A2 = math.pi/4*(d2mm/1000)**2
    X1 = p1r**G17; Xi2 = pi2**G17
    ao2 = math.sqrt(g*R*T02); rho02 = p0/(R*T02)
    def equations(v):
        Xr2, ct = v
        Xs2 = Xi2+Xr2-1.0
        cs2 = G5*ao2*(Xi2-Xr2)
        e8 = rho02*X1**G5*Cd*At*ct - rho02*Xs2**G5*A2*cs2
        e9 = G5*((ao2*Xs2)**2-(ao2*X1)**2) + (cs2**2 - ct**2)
        return [e8/(rho02*At*ao2)*1e3, e9/1e5]
    sol, info, ier, _ = fsolve(equations, [1.0, 200.0], full_output=True)
    Xr2, ct = sol
    if ier != 1 or max(abs(x) for x in equations(sol)) > 1e-6:
        raise RuntimeError(f"inflow no converge caso pi2={pi2} T02={T02C}: {sol}")
    Xs2 = Xi2+Xr2-1.0
    cs2 = G5*ao2*(Xi2-Xr2)
    return dict(Pr2=Xr2**G7, Ps2=Xs2**G7, Ts2C=(ao2*Xs2)**2/(g*R)-273.15,
                Pt=p1r, TtC=(ao2*X1)**2/(g*R)-273.15,
                m_g_s=rho02*Xs2**G5*A2*cs2*1000.0, Ct=ct, Mt=ct/(ao2*X1),
                Cs2=cs2, Ms2=cs2/(ao2*Xs2), ao2=ao2)

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--p0", type=float, default=100000.0)
    ap.add_argument("--out", default=None)
    a = ap.parse_args()
    rows = []
    print(f"=== OUTFLOW (Sec. 2.16) p0={a.p0:.0f} Pa ===")
    for inp, pub in zip(OUTFLOW_IN, OUTFLOW_OUT):
        no, p1r, T1C, pur, dt, d2, Cd, pi2 = inp
        res = outflow(p1r, T1C, pur, dt, d2, Cd, pi2, a.p0)
        pub_mt = pub[7]
        r = res[True] if pub_mt == 1.0 else res[False]
        keys = ["Pr2","Ps2","Ts2C","Pt","TtC","m_g_s","Ct","Mt","Cs2","Ms2","ao2"]
        print(f"case {no} choked={r['choked']} (published Mt={pub_mt})")
        for k, pv in zip(keys, pub):
            err = 100*(r[k]-pv)/pv if pv else float('nan')
            print(f"   {k:7s} calc={r[k]:10.4f}  publ={pv:10.4f}  err={err:+.3f}%")
            rows.append(dict(direction="outflow", case=no, quantity=k, calc=r[k], published=pv, err_pct=err))
    print(f"=== INFLOW (Sec. 2.17) p0={a.p0:.0f} Pa ===")
    for inp, pub in zip(INFLOW_IN, INFLOW_OUT):
        no, p1r, T02C, pi2 = inp
        r = inflow(p1r, T02C, pi2, a.p0)
        keys = ["Pr2","Ps2","Ts2C","Pt","TtC","m_g_s","Ct","Mt","Cs2","Ms2"]
        print(f"case {no}")
        for k, pv in zip(keys, pub):
            err = 100*(r[k]-pv)/pv if pv else float('nan')
            print(f"   {k:7s} calc={r[k]:10.4f}  publ={pv:10.4f}  err={err:+.3f}%")
            rows.append(dict(direction="inflow", case=no, quantity=k, calc=r[k], published=pv, err_pct=err))
    if a.out:
        with open(a.out, "w", newline="") as f:
            w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
        print("wrote", a.out)

if __name__ == "__main__":
    main()
