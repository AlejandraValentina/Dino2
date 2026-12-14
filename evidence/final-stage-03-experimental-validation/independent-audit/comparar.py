#!/usr/bin/env python3
"""Auditoria independiente Dino2 etapa 3: comparaciones sin realinear.

Trabaja sobre CSV generados por la campana de Codex (y, provisionalmente,
sobre artefactos archivados). Nunca desplaza ejes, fases ni ceros: empareja
por rpm exacto o interpola la simulacion sobre el angulo medido en su misma
referencia declarada (ventana EVO mostrada aparte). Omite lineas '#'
(provenance que Dino2 anade al final de sus CSV).

Formatos de simulacion aceptados:
  A) Curva Dino2 CLI: columnas rpm, status, p_shaft_w, t_shaft_nm, pi_w...
  B) Banco predictivo: engine, rpm, variant, status, p_shaft_w...
Formatos medidos:
  X30:   engine, rpm, bank_power_kw, torque_derived_nm (derivado en origen)
  Cartw.: quantity, angle_deg_atdc, value, unit, sigma (digitizado)
  TCC:   dos columnas (angulo_deg, presion_Pa) sin cabecera

Uso (ver docstrings de subcomandos). Salida JSON por stdout; con --salida
anade una fila de metricas agregadas a un CSV (cabecera fija METRICAS).
"""
import argparse, csv, json, math, sys
from pathlib import Path

METRICAS_CABECERA = ["caso", "observable", "ambito", "fuente_resultados_sim",
    "fuente_medida", "n", "sesgo", "mae", "rmse", "max_abs", "unidad",
    "peak_sim_rpm", "peak_med_rpm", "delta_peak_rpm", "criterio_congelado",
    "veredicto", "notas"]


def leer_csv(path):
    lineas = [l for l in Path(path).read_text(encoding="utf-8-sig", errors="replace").splitlines()
              if l.strip() and not l.lstrip().startswith("#")]
    return list(csv.DictReader(lineas))


def f(row, *nombres):
    for n in nombres:
        if n in row and row[n] not in (None, "", " "):
            try:
                return float(row[n])
            except ValueError:
                continue
    return None


def metricas(diffs):
    d = [x for x in diffs if x is not None and math.isfinite(x)]
    if not d:
        return {"n": 0, "sesgo": None, "mae": None, "rmse": None, "max_abs": None}
    return {"n": len(d), "sesgo": sum(d) / len(d),
            "mae": sum(abs(x) for x in d) / len(d),
            "rmse": math.sqrt(sum(x * x for x in d) / len(d)),
            "max_abs": max(abs(x) for x in d)}


def cargar_sim_potencia(path, variante=None, engine=None):
    """Devuelve {rpm: fila} con p_eje_kW y (si existe) par_Nm directos."""
    rows = leer_csv(path)
    out, excluidos = {}, 0
    cols = rows[0].keys() if rows else []
    es_predictivo = "variant" in cols and "p_shaft_w" in cols
    for r in rows:
        st = (r.get("status") or "").strip()
        if st and st != "periodic":
            excluidos += 1
            continue
        if es_predictivo:
            if variante and (r.get("variant") or "") != variante:
                continue
            if engine and (r.get("engine") or "") != engine:
                continue
        if "id" in r:  # formato campana etapa 3: id tipo x30-senior-8500
            rid = (r.get("id") or "").lower()
            if engine and not rid.startswith(engine.lower()):
                continue
            if variante and variante.lower() not in rid:
                continue
        rpm = f(r, "rpm")
        p = f(r, "p_shaft_w", "p_kw", "power_kw")
        if rpm is None or p is None:
            continue
        p_kw = p / 1000.0 if "p_shaft_w" in r else p
        par = f(r, "t_shaft_nm", "torque_nm")
        if par is None and rpm > 0:  # derivado de la misma potencia (declarado)
            par = p_kw * 1000.0 / (2 * math.pi * rpm / 60.0)
        out[int(round(rpm))] = {"rpm": int(round(rpm)), "p_eje_kw": p_kw,
                                "par_nm": par, "pi_kw": (f(r, "pi_w") or 0) / 1000.0 if "pi_w" in r else None,
                                "fresh_mg": (f(r, "fresh_trapped_kg") or 0) * 1e6 if "fresh_trapped_kg" in r else None,
                                "checkeado_estado": st or "sin_columna"}
    return out, excluidos


def cargar_medida_x30(path, engine):
    rows = leer_csv(path)
    out = {}
    for r in rows:
        if (r.get("engine") or "") != engine:
            continue
        out[int(float(r["rpm"]))] = {"rpm": int(float(r["rpm"])),
                                     "p_eje_kw": float(r["bank_power_kw"]),
                                     # torque_derived_nm: DERIVADO de la potencia en origen, no medido
                                     "par_nm": float(r["torque_derived_nm"]) if r.get("torque_derived_nm") else None}
    return out


def pico(tabla):
    if not tabla.values():
        return None, None
    r = max(tabla.values(), key=lambda x: x["p_eje_kw"])
    return r["rpm"], r["p_eje_kw"]


