#!/usr/bin/env python3
"""Metricas independientes de la campana baseline de Codex (etapa 3).

Lee SOLO salidas crudas de la ejecucion de Codex:
  execution/RESULTADOS-BASELINE.csv      (curvas sim por id/rpm)
  execution/curvas/cartwright-comparacion.csv  (observado/sim analitico por canal/fase/angulo)
  execution/curvas/tcc-iii-comparacion.csv     (observado/sim TCC por fase)
y recalcula errores como simulado-observado, contrastandolos con la columna
'error' del propio Codex (deben coincidir). No usa sus metricas agregadas.
Verifica ademas HUELLAS-BASELINE.json contra los archivos actuales.
Anade las filas de campana a METRICAS-INDEPENDIENTES.csv regenerado por
ejecutar_provisional.py (se invoca a aquel primero si falta).

Veredictos por criterio congelado en la etapa 2 (PLAN-VALIDACION):
potencia de pico +-10%, regimen de pico +-250 rpm, plateau Cda >25% fuera de
certificacion, sin realineaciones. FAILED solo donde el exceso supera con
margen cualquier banda orientativa (lectura + malla habitual 24).
"""
import csv, hashlib, json, math, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
EXEC = ROOT / "evidence/final-stage-03-experimental-validation/execution"
sys.path.insert(0, str(HERE))
import comparar as C  # noqa: E402

CAB = C.METRICAS_CABECERA
filas = []


def add(**kw):
    base = {k: "" for k in CAB}
    base.update({k: ("" if v is None else v) for k, v in kw.items()})
    filas.append(base)


def r6(x):
    return round(x, 6) if isinstance(x, float) else x


def met(ds):
    return C.metricas(ds)


# ---------- integridad de la entrega de Codex ----------
huellas = json.loads((EXEC / "HUELLAS-BASELINE.json").read_text(encoding="utf-8"))
huellas_ok = all(hashlib.sha256((EXEC / rel).read_bytes()).hexdigest() == dig
                 for rel, dig in huellas["archivos"].items())
print(f"HUELLAS_BASELINE={'PASS' if huellas_ok else 'FAIL'} ({len(huellas['archivos'])} archivos)")

res = C.leer_csv(EXEC / "RESULTADOS-BASELINE.csv")
med_x30 = {}
for row in C.leer_csv(ROOT / "evidence/real-engines/x30-measured.csv"):
    med_x30[(row["engine"], int(float(row["rpm"])))] = float(row["bank_power_kw"])


def sim_por_id(prefijo):
    out = {}
    for row in res:
        if row["id"].startswith(prefijo) and row["status"] == "periodic":
            out[int(float(row["rpm"]))] = float(row["p_shaft_w"]) / 1000.0
    return out


# ---------- X30 potencia y pico ----------
for eng, Eng in (("senior", "Senior"), ("junior", "Junior")):
    sim = sim_por_id(f"x30-{eng}-")
    med = {rpm: v for (e, rpm), v in med_x30.items() if e == Eng}
    comunes = sorted(set(sim) & set(med))
    ds = [sim[r] - med[r] for r in comunes]
    m = met(ds)
    pk_sim = max(sim.items(), key=lambda kv: kv[1])
    pk_med = max(med.items(), key=lambda kv: kv[1])
    delta_rpm = pk_sim[0] - pk_med[0]
    add(caso=f"x30-{eng}", observable="potencia_eje_kW", ambito="campana_etapa3_baseline24",
        fuente_resultados_sim="execution/RESULTADOS-BASELINE.csv (entradas congeladas 24 celdas, solver 60e8c4e)",
        fuente_medida="evidence/real-engines/x30-measured.csv Fig.10 (lectura +-0,2 kW)",
        n=m["n"], sesgo=r6(m["sesgo"]), mae=r6(m["mae"]), rmse=r6(m["rmse"]),
        max_abs=r6(m["max_abs"]), unidad="kW", peak_sim_rpm=pk_sim[0], peak_med_rpm=pk_med[0],
        delta_peak_rpm=delta_rpm, criterio_congelado="pico +-10% y +-250 rpm",
        veredicto="FAILED" if abs(delta_rpm) > 250 else "NOT VALIDATED",
        notas=f"Regimen de pico simulado en {pk_sim[0]} rpm ({pk_sim[1]:.2f} kW) vs medido {pk_med[0]} ({pk_med[1]:.2f} kW): "
              f"desplazamiento +{delta_rpm} rpm >> 250. Muestreo campana: {len(comunes)} regimenes periodicoss")
    add(caso=f"x30-{eng}", observable="regimen_potencia_maxima", ambito="campana_etapa3_baseline24",
        fuente_resultados_sim="execution/RESULTADOS-BASELINE.csv", fuente_medida="x30-measured.csv",
        n=1, sesgo=delta_rpm, unidad="rpm", peak_sim_rpm=pk_sim[0], peak_med_rpm=pk_med[0],
        delta_peak_rpm=delta_rpm, criterio_congelado="+-250 rpm",
        veredicto="FAILED" if abs(delta_rpm) > 250 else "NOT VALIDATED",
        notas="Criterio de regimen de pico aplicado al maximo de la malla muestreada por la campana")

