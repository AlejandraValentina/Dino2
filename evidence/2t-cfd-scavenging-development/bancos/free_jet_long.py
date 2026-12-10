"""Chorro axisimetrico largo: transicion campo cercano -> lejano √t (Hill-Ouellette).
dx=0.05, nu=2e-4 (Re_d=5000 + Smagorinsky), Lx=45, t<=30. Umbrales: L01 (s>0.01) y Laxis05.
"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from jet_cfd import MACJet
OUT = pathlib.Path(__file__).parent.parent/"resultados"
dx=0.05; Lx,Lr=45.,6.; nx,nr=int(Lx/dx),int(Lr/dx)
t0=time.time(); m=MACJet(nx,nr,Lx,Lr,axisym=True,nu=1e-3)
t_fac=time.time()-t0
mask=(m.rc>=0.)&(m.rc<=0.6)
prof=0.5*(1-np.tanh((m.rc[mask]-0.5)/0.07))  # perfil suavizado (sin discontinuidad en el borde)
dt=0.15*dx/1.4; rows=[]
for n in range(int(30/dt)):
    t=n*dt; ramp=min(1.,t/0.5); Uin=ramp*ramp*(3-2*ramp)
    m.step(dt,inlet_u=Uin*prof,inlet_mask=mask,inlet_s=1.0)
    if n%20==0:
        Lt,mt,_=m.diagnostics()
        ax=np.where(m.s[:,0]>0.05)[0]; La=m.xc[ax.max()] if len(ax) else 0.
        Vt=2*math.pi*float(np.sum(m.s*m.rc[None,:]))*m.dx*m.dr
        rows.append((round(float(t),3),round(float(Lt),3),round(float(La),3),round(Vt,3)))
print(f"factorizacion Poisson: {t_fac:.1f}s  total {time.time()-t0:.1f}s  filas={len(rows)}")
tt=np.array([r[0] for r in rows]); L1=np.array([r[1] for r in rows]); L5=np.array([r[2] for r in rows])
for nm,L in (("L01",L1),("Laxis05",L5)):
    for tmin in (5,10,15,20):
        sel=(tt>=tmin)&(tt<=30)&(L>0)
        if sel.sum()>4:
            b,c=np.polyfit(np.log(tt[sel]),np.log(L[sel]),1)
            print(f"  {nm} t>={tmin}: exponente b={b:.3f}, coef={math.exp(c):.2f} (HO: b=0.5 coef=2.82)")
with open(OUT/"freejet_largo.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["t","Ltip01_d","Laxis05_d","V_trazador"]); w.writerows(rows)
fig,ax=plt.subplots(figsize=(7,4.4))
tth=np.linspace(0.1,30,200); ax.plot(tth,2.82*np.sqrt(tth),"k--",label="HO lejano 2.82√t")
ax.plot(tt,L1,label="CFD Ltip(s>0.01)"); ax.plot(tt,L5,label="CFD Laxis(s>0.05)")
ax.set_xlabel("t"); ax.set_ylabel("L/d"); ax.grid(alpha=.3); ax.legend(); ax.set_title("Starting jet: transicion cercano→lejano")
fig.tight_layout(); fig.savefig(OUT/"fig_freejet_largo.png",dpi=150)
print("OK")
