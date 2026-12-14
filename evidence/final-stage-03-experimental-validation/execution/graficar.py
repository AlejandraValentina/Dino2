"""Dibuja el contraste de las curvas a partir de las tablas de la campaña A."""
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

from ejecutar import HERE, read_csv


def xy(rows, x, y):
    pairs = sorted((float(r[x]), float(r[y])) for r in rows if r[y])
    return tuple(zip(*pairs))


def main():
    curves = HERE / "curvas"
    plots = HERE / "comparaciones.png"
    x30 = read_csv(curves / "x30-potencia.csv")
    differential = read_csv(curves / "x30-diferencial.csv")
    cart = read_csv(curves / "cartwright-comparacion.csv")
    tcc = read_csv(curves / "tcc-iii-comparacion.csv")
    fig, axes = plt.subplots(3, 2, figsize=(12, 10), constrained_layout=True)
    bank = "#222831"
    colors = {"senior": "#03639a", "junior": "#ae591d"}
    ax = axes[0, 0]
    for label, color in colors.items():
        points = [r for r in x30 if r["engine"] == label]
        ax.plot(*xy(points, "rpm", "observed_kw"), color=color, linestyle="--", alpha=.8,
                label=f"{label.capitalize()} banco")
        ax.plot(*xy(points, "rpm", "simulated_kw"), color=color, marker=".", label=f"{label.capitalize()} Dino2")
    ax.set(title="IAME X30", xlabel="Régimen [RPM]", ylabel="Potencia al eje [kW]")
    ax = axes[0, 1]
    rpm, power = xy(differential, "rpm", "observed_kw")
    ax.plot(rpm, power, linestyle="--", color=bank, label="Banco")
    ax.fill_between(rpm, [p - .4 for p in power], [p + .4 for p in power], color=bank, alpha=.14, label="Lectura ±0,4 kW")
    ax.plot(*xy(differential, "rpm", "simulated_kw"), color=colors["senior"], marker=".", label="Dino2")
    ax.axhline(0, color="#777777", linewidth=.6)
    ax.set(title="X30 Senior − Junior", xlabel="Régimen [RPM]", ylabel="Diferencia [kW]")
    for ax, channel, selected_phase, title, unit in (
        (axes[1, 0], "cilindro", "compresion", "Cartwright · compresión", "bar"),
        (axes[1, 1], "cilindro", "expansion_fig533", "Cartwright · expansión", "bar"),
        (axes[2, 0], "escape_100mm", None, "Cartwright · escape a 100 mm", "p/pₐₜₘ"),
    ):
        sample = [r for r in cart if r["channel"] == channel and (selected_phase is None or r["phase"] == selected_phase)]
        for i, case in enumerate(("cartwright-c-24", "cartwright-d-24-plateau")):
            points = [r for r in sample if r["id"] == case]
            x, y = xy(points, "angle_deg", "simulated")
            if i == 0:
                ordered = sorted(points, key=lambda r: float(r["angle_deg"]))
                ax.errorbar(x, [float(r["observed"]) for r in ordered],
                            yerr=[float(r["sigma_lectura"]) for r in ordered],
                            marker="o", markersize=3, color=bank, linestyle="none", label="Banco común")
            ax.plot(x, y, marker=".", color=list(colors.values())[i],
                    label=("C escalar", "D plateau")[i])
        ax.set(title=title, xlabel="Ángulo desde PMS [°]", ylabel=f"Presión [{unit}]")
    ax = axes[2, 1]
    ax.plot(*xy(tcc, "angle_deg", "observed"), color=bank, linestyle="--", label="Banco")
    ax.plot(*xy(tcc, "angle_deg", "simulated"), color=colors["senior"], label="Dino2")
    ax.set(title="TCC-III · 800 RPM en arrastre", xlabel="Ángulo desde PMS de escape [°]", ylabel="Presión [bar]")
    for ax in axes.flat:
        ax.grid(alpha=.22)
        ax.legend(loc="best", fontsize=8)
    fig.savefig(plots, dpi=160)


if __name__ == "__main__":
    main()
