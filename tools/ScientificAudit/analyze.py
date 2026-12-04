"""Generate the evidence tables and the standalone report. Run from the repository root."""
import cmath
import csv
import json
import math
import re
import statistics
from collections import Counter, defaultdict
from html import escape
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parents[2]
EVIDENCE = ROOT / "evidence/auditoria-cientifica-10"
TOOLS = Path(__file__).resolve().parent
ENGINES = ("4t", "2t", "multi")
METRICS = ("BrakePowerW", "PeakPressurePa", "Filling")
GOOD = {"Periodic", "Converged"}
EXPECTED = {"4t": 42, "2t": 56, "multi": 6}


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as file:
        return list(csv.DictReader(file))


def write(name, rows):
    with (EVIDENCE / name).open("w", encoding="utf-8", newline="") as file:
        csv_writer = csv.DictWriter(file, fieldnames=list(rows[0]), lineterminator="\n")
        csv_writer.writeheader()
        csv_writer.writerows(rows)


def number(row, field):
    value = row.get(field)
    return float(value) if value else None


def grouped(data, axes):
    groups = defaultdict(list)
    for row in data:
        groups[tuple(row[axis] for axis in axes)].append(row)
    return groups


def refinements(all_runs):
    rows = []
    for engine, runs in all_runs.items():
        for (family, variant, rpm), values in sorted(grouped(runs, ("family", "variant", "rpm")).items()):
            if family not in ("mesh", "time", "transfer_1d"):
                continue
            levels = {int(row["level"]): row for row in values}
            for field in METRICS:
                measured = [number(levels.get(level, {}), field) for level in (1, 2, 4)]
                coarse, medium, fine = measured
                monotonic = False
                shrinking = False
                d12 = d24 = order = None
                if all(value is not None for value in measured):
                    d12, d24 = medium - coarse, fine - medium
                    monotonic = d12 * d24 > 0
                    shrinking = abs(d24) < abs(d12)
                    if monotonic and shrinking:
                        order = math.log2(abs(d12 / d24))
                rows.append(dict(engine=engine, family=family, variant=variant, rpm=rpm, metric=field,
                                 coarse=coarse, medium=medium, fine=fine, delta_12=d12, delta_24=d24,
                                 fine_medium_percent=100 * abs(d24 / fine) if fine and d24 is not None else None,
                                 monotonic=monotonic, shrinking=shrinking, descriptive_order=order,
                                 statuses="/".join(levels.get(level, {}).get("status", "missing") for level in (1, 2, 4))))
    return rows


def predictions(convergence):
    rows = []
    lookup = {(r["engine"], r["family"], r["variant"], r["metric"]): r for r in convergence}
    for candidate in convergence:
        engine, family, variant, metric = (candidate[k] for k in ("engine", "family", "variant", "metric"))
        base_name = "ramales_independientes" if engine == "multi" else "base"
        if family == "time" or variant == base_name:
            continue
        base = lookup[(engine, family, base_name, metric)]
        delta = [None] * 3
        mesh = temporal = margin = delta_pct = None
        sign = False
        classification = "insuficiente"
        if all(r["fine"] is not None and r["delta_12"] is not None
               and all(status in GOOD for status in r["statuses"].split("/")) for r in (base, candidate)):
            delta = [candidate[level] - base[level] for level in ("coarse", "medium", "fine")]
            mesh = sum(abs(r[key]) for r in (base, candidate) for key in ("delta_12", "delta_24"))
            control = lookup.get((engine, "time", "base", metric), {})
            if control.get("delta_24") is not None:
                temporal = 2 * (abs(control["delta_12"]) + abs(control["delta_24"]))
            margin = mesh + (temporal or 0)
            delta_pct = 100 * delta[2] / base["fine"] if base["fine"] else None
            sign = min(delta) > 0 or max(delta) < 0
            classification = "supera resolución examinada" if sign and abs(delta[2]) > margin else "no resuelto numéricamente"
        rows.append(dict(engine=engine, family=family, variant=variant, rpm=candidate["rpm"], metric=metric,
                         delta_coarse=delta[0], delta_medium=delta[1], delta_fine=delta[2], delta_percent=delta_pct,
                         mesh_envelope=mesh, base_time_allowance=temporal, total_envelope=margin,
                         consistent_sign=sign, numerical_status=classification,
                         experimental_status="sin A/B equivalente con incertidumbre publicada"))
    return rows


