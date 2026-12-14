"""Genera tablas auditables sin modificar las salidas originales del CLI."""
import argparse
from bisect import bisect_left
import csv
import json
import math
from operator import itemgetter
from pathlib import Path
import shutil
import zipfile

from ejecutar import HERE, ROOT, SOLVER, TCC, load, read_csv, sha, write_json

EXP = ROOT / "evidence"
CART_DATA = EXP / "blair-engine-gas-dynamics-validation/cartwright-digitized.csv"
X30_DATA = EXP / "real-engines/x30-measured.csv"
GREEVES_DATA = EXP / "experimental-validation-13/greeves/prestaciones.csv"
LJ_PROJECT = EXP / "real-engines/original/LJ465Q-PROXY.json"
LJ_CURVE = LJ_PROJECT.with_suffix(".csv")
LJ_SOURCE = LJ_PROJECT.parent / "INFORME-PARA-CODEX.md"


def table(path, rows, *, preserve_newlines=False, interoperable=False):
    if not rows:
        raise ValueError(f"Tabla vacía: {path}")
    fields = list(dict.fromkeys(key for row in rows for key in row))
    if interoperable:
        # The 4T and 2T CLIs use case-distinct SI headers. Some importers ignore case.
        names = {key: f"{key}_4t" if key != key.lower() and key.lower() in fields else key for key in fields}
        fields = [names[key] for key in fields]
        rows = [{names[key]: value for key, value in row.items()} for row in rows]
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields, lineterminator="\n")
        writer.writeheader()
        if preserve_newlines:
            writer.writerows(rows)
        else:
            writer.writerows({key: value.replace("\r\n", "\n") if isinstance(value, str) else value
                              for key, value in row.items()} for row in rows)


def f(row, key):
    value = row.get(key)
    return float(value) if value not in (None, "", "NA") else None


def sampled(xs, ys, x):
    i = bisect_left(xs, x)
    if i < len(xs) and abs(x - xs[i]) < 1e-8:
        return ys[i]
    if i == 0 and abs(x - xs[0]) < 1e-8:
        return ys[0]
    if i == len(xs) and abs(x - xs[-1]) < 1e-8:
        return ys[-1]
    if i == 0 or i == len(xs):
        raise ValueError(f"Interpolación fuera del intervalo {xs[0]}–{xs[-1]}: {x}")
    weight = (x - xs[i - 1]) / (xs[i] - xs[i - 1])
    return ys[i - 1] + weight * (ys[i] - ys[i - 1])


def split_metrics(rows):
    errors = [r["error"] for r in rows if r["error"] is not None]
    n = len(errors)
    return dict(n=n, rmse=math.sqrt(sum(e * e for e in errors) / n) if n else None,
                sesgo=sum(errors) / n if n else None,
                mae=sum(abs(e) for e in errors) / n if n else None)


def residual(observed, simulated):
    return simulated - observed if simulated is not None and observed is not None else None


def collect(directory):
    runs = {}
    for run in sorted(directory.iterdir()):
        meta = load(run / "corrida.json")
        assert meta["inputs"]["solver_commit"] == SOLVER
        assert sha(run / "proyecto.json") == meta["inputs"]["project_sha256"]
        for file, digest in meta["outputs"].items():
            assert sha(run / file) == digest, (run, file)
        row = read_csv(run / "curva.csv")[0]
        runs[run.name] = (run, meta, row)
    return runs


