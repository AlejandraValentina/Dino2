#!/usr/bin/env python3
"""Matriz pequeña de aceptación 1.2 (un punto por caso, 5000 rpm, CLI 1.0/1.1).

Base: examples/2t-125cc-dino2-1.0.json (geometría 54x54,5x110). Cada caso
cambia solo el subsistema indicado. Escribe configuraciones/*.json,
resultados/*.csv crudos y RESULTADOS-ACEPTACION.csv consolidado.
No calibra nada: los parámetros son los declarados en cada configuración.
"""
import copy, csv, json, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
CONF = HERE / "configuraciones"; CONF.mkdir(exist_ok=True)
RES = HERE / "resultados"; RES.mkdir(exist_ok=True)
CLI = ROOT / ".tools/dotnet/dotnet.exe"
DLL = ROOT / "src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll"
base = json.loads((ROOT / "examples/2t-125cc-dino2-1.0.json").read_text(encoding="utf-8"))


def variante(nombre, mutar):
    d = copy.deepcopy(base)
    d.pop("integrity", None)  # el sello corresponde al archivo 1.0 sin modificar
    d["format"] = "dino2-two-stroke-project-v1"  # sin sello v2: la CLI lo lee como histórico sin exigir digest
    d["project"]["currentResult"] = None; d["project"]["originalResult"] = None
    c = d["project"]["current"]
    c["speeds"] = {"start": 5000, "end": 5000, "step": 1}
    c["numerics"].update(maximumStepDeg=0.65, courant=0.44, periodicTolerance=5e-05, maximumCycles=300, exterior=1)
    mutar(c)
    p = CONF / f"{nombre}.json"; p.write_text(json.dumps(d, indent=1), encoding="utf-8")
    return p


def correr(nombre, path):
    out = RES / f"{nombre}.csv"
    r = subprocess.run([str(CLI), str(DLL), "--2t", str(path), str(out)], capture_output=True, text=True, timeout=900)
    print(nombre, "rc", r.returncode)
    print((r.stdout or "")[-400:])
    if r.returncode not in (0, 1):
        print((r.stderr or "")[-600:], file=sys.stderr)


casos = {
    "laminas-estaticas": lambda c: None,
    "laminas-dinamicas": lambda c: c["reed"].update(dynamicLeaf={
        "lengthM": 0.038, "widthM": 0.0227, "thicknessM": 0.00042, "densityKgM3": 1850,
        "youngModulusPa": 21500000000.0, "dampingRatio": 0.05, "limitM": 0.006,
        "effectivePressureAreaM2": 0.000253, "petalCount": 6}),
    "admision-piston": lambda c: c.update(pistonIntake={
        "port": {"roofM": 0.048, "heightM": 0.010, "widthM": 0.028, "throatM2": 0.00028, "cd": 0.72},
        "skirtLengthM": 0.030, "reverseCd": 0.65}),
    "disco-rotativo": lambda c: c.update(rotaryIntake={
        "opensDeg": 300, "closesDeg": 120, "innerRadiusM": 0.012, "outerRadiusM": 0.034,
        "windowWidthDeg": 70, "forwardCd": 0.70, "reverseCd": 0.65}),
    "combustion-wiebe": lambda c: None,
    "combustion-turbulenta": lambda c: c.update(turbulentCombustion={
        "turbulenceCoefficient": 1.5, "flameLengthFraction": 0.5}),
}
for nombre, mutar in casos.items():
    correr(nombre, variante(nombre, mutar))

filas = []
for f in sorted(RES.glob("*.csv")):
    for row in csv.DictReader([l for l in f.read_text(encoding="utf-8-sig", errors="replace").splitlines() if not l.startswith("#")]):
        def fv(k):
            v = row.get(k, "")
            return round(float(v), 6) if v not in (None, "", "NA") else ""
        filas.append(dict(caso=f.stem, rpm=fv("rpm"), status=row.get("status", ""),
                          p_eje_kW=round(fv("p_shaft_w") / 1000, 4) if fv("p_shaft_w") != "" else "",
                          par_Nm=fv("t_shaft_nm"), peak_p_bar=round(fv("peak_p_pa") / 1e5, 2) if fv("peak_p_pa") != "" else "",
                          ca50=fv("ca50_deg_atdc"), periodic_error=fv("periodic_error"), cycles=fv("cycles")))
with open(HERE / "RESULTADOS-ACEPTACION.csv", "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=list(filas[0].keys())); w.writeheader(); w.writerows(filas)
for r in filas:
    print(r)
