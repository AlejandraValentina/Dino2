#!/usr/bin/env python3
"""Regenerate standalone 1.8/1.9 comparison figures with matplotlib."""
import csv
from pathlib import Path

import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parent


def rows(name):
    with (ROOT / name).open(newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def plot_tcc():
    data = rows("tcc-iii-comparison.csv")
    angle = [float(r["crank_angle_deg"]) for r in data]
    observed = [float(r["observed_pressure_bar"]) for r in data]
    old = [float(r["predicted_1_8_bar"]) for r in data]
    new = [float(r["predicted_1_9_bar"]) for r in data]
    fig, ax = plt.subplots(figsize=(11, 5.8), constrained_layout=True)
    ax.plot(angle, observed, color="#222222", linewidth=1.25, label="Experimental source trace")
    ax.plot(angle, old, color="#2878b5", linewidth=1.0, label="Dino2 1.8")
    ax.plot(angle, new, color="#d9534f", linewidth=0.8, linestyle="--", label="Dino2 1.9")
    ax.set(xlabel="Crank angle [deg]", ylabel="Absolute cylinder pressure [bar]",
           title="TCC-III motored pressure · identical 1.8/1.9 trace")
    ax.grid(True, alpha=.25)
    ax.legend()
    fig.savefig(ROOT / "tcc-iii-1.8-vs-1.9.png", dpi=160)
    plt.close(fig)


def plot_x30():
    data = rows("x30-comparison.csv")
    fig, axes = plt.subplots(1, 2, figsize=(12, 5.4), sharey=True, constrained_layout=True)
    for ax, series in zip(axes, ("Senior", "Junior")):
        selected = [r for r in data if r["series"] == series]
        valid = [r for r in selected if r["predicted_1_8_kw"] and r["predicted_1_9_kw"]]
        rpm = [float(r["rpm"]) for r in valid]
        observed = [float(r["observed_kw"]) for r in valid]
        old = [float(r["predicted_1_8_kw"]) for r in valid]
        new = [float(r["predicted_1_9_kw"]) for r in valid]
        ax.plot(rpm, observed, "ko-", linewidth=1, markersize=3, label="Digitized reference")
        ax.plot(rpm, old, color="#2878b5", marker="o", linewidth=1, markersize=3, label="Dino2 1.8")
        ax.plot(rpm, new, color="#d9534f", marker="x", linestyle="--", linewidth=1, markersize=3, label="Dino2 1.9")
        rejected = [r for r in selected if r["predicted_1_9_kw"] == "" and series == "Junior"]
        for r in rejected:
            ax.axvline(float(r["rpm"]), color="#8a5a9e", alpha=.18, linewidth=5)
        ax.set(title=f"X30 {series}", xlabel="Engine speed [rpm]")
        ax.grid(True, alpha=.25)
    axes[0].set_ylabel("Brake power [kW]")
    axes[0].legend(fontsize=8)
    fig.suptitle("X30 · the AFR fix is outside the 2T solver")
    fig.savefig(ROOT / "x30-1.8-vs-1.9.png", dpi=160)
    plt.close(fig)


def plot_4t():
    data = rows("four-stroke-3000rpm-comparison.csv")
    labels = {
        "indicated_work_j": "Indicated work [J]",
        "brake_power_w": "Brake power [W]",
        "volumetric_efficiency": "Volumetric efficiency [-]",
        "fuel_mass_kg": "Fuel mass [kg]",
    }
    old = [float(r["version_1_8"]) for r in data]
    new = [float(r["version_1_9"]) for r in data]
    fig, axes = plt.subplots(1, len(data), figsize=(12, 4.8), constrained_layout=True)
    for ax, row, before, after in zip(axes, data, old, new):
        ax.bar(["1.8", "1.9"], [before, after], color=["#2878b5", "#d9534f"])
        ax.set_title(labels[row["metric"]])
        ax.grid(axis="y", alpha=.25)
        for i, value in enumerate((before, after)):
            ax.text(i, value, f"{value:.5g}", ha="center", va="bottom", fontsize=8)
    fig.suptitle("4T pseudo-air example · corrected fuel mass from trapped air / AFR")
    fig.savefig(ROOT / "four-stroke-3000rpm-1.8-vs-1.9.png", dpi=160)
    plt.close(fig)


if __name__ == "__main__":
    plot_tcc()
    plot_x30()
    plot_4t()
    print("Wrote three comparison figures in", ROOT)
