"""Matched, no-fit 2.0 power/torque comparison against the frozen X30 read-off."""
import csv
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
predictions = list(csv.DictReader((ROOT / "artifacts/dino2-2.1-baseline/x30/summary.csv").open(newline="", encoding="utf-8-sig")))
measured = list(csv.DictReader((ROOT / "evidence/real-engines/x30-measured.csv").open(newline="", encoding="utf-8-sig")))
measured_by_key = {(r["engine"], int(r["rpm"])): r for r in measured}
matched = []
summary = []
for engine in ("Senior", "Junior"):
    rows = [r for r in predictions if r["engine"] == engine and r["variant"] == "Historical"]
    valid = [r for r in rows if r["status"] == "periodic" and (engine, int(r["rpm"])) in measured_by_key]
    errors_kw = []
    errors_nm = []
    for row in rows:
        key = (engine, int(row["rpm"]))
        obs = measured_by_key.get(key)
        if obs is None:
            continue
        predicted_kw = float(row["p_shaft_w"]) / 1000 if row["status"] == "periodic" else None
        predicted_nm = float(row["p_shaft_w"]) / (2 * math.pi * int(row["rpm"]) / 60) if predicted_kw is not None else None
        observed_kw = float(obs["bank_power_kw"])
        observed_nm = float(obs["torque_derived_nm"])
        error_kw = predicted_kw - observed_kw if predicted_kw is not None else None
        error_nm = predicted_nm - observed_nm if predicted_nm is not None else None
        matched.append({"engine": engine, "rpm": row["rpm"], "status": row["status"],
                        "predicted_kw": predicted_kw, "measured_readoff_kw": observed_kw,
                        "error_kw": error_kw, "predicted_torque_nm": predicted_nm,
                        "measured_torque_derived_nm": observed_nm, "error_torque_nm": error_nm,
                        "fresh_trapped_kg": row.get("fresh_trapped_kg", ""),
                        "fresh_exhaust_out_kg": row.get("fresh_exhaust_out_kg", ""),
                        "trapping_efficiency": row.get("trapping_efficiency", ""),
                        "scavenging_efficiency": row.get("scavenging_efficiency", ""),
                        "periodic_error": row.get("periodic_error", ""),
                        "energy_error_j": row.get("energy_error_j", ""),
                        "mass_error_kg": row.get("mass_error_kg", "")})
        if error_kw is not None:
            errors_kw.append(error_kw)
            errors_nm.append(error_nm)
    peak_pred = max(valid, key=lambda r: float(r["p_shaft_w"]))
    observed_rows = [r for r in measured if r["engine"] == engine]
    peak_obs = max(observed_rows, key=lambda r: float(r["bank_power_kw"]))
    summary.append({"engine": engine, "matched_periodic_points": len(errors_kw),
                    "out_of_domain_points": sum(r["status"] != "periodic" for r in rows),
                    "power_rmse_kw": math.sqrt(sum(e * e for e in errors_kw) / len(errors_kw)),
                    "power_mae_kw": sum(abs(e) for e in errors_kw) / len(errors_kw),
                    "torque_rmse_nm": math.sqrt(sum(e * e for e in errors_nm) / len(errors_nm)),
                    "predicted_peak_kw": float(peak_pred["p_shaft_w"]) / 1000,
                    "predicted_peak_rpm": peak_pred["rpm"],
                    "measured_peak_readoff_kw": peak_obs["bank_power_kw"],
                    "measured_peak_rpm": peak_obs["rpm"]})

for filename, rows in (("phase1-x30-matched.csv", matched), ("phase1-x30-summary.csv", summary)):
    with (ROOT / "evidence/dino2-2.1" / filename).open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
for row in summary:
    print(row)
