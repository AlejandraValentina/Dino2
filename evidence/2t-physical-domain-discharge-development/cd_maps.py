"""Generate blair-cda-exhaust.json (Dino BlairCdaMap fragments) from the digitized A2.3 curves.

Contract (Blair 1996 App. A2.3): Cda = Aeff/At at geometric area ratio k=At/Ap and
P=p_cylinder(stagnation)/p_pipe(static), separately for outflow (forward, P>=1) and
inflow (reverse, P<=1). These are AREA-ratio coefficients for the GPB Eq. 2.16.8 slot;
they are NOT the ports-v4 mass-ratio (Cdis-like) DischargeMap values and must never be
copied into a DischargeMap. The Dino solver coupling (PortBoundary.BlairCdaFlux)
prescribes Aeff=Cda*At inside the ports-v4 wave solution and iterates P to consistency.

Outside-policy Plateau is explicit for the Cartwright case: measured hulls end at
k=0.824 and at the largest measured P per curve, while the engine reaches k~1.01 at
full port opening and P>>3 during blowdown (choked, downstream-independent). Plateau
holds the nearest measured value and flags every use in the solver trace
(MapOutOfDomainSamples); it is a documented assumption, not a measurement.
"""
import csv, hashlib, json, os
from collections import defaultdict

HERE = os.path.dirname(__file__)
CSV = os.path.join(HERE, "blair-a23-cda-digitized.csv")

def main():
    sha = hashlib.sha256(open(CSV, "rb").read()).hexdigest()
    curves = defaultdict(lambda: defaultdict(list))
    for row in csv.DictReader(open(CSV)):
        curves[row["direction"]][float(row["k"])].append(
            {"pressureRatioP": float(row["P_cyl_pipe"]), "cda": float(row["Cda"])})
    out = {}
    for direction, label in (("forward", "forward"), ("reverse", "reverse")):
        ks = []
        for k in sorted(curves[direction]):
            pts = sorted(curves[direction][k], key=lambda p: p["pressureRatioP"])
            ks.append({"k": k, "points": pts})
        out[label] = {
            "metadata": {
                "direction": direction,
                "source": "Blair 1996 App. A2.3 Figs. A2.4-A2.7 (125 cm3 GP exhaust port, SAE 952138); digitized in blair-a23-cda-digitized.csv sigma_Cda~0.01",
                "dataKind": "measured_Cda_digitized_manual",
                "dataSha256": sha,
                "outsidePolicy": "Plateau"
            },
            "curves": ks
        }
    dest = os.path.join(HERE, "blair-cda-exhaust.json")
    json.dump(out, open(dest, "w"), indent=2)
    print("wrote", dest, "sha256=", sha)

if __name__ == "__main__":
    main()
