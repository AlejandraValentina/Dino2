import csv
import json
from pathlib import Path

root = Path(__file__).resolve().parent
records = json.loads((root / "runs.json").read_text(encoding="utf-8-sig"))
records += json.loads((root / "resultados-adicionales.json").read_text(encoding="utf-8-sig"))
rows = []
for r in records:
    if r["TotalRejectedSteps"] != 0:
        raise SystemExit("La fórmula compacta requiere cero rechazos.")
    # This recovery fixture uses Heun: two RHS evaluations per accepted step,
    # plus eleven event-boundary evaluations in each 360-degree cycle.
    last = 2 * r["acceptedStepsLastCycle"] + 11
    total = 2 * r["TotalAcceptedSteps"] + 11 * r["Cycles"]
    audit = r.get("NumericalAudit") or {}
    if audit.get("SolverEvaluations") not in (None, last):
        raise SystemExit(f"Contador explícito no coincide: {r['variant']}/{last}")
    rows.append({"variante": r["variant"], "celdas_transfer_A": r["cells"]["transfers"][0]["Cells"],
                 "celdas_admision": r["cells"]["intake"], "celdas_expansion": r["cells"]["exhaust"],
                 "courant": r["Courant"], "ciclos": r["Cycles"],
                 "pasos_aceptados_total": r["TotalAcceptedSteps"], "rechazos": r["TotalRejectedSteps"],
                 "evaluaciones_ultimo_ciclo": last, "evaluaciones_totales": total})
out = root / "EVALUACIONES.csv"
with out.open("w", newline="", encoding="utf-8") as f:
    writer = csv.DictWriter(f, fieldnames=rows[0].keys())
    writer.writeheader()
    writer.writerows(rows)
print(f"Wrote {out} ({len(rows)} cases)")