def cmd_potencia(args):
    sim, excl = cargar_sim_potencia(args.sim, args.variante, args.sim_engine)
    med = cargar_medida_x30(args.medido, args.engine)
    comunes = sorted(set(sim) & set(med))
    diffs_p = [sim[r]["p_eje_kw"] - med[r]["p_eje_kw"] for r in comunes]
    diffs_t = [sim[r]["par_nm"] - med[r]["par_nm"] for r in comunes
               if sim[r]["par_nm"] is not None and med[r]["par_nm"] is not None]
    ps, pp = pico(sim), pico(med)
    res = {"caso": args.caso, "observable": "potencia_eje_kW", "comando": "potencia",
           "n_comunes": len(comunes), "rpm_comunes": comunes,
           "sim_solo": sorted(set(sim) - set(med)), "med_solo": sorted(set(med) - set(sim)),
           "excluidos_no_periodicos": excl,
           "potencia": metricas(diffs_p), "par_derivado": metricas(diffs_t),
           "peak_sim_rpm": ps[0], "peak_sim_kw": ps[1],
           "peak_med_rpm": pp[0], "peak_med_kw": pp[1],
           "delta_peak_rpm": (ps[0] - pp[0]) if ps[0] and pp[0] else None,
           "detalle_por_rpm": [{"rpm": r, "sim_kw": sim[r]["p_eje_kw"],
                                "med_kw": med[r]["p_eje_kw"],
                                "diff_kw": sim[r]["p_eje_kw"] - med[r]["p_eje_kw"]} for r in comunes]}
    return res


def interp(xs, ys, x):
    if x < xs[0] or x > xs[-1]:
        return None
    for i in range(1, len(xs)):
        if xs[i] >= x:
            if xs[i] == xs[i - 1]:
                return ys[i]
            t = (x - xs[i - 1]) / (xs[i] - xs[i - 1])
            return ys[i - 1] + t * (ys[i] - ys[i - 1])
    return ys[-1]


def cargar_traza(path):
    rows = leer_csv(path)
    ang = [f(r, "angle_from_tdc_deg", "angle_deg", "angle") for r in rows]
    pres = [f(r, "p_cylinder_pa", "pressure_pa", "p_pa") for r in rows]
    pares = sorted((a, p) for a, p in zip(ang, pres) if a is not None and p is not None)
    return [a for a, _ in pares], [p for _, p in pares]


def cmd_angular(args):
    """Compara p_cilindro(tracza) con digitizado Blair Fig.5.33 (bar).

    Referencia angular: la traza Dino2 cubre la ventana EVO->EVO
    (p. ej. 81..441 deg desde el PMS de encendido). Un angulo medido theta
    (0..360, PMS de encendido) se lleva a la ventana como theta si ya esta
    dentro, o theta+360 si no: es el mismo angulo absoluto del ciclo, no una
    realineacion. Se interpola la simulacion; nunca se desplaza la medida.
    fig532 (escape a 100 mm) exige --sensor-100mm: la presion de cara del
    puerto NO es ese plano y se rechaza mezclarlos.
    """
    xs, ys = cargar_traza(args.traza)
    rows = [r for r in leer_csv(args.digitizado) if r.get("quantity") == args.cantidad]
    if args.cantidad.startswith("fig532") and not args.sensor_100mm:
        return {"error": "PLANO DISTINTO: fig532 es escape a 100 mm del puerto; "
                          "la traza aporta presion en la cara. Pase --sensor-100mm "
                          "con una serie de ese plano o no compare.",
                "cantidad": args.cantidad, "n_medidos": len(rows)}
    detalle, diffs = [], []
    for r in rows:
        th = float(r["angle_deg_atdc"]); med_bar = float(r["value"])
        unidad = r.get("unit", "")
        factor = 1e5 if unidad == "bar" else (101325.0 if unidad == "ratio_p_patm" else 1.0)
        objetivo = th if xs[0] <= th <= xs[-1] else th + 360.0
        sim_pa = interp(xs, ys, objetivo)
        if sim_pa is None:
            detalle.append({"angulo_med_deg": th, "nota": "fuera de la ventana de traza"})
            continue
        sim_bar = sim_pa / 1e5
        d = sim_bar - med_bar / (factor / 1e5 if unidad == "bar" else 1) if unidad == "bar" else sim_bar - med_bar * 1.01325
        diffs.append(d)
        detalle.append({"angulo_med_deg": th, "angulo_en_ventana_deg": objetivo,
                        "sim_bar": sim_bar, "med_bar": med_bar if unidad == "bar" else med_bar * 1.01325,
                        "diff_bar": d, "sigma_med": r.get("sigma")})
    res = {"caso": args.caso, "observable": f"presion_{args.cantidad}", "comando": "angular",
           "ventana_traza_deg": [xs[0], xs[-1]], "metricas_bar": metricas(diffs),
           "detalle": detalle}
    return res


