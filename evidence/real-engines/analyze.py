"""Build versioned comparisons from the preserved originals and CLI output."""
import csv
import json
import math
import shutil
import sys
from collections import defaultdict
from pathlib import Path

repo = Path(__file__).resolve().parent
runs = Path(sys.argv[1])
lhv = 44_650_141.2311


def read(path):
    with path.open(encoding="utf-8-sig") as stream:
        return list(csv.DictReader(line for line in stream if not line.startswith("#")))


def write(name, rows):
    if not rows:
        return
    fields = list(dict.fromkeys(key for row in rows for key in row))
    with (repo / name).open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fields, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def number(row, key):
    value = row.get(key)
    return float(value) if value else None


def values(name):
    path = runs / (name + ".csv")
    return read(path) if path.exists() else []


def point(name):
    rows = values(name)
    return rows[0] if rows else {}


def power(row):
    value = number(row, "p_shaft_w")
    if value is None:
        value = number(row, "brake_power_W")
    return value / 1000 if value is not None else None


def variant_group(name):
    if any(x in name for x in ("mesh2", "time2")):
        return "discretización"
    if any(x in name for x in ("-uv", "-jet", "-mezcla", "-radial", "extraction-ratio")):
        return "formulación"
    if any(x in name for x in ("Cd", "sens-air", "sens-inlet", "sens-advance", "sens-duration", "transfer-cd", "cd-retorno", "pared-f026")):
        return "paramétrica"
    if any(x in name for x in ("geometry", "diameter", "thickness", "position", "montaje", "trazado", "ramales", "segmentos", "transfer-width", "-disco")):
        return "geometría"
    return "operador/comparación"


def inputs(path, prefix=""):
    if isinstance(path, dict):
        for key, value in path.items():
            if key in ("revision", "lengthM", "displacementM3", "maximumGeometricAreaM2") and (
                    key != "lengthM" or prefix.endswith("expansion.")):
                continue
            yield from inputs(value, prefix + key + ".")
    elif isinstance(path, list):
        for index, value in enumerate(path):
            yield from inputs(value, prefix + str(index) + ".")
    else:
        yield prefix.rstrip("."), path


def provenance(name, key):
    if key.startswith(("speeds.", "numerics.", "cylinder.speeds.", "cylinder.solver.")):
        return "estimado", "control de ensayo o discretización fijado por campaña"
    if name.startswith("LJ"):
        if key.endswith("roughnessM") and name.endswith("pared-f026"):
            return "estimado", "coeficiente 0,026 de Jiang et al. interpretado como Darcy a Re=100000, Haaland"
        if key in ("cylinder.geometry.boreM", "cylinder.geometry.strokeM", "cylinder.geometry.compressionRatio"):
            return "documentado", "Jiang et al., tabla 1"
        if key.endswith(("opensDeg", "closesDeg")):
            return "documentado", "Jiang et al., §3.2, fases referidas a PMS de admisión"
        if "ducts.intake." in key and not key.endswith(("cells", "wall")):
            if "interiorSections" in key:
                return "estimado", "fig. 5 y tabla 2; el cono se representa de 37 a 30 mm (35 mm nominal)"
            return "medido", "dimensión de campo publicada por Jiang et al., tablas 1–2"
    else:
        if key in ("geometry.boreM", "geometry.strokeM", "geometry.rodLengthM"):
            return "documentado", "ficha IAME y figs. 7–8" if "X30" in name else "datos Thiel/Overmars"
        if key in ("geometry.compressionRatio", "crankcaseMinimumM3") and ("RSA" in name or key.endswith("compressionRatio")):
            return "estimado", "conversión del volumen declarado al volumen de referencia del modelo"
        if key.startswith(("transfer.", "exhaust.")) and key.endswith(("roofM", "heightM", "widthM", "throatM2")):
            return "estimado", "ventanas agregadas reconstruidas; sin perfiles por posición ni mapas Cd medidos"
        if key.startswith("expansion.restriction"):
            if key.endswith("diameterM"):
                return "documentado", "Ø22,7 máximo, artículo §3.1 y ficha IAME 254/Y p. 13"
            return "estimado", "reducción de racor cónico a una restricción singular estacionaria"
        if key.startswith("expansion.") and "trazado-fig9" in name and not key.endswith(("cells", "wall")):
            return "estimado", "equivalencia 1D a partir de las envolventes de la figura 9"
        if name.startswith("X30") and key in ("intakeDuct.lengthM", "intakeDuct.reservoirDiameterM", "intakeDuct.valveDiameterM"):
            return "documentado", "cuerpo del Tillotson HW27A, fig. 9; el valor de 80 mm del proxy es aproximado"
        if name.startswith("X30") and key == "combustion.advanceDeg":
            return "documentado", "consigna de la simulación publicada, no medición"
        if name.startswith("X30") and key == "combustion.airFuelRatio":
            return "estimado", "λ de la simulación publicada multiplicado por AFR estequiométrico de iso-octano"
        if key in ("rotaryIntake.opensDeg", "rotaryIntake.closesDeg"):
            return "documentado", "datos Thiel/Overmars, inicio –142,5° y cierre +88°"
        if key.startswith(("rotaryIntake.", "independentTransfers.", "scavenging.")):
            return "estimado", "dimensiones internas y Cd sin medición, hipótesis de sensibilidad"
    return "heredado", "archivo de entrada o ejemplo de Dino2; sin identificación para el motor objetivo"


