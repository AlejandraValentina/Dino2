#!/usr/bin/env python3
"""Reconstruct archived X30 trace time axes and inventory available fields; no engine run."""
from __future__ import annotations
import csv, hashlib, json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "evidence/experimental-validation-13/x30-root-cause"
OUT = Path(__file__).resolve().parent
RPMS = (8500, 11500, 13500)

def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()

summary = []
for rpm in RPMS:
    src = SOURCE / f"transfer-1d-scavenging-trace-{rpm}.csv"
    rows = list(csv.DictReader(line for line in src.open(newline="", encoding="utf-8-sig")
                               if not line.startswith("#")))
    if not rows:
        raise SystemExit(f"empty trace: {src}")
    converted = []
    theta0 = float(rows[0]["angle_from_tdc_deg"])
    previous_t = None
    for row in rows:
        theta = float(row["angle_from_tdc_deg"])
        time = (theta - theta0) / (6 * rpm)
        row["time_from_trace_start_s"] = f"{time:.12g}"
        row["dt_from_previous_s"] = "" if previous_t is None else f"{time - previous_t:.12g}"
        previous_t = time
        converted.append(row)
    def integrate_between(key, lo, hi):
        total = 0.0
        for k in range(lo, hi):
            ta = float(converted[k]["time_from_trace_start_s"])
            tb = float(converted[k + 1]["time_from_trace_start_s"])
            total += .5 * (float(rows[k][key] or 0) + float(rows[k + 1][key] or 0)) * (tb - ta)
        return total
    raw_transfer_share, raw_return_share = [], []
    for i in range(len(rows)):
        lo, hi = max(0, i - 2), min(len(rows) - 1, i + 2)
        transfer_integral = integrate_between("transfer_kg_s", lo, hi)
        exhaust_integral = integrate_between("exhaust_out_kg_s", lo, hi)
        fresh_exhaust_integral = integrate_between("fresh_exhaust_out_kg_s", lo, hi)
        transfer_tag = (float(rows[hi]["fresh_cylinder_kg"]) - float(rows[lo]["fresh_cylinder_kg"]) +
                        fresh_exhaust_integral)
        raw_transfer_share.append(transfer_tag / transfer_integral if abs(transfer_integral) > 1e-12 else None)
        raw_return_share.append(fresh_exhaust_integral / exhaust_integral if abs(exhaust_integral) > 1e-12 else None)

    def interpolate_missing(raw, eligible):
        anchors = [i for i, x in enumerate(raw) if x is not None and 0 <= x <= 1 and eligible(i)]
        if not anchors:
            raise SystemExit(f"no physical tracer-fraction anchors in {rpm} rpm trace")
        filled, interpolated = list(raw), [False] * len(raw)
        for i in range(len(raw)):
            if i in anchors:
                filled[i] = raw[i]
                continue
            before = [j for j in anchors if j < i]
            after = [j for j in anchors if j > i]
            if before and after:
                a, b = before[-1], after[0]
                xa, xb = float(rows[a]["angle_from_tdc_deg"]), float(rows[b]["angle_from_tdc_deg"])
                x = float(rows[i]["angle_from_tdc_deg"])
                filled[i] = raw[a] + (raw[b] - raw[a]) * (x - xa) / (xb - xa)
            else:
                filled[i] = raw[before[-1] if before else after[0]]
            interpolated[i] = True
        return filled, interpolated

    transfer_share, transfer_interpolated = interpolate_missing(raw_transfer_share,
        lambda i: float(rows[i]["transfer_kg_s"]) > 0)
    return_share, return_interpolated = interpolate_missing(raw_return_share,
        lambda i: float(rows[i]["exhaust_out_kg_s"]) < 0)
    fraction_diag = []
    for i, row in enumerate(converted):
        row["transfer_fresh_fraction"] = "" if transfer_share[i] is None else f"{transfer_share[i]:.12g}"
        row["transfer_fraction_interpolated"] = str(transfer_interpolated[i]).lower()
        row["exhaust_return_fresh_fraction"] = "" if return_share[i] is None else f"{return_share[i]:.12g}"
        row["return_fraction_interpolated"] = str(return_interpolated[i]).lower()
        if float(rows[i]["transfer_kg_s"]) > 0 or float(rows[i]["exhaust_out_kg_s"]) < 0:
            fraction_diag.append({"rpm": rpm, "angle_deg": row["angle_from_tdc_deg"],
                "transfer_rate_kg_s": rows[i]["transfer_kg_s"],
                "exhaust_rate_kg_s": rows[i]["exhaust_out_kg_s"],
                "transfer_fraction_raw": "" if raw_transfer_share[i] is None else raw_transfer_share[i],
                "transfer_fraction_used": row["transfer_fresh_fraction"],
                "transfer_interpolated": transfer_interpolated[i],
                "exhaust_return_fraction_raw": "" if raw_return_share[i] is None else raw_return_share[i],
                "exhaust_return_fraction_used": row["exhaust_return_fresh_fraction"],
                "return_interpolated": return_interpolated[i]})
    with (OUT / f"tracer-boundary-reconstruction-{rpm}.csv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fraction_diag[0].keys()); w.writeheader(); w.writerows(fraction_diag)
    out = OUT / f"x30-senior-{rpm}-reconstructed.csv"
    with out.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=[*converted[0].keys()])
        writer.writeheader(); writer.writerows(converted)
    replay_keys = ("rpm", "angle_from_tdc_deg", "time_from_trace_start_s", "p_cylinder_pa",
                   "t_cylinder_k", "p_crankcase_pa", "t_crankcase_k", "transfer_kg_s",
                   "exhaust_out_kg_s", "v_cylinder_m3", "fresh_cylinder_kg", "total_cylinder_kg",
                   "fresh_exhaust_out_kg_s", "exhaust_first_cell_t_k", "transfer_fresh_fraction",
                   "exhaust_return_fresh_fraction")
    replay_path = OUT / f"x30-senior-{rpm}-replay-input.csv"
    with replay_path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=replay_keys); writer.writeheader()
        writer.writerows({k: row[k] for k in replay_keys} for row in converted)

    def values(key): return [float(r[key] or 0) for r in rows]
    def integrate(key):
        total = 0.0
        for i in range(len(rows)-1):
            t0 = (float(rows[i]["angle_from_tdc_deg"])-theta0)/(6*rpm)
            t1 = (float(rows[i+1]["angle_from_tdc_deg"])-theta0)/(6*rpm)
            total += .5*(float(rows[i][key] or 0)+float(rows[i+1][key] or 0))*(t1-t0)
        return total
    sample_angle = 180.2156
    upper = next(i for i in range(1, len(rows)) if float(rows[i]["angle_from_tdc_deg"]) >= sample_angle)
    a, b = rows[upper-1], rows[upper]
    frac = (sample_angle-float(a["angle_from_tdc_deg"]))/(float(b["angle_from_tdc_deg"])-float(a["angle_from_tdc_deg"]))
    at = {}
    for key in ("p_cylinder_pa", "t_cylinder_k", "p_crankcase_pa", "t_crankcase_k", "transfer_kg_s",
                "exhaust_out_kg_s", "v_cylinder_m3", "fresh_cylinder_kg", "total_cylinder_kg",
                "jet_temperature_k", "fresh_exhaust_out_kg_s", "exhaust_first_cell_t_k"):
        av, bv = float(a[key] or 0), float(b[key] or 0)
        at[key] = av + frac*(bv-av)
    summary.append({
        "rpm": rpm, "rows": len(rows), "angle_start_deg": theta0,
        "angle_end_deg": float(rows[-1]["angle_from_tdc_deg"]),
        "span_deg": float(rows[-1]["angle_from_tdc_deg"])-theta0,
        "duration_s": (float(rows[-1]["angle_from_tdc_deg"])-theta0)/(6*rpm),
        "trace_sha256": sha256(src), "reconstructed_sha256": sha256(out),
        "transfer_integral_signed_kg": integrate("transfer_kg_s"),
        "exhaust_integral_signed_kg": integrate("exhaust_out_kg_s"),
        "fresh_exhaust_integral_signed_kg": integrate("fresh_exhaust_out_kg_s"),
        "transfer_min_kg_s": min(values("transfer_kg_s")), "transfer_max_kg_s": max(values("transfer_kg_s")),
        "exhaust_min_kg_s": min(values("exhaust_out_kg_s")), "exhaust_max_kg_s": max(values("exhaust_out_kg_s")),
        "volume_min_m3": min(values("v_cylinder_m3")), "volume_max_m3": max(values("v_cylinder_m3")),
        "p_cyl_min_pa": min(values("p_cylinder_pa")), "p_cyl_max_pa": max(values("p_cylinder_pa")),
        "t_cyl_min_k": min(values("t_cylinder_k")), "t_cyl_max_k": max(values("t_cylinder_k")),
        "near_180_2156_json": json.dumps(at, separators=(",", ":")),
        "source_tree": "historical simulator output; provenance comment says sourceTree=clean; not an experiment"
    })