def result(name, record):
    run, meta, row = record
    result = dict(id=name, status=meta["status"], rpm=row["rpm"],
                  solver_commit=meta["inputs"]["solver_commit"], input_sha256=meta["inputs"]["project_sha256"],
                  source=meta["inputs"]["source"], source_sha256=meta["inputs"]["source_sha256"])
    result.update(row)
    result["status"] = meta["status"]
    if row.get("pi_w"):
        result["work_indicated_j"] = float(row["work_cylinder_j"]) + float(row["work_crankcase_j"])
        result["friction_w"] = float(row["pi_w"]) - float(row["p_shaft_w"])
        result["friction_j"] = result["friction_w"] * 60 / int(row["rpm"])
    if row.get("p_shaft_w"):
        cfg = load(run / "proyecto.json")["project"]["current"]
        assert f(row, "periodic_error") <= cfg["numerics"]["periodicTolerance"]
        assert abs(f(row, "mass_error_kg")) < 1e-10 and abs(f(row, "energy_error_j")) < 1e-7
        assert abs(f(row, "fresh_marker_error_kg")) < 1e-10
        assert abs(f(row, "fresh_accounting_residual_kg")) < 1e-10
        assert abs(f(row, "pi_w") - result["work_indicated_j"] * int(row["rpm"]) / 60) < 1e-8
    if name.startswith("tcc-iii"):
        assert f(row, "heat_released_J") == 0
        assert abs(f(row, "mass_residual_kg")) < 1e-10 and abs(f(row, "energy_residual_J")) < 1e-7
        assert f(row, "periodic_error") <= load(run / "proyecto.json")["project"]["current"]["solver"]["periodicTolerance"]
    return result


def cart_pressure(name, record):
    run, _, point = record
    trace_files = list(run.glob("traza*.csv"))
    if not trace_files:
        return [], [], None
    trace = read_csv(trace_files[0])
    angles = [f(r, "angle_from_tdc_deg") for r in trace]
    p_cylinder = [f(r, "p_cylinder_pa") / 1e5 for r in trace]
    phase_peak = angles[max(range(len(trace)), key=p_cylinder.__getitem__)] % 360
    by_angle = {}
    pressure_path = run / "presion.csv"
    if pressure_path.exists():
        for r in read_csv(pressure_path):
            by_angle.setdefault(f(r, "angle_from_tdc_deg"), []).append(
                (f(r, "distance_from_exhaust_port_m"), f(r, "pressure_pa")))
    exhaust_angles = sorted(by_angle)
    plane = [sampled(*zip(*by_angle[a]), .100) / 101325 for a in exhaust_angles]
    dense = [dict(id=name, channel="cilindro", angle_deg=a % 360, value=p, unit="bar")
             for a, p in zip(angles, p_cylinder)]
    dense += [dict(id=name, channel="escape_100mm", angle_deg=a % 360, value=p, unit="p/p_atm")
              for a, p in zip(exhaust_angles, plane)]
    comparisons = []
    for r in read_csv(CART_DATA):
        quantity = r["quantity"]
        angle = f(r, "angle_deg_atdc")
        observed = f(r, "value")
        if quantity.startswith("fig533"):
            channel = "cilindro"
            phase = "compresion" if "compression" in quantity else "expansion_fig533"
            x, y = angles, p_cylinder
        elif quantity.startswith("fig532"):
            if not plane:
                continue
            channel = "escape_100mm"
            phase = ("escape_cerrado" if angle < 81 or angle >= 279 else "blowdown" if angle < 115
                     else "barrido" if angle < 245 else "escape_post_transfer")
            x, y = exhaust_angles, plane
        else:
            continue
        angle_run = angle if angle >= 81 else angle + 360
        simulated = sampled(x, y, angle_run)
        comparisons.append(dict(id=name, channel=channel, phase=phase, angle_deg=angle, unit=r["unit"],
                                observed=observed, simulated=simulated, error=simulated - observed,
                                sigma_lectura=r["sigma"], source=quantity))
    return dense, comparisons, phase_peak


