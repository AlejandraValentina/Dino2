from __future__ import annotations
import csv, math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = Path(__file__).with_name("source")
FITS = {r["cylinder"]: tuple(float(r[k]) for k in ("k0", "k1", "k2"))
        for r in csv.DictReader((SRC / "blair-1996-fig3-16.csv").open(encoding="utf-8-sig"))}
TARGETS = {"SCRE": "Scre", "YAM6": "Yamaha6", "YAM12": "Yamaha12", "YAM14": "Yamaha14"}
OUT = Path(__file__).parent

def blair(name: str, sr: float):
    k0, k1, k2 = FITS[name]
    g = k0 + k1 * sr + k2 * sr * sr
    e = math.exp(g)
    se = 1 - e
    purity = 1 + (k1 + 2 * k2 * sr) * e
    te = se / sr if sr else math.nan
    valid = 0 <= se <= min(sr, 1) and 0 <= te <= 1 and 0 <= purity <= 1
    return se, te, purity, valid

def perfect_mix(sr: float):
    se = -math.expm1(-sr)
    return se, se / sr if sr else math.nan, se

def perfect_displacement(sr: float):
    se = min(sr, 1.0)
    return se, se / sr if sr else math.nan, 0.0 if sr < 1 else 1.0

def zonal(step: float, target_sr: float = 2.0):
    # Reproduction of the current two-zone closure in the fixed-state limit:
    # access=0 => exhaust draws from bulk; jet->bulk first-order relaxation tau=0.4 ms.
    # Equal R,T makes mass fraction equal volume fraction, as required by this ideal bank.
    rpm, open_deg, tau = 8500.0, 120.0, .0004
    duration = open_deg / (6 * rpm)
    dt = step / (target_sr / duration)
    jf, jr, bf, br = 0.0, 0.0, 0.0, 1.0
    cumulative_in = cumulative_out = 0.0
    results = {}
    n = round(target_sr / step)
    for i in range(1, n + 1):
        sr0 = (i - 1) * step
        dsr = step
        jf += dsr
        cumulative_in += dsr
        j = jf + jr
        moved = min(j, j * (1 - math.exp(-dt / tau)))
        if j > 0 and moved > 0:
            xf = moved * jf / j
            xr = moved * jr / j
            jf -= xf; jr -= xr; bf += xf; br += xr
        bulk = bf + br
        if dsr > bulk + 1e-12:
            raise AssertionError("bulk donor exhausted in zonal benchmark")
        exhaust_fresh = dsr * bf / bulk
        exhaust_residual = dsr - exhaust_fresh
        bf -= exhaust_fresh; br -= exhaust_residual
        cumulative_out += exhaust_fresh
        total = jf + jr + bf + br
        marker = jf + bf
        if min(jf, jr, bf, br) < -1e-13 or abs(total - 1) > 2e-12:
            raise AssertionError("zonal bank positivity or total-mass conservation failed")
        if abs(cumulative_in - cumulative_out - marker) > 3e-12:
            raise AssertionError("zonal bank fresh-tracer balance failed")
        sr = i * step
        if abs(sr / .05 - round(sr / .05)) < 1e-8:
            results[round(sr, 8)] = (marker, marker / sr, exhaust_fresh / dsr)
    return results

# Published-fit curves are recorded unmodified, with invalid extrapolation explicitly flagged.
curve_rows = []
for name in TARGETS:
    for i in range(1, 401):
        sr = i * .005
        se, te, purity, valid = blair(name, sr)
        curve_rows.append({"fit": name, "SRv": f"{sr:.3f}", "SEv": f"{se:.9f}",
                           "TEv": f"{te:.9f}", "exhaust_fresh_purity_v": f"{purity:.9f}",
                           "physical_bounds_ok": str(valid).lower(),
                           "evidence": "derived_from_published_fit_not_raw_measurement"})
with (OUT / "published-fit-curves.csv").open("w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=curve_rows[0]); w.writeheader(); w.writerows(curve_rows)

# Shared benchmark conditions; current zonal closure is included as a dynamic reference.
srs = [.25, .5, .75, 1.0, 1.5, 2.0]
z = zonal(.001)
rows = []
for sr in srs:
    for model, fn in [("perfect_mixing", perfect_mix), ("perfect_displacement", perfect_displacement)]:
        se, te, pi = fn(sr)
        rows.append(dict(model=model, SRv=sr, SEv=se, TEv=te, exhaust_fresh_purity_v=pi,
                         physical_bounds_ok=True, evidence="analytic_reference"))
    for name in TARGETS:
        se, te, pi, valid = blair(name, sr)
        rows.append(dict(model=name, SRv=sr, SEv=se, TEv=te, exhaust_fresh_purity_v=pi,
                         physical_bounds_ok=valid, evidence="derived_published_fit"))
    se, te, pi = z[round(sr, 8)]
    rows.append(dict(model="dino_current_zonal_access0_tau0.4ms", SRv=sr, SEv=se, TEv=te,
                     exhaust_fresh_purity_v=pi, physical_bounds_ok=True,
                     evidence="virtual_zonal_ode_8500rpm_120deg"))
with (OUT / "bank-comparison.csv").open("w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=rows[0]); w.writeheader(); w.writerows(rows)

# Integrate dSE/dSR=1-Pi from a physically admissible initialized state at SR=0.5.
# Compare explicit Euler step sizes against the analytical published-fit increment.
refine = []
for name in TARGETS:
    start = .5; end = 2.0
    se_start = blair(name, start)[0]
    expected = blair(name, end)[0] - se_start
    for dsr in (.02, .01, .005, .001):
        se = se_start
        steps = round((end - start) / dsr)
        for j in range(steps):
            sr = start + j * dsr
            purity = blair(name, sr)[2]
            if not 0 <= purity <= 1:
                raise AssertionError(f"{name} has nonphysical purity on tested interval at {sr}")
            se += (1 - purity) * dsr
            if not 0 <= se <= 1:
                raise AssertionError(f"{name} cumulative SE left [0,1]")
        refine.append({"fit": name, "delta_SRv": dsr, "steps": steps,
                       "SE_increment_integrated": f"{se-se_start:.10f}",
                       "SE_increment_curve": f"{expected:.10f}",
                       "absolute_error": f"{abs(se-(se_start+expected)):.10g}",
                       "minimum_volume_purity": f"{min(blair(name, start+j*dsr)[2] for j in range(steps)):.9f}",
                       "maximum_volume_purity": f"{max(blair(name, start+j*dsr)[2] for j in range(steps)):.9f}"})
with (OUT / "increment-sensitivity.csv").open("w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=refine[0]); w.writeheader(); w.writerows(refine)

# Numerical independent derivative check and report fit domains from sampled 0..4.
for name in TARGETS:
    k0, k1, k2 = FITS[name]
    valid = [i/10000 for i in range(1, 40001) if blair(name, i/10000)[3]]
    if not valid:
        raise AssertionError(name + " has no physical domain")
    for sr in (.4, .8, 1.2):
        h = 1e-6
        dse = (blair(name, sr+h)[0] - blair(name, sr-h)[0]) / (2*h)
        purity = blair(name, sr)[2]
        if abs(purity - (1-dse)) > 2e-9:
            raise AssertionError(name + " purity derivative sign mismatch")
    print(f"{name}: sampled physical domain [{min(valid):.4f}, {max(valid):.4f}], "
          f"SE(0)={blair(name,0)[0]:.6f}, Pi_e(0)={blair(name,0)[2]:.6f}")
print(f"Wrote 4-fit curves, {len(rows)} model comparisons, and {len(refine)} increment-refinement records.")
