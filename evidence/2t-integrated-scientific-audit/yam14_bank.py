"""Conservative Yamaha-14 bank in the Blair 1990 (Prog. 3.2) two-zone framework.

Blair 1996 Fig. 3.16 publishes only the volumetric fit ln(1-SEv)=K0+K1*SRv+K2*SRv^2
(YAM14: K0=0.029204, K1=-1.0508, K2=-0.34226); no Y(SR)/S(SR) parameter set exists in
either book. This bank (1) replicates the Blair1990Scavenging.Integrate mechanism,
(2) shows the S=0 pointwise mapping from SEv(SR) is infeasible near SR=0
(SE'(0)=1.082>1), and (3) fits the standard Blair1990 parameter family
(SRPD=0, YMAX=1, SCAT1=0; free SRM and SCPD) to the YAM14 SEv curve by least squares,
checking positivity of every inventory. The fit targets the published SEv curve only,
never engine power.
"""
import csv, math, os

HERE = os.path.dirname(__file__)
K0, K1, K2 = 0.029204, -1.0508, -0.34226

def se_target(sr):
    return 1 - math.exp(K0 + K1 * sr + K2 * sr * sr)

def se_prime(sr):
    return -(K1 + 2 * K2 * sr) * math.exp(K0 + K1 * sr + K2 * sr * sr)

def plan(sr, srm, scpd):
    srpd = 0.0001
    srm = max(srm, srpd + 0.0001)
    y = 1.0 if sr <= srpd else (0.0 if sr >= srm else (srm - sr) / (srm - srpd))
    s = scpd if sr <= srpd else max(0.0, scpd * (1 - sr) / (1 - srpd))
    return y, s

def integrate(srm, scpd, sr_max=2.0, dsr=0.001):
    sr = 0.0; vmix = 1.0; vd = 0.0; am = 0.0
    out = [(0.0, 0.0, 0.0, 1.0)]
    while sr < sr_max - 1e-14:
        d = min(dsr, sr_max - sr)
        y, s = plan(sr, srm, scpd)
        bypass = s * d; rem = d - bypass; disp = y * rem; mix_in = (1 - y) * rem
        if disp > vmix + 1e-12 or rem > vmix + 1e-12:
            raise ValueError("donor exhausted")
        purity = am / vmix if vmix > 0 else 0.0
        fresh_from_mix = purity * rem
        vmix -= disp; vd += disp; am += mix_in - fresh_from_mix
        sr += d
        out.append((sr, vd + am, vd, vmix))
    return out

def fit_err(params, s_free=True):
    srm, scpd = params if s_free else (params[0], 0.0)
    try:
        curve = integrate(srm, scpd)
    except ValueError:
        return 1e9, None
    pts = {round(sr, 3): se for sr, se, vd, vm in curve}
    errs = []
    sr = 0.05
    while sr <= 1.8001:
        got = pts.get(round(sr, 3))
        if got is None: return 1e9, None
        errs.append(got - se_target(sr))
        sr += 0.05
    return sum(e * e for e in errs) / len(errs), (max(abs(e) for e in errs), curve)

def nelder_mead(f, x0, step=0.05, iters=400):
    pts = [x0[:], [x0[0] + step, x0[1]], [x0[0], x0[1] + step]]
    vals = [f(p) for p in pts]
    for _ in range(iters):
        order = sorted(range(3), key=lambda i: vals[i])
        pts = [pts[i] for i in order]; vals = [vals[i] for i in order]
        cen = [(pts[0][j] + pts[1][j]) / 2 for j in range(2)]
        xr = [cen[j] + (cen[j] - pts[2][j]) for j in range(2)]
        fr = f(xr)
        if fr < vals[0]:
            xe = [cen[j] + 2 * (cen[j] - pts[2][j]) for j in range(2)]
            fe = f(xe)
            pts[2], vals[2] = (xe, fe) if fe < fr else (xr, fr)
        elif fr < vals[1]:
            pts[2], vals[2] = xr, fr
        else:
            xc = [cen[j] + 0.5 * (pts[2][j] - cen[j]) for j in range(2)]
            fc = f(xc)
            if fc < vals[2]:
                pts[2], vals[2] = xc, fc
            else:
                for i in (1, 2):
                    pts[i] = [(pts[i][j] + pts[0][j]) / 2 for j in range(2)]
                    vals[i] = f(pts[i])
    best = min(range(3), key=lambda i: vals[i])
    return pts[best], vals[best]

