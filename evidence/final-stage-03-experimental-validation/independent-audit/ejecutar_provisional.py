#!/usr/bin/env python3
"""Metricas provisionales de auditoria sobre artefactos YA existentes.

La campana de etapa 3 de Codex NO se ha ejecutado (manifiesto:
campaign_started=false, verificado por verificar-manifiesto.py). Este
script NO la repite: recalcula metricas independientes sobre (a) los
artefactos de la etapa 2 en artifacts/final-stage-02 (build a02df6f,
banco predictivo: variantes Scre/Zonal/Wiebe de Cartwright D; ojo, no son
las entradas congeladas de etapa 3, que usan friccion Blair 1996 explicita
y celdas 24/48), (b) evidence/2t-predictive-solver-development/x30.csv
(Scre historico, friccion del banco previo) y (c) la comparacion TCC-III
archivada en experimental-validation-13. Sirven para probar la cadena de
comparacion y dar indicios; el veredicto de etapa 3 sigue NOT VALIDATED
hasta que Codex genere los CSV de la campana congelada, momento en el que
comparar.py se reejecuta sin cambiar criterios.

Salida: METRICAS-INDEPENDIENTES.csv junto a este script.
"""
import csv, math, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE))
import comparar as C  # noqa: E402

CAB = C.METRICAS_CABECERA
filas = []


def add(**kw):
    base = {k: "" for k in CAB}
    base.update({k: ("" if v is None else v) for k, v in kw.items()})
    filas.append(base)


def fmt(x):
    return round(x, 6) if isinstance(x, float) else x


# --- Cartwright D: potencia (un punto) contra Fig. 5.28 (26,0 +- 0,7 kW) ---
MED_POT = 26.0
for variante in ("Scre", "Zonal", "Wiebe"):
    cur = C.leer_csv(ROOT / f"artifacts/final-stage-02/cartwright-final/Cartwright-D-11740-{variante}.curve.csv")[0]
    p_kw = float(cur["p_shaft_w"]) / 1000
    add(caso="cartwright-d", observable="potencia_eje_kW", ambito="provisional_archivo_etapa2",
        fuente_resultados_sim=f"artifacts/final-stage-02/cartwright-final/Cartwright-D-11740-{variante}.curve.csv (build a02df6f)",
        fuente_medida="evidence/blair-engine-gas-dynamics-validation/cartwright-digitized.csv fig528 (26,0 kW, sigma 0,7)",
        n=1, sesgo=fmt(p_kw - MED_POT), mae=fmt(abs(p_kw - MED_POT)),
        rmse=fmt(abs(p_kw - MED_POT)), max_abs=fmt(abs(p_kw - MED_POT)), unidad="kW",
        criterio_congelado="pico +-10% (etapa 2); lectura +-0,7 kW",
        veredicto="NOT VALIDATED",
        notas=f"Provisional banco predictivo, no campana etapa 3. Error {100*(p_kw-MED_POT)/MED_POT:+.1f}% sobre 26,0 kW")


# --- Cartwright D: presion angular (traza Zonal) contra Fig. 5.33 ---
class A:  # namespace minimo para cmd_angular
    pass


for cantidad, fase in (("fig533_cylinder_expansion_measured", "expansion"),
                       ("fig533_cylinder_compression_measured", "compresion")):
    a = A()
    a.traza = str(ROOT / "artifacts/final-stage-02/cartwright-final/Cartwright-D-11740-Zonal.trace.csv")
    a.digitizado = str(ROOT / "evidence/blair-engine-gas-dynamics-validation/cartwright-digitized.csv")
    a.cantidad, a.caso, a.sensor_100mm = cantidad, "cartwright-d", False
    r = C.cmd_angular(a)
    m = r["metricas_bar"]
    add(caso="cartwright-d", observable=f"presion_cilindro_{fase}_bar", ambito="provisional_archivo_etapa2",
        fuente_resultados_sim="artifacts/final-stage-02/cartwright-final/Cartwright-D-11740-Zonal.trace.csv",
        fuente_medida="cartwright-digitized.csv fig533 (sigma 1,5 expansion / 0,5-2,0 compresion bar)",
        n=m["n"], sesgo=fmt(m["sesgo"]), mae=fmt(m["mae"]), rmse=fmt(m["rmse"]),
        max_abs=fmt(m["max_abs"]), unidad="bar",
        criterio_congelado="sesgo/RMSE por fase sin realinear (etapa 2)",
        veredicto="NOT VALIDATED",
        notas=f"Ventana traza {r['ventana_traza_deg']} (EVO->EVO); sigma medida comparable al RMSE: ver detalle en JSON")


