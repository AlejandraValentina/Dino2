"""Banco de sensibilidad / identificabilidad (reducido, falsable).
Modelo reducido: masa atrapada (barrido sintetico con regla de salida por volumen)
+ ciclo cerrado con Wiebe + calor Hohenberg escalado + friccion Blair96.
Objetivo: mostrar que potencia-sola NO identifica parametros (errores compensatorios):
dos conjuntos distintos reproducen la misma potencia con pmax/BSFC/Tescape distintos.
Salida: resultados/sensitivity.csv, iso_power.csv, fig4_sensitivity.png
"""
import math, csv, pathlib
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from scipy.stats import spearmanr

OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)
B,S,Lc=0.056,0.0506,0.110; Ap=math.pi*B*B/4; Vd=Ap*S; CR=9.0; Vc=Vd/(CR-1)
def x_of(t):
    t=math.radians(t); r=S/2; return r*(1-math.cos(t))+Lc-math.sqrt(Lc**2-(r*math.sin(t))**2)
def wiebe(z,m):
    A=6.908; return 0.0 if z<=0 else (1.0 if z>=1 else (1-math.exp(-A*z**(m+1)))/(1-math.exp(-A)))
def run(mtrap_f, soc, dur, m, hmult, fric_j, SR=1.53):
    # masa atrapada total proporcional a fresa atrapada (proxy: fijar en m ref * factor barrido)
    mtot=1.55e-4*mtrap_f; Q=365.0*mtrap_f
    ths=np.arange(-60,180.01,0.5); V=lambda t: Vc+Ap*x_of(t)
    gamma,R=1.32,300.0; ps=[]; pp=None; Qw=0.0
    cm=2*S*11740/60
    for t in ths:
        if pp is None:
            p0=mtot*R*420/V(-60); ps.append(p0); pp=p0; Tcur=420; continue
        z=(t-soc)/dur
        dQ=Q*(wiebe(max(z,0),m)-wiebe(max(z-0.5/dur,0),m)) if 0<z<=1 else 0.0
        dV=V(t)-V(t-0.5); Tcur=pp*V(t)/(mtot*R)
        h=130*V(t)**(-0.06)*(pp/1e5)**0.8*Tcur**(-0.4)*(cm+1.4)**0.8*hmult
        Awall=math.pi*B*x_of(t)+2*Ap; dq=h*Awall*(Tcur-450)*0.5/(6*11740)
        Qw+=dq; dQ-=dq
        pp=max(pp+(gamma-1)/V(t)*dQ-gamma*pp*dV/V(t),1e3); ps.append(pp)
    ps=np.array(ps); W=np.trapezoid(ps,[V(t) for t in ths])-fric_j
    # proxies observables: pmax, trabajo neto, T al abrir escape (~100deg ATDC)
    i100=np.argmin(abs(ths-100)); Tesc=ps[i100]*V(100)/(mtot*R)
    bsfc_proxy=1.0/max(W,1e-9)  # combustible ~ flujo fijo en este proxy (normalizado)
    return dict(pmax=ps.max()/1e5, W=W, PkW=W*11740/60/1000, Tesc=Tesc, Qw=Qw, bsfc=bsfc_proxy*3.6e8)

base=run(1.0,-12,41,2.0,1.0,7.8)
print("Base reducido:", {k:round(v,2) for k,v in base.items()})

# LHS sobre parametros
rng=np.random.default_rng(7); N=240
names=["mtrap_f(0.85-1.15)","soc_shift(-4..4deg)","dur_f(0.8-1.25)","m_wiebe(1.2-3)","hmult(0.5-1.6)","fric_J(4-12)"]
lo=np.array([0.85,-4,0.80,1.2,0.5,4.0]); hi=np.array([1.15,4,1.25,3.0,1.6,12.0])
X=lo+rng.random((N,6))*(hi-lo)
Y=np.array([[run(x[0],-12+x[1],41*x[2],x[3],x[4],x[5])[k] for k in ("PkW","pmax","Tesc","Qw")] for x in X])
print("\nCorrelaciones Spearman vs potencia (identificabilidad):")
rows=[]
for j,n in enumerate(names):
    rs=[spearmanr(X[:,j],Y[:,i]).statistic for i in range(4)]
    rows.append([n]+[round(float(v),3) for v in rs])
    print(f"  {n:22s} P:{rs[0]:+.2f} pmax:{rs[1]:+.2f} Tesc:{rs[2]:+.2f} Qw:{rs[3]:+.2f}")
# Ejemplo de compensacion: buscar caso con P dentro de +-1% de base pero pmax desviar >5%
print("\nCasos iso-potencia (|dP|<1%) con pmax lejos de base:")
cnt=0
with open(OUT/"iso_power.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["mtrap_f","soc_shift","dur_f","m","hmult","fric_J","P_kW","pmax_bar","Tesc_K","Qw_J"])
    for x,y in zip(X,Y):
        if abs(y[0]/base["PkW"]-1)<0.01 and abs(y[1]/base["pmax"]-1)>0.05:
            w.writerow([round(float(v),4) for v in x]+[round(float(v),3) for v in y]); cnt+=1
print(f"  encontrados {cnt} de {N} (fraccion falsable: si =0, potencia sola identificaria mejor)")
with open(OUT/"sensitivity.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["parametro","rho_P","rho_pmax","rho_Tesc","rho_Qw"]); w.writerows(rows)
    w.writerow([]); w.writerow(["nota","Spearman sobre LHS N=240, modelo reducido; ver informe 07"])
fig,ax=plt.subplots(figsize=(7,4.2))
ax.scatter(Y[:,0],Y[:,1],s=8); ax.axvline(base["PkW"],color="r",ls="--"); ax.axhline(base["pmax"],color="r",ls=":")
ax.set_xlabel("Potencia eje (kW)"); ax.set_ylabel("pmax (bar)"); ax.set_title("Iso-potencia != mismo motor: nube LHS"); ax.grid(alpha=.3)
fig.tight_layout(); fig.savefig(OUT/"fig4_sensitivity.png",dpi=150)
print("OK ->",OUT)