def balances(all_runs):
    rows = []
    for engine, runs in all_runs.items():
        for r in sorted(runs, key=lambda x: (x["family"], x["variant"], x["rpm"], x["level"])):
            cfg = json.loads(r["configuration_json"])
            if engine == "multi":
                cfg = cfg["Cylinder"]
            volume = cfg["Geometry"]["DisplacementM3"]
            power, torque, work = (number(r, field) for field in ("BrakePowerW", "TorqueNm", "NetWorkJ"))
            independent = number(r, "TraceWorkJ")
            pmax = number(r, "PeakPressurePa")
            energy_scale = abs(pmax * volume) if pmax else None
            mass_scale = cfg["Intake"]["PressurePa"] * volume / (287.05 * cfg["Intake"]["TemperatureK"])
            mass_error, energy_error = (number(r, field) for field in ("MassResidualKg", "EnergyResidualJ"))
            rpm = int(r["rpm"])
            pmi, pme, pmf = (number(r, field) for field in ("ImepPa", "BmepPa", "FmepPa"))
            cyl_work = work - (number(r, "PumpingOrCaseWorkJ") or 0) if engine == "2t" and work is not None else work
            rows.append(dict(engine=engine, family=r["family"], variant=r["variant"], level=r["level"], rpm=rpm,
                             status=r["status"], cycles=r["Cycles"], periodic_residual=r["Periodic"],
                             mass_kg=r["MassResidualKg"], energy_J=r["EnergyResidualJ"], species_or_elements_kg=r["SpeciesResidualKg"],
                             duct_mass_kg=r["DuctMassResidualKg"], duct_energy_J=r["DuctEnergyResidualJ"],
                             fresh_marker_kg=r["MarkerResidualKg"],
                             air_mass_scale_kg=mass_scale,
                             energy_scale_pmax_Vd_J=energy_scale,
                             mass_over_scale=abs(mass_error) / mass_scale if mass_error is not None else None,
                             energy_over_scale=abs(energy_error) / energy_scale if energy_error is not None and energy_scale else None,
                             work_trace_error_J=independent - cyl_work if independent is not None and cyl_work is not None else None,
                             torque_power_error_W=power - torque * 2 * math.pi * rpm / 60 if power is not None and torque is not None else None,
                             mep_identity_error_Pa=pmi - pme - pmf if all(p is not None for p in (pmi, pme, pmf)) else None,
                             pmi_work_error_Pa=pmi - work / volume if pmi is not None and work is not None else None))
    return rows


def experimental():
    rows = []
    for datum in read(ROOT / "examples/acoustic-eindhoven-digitized.csv"):
        k = float(datum["ka"])
        if k > .25:
            continue
        impedance = complex(.25 * k * k, .6133 * k)
        reflection = (impedance - 1) / (impedance + 1)
        phase = cmath.phase(-reflection)
        for metric, obs_key, sigma_key, pred, unit in (
            ("modulo_R", "modulo_R", "sigma_digit_modulo", abs(reflection), "1"),
            ("correccion_extremo", "delta_sobre_a", "sigma_digit_delta_a", -phase / (2 * k), "radios"),
            ("fase_menos_R", "fase_minus_R_rad", None, phase, "rad"),
        ):
            obs = float(datum[obs_key])
            rows.append(dict(source="EP1", case="tubo sin brida, M≈0, datos digitizados", coordinate=k, metric=metric,
                             observed=obs, model=pred, difference=pred - obs,
                             digitization_uncertainty=datum[sigma_key] if sigma_key else None, unit=unit,
                             scope="contraste del modelo espectral de componente, sin ajuste"))
    for row in read(TOOLS / "experimental-conditions.csv"):
        rows.append(dict(row))
    return rows