def main():
    rows = []
    rows.append(("SEv_target_at_SR0", se_target(0.0), "K0>0 gives negative SE at SR=0 (fit artifact); crosses 0 at SR~0.027"))
    rows.append(("SEprime_at_SR0", se_prime(0.0), ">1 => S=0 mapping infeasible at SR->0 (se_mix<0)"))
    for sr in (0.25, 0.5, 0.75, 1.0, 1.25, 1.5):
        rows.append((f"SEv_target_SR{sr}", se_target(sr), f"TEv={se_target(sr)/sr:.3f}"))
    # validation of the replica against published Prog.3.2 outputs (SCRE / YAM6 M,C fits)
    def fit_mc(srm, scpd):
        curve = integrate(srm, scpd)
        pts = [(sr, math.log(max(1e-12, 1 - se))) for sr, se, vd, vm in curve if 0.3 <= sr <= 1.4 and abs(sr * 10 - round(sr * 10)) < 1e-9]
        n = len(pts); sx = sum(p[0] for p in pts); sy = sum(p[1] for p in pts)
        sxx = sum(p[0] ** 2 for p in pts); sxy = sum(p[0] * p[1] for p in pts)
        m = (n * sxy - sx * sy) / (n * sxx - sx * sx)
        return m, (sy - m * sx) / n
    m_c, c_c = fit_mc(0.74, 0.0)
    rows.append(("replica_SCRE_M", m_c, "published theory fit M=-1.5644"))
    rows.append(("replica_SCRE_C", c_c, "published theory fit C=0.1457"))
    m_y, c_y = fit_mc(0.68, 0.17)
    rows.append(("replica_YAM6_M", m_y, "published theory fit M=-1.3610 (SRM=0.68 inferred in literature)"))
    rows.append(("replica_YAM6_C", c_y, "published theory fit C=0.1492"))
    # 1-param (S=0) and 2-param fits to YAM14 SEv
    best1 = None
    srm = 0.40
    while srm <= 1.20:
        e, _ = fit_err((srm,), s_free=False)
        if best1 is None or e < best1[1]: best1 = (srm, e)
        srm += 0.01
    rows.append(("fit1_S0_SRM", best1[0], f"RMS SE err={math.sqrt(best1[1]):.4f}"))
    (srm2, scpd2), e2 = nelder_mead(lambda p: fit_err(p, True)[0] if (0.1 < p[0] < 1.5 and 0 <= p[1] <= 0.9) else 1e9,
                                   [best1[0], 0.08])
    _, info = fit_err((srm2, scpd2), True)
    maxerr, curve = info
    rows.append(("fit2_SRM", srm2, f"RMS SE err={math.sqrt(e2):.4f} max|err|={maxerr:.4f} over SR 0.05..1.8"))
    rows.append(("fit2_SCPD", scpd2, "SCAT1=0, SRPD=0, YMAX=1 (standard Blair1990 family)"))
    vdmax = max(vd for _, se, vd, vm in curve)
    rows.append(("fit2_displacement_volume_peak", vdmax, "fraction of cylinder volume; must be <=1"))
    se125 = [se for sr, se, vd, vm in curve if abs(sr - 1.25) < 5e-4][0]
    rows.append(("fit2_SE_at_SR1.25", se125, f"target={se_target(1.25):.4f} TE={se125/1.25:.3f}"))
    dest = os.path.join(HERE, "yam14-bank-results.csv")
    with open(dest, "w", newline="") as fh:
        w = csv.writer(fh); w.writerow(["quantity", "value", "note"]); w.writerows(rows)
    for r in rows: print(r)
    print("wrote", dest)

if __name__ == "__main__":
    main()
