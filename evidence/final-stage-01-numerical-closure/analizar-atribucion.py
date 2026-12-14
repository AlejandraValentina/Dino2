import json
from pathlib import Path

root = Path(__file__).resolve().parent
campaign = json.loads((root / "runs.json").read_text(encoding="utf-8-sig"))
extra = json.loads((root / "resultados-adicionales.json").read_text(encoding="utf-8-sig"))
cases = {f"{r['variant']}-{r['cells']['transfers'][0]['Cells']}": r for r in campaign}
cases.update({f"{r['variant']}-{r['cells']['transfers'][0]['Cells']}": r for r in extra})
cases["transfer-only-48"] = next(r for r in extra if r["variant"] == "transfer-only")
cases["main-only-48"] = next(r for r in extra if r["variant"] == "main-only")
cases["all-cfl-96"] = next(r for r in extra if r["variant"] == "all-cfl" and r["cells"]["transfers"][0]["Cells"] == 96)
base, full = cases["all-cfl-12"], cases["all-cfl-48"]
fields = ["ShaftPowerW", "ShaftTorqueNm", "FreshTrappedKg", "PeakPressurePa",
          "TrappingEfficiency", "ScavengingEfficiency"]
rows = ["variant,shaft_power_delta_vs_12_pct,shaft_power_delta_vs_full48_pct,"
        "trapped_mass_delta_vs_12_pct,peak_pressure_delta_vs_12_pct,trapping_eff_delta_vs_12_pct,"
        "scavenging_eff_delta_vs_12_pct,duration_s,cells_intake,cells_expansion,transfer_cells"]
for key in ("transfer-only-48", "main-only-48", "all-cfl-48"):
    r = cases[key]
    pct = lambda f, ref: 100 * (r[f] - ref[f]) / abs(ref[f])
    cells = r["cells"]
    rows.append(",".join([key, f"{pct('ShaftPowerW', base):.8f}",
        f"{pct('ShaftPowerW', full):.8f}", f"{pct('FreshTrappedKg', base):.8f}",
        f"{pct('PeakPressurePa', base):.8f}", f"{pct('TrappingEfficiency', base):.8f}",
        f"{pct('ScavengingEfficiency', base):.8f}", f"{r['durationS']:.8f}",
        str(cells["intake"]), str(cells["exhaust"]), str(cells["transfers"][0]["Cells"])]))
(root / "ATRIBUCION.csv").write_text("\n".join(rows) + "\n", encoding="utf-8")
print(f"Wrote {root / 'ATRIBUCION.csv'}")