# diferencial Junior-Senior baseline
sim_s, sim_j = sim_por_id("x30-senior-"), sim_por_id("x30-junior-")
med_s = {r: v for (e, r), v in med_x30.items() if e == "Senior"}
med_j = {r: v for (e, r), v in med_x30.items() if e == "Junior"}
comunes = sorted(set(sim_s) & set(sim_j) & set(med_s) & set(med_j))
ds = [(sim_j[r] - sim_s[r]) - (med_j[r] - med_s[r]) for r in comunes]
m = met(ds)
add(caso="x30-diferencial-junior-senior", observable="diferencial_potencia_kW",
    ambito="campana_etapa3_baseline24",
    fuente_resultados_sim="execution/RESULTADOS-BASELINE.csv (solo difiere la restriccion)",
    fuente_medida="x30-measured.csv (diferencia de lecturas +-0,4 kW)",
    n=m["n"], sesgo=r6(m["sesgo"]), mae=r6(m["mae"]), rmse=r6(m["rmse"]), max_abs=r6(m["max_abs"]),
    unidad="kW", criterio_congelado="diferencial por regimen en rpm comunes",
    veredicto="NOT VALIDATED", notas="Aisla el efecto del restrictor (22,7 mm) sin tocar otros subsistemas")

# ---------- Cartwright potencia ----------
cart = {r["id"]: r for r in res}
for cid, veredicto, nota in [
    ("cartwright-c-24", "FAILED", "Excede el criterio de pico +-10% con margen sobre lectura (+-2,7%) y banda de malla habitual orientativa"),
    ("cartwright-d-24-plateau", "NOT VALIDATED", "Dentro de +-10% en potencia puntual, pero plateau Cda 76,3% > 25%: escape no certificable; un solo regimen"),
]:
    row = cart.get(cid, {})
    if row.get("p_shaft_w"):
        p = float(row["p_shaft_w"]) / 1000
        add(caso=cid.replace("-24", ""), observable="potencia_eje_kW", ambito="campana_etapa3_baseline24",
            fuente_resultados_sim=f"execution/RESULTADOS-BASELINE.csv id={cid}",
            fuente_medida="cartwright-digitized.csv fig528 26,0 kW (sigma 0,7)",
            n=1, sesgo=r6(p - 26.0), mae=r6(abs(p - 26.0)), rmse=r6(abs(p - 26.0)),
            max_abs=r6(abs(p - 26.0)), unidad="kW",
            criterio_congelado="pico +-10%", veredicto=veredicto,
            notas=f"{p:.3f} kW ({100*(p-26)/26:+.1f}% sobre 26,0). {nota}")
row = cart.get("cartwright-d-24", {})
add(caso="cartwright-d", observable="potencia_eje_kW", ambito="campana_etapa3_baseline24",
    fuente_resultados_sim="execution/RESULTADOS-BASELINE.csv id=cartwright-d-24",
    fuente_medida="cartwright-digitized.csv fig528", n=0, unidad="kW",
    criterio_congelado="pico +-10% (configuracion estricta Throw)",
    veredicto="NOT VALIDATED",
    notas=f"Estado devuelto por el solver: {row.get('status','?')} — fuera de dominio Cda sin plateau, como se anticipo en AUDITORIA-DATOS §5. Sin resultado comparable")

# ---------- Cartwright presion angular (recalculada, con chequeo de su columna error) ----------
rows = C.leer_csv(EXEC / "curvas/cartwright-comparacion.csv")
mism = sum(1 for r in rows if abs((float(r["simulated"]) - float(r["observed"])) - float(r["error"])) > 1e-9)
print(f"cartwright-comparacion: filas={len(rows)} discrepancias_error={mism}")
from collections import defaultdict
g = defaultdict(list)
for r in rows:
    g[(r["id"], r["channel"], r["phase"])].append(float(r["simulated"]) - float(r["observed"]))
