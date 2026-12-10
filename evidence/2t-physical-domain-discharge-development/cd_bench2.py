"""Stationary GPB replay bench for the digitized Blair A2.3 Cda curves (outflow).

Reuses the steady GPB replay of evidence/blair-engine-gas-dynamics-validation/cd_bench.py
(verified there to reproduce Blair's Cdi reduction within +/-3.4% on manual reads).
Here the fuller digitized curve set (blair-a23-cda-digitized.csv) is replayed:
Cdi_implied = mdot_GPB(Cda)/mdot_GPB(Cd=1) must match the digitized Cdi at the same
(k,P) if Blair's reduction is self-consistent. Cdis_implied (vs isentropic nozzle)
is reported to quantify the contract gap that forbids copying Cda into ports-v4 maps.
"""
import csv, os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "blair-engine-gas-dynamics-validation"))
from cd_bench import mdot_isentropic, mdot_steady  # noqa: E402

HERE = os.path.dirname(__file__)

def main():
    # P=1 is the zero-flow limit where both ratios are 0/0; skip it. Near the choking onset
    # (k=0.824, P~1.24) the fsolve replay can jump to the choked branch for Cd=1, which is
    # reported as-is rather than smoothed over.
    rows = [r for r in csv.DictReader(open(os.path.join(HERE, "blair-a23-cda-digitized.csv")))
            if r["direction"] == "forward" and r["Cdi"] and float(r["P_cyl_pipe"]) > 1.01]
    out = []
    print("k,P,Cda,Cdi_dig,Cdi_implied,err_pct,Cdis_implied,choked")
    for r in rows:
        k, P = float(r["k"]), float(r["P_cyl_pipe"])
        cda, cdi = float(r["Cda"]), float(r["Cdi"])
        m_da, choked = mdot_steady(P, k, cda)
        m_1, _ = mdot_steady(P, k, 1.0)
        cdi_impl = m_da / m_1
        cdis_impl = m_da / mdot_isentropic(P, k)
        err = 100 * (cdi_impl - cdi) / cdi
        out.append((k, P, cda, cdi, round(cdi_impl, 4), round(err, 2), round(cdis_impl, 4), choked))
        print(f"{k},{P},{cda},{cdi},{cdi_impl:.4f},{err:+.2f}%,{cdis_impl:.4f},{choked}")
    dest = os.path.join(HERE, "cd-conversion-results.csv")
    with open(dest, "w", newline="") as f:
        w = csv.writer(f)
        w.writerow(["k", "P_cyl_pipe", "Cda_digitized", "Cdi_digitized", "Cdi_implied_by_GPB_Cda", "Cdi_err_pct", "Cdis_implied", "choked"])
        w.writerows(out)
    errs = [abs(o[5]) for o in out]
    print(f"n={len(out)} max|err|={max(errs):.2f}% mean|err|={sum(errs)/len(errs):.2f}%")
    print("wrote", dest)

if __name__ == "__main__":
    main()