def tcc_pressure(name, record):
    run, _, point = record
    trace = read_csv(run / "traza.csv")
    angles = [f(r, "angle_deg") for r in trace]
    pressures = [f(r, "pressure_Pa") / 1e5 for r in trace]
    volumes = [f(r, "volume_m3") for r in trace]
    rows = []
    for line in TCC.with_name("chamberPressure.txt").read_text().splitlines():
        if not line.strip():
            continue
        a, pa = map(float, line.split())
        phase = ("admision_intercambio" if a < 240.8 else "compresion" if a < 360
                 else "expansion" if a < 484.8 else "escape_intercambio")
        observed = pa / 1e5
        simulated = sampled(angles, pressures, a)
        rows.append(dict(id=name, angle_deg=a, phase=phase, unit="bar",
                         observed=observed, simulated=simulated, error=simulated - observed,
                         volume_m3=sampled(angles, volumes, a)))
    work = { "observed": 0.0, "simulated": 0.0, "observed_pump": 0.0, "simulated_pump": 0.0 }
    for a, b in zip(rows, rows[1:] + rows[:1]):
        dv = b["volume_m3"] - a["volume_m3"]
        for series in ("observed", "simulated"):
            w = (a[series] + b[series]) * 5e4 * dv
            work[series] += w
            if a["angle_deg"] < 180 or a["angle_deg"] >= 540:
                work[series + "_pump"] += w
    return rows, work


def power_curves(runs):
    rows = []
    for measured in read_csv(X30_DATA):
        label = measured["engine"].lower()
        rpm = int(measured["rpm"])
        observed = f(measured, "bank_power_kw")
        match = runs.get(f"x30-{label}-{rpm}")
        row = match[2] if match else {}
        predicted = f(row, "p_shaft_w")
        predicted = predicted / 1000 if predicted is not None else None
        rows.append(dict(engine=label, rpm=rpm, observed_kw=observed, simulated_kw=predicted,
                         error_kw=residual(observed, predicted), reading_bound_kw=.2,
                         status=match[1]["status"] if match else "regimen_no_muestreado",
                         diagnostic=row.get("diagnostic")))
    pairs = []
    indexed = {(r["engine"], r["rpm"]): r for r in rows}
    for rpm in sorted({r["rpm"] for r in rows}):
        s, j = (indexed[(label, rpm)] for label in ("senior", "junior"))
        observed = s["observed_kw"] - j["observed_kw"]
        simulated = residual(j["simulated_kw"], s["simulated_kw"])
        pairs.append(dict(rpm=rpm, observed_kw=observed, simulated_kw=simulated,
                          error_kw=residual(observed, simulated), reading_bound_kw=.4,
                          senior_status=s["status"], junior_status=j["status"]))
    return rows, pairs


