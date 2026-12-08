import csv
from pathlib import Path

import matplotlib.pyplot as plt

root = Path(__file__).resolve().parent
speed = root / "speed-sweep"
geometry = root / "geometry"
plots = root / "plots"
plots.mkdir(exist_ok=True)

plt.rcParams.update({"font.size": 9, "axes.grid": True, "grid.alpha": 0.25})

fig, axes = plt.subplots(2, 1, figsize=(8.4, 7.0), sharex=True, constrained_layout=True)
for length, color in [(40, "#1769aa"), (45, "#e67e22"), (100, "#388e3c")]:
    rows = {}
    for file in speed.glob(f"L{length}mm-*-rpm.csv"):
        with file.open(newline="", encoding="utf-8-sig") as f:
            row = next(csv.DictReader(line for line in f if not line.startswith("#")))
        rows[int(row["rpm"])] = row
    for file in speed.glob(f"L{length}mm-*.csv"):
        if "-trace" in file.stem or "-pressure" in file.stem:
            continue
        with file.open(newline="", encoding="utf-8-sig") as f:
            row = next(csv.DictReader(line for line in f if not line.startswith("#")))
        rows[int(row["rpm"])] = row
    points = sorted(rows.items())
    rpm = [x for x, _ in points]
    power = [float(row["p_shaft_w"]) / 1000 for _, row in points]
    torque = [float(row["t_shaft_nm"]) for _, row in points]
    axes[0].plot(rpm, power, marker="o", ms=3.5, label=f"L transfer = {length} mm", color=color)
    axes[1].plot(rpm, torque, marker="o", ms=3.5, label=f"L transfer = {length} mm", color=color)
axes[0].axhline(45 * 0.73549875, color="black", linestyle="--", linewidth=1, label="45 CV / cilindro")
axes[0].set_ylabel("Potencia al eje (kW)")
axes[1].set_ylabel("Par al eje (N·m)")
axes[1].set_xlabel("Régimen (rpm)")
axes[0].legend(ncol=2, fontsize=8)
axes[1].legend(fontsize=8)
fig.suptitle("V4 2T — sensibilidad simulada a longitud de transfer")
fig.savefig(plots / "potencia-par-rpm.png", dpi=180)
plt.close(fig)

fig, ax = plt.subplots(figsize=(8.4, 4.8), constrained_layout=True)
for length, color in [(40, "#1769aa"), (45, "#e67e22"), (100, "#388e3c")]:
    file = speed / f"L{length}mm-14000rpm-pressure.csv"
    with file.open(newline="", encoding="utf-8-sig") as f:
        rows = list(csv.DictReader(line for line in f if not line.startswith("#")))
    distances = sorted({float(row["distance_from_exhaust_port_m"]) for row in rows})
    chosen = [min(distances, key=lambda d: abs(d - target)) for target in (0.01, 0.20, 0.45, 0.70, 0.89)]
    for i, distance in enumerate(chosen):
        pts = [(float(r["angle_from_tdc_deg"]), float(r["pressure_pa"]) / 1e5)
               for r in rows if abs(float(r["distance_from_exhaust_port_m"]) - distance) < 1e-8]
        pts.sort()
        if length == 45:
            ax.plot([p[0] for p in pts], [p[1] for p in pts], color=plt.cm.plasma(i / 4), label=f"x={distance:.2f} m")
ax.set_xlabel("Ángulo desde PMS de referencia (°)")
ax.set_ylabel("Presión simulada (bar)")
ax.set_title("Traza angular simulada del escape, transfer 45 mm, 14 000 rpm")
ax.legend(title="Distancia desde lumbrera", ncol=2, fontsize=8)
fig.savefig(plots / "presion-escape-angular-45mm-14000rpm.png", dpi=180)
plt.close(fig)

greeves = root / "greeves" / "prestaciones.csv"
with greeves.open(newline="", encoding="utf-8-sig") as f:
    measurements = list(csv.DictReader(f))
fig, axes = plt.subplots(2, 1, figsize=(8.4, 7.0), sharex=True, constrained_layout=True)
for variant, color, marker in [("Mk I", "#1769aa", "o"), ("Mk II", "#e67e22", "s"), ("Mk III", "#388e3c", "^")]:
    subset = sorted((r for r in measurements if r["variant"] == variant), key=lambda r: int(r["rpm"]))
    rpm = [int(r["rpm"]) for r in subset]
    hp = [float(r["brake_hp"]) for r in subset]
    psi = [float(r["bmep_psi"]) for r in subset]
    axes[0].plot(rpm, hp, marker=marker, ms=4, label=variant, color=color)
    axes[1].plot(rpm, psi, marker=marker, ms=4, label=variant, color=color)
axes[0].set_ylabel("Potencia al freno (hp, tabla publicada)")
axes[1].set_ylabel("BMEP (psi, tabla publicada)")
axes[1].set_xlabel("Régimen (rpm)")
axes[0].legend()
axes[1].legend()
fig.suptitle("Greeves 380 — resultados experimentales transcritos de tablas de Cahoon")
fig.savefig(plots / "greeves380-experimental-variants.png", dpi=180)
plt.close(fig)

print(f"plots={plots}")