with (OUT / "trace-summary.csv").open("w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=summary[0].keys()); w.writeheader(); w.writerows(summary)

audit = [
    ("ángulo y tiempo", "ángulo disponible; tiempo reconstruido por rpm constante", "integración exacta del tiempo de solver no exportada"),
    ("volumen del cilindro", "disponible por fila", "sin carencia en la traza"),
    ("p,T cilindro y cárter", "disponibles como referencias del solver", "no deben imponerse al estado del banco"),
    ("presión/temperatura de caras", "presiones de cara y temperaturas de cárter/cilindro/celda 1", "estado completo del donante en las caras no exportado"),
    ("caudales", "reed, transfer y escape firmados", "flujos por especie/zona y caudal de cortocircuito independiente no exportados"),
    ("masa y marcador fresco", "masa total y marcador fresco en cilindro; flujo fresco en escape", "marcador de crankcase/donante y partición por zona no exportados"),
    ("composición", "no disponible en estas trazas", "composición instantánea de cárter, cara, zona y escape necesaria; no puede reconstruirse unívocamente"),
    ("entalpía", "reconstruible sólo tras elegir composición y usar temperatura del donante", "no hay h de corriente ni temperaturas de cada especie"),
    ("lumbreras", "geometría y curvas de flujo en configuración asociada; actividad también visible en caudales", "ángulos efectivos de apertura/cierre no están en este CSV y dependen de config/convención"),
    ("gas retenido y zonas", "masa total/fresca global como diagnóstico", "inventarios extensivos residuales y frescos por zona no disponibles"),
]
with (OUT / "trajectory-field-audit.csv").open("w", newline="", encoding="utf-8") as f:
    w = csv.writer(f); w.writerow(("magnitud", "disponibilidad", "límite/hipótesis")); w.writerows(audit)

print(f"reconstructed traces={len(summary)}; outputs={OUT}")
