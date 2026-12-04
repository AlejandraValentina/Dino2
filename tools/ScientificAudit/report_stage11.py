"""Derive tables, figures, HTML and a SHA-256 manifest from Stage 11 evidence."""
import argparse
import base64
import csv
import hashlib
import html
import itertools
import json
import math
from pathlib import Path
from statistics import mean

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("evidence", type=Path)
parser.add_argument("--source", required=True, help="Commit used for the Windows build")
args = parser.parse_args()
root = args.evidence


def rows(name):
    with (root / name).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def write_csv(name, fields, records):
    with (root / name).open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream, lineterminator="\n")
        writer.writerow(fields)
        writer.writerows(records)


def power(row):
    return float(row["BrakePowerW"])


def select(records, family, variant, level):
    return next(r for r in records if (r["family"], r["variant"], int(r["level"])) == (family, variant, level))


mouths, transfers, four = (rows(name + "-runs.csv") for name in ("mouths", "transfers", "convergence-4t"))
entrance_time = rows("entrance-time-runs.csv")
factorial = {
    tuple(part == "legacy" for part in r["variant"].split("-")): r for r in mouths if r["family"] == "factorial"
}
controls = ("Acoplamiento interno", "Boca de admisión", "Boca de escape")
baseline = (False,) * 3
if len(factorial) != 8 or any(r["status"] != "Periodic" for r in factorial.values()):
    raise ValueError("The factorial requires eight accepted and distinct runs")
effects = []
for axis, axis_name in enumerate(controls):
    unit = tuple(i == axis for i in range(3))
    increments = [power(factorial[tuple(True if i == axis else flag for i, flag in enumerate(key))]) - power(row)
                  for key, row in factorial.items() if not key[axis]]
    shapley = []
    for order in itertools.permutations(range(3)):
        key = list(baseline)
        for i in order:
            before = power(factorial[tuple(key)])
            key[i] = True
            if i == axis:
                shapley.append(power(factorial[tuple(key)]) - before)
                break
    effects.append((axis_name, power(factorial[unit]) - power(factorial[baseline]), mean(increments), mean(shapley)))
total_effect = power(factorial[(True,) * 3]) - power(factorial[baseline])
if not math.isclose(sum(r[3] for r in effects), total_effect, abs_tol=1e-10):
    raise ValueError("Factor contributions fail to reconstruct the total power change")
write_csv("efectos-factoriales.csv", ("factor", "cambio_aislado_W", "media_factorial_W", "shapley_W"), effects)

paired = []
for level in (1, 2, 4):
    for family in ("transfer_1d", "transfer_time"):
        paired.append((family, level, select(transfers, family, "base", level),
                       select(transfers, family, "ramales_+15%", level)))
    b = factorial[baseline] if level == 2 else select(mouths, "entrance", "pressure", level)
    paired.append(("entrada_2T", level, b, select(mouths, "entrance", "intake-exhaust-0.60", level)))
    paired.append(("entrada_4T", level, select(four, "mesh", "base", level),
                   select(four, "entrance", "intake-exhaust-0.6", level)))
    for motor in ("2T", "4T"):
        paired.append(("entrada_tiempo_" + motor, level, select(entrance_time, motor, "pressure", level),
                       select(entrance_time, motor, "contraction", level)))
write_csv("comparaciones-pareadas.csv", ("familia", "factor", "estado_A", "estado_B", "A_W", "B_W", "B_menos_A_W"),
          [(name, level, a["status"], b["status"], power(a), power(b), power(b)-power(a)) for name, level, a, b in paired])


def variation(family):
    samples = [(power(a), power(b)) for name, _, a, b in paired if family == name]
    return sum(abs(x - y) for previous, current in zip(samples, samples[1:]) for x, y in zip(previous, current))


uncertainty = []
for label, spatial, temporal in (("transfers_+15%", "transfer_1d", "transfer_time"),
                                 ("entrada_2T", "entrada_2T", "entrada_tiempo_2T"),
                                 ("entrada_4T", "entrada_4T", "entrada_tiempo_4T")):
    change = [power(b) - power(a) for family, _, a, b in paired if family == spatial]
    mesh, time = variation(spatial), variation(temporal)
    uncertainty.append((label, change[-1], min(change), max(change), mesh, time, mesh + time,
                        min(change) * max(change) > 0 and abs(change[-1]) > mesh + time))
