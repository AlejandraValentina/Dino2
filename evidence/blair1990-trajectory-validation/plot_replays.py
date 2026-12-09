#!/usr/bin/env python3
"""Render archived X30 reference and standalone Blair-bank replay curves."""
import csv
from pathlib import Path
import matplotlib.pyplot as plt

HERE = Path(__file__).resolve().parent
RPMS = (8500, 11500, 13500)
PROFILES = (("SCRE", "#1677b8"), ("YAM6", "#d97916"))

def rows(path):
    with path.open(newline="", encoding="utf-8-sig") as f:
        return list(csv.DictReader(f))

def curve(rpm, profile, refinement=4):
    return rows(HERE / f"replay-{rpm}-{profile}-ref{refinement}.csv")

plt.rcParams.update({"font.size": 9, "axes.grid": True, "grid.alpha": .25})
fig, axes = plt.subplots(3, 2, figsize=(12, 10), constrained_layout=True)
for row, rpm in enumerate(RPMS):
    ref = rows(HERE / f"x30-senior-{rpm}-replay-input.csv")
    ref = [x for x in ref if float(x["angle_from_tdc_deg"]) <= 268 and
           float(x["angle_from_tdc_deg"]) >= float(next(y["angle_from_tdc_deg"] for y in ref if float(y["transfer_kg_s"]) > 0))]
    axp, axt = axes[row]
    axp.plot([float(x["angle_from_tdc_deg"]) for x in ref],
             [float(x["p_cylinder_pa"])/1000 for x in ref], color="black", lw=1.5, label="Referencia histórica")
    axt.plot([float(x["angle_from_tdc_deg"]) for x in ref],
             [float(x["t_cylinder_k"]) for x in ref], color="black", lw=1.5, label="Referencia histórica")
    for name, color in PROFILES:
        for level, alpha, linestyle in ((1, .22, ":"), (2, .40, "--"), (4, .9, "-")):
            data = curve(rpm, name, level)
            axp.plot([float(x["angle_deg"]) for x in data],
                     [float(x["pressure_pa"])/1000 for x in data], color=color, alpha=alpha,
                     linestyle=linestyle, lw=1.15, label=f"{name} ref. {level}" if row == 0 else None)
            if level == 4:
                axt.plot([float(x["angle_deg"]) for x in data],
                         [float(x["temperature_energy_equivalent_k"]) for x in data], color=color, lw=1.25,
                         label=name if row == 0 else None)
    axp.axvline(180.2156, color="gray", ls="--", lw=.8)
    axt.axvline(180.2156, color="gray", ls="--", lw=.8)
    axp.set_title(f"X30 Senior {rpm:,} rpm — presión")
    axt.set_title(f"X30 Senior {rpm:,} rpm — temperatura equivalente por energía")
    axp.set_ylabel("kPa abs")
    axt.set_ylabel("K")
    axp.set_xlabel("ángulo de cigüeñal desde PMS (°)")
    axt.set_xlabel("ángulo de cigüeñal desde PMS (°)")
    axp.legend(loc="best", fontsize=7)
    axt.legend(loc="best", fontsize=7)
fig.suptitle("Replay standalone con caudales y volumen históricos; estados del banco emergentes", fontsize=13)
fig.savefig(HERE / "pressure-temperature-comparison.png", dpi=170)
fig.savefig(HERE / "pressure-temperature-comparison.svg")
plt.close(fig)

fig, axes = plt.subplots(3, 2, figsize=(12, 10), constrained_layout=True)
for row, rpm in enumerate(RPMS):
    for name, color in PROFILES:
        data = curve(rpm, name, 4)
        angle = [float(x["angle_deg"]) for x in data]
        axes[row, 0].plot(angle, [1000*float(x["fresh_tracer_kg"]) for x in data], color=color, label=name)
        axes[row, 0].plot(angle, [1000*float(x["residual_mass_kg"]) for x in data], color=color, ls="--")
        axes[row, 1].plot(angle, [float(x["sr"]) for x in data], color=color, label=f"{name} SR")
        axes[row, 1].plot(angle, [1000*float(x["bypass_realized_cumulative_kg"]) for x in data], color=color,
                          ls="--", label=f"{name} bypass ×1000")
    axes[row, 0].set_title(f"{rpm:,} rpm — trazador fresco / masa residual")
    axes[row, 1].set_title(f"{rpm:,} rpm — progreso SR / bypass acumulado ×1000")
    axes[row, 0].set_ylabel("mg")
    axes[row, 1].set_ylabel("SR / mg")
    for ax in axes[row]:
        ax.set_xlabel("ángulo desde PMS (°)")
        ax.axvline(180.2156, color="gray", ls="--", lw=.8)
        ax.legend(loc="best", fontsize=7)
fig.suptitle("Inventarios y mecanismos del banco (refinamiento 4)", fontsize=13)
fig.savefig(HERE / "inventory-mechanism-curves.png", dpi=170)
fig.savefig(HERE / "inventory-mechanism-curves.svg")
plt.close(fig)
