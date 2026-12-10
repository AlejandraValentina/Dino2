"""Chorro libre v2: rejilla dx y tend por argumentos. Uso: python freejet_v2.py <dx> <tend> <tag>"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from jet_cfd2 import MACJet2
OUT = pathlib.Path(__file__).parent.parent/"resultados"
dx=float(sys.argv[1]); tend=float(sys.argv[2]); tag=sys.argv[3]
Lx,Lr=45.,6.; nx,nr=int(Lx/dx),int(Lr/dx)
t0=time.time(); m=MACJet2(nx,nr,Lx,Lr,axisym=True,nu=1e-3)
mask=(m.rc>=0.)&(m.rc<=0.6); prof=0.5*(1-np.tanh((m.rc[mask]-0.5)/0.07))
dt=0.15*dx/1.4; rows=[]; Qin=0.
for n in range(int(tend/dt)):
    t=n*dt; ramp=min(1.,t/0.5); Uin=ramp*ramp*(3-2*ramp)
    m.step(dt,inlet_u=Uin*prof,inlet_mask=mask,inlet_s=1.0)
    Qin+=Uin*math.pi*0.25*dt
    if n%20==0:
        Lt,mt,clip=m.diagnostics()
        ax=np.where(m.s[:,0]>0.05)[0]; La=m.xc[ax.max()] if len(ax) else 0.
        rows.append((round(float(t),3),round(float(Lt),3),round(float(La),3),round(mt,4),round(Qin*2*math.pi,4),f"{m.balance_residual():.1e}",f"{clip:.1e}"))
print(f"dx={dx} tend={tend} total={time.time()-t0:.0f}s umax={m.u.max():.2f}")
tt=np.array([r[0] for r in rows]); L1=np.array([r[1] for r in rows])
for tmin in (5,10,20):
    sel=(tt>=tmin)&(L1>0)
    if sel.sum()>4:
        b,c=np.polyfit(np.log(tt[sel]),np.log(L1[sel]),1)
        print(f"  exponente t>={tmin}: b={b:.3f} coef={math.exp(c):.2f} (HO 0.5/2.82)")
with open(OUT/f"freejet_v2_{tag}.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["t","Ltip_d","Laxis05_d","masa_trazador_pesada_r","inyectado_2piQ","balance_residual","clip_mass"]); w.writerows(rows)
fig,ax=plt.subplots(figsize=(7,4.4))
tth=np.linspace(0.1,tend,200); ax.plot(tth,2.82*np.sqrt(tth),"k--",label="HO 2.82√t"); ax.plot(tth,0.5*tth,"k:",label="0.5Ut")
ax.plot(tt,L1,label=f"CFD v2 dx={dx}"); ax.plot(tt,[r[2] for r in rows],label="Laxis05")
ax.set_xlabel("t"); ax.set_ylabel("L/d"); ax.grid(alpha=.3); ax.legend(); ax.set_title(f"Starting jet v2 dx={dx}")
fig.tight_layout(); fig.savefig(OUT/f"fig_freejet_v2_{tag}.png",dpi=150)
print("OK")
