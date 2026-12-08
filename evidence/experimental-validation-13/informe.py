"""Reduce CLI results to CSV and generate a self-contained scientific report."""
import argparse
import base64
import csv
from html import escape
from io import BytesIO
import json
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
from matplotlib import pyplot as plt
import numpy as np


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def table(headers, rows):
    head = "".join(f"<th scope='col'>{escape(str(h))}</th>" for h in headers)
    body = "".join("<tr>" + "".join(f"<td>{escape(str(v))}</td>" for v in row) + "</tr>" for row in rows)
    return f"<table><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table>"


def csv_rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def metrics(result):
    return [(s["Name"], f'{s["Metrics"]["Common"]}/{len(s["Samples"])}',
             *(f'{s["Metrics"][k]:.4f}' for k in ("Mae", "Rmse", "Bias", "MeanAbsoluteRelativePercent")))
            for s in result["Series"]]


def trace(series):
    return np.array([(p["Coordinate"], p["Observed"], p["Predicted"]) for p in series["Samples"]], dtype=float).T


def save_plot(fig, out, stem, alt):
    fig.savefig(out / f"{stem}.png", dpi=145)
    plt.close(fig)
    data = base64.b64encode((out / f"{stem}.png").read_bytes()).decode()
    return f'<img alt="{escape(alt, quote=True)}" src="data:image/png;base64,{data}">'


def tcc_plot(tcc, out):
    x, y, z = trace(tcc["Series"][0])
    fig, axes = plt.subplots(1, 2, figsize=(9.5, 3.6), layout="constrained")
    for ax in axes:
        ax.plot(x, y, color="#185579", label="Banco")
        ax.plot(x, z, "--", color="#ad4b23", label="Dino2")
        ax.set(xlabel="Ángulo desde PMS de escape [°]", ylabel="Presión absoluta [bar]")
        ax.grid(alpha=.25)
    axes[0].set_title("Ciclo completo")
    axes[0].legend(frameon=False)
    axes[1].set(xlim=(315, 405), ylim=(7, 21), title="Compresión y expansión")
    return save_plot(fig, out, "tcc-iii", "Presión TCC-III de banco y Dino2, ciclo completo y ampliación del pico")


def x30_plot(x30, out):
    fig, (a, b) = plt.subplots(2, 1, figsize=(9.4, 6.3), sharex=True, layout="constrained")
    for s, color in zip(x30["Series"][:2], ("#185579", "#ad4b23")):
        x, y, z = trace(s)
        a.plot(x, y, color=color, label=f'{s["Name"]} · banco')
        a.plot(x, z, "o--", ms=3, color=color, label=f'{s["Name"]} · Dino2')
    a.set_ylabel("Potencia [kW]")
    x, y, z = trace(x30["Series"][2])
    b.axvspan(7000, 10000, color="#f2ebcb", alpha=.8)
    b.fill_between(x, y - .4, y + .4, color="#185579", alpha=.18, label="Cota de lectura de la resta")
    b.plot(x, y, color="#185579", label="Banco")
    b.plot(x, z, "o--", ms=3, color="#ad4b23", label="Dino2")
    b.set(xlabel="RPM", ylabel="Senior − Junior [kW]")
    for ax in (a, b):
        ax.legend(ncol=2, frameon=False, fontsize=8)
        ax.grid(alpha=.25)
    return save_plot(fig, out, "x30", "Potencia 2T de banco y Dino2 y contraste de la restricción en Junior")