# --- Cartwright: escape Fig. 5.32 no comparable por plano ---
add(caso="cartwright-d", observable="presion_escape_100mm_ratio", ambito="provisional_archivo_etapa2",
    fuente_resultados_sim="traza: presion en cara del puerto (plano distinto)",
    fuente_medida="cartwright-digitized.csv fig532 (transductor a 100 mm, sigma 0,08)",
    n=0, unidad="ratio p/patm", criterio_congelado="mismo plano de medicion",
    veredicto="NOT VALIDATED",
    notas="NO COMPARABLE: cara del puerto != 100 mm aguas abajo. Requiere serie en ese plano de la campana")

# --- Cartwright: TE (denominador ambiguo en la medida) ---
cur = C.leer_csv(ROOT / "artifacts/final-stage-02/cartwright-final/Cartwright-D-11740-Scre.curve.csv")[0]
for col in ("te_metered", "te_gross_transfer"):
    v = float(cur[col])
    add(caso="cartwright-d", observable=col, ambito="provisional_archivo_etapa2",
        fuente_resultados_sim="artifacts/.../Cartwright-D-11740-Scre.curve.csv",
        fuente_medida="cartwright-digitized.csv fig529_TE (0,68, sigma 0,03, denominador ambiguo)",
        n=1, sesgo=fmt(v - 0.68), mae=fmt(abs(v - 0.68)), rmse=fmt(abs(v - 0.68)),
        max_abs=fmt(abs(v - 0.68)), unidad="adimensional",
        criterio_congelado="TE solo con denominador declarado (etapa 2)",
        veredicto="NOT VALIDATED",
        notas="La medida 0,68 no declara denominador: compatible con metered/bruta dentro de lectura; no certifica ninguna")


# --- X30 Senior/Junior: potencia (banco predictivo previo, NO campana) ---
X30SIM = ROOT / "evidence/2t-predictive-solver-development/x30.csv"
X30MED = ROOT / "evidence/real-engines/x30-measured.csv"
for eng in ("Senior", "Junior"):
    class P:  # namespace minimo para cmd_potencia
        pass
    p = P()
    p.sim, p.medido, p.engine = str(X30SIM), str(X30MED), eng
    p.sim_engine, p.variante, p.caso = eng, "Scre", f"x30-{eng.lower()}"
    r = C.cmd_potencia(p)
    m = r["potencia"]
    mt = r["par_derivado"]
    add(caso=f"x30-{eng.lower()}", observable="potencia_eje_kW", ambito="provisional_banco_predictivo_previo",
        fuente_resultados_sim="evidence/2t-predictive-solver-development/x30.csv variante=Scre (12/32 celdas, banco previo)",
        fuente_medida="evidence/real-engines/x30-measured.csv (Fig.10; lectura +-0,2 kW)",
        n=m["n"], sesgo=fmt(m["sesgo"]), mae=fmt(m["mae"]), rmse=fmt(m["rmse"]),
        max_abs=fmt(m["max_abs"]), unidad="kW",
        peak_sim_rpm=r["peak_sim_rpm"], peak_med_rpm=r["peak_med_rpm"],
        delta_peak_rpm=r["delta_peak_rpm"],
        criterio_congelado="pico +-10% y +-250 rpm (etapa 2)",
        veredicto="NOT VALIDATED",
        notas=f"Excluidos no periodicos sim: {r['excluidos_no_periodicos']}; par (derivado en origen) sesgo {mt['sesgo']:.2f} Nm n={mt['n']}")
    # diferencial se calcula una sola vez tras el bucle


class D:
    pass


d = D()
d.sim_a, d.sim_b = str(X30SIM), str(X30SIM)
d.medido = str(X30MED)
d.engine_a, d.engine_b, d.sim_engine_a, d.sim_engine_b = "Senior", "Junior", "Senior", "Junior"
d.variante_a = d.variante_b = "Scre"
d.caso = "x30-diferencial"
r = C.cmd_diferencial(d)
m = r["metricas_sobre_diferencia"]
add(caso="x30-diferencial-junior-senior", observable="diferencial_potencia_kW",
    ambito="provisional_banco_predictivo_previo",
    fuente_resultados_sim="evidence/2t-predictive-solver-development/x30.csv variante=Scre",
    fuente_medida="evidence/real-engines/x30-measured.csv (diferencia de lecturas +-0,4 kW)",
    n=m["n"], sesgo=fmt(m["sesgo"]), mae=fmt(m["mae"]), rmse=fmt(m["rmse"]),
    max_abs=fmt(m["max_abs"]), unidad="kW",
    criterio_congelado="diferencial por regimen en rpm comunes (etapa 2)",
    veredicto="NOT VALIDATED",
    notas="Diferencial Junior-Senior (restriccion 22,7 mm): aisla el escape sin ajustar otros subsistemas")


