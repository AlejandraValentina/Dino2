"""Audit the historical manifest and produce tables and figures from the new runs."""
import argparse
import csv
import itertools
import json
import math
from collections import Counter
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

from run import cases, HERE

LHV = 44_650_141.2311
FACTORS = ("diffuser", "transfer_cd", "case_volume", "intake_length", "extraction",
           "burn_duration", "wall_transfer", "friction")
ENGINES = ("Senior", "Junior")
RPMS = range(6500, 16001, 500)


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(line for line in stream if not line.startswith("#")))


def write(path, rows):
    fields = list(dict.fromkeys(key for row in rows for key in row))
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fields, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)


def val(row, key):
    raw = row.get(key)
    return float(raw) if raw not in ("", None) else math.nan


def wave_metrics(out, name, rpm, case):
    trace = read(out / f"{name}-trace.{rpm}.csv")
    angle, pressure, fresh, temperature, sound = (
        np.array([val(row, field) for row in trace]) for field in
        ("angle_from_tdc_deg", "exhaust_face_pressure_pa", "fresh_exhaust_out_kg_s",
         "exhaust_first_cell_t_k", "exhaust_first_cell_sound_speed_m_s"))
    geometry = case["geometry"]
    radius, rod = geometry["strokeM"] / 2, geometry["rodLengthM"]

    def opening(roof):
        center = rod + radius - roof
        return math.degrees(math.acos((center**2 + radius**2 - rod**2) / (2 * center * radius)))

    close = 360 - opening(case["exhaust"]["roofM"])
    # RSA branches have independent phasing. The aggregate transfer roof defines
    # the reported geometric window consistently with the X30.
    transfer_open = opening(case["transfer"]["roofM"])
    ambient = case["tail"]["pressurePa"]
    window = np.flatnonzero((angle >= transfer_open) & (angle <= 360 - transfer_open))
    before_close = np.flatnonzero(angle < close)[-1]
    trough = window[np.argmin(pressure[window])]
    end = np.arange(trough, before_close + 1)
    crest = end[np.argmax(pressure[end])]
    crossings = end[:-1][(pressure[end[:-1]] < ambient) & (pressure[end[1:]] >= ambient)]
    rise = math.nan
    if len(crossings):
        i = crossings[0]
        rise = angle[i] + (ambient - pressure[i]) * (angle[i+1] - angle[i]) / (pressure[i+1] - pressure[i])
    return dict(case=name, rpm=rpm, trough_deg=angle[trough], scavenging_depression_kpa=(ambient-pressure[trough])/1000,
                crest_deg=angle[crest], crest_over_reservoir_kpa=(pressure[crest]-ambient)/1000,
                crest_minus_trough_kpa=(pressure[crest]-pressure[trough])/1000, above_ambient_crossing_deg=rise,
                evc_deg=close, last_open_angle_deg=angle[before_close], last_open_pressure_kpa=pressure[before_close]/1000,
                returned_fresh_mg=np.trapezoid(np.maximum(0, -fresh), angle)/(6*rpm)*1e6,
                temperature_at_crest_k=temperature[crest], sound_speed_at_crest_m_s=sound[crest])