def test_identities(waves, identities, domain, history):
    tests = []
    def measured(label, measured_value, limit):
        tests.append(dict(check=label, observed=measured_value, upper_limit=limit,
                          status="PASS" if measured_value <= limit else "FAIL"))
    def max_error(test, relative=False):
        return max(abs(float(r["observed"]) - float(r["reference"])) /
                   (abs(float(r["reference"])) if relative else 1)
                   for r in identities if r["test"] == test)
    measured("dh/dT frente a cp, relativo", max_error("cp_dh_dT", True), 2e-6)
    measured("h-u frente a RT, relativo", max_error("h_u_rt", True), 1e-10)
    measured("Empalme cp en 1000 K, relativo", max_error("cp_join", True), 5e-3)
    measured("Balance C H O N por kg de combustible", max_error("iso_octane_element_balance"), 1e-10)
    measured("Relación volumétrica PMS/PMI del cilindro", max_error("geometry_compression"), 1e-12)
    measured("Derivada de volumen vía diferencia centrada", max_error("geometry_volume_derivative", True), 1e-7)
    measured("Precompresión volumétrica del cárter", max_error("geometry_crankcase_precompression"), 1e-12)
    measured("Alzada de válvula a mitad de fase, desplazada 720°", max_error("geometry_valve_midpoint_lift"), 1e-12)
    measured("Área efectiva de válvula al cierre", max_error("geometry_valve_closed_area"), 1e-12)
    measured("Integral Wiebe, fracción", max_error("wiebe_rate_integral"), 1e-6)
    measured("Raíz de compresión isoentrópica, K", max_error("isentropic_entropy_root"), 1e-3)
    measured("Metghalchi–Keck 3A, m/s", max_error("MK1982_table3A"), 1e-12)
    for mode in ("fixed_pressure", "matched_legacy", "rigid"):
        selected = next(r for r in waves if r["mode"] == mode and r["scheme"] == "Muscl" and r["cells"] == "192")
        measured(f"Reflexión MUSCL 192, {mode}", abs(float(selected["observed_R"]) - float(selected["reference_R"])), .05)
        if mode != "matched_legacy":
            measured(f"Error llegada, {mode}, s", abs(float(selected["phase_delay_s"])), 2e-5)
            sound = math.sqrt(1.4 * 287 * 300)
            measured(f"Velocidad de retorno relativa, {mode}",
                     abs(float(selected["reflected_speed_m_s"]) / sound - 1), .02)
    compact = next(r for r in waves if r["mode"] == "compact_expansion" and r["cells"] == "1536")
    measured("Reflexión expansión compacta MUSCL 1536",
             abs(float(compact["observed_R"]) - float(compact["reference_R"])), .05)
    measured("Transmisión expansión compacta MUSCL 1536",
             abs(float(compact["observed_T"]) - float(compact["reference_T"])), .025)
    measured("Balance relativo de masa en tubo", max(abs(float(r["mass_rel"])) for r in waves), 1e-12)
    measured("Balance relativo de energía en tubo", max(abs(float(r["energy_rel"])) for r in waves), 1e-12)
    measured("Reconstrucción de residual en banco de combustión",
             max(abs(float(r["target_residual"]) - float(r["solver_residual"])) for r in domain), 1e-12)
    measured("Admite 19,9% y rechaza 20,1% de residual",
             int(domain[1]["outcome"] != "Accepted" or "fracción residual" not in domain[2]["outcome"]), 0)
    last_cycle = {r["scenario"]: r for r in history}
    measured("Corte de 10 ciclos sigue fuera de periodicidad",
             int(last_cycle["solo_10_ciclos"]["status"] != "NonConverged"), 0)
    tight = last_cycle["tolerancia_dividida_10"]
    measured("2T con tolerancia estricta, residual final", float(tight["residual"]), float(tight["target_residual"]))
    return tests


def save_plot(fig, filename):
    path = EVIDENCE / filename
    fig.savefig(path, format="svg", bbox_inches="tight", metadata={"Date": None})
    plt.close(fig)
    lines = path.read_text(encoding="utf-8").splitlines()
    path.write_text("".join(line.rstrip() + "\n" for line in lines), encoding="utf-8", newline="\n")


