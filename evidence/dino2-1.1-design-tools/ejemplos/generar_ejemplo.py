#!/usr/bin/env python3
"""Ejemplo reproducible 1.1: proyecto 2T con lumbreras y escape de las herramientas.

Parte de examples/2t-125cc-dino2-1.0.json (plantilla 1.0, sin tocar el original),
fija la geometria de demostracion V4 (54 x 54,5 mm, biela 110 mm, CR 14),
aplica la lumbrera de escape principal y el transfer principal del disenador
(valores de la pestana Lumbreras) y la camara generada por tiempos de onda
(EVO 81, 13000 rpm, T gases 900 K, colector D42x147, camara D75, stinger D18,
semiangulos 7/12 deg). Las longitudes se calculan aqui con las mismas
formulas documentadas en FUNDAMENTOS-MATEMATICOS.md; al ejecutar la
herramienta en Desktop se obtienen idénticos valores.
No se simula: es un ejemplo de configuracion para abrir en Dino2 1.1.
"""
import json, math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
src = ROOT / "examples/2t-125cc-dino2-1.0.json"
doc = json.loads(src.read_text(encoding="utf-8"))
doc.pop("integrity", None)  # el sello corresponde al ejemplo 1.0 sin modificar
doc["format"] = "dino2-two-stroke-project-v1"
doc["project"]["currentResult"] = None; doc["project"]["originalResult"] = None
cur = doc["project"]["current"]
cur["geometry"].update(boreM=0.054, strokeM=0.0545, rodLengthM=0.110, compressionRatio=14)
cur["exhaust"].update(roofM=0.027, heightM=0.0274, widthM=0.046, throatM2=0.0012, cd=0.74)
cur["transfer"].update(roofM=0.044, heightM=0.0104, widthM=0.060, throatM2=0.00062, cd=0.73)
# escape por tiempos de onda
a = math.sqrt(1.35 * 287 * 900)
l_apex = a * (279 - 81) / (6 * 13000) / 2
l_diff = (0.075 - 0.042) / (2 * math.tan(math.radians(7)))
l_belly = l_apex - 0.147 - l_diff
l_cone = (0.075 - 0.018) / (2 * math.tan(math.radians(12)))
exp = cur["expansion"]
exp.update(inletDiameterM=0.042, headerM=0.147, diffuserM=round(l_diff, 6),
           bellyDiameterM=0.075, bellyM=round(l_belly, 6), coneM=round(l_cone, 6),
           stingerDiameterM=0.018, stingerM=0.112)
exp["diffuserSegments"] = [{"lengthM": round(l_diff, 6), "endDiameterM": 0.075}]
exp["coneSegments"] = [{"lengthM": round(l_cone, 6), "endDiameterM": 0.018}]
out = Path(__file__).resolve().parent / "v4-demostracion-1.1.json"
out.write_text(json.dumps(doc, indent=1, ensure_ascii=False), encoding="utf-8")
print("escrito", out)
print(f"L_apex={l_apex*1000:.0f} mm difusor={l_diff*1000:.0f} camara={l_belly*1000:.0f} contracono={l_cone*1000:.0f}")