write_csv("incertidumbre-numerica.csv", ("caso", "delta_malla_fina_W", "delta_min_W", "delta_max_W",
                                         "deriva_malla_W", "deriva_tiempo_W", "envolvente_W", "supera_filtro"),
          uncertainty)
if any(a["status"] != "Periodic" or b["status"] != "Periodic" for _, _, a, b in paired):
    raise ValueError("Paired tables require accepted periodic runs")

plt.rcParams.update({"font.size": 10, "axes.spines.top": False, "axes.spines.right": False})


def figure(name, fig, caption):
    fig.tight_layout()
    path = root / (name + ".png")
    fig.savefig(path, dpi=150, bbox_inches="tight", facecolor="white")
    plt.close(fig)
    encoded = base64.b64encode(path.read_bytes()).decode("ascii")
    return f'<figure><img alt="{html.escape(caption)}" src="data:image/png;base64,{encoded}"><figcaption>{html.escape(caption)}</figcaption></figure>'


fig, axes = plt.subplots(1, 2, figsize=(10, 3.6))
axes[0].barh(controls, [x[3] / 1000 for x in effects], color="#245573")
axes[0].set_xlabel("Contribución Shapley [kW]")
for key, label, color in (("pressure-pressure-pressure", "Presión y ports-v4", "#156c71"),
                          ("pressure-pressure-legacy", "Solo escape histórico", "#ad7238"),
                          ("legacy-legacy-legacy", "Histórico completo", "#703d68")):
    trace = rows(key + ".trace.csv")
    axes[1].plot([float(r["angle_deg"]) for r in trace], [float(r["exhaust_face_Pa"]) / 1e3 for r in trace],
                 label=label, color=color)
axes[1].set(xlim=(95, 275), xlabel="Ángulo desde PMS [°]", ylabel="Presión en puerto de escape [kPa]")
axes[1].legend(fontsize=8)
factor_plot = figure("factorial-y-presion", fig, "2T a 5000 RPM. Atribución del efecto total y presión en el puerto de escape durante el barrido.")

fig, axes = plt.subplots(1, 2, figsize=(10, 3.4))
for ax, groups in zip(axes, [("transfer_1d", "transfer_time"), ("entrada_2T", "entrada_4T")]):
    for series in groups:
        data = [r for r in paired if r[0] == series]
        label = {"transfer_1d": "Malla", "transfer_time": "Paso", "entrada_2T": "2T", "entrada_4T": "4T"}[series]
        ax.plot([r[1] for r in data], [power(r[3]) - power(r[2]) for r in data], marker="o", label=label)
    ax.axhline(0, color="grey", linewidth=.7)
    ax.set(xlabel="Factor de refinamiento", ylabel="Cambio de potencia efectiva [W]", xticks=[1, 2, 4])
    ax.legend()
mesh_plot = figure("convergencia-pareada", fig, "Respuesta a transfers +15 % y a contracción de ambas bocas con α = 0,60.")

wave, darmstadt = rows("finite-wave.csv"), rows("darmstadt-comparison.csv")
if any(max(abs(float(r["mass_rel"])), abs(float(r["energy_rel"]))) > 1e-12 for r in wave):
    raise ValueError("Finite-wave conservation residual exceeds tolerance")
fig, axes = plt.subplots(1, 2, figsize=(10, 3.6))
for name, label, color in (("adiabatic", "Adiabático", "#ad7238"), ("hohenberg", "Hohenberg sin ajuste", "#156c71")):
    selected = [r for r in darmstadt if r["case"] == name]
    th = [float(r["angle_deg_atdc"]) for r in selected]
    if name == "adiabatic":
        exp = [float(r["digitized_Pa"]) / 1e5 for r in selected]
        axes[0].plot(th, exp, color="#242f37", label="Darmstadt · figura 1")
        axes[0].fill_between(th, [p - .15 for p in exp], [p + .15 for p in exp], color="#242f37", alpha=.15)
    axes[0].plot(th, [float(r["predicted_Pa"]) / 1e5 for r in selected], label=label, color=color)
axes[0].set(xlabel="Ángulo desde PMS [°]", ylabel="Presión absoluta [bar]")
axes[0].legend(fontsize=8)
for scheme in ("FirstOrder", "Muscl"):
    selected = [r for r in wave if (r["amplitude_m_s"], r["mean_m_s"], r["scheme"], r["cfl"]) == ("80", "-35", scheme, "0.4")]
    axes[1].loglog([int(r["cells"]) for r in selected], [float(r["relative_L1_p"]) for r in selected], marker="o", label=scheme)
