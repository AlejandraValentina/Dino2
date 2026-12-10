"""Banco 1: chorro transitorio axisimetrico (starting jet) vs Hill-Ouellette / Abraham.
Adimensional: d=1, U=1, rho=1. Entrada suave (rampa), trazador=1 en la entrada.
Mide: Ltip(t) (s>0.01), volumen de trazador V(t) (axisim), exponente L~t^b.
HO lejano: L = 3*sqrt(t)*(Mdot/rhoa)^0.25, Mdot=U^2*pi/4=0.785 -> L=2.82 sqrt(t).
Cercano: L ~ 0.5 U t (Cossali). Salidas: resultados/freejet_*.csv/png + tiempos.
"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from jet_cfd import MACJet

OUT = pathlib.Path(__file__).parent.parent/"resultados"; OUT.mkdir(exist_ok=True)

def run(dx, t_end=12.0, label=""):
    Lx, Lr = 24.0, 6.0
    nx, nr = int(Lx/dx), int(Lr/dx)
    t0=time.time(); m=MACJet(nx,nr,Lx,Lr,axisym=True,nu=1e-3)
    mask=(m.rc>=0.)&(m.rc<=0.6)
    prof=0.5*(1-np.tanh((m.rc[mask]-0.5)/max(1.4*dx,0.07)))
    dt=0.15*dx/1.4; rows=[]; Qinjected=0.0
    nsteps=int(t_end/dt)
    for n in range(nsteps):
        t=n*dt; ramp=min(1.0, t/0.5)
        Uin=ramp*ramp*(3-2*ramp)
        m.step(dt,inlet_u=Uin*prof,inlet_mask=mask,inlet_s=1.0)
        Qinjected+=Uin*math.pi*0.25*dt
        if n%10==0 or n==nsteps-1:
            Lt,mt,_=m.diagnostics()
            # volumen trazador axisimetrico: 2pi * sum(s * r_c) * dx*dr
            Vt=2*math.pi*float(np.sum(m.s*m.rc[None,:]))*m.dx*m.dr
            rows.append((round(t,3),round(float(Lt),3),round(Vt,4),round(Qinjected,4)))
    wall=time.time()-t0
    print(f"{label} dx={dx} nx={nx} nr={nr} pasos={nsteps} tiempo={wall:.1f}s")
    return rows, wall, m

allrows={}
for dx,label in [(0.1,"gruesa"),(0.05,"media"),(0.0333,"fina")]:
    try:
        rows,wall,m = run(dx,label=label)
    except FloatingPointError as e:
        print(f"  {label} dx={dx}: FALLO documentado ({e}) - no se reporta curva")
        with open(OUT/f"freejet_{label}.csv","w",newline="") as f:
            w=csv.writer(f); w.writerow(["t","Ltip_d","V_trazador","V_inyectado"]); w.writerow(["FALLO","","",""])
        continue
    allrows[label]=(rows,wall)
    with open(OUT/f"freejet_{label}.csv","w",newline="") as f:
        w=csv.writer(f); w.writerow(["t","Ltip_d","V_trazador","V_inyectado"]); w.writerows(rows)
    # exponente tardio t in [5,12]
    tt=np.array([r[0] for r in rows]); LL=np.array([r[1] for r in rows])
    sel=(tt>=5)&(LL>0)
    if sel.sum()>3:
        b=np.polyfit(np.log(tt[sel]),np.log(LL[sel]),1)[0]
        print(f"  exponente L~t^b (t>=5): b={b:.3f} (HO lejano: 0.5)")
fig,ax=plt.subplots(figsize=(7,4.4))
tt=np.linspace(0.1,12,200)
ax.plot(tt,2.82*np.sqrt(tt),"k--",label="Hill-Ouellette lejano (C=3)")
ax.plot(tt,0.5*tt,"k:",label="cercano 0.5Ut")
for lab,(rows,_) in allrows.items():
    ax.plot([r[0] for r in rows],[r[1] for r in rows],label=f"CFD {lab}")
ax.set_xlabel("t (d/U)"); ax.set_ylabel("Ltip/d"); ax.grid(alpha=.3); ax.legend(); ax.set_title("Starting jet axisimetrico: penetracion CFD vs correlaciones")
fig.tight_layout(); fig.savefig(OUT/"fig_freejet.png",dpi=150)
print("OK ->",OUT)
