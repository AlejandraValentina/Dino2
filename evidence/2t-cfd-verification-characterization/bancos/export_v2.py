"""Exporta perfil CFD v2 compatible con CONTRATO-CFD.md de Codex (customBlairProfile):
representacion curve (sr,se) monotona sin suavizado inventado (cummax documentado),
exhaustPurity, observables extendidos como evidencia adjunta (no inferidos).
"""
import csv, json, math, pathlib, hashlib
import numpy as np
ROOT = pathlib.Path(__file__).parent.parent
OUT = ROOT/"resultados"; CFG = ROOT/"configuraciones"; CFG.mkdir(exist_ok=True)
rows=list(csv.DictReader(open(OUT/"zonal_alpha0.csv")))
sr=np.array([float(r["SR"]) for r in rows]); se=np.array([float(r["SEv"]) for r in rows]); pu=np.array([float(r["pureza_salida"]) for r in rows])
# Contrato: (0,0) inicial, SR creciente, SE no decreciente (cummax solo por wiggle numerico, documentado), pendientes <=1
se_mono=np.maximum.accumulate(np.clip(se,0,1))
pts=[[0.0,0.0]]+[[round(float(a),5),round(float(b),5)] for a,b in zip(sr,se_mono) if a>0]
res=list(csv.DictReader(open(OUT/"zonal_alpha0_resumen.csv")))[0]
perfil={
 "id":"cilindro_slice_v2_cfd",
 "source":{"class":"Cfd","reference":"Solver FV/MAC propio v2 (jet_cfd2.py), slice 2D rig sintetico",
           "uncertainty_sev":0.06,"method":"rig isobarico incompresible densidad constante; malla dx=0.04 (140x125); Smagorinsky Cs=0.12; MUSCL blend 0.15; balance trazador cerrado a 1e-12 (ledger por caras, clip contabilizado); sin piston movil; pared no-slip verificada con Poiseuille orden ~2",
           "sha256":hashlib.sha256((OUT/"zonal_alpha0.csv").read_bytes()).hexdigest()},
 "maximumSr":round(float(sr.max()),4),
 "representation":"curve",
 "curve":{"sr":[p[0] for p in pts],"se":[p[1] for p in pts]},
 "exhaustPurity":{"sr":[round(float(a),5) for a in sr],"purity":[round(float(b),5) for b in pu]},
 "observables_extendidos":{
   "shortCircuit_observables":res,
   "definicion_cortocircuito":"fraccion del trazador saliente con edad <1 (unidades de tiempo del banco); NO es el S de Blair",
   "extraccion_residual":"ver zonal_alpha0_resumen.csv (residual_extraido_frac; notar clipping de flujo positivo en el diagnostico)",
   "inventario_puro_vs_mezclado":"columnas inv_puro_frac/inv_mezclado_frac de zonal_alpha0.csv"},
 "verification":{"canonical":["adveccion orden Dnum~1","difusion orden ~2","Poiseuille orden ~2 err 0.01-0.08%"],
                 "grid":"dx=0.04 unico (fina 0.033 en chorro libre: estable en v2 t<=9, L difiere 4%)",
                 "tracer_balance_residual":"~1e-12 (ledger), clip contabilizado"},
 "validation":"NINGUNA experimental: banco sintetico sin caso publico con geometria completa",
 "applicationDomain":"slice 2D rig, alpha=0, SR<=2, densidad constante (no extrapolar a motor encendido sin correccion termica)",
 "nota":"SE monotonizada por cummax solo ante wiggle numerico; importador Codex valida pendientes en [0,1]."
}
(CFG/"perfil_slice_v2.json").write_text(json.dumps(perfil,indent=2),encoding="utf-8")
print("escrito", CFG/"perfil_slice_v2.json", "puntos:", len(pts))
