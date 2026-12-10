"""Exporta perfil CFD (OpenFOAM cilindro) en formato del contrato de Codex:
curve sr/se monotona (cummax solo ante wiggle), maximumSr = ultimo SR de los datos,
exhaustPurity tabulada, observables extendidos como evidencia (no inferidos).
Uso: python export_of.py <tag> <alpha_h>
"""
import csv, json, hashlib, pathlib, sys
import numpy as np
ROOT=pathlib.Path(__file__).parent.parent; OUT=ROOT/"resultados"; CFG=ROOT/"configuraciones"; CFG.mkdir(exist_ok=True)
tag=sys.argv[1]; ah=sys.argv[2]
rows=list(csv.DictReader(open(OUT/f"{tag}_curvas.csv")))
sr=np.array([float(r["SR"]) for r in rows]); se=np.array([float(r["SEv"]) for r in rows])
pu=np.array([float(r["pureza_salida"]) for r in rows])
# NOTA: outPhi uso areaIntegrate sobre phi (doble cuenta el area): se recalcula el
# cortocircuito con Q_salida=Q_entrada (rig incompresible de volumen constante):
tt=np.array([float(r["t"]) for r in rows])
sc=np.zeros_like(tt)
if len(tt)>2:
    cum=np.concatenate([[0],np.cumsum(0.5*(np.clip(pu[1:],0,1)+np.clip(pu[:-1],0,1))*np.diff(tt))])
    sc=cum/np.maximum(tt,1e-12)
order=np.argsort(sr); sr,se,pu,sc=sr[order],se[order],pu[order],sc[order]
se_mono=np.maximum.accumulate(np.clip(se,0,1))
# pendientes secantes <=1: recortar solo si el wiggle numerico las viola (documentado)
for i in range(1,len(sr)):
    if sr[i]>sr[i-1] and (se_mono[i]-se_mono[i-1])/(sr[i]-sr[i-1])>1.0:
        se_mono[i]=se_mono[i-1]+(sr[i]-sr[i-1])
pts=[[0.0,0.0]]+[[round(float(a),6),round(float(b),6)] for a,b in zip(sr,se_mono) if a>0]
perfil={
 "id":f"{tag}_openfoam",
 "source":{"class":"Cfd","reference":"OpenFOAM 1912 buoyantBoussinesqPimpleFoam (beta=0, trazador)T, malla Gmsh tet lc=0.006, cilindro sintetico rig incompresible",
   "uncertainty_sev":0.06,
   "method":f"cilindro sintetico Rb=0.07 H=0.11, alpha_h={ah}deg, U=6m/s, nu=1.5e-5 laminar; SEv=volIntegrate(T)/V; balance por ledger de portprocess; convergencia de malla en curso (coarse en cola)",
   "sha256":hashlib.sha256((OUT/f"{tag}_curvas.csv").read_bytes()).hexdigest()},
 "maximumSr":round(float(pts[-1][0]),6),
 "representation":"curve",
 "curve":{"sr":[p[0] for p in pts],"se":[p[1] for p in pts]},
 "exhaustPurity":{"sr":[round(float(a),6) for a in sr],"purity":[round(float(np.clip(b,0,1)),6) for b in pu]},
 "observables_extendidos":{
   "shortCircuit_acumulado":{"sr":[round(float(a),6) for a in sr],"frac":[round(float(b),6) for b in sc],
     "definicion":"integral(phi_escape*pureza dt)/(Q_in*t); fraccion del fresco inyectado que sale por escape"},
   "TE_aprox_fin":"SE/(SR) al final del dominio (definicion de rig, ver informe)"},
 "verification":"canal desarrollado + continuidad 1e-9 (etapa OpenFOAM); solver propio v2 orden Poiseuille ~2 (etapa previa); malla cilindro: ver informe",
 "validation":"NINGUNA experimental (banco sintetico; sin caso publico con geometria completa)",
 "applicationDomain":f"rig incompresible densidad constante, alpha_h={ah}deg, SR<= {round(float(pts[-1][0]),4)} (exacto: ultimo dato)",
 "nota":"SE monotonizada (cummax + limite de pendiente) solo ante wiggle numerico; no extrapolar fuera del dominio."
}
(CFG/f"perfil_{tag}.json").write_text(json.dumps(perfil,indent=2),encoding="utf-8")
print("exportado", tag, "SRmax", perfil["maximumSr"], "puntos", len(pts))
