"""Sensitivity/convergence driver for the QUB-SP bench (P1).

Runs DinoBench.exe over grids of opening duration, discharge coefficient,
opening-law shape, mesh and scheme; parses the metric lines into one CSV.
Opening law and Cd are NOT published for the specific runs in Blair (1996)
(only 'typical' 0.008 s total opening and the steady-flow Cd surface
Fig. 2.27); this grid studies identifiability instead of inventing values.
"""
import csv, itertools, re, subprocess, sys, os

EXE = os.path.join(os.path.dirname(__file__), "DinoBench", "bin", "Release", "net10.0", "Dino2.TwoStroke.Tests.exe")

def run(case, cells=256, scheme="muscl", cd=0.85, tau=8.0, shape="slider", patm=100000.0):
    args = [EXE, "qubsp", "--case", case, "--cells", str(cells), "--scheme", scheme,
            "--cd", str(cd), "--tau-ms", str(tau), "--shape", shape, "--patm", str(patm)]
    out = subprocess.run(args, capture_output=True, text=True, timeout=1200)
    if out.returncode != 0:
        raise RuntimeError(out.stdout + out.stderr)
    m = {}
    for line in out.stdout.splitlines():
        if "=" in line and line.startswith(("case=", "mass_", "p_cyl", "station")):
            k, _, v = line.partition("=")
            m[k.strip()] = v.strip()
    def num(key, idx=0):
        if key == "T_cyl_final":
            mm = re.search(r"T_cyl_final_K=([\d.]+)", out.stdout)
            return float(mm.group(1)) if mm else float("nan")
        toks = re.findall(r"-?\d+\.?\d*(?:[Ee][-+]?\d+)?", m.get(key, ""))
        return float(toks[idx]) if len(toks) > idx else float("nan")
    return dict(case=case, cells=cells, scheme=scheme, cd=cd, tau_ms=tau, shape=shape, patm=patm,
                mass_ratio=num("mass_ratio_final_initial"),
                p_cyl_final=num("p_cyl_final_ratio"),
                T_cyl_final=num("T_cyl_final_K"),
                st1_peak=num("station1_peak_ratio"), st1_peak_t=num("station1_peak_ratio", 1),
                st2_peak=num("station2_peak_ratio"), st2_peak_t=num("station2_peak_ratio", 1),
                st1_return=num("station1_return_extremum_ratio"), st1_return_t=num("station1_return_extremum_ratio", 1),
                balance=num("mass_balance_residual_kg"))

def main():
    rows = []
    # Outflow identification grid (opening law x Cd), mesh/scheme fixed
    for tau, cd, shape in itertools.product([6.0, 7.0, 8.0, 10.0], [0.75, 0.85, 0.95], ["slider", "smooth"]):
        r = run("out", tau=tau, cd=cd, shape=shape); rows.append(r); print(r, flush=True)
    # Inflow grid (smaller)
    for tau, cd in itertools.product([6.0, 8.0], [0.75, 0.85, 0.95]):
        r = run("in", tau=tau, cd=cd, shape="slider"); rows.append(r); print(r, flush=True)
    # Convergence at outflow base identification
    for cells, scheme in [(128, "muscl"), (512, "muscl"), (256, "first"), (512, "first")]:
        r = run("out", cells=cells, scheme=scheme, tau=8.0, cd=0.85, shape="slider"); rows.append(r); print(r, flush=True)
    # Absolute-pressure reference sensitivity (1 bar nominal vs 101325 Pa)
    r = run("out", patm=101325.0, tau=8.0, cd=0.85, shape="slider"); rows.append(r); print(r, flush=True)
    path = os.path.join(os.path.dirname(__file__), "qubsp-sensitivity.csv")
    with open(path, "w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
    print("wrote", path)

if __name__ == "__main__":
    main()