axes[1].set(xlabel="Celdas", ylabel="Error L¹ relativo de presión")
axes[1].legend()
bench_plot = figure("darmstadt-y-onda", fig, "Darmstadt motorizado y error de lectura de la figura. Propagación de onda de 80 m/s a flujo medio −35 m/s.")


def table(headers, data):
    def line(tag, values):
        return "<tr>" + "".join(f"<{tag}>{html.escape(str(v))}</{tag}>" for v in values) + "</tr>"
    return "<div class='table'><table><thead>" + line("th", headers) + "</thead><tbody>" + "".join(line("td", r) for r in data) + "</tbody></table></div>"


def csv_table(name):
    data = rows(name)
    return table(data[0].keys(), (r.values() for r in data))


def format_num(value, places=3):
    return f"{float(value):.{places}f}".replace(".", ",")


def exit_code(name):
    path = root / (name + ".exit.txt")
    return path.read_text(encoding="utf-8-sig").strip() if path.exists() else "sin registro"


shapley_line = ", ".join(format_num(row[3] / 1000) for row in effects)
factorial_table = table(("Puertos / admisión / escape", "kW", "Fresco atrapado [mg]", "Fresco neto al escape [mg]"),
                        [(r["variant"].replace("pressure", "presión").replace("legacy", "histórico"),
                          format_num(power(r) / 1000), format_num(float(r["FreshTrappedKg"]) * 1e6, 2),
                          format_num(float(r["FreshShortKg"]) * 1e6, 2))
                         for r in sorted(factorial.values(), key=power, reverse=True)])
trace_html = table(("Ejecución", "Código de salida"),
                   [(key, exit_code(key)) for key in ("mouths", "convergence-4t", "transfers", "entrance-time", "scavenging", "2t-phase",
                                                       "regression", "cycle-smoke", "publish", "portable-integrity",
                                                       "portable-smoke", "historical-ui")])
refs = "".join(f'<li><a href="{html.escape(row["url"], quote=True)}">{html.escape(row["id"] + " · " + row["fuente"])}</a></li>'
               for row in rows("bibliografia.csv"))
if {r["id"] for r in rows("hallazgos.csv")} != {f"AC-{i:02d}" for i in range(1, 13)}:
    raise ValueError("Findings matrix must cover all twelve audit findings")
for path in (root / "pressure-fields").rglob("*.pressure.json"):
    field = json.loads(path.read_text(encoding="utf-8-sig"))
    if hashlib.sha256(field["Payload"].encode("utf-8")).hexdigest().upper() != field["Sha256"]:
        raise ValueError(f"Pressure field SHA-256 mismatch: {path}")
template = Path(__file__).with_name("stage11.template.html").read_text(encoding="utf-8")
for token, content in {
    "SOURCE": html.escape(args.source), "FACTOR_TABLE": factorial_table, "FACTOR_PLOT": factor_plot,
    "SHAPLEY": shapley_line, "MESH_PLOT": mesh_plot, "BENCH_PLOT": bench_plot,
    "FINDINGS": csv_table("hallazgos.csv"), "CAPABILITY": csv_table("capacidad-predictiva.csv"),
    "REGRESSION": trace_html, "REFERENCES": refs,
}.items():
    template = template.replace("{{" + token + "}}", content)
(root / "informe.html").write_text(template, encoding="utf-8", newline="\n")

manifest = {"schema": 1, "audited_baseline": "742ae2e", "windows_source": args.source, "files": {}}
text_suffixes = {".csv", ".txt", ".log", ".json", ".md", ".sha256", ".html"}
for path in sorted(root.rglob("*")):
    if path.is_file() and path.name != "manifest.json":
        raw = path.read_bytes()
        data = raw.replace(b"\r\n", b"\n") if path.suffix in text_suffixes else raw
        if path.suffix == ".log":
            data = b"\n".join(line.rstrip(b" \t") for line in data.split(b"\n"))
        if data != raw:
            path.write_bytes(data)
        manifest["files"][path.relative_to(root).as_posix()] = {
            "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}
(root / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n",
                                    encoding="utf-8", newline="\n")
