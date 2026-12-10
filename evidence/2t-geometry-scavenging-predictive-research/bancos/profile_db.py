"""Base de datos de cilindros/perfiles Blair desde los CSV del repositorio.
No inventa geometria: los campos no publicados quedan 'unknown'.
Salidas: ../resultados/perfiles_blair.csv, ../resultados/agrupacion.csv, fig_perfiles.png
"""
import csv, math, pathlib
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from scipy.optimize import least_squares

ROOT = pathlib.Path(__file__).parent.parent.parent.parent
OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)
K96 = list(csv.DictReader(open(ROOT/"docs/investigacion/datos-qub/blair-1996-fig3-16.csv")))
MC90 = {r["cylinder"]:(float(r["M"]),float(r["C"])) for r in csv.DictReader(open(ROOT/"docs/investigacion/datos-qub/blair-1990-fig3-14.csv"))}
P90 = {r["cylinder"]:(float(r["SRM"]),float(r["SRPD"]),float(r["SCPD"]),float(r["SCAT1"]),float(r["YMAX"])) for r in csv.DictReader(open(ROOT/"docs/investigacion/datos-qub/blair-1990-model-parameters.csv"))}
NPORT = {"ported_uniflow":0,"2_port_loop":2,"3_port_loop":3,"4_port_deflector":4,"qub_cross":4,"gpb_cross":4,"5_port_loop":5}
def se96(sr,k): return 1-math.exp(k[0]+k[1]*sr+k[2]*sr*sr)
def purity96(sr,k): return 1+(k[1]+2*k[2]*sr)*math.exp(k[0]+k[1]*sr+k[2]*sr*sr)

# --- Ajuste B90->curva B96 (RECONSTRUCCION, no medicion): familia SRPD=0,YMAX=1,SCAT1=0, params (SRM,SCPD)
def plan90(sr,p):
    srm,scpd=p; srpd=0.0001
    y=1.0 if sr<=srpd else (0.0 if sr>=srm else (sr-srm)/(srpd-srm))
    y=min(1,max(0,y)); s=scpd if sr<=srpd else scpd*(1-sr)/(1-srpd)
    return y,max(0.0,s)
def bank90(p,dsr=0.002,sr_max=2.0):
    sr=0.; vmix=1.; vdisp=0.; fmix=0.; out=[]
    while sr<sr_max-1e-12:
        d=min(dsr,sr_max-sr); y,s=plan90(sr,p); rem=d*(1-s); disp=y*rem; mixin=(1-y)*rem
        don=fmix/vmix if vmix>0 else 0.
        vmix-=disp; vdisp+=disp; fmix+=mixin-don*rem; sr+=d; out.append((sr,vdisp+fmix))
    return out
def fit90(k):
    SR=np.linspace(0.05,1.8,36); target=np.array([se96(s,k) for s in SR])
    def resid(p):
        c=bank90((p[0],p[1]),0.01,1.8); xs=np.array([a for a,_ in c]); ys=np.array([b for _,b in c])
        return np.interp(SR,xs,ys)-target
    r=least_squares(resid,[0.8,0.05],bounds=([0.2,0],[2.0,0.6]))
    return r.x, float(np.sqrt(np.mean(resid(r.x)**2)))

rows=[]; SRg=np.linspace(0,2,401)
fig,ax=plt.subplots(figsize=(8,4.4))
for r in K96:
    name=r["cylinder"]; k=(float(r["k0"]),float(r["k1"]),float(r["k2"]))
    se1=se96(1.0,k); te1=se1; pu1=purity96(1.0,k)
    (srm,scpd),rmse = fit90(k)
    mc = MC90.get(name,("unknown","unknown"))
    p90 = P90.get(name,("unknown",)*5)
    rows.append([name,r["architecture"],NPORT.get(r["architecture"],"unknown"),k[0],k[1],k[2],
                 round(se1,4),round(te1,4),round(pu1,4),mc[0],mc[1],
                 p90[0],p90[1],p90[2],p90[3],p90[4],round(float(srm),3),round(float(scpd),3),round(rmse,4),
                 "unknown","unknown","unknown","unknown"])
    se=[se96(s,k) for s in SRg]; ax.plot(SRg,se,label=name)
ax.set_xlabel("SRv"); ax.set_ylabel("SEv"); ax.grid(alpha=.3); ax.legend(fontsize=7,ncol=2); ax.set_title("Blair 1996: 10 familias (ajustes publicados)")
fig.tight_layout(); fig.savefig(OUT/"fig_perfiles.png",dpi=150)
hdr=["cylinder","architecture","n_ports","K0","K1","K2","SEv@SR1","TEv@SR1","purity@SR1","M_B90fig314","C_B90fig314",
     "SRM_pub","SRPD_pub","SCPD_pub","SCAT1_pub","YMAX_pub","SRM_reconstr_B90","SCPD_reconstr_B90","RMSE_SE_ajusteB90",
     "bore_mm","stroke_mm","transfer_angle_deg","exhaust_width_mm"]
with open(OUT/"perfiles_blair.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(hdr); w.writerows(rows)

# Agrupacion: ¿explica la arquitectura (categorica) la dispersion de SEv@1?
print("Familia | arch | n | SEv(1) | TEv(1) | pureza(1) | SRMrec SCPDrec RMSE")
for r in rows: print(f"  {r[0]:8s} {r[1]:18s} n={r[2]} SE={r[6]:.3f} TE={r[7]:.3f} pu={r[8]:.3f} SRM={r[16]} SCPD={r[17]} rmse={r[18]}")
se=np.array([r[6] for r in rows]); print(f"SEv(1): min={se.min():.3f} max={se.max():.3f} media={se.mean():.3f} sd={se.std(ddof=1):.3f} (n=10)")
print("Geometria fina (bore/angulos/areas) por familia: NO publicada en los CSV del repo -> unknown, no inventada.")
print("OK ->",OUT)