cases = []
parameters = []
for file in sorted((repo / "configurations").glob("*.json")):
    name = file.stem
    config = json.loads(file.read_text(encoding="utf-8-sig"))["project"]["current"]
    for key, value in inputs(config):
        category, source = provenance(name, key)
        parameters.append(dict(config=name, parameter=key, value=json.dumps(value, ensure_ascii=False),
                               category=category, basis=source))
    for row in values(name):
        rpm = int(row["rpm"])
        phases = {}
        if "combustion" in config and row["status"].lower() == "periodic":
            burn = config["combustion"]
            start = -burn["advanceDeg"] + 6 * rpm * burn["delayS"]
            duration = burn.get("durationDeg") or burn["durationS"] * 6 * rpm
            for pct in (10, 50, 90):
                phase = (-math.log1p(-(pct / 100) * (1 - math.exp(-6.908))) /
                         6.908) ** (1 / (burn["wiebeExponent"] + 1))
                phases[f"prescribed_ca{pct}_after_tdc_deg"] = start + duration * phase
        cases.append(dict(config=name, rpm=row["rpm"], status=row["status"], category=variant_group(name),
                          power_kw=power(row), torque_nm=number(row, "t_shaft_nm") or number(row, "brake_torque_Nm"),
                          periodic_error=number(row, "periodic_error"), pmax_bar=(number(row, "peak_p_pa") or 0) / 1e5 or None,
                          trapping=number(row, "trapping_efficiency"),
                          mass_error_kg=number(row, "mass_error_kg") or number(row, "mass_residual_kg"),
                          energy_error_j=number(row, "energy_error_j") or number(row, "energy_residual_J"),
                          steps=number(row, "cycle_steps_total") or number(row, "accepted_steps"),
                          reason=row.get("diagnostic", ""), revision=row.get("numerical_revision", ""),
                          bsfc_g_kwh=number(row, "bsfc_g_kwh"), **phases))
write("parameters.csv", parameters)
write("matrix.csv", cases)


def intake_integrals(name, rpm):
    path = runs / (name + "-trace.csv")
    if not path.exists():
        return [None] * 4
    trace = read(path)
    if not trace or "fresh_intake_kg_s" not in trace[0]:
        return [None] * 4
    angles = [float(row["angle_from_tdc_deg"]) for row in trace]
    flow = [float(row["fresh_intake_kg_s"]) for row in trace]
    forward, reverse = 0.0, 0.0
    for a, b, fa, fb in zip(angles, angles[1:], flow, flow[1:]):
        dt = (b - a) / (6 * rpm)
        forward += .5 * dt * (max(0, fa) + max(0, fb))
        reverse += .5 * dt * (max(0, -fa) + max(0, -fb))
    return forward, reverse, forward - reverse, angles[-1] - angles[0]


