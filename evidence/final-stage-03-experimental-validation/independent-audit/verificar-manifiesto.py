#!/usr/bin/env python3
"""Verificacion independiente de SHA-256 del manifiesto de validacion.

Reimplementacion propia (no importa el verificar.py de Codex): recorre
controls y, por caso, configurations/geometry/data/sources del
MANIFIESTO-VALIDACION.json congelado, recalcula el SHA-256 de cada archivo
local y compara. Tambien comprueba que campaign_started y los roles digan
lo que el dictamen asume. Sin argumentos desde la raiz del repo:
  py -3 evidence/final-stage-03-experimental-validation/independent-audit/verificar-manifiesto.py
"""
import hashlib, json, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
MAN = ROOT / "evidence/final-stage-02-physical-consolidation/implementation/MANIFIESTO-VALIDACION.json"


def main():
    m = json.loads(MAN.read_text(encoding="utf-8"))
    print(f"baseline_commit={m.get('baseline_commit')} frozen_date={m.get('frozen_date')} "
          f"campaign_started={m.get('campaign_started')}")
    entradas = list(m.get("controls", []))
    for c in m["cases"]:
        for clave in ("configurations", "geometry", "data", "sources"):
            entradas.extend(c.get(clave, []))
        print(f"caso={c['id']:14s} rol={c['role']:24s} blind={c['blind']} "
              f"previamente_examinado={c['previously_examined']} cobertura={c['coverage']} "
              f"calibraciones_etapa2={c.get('calibration_runs_during_stage_02')}")
    fallos, vistos = [], set()
    for e in entradas:
        if e["path"] in vistos:
            continue
        vistos.add(e["path"])
        p = ROOT / e["path"]
        if not p.exists():
            fallos.append(f"AUSENTE {e['path']}")
            continue
        d = hashlib.sha256(p.read_bytes()).hexdigest()
        if d != e["sha256"]:
            fallos.append(f"SHA != manifiesto {e['path']}: {d} != {e['sha256']}")
    print(f"archivos_locales_unicos={len(vistos)} fallos={len(fallos)}")
    for f in fallos:
        print("FALLO", f)
    print("MANIFIESTO_SHA256=PASS" if not fallos else "MANIFIESTO_SHA256=FAIL")
    return 0 if (not fallos and m.get("campaign_started") is False) else 1


if __name__ == "__main__":
    sys.exit(main())