def factorial(data, destination):
    design = np.array([(a,b,c,d,a*b*c,a*b*d,a*c*d,b*c*d)
                       for a,b,c,d in itertools.product((-1,1), repeat=4)])
    response_fields = ("p_shaft_w", "work_cylinder_j", "fresh_trapped_kg", "cycle_frozen_release_j",
                       "wall_heat_j", "peak_p_pa", "bsfc_g_kwh")
    rows, design_rows, ident = [], [], {}
    for engine in ENGINES:
        sample = [data[f"X30-{engine}-factor-{i:02}"] for i in range(16)]
        mask = np.array([row["status"] == "periodic" for row in sample])
        for index, (settings, row) in enumerate(zip(design, sample)):
            design_rows.append(dict(engine=engine, row=index, status=row["status"],
                                    power_w=val(row,"p_shaft_w"), **dict(zip(FACTORS, settings))))
        protected = np.c_[np.ones(mask.sum()), design[mask]]
        power = np.array([val(row, "p_shaft_w") for row in sample])[mask]
        if np.linalg.matrix_rank(protected) < 9:
            ident[engine] = {"admissible": int(mask.sum()), "rank": int(np.linalg.matrix_rank(protected))}
            continue
        block = []
        for response in response_fields:
            output = np.array([val(row, response) for row in sample])[mask]
            coef = np.linalg.lstsq(protected, output, rcond=None)[0][1:]
            block.append(coef / np.std(output))
            for name, effect in zip(FACTORS, 2 * coef):
                rows.append(dict(engine=engine, response=response, term=name, low_to_high=effect,
                                 admissible=int(mask.sum()), estimator="orthogonal" if mask.all() else "main-effects-only"))
        if mask.all():
            aliases = {}
            for i,j in itertools.combinations(range(8), 2):
                column = design[:,i] * design[:,j]
                key = tuple(column)
                aliases.setdefault(key, []).append(f"{FACTORS[i]}:{FACTORS[j]}")
            for code, terms in aliases.items():
                rows.append(dict(engine=engine, response="p_shaft_w", term=" = ".join(terms),
                                 low_to_high=2*np.dot(code,power)/16, admissible=16, estimator="aliased-interaction"))
        ident[engine] = dict(admissible=int(mask.sum()), power_only_rank=1,
                             normalized_multioutput_singular_values=np.linalg.svd(block, compute_uv=False).tolist())
    write(destination / "factorial-design.csv", design_rows)
    if rows:
        write(destination / "factorial.csv", rows)
    return ident


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    out, dest = args.runs, args.output
    dest.mkdir(parents=True, exist_ok=True)
    historic = read(HERE.parent / "matrix.csv")
    assert len(historic) == 142
    write(dest / "audit-142.csv", [
        {**row, "review": "domain_boundary" if row["status"] == "OutsideDomain"
         else "periodic_conservation_and_power", "abs_energy_error_j": abs(val(row, "energy_error_j")),
         "abs_mass_error_kg": abs(val(row, "mass_error_kg"))} for row in historic])
    hist = {(row["config"], int(row["rpm"])): row for row in historic}
    data, waves, balances, errors, scavenging = {}, [], [], [], []
    for name, config, has_wave, four_stroke in cases():
        table = read(out / f"{name}.csv")
        if four_stroke:
            historical_lj = {int(row["rpm"]): row for row in read(HERE.parent / "lj-curve.csv")}
            for row in table:
                rpm = int(row["rpm"])
                brake = val(row, "brake_power_W")
                old = historical_lj[rpm]
                assert row["status"] == old["status"], rpm
                assert abs(brake/1000 - val(old, "brake_power_kw")) < 1e-9, rpm
                fuel_rate = val(row, "net_intake_fuel_kg") * rpm / 120
                row["bsfc_g_kwh"] = fuel_rate * 3.6e9 / brake
                row["brake_thermal_efficiency"] = brake / (fuel_rate * LHV)
            assert len(table) == len(historical_lj)
            write(dest / "lj465q-curve.csv", table)
            continue
        assert len(table) == 1, name
        row = data[name] = table[0]
        rpm = int(row["rpm"])
        if row["status"] != "periodic":
            errors.append(dict(case=name, rpm=rpm, status=row["status"], diagnostic=row["diagnostic"]))
            continue
        if has_wave:
            waves.append(wave_metrics(out, name, rpm, config["project"]["current"]))
        losses = sum(val(row, "mechanical_" + label + "_j") for label in ("constant", "pressure", "linear", "quadratic"))
        shaft = val(row, "p_shaft_w") * 60/rpm
        indicated = val(row, "pi_w") * 60/rpm
        released = val(row, "cycle_frozen_release_j")
        assert abs(val(row, "sensible_closure_j") - val(row, "energy_error_j")) < 1e-8, name
        assert abs(indicated-shaft-losses) < 1e-8, name
        assert abs(val(row, "fuel_admitted_kg") - val(row, "fuel_intake_returned_kg") -
                   val(row, "fuel_supplied_kg")) < 1e-13, name
        assert abs(val(row, "intake_chemical_net_j") - val(row, "tail_chemical_net_j") -
                   val(row, "chemical_inventory_change_j") - released) < 1e-8, name
        c = config["project"]["current"]
        burn = c["combustion"]
        soc = -burn["advanceDeg"] + 6*rpm*burn["delayS"]
        duration = burn.get("durationDeg") or 6*rpm*burn["durationS"]
        phases = {}
        for pct in (10,50,90):
            fraction = (-math.log1p(-pct/100*(1-math.exp(-6.908)))/6.908)**(1/(burn["wiebeExponent"]+1))
            phases[f"prescribed_ca{pct}_deg"] = soc + duration*fraction
        trapped = val(row, "fresh_trapped_kg")
        inventory = trapped + val(row, "residual_kg")
        net_supply = val(row,"fresh_delivered_kg") - val(row,"fresh_transfer_return_kg") + val(row,"fresh_exhaust_return_kg")
        ratio = net_supply / inventory
        if has_wave:
            scavenging.append(dict(case=name, rpm=rpm, mass_ratio=ratio,
                                  fresh_fraction=trapped/inventory, trapping_per_net_feed=trapped/net_supply,
                                  perfect_mixing_fresh_fraction=-math.expm1(-ratio),
                                  displacement_fresh_fraction=min(ratio,1)))
        balances.append(dict(case=name, indicated_j=indicated, shaft_j=shaft, mechanical_j=losses,
                             no_friction_ideal_kw=indicated*rpm/60000,
                             ignition_fuel_lhv_j=val(row, "fuel_at_ignition_kg")*LHV,
                             indicated_per_frozen_release=indicated/released, **phases, **row))

    write(dest / "balances.csv", balances)
    write(dest / "outside-domain.csv", errors)
    write(dest / "waves.csv", waves)
    write(dest / "scavenging.csv", scavenging)
    bank = {(row["engine"], int(row["rpm"])): row for row in read(HERE.parent / "x30-measured.csv")}
    curves, paired, metrics = [], [], {}
    for engine in ENGINES:
        for variant in ("base", "walls"):
            for rpm in RPMS:
                row = data[f"X30-{engine}-{variant}-{rpm}"]
                old = hist[f"X30-{engine}-trazado-fig9-sweep", rpm]
                measured = bank[engine,rpm]
                bank_kw = val(measured, "bank_power_kw")
                kw = val(row, "p_shaft_w")/1000
                old_kw = val(old, "power_kw")
                if variant == "base":
                    assert row["status"] == old["status"], (engine, rpm, row["status"], old["status"])
                    if row["status"] == "periodic":
                        assert abs(kw-old_kw) < 1e-9, (engine, rpm, kw, old_kw)
                curves.append(dict(engine=engine, rpm=rpm, variant=variant, status=row["status"],
                                   bank_kw=bank_kw, bank_torque_nm=val(measured, "torque_derived_nm"),
                                   reading_bound_kw=val(measured, "reading_bound_kw"), historical_kw=old_kw,
                                   dino_kw=kw, error_kw=kw-bank_kw,
                                   error_torque_nm=val(row,"t_shaft_nm")-val(measured,"torque_derived_nm"),
                                   bsfc_g_kwh=val(row,"bsfc_g_kwh"), missing_work_j=(bank_kw-kw)*60000/rpm))
            subset = [r for r in curves if r["engine"] == engine and r["variant"] == variant]
            matched = [r for r in subset if r["status"] == "periodic" and
                       data[f"X30-{engine}-base-{r['rpm']}"]["status"] == "periodic" and
                       data[f"X30-{engine}-walls-{r['rpm']}"]["status"] == "periodic"]
            metrics[f"{engine}-{variant}"] = dict(periodic=sum(r["status"] == "periodic" for r in subset),
                 common=len(matched), power_rmse_kw=math.sqrt(np.mean([r["error_kw"]**2 for r in matched])),
                 torque_rmse_nm=math.sqrt(np.mean([r["error_torque_nm"]**2 for r in matched])),
                 shape_correlation=np.corrcoef([r["dino_kw"] for r in matched], [r["bank_kw"] for r in matched])[0,1],
                 simulated_peak_rpm=max((r for r in subset if r["status"] == "periodic"), key=lambda r:r["dino_kw"])["rpm"],
                 bank_peak_rpm=max(subset, key=lambda r:r["bank_kw"])["rpm"])
    write(dest / "curves.csv", curves)
    for rpm in RPMS:
        senior, junior = (data[f"X30-{engine}-base-{rpm}"] for engine in ENGINES)
        sb, jb = (val(bank[engine,rpm], "bank_power_kw") for engine in ENGINES)
        sp, jp = (val(row, "p_shaft_w")/1000 for row in (senior, junior))
        sw, jw = (val(data[f"X30-{engine}-walls-{rpm}"], "p_shaft_w")/1000 for engine in ENGINES)
        fs, fj = (val(row, "fuel_at_ignition_kg") * LHV for row in (senior, junior))
        ws, wj = (power*60000/rpm for power in (sp,jp))
        es, ej = ws/fs, wj/fj
        paired.append(dict(rpm=rpm, bank_penalty_kw=sb-jb, simulated_penalty_kw=sp-jp, walls_penalty_kw=sw-jw,
                     senior_deficit_j=(sb-sp)*60000/rpm, junior_deficit_j=(jb-jp)*60000/rpm,
                     paired_deficit_difference_j=((sb-jb)-(sp-jp))*60000/rpm,
                     shaft_delta_due_to_ignition_fuel_j=(fs-fj)*(es+ej)/2,
                     shaft_delta_due_to_thermal_mechanical_yield_j=(es-ej)*(fs+fj)/2))
    write(dest / "paired.csv", paired)
    valid_pairs = [r for r in paired if math.isfinite(r["simulated_penalty_kw"])]
    stats = dict(historical_status=Counter(row["status"] for row in historic), metrics=metrics,
                 paired_penalty_rmse_kw=math.sqrt(np.mean([(r["simulated_penalty_kw"]-r["bank_penalty_kw"])**2
                                                           for r in valid_pairs])),
                 paired_walls_penalty_rmse_kw=math.sqrt(np.mean([(r["walls_penalty_kw"]-r["bank_penalty_kw"])**2
                                                                for r in valid_pairs if math.isfinite(r["walls_penalty_kw"])])),
                 paired_coverage=len(valid_pairs),
                 max_sensible_closure_j=max(abs(val(row, "sensible_closure_j")) for row in balances),
                 max_mass_closure_kg=max(abs(val(row, "mass_error_kg")) for row in balances),
                 factorial=factorial(data, dest))
    (dest/"summary.json").write_text(json.dumps(stats, indent=2), encoding="utf-8")
    figures(out, dest, curves, paired, data, scavenging)


