#!/usr/bin/env python3
"""Reproduce la comparación de barrido X30 con la curva de banco archivada."""
from __future__ import annotations

import csv
import json
import math
from pathlib import Path

HERE = Path(__file__).resolve().parent
DATA = HERE.parent / "x30-comparacion.csv"
CASES = {
    "transfer_1d": HERE / "transfer-1d-raw.csv",
    "transfer_1d_scavenging_jet00": HERE / "transfer-1d-scavenging-raw.csv",
}


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open(newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def main() -> None:
    measured = {
        int(row["coordenada"]): float(row["banco"])
        for row in read_csv(DATA)
        if row["serie"] == "Senior" and row["banco"]
    }
    comparison: list[dict[str, object]] = []
    metrics: dict[str, object] = {"measured_source": str(DATA.relative_to(HERE.parents[1]))}
    for case, path in CASES.items():
        rows = read_csv(path)
        valid: list[tuple[int, float, float, float]] = []
        for row in rows:
            if not row.get("rpm", "").isdigit():
                continue
            rpm = int(row["rpm"])
            power_kw = float(row["p_shaft_w"]) / 1000
            trapped_mg = float(row["fresh_trapped_kg"]) * 1e6
            status = row["status"]
            bank = measured.get(rpm)
            error = power_kw - bank if bank is not None else None
            comparison.append({
                "case": case, "rpm": rpm, "status": status,
                "bank_kw": bank, "simulated_kw": power_kw,
                "error_kw": error, "fresh_trapped_mg": trapped_mg,
                "trapping_efficiency": float(row["trapping_efficiency"]),
                "periodic_error": float(row["periodic_error"]),
                "cycles": int(row["cycles"]),
            })
            if bank is not None and status == "periodic":
                valid.append((rpm, bank, power_kw, trapped_mg))
        errors = [sim - bank for _, bank, sim, _ in valid]
        peak = max(valid, key=lambda item: item[2])
        metrics[case] = {
            "n": len(valid),
            "rmse_kw": math.sqrt(sum(error * error for error in errors) / len(errors)),
            "bias_kw": sum(errors) / len(errors),
            "measured_peak_rpm": max(valid, key=lambda item: item[1])[0],
            "simulated_peak_rpm": peak[0],
            "simulated_peak_kw": peak[2],
            "all_periodic": len(valid) == len(measured),
        }
    with (HERE / "comparison.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(comparison[0]))
        writer.writeheader()
        writer.writerows(comparison)
    (HERE / "metrics.json").write_text(
        json.dumps(metrics, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )
    print(json.dumps(metrics, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