def cmd_diferencial(args):
    sim_a, _ = cargar_sim_potencia(args.sim_a, args.variante_a, args.sim_engine_a)
    sim_b, _ = cargar_sim_potencia(args.sim_b, args.variante_b, args.sim_engine_b)
    med_a = cargar_medida_x30(args.medido, args.engine_a)
    med_b = cargar_medida_x30(args.medido, args.engine_b)
    comunes = sorted(set(sim_a) & set(sim_b) & set(med_a) & set(med_b))
    dsim = [(sim_b[r]["p_eje_kw"] - sim_a[r]["p_eje_kw"]) for r in comunes]
    dmed = [(med_b[r]["p_eje_kw"] - med_a[r]["p_eje_kw"]) for r in comunes]
    diffs = [s - m for s, m in zip(dsim, dmed)]
    return {"caso": args.caso, "observable": "diferencial_potencia_kW",
            "comando": "diferencial", "n_comunes": len(comunes),
            "metricas_sobre_diferencia": metricas(diffs),
            "detalle": [{"rpm": r, "sim_diff_kw": s, "med_diff_kw": m}
                        for r, s, m in zip(comunes, dsim, dmed)]}


def cmd_sensibilidad(args):
    a, ea = cargar_sim_potencia(args.sim_24, args.variante, args.sim_engine)
    b, eb = cargar_sim_potencia(args.sim_48, args.variante, args.sim_engine)
    comunes = sorted(set(a) & set(b))
    filas = []
    for r in comunes:
        filas.append({"rpm": r, "p24_kw": a[r]["p_eje_kw"], "p48_kw": b[r]["p_eje_kw"],
                      "delta_p_pct": 100 * (b[r]["p_eje_kw"] - a[r]["p_eje_kw"]) / a[r]["p_eje_kw"] if a[r]["p_eje_kw"] else None,
                      "fresh24_mg": a[r]["fresh_mg"], "fresh48_mg": b[r]["fresh_mg"],
                      "delta_fresh_pct": 100 * (b[r]["fresh_mg"] - a[r]["fresh_mg"]) / a[r]["fresh_mg"]
                      if a[r]["fresh_mg"] and b[r]["fresh_mg"] else None})
    return {"caso": args.caso, "observable": "sensibilidad_malla_24_48", "comando": "sensibilidad",
            "n_comunes": len(comunes), "excluidos_24": ea, "excluidos_48": eb, "detalle": filas}


def cmd_tcc(args):
    """TCC-III: fases A1 congeladas; origen PMS escape (0..720). Sin desplazar."""
    xs, ys = cargar_traza(args.traza)
    med = []
    for linea in Path(args.medido).read_text(encoding="utf-8", errors="replace").splitlines():
        p = linea.split()
        if len(p) >= 2:
            try:
                med.append((float(p[0]), float(p[1])))
            except ValueError:
                pass
    fases = {"admision_intercambio": (0, 240.8), "compresion": (240.8, 360),
             "expansion": (360, 484.8), "escape": (484.8, 720.0)}
    por_fase, total = {}, []
    for nombre, (lo, hi) in fases.items():
        ds = []
        for ang, pmed in med:
            if lo <= ang < hi:
                s = interp(xs, ys, ang)
                if s is not None:
                    ds.append(s / 1e5 - pmed / 1e5)
        por_fase[nombre] = metricas(ds)
        total += ds
    return {"caso": args.caso, "observable": "presion_camara_bar_TCC", "comando": "tcc",
            "total": metricas(total), "por_fase_bar": por_fase,
            "n_medidos": len(med), "ventana_sim_deg": [xs[0], xs[-1]] if xs else None}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("potencia"); p.add_argument("--sim", required=True); p.add_argument("--medido", required=True)
    p.add_argument("--engine", required=True); p.add_argument("--sim-engine"); p.add_argument("--variante")
    p.add_argument("--caso"); p.set_defaults(fn=cmd_potencia)
    a = sub.add_parser("angular"); a.add_argument("--traza", required=True); a.add_argument("--digitizado", required=True)
    a.add_argument("--cantidad", required=True); a.add_argument("--caso"); a.add_argument("--sensor-100mm", action="store_true")
    a.set_defaults(fn=cmd_angular)
    d = sub.add_parser("diferencial"); d.add_argument("--sim-a", required=True); d.add_argument("--sim-b", required=True)
    d.add_argument("--medido", required=True); d.add_argument("--engine-a", required=True); d.add_argument("--engine-b", required=True)
    d.add_argument("--sim-engine-a"); d.add_argument("--sim-engine-b"); d.add_argument("--variante-a"); d.add_argument("--variante-b")
    d.add_argument("--caso"); d.set_defaults(fn=cmd_diferencial)
    s = sub.add_parser("sensibilidad"); s.add_argument("--sim-24", required=True); s.add_argument("--sim-48", required=True)
    s.add_argument("--sim-engine"); s.add_argument("--variante"); s.add_argument("--caso"); s.set_defaults(fn=cmd_sensibilidad)
    t = sub.add_parser("tcc"); t.add_argument("--traza", required=True); t.add_argument("--medido", required=True)
    t.add_argument("--caso"); t.set_defaults(fn=cmd_tcc)
    args = ap.parse_args()
    print(json.dumps(args.fn(args), indent=1, ensure_ascii=False))


if __name__ == "__main__":
    main()
