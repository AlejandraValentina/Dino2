"""Analisis dimensional + sensibilidad de C/D a constantes del chorro.
Grupos para Cartwright (11740 rpm) y X30 (11500 rpm) con valores representativos DECLARADOS.
Sensibilidad: RMSE rig de C y D variando Uj, Cj (Hill-Ouellette) y escala de area.
Salidas: resultados/dimensional.csv, sensibilidad_CD.csv
"""
import csv, math, pathlib, importlib.util
import numpy as np
OUT = pathlib.Path(__file__).parent.parent / "resultados"

def groups(name,B,S,arch_T,arch_E,Uj,rpm,rho_j,T_j,T_res,p_ratio=1.15):
    dj=math.sqrt(4*arch_T/math.pi); rho_a=101325/(287*T_res); nu=1.8e-5
    Re= Uj*dj/nu; Ma=Uj/math.sqrt(1.4*287*T_j)
    f=rpm/60; Lpath=1.4*S+B; St=f*Lpath/Uj
    t_res=1/(6*rpm)*120  # ventana de entrega ~120 deg en segundos
    Mdot=rho_j*Uj*Uj*arch_T; Lj=3.0*math.sqrt(t_res)*(Mdot/rho_a)**0.25
    return [name,round(Re),round(Ma,3),round(St,3),round(rho_j/rho_a,2),round(arch_T/arch_E,3),
            round(S/B,3),round(p_ratio,2),round(Lj/(S+ B),3),round(Lj*1000,1)]

print("Grupos adimensionales (valores representativos declarados, no mediciones):")
hdr=["caso","Re_chorro","Ma_chorro","St=f*Lpath/Uj","rho_j/rho_a","A_tr/A_exh","S/B","p_carter/p_cil","Lj/H_far","Lj_mm"]
rows=[]
# Cartwright: B56 S50.6, 6 transfers ancho total 80.4mm (altura no publicada: se asume 12mm -> A~9.6cm2? se usa 6*12x13.4mm)
rows.append(groups("Cartwright@11740",0.056,0.0506,6*0.012*0.0134,0.0016,45,11740,1.15,350,900))
rows.append(groups("X30@11500 (estimado)",0.054,0.054,3*0.016*0.014,0.0018,40,11500,1.15,350,900))
for r in rows: print(" ",r)
with open(OUT/"dimensional.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(hdr); w.writerows(rows)

# Sensibilidad C/D: reutilizar rig de models_bank variando Uj y Cj via monkeypatch simple:
# reimplementacion minima del rig C/D con constantes parametros (ver models_bank.py para definiciones)
spec=importlib.util.spec_from_file_location("mb", pathlib.Path(__file__).parent/"models_bank.py")
# no ejecutar el banco completo: copiar funciones esenciales aqui
import csv as _csv
ROOT = pathlib.Path(__file__).parent.parent.parent.parent
K96 = {r["cylinder"]:(r["architecture"],(float(r["k0"]),float(r["k1"]),float(r["k2"]))) for r in _csv.DictReader(open(ROOT/"docs/investigacion/datos-qub/blair-1996-fig3-16.csv"))}
NPORT = {"ported_uniflow":1,"2_port_loop":2,"3_port_loop":3,"4_port_deflector":4,"qub_cross":4,"gpb_cross":4,"5_port_loop":5}
def se96(sr,k): return 1-math.exp(k[0]+k[1]*sr+k[2]*sr*sr)
B=0.056; APORT=0.02*B*B
def Lj(t,Uj,Aj,Cj):
    dj=math.sqrt(4*Aj/math.pi); Mdot=1.15*Uj*Uj*Aj
    Lfar=Cj*math.sqrt(max(t,0))*(Mdot/0.55)**0.25; Lnear=0.5*Uj*t
    return Lnear if Lnear<12*dj else Lfar
def rig(model,fam,Uj,Cj,area_scale=1.0):
    vd,vm,fd,fm=0.,1.,0.,0.; sr=0.; t=0.; out=[]
    Aj=NPORT[K96[fam][0]]*APORT*area_scale; dtdsr=Aj*Uj/B**3; Lpath=B*2.4
    while sr<1.999:
        d=0.002; dt=d/dtdsr; t+=dt; r=Lj(t,Uj,Aj,Cj)/Lpath; before=fd+fm
        if model=="C":
            s=min(0.35,max(0.,(r-0.65)/0.7))*0.35; y=min(1,max(0.,1-r*0.85))*(1-s)
            rem=d*(1-s); disp=y*rem; don=fm/vm if vm>0 else 0.
            vm-=disp; vd+=disp; fd+=disp; fm+=(1-y)*rem-don*rem
        else:
            fc=math.exp(-r*1.5); s=min(0.3,max(0.,(r-0.8)/0.8))*0.3
            rem=d*(1-s); disp=fc*rem
            vd2=vd+disp; vm2=vm+rem-disp; fd2=fd+disp; fm2=fm+(rem-disp)
            tot=vd2+vm2; fdout=vd2/tot*rem; fmout=rem-fdout
            if vd2>0: fd2-=fd2/vd2*fdout
            if vm2>0: fm2-=fm2/vm2*fmout
            vd,vm,fd,fm=vd2-fdout,vm2-fmout,fd2,fm2
            dj=math.sqrt(4*Aj/math.pi); ex=min(0.32*(Lj(t,Uj,Aj,Cj)/dj)*math.sqrt(0.55/1.15)*rem,0.5*min(vm,vd)) if min(vm,vd)>0 else 0.
            if ex>0:
                a=ex/vm; b=ex/vd; fm,fd=fm*(1-a)+fd*b, fd*(1-b)+fm*a
        sr+=d; out.append((sr,fd+fm))
    return out
def rmse(rows_,k):
    SR=np.linspace(0.2,1.6,71); xs=np.array([a for a,_ in rows_]); ys=np.array([b for _,b in rows_])
    return float(np.sqrt(np.mean((np.interp(SR,xs,ys)-np.array([se96(s,k) for s in SR]))**2)))
print("\nSensibilidad RMSE rig (media 10 familias):")
srows=[]
for model in ("C","D"):
    for Uj in (25.,45.,70.):
        for Cj in (2.5,3.0,3.5):
            m=float(np.mean([rmse(rig(model,f,Uj,Cj),k) for f,(a,k) in K96.items()]))
            srows.append([model,Uj,Cj,round(m,4)]); print(f"  {model} Uj={Uj} Cj={Cj}: RMSE={m:.4f}")
with open(OUT/"sensibilidad_CD.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["modelo","Uj_ms","Cj_HO","RMSE_SE_medio"]); w.writerows(srows)
print("OK ->",OUT)
