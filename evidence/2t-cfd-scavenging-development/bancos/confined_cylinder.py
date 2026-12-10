"""Banco 2 (confinado) + Banco 3 (cilindro slice 2D rig) + barrido de angulos.

Confinado (planar): caja Lx x 4, chorro centrado a la izquierda, salida a la derecha
(banda central). Mide llegada del trazador a la salida y cortocircuito vs Lj libre HO.
Cilindro slice: rectangulo 5.6x5, dos transfers inferiores (parches con direccion
impuesta: v=U cos a, u en fila inferior = -/+ U sin a hacia el centro), escape superior
central. Rig: SR=VolInyectado/VolDominio; SE=trazador/V; pureza de salida por flujo.
Angulos a (desde la vertical, hacia dentro) = 0, 20, 40 grados. Sin piston movil.
Salidas: resultados/confinado_*.csv, cilindro_*.csv, figuras.
"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from jet_cfd import MACJet
OUT = pathlib.Path(__file__).parent.parent/"resultados"; OUT.mkdir(exist_ok=True)

def smooth_prof(rc, c0, c1, w=0.07):
    return 0.5*(np.tanh((rc-c0)/w)-np.tanh((rc-c1)/w))

# ---------- Banco confinado ----------
print("== Chorro confinado planar ==")
fig,axs=plt.subplots(1,3,figsize=(13,3.6))
conf_rows=[]
for ax,Lx in zip(axs,[5.,10.,20.]):
    dx=0.05; nx=int(Lx/dx); nr=int(4/dx)
    out_mask=(smooth_prof(np.arange(nr)*dx+dx/2,1.5,2.5)>0.5)
    m=MACJet(nx,nr,Lx,4.,axisym=False,nu=1e-3,outlet_right=out_mask)
    mask=(m.rc>=1.3)&(m.rc<=2.7); prof=smooth_prof(m.rc[mask],1.5,2.5)
    dt=0.15*dx/1.4; tarr=[]; sc=np.zeros(2)  # [in, out] tracer acumulado
    t0=time.time(); arrival=None
    for n in range(int(30/dt)):
        t=n*dt; ramp=min(1.,t/0.5); Uin=ramp*ramp*(3-2*ramp)
        m.step(dt,inlet_u=Uin*prof,inlet_mask=mask,inlet_s=1.0)
        sc[0]+=float(np.sum(m.u[0,mask]*prof))*dt*m.dr/1.0*0+Uin*float(np.sum(prof))*m.dr*dt
        out_f=m.u[-1,:]; sc[1]+=float(np.sum(out_f[out_mask]*m.s[-1,out_mask]))*m.dr*dt
        if arrival is None and np.max(m.s[-1,out_mask])>0.05: arrival=t
        if n%50==0: tarr.append((round(float(t),3),round(float(sc[1]/max(sc[0],1e-9)),4)))
    LjHO=2.82*math.sqrt(18)  # planar: solo referencia de escala (HO es axisimetrico)
    print(f"  Lx={Lx}: llegada t={arrival} cortocircuito_final={sc[1]/max(sc[0],1e-9):.3f} ({time.time()-t0:.0f}s)")
    conf_rows.append([Lx,arrival,round(float(sc[1]/max(sc[0],1e-9)),4),round(float(sc[0]),3),round(float(sc[1]),3)])
    ax.imshow(m.s.T,origin='lower',extent=[0,Lx,0,4],aspect='auto',vmin=0,vmax=1,cmap='viridis')
    ax.set_title(f"Lx={Lx} trazador final"); ax.set_xlabel("x"); ax.set_ylabel("y")
with open(OUT/"confinado_resumen.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["Lx_caja","t_llegada_salida","fraccion_cortocircuito","trazador_in","trazador_out"]); w.writerows(conf_rows)
fig.tight_layout(); fig.savefig(OUT/"fig_confinado.png",dpi=150)

# ---------- Banco cilindro slice ----------
print("== Cilindro slice rig ==")
W,H=5.6,5.0; dx=0.04; nx=int(W/dx); nr=int(H/dx); Vdom=W*H
def run_cyl(alpha_deg, wex=1.2, label=""):
    a=math.radians(alpha_deg)
    out_top=(m_xc>=W/2-wex/2)&(m_xc<=W/2+wex/2) if False else None
    return None
m_xc=(np.arange(nx)+0.5)*dx
results={}
fig,ax=plt.subplots(figsize=(7,4.4))
for alpha in (0.,20.,40.):
    a=math.radians(alpha)
    out_top=((m_xc>=W/2-0.6)&(m_xc<=W/2+0.6))
    m=MACJet(nx,nr,W,H,axisym=False,nu=1e-3,outlet_right=np.zeros(nr,bool),outlet_top=out_top)
    # parches de transfer: centros x=0.7 y 4.9, ancho 1.0
    p1=(m.xc>=0.2)&(m.xc<=1.2); p2=(m.xc>=W-1.2)&(m.xc<=W-0.2)
    vin=np.zeros(nx); vin[p1]=math.cos(a); vin[p2]=math.cos(a)
    profb=np.ones(nx)
    dt=0.15*dx/1.6; rows=[]; Vin=0.; Tout=0.; t0=time.time()
    # caudal: 2 parches * ancho1.0 * cos(a) * U(=1.2)
    U=1.2; Q=2*1.0*U*math.cos(a)
    tend=2.0*Vdom/Q
    for n in range(int(tend/dt)):
        t=n*dt; ramp=min(1.,t/0.4); rr=ramp*ramp*(3-2*ramp)
        vb=vin*U*rr
        m.step(dt,inlet_bottom=vb,inlet_s_bottom=1.0)
        # direccion horizontal impuesta en la fila inferior (caras u de la fila 0)
        p1f=(m.xf>=0.2)&(m.xf<=1.2); p2f=(m.xf>=W-1.2)&(m.xf<=W-0.2)
        m.u[:,0]=np.where(p1f,-U*rr*math.sin(a),m.u[:,0]); m.u[:,0]=np.where(p2f,U*rr*math.sin(a),m.u[:,0])
        m.u[0,:]=0.
        Vin+=Q*rr*dt
        out_f=m.v[:,-1]; Tout+=float(np.sum(out_f[out_top]*m.s[:,-1][out_top]))*dx*dt
        if n%60==0:
            SR=Vin/Vdom; SE=float(np.sum(m.s))*dx*dx/Vdom
            pur=float(np.sum(out_f[out_top]*m.s[:,-1][out_top])/max(np.sum(out_f[out_top]),1e-12))
            rows.append((round(float(SR),4),round(SE,4),round(pur,4)))
    print(f"  alpha={alpha}: {time.time()-t0:.0f}s filas={len(rows)} SE(SR=1)~{rows[len(rows)//2] if rows else None}")
    results[alpha]=rows
    with open(OUT/f"cilindro_alpha{int(alpha)}.csv","w",newline="") as f:
        w=csv.writer(f); w.writerow(["SR","SEv","pureza_salida"]); w.writerows(rows)
    ax.plot([r[0] for r in rows],[r[1] for r in rows],label=f"alpha={alpha:.0f}° (SEv)")
    ax2=ax.twinx()
    if alpha==20.:
        ax2.imshow(m.s.T,origin='lower',extent=[0,W,0,H],aspect='auto',vmin=0,vmax=1,cmap='viridis',alpha=0.0)
ax.plot([0,2],[1-math.exp(-0),0],"k-")  # marcador
ax.set_xlabel("SR"); ax.set_ylabel("SEv"); ax.grid(alpha=.3); ax.legend(); ax.set_title("Cilindro slice rig: SEv(SR) vs angulo de transfer")
fig.tight_layout(); fig.savefig(OUT/"fig_cilindro.png",dpi=150)
print("OK ->",OUT)