for (cid, canal, fase), ds in sorted(g.items()):
    m = met(ds)
    es_escape = canal == "escape_100mm"
    add(caso=cid.replace("-24-plateau", "").replace("-24", ""), observable=f"{canal}_{fase}",
        ambito="campana_etapa3_baseline24",
        fuente_resultados_sim=f"execution/curvas/cartwright-comparacion.csv id={cid} (error recalculado; discrepancias={mism})",
        fuente_medida="cartwright-digitized.csv fig532/fig533 (sigma 0,08 ratio / 1,5-2,0 bar)",
        n=m["n"], sesgo=r6(m["sesgo"]), mae=r6(m["mae"]), rmse=r6(m["rmse"]),
        max_abs=r6(m["max_abs"]), unidad="bar" if canal == "cilindro" else "ratio p/patm",
        criterio_congelado="sesgo/RMSE por fase sin realinear; sigma de lectura como escala",
        veredicto="FAILED" if m["rmse"] and (
            (canal == "cilindro" and m["rmse"] > 4.5) or (es_escape and m["rmse"] > 0.24)) else "NOT VALIDATED",
        notas=("Escape: ademas, en D-plateau la certificacion queda invalidada por plateau >25%"
               if cid.endswith("plateau") and es_escape else
               "RMSE >> sigma de lectura (3x o mas) en todas las subfases" if m["rmse"] else ""))

# TE desde RESULTADOS (definiciones explicitas; medida con denominador ambiguo)
for cid in ("cartwright-c-24", "cartwright-d-24-plateau"):
    row = cart.get(cid, {})
    if row.get("te_metered"):
        v = float(row["te_metered"])
        add(caso=cid.replace("-24-plateau", "").replace("-24", ""), observable="te_metered",
            ambito="campana_etapa3_baseline24",
            fuente_resultados_sim=f"execution/RESULTADOS-BASELINE.csv id={cid}",
            fuente_medida="cartwright-digitized.csv fig529_TE 0,68 (sigma 0,03, denominador ambiguo)",
            n=1, sesgo=r6(v - 0.68), mae=r6(abs(v - 0.68)), rmse=r6(abs(v - 0.68)),
            max_abs=r6(abs(v - 0.68)), unidad="adimensional",
            criterio_congelado="TE solo con denominador declarado",
            veredicto="NOT VALIDATED",
            notas="La medida no declara denominador: compatibilidad numerica no certifica definicion")

# ---------- TCC-III (recalculado) ----------
rows = C.leer_csv(EXEC / "curvas/tcc-iii-comparacion.csv")
g = defaultdict(list)
for r in rows:
    if r.get("simulated") not in (None, "", "NA") and r.get("observed") not in (None, "", "NA"):
        g[r["phase"]].append(float(r["simulated"]) - float(r["observed"]))
for fase, ds in sorted(g.items()):
    m = met(ds)
    add(caso="tcc-iii", observable=f"presion_camara_{fase}_bar", ambito="campana_etapa3_baseline",
        fuente_resultados_sim="execution/curvas/tcc-iii-comparacion.csv (error recalculado)",
        fuente_medida="chamberPressure.txt (Pa->bar)",
        n=m["n"], sesgo=r6(m["sesgo"]), mae=r6(m["mae"]), rmse=r6(m["rmse"]), max_abs=r6(m["max_abs"]),
        unidad="bar", criterio_congelado="error por fase sin realinear",
        veredicto="NOT VALIDATED",
        notas="Sesion A2 sin emparejar; subsistema 4T de arrastre: no certifica subsistemas 2T")

# Greeves / LJ: estados devueltos por la campana
for cid in ("greeves-mk-i", "greeves-mk-ii", "greeves-mk-iii", "lj465q-historico"):
    row = cart.get(cid, {})
    add(caso=cid, observable="potencia", ambito="campana_etapa3_baseline",
        fuente_resultados_sim="execution/RESULTADOS-BASELINE.csv", fuente_medida="sin serie comparable (ver AUDITORIA-DATOS)",
        n=0, unidad="kW", criterio_congelado="observable comparable declarado",
        veredicto="NOT VALIDATED",
        notas=f"Estado en campana: {row.get('status','?')} — limitacion documentada, no validacion")

salida = HERE / "METRICAS-INDEPENDIENTES.csv"
previas = []
if salida.exists():
    previas = [r for r in C.leer_csv(salida) if r.get("ambito") != "campana_etapa3_baseline24"
               and r.get("ambito") != "campana_etapa3_baseline"]
with open(salida, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=CAB)
    w.writeheader()
    w.writerows(previas)
    w.writerows(filas)
print(f"filas_previas={len(previas)} filas_campana={len(filas)} -> {salida}")
for row in filas:
    print(row["caso"], "|", row["observable"], "| n=", row["n"], "| rmse=", row["rmse"], "|", row["veredicto"])