def archive(path, directory):
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as zipped:
        for entry in sorted(directory.rglob("*")):
            if entry.is_file():
                info = zipfile.ZipInfo(entry.relative_to(directory).as_posix(), date_time=(2026, 12, 14, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                zipped.writestr(info, entry.read_bytes(), compresslevel=9)


def summarize_a(raw, out):
    directory = raw / "A"
    runs = collect(directory)
    results = [result(name, record) for name, record in runs.items()]
    results.append(dict(id="lj465q-historico", input_sha256=sha(LJ_PROJECT),
                        source=LJ_CURVE.relative_to(ROOT).as_posix(), source_sha256=sha(LJ_CURVE),
                        **read_csv(LJ_CURVE)[0]))
    for variant in ("i", "ii", "iii"):
        results.append(dict(id=f"greeves-mk-{variant}", status="sin_proyecto_representativo",
                            source=GREEVES_DATA.relative_to(ROOT).as_posix(), source_sha256=sha(GREEVES_DATA)))
    table(out / "RESULTADOS-BASELINE.csv", results, preserve_newlines=True)
    curves = out / "curvas"
    curves.mkdir(parents=True, exist_ok=True)
    x30, differential = power_curves(runs)
    table(curves / "x30-potencia.csv", x30)
    table(curves / "x30-diferencial.csv", differential)
    angular, comparisons = [], []
    for case in ("cartwright-c-24", "cartwright-d-24-plateau"):
        dense, sampled_rows, phase_peak = cart_pressure(case, runs[case])
        angular.extend(dense)
        comparisons.extend(sampled_rows)
    table(curves / "cartwright-modelo.csv", angular)
    table(curves / "cartwright-comparacion.csv", comparisons)
    tcc, _ = tcc_pressure("tcc-iii", runs["tcc-iii"])
    table(curves / "tcc-iii-comparacion.csv", tcc)
    shutil.copyfile(GREEVES_DATA, curves / "greeves-prestaciones.csv")
    archive(out / "originales-a.zip", directory)
    write_json(out / "HUELLAS-BASELINE.json", {
        "archivos": {p.relative_to(out).as_posix(): sha(p)
                     for p in sorted([out / "originales-a.zip", out / "RESULTADOS-BASELINE.csv", *curves.glob("*.csv")])},
        "reutilizado_lj465q": {p.relative_to(ROOT).as_posix(): sha(p) for p in (LJ_PROJECT, LJ_CURVE, LJ_SOURCE)},
        "solver_commit": SOLVER,
    })


def metric(case, rpm, observable, unit, observed=None, simulated=None, *, verdict="NOT VALIDATED", cause="",
           relative=True, **extra):
    error = residual(observed, simulated)
    return dict(case=case, rpm=rpm, observable=observable, unit=unit, observed=observed, simulated=simulated,
                error=error, error_pct=100 * error / observed if relative and error is not None and observed else None,
                verdict=verdict, cause=cause, **extra)


def phase_metrics(name, rpm, rows, dimension, envelopes=None):
    for phase in dict.fromkeys(r["phase"] for r in rows):
        selection = [r for r in rows if r["phase"] == phase]
        stats = split_metrics(selection)
        bounded = envelopes is not None and phase != "compresion"
        reading = max(float(r["sigma_lectura"]) for r in selection) if bounded else None
        rms_min = (math.sqrt(sum(envelopes[r["angle_deg"]] ** 2 for r in selection) / len(selection))
                   if bounded else None)
        failed = bounded and rms_min > reading
        yield metric(name, rpm, f"{dimension}.{phase}", selection[0]["unit"], **stats,
                     reading_bound=reading, envelope_rmse_min=rms_min,
                     verdict="FAILED" if failed else "NOT VALIDATED",
                     cause=("RMSE residual tras bandas angulares, de lectura y escenarios ensayados"
                            if bounded else "Alineación por PMS publicado; incertidumbre experimental y geométrica"))


def plane_envelope(samples, series):
    periodic = []
    for rows in series:
        ordered = sorted((r["angle_deg"], r["value"]) for r in rows)
        x, y = zip(*sorted((angle + shift, pressure) for angle, pressure in ordered
                           for shift in (-360, 0, 360)))
        periodic.append((x, y))
    envelopes = {}
    for row in samples:
        angle = row["angle_deg"]
        lo, hi = angle - 3, angle + 3
        values = [value for x, y in periodic for value in
                  [sampled(x, y, lo), sampled(x, y, hi), *y[bisect_left(x, lo):bisect_left(x, hi)]]]
        measured = row["observed"]
        envelopes[angle] = max(0, measured - max(values), min(values) - measured)
        envelopes[angle] = max(0, envelopes[angle] - float(row["sigma_lectura"]))
    return envelopes


def cart_metrics(runs, diagnostics):
    for name in ("cartwright-c-24", "cartwright-d-24-plateau", "cartwright-d-24"):
        r = result(name, runs[name])
        dense, samples, peak_angle = cart_pressure(name, runs[name])
        rpm = 11740
        shaft = f(r, "p_shaft_w")
        refined = diagnostics.get(name.replace("-24", "-48"))
        refined_w = f(refined[2], "p_shaft_w") if refined else None
        failed = name == "cartwright-c-24" and refined_w is not None and min(shaft, refined_w) / 1000 > 1.10 * 26.7
        yield metric(name, rpm, "potencia_eje", "kW", 26.0, shaft / 1000 if shaft is not None else None,
                     reading_bound=.7, refined_kw=refined_w / 1000 if refined_w is not None else None,
                     verdict="FAILED" if failed else "NOT VALIDATED",
                     cause=r.get("diagnostic") or ("Exceso sobre 10 % puntual aun con banca alta y ambas mallas; aplicación condicionada"
                                                   if failed else "Punto aislado compartido C/D; dispersión completa desconocida"))
        bmep = f(r, "bmep_pa")
        yield metric(name, rpm, "bmep", "bar", 10.4, bmep / 1e5 if bmep is not None else None, reading_bound=.2)
        yield metric(name, rpm, "fase_pmax_muestreada", "deg DPMS", simulated=peak_angle,
                     cause="Fase aproximada a partir de traza; pico de banco carece de coordenadas digitalizadas")
        for label, key, unit in (
            ("potencia_indicada", "pi_w", "W"), ("trabajo_indicado", "work_indicated_j", "J/ciclo"),
            ("friccion", "friction_w", "W"), ("pmax", "peak_p_pa", "Pa"), ("CA50", "ca50_deg_atdc", "deg DPMS"),
            ("perdida_termica_cilindro", "wall_heat_j", "J/ciclo"),
            ("T_donante_escape_en_lumbrera", "exhaust_donor_temperature_mass_weighted_k", "K"),
            ("masa_fresca_atrapada_simulada", "fresh_trapped_kg", "kg"),
            ("eficiencia_barrido", "scavenging_efficiency", "ratio"),
        ):
            yield metric(name, rpm, label, unit, simulated=f(r, key),
                         cause="Sin medida independiente equivalente en los archivos congelados")
        for label, key, obs in (("DR_transfer", "delivery_ratio", 1.13), ("DR_medido_swept", "dr_metered_swept", 1.13),
                                ("CE_swept", "charging_efficiency", .77), ("CE_Blair", "ce_blair", .77)):
            yield metric(name, rpm, label, "ratio", obs, f(r, key), reading_bound=.03,
                         cause="Referencia de lectura de figura; verificar equivalencia de definición")
        for te in ("gross_transfer", "net_supply", "including_exhaust_return", "metered"):
            yield metric(name, rpm, f"TE_{te}", "ratio", .68, f(r, "te_" + te), reading_bound=.03,
                         denominator_kg=f(r, "te_" + te + "_denominator_kg"),
                         cause="Denominador del banco ambiguo; comparación descriptiva")
        if refined is not None and samples:
            variants = [cart_pressure(name, refined)[0]]
            if name.endswith("plateau"):
                variants.extend(cart_pressure(key, value)[0] for key, value in diagnostics.items()
                                if key.startswith("cartwright-d-") and value[1]["inputs"]["mode"] == "cart-trace")
            for channel in ("cilindro", "escape_100mm"):
                selection = [p for p in samples if p["channel"] == channel]
                curves = [[p for p in variant if p["channel"] == channel] for variant in [dense, *variants]]
                envelopes = plane_envelope(selection, [curve for curve in curves if curve])
                yield from phase_metrics(name, rpm, selection, channel, envelopes)
        yield metric(name, rpm, "cilindro.admision_intercambio", "bar", cause="Sin nudos observados de presión de cilindro")
        for face in json.loads(r.get("cd_domain_json") or "null") or []:
            yield metric(name, rpm, f"fraccion_Cda_fuera_{face['face']}", "ratio",
                         simulated=face["outsideDomainFraction"], queried=face["queriedSamples"],
                         outside=face["outsideDomainSamples"], plateau=face["plateauUsed"],
                         cause="Umbral de certificación de escape: 25 %")


def tcc_metrics(runs):
    curves, work = tcc_pressure("tcc-iii", runs["tcc-iii"])
    yield from phase_metrics("tcc-iii", 800, curves, "presion")
    op = max(curves, key=itemgetter("observed"))
    sp = max(curves, key=itemgetter("simulated"))
    for observable, unit, obs, sim in (
        ("pmax", "bar", op["observed"], sp["simulated"]),
        ("fase_pmax", "deg PMS escape", op["angle_deg"], sp["angle_deg"]),
        ("trabajo_indicado", "J/ciclo", work["observed"], work["simulated"]),
        ("trabajo_bombeo", "J/ciclo", work["observed_pump"], work["simulated_pump"]),
    ):
        yield metric("tcc-iii", 800, observable, unit, obs, sim,
                     cause="Arrastre; sesión del banco sin emparejar y tolerancia física del observable sin certificar")


def x30_metrics(runs, sensitivities, diagnostics):
    x30, differential = power_curves(runs)
    for r in x30:
        yield metric("x30-" + r["engine"], r["rpm"], "potencia_eje", "kW",
                     r["observed_kw"], r["simulated_kw"], status=r["status"], reading_bound=.2,
                     cause=r["diagnostic"] or "Curva proxy de Fig. 10; geometría interna y condición del banco incompletas")
    for r in differential:
        yield metric("x30-senior-menos-junior", r["rpm"], "diferencial_potencia", "kW",
                     r["observed_kw"], r["simulated_kw"], reading_bound=.4, relative=False,
                     cause="Comparación pareada por régimen y geometría proxy con restricción diferencial")
    for label in ("senior", "junior"):
        case = "x30-" + label
        bank = [r for r in x30 if r["engine"] == label]
        curve = [r for r in bank if r["simulated_kw"] is not None]
        observed = max(bank, key=itemgetter("observed_kw"))
        simulated = max(curve, key=itemgetter("simulated_kw"))
        candidate_rpm = [r["rpm"] for r in bank if observed["observed_kw"] - r["observed_kw"] <= .4]
        stage_48 = [abs(row["delta_kw"]) for row in sensitivities if row["case"].startswith(case + "-")
                    and row["mechanism"] == "malla" and row["delta_kw"] is not None]
        peak_48 = diagnostics.get(f"{case}-{simulated['rpm']}-48")
        refined_kw = f(peak_48[2], "p_shaft_w") / 1000 if peak_48 and peak_48[1]["status"] == "periodic" else None
        candidate_model = max(r["simulated_kw"] for r in curve if r["rpm"] in candidate_rpm)
        distance_peak = min(abs(simulated["rpm"] - r) for r in candidate_rpm)
        failed = (distance_peak > 250 and refined_kw is not None and
                  min(simulated["simulated_kw"], refined_kw) > candidate_model + max(stage_48))
        yield metric(case, simulated["rpm"], "potencia_pico_muestreado", "kW", observed["observed_kw"],
                     simulated["simulated_kw"], threshold_pct=10, reading_bound=.2,
                     criterion_nominal="DENTRO" if abs(simulated["simulated_kw"] / observed["observed_kw"] - 1) <= .10 else "EXCEDIDO",
                     max_delta_mesh_kw=max(stage_48, default=None), **split_metrics(
                         [dict(error=r["error_kw"]) for r in curve]),
                     cause="Pico dentro del intervalo muestreado; malla no propagada en todos los regímenes")
        yield metric(case, simulated["rpm"], "regimen_pico_muestreado", "RPM", observed["rpm"], simulated["rpm"],
                     candidate_bank_rpms=" ".join(map(str, candidate_rpm)), threshold_rpm=250, relative=False,
                     criterion_nominal="DENTRO" if distance_peak <= 250 else "EXCEDIDO",
                     max_delta_mesh_kw=max(stage_48, default=None), refined_kw=refined_kw,
                     peak_ordering_margin_kw=(min(simulated["simulated_kw"], refined_kw) - candidate_model - max(stage_48)
                                              if refined_kw is not None else None),
                     verdict="FAILED" if failed else "NOT VALIDATED",
                     cause="Candidatos indistinguibles por lectura; comparación en la rejilla ejecutada y mallas ensayadas")


def parent_and_mechanism(name):
    if name.startswith("cartwright-c-"):
        return "cartwright-c-24", "malla"
    if name.startswith("cartwright-d-48"):
        return name.replace("48", "24"), "malla"
    if name.startswith("cartwright-d-"):
        return "cartwright-d-24-plateau", name.removeprefix("cartwright-d-")
    if name.startswith("tcc-iii-"):
        return "tcc-iii", name.removeprefix("tcc-iii-")
    if name.endswith("-48"):
        return name.removesuffix("-48"), "malla"
    return "x30-senior-11500", name.removeprefix("x30-senior-11500-")


def diff_row(name, base, mechanism, before, after):
    delta = dict(case=name, base=base, mechanism=mechanism, rpm=after["rpm"],
                 status=after["status"], diagnostic=after.get("diagnostic"),
                 baseline_sha256=before["input_sha256"], variant_sha256=after["input_sha256"])
    for label, key, scale in (("kw", "p_shaft_w", 1000), ("pmax_bar", "peak_p_pa", 1e5),
                              ("trapped_mg", "fresh_trapped_kg", 1e-6), ("ca50_deg", "ca50_deg_atdc", 1),
                              ("wall_heat_j", "wall_heat_j", 1), ("ce_blair", "ce_blair", 1),
                              ("te_metered", "te_metered", 1)):
        value = residual(f(before, key), f(after, key))
        delta["delta_" + label] = value / scale if value is not None else None
    if name.startswith("tcc-iii"):
        delta["delta_pmax_bar"] = (f(after, "peak_pressure_Pa") - f(before, "peak_pressure_Pa")) / 1e5
        delta["delta_work_j"] = f(after, "net_work_J") - f(before, "net_work_J")
        delta["delta_pumping_j"] = f(after, "pumping_work_J") - f(before, "pumping_work_J")
    return delta


def changes(before, after, path=""):
    if isinstance(before, dict) and isinstance(after, dict):
        return [change for key in sorted(before.keys() | after.keys())
                for change in changes(before.get(key), after.get(key), f"{path}.{key}".lstrip("."))]
    return [{"path": path, "baseline": before, "variant": after}] if before != after else []


def summarize_b(raw, out):
    manifest_a = load(out / "HUELLAS-BASELINE.json")
    for file, digest in manifest_a["archivos"].items():
        assert sha(out / file) == digest, file
    for file, digest in manifest_a["reutilizado_lj465q"].items():
        assert sha(ROOT / file) == digest, file
    a, b = collect(raw / "A"), collect(raw / "B")
    a_results = {name: result(name, record) for name, record in a.items()}
    sensitivity = []
    original_b = []
    angular_b = []
    with_pressures = []
    for name, record in b.items():
        after = result(name, record)
        original_b.append(after)
        parent, mechanism = parent_and_mechanism(name)
        delta = diff_row(name, parent, mechanism, a_results[parent], after)
        before_config = load(a[parent][0] / "proyecto.json")["project"]["current"]
        after_config = load(record[0] / "proyecto.json")["project"]["current"]
        fields = changes(before_config, after_config)
        delta["changes_json"] = json.dumps(fields, ensure_ascii=False, separators=(",", ":"))
        if name.startswith("tcc-iii"):
            curves, _ = tcc_pressure(name, record)
            baseline_curves, _ = tcc_pressure("tcc-iii", a[parent])
            delta.update(max_delta_presion_bar=max(abs(before["simulated"] - after["simulated"])
                                                   for before, after in zip(baseline_curves, curves)),
                         rmse_p_bar=split_metrics(curves)["rmse"])
            angular_b.extend(curves)
        if name.startswith("cartwright"):
            _, comparisons, _ = cart_pressure(name, record)
            for channel in ("cilindro", "escape_100mm"):
                metrics = split_metrics([r for r in comparisons if r["channel"] == channel])
                delta["rmse_" + channel] = metrics["rmse"]
            with_pressures.extend(comparisons)
        sensitivity.append(delta)
    # Equal flow solutions: power change from the mechanical prior alone.
    for case in ("cartwright-d-24-plateau", "x30-senior-11500"):
        r = a_results[case]
        for scale in (-.5, .5):
            sensitivity.append(dict(case=case + f"-friccion-{scale:+.1f}", base=case, mechanism="friccion_analitica",
                                    rpm=r["rpm"], status="derivado", baseline_sha256=r["input_sha256"],
                                    delta_kw=-scale * r["friction_w"] / 1000, delta_pmax_bar=0, delta_trapped_mg=0))
    # Reserved differential from two baseline solutions, both at identical numerical settings.
    compare = diff_row("cartwright-c-menos-d-24", "cartwright-d-24-plateau", "contrato_descarga",
                       a_results["cartwright-d-24-plateau"], a_results["cartwright-c-24"])
    compare["changes_json"] = json.dumps([{"path": "exhaust.blairCdaMap"}, {"path": "exhaust.blairCdaReverseMap"}])
    sensitivity.append(compare)
    table(out / "SENSIBILIDADES.csv", sensitivity)
    table(out / "RESULTADOS-DIAGNOSTICO.csv", original_b, interoperable=True)
    table(out / "RESULTADOS-BASELINE-LECTURA.csv", read_csv(out / "RESULTADOS-BASELINE.csv"), interoperable=True)
    table(out / "cartwright-contrastes-presion.csv", with_pressures)
    table(out / "tcc-iii-contrastes-presion.csv", angular_b)
    final = list(cart_metrics(a, b)) + list(tcc_metrics(a)) + list(x30_metrics(a, sensitivity, b))
    lj = read_csv(LJ_CURVE)[0]
    final.append(metric("lj465q", 5200, "potencia_eje_nominal", "kW", 38.5, f(lj, "brake_power_W") / 1000,
                        cause="Proxy histórico y nominal de publicación, sin medición emparejada"))
    for r in read_csv(GREEVES_DATA):
        final.append(metric("greeves-" + r["variant"].replace(" ", "-").lower(), r["rpm"],
                            "potencia_freno", "hp", f(r, "brake_hp"),
                            cause="Geometría incompleta y admisión por pistón ausente"))
    table(out / "RESULTADOS-FINALES.csv", final)
    errors = [r for r in final if r["error"] is not None or r.get("rmse") is not None]
    table(out / "ERRORES-POR-MOTOR.csv", errors)
    performance = []
    for group, runs in (("A", a), ("B", b)):
        for name, (_, meta, point) in runs.items():
            performance.append(dict(campaign=group, case=name, rpm=point["rpm"], wall_s=meta["wall_s"],
                                    returncode=meta["returncode"], status=meta["status"], cycles=point.get("cycles"),
                                    accepted_steps=point.get("cycle_steps_total") or point.get("accepted_steps"),
                                    rejected_steps=point.get("rejected_steps"), periodic_error=point.get("periodic_error"),
                                    original_group=group))
    table(out / "RENDIMIENTO.csv", performance)
    archive(out / "originales-b.zip", raw / "B")
    files = ("originales-b.zip", "RESULTADOS-DIAGNOSTICO.csv", "SENSIBILIDADES.csv", "RENDIMIENTO.csv",
             "cartwright-contrastes-presion.csv", "tcc-iii-contrastes-presion.csv",
             "RESULTADOS-FINALES.csv", "ERRORES-POR-MOTOR.csv", "RESULTADOS-BASELINE-LECTURA.csv",
             "comparaciones.png")
    write_json(out / "HUELLAS-RESULTADOS.json", {
        "baseline_manifest_sha256": sha(out / "HUELLAS-BASELINE.json"),
        "solver_commit": SOLVER,
        "archivos": {file: sha(out / file) for file in files if (out / file).is_file()},
    })


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("campaign", choices=["A", "B"])
    parser.add_argument("--raw", type=Path, default=ROOT / "artifacts/final-stage-03")
    parser.add_argument("--out", type=Path, default=HERE)
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    if args.campaign == "A":
        summarize_a(args.raw, args.out)
    else:
        summarize_b(args.raw, args.out)


if __name__ == "__main__":
    main()
