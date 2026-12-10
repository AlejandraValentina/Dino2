"""Intercambio Dino<->CFD: formato (JSON) + prototipo de exportacion de perfil.
1) Lee la curva SEv(SR) del cilindro slice CFD (alpha=0) y ajusta Blair90 (SRM,SCPD)
   por minimos cuadrados (reduccion; sin usar potencia). Reporta RMSE de reduccion.
2) Escribe configuraciones/perfil_cilindro_slice.json (procedencia completa).
3) Escribe configuraciones/dino_cfd_interface.json (contrato de intercambio).
El perfil exportado NO se ha validado contra medicion: es banco sintetico verificado.
"""
import sys, csv, json, math, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
from scipy.optimize import least_squares
ROOT = pathlib.Path(__file__).parent.parent
OUT = ROOT/"resultados"; CFG = ROOT/"configuraciones"; CFG.mkdir(exist_ok=True)

def plan90(sr,srm,scpd,srpd=0.0001,scat=0.0,ymax=1.0):
    y=ymax if sr<=srpd else (0.0 if sr>=srm else ymax*(sr-srm)/(srpd-srm))
    y=min(1,max(0,y)); s=scpd if sr<=srpd else scpd+(scat-scpd)*(sr-srpd)/(1-srpd)
    return y,max(0.0,s)
def bank90(p,dsr=0.002,sr_max=2.0):
    sr=0.; vmix=1.; vdisp=0.; fmix=0.; out=[]
    while sr<sr_max-1e-12:
        d=min(dsr,sr_max-sr); y,s=plan90(sr,p[0],p[1]); rem=d*(1-s); disp=y*rem
        don=fmix/vmix if vmix>0 else 0.
        vmix-=disp; vdisp+=disp; fmix+=(1-y)*rem-don*rem; sr+=d; out.append((sr,vdisp+fmix))
    return out

for alpha in (0,20,40):
    rows=list(csv.DictReader(open(OUT/f"cilindro_alpha{alpha}.csv")))
    SR=np.array([float(r["SR"]) for r in rows]); SE=np.array([float(r["SEv"]) for r in rows])
    sel=(SR>=0.05)&(SR<=1.8)
    def resid(p):
        c=bank90(p,0.005,1.8); xs=np.array([a for a,_ in c]); ys=np.array([b for _,b in c])
        return np.interp(SR[sel],xs,ys)-SE[sel]
    r=least_squares(resid,[0.8,0.1],bounds=([0.2,0],[2.0,0.6]))
    rmse=float(np.sqrt(np.mean(resid(r.x)**2)))
    print(f"alpha={alpha}: SRM={r.x[0]:.3f} SCPD={r.x[1]:.3f} RMSE_red={rmse:.4f}")
    if alpha==0:
        perfil={
          "id":"cilindro_slice_cfd_alpha0",
          "fuente":"CFD propio MAC/Smagorinsky 2D slice rig (sintetico, sin validar experimentalmente)",
          "geometria":"rectangulo 5.6x5 (slice plano loop), 2 transfers inferiores ancho 1.0, escape superior 1.2",
          "condiciones":"rig isobarico incompresible, U_transfer=1.2, nu=1e-3 + Smagorinsky, dx=0.04",
          "curva_SEv_SR_origen":"resultados/cilindro_alpha0.csv",
          "reduccion_B90":{"SRM":round(float(r.x[0]),4),"SRPD":0.0,"SCPD":round(float(r.x[1]),4),"SCAT1":0.0,"YMAX":1.0},
          "RMSE_reduccion_SEv":round(rmse,4),
          "dominio_SR":[0.0,2.0],
          "incertidumbre_declarada":"SEv ±0.06 (banda entre modelos A-D de la investigacion previa; CFD slice sin validar)",
          "medido":False,
          "nota":"Prototipo de exportacion. No usar como perfil de motor real sin rig/CFD 3D validado."
        }
        (CFG/"perfil_cilindro_slice.json").write_text(json.dumps(perfil,indent=2,ensure_ascii=False),encoding="utf-8")

interface={
 "version":"1.0",
 "dino_proporciona":{
   "geometria":{"bore_m":"...","stroke_m":"...","transfers":[{"id":"T1","anchura_m":"...","altura_m":"...","angulo_vertical_deg":"...","angulo_horizontal_deg":"...","area_theta":"..."}], "escape":{"anchura_m":"...","altura_m":"..."}},
   "condiciones_por_punto_operativo":{
     "impuestas":[{"nombre":"perfil de velocidad en transfers (o caudal por transfer)","justificacion":"compatible: velocidad impuesta -> presion emergente en caverna"},
                  {"nombre":"temperatura y composicion de entrada (trazador=1)","justificacion":"frontera escalar bien puesta"}],
     "emergentes":["presion de cilindro (via proyeccion/salida)","caudal de escape","pureza de salida","distribucion espacial de trazador"],
     "prohibido":["imponer caudal Y presion en la misma frontera simultaneamente"]},
   "ejes":["theta_deg","rpm","SR"]},
 "cfd_devuelve":{
   "curvas_SEv_SR":"tabla SR -> SEv (con banda por malla)",
   "pureza_salida_SR":"tabla",
   "cortocircuito_integral":"fraccion del trazador inyectado que sale sin residir (definicion operativa en el banco)",
   "info_mezcla_desplazamiento":"inventario de trazador por region / penetracion Lj(t)",
   "incertidumbre_numerica":"GCI 2-3 mallas + sensibilidad temporal",
   "dominio":"SR, angulos, Re rango ensayado",
   "procedencia":"{solver, version, malla, BCs, git hash de configuracion}"},
 "reduccion_perfil":{
   "opciones":["Blair90 incremental (SRM,SRPD,SCPD,SCAT1,YMAX)","tabla SEv(SR) interpolada","Blair96 K0K1K2"],
   "restricciones":["inventarios >=0 por construccion","sin ajuste a potencia","etiqueta de evidencia obligatoria"]}}
(CFG/"dino_cfd_interface.json").write_text(json.dumps(interface,indent=2,ensure_ascii=False),encoding="utf-8")
print("OK ->",CFG)
