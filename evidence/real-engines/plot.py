from collections import defaultdict
from pathlib import Path
import csv
import math

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

root = Path(__file__).resolve().parent


def read(name):
    with (root / name).open(encoding="utf-8") as stream:
        return list(csv.DictReader(stream))


def v(x):
    return float(x) if x else math.nan


cases = read("x30-comparison.csv")
palette = {"Senior": "#0d5f83", "Junior": "#993b20"}
fig, axes = plt.subplots(1, 2, figsize=(12, 4.3), layout="constrained")
for kind, color in palette.items():
    rows = [r for r in cases if r["engine"] == kind]
    nominal = [r for r in rows if r["geometry"] == "escape heredado"]
    drawing = [r for r in rows if r["geometry"] == "figura 9 aproximada"]
    for ax, fields in zip(axes, [("bank_power_kw", "p_shaft_kw"), ("bank_torque_nm", "t_shaft_nm")]):
        observed, computed = fields
        ax.plot([int(r["rpm"]) for r in nominal], [v(r[observed]) for r in nominal],
                color=color, linewidth=2.25, label=f"{kind} · banco")
        for subset, style, name in [(nominal, "--", "escape heredado"), (drawing, ":", "figura 9")]:
            if subset:
                ax.plot([int(r["rpm"]) for r in subset], [v(r[computed]) for r in subset],
                        style, color=color, linewidth=1.8, label=f"{kind} · {name}")
        ax.set_xlabel("Régimen [RPM]")
        ax.grid(alpha=.23)
axes[0].set_ylabel("Potencia [kW]")
axes[1].set_ylabel("Par [N·m]")
fig.legend(*axes[0].get_legend_handles_labels(), ncol=3, fontsize=8, loc="outside lower center")
fig.savefig(root / "x30-curves.png", dpi=160)
plt.close(fig)

aux = defaultdict(dict)
for row in cases:
    aux[(row["geometry"], int(row["rpm"]))][row["engine"]] = row
with (root / "x30-paired.csv").open("w", encoding="utf-8", newline="") as stream:
    out = csv.writer(stream, lineterminator="\n")
    out.writerow(["geometry", "rpm", "bank_junior_drop_pct", "dino_junior_drop_pct", "senior_kw_error", "junior_kw_error"])
    for (geometry, rpm), p in sorted(aux.items()):
        a, b = p["Senior"], p["Junior"]
        bank = 100 * (1 - v(b["bank_power_kw"]) / v(a["bank_power_kw"]))
        model = 100 * (1 - v(b["p_shaft_kw"]) / v(a["p_shaft_kw"]))
        out.writerow([geometry, rpm, f"{bank:.3f}", f"{model:.3f}" if math.isfinite(model) else "",
                      a["error_kw"], b["error_kw"]])


lj = read("lj-curve.csv")
fig, axes = plt.subplots(1, 3, figsize=(12, 3.5), layout="constrained")
for ax, (field, label) in zip(axes, [("brake_power_kw", "Potencia [kW]"),
                                    ("torque_nm", "Par [N·m]"),
                                    ("brake_specific_fuel_g_kwh", "BSFC [g/kWh]")]):
    ax.plot([int(r["rpm"]) for r in lj], [v(r[field]) for r in lj], "o-", color="#0d5f83",
            markersize=3, label="Dino2")
    ax.set(xlabel="Régimen [RPM]", ylabel=label)
    ax.grid(alpha=.23)
axes[0].scatter([5200], [38.5], marker="D", color="#993b20", zorder=3, label="Nominal publicado")
axes[0].legend(loc="best", fontsize=8)
fig.savefig(root / "lj-curves.png", dpi=160)
plt.close(fig)
