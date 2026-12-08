"""Reproduce phase-wise TCC-III diagnostics and measured Greeves contrasts."""
import csv
from collections import defaultdict
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def write(path, header, data):
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(header)
        w.writerows(data)


def tcc():
    series = defaultdict(list)
    for r in rows(ROOT / "tcc-iii-comparacion.csv"):
        series[r["serie"]].append((float(r["coordenada"]),
                                   float(r["banco"]),
                                   None if not r["dino2"] else float(r["dino2"])))
    phases = (("admisión/intercambio", 0, 240.8),
              ("compresión", 240.8, 360),
              ("expansión", 360, 484.8),
              ("escape", 484.8, 720))
    base = series["Presión"]
    out = []
    for name, lo, hi in phases:
        pairs = [(obs, pred) for x, obs, pred in base if lo <= x < hi and pred is not None]
        e = np.array([p - o for o, p in pairs])
        out.append((name, len(e), np.sqrt(np.mean(e * e)), np.mean(e),
                    np.mean(np.abs(e)), np.max(np.abs(e))))
    write(ROOT / "tcc-fases.csv",
          ("fase", "puntos", "rmse_bar", "sesgo_bar", "mae_bar", "error_absoluto_max_bar"), out)

    # Existing unadjusted scenarios: preserve the published baseline and compare
    # each scenario's response to it, phase by phase. These are sensitivities,
    # not parameter fits or probability intervals.
    scenario_names = ("adiabático", "pared exterior", "Cd 0,60", "Cd 0,80")
    sensitivity = []
    for scenario in scenario_names:
        lookup = {x: pred for x, _, pred in series[scenario]}
        for phase, lo, hi in phases:
            delta = np.array([lookup[x] - pred for x, _, pred in base
                              if lo <= x < hi and pred is not None and lookup.get(x) is not None])
            sensitivity.append((scenario, phase, len(delta), np.sqrt(np.mean(delta ** 2)),
                                np.mean(delta), np.max(np.abs(delta))))
    write(ROOT / "tcc-sensibilidad-fases.csv",
          ("escenario_vs_base", "fase", "puntos", "rms_delta_pred_bar", "media_delta_pred_bar",
           "delta_absoluta_max_bar"), sensitivity)


def greeves():
    data = rows(ROOT / "greeves" / "prestaciones.csv")
    by = {(r["variant"], int(r["rpm"])): r for r in data}
    variants = ("Mk I", "Mk II", "Mk III")
    peaks = []
    for variant in variants:
        own = [r for r in data if r["variant"] == variant]
        peak = max(own, key=lambda r: float(r["brake_hp"]))
        peaks.append((variant, len(own), int(peak["rpm"]), float(peak["brake_hp"]),
                      float(peak["bmep_psi"]), float(peak["bsfc_lb_hp_h"])))
    common = sorted(set(rpm for variant, rpm in by if variant == "Mk I") &
                    set(rpm for variant, rpm in by if variant == "Mk II") &
                    set(rpm for variant, rpm in by if variant == "Mk III"))
    contrasts = []
    for rpm in common:
        ref = float(by["Mk I", rpm]["brake_hp"])
        values = [float(by[v, rpm]["brake_hp"]) for v in variants]
        contrasts.append((rpm, *(round(v * 0.745699872, 6) for v in values),
                          round((values[1] - ref) * 0.745699872, 6),
                          round((values[2] - ref) * 0.745699872, 6)))
    write(ROOT / "greeves-resumen-picos.csv",
          ("variante", "n", "rpm_pico_medido", "potencia_pico_hp", "bmep_pico_psi", "bsfc_pico_lb_hp_h"), peaks)
    write(ROOT / "greeves-contrastes-comunes.csv",
          ("rpm", "MkI_kW", "MkII_kW", "MkIII_kW", "MkII_menos_MkI_kW", "MkIII_menos_MkI_kW"), contrasts)


if __name__ == "__main__":
    tcc()
    greeves()
    print("Wrote tcc-fases.csv, tcc-sensibilidad-fases.csv, greeves-resumen-picos.csv and greeves-contrastes-comunes.csv")
