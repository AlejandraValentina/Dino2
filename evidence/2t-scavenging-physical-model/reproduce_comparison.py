from __future__ import annotations
import csv
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
REFERENCE = ROOT / "evidence/x30-friction-scavenging/reference"
COMPARISON = ROOT / "evidence/x30-friction-scavenging/selected-comparison.csv"
OUT = Path(__file__).with_name("focused-comparison.csv")

with COMPARISON.open(newline="", encoding="utf-8-sig") as f:
    power = {(r["series"], int(r["rpm"])): r for r in csv.DictReader(f)}

cases = [
    ("Senior", rpm, "Senior-zones-legacy.csv")
    for rpm in (8500, 11500, 12500, 13500)
] + [("Junior", 11500, "Junior-legacy.csv")]
fields = ["engine", "rpm", "pi_kw", "effective_legacy_kw", "effective_blair_kw",
          "fresh_delivered_mg", "fresh_transfer_return_mg", "fresh_trapped_mg",
          "net_fresh_transfer_mg", "net_fresh_exhaust_mg", "short_circuit_fraction_of_net_transfer",
          "trapping_efficiency_archived", "scavenging_efficiency_archived", "delivery_ratio",
          "periodic_error", "cycles"]
rows = []
for engine, rpm, filename in cases:
    with (REFERENCE / filename).open(newline="", encoding="utf-8-sig") as f:
        record = next(r for r in csv.DictReader(f) if int(r["rpm"]) == rpm)
    net_transfer = float(record["fresh_delivered_kg"]) - float(record["fresh_transfer_return_kg"])
    net_exhaust = float(record["fresh_exhaust_out_kg"]) - float(record["fresh_exhaust_return_kg"])
    p = power[(engine, rpm)]
    rows.append({
        "engine": engine, "rpm": rpm,
        "pi_kw": f'{float(record["pi_w"])/1000:.6f}',
        "effective_legacy_kw": f'{float(p["legacy_effective_power_w"])/1000:.6f}',
        "effective_blair_kw": f'{float(p["blair_effective_power_w"])/1000:.6f}',
        "fresh_delivered_mg": f'{float(record["fresh_delivered_kg"])*1e6:.6f}',
        "fresh_transfer_return_mg": f'{float(record["fresh_transfer_return_kg"])*1e6:.6f}',
        "fresh_trapped_mg": f'{float(record["fresh_trapped_kg"])*1e6:.6f}',
        "net_fresh_transfer_mg": f'{net_transfer*1e6:.6f}',
        "net_fresh_exhaust_mg": f'{net_exhaust*1e6:.6f}',
        "short_circuit_fraction_of_net_transfer": f'{net_exhaust/net_transfer:.6f}',
        "trapping_efficiency_archived": f'{float(record["trapping_efficiency"]):.6f}',
        "scavenging_efficiency_archived": f'{float(record["scavenging_efficiency"]):.6f}',
        "delivery_ratio": f'{float(record["delivery_ratio"]):.6f}',
        "periodic_error": record["periodic_error"], "cycles": record["cycles"],
    })
with OUT.open("w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=fields)
    writer.writeheader()
    writer.writerows(rows)
print(f"Wrote {OUT} ({len(rows)} archived operating points)")