def figures(out, dest, curves, paired, data, scavenging):
    fig, axes = plt.subplots(1, 3, figsize=(13,4), layout="constrained")
    for ax, engine in zip(axes[:2], ENGINES):
        subset = [r for r in curves if r["engine"] == engine and r["variant"] == "base"]
        rpm = [r["rpm"] for r in subset]
        ax.plot(rpm, [r["bank_kw"] for r in subset], c="#101828", label="Banco")
        ax.fill_between(rpm, [r["bank_kw"]-r["reading_bound_kw"] for r in subset],
                        [r["bank_kw"]+r["reading_bound_kw"] for r in subset], alpha=.16, color="#101828")
        for variant, legend, line in (("base", "Dino2 de referencia", "-"), ("walls", "Paredes por superficie", "--")):
            ax.plot(rpm, [r["dino_kw"] for r in curves if r["engine"] == engine and r["variant"] == variant],
                    line, label=legend)
        ax.set(title=f"X30 {engine}", xlabel="RPM", ylabel="Potencia al eje (kW)")
        ax.legend(fontsize=8)
    for engine in ENGINES:
        axes[2].plot([r["rpm"] for r in paired], [r[f"{engine.lower()}_deficit_j"] for r in paired], label=engine)
    axes[2].set(title="Déficit frente al banco", xlabel="RPM", ylabel="Trabajo faltante (J/ciclo)")
    axes[2].legend()
    fig.savefig(dest/"x30-curves.png",dpi=160)
    plt.close(fig)

    fig, axes = plt.subplots(1,2,figsize=(11,4.5),layout="constrained")
    energy_fields = ("cycle_frozen_release_j", "tail_sensible_net_j", "wall_heat_j",
                     "work_cylinder_j", "work_crankcase_j")
    labels = ("Liberación neta", "Entalpía\nsensible al exterior", "Calor de cámara",
              "Trabajo cilindro", "Trabajo cárter", "Fricción", "Trabajo al eje")
    for ax, engine in zip(axes, ENGINES):
        row = data[f"X30-{engine}-base-11500"]
        values = [val(row,k) for k in energy_fields]
        values += [(val(row,"pi_w")-val(row,"p_shaft_w"))*60/11500, val(row,"p_shaft_w")*60/11500]
        ax.barh(labels, values, color=["#0c6a79"]+["#a85636"]*2+["#0c6a79"]*2+["#a85636","#0c6a79"])
        ax.invert_yaxis()
        ax.set(title=f"X30 {engine} · 11.500 RPM", xlabel="J por ciclo")
    fig.savefig(dest/"energy.png",dpi=160)
    plt.close(fig)

    fig, ax = plt.subplots(figsize=(8,5),layout="constrained")
    ratio = np.linspace(.05, max(row["mass_ratio"] for row in scavenging) * 1.05, 100)
    ax.plot(ratio,np.minimum(ratio,1),label="Desplazamiento perfecto")
    ax.plot(ratio,-np.expm1(-ratio),"--",label="Mezcla perfecta isotérmica")
    groups = (("X30-Senior-base", "Senior"), ("X30-Junior-base", "Junior"), ("RSA125", "Aprilia"))
    for prefix, label in groups:
        group = [row for row in scavenging if row["case"].startswith(prefix)]
        ax.scatter([row["mass_ratio"] for row in group], [row["fresh_fraction"] for row in group],
                   s=20, label=label)
    ax.set(xlabel="Masa fresca neta alimentada / masa al cierre", ylabel="Fracción fresca retenida")
    ax.legend()
    fig.savefig(dest/"scavenging.png",dpi=160)
    plt.close(fig)

    figure, axes = plt.subplots(2,2,figsize=(11,7),layout="constrained")
    names = ("X30-Senior-base-8000", "X30-Junior-base-8000", "X30-Junior-base-11500", "RSA125-ramales-jet")
    titles = ("X30 Senior · 8.000 RPM", "X30 Junior · 8.000 RPM",
              "X30 Junior · 11.500 RPM", "Aprilia con chorro · 13.000 RPM")
    maps = [read(out/f"{name}-map.csv") for name in names]
    pressures = [val(row, "pressure_pa")/1e5 for rows in maps for row in rows]
    for ax, title, rows in zip(axes.flat,titles,maps):
        angles = np.array(list(dict.fromkeys(val(r,"angle_from_tdc_deg") for r in rows)))
        positions = np.array(list(dict.fromkeys(val(r,"distance_from_exhaust_port_m") for r in rows)))
        pressure = np.array([val(r,"pressure_pa") for r in rows]).reshape(len(angles),len(positions))
        image = ax.pcolormesh(angles, positions, pressure.T/1e5, shading="auto", cmap="viridis",
                              vmin=min(pressures), vmax=max(pressures))
        ax.set(title=title, xlabel="Grados desde PMS", ylabel="Distancia desde lumbrera (m)")
    figure.colorbar(image,ax=axes,label="Presión absoluta (bar)")
    figure.savefig(dest/"waves.png",dpi=160)
    plt.close(figure)


if __name__ == "__main__":
    main()
