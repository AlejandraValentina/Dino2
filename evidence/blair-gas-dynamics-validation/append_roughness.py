"""Append wall-friction (roughness) runs to qubsp-sensitivity.csv and fill
T_cyl_final (ideal-gas identity T1 = T0*(p1/p0)/(m1/m0), T0 = 293 K) for
rows where the first parser missed it (it shared the p_cyl line)."""
import csv, os, re, subprocess

HERE = os.path.dirname(__file__)
EXE = os.path.join(HERE, "DinoBench", "bin", "Release", "net10.0", "Dino2.TwoStroke.Tests.exe")
PATH = os.path.join(HERE, "qubsp-sensitivity.csv")

def run(case, cells, scheme, cd, tau, shape, patm, rough_um):
    args = [EXE, "qubsp", "--case", case, "--cells", str(cells), "--scheme", scheme,
            "--cd", str(cd), "--tau-ms", str(tau), "--shape", shape, "--patm", str(patm),
            "--rough-um", str(rough_um)]
    out = subprocess.run(args, capture_output=True, text=True, timeout=1200)
    if out.returncode != 0: raise RuntimeError(out.stdout + out.stderr)
    txt = out.stdout
    def grab(pat):
        m = re.search(pat, txt); return float(m.group(1)) if m else float("nan")
    return dict(case=case, cells=cells, scheme=scheme, cd=cd, tau_ms=tau, shape=shape, patm=patm,
                mass_ratio=grab(r"mass_ratio_final_initial=([\d.]+)"),
                p_cyl_final=grab(r"p_cyl_final_ratio=([\d.]+)"),
                T_cyl_final=grab(r"T_cyl_final_K=([\d.]+)"),
                st1_peak=grab(r"station1_peak_ratio=([\d.]+)"),
                st1_peak_t=grab(r"station1_peak_ratio=[\d.]+ at t=([\d.]+)"),
                st2_peak=grab(r"station2_peak_ratio=([\d.]+)"),
                st2_peak_t=grab(r"station2_peak_ratio=[\d.]+ at t=([\d.]+)"),
                st1_return=grab(r"station1_return_extremum_ratio=([\d.]+)"),
                st1_return_t=grab(r"station1_return_extremum_ratio=[\d.]+ at t=([\d.]+)"),
                balance=grab(r"mass_balance_residual_kg=([-+0-9.Ee]+)"),
                rough_um=rough_um)

rows = list(csv.DictReader(open(PATH)))
fields = list(rows[0].keys())
if "rough_um" not in fields: fields.append("rough_um")
for r in rows:
    if not r.get("rough_um"): r["rough_um"] = 0.0
    try:
        if float(r["T_cyl_final"]) != float(r["T_cyl_final"]):  # NaN
            p_init = 1.5 if r["case"] == "out" else 0.8
            r["T_cyl_final"] = 293.0 * (float(r["p_cyl_final"]) / p_init) / float(r["mass_ratio"])
    except Exception:
        pass
for rough in (2.0, 20.0, 50.0):
    r = run("out", 256, "muscl", 0.85, 8.0, "slider", 100000.0, rough); rows.append(r); print(r, flush=True)
r = run("out", 256, "muscl", 0.75, 7.0, "slider", 100000.0, 20.0); rows.append(r); print(r, flush=True)
r = run("in", 256, "muscl", 0.85, 7.0, "slider", 100000.0, 20.0); rows.append(r); print(r, flush=True)
with open(PATH, "w", newline="") as f:
    w = csv.DictWriter(f, fieldnames=fields); w.writeheader()
    for r in rows: w.writerow({k: r.get(k, "") for k in fields})
print("rewrote", PATH, len(rows), "rows")
