"""D — Cd contract conversion bench (Blair A2.3 vs Dino), steady-flow form.

Blair definitions (B96 App. A2.3, pp.205-210):
  Cdis = m_meas / m_isentropic_ideal      (Eq. A2.3.2, traditional)
  Cdi  = m_meas / m_nonisentropic_ideal   (GPB theory with Cd=1)
  Cda  = Aeff/At solved iteratively so GPB replay at the same
         (P_cyl/pipe, k=At/Ap) reproduces m_meas exactly (Eq. A2.3.4).
Dino contracts (PortBoundary.cs / DischargeMap.cs):
  scalar Cd (historic): multiplies geometric area inside the port solver
    -> area-ratio semantics, same place GPB puts Cd (Eq. 2.16.8).
  ports-v4 map Cd: solves equivalent area so throat mass equals the
    isentropic-nozzle mass at refArea*Cd (downstream = mixed-plane static)
    -> mass-ratio semantics close to Cdis, NOT Cda.

Steady-flow GPB replay implemented here (downstream section 2 carries the
steady flow: p2 static prescribed, u2 = m/(rho2*A2); unknowns Xt, ao2, ct,
cs2=u2 with Xs2=(p2/p0)^G17 known; equations: throat mass = section-2 mass,
Eq.2.16.9 energy throat->2, Eq.2.16.10 cylinder->throat, Eq.2.16.11
momentum). Choked variant replaces Eq.2.16.10 by ct=a01*Xt (Mt=1).
Check: m_GPB(Cda_digitised)/m_GPB(Cd=1) should reproduce Cdi_digitised
if Blair's reduction is self-consistent. Digitised Fig.A2.4-A2.7 values
are manual reads (sigma ~0.01).
"""
import math, os
import numpy as np
from scipy.optimize import fsolve

P0 = 101325.0
G_GAS, R_GAS = 1.36, 300.0
A_PIPE = math.pi / 4 * 0.0375 ** 2

def Gs(g): return 2/(g-1), 2*g/(g-1), (g-1)/(2*g)

def mdot_steady(P, k, Cd, T1C=800.0):
    """P = p_cyl_stagnation / p_pipe_static. Returns (mdot kg/s, choked)."""
    g, R = G_GAS, R_GAS
    G5, G7, G17 = Gs(g)
    T1 = T1C + 273.15
    At = k * A_PIPE; A2 = A_PIPE
    p1r = P  # p0 := p_pipe
    X1 = p1r ** G17
    T01 = T1 / X1**2; a01 = math.sqrt(g * R * T01); rho01 = P0 / (R * T01)
    Xs2 = 1.0  # (p2/p0)^G17 with p2=p0
    def eqs(v, choked):
        Xt, ao2, ct, cs2 = v
        rho02 = P0 * g / ao2**2
        rho2 = rho02 * Xs2**G5
        m_throat = rho01 * Xt**G5 * Cd * At * ct
        m_pipe = rho2 * cs2 * A2
        e_mass = (m_throat - m_pipe) / 1e-3
        e9 = (G5 * (a01 * X1)**2 - (cs2**2 + G5 * (ao2 * Xs2)**2)) / (a01 * X1)**2
        if choked:
            e10 = (ct - a01 * Xt) / a01
        else:
            e10 = (G5 * ((a01 * X1)**2 - (a01 * Xt)**2) - ct**2) / (a01 * X1)**2
        e11 = (P0 * (Xt**G7 - Xs2**G7) + rho2 * cs2 * (ct - cs2)) / P0
        return [e_mass, e9, e10, e11]
    for choked in (False, True):
        for guess in ([X1*0.95, a01*1.02, a01*X1*0.7, 80.0], [X1*0.9, a01*0.98, a01*X1*0.5, 40.0]):
            sol, info, ier, _ = fsolve(lambda v: eqs(v, choked), guess, full_output=True)
            if ier != 1 or max(abs(x) for x in eqs(sol, choked)) > 1e-8: continue
            Xt, ao2, ct, cs2 = sol
            if min(sol) <= 0 or Xt >= X1: continue
            Mt = ct / (a01 * Xt)
            if choked and abs(Mt - 1) > 1e-3: continue
            if not choked and Mt >= 1.0: continue
            rho02 = P0 * g / ao2**2
            return rho01 * Xt**G5 * Cd * At * ct, choked
    raise RuntimeError(f"no steady solution P={P} k={k} Cd={Cd}")

def mdot_isentropic(P, k, T1C=800.0):
    g, R = G_GAS, R_GAS
    T1 = T1C + 273.15; At = k * A_PIPE
    p1 = P * P0; p2 = P0
    rcrit = (2 / (g + 1)) ** (g / (g - 1))
    if p2 / p1 <= rcrit:
        return At * p1 / math.sqrt(T1) * math.sqrt(g / R) * (2 / (g + 1)) ** ((g + 1) / (2 * (g - 1)))
    pr = p2 / p1
    return At * p1 / math.sqrt(T1) * math.sqrt(2 * g / (R * (g - 1)) * (pr ** (2 / g) - pr ** ((g + 1) / g)))

READS = [
    (0.437, 1.1, 0.71, 0.69), (0.437, 1.3, 0.76, 0.75), (0.437, 1.6, 0.805, 0.80), (0.437, 2.0, 0.83, 0.82),
    (0.716, 1.05, 0.615, 0.645), (0.716, 1.15, 0.64, 0.64), (0.716, 1.3, 0.672, 0.67),
    (0.824, 1.05, 0.596, 0.685), (0.824, 1.15, 0.62, 0.682), (0.824, 1.25, 0.635, 0.68),
]

if __name__ == "__main__":
    print("k,P,Cda,Cdi_dig,Cdi_implied,err%,Cdis_implied,choked(Cda run)")
    rows = []
    for k, P, cda, cdi in READS:
        m_da, ch = mdot_steady(P, k, cda)
        m_1, _ = mdot_steady(P, k, 1.0)
        cdi_impl = m_da / m_1
        cdis_impl = m_da / mdot_isentropic(P, k)
        err = 100 * (cdi_impl - cdi) / cdi
        print(f"{k},{P},{cda},{cdi},{cdi_impl:.4f},{err:+.2f}%,{cdis_impl:.4f},{ch}")
        rows.append((k, P, cda, cdi, round(cdi_impl, 4), round(err, 2), round(cdis_impl, 4), ch))
    out = os.path.join(os.path.dirname(__file__), "cd-conversion-results.csv")
    with open(out, "w") as f:
        f.write("k,P_cyl_pipe,Cda_digitized,Cdi_digitized,Cdi_implied_by_GPB_Cda,Cdi_err_pct,Cdis_implied,choked\n")
        for r in rows: f.write(",".join(str(x) for x in r) + "\n")
    print("wrote", out)
