"""Build the frozen Cartwright 125 @11740 rpm Dino case (see ficha).

Usage: python build_cartwright.py [--variant base|...] [--out file.json]
Variants (sensitivities, never fitted to Figs.5.28-5.33):
  base            frozen prediction as documented in the ficha
  dynreed         dynamic ReedLeaf (glass-fiber assumed E/rho) instead of quasi-static
  cd-lo / cd-hi   all scalar Cd -0.10 / +0.10
  rect-exhaust    rectangular 40mm exhaust width (no irregular bulge)
  no-wall         duct walls removed (inviscid ducts, historic-style)
  burn096         BurnFraction 0.96 instead of Blair Cburn 0.85
Geometry numbers are derived in-code from spec (slider-crank travels).
"""
import argparse, hashlib, json, math, os

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
BASE = os.path.join(ROOT, "evidence", "real-engines", "configurations", "X30-Senior-trazado-fig9-sweep.json")

B, S, L = 0.056, 0.0506, 0.110
R = S / 2
def travel(theta_deg):
    th = math.radians(theta_deg)
    return (R + L) - (R * math.cos(th) + math.sqrt(L * L - (R * math.sin(th)) ** 2))

def build(variant="base"):
    d = json.load(open(BASE))
    c = d["project"]["current"]
    A = math.pi / 4 * B * B
    Vd = A * S
    x_evo = travel(81.0)
    Vc = A * x_evo / 8.0
    cr_geom = 1 + Vd / Vc
    # DOMAIN CAPS (documented deviations, see ficha): Dino validation limits
    # CR_geom<=16 (spec 17.71 -> trapped CR 8.18 instead of 9.0), reed throat
    # <=0.002 (spec 0.00376), perimeter <=0.4 (spec 0.619), limit <=0.012 (spec 0.013).
    c["geometry"] = {"boreM": B, "strokeM": S, "rodLengthM": L, "compressionRatio": min(cr_geom, 16.0)}
    print(f"derived CRgeom={cr_geom:.2f} (capped at 16), xEVO={x_evo*1000:.2f}mm xTPO={travel(115.0)*1000:.2f}mm")
    c["crankcaseMinimumM3"] = Vd / 0.35
    c["intake"] = {"pressurePa": 101325, "temperatureK": 293}
    c["tail"] = {"pressurePa": 101325, "temperatureK": 293}
    cd_reed, cd_tr, cd_ex = 0.70, 0.73, 0.75
    if variant == "cd-lo": cd_reed, cd_tr, cd_ex = 0.60, 0.63, 0.65
    if variant == "cd-hi": cd_reed, cd_tr, cd_ex = 0.80, 0.83, 0.85
    reed = {"throatM2": min(6 * 0.032 * 0.0196, 0.002), "perimeterM": min(6 * 2 * (0.032 + 0.0196), 0.4),
            "limitM": 0.012, "stiffnessNPerM": 2500, "openingPressurePa": 0, "cd": cd_reed}
    if variant == "dynreed":
        reed["dynamicLeaf"] = {"lengthM": 0.038, "widthM": 0.0227, "thicknessM": 0.00042,
                               "densityKgM3": 1900, "youngModulusPa": 20e9, "dampingRatio": 0.05,
                               "limitM": 0.012, "effectivePressureAreaM2": 0.032 * 0.0196}
    c["reed"] = reed
    x_tpo = travel(115.0)
    c["transfer"] = {"roofM": x_tpo, "heightM": S - x_tpo, "widthM": 0.0804,
                     "throatM2": 0.0804 * (S - x_tpo), "cd": cd_tr}
    hexh = S - x_evo
    prof = [(0.0, 0.040), (0.005, 0.053), (0.010, 0.040), (hexh, 0.040)]
    area = sum((prof[i+1][0]-prof[i][0]) * (prof[i][1]+prof[i+1][1]) / 2 for i in range(len(prof)-1))
    exh = {"roofM": x_evo, "heightM": hexh, "widthM": 0.053, "throatM2": area, "cd": cd_ex}
    if variant != "rect-exhaust":
        ficha = os.path.join(HERE, "cartwright-125-ficha.md")
        exh["widthProfile"] = [{"heightM": h, "widthM": w} for h, w in prof]
        exh["widthProfileSource"] = "cartwright-125-ficha.md (Blair 1996 s5.5.2 irregular exhaust profile)"
        exh["widthProfileSha256"] = hashlib.sha256(open(ficha, "rb").read()).hexdigest()
    else:
        exh["widthM"] = 0.040; exh["throatM2"] = 0.040 * hexh
    c["exhaust"] = exh
    wall_in = None if variant == "no-wall" else {"roughnessM": 1e-5, "temperatureK": 303}
    wall_ex = None if variant == "no-wall" else {"roughnessM": 1e-5, "temperatureK": 623}
    c["intakeDuct"] = {"lengthM": 0.15, "reservoirDiameterM": 0.038, "valveDiameterM": 0.038,
                       "cells": 16, "wall": wall_in}
    c["expansion"] = {"inletDiameterM": 0.0375, "headerM": 0.083, "diffuserM": 0.463,
                      "bellyDiameterM": 0.116, "bellyM": 0.078, "coneM": 0.205,
                      "stingerDiameterM": 0.021, "stingerM": 0.250, "cells": 64, "wall": wall_ex}
    c["freshExtractionRatio"] = 1
    c.pop("scavenging", None); c.pop("independentTransfers", None)
    c["combustion"] = {"advanceDeg": 18.2, "delayS": 12 / (6 * 11740), "durationS": 41 / (6 * 11740),
                       # spec AFR 11.5 (phi 1.31) exceeds Dino UV-partial cap phi<=1.3 at trapped
                       # composition during iteration; AFR 12.0 (phi~1.25) documented deviation D5
                       "airFuelRatio": 12.0, "burnFraction": 0.96 if variant == "burn096" else 0.85,
                       "wiebeExponent": 1.25, "productEquilibrium": True, "durationDeg": 41,
                       "partialOxidation": {"inletResidualMassFraction": 0}}
    c["thermal"] = {"wallTemperatureK": 473, "hohenbergMultiplier": 1}
    c["frictionModel"] = "Blair1996"
    c["speeds"] = {"start": 11740, "end": 11740, "step": 500}
    c["numerics"] = {"maximumStepDeg": 0.5, "courant": 0.44, "periodicTolerance": 0.0002,
                     "maximumCycles": 600, "scheme": 1, "exterior": 1, "researchHighSpeed": True}
    return d

if __name__ == "__main__":
    ap = argparse.ArgumentParser(); ap.add_argument("--variant", default="base"); ap.add_argument("--out", default=None)
    a = ap.parse_args()
    d = build(a.variant)
    out = a.out or os.path.join(HERE, f"cartwright-{a.variant}.json")
    json.dump(d, open(out, "w"), indent=2)
    print("wrote", out)