def plots(runs, predictions_data, waves, experiment, history):
    plt.rcParams.update({"svg.fonttype": "none", "svg.hashsalt": "dino2-audit10", "axes.spines.top": False,
                         "axes.spines.right": False, "axes.grid": True, "grid.alpha": .25, "font.size": 10})
    fig, (left, right) = plt.subplots(1, 2, figsize=(11, 4))
    colors = {"fixed_pressure": "#1565a8", "matched_legacy": "#808080", "rigid": "#c7501e"}
    for scheme in ("FirstOrder", "Muscl"):
        for mode, color in colors.items():
            points = sorted((r for r in waves if r["axis"] == "mesh" and r["mode"] == mode and r["scheme"] == scheme),
                            key=lambda r: int(r["cells"]))
            cells = [int(r["cells"]) for r in points]
            style = "o-" if scheme == "Muscl" else "x--"
            left.plot(cells, [float(r["observed_R"]) for r in points], style, color=color, label=f"{mode} · {scheme}")
            if mode != "matched_legacy":
                right.plot(cells, [1e6 * float(r["phase_delay_s"]) for r in points], style, color=color)
    left.set(ylabel="Reflexión de presión con signo", xlabel="Celdas", xticks=(48, 96, 192))
    right.set(ylabel="Error de llegada [µs]", xlabel="Celdas", xticks=(48, 96, 192))
    left.legend(fontsize=7)
    save_plot(fig, "ondas.svg")

    fig, ax = plt.subplots(figsize=(7.5, 3.3))
    data = [r for r in waves if r["mode"] == "compact_expansion"]
    cells = [int(r["cells"]) for r in data]
    for field, label, color in (("R", "Reflexión", "#c7501e"), ("T", "Transmisión", "#1565a8")):
        ax.plot(cells, [float(r[f"observed_{field}"]) for r in data], "o-", label=label, color=color)
        ax.axhline(float(data[0][f"reference_{field}"]), color=color, linestyle="--", alpha=.55)
    ax.set(xscale="log", xlabel="Celdas", ylabel="Coeficiente de presión con signo", xticks=cells, xticklabels=cells)
    ax.legend()
    save_plot(fig, "expansion.svg")

    fig, axes = plt.subplots(1, 3, figsize=(12, 4))
    for ax, metric, label in zip(axes, ("modulo_R", "correccion_extremo", "fase_menos_R"),
                                 ("Módulo |R|", "Corrección de extremo [radios]", "Fase de −R [rad]")):
        data = [r for r in experiment if r["source"] == "EP1" and r["metric"] == metric]
        x = [r["coordinate"] for r in data]
        ax.errorbar(x, [r["observed"] for r in data],
                    yerr=[float(r["digitization_uncertainty"]) for r in data] if data[0]["digitization_uncertainty"] else None,
                    fmt=".", label="medición digitizada", color="#32725c")
        ax.plot(x, [r["model"] for r in data], label="modelo fijo Dino2", color="#1565a8")
        ax.set(xlabel="ka", ylabel=label)
    axes[0].legend(fontsize=8)
    fig.tight_layout()
    save_plot(fig, "eindhoven.svg")

    fig, axes = plt.subplots(1, 2, figsize=(10, 3.6))
    for ax, engine in zip(axes, ("4t", "2t")):
        base = [r for r in runs[engine] if r["variant"] == "base" and r["family"] in ("mesh", "time")]
        for family, label in (("mesh", "malla"), ("time", "controles temporales")):
            data = sorted((r for r in base if r["family"] == family), key=lambda r: int(r["level"]))
            ax.plot([int(r["level"]) for r in data], [(number(r, "BrakePowerW") or math.nan) / 1000 for r in data],
                    "o-", label=label)
        ax.set(xlabel="Factor de refinamiento", ylabel="Potencia efectiva [kW]", title=engine.upper(), xticks=(1, 2, 4))
        ax.legend(fontsize=8)
    fig.tight_layout()
    save_plot(fig, "convergencia.svg")

    fig, (left, right) = plt.subplots(1, 2, figsize=(10, 3.6), layout="constrained")
    for (scenario,), series in grouped(history, ("scenario",)).items():
        cycles = [int(r["cycle"]) for r in series]
        label = scenario.replace("_", " ")
        left.semilogy(cycles, [float(r["residual"]) for r in series], "o-", markersize=2, label=label)
        right.plot(cycles, [float(r["cumulative_energy_residual_J"]) * 1e12 for r in series], label=label)
    left.set(xlabel="Ciclo", ylabel="Residual de periodicidad")
    right.set(xlabel="Ciclo", ylabel="Balance de energía acumulado [pJ]")
    left.legend(fontsize=8)
    save_plot(fig, "periodicidad.svg")

    fig, axes = plt.subplots(1, 2, figsize=(12, 6.2), layout="constrained")
    for ax, engine in zip(axes, ("4t", "2t")):
        data = [r for r in predictions_data if r["engine"] == engine and r["metric"] == "BrakePowerW" and r["delta_fine"] is not None]
        for index, r in enumerate(data):
            color = "#1565a8" if r["numerical_status"].startswith("supera") else "#b45634"
            ax.errorbar(r["delta_fine"], index, xerr=r["total_envelope"], fmt="o", color=color, capsize=2)
        ax.set(yticks=range(len(data)), yticklabels=[r["variant"].replace("_", " ") for r in data],
               xlabel="Δ potencia efectiva [W] (barra: envolvente numérica)", title=engine.upper())
        ax.axvline(0, color="#777", linewidth=1)
        ax.invert_yaxis()
    save_plot(fig, "sensibilidad.svg")