ledgers = []
for prefix, folder in (("experimental", repo / "original"), ("campaña", runs)):
    for file in sorted(folder.glob("*.csv")):
        name = file.stem
        if not name.startswith(("X30", "RSA")) or "trace" in name or "sweep" in name:
            continue
        row = read(file)[0]
        if row["status"].lower() != "periodic":
            continue
        rpm = int(row["rpm"])
        km = lambda key: number(row, key) * 1e6
        shaft = power(row) * 60000 / rpm
        indicated = float(row["pi_w"]) * 60 / rpm
        trap, resid = km("fresh_trapped_kg"), km("residual_kg")
        gross, back, net, span = intake_integrals(name, rpm) if prefix == "campaña" else [None] * 4
        ledgers.append(dict(version=prefix, case=name, rpm=rpm,
                            intake_gross_mg=gross * 1e6 if gross is not None else None,
                            intake_backflow_mg=back * 1e6 if back is not None else None,
                            intake_net_mg=net * 1e6 if net is not None else None, trace_span_deg=span,
                            transfer_gross_mg=km("fresh_delivered_kg"), transfer_back_mg=km("fresh_transfer_return_kg"),
                            retained_fresh_mg=trap, fresh_exhaust_gross_mg=km("fresh_exhaust_out_kg"),
                            fresh_exhaust_back_mg=km("fresh_exhaust_return_kg"),
                            fresh_exhaust_net_mg=km("net_fresh_exhaust_kg"),
                            residual_at_closing_fraction=resid / (trap + resid),
                            residual_at_combustion_fraction=number(row, "soc_residual_mass_fraction"),
                            fuel_entered_lhv_j=number(row, "fuel_supplied_kg") * lhv,
                            fuel_burned_lhv_ceiling_j=number(row, "fuel_burned_kg") * lhv,
                            seed_release_j=number(row, "seed_chemical_release_j"),
                            frozen_release_j=number(row, "frozen_chemical_release_j"),
                            chamber_wall_heat_j=number(row, "wall_heat_j"), case_work_j=number(row, "work_crankcase_j"),
                            cylinder_work_j=number(row, "work_cylinder_j"), indicated_work_j=indicated,
                            mechanical_loss_j=indicated - shaft, shaft_work_j=shaft, shaft_kw=power(row),
                            efficiency_lhv=shaft / (number(row, "fuel_supplied_kg") * lhv),
                            fresh_balance_kg=number(row, "fresh_accounting_residual_kg"),
                            cycle_mass_error_kg=number(row, "mass_error_kg"), cycle_energy_error_j=number(row, "energy_error_j")))
write("ledger.csv", ledgers)

comparison = []
for data in read(repo / "x30-measured.csv"):
    kind, rpm = data["engine"], int(data["rpm"])
    for label, config in (("escape heredado", f"X30-{kind}-PROXY-sweep"),
                          ("figura 9 aproximada", f"X30-{kind}-trazado-fig9-sweep")):
        run = next((row for row in values(config) if int(row["rpm"]) == rpm), {})
        if not run:
            continue
        measured = float(data["bank_power_kw"])
        prediction = power(run)
        comparison.append(dict(engine=kind, rpm=rpm, geometry=label, role=data["role"],
                               bank_power_kw=measured, bank_torque_nm=data["torque_derived_nm"],
                               p_shaft_kw=prediction, t_shaft_nm=number(run, "t_shaft_nm"),
                               reading_bound_kw=data["reading_bound_kw"], status=run["status"],
                               error_kw=prediction - measured if prediction is not None else None))
write("x30-comparison.csv", comparison)

reproduction = []
for name in ("LJ465Q-PROXY", "X30-Senior-PROXY", "X30-Junior-PROXY", "RSA125-repeticion"):
    historical = read(repo / "original" / (name + ".csv"))[0]
    unmodified = point("base-" + name)
    updated = point(name + "-uv") if name != "LJ465Q-PROXY" else unmodified
    rejected = runs / ("base-" + name + ".err")
    reproduction.append(dict(case=name, rpm=historical["rpm"], experimental_kw=power(historical),
                             science_unmodified_kw=power(unmodified), science_bridge_kw=power(updated),
                             bridge_difference_kw=power(updated) - power(historical) if power(updated) is not None else None,
                             unmodified_log=rejected.read_text(encoding="utf-8-sig").strip() if rejected.exists() else ""))
write("reproduction.csv", reproduction)

if (runs / "real-duct.csv").exists():
    shutil.copyfile(runs / "real-duct.csv", repo / "duct-benchmark.csv")


lj = []
for row in values("LJ465Q-sweep"):
    rpm = int(row["rpm"])
    brake = number(row, "brake_power_W")
    fuel = number(row, "net_intake_fuel_kg")
    lj.append(dict(rpm=rpm, brake_power_kw=brake / 1000, torque_nm=number(row, "brake_torque_Nm"),
                   brake_specific_fuel_g_kwh=fuel * rpm / 120 * 3.6e9 / brake,
                   thermal_efficiency=brake / (fuel * rpm / 120 * lhv),
                   nominal_power_kw=38.5 if rpm == 5200 else None, status=row["status"]))
write("lj-curve.csv", lj)