# --- TCC-III: recalculado desde la comparacion archivada de la etapa 13 ---
def metricas_de(vals):
    v = [x for x in vals if math.isfinite(x)]
    if not v:
        return {"n": 0, "sesgo": None, "mae": None, "rmse": None, "max_abs": None}
    return {"n": len(v), "sesgo": sum(v) / len(v), "mae": sum(abs(x) for x in v) / len(v),
            "rmse": math.sqrt(sum(x * x for x in v) / len(v)), "max_abs": max(abs(x) for x in v)}


tcc_rows = [r for r in C.leer_csv(ROOT / "evidence/experimental-validation-13/tcc-iii-comparacion.csv")
            if r.get("serie") == "Presión"]
fases = {"admision_intercambio": (0, 240.8), "compresion": (240.8, 360),
         "expansion": (360, 484.8), "escape": (484.8, 720.0)}
for nombre, (lo, hi) in fases.items():
    ds = [float(r["error"]) for r in tcc_rows if lo <= float(r["coordenada"]) < hi]
    m = metricas_de(ds)
    add(caso="tcc-iii", observable=f"presion_camara_{nombre}_bar", ambito="provisional_etapa13_archivada",
        fuente_resultados_sim="evidence/experimental-validation-13/tcc-iii-comparacion.csv (Dino2 etapa 13, base 3cab714)",
        fuente_medida="evidence/experimental-validation-13/tcc-iii/chamberPressure.txt (Pa->bar)",
        n=m["n"], sesgo=fmt(m["sesgo"]), mae=fmt(m["mae"]), rmse=fmt(m["rmse"]),
        max_abs=fmt(m["max_abs"]), unidad="bar",
        criterio_congelado="error por fase sin realinear (protocolo 13)",
        veredicto="NOT VALIDATED",
        notas="Arrastre 4T 800 rpm; sesion de la curva no emparejada con tabla A2. No valida subsistemas 2T")


# --- Filas de campana pendiente (etapa 3 congelada sin ejecutar) ---
for caso, obs, nota in [
    ("cartwright-c", "potencia_eje_kW+presion_angular", "Reservado sin ajuste; campaña etapa 3 no ejecutada (campaign_started=false)"),
    ("cartwright-d", "potencia_eje_kW_campana24_48", "Entradas congeladas workspace; D estricta (Throw) previsiblemente fuera de dominio: registrar estado"),
    ("x30-senior", "potencia_eje_kW_campana24_48", "Campaña etapa 3 no ejecutada; 20 regimenes 6500-16000 rpm por motor"),
    ("x30-junior", "potencia_eje_kW_campana24_48", "Reservado sin ajuste; campaña etapa 3 no ejecutada"),
    ("greeves-mk-i", "potencia_freno", "Sin proyecto ejecutable: admision por piston sin subsistema, escape doble, IVO con signo ambiguo en ledger"),
    ("greeves-mk-ii", "potencia_freno", "Reservado sin ajuste; idem Mk I"),
    ("greeves-mk-iii", "potencia_freno", "Reservado sin ajuste; idem Mk I"),
    ("lj465q", "potencia_par_bsfc", "Sin serie medida local digitalizada; solo nominal 38,5 kW y proxy 4T"),
]:
    add(caso=caso, observable=obs, ambito="campana_etapa3_pendiente", veredicto="NOT VALIDATED", notas=nota)


# --- Sensibilidad de malla documental (etapa 1, caso sintetico) ---
add(caso="numerica-sintetico-etapa1", observable="sensibilidad_malla_potencia_pct",
    ambito="documental_etapa1", fuente_resultados_sim="evidence/final-stage-01-numerical-closure/CONVERGENCIA.csv",
    fuente_medida="sin medida (verificacion numerica)", n=3, unidad="%",
    criterio_congelado="APTO CONDICIONADO etapa 1",
    veredicto="NOT VALIDATED",
    notas="48->96: +2,23% potencia (criterio <2% no alcanzado); 24->48 +4,27%; paso temporal <0,03%")

salida = HERE / "METRICAS-INDEPENDIENTES.csv"
with open(salida, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=CAB)
    w.writeheader()
    w.writerows(filas)
print(f"filas={len(filas)} -> {salida}")
for row in filas:
    print(row["caso"], "|", row["observable"], "| n=", row["n"], "| rmse=", row["rmse"], "|", row["veredicto"])