def fmt(value, digits=4):
    if value is None or value == "":
        return "—"
    if isinstance(value, float):
        return f"{value:.{digits}g}"
    return escape(str(value))


def table(header, rows):
    return ("<div class='scroll'><table><thead><tr>" + "".join(f"<th>{escape(h)}</th>" for h in header)
            + "</tr></thead><tbody>" + "".join("<tr>" + "".join(f"<td>{fmt(c)}</td>" for c in row) + "</tr>" for row in rows)
            + "</tbody></table></div>")


def svg(filename, caption):
    source = (EVIDENCE / filename).read_text(encoding="utf-8")
    prefix = Path(filename).stem + "-"
    drawing = source[source.index("<svg"):]
    drawing = re.sub(r'\bid="([^"]+)"', lambda m: f'id="{prefix}{m[1]}"', drawing)
    drawing = re.sub(r'xlink:href="#([^"]+)"', lambda m: f'xlink:href="#{prefix}{m[1]}"', drawing)
    drawing = drawing.replace("url(#", f"url(#{prefix}")
    return "<figure>" + drawing + f"<figcaption>{escape(caption)}</figcaption></figure>"


def report(all_runs, convergence, predicted, conserved, experiment, waves, domain, history, tests):
    status_rows = [(motor.upper(), len(rows), ", ".join(f"{k} {v}" for k, v in sorted(Counter(r["status"] for r in rows).items())))
                   for motor, rows in all_runs.items()]
    core = [(r["engine"].upper(), r["family"], r["rpm"], r["coarse"], r["medium"], r["fine"], r["fine_medium_percent"], r["descriptive_order"], r["statuses"])
            for r in convergence if r["variant"] == "base" and r["metric"] == "BrakePowerW" and r["family"] in ("mesh", "time")]
    compact = [(r["engine"].upper(), r["variant"], r["metric"], r["delta_fine"], r["delta_percent"], r["total_envelope"], r["numerical_status"])
               for r in predicted if r["metric"] == "BrakePowerW"]
    columns = ("mass_kg", "energy_J", "mass_over_scale", "energy_over_scale", "species_or_elements_kg", "duct_mass_kg", "duct_energy_J",
               "fresh_marker_kg", "work_trace_error_J", "torque_power_error_W", "mep_identity_error_Pa", "pmi_work_error_Pa")
    balances_max = [(key, *[max((abs(float(r[key])) for r in conserved if r["engine"] == engine and r[key] not in (None, "")), default=None)
                            for engine in ENGINES]) for key in columns]
    benchmarks = [(r["mode"], r["scheme"], r["cells"], r["cfl"], number(r, "reference_R"), number(r, "observed_R"),
                   number(r, "reference_T"), number(r, "observed_T"), number(r, "incident_speed_m_s"),
                   number(r, "reflected_speed_m_s"), number(r, "phase_delay_s"))
                  for r in waves]
    experiments = []
    for metric in ("modulo_R", "correccion_extremo", "fase_menos_R"):
        errors = [r["difference"] for r in experiment if r["source"] == "EP1" and r["metric"] == metric]
        experiments.append((metric, len(errors), statistics.fmean(errors), math.sqrt(statistics.fmean(e * e for e in errors)),
                            max(abs(e) for e in errors)))
    targeted = [(engine.upper(), r["family"], r["variant"], r["level"], r["rpm"], r["status"], number(r, "BrakePowerW"),
                 number(r, "WallHeatJ"), number(r, "NetWorkJ"), number(r, "ResidualFraction"), number(r, "SocT"),
                 number(r, "BurnDurationDeg"), r["CorrelationExtrapolated"], r["detail"])
                for engine, runs in all_runs.items() for r in sorted(runs, key=lambda x: (x["family"], x["variant"], x["rpm"]))
                if r["family"] not in ("mesh", "time", "transfer_1d") or r["status"] not in GOOD]
    findings = read(TOOLS / "findings.csv")
    write("hallazgos.csv", findings)
    findings_html = "".join("<details open><summary>" + escape(f"{r['id']} · {r['severidad']} · {r['descripcion']}") +
                            "</summary>" + "".join(f"<p><strong>{escape(k.replace('_', ' ').capitalize())}</strong> {escape(v)}</p>" for k, v in r.items()
                                                   if k not in ("id", "severidad", "descripcion")) + "</details>" for r in findings)
    periodic = {row["scenario"]: row for row in history}
    sections = dict(
        STATUS=table(("Motor", "Corridas", "Estados"), status_rows),
        CONVERGENCE=table(("Motor", "Eje", "RPM", "Gruesa W", "Media W", "Fina W", "|Δ fina-media| %", "Orden descriptivo", "Estados"), core),
        PREDICTED=table(("Motor", "Variante", "Métrica", "Δ fina", "Δ %", "Envolvente", "Resultado numérico"), compact),
        CONSERVED=table(("Máximo absoluto", "4T", "2T", "Colectores 4T"), balances_max),
        BENCH=table(("Contorno", "Esquema", "Celdas", "CFL", "R ref.", "R pulso", "T ref.", "T pulso", "c inc. m/s", "c refl. m/s", "Error llegada s"), benchmarks),
        CHECKS=table(("Prueba", "Error", "Umbral", "Estado"), [tuple(r.values()) for r in tests]),
        BURN_DOMAIN=table(("Residual inicial", "T [K]", "P [Pa]", "Resultado", "Residual calculado", "Duración [°]"),
                          [tuple(r.values()) for r in domain]),
        EXPERIMENT=table(("Magnitud", "N", "Sesgo", "RMSE", "Error máximo"), experiments),
        TARGETED=table(("Motor", "Familia", "Variante", "Nivel", "RPM", "Estado", "W", "Q pared J", "W neto J",
                        "Residual", "T encendido K", "Duración °", "Aviso correl.", "Detalle"), targeted),
        WAVE_SVG=svg("ondas.svg", "Banco independiente con pulso gaussiano dentro del límite lineal. Convención de presión reflejada."),
        AREA_SVG=svg("expansion.svg", "Expansión compacta 40 → 80 mm. Las líneas discontinuas corresponden al escalón acústico ideal."),
        EXP_SVG=svg("eindhoven.svg", "Comparación espectral sin ajustar coeficientes. Las barras representan digitalización."),
        MESH_SVG=svg("convergencia.svg", "Refinamientos espacial y temporal en los casos base."),
        HISTORY_SVG=svg("periodicidad.svg", "Transitorio 2T reproducido a igual malla y régimen con diferentes criterios de parada."),
        HISTORY=table(("Caso", "Estado", "Ciclos", "Residual final", "Criterio", "Balance acumulado [J]",
                       "Suma absoluta de balances [J]", "Potencia efectiva [W]"),
                      [(scenario, r["status"], r["cycle"], number(r, "residual"), number(r, "target_residual"),
                        number(r, "cumulative_energy_residual_J"), number(r, "cumulative_absolute_energy_residual_J"),
                        number(r, "brake_power_W")) for scenario, r in periodic.items()]),
        PAIR_SVG=svg("sensibilidad.svg", "Variaciones pareadas a igual RPM. La envolvente corresponde a resolución examinada y sirve de filtro conservador."),
        FINDINGS=findings_html,
        REGRESSION=escape((EVIDENCE / "regresion.log").read_text(encoding="utf-8-sig", errors="replace")) if (EVIDENCE / "regresion.log").exists() else "Pendiente",
    )
    template = (TOOLS / "informe.template.html").read_text(encoding="utf-8")
    text = re.sub(r"@@([A-Z_]+)@@", lambda m: sections[m[1]], template)
    (EVIDENCE / "informe.html").write_text(text, encoding="utf-8")