def reduce(result, output):
    with (output / f'{result["Case"]["Id"]}-comparacion.csv').open("w", encoding="utf-8", newline="") as stream:
        w = csv.writer(stream)
        w.writerow(("serie", "coordenada", "unidad", "banco", "dino2", "error", "incidencia"))
        for s in result["Series"]:
            for p in s["Samples"]:
                z, y = p["Predicted"], p["Observed"]
                w.writerow((s["Name"], p["Coordinate"], result["Case"]["Unit"], y, z,
                            None if z is None else z - y, p["Issue"]))
    summary = {k: v for k, v in result.items() if k != "Series"}
    summary["Series"] = [{"Name": s["Name"], "Metrics": s["Metrics"]} for s in result["Series"]]
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tcc", type=Path, required=True)
    parser.add_argument("--x30", type=Path, required=True)
    parser.add_argument("--calibration", type=Path, required=True)
    parser.add_argument("--synthetic", type=Path, required=True)
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parent)
    args = parser.parse_args()
    out = args.out
    here = Path(__file__).resolve().parent
    out.mkdir(parents=True, exist_ok=True)
    tcc, x30 = read_json(args.tcc), read_json(args.x30)
    acoustics, synthetic = read_json(args.calibration), read_json(args.synthetic)
    digest = {x["Case"]["Id"]: reduce(x, out) for x in (tcc, x30)}
    d = tcc["Diagnostics"]
    x = x30["Diagnostics"]
    diag = trace(tcc["Series"][0])
    temp = trace(tcc["Series"][3])[2] - diag[2]
    cd = trace(tcc["Series"][5])[2] - trace(tcc["Series"][4])[2]
    correlation = np.corrcoef(temp, cd)[0, 1]
    digest["TccScenarioCorrelation"] = correlation
    (out / "resultados.json").write_text(json.dumps(digest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    plots = tcc_plot(tcc, out), x30_plot(x30, out)
    parameters = {p["Name"]: p for p in acoustics["Fit"]["Parameters"]}
    alpha = parameters["beta"]["Value"]
    delta = parameters["delta"]["Value"]
    tcc_table = table(("Serie", "Puntos", "MAE [bar]", "RMSE [bar]", "Sesgo [bar]", "MARE [%]"), metrics(tcc))
    x30_table = table(("Serie", "Puntos", "MAE [kW]", "RMSE [kW]", "Sesgo [kW]", "MARE [%]"), metrics(x30))
    proof = []
    for key, label, unit in (("peak", "Pico", "bar"), ("indicated", "Trabajo indicado", "J"), ("pumping", "Bombeo", "J")):
        k = "bar" if key == "peak" else "j"
        proof.append((label, f'{d[f"{key}_observed_{k}"]:.4f}', f'{d[f"{key}_predicted_{k}"]:.4f}',
                      f'{d[f"{key}_error_{k}"]:+.4f}', unit))
    tcc_integrals = table(("Observable", "Banco", "Dino2", "Dino2 − banco", "Unidad"), proof)
    paired = x30["Series"][2]["Samples"]
    penalty = table(("RPM", "Banco [kW]", "Dino2 [kW]", "Exceso [kW]"),
        ((f'{p["Coordinate"]:.0f}', f'{p["Observed"]:.3f}', f'{p["Predicted"]:.3f}',
          f'{p["Predicted"] - p["Observed"]:+.3f}') for p in paired
         if 7000 <= p["Coordinate"] <= 10000 and p["Predicted"] is not None))
    missing = table(("Serie", "RPM", "Estado"), ((s["Name"], f'{p["Coordinate"]:.0f}', p["Issue"])
        for s in x30["Series"][:2] for p in s["Samples"] if p["Issue"]))
    ledger_columns = (
        ("Trabajo indicado", "indicated_j", 1, "J"),
        ("Trabajo efectivo", "shaft_j", 1, "J"),
        ("Pérdida mecánica", "mechanical_j", 1, "J"),
        ("Calor de pared del cilindro", "wall_heat_j", 1, "J"),
        ("Carga fresca atrapada", "fresh_trapped_kg", 1e6, "mg"),
        ("Pérdida neta fresca al escape", "net_fresh_exhaust_kg", 1e6, "mg"),
        ("Energía de combustible fresco neta al escape", "fresh_fuel_net_exhaust_energy_j", 1, "J"))
    ledger = {r["case"]: r for r in csv_rows(here.parent / "real-engines/energy/balances.csv")}
    selected = [ledger[f"X30-{label}-base-11500"] for label in ("Senior", "Junior")]
    ledger_table = table(("Magnitud simulada a 11500 rpm", "Senior", "Junior", "Unidad"),
        ((label, *(f'{scale * float(r[key]):.2f}' for r in selected), unit)
         for label, key, scale, unit in ledger_columns))
    gap_no_friction = []
    for s, ledger_row in zip(x30["Series"][:2], selected):
        data = next(p for p in s["Samples"] if p["Coordinate"] == 11500)
        gap_no_friction.append(data["Observed"] * 60000 / 11500 - float(ledger_row["indicated_j"]))
    greeves = csv_rows(here / "greeves/prestaciones.csv")
    greeves_power = {(r["variant"], int(r["rpm"])): float(r["brake_hp"]) for r in greeves}
    greeves_contrast = table(("RPM", "Mk II − Mk I [kW]", "Mk III − Mk I [kW]"),
        ((rpm, *(f'{.745699872 * (greeves_power[variant, rpm] - greeves_power["Mk I", rpm]):+.2f}'
                 for variant in ("Mk II", "Mk III"))) for rpm in (4500, 6500, 7500)))
    keys = ("diámetro", "carrera", "biela", "compresión", "cámara", "distribución", "áreas/Cd",
            "admisión", "escape", "combustible", "AFR", "encendido", "ambiente", "temperaturas",
            "presión", "potencia/par", "consumo", "caudal_aire", "incertidumbre")
    inventory = csv_rows(here / "inventario.csv")
    quality = csv_rows(here / "calidad.csv")
    ability = csv_rows(here / "capacidad.csv")
    uncertainty = csv_rows(here / "incertidumbre.csv")
    qtable = table(("Caso", "Clase", *keys), ((r["caso"], r["clase"], *(r[k] for k in keys)) for r in quality))
    links = "<ul>" + "".join(
        f'<li><strong>{escape(r["id"])} · {escape(r["clase"])}</strong> {escape(r["evaluación"])} '
        f'<a href="{escape(r["fuente"], quote=True)}">{escape(r["caso"])}</a></li>' for r in inventory) + "</ul>"
    verdict = table(ability[0].keys(), (r.values() for r in ability))
    budget = table(uncertainty[0].keys(), (r.values() for r in uncertainty))
    solver_tcc = escape(str(tcc["Solver"]["Build"]))
    solver_x30 = escape(str(x30["Solver"]["Build"]))
    out.joinpath("informe.html").write_text(f"""<!doctype html>
<html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dino2 · Validación experimental y calibración física</title>
<style>
:root{{font:16px/1.55 system-ui,sans-serif;color:#163146;background:#edf3f6}}
body{{max-width:1080px;margin:0 auto;padding:clamp(1rem,4vw,3.5rem)}}
header{{padding:2rem;background:#183951;color:white;border-radius:14px}}
h1{{line-height:1.1;font-size:clamp(2rem,5vw,3rem);margin:.4rem 0 .8rem}} h2{{border-bottom:1px solid #b8ceda}}
section{{background:white;margin:1rem 0;padding:1.2rem 1.5rem;border-radius:10px;overflow-x:auto}}
table{{border-collapse:collapse;width:100%;font-size:.90rem}} td,th{{text-align:left;padding:.45rem .55rem;border-bottom:1px solid #dce8ee}}
th{{background:#ecf4f8}} img{{width:100%;height:auto}} a{{color:#125477}} code{{overflow-wrap:anywhere}}
</style>
<header><p>Dino2 · Campaña experimental 13</p><h1>Validación experimental y calibración física</h1>
<p>8 de diciembre de 2026 · El TCC-III de arrastre y el X30 mantienen el veredicto <strong>NOT VALIDATED</strong>. La curva 4T se reservó antes de simular. El contraste 2T usa las curvas ya investigadas de Senior y Junior.</p></header>
<section><h2>Arrastre 4T · TCC-III</h2>
<p>800 rpm, 95 kPa de admisión, pseudoaire, depósitos 0D y calor de combustión nulo. Se contrasta el ciclo completo en 1440 puntos sin ajuste de presión, fase o parámetros. El tutorial OpenFOAM etiqueta los datos como experimentales. El identificador de la sesión original sigue pendiente. La geometría y distribución se tomaron del apéndice A de Schiffmann et al. La alzada efectiva, Cd y paredes se aproximaron y figuran en la ficha del caso. <a href="https://doi.org/10.2516/ogst/2015028">Publicación de referencia</a> · <a href="https://github.com/OpenFOAM/ICengines/tree/8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1/tutorials/tcc3">Archivos OpenFOAM</a></p>
{plots[0]}{tcc_integrals}
<p>Error de fase del pico {d["peak_phase_error_deg"]:+.2f}°. El refinamiento máximo mueve {d["refinement_max_delta_bar"]:.6f} bar. Se calcula un caudal neto de {d["simulated_net_air_g_s"]:.3f} g/s en admisión. La tabla A2 publica 3,50 g/s en tandas de la misma condición, con una desviación interna de 0,02 g/s. La sobrepresión de pico supera 16 kPa, la desviación típica intraensayo publicada, y la diferencia máxima entre medias de tanda de 3,4 kPa. Estas magnitudes sitúan el desacuerdo. Falta la incertidumbre propia de esta traza para emitir un juicio de aceptación.</p>
{tcc_table}
<p>Los cambios de pared y Cd actúan al mismo tiempo sobre el estado térmico y el llenado. La correlación de Pearson entre los vectores de respuesta angular de pared y Cd vale {correlation:.3f}; los escenarios exploran sensibilidad local sin establecer covarianza de instrumentos ni ajustar el motor. La curva adiabática amplifica el error. Con fronteras y alzadas inciertas, las comparaciones no identifican un multiplicador Hohenberg transferible.</p>
<p>Darmstadt conserva el control de válvulas cerradas de la campaña previa, con un punto de arranque tomado de la figura. A 800 rpm y 0,95 bar, Hohenberg unitario daba RMSE 1,556 bar, con pico calculado 16,959 bar ante 13,266 bar. LJ465Q permanece como reconstrucción multicilíndrica de sensibilidad. <a href="https://www.rsm.tu-darmstadt.de/home_rsm/events_3/darmstadt_engine_workshop/index.en.jsp">Banco TU Darmstadt</a></p></section>
<section><h2>Motor encendido 2T · X30</h2>
<p>Datos de la figura 10, reconstrucciones de la figura 9 y un barrido de 6500 a 15500 rpm. A 11500 rpm, los déficits son {x["Senior_deficit_11500_j"]:.2f} J/ciclo en Senior y {x["Junior_deficit_11500_j"]:.2f} J/ciclo en Junior. El RMSE de par derivado es {x["Senior_torque_rmse_nm"]:.3f} y {x["Junior_torque_rmse_nm"]:.3f} N·m, respectivamente. Par y trabajo por ciclo derivan de la misma curva de potencia. <a href="https://doi.org/10.3390/en16134947">Ortenzi y Bossaglia, Figuras 9 y 10</a></p>
{plots[1]}{x30_table}
<p>En {int(x["paired_exceeds_reading_bound_7000_10000"])} pares a 7000–10000 rpm la pérdida simulada excede la experimental en más de 0,4 kW, cota conservadora de lectura de la resta. A 11500 rpm la resta está cerca de la medida. La MARE de la resta crece cuando la pérdida experimental se aproxima a cero y se interpreta junto al error en kW.</p>
{penalty}{missing}
<p>Este balance proviene de las trazas simuladas de la campaña energética. Suprimir toda la fricción dejaría todavía {gap_no_friction[0]:.2f} y {gap_no_friction[1]:.2f} J/ciclo por explicar en Senior y Junior. La cota de lectura de potencia sola equivale a ±1,04 J/ciclo a 11500 rpm.</p>{ledger_table}
<p>La campaña energética archivada mostró sensibilidad de potencia a extracción, transferencia térmica, difusor, combustión y pérdidas. Para una potencia escalar a una condición, el Jacobiano tiene rango máximo uno. Otras observaciones deben aportar direcciones independientes antes de un ajuste multivariable. Presión de cámara y par al plano de freno separan indicado y mecánico. Caudal aire/combustible y trazadores de carga fresca o gases de escape separan atrapamiento y cortocircuito. Temperatura y composición de escape permiten contrastar calor y química incompleta. Presiones sincronizadas a los lados de la restricción y en el puerto permiten contrastar ondas.</p>
<p>Greeves 380 Mk I–III queda seleccionado como candidato primario 2T para intercambio y ondas. Cuenta con cinco planos de presión, caudales, dinamómetro y tres geometrías. La admisión por pistón y los primarios bifurcados requieren operadores compatibles y digitización. Se extrajeron {len(greeves)} filas originales de prestaciones con BMEP, BSFC, AFR y eficiencia volumétrica. La siguiente tabla muestra cambios medidos entre versiones. Al comparar Mk III con Mk I, cambia el signo entre 6500 y 7500 rpm. Las geometrías difieren en más de un mecanismo.</p>{greeves_contrast}<p>El RSA125 sigue como contraste de potencia específica y topología. Su potencia declarada a la salida de caja necesita una referencia de pérdidas para compararse con cigüeñal. <a href="https://pure.qub.ac.uk/en/studentTheses/unsteady-gas-flow-through-a-naturally-aspirated-two-stroke-intern/">Tesis de Cahoon</a></p></section>
<section><h2>Componentes y calibración</h2>
<p>El ajuste auxiliar del banco acústico digitizado se reprodujo con {acoustics["UsedRows"] if "UsedRows" in acoustics else 25} puntos, β={alpha:.8f}, δ={delta:.8f} y objetivo ponderado {acoustics["Fit"]["WeightedObjective"]:.6f} para ka ≤ 0,25. RESTRICTED al espécimen y dominio. El contraste histórico sin ajuste del operador espectral lineal a ka≈0,091 dio |R|=0,99589 frente a 0,99202 observado y δ/a=0,6127 frente a 0,6475 observado. Esta fila pertenece al mismo material de Eindhoven y no ofrece reserva independiente para el ajuste. Maxter conserva barras experimentales al 95% con cuatro repeticiones. Su Cd normaliza por área de pistón, su Cf por apertura y ambos por densidad de remanso. El salto, el plano efectivo y el área de cada punto deben recuperarse para calibrar el cierre de Dino2. <a href="https://hdl.handle.net/11577/3366819">Banco de Maxter</a></p>
<p>La calibración 4T de fricción F-69 se reprodujo como control sintético con {synthetic["optimization"]["evaluations"]} evaluaciones y {synthetic["solverEvaluations"]} corridas. El modelo de motor queda sin parámetros ajustados a estas curvas. No se modificaron ecuaciones del solver. El banco de aberturas de 4T reprodujo el control independiente de fórmulas de caudal, con diferencia máxima 0,128% respecto de la referencia ideal entre los puntos del banco. El alcance de las regresiones de conservación, periodicidad y refinamiento es numérico.</p></section>
<section><h2>Capacidad predictiva</h2>{verdict}</section>
<section><h2>Incertidumbre</h2>{budget}</section>
<section><h2>Auditoría del catálogo</h2>
<p>27 referencias del catálogo y {len(inventory) - 27} referencias complementarias. A = apta para validación independiente, B = calibración parcial, C = contraste específico, D = insuficiente. En la matriz, doc = documentado, parte = parcial o nominal, banco = observado, sim = resultado de otro modelo, na = inaplicable, ? = sin dato recuperado. La clasificación de aptitud precede al veredicto del solver.</p>{qtable}{links}</section>
<section><h2>Reproducción</h2>
<p>Compilación en los sellos de comparación. TCC-III <code>{solver_tcc}</code>. X30 <code>{solver_x30}</code>. El directorio de evidencia contiene el protocolo previo al cálculo, la configuración 4T, los CSV de curvas y el registro de resultados. Las variantes X30 y las medidas originales se cargan desde la biblioteca de motores reales. Desktop abre ambos casos en <strong>Validación experimental</strong> y ejecuta el mismo comparador que el CLI.</p>
<pre>dotnet run --project src/Dino2.Cli -c Release -- --experimental tcc-iii . tcc.json
dotnet run --project src/Dino2.Cli -c Release -- --experimental x30 . x30.json</pre></section>
</html>""", encoding="utf-8")


if __name__ == "__main__":
    main()