def main():
    runs = {engine: read(EVIDENCE / f"{engine}-runs.csv") for engine in ENGINES}
    for engine, count in EXPECTED.items():
        assert len(runs[engine]) == count, (engine, len(runs[engine]), count)
        keys = {(r["family"], r["variant"], r["level"], r["rpm"]) for r in runs[engine]}
        assert len(keys) == count, (engine, "corridas duplicadas")
    waves = read(EVIDENCE / "wave_summary.csv")
    identities = read(EVIDENCE / "identities.csv")
    domain = read(EVIDENCE / "combustion_domain.csv")
    history = read(EVIDENCE / "periodic_history.csv")
    checks = test_identities(waves, identities, domain, history)
    convergence = refinements(runs)
    predicted = predictions(convergence)
    conserved = balances(runs)
    experiment = experimental()
    for name, rows in (("pruebas-independientes.csv", checks), ("convergencia.csv", convergence),
                       ("capacidad-predictiva.csv", predicted), ("balances.csv", conserved), ("experimental.csv", experiment)):
        write(name, rows)
    plots(runs, predicted, waves, experiment, history)
    report(runs, convergence, predicted, conserved, experiment, waves, domain, history, checks)
    return int(any(r["status"] == "FAIL" for r in checks))


if __name__ == "__main__":
    raise SystemExit(main())
