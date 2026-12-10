"""Bancos canonicos del solver v2 (MACJet2): adveccion, difusion, Poiseuille.
Cada uno con 3 resoluciones y orden observado. Sin clip oculto (ledger). Salidas CSV.
"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
from jet_cfd2 import MACJet2
OUT = pathlib.Path(__file__).parent.parent/"resultados"; OUT.mkdir(exist_ok=True)
rows=[]

def blob(m,x0,y0,sig):
    X,Y=np.meshgrid(m.xc,m.rc,indexing='ij')
    return np.exp(-((X-x0)**2+(Y-y0)**2)/(2*sig**2))

# --- 1. Adveccion pura (Dmol=0, nu=0, Cs=0): difusion numerica desde varianza ---
print("== Adveccion escalar (flujo uniforme U=1) ==")
for dx in (0.1,0.05,0.025):
    Lx,Ly=14.,6.; nx,nr=int(Lx/dx),int(Ly/dx)
    m=MACJet2(nx,nr,Lx,Ly,axisym=False,nu=0.0,Cs=0.0)
    m.s=blob(m,3.,3.,0.5); m0=m.tracer_mass()
    mask=np.ones(nr,bool); dt=0.2*dx
    X,Y=np.meshgrid(m.xc,m.rc,indexing='ij')
    for n in range(int(4.0/dt)):
        m.step(dt,inlet_u=np.ones(nr),inlet_mask=mask,inlet_s=0.0)
    w=m.s
    cx=float(np.sum(w*X)/np.sum(w)); var=float(np.sum(w*(X-cx)**2)/np.sum(w))
    Dnum=(var-0.25)/(2*4.0)
    err_peak=1-float(w.max())
    rows.append(["adveccion",dx,round(cx,3),round(float(w.max()),4),round(Dnum,5),f"{m.balance_residual():.1e}",f"{m.clip_mass:.1e}"])
    print(f"  dx={dx}: centroide={cx:.3f} (exacto 7.0) pico={w.max():.3f} Dnum={Dnum:.5f} bal={m.balance_residual():.1e} clip={m.clip_mass:.1e}")
Dn=[r[4] for r in rows[:3]]
if all(d>0 for d in Dn): print(f"  orden Dnum dx: {math.log(Dn[0]/Dn[1])/math.log(2):.2f}, {math.log(Dn[1]/Dn[2])/math.log(2):.2f}")

# --- 2. Difusion pura de Gaussiano (Dmol conocido) ---
print("== Difusion escalar D=0.01 ==")
D=0.01; sig=0.5; T=2.0
for dx in (0.1,0.05,0.025):
    Lx,Ly=8.,8.; nx,nr=int(Lx/dx),int(Ly/dx)
    m=MACJet2(nx,nr,Lx,Ly,axisym=False,nu=0.0,Cs=0.0,Dmol=D)
    m.s=blob(m,4.,4.,sig)
    dt=0.2*dx*dx/max(D,1e-12)*0.2
    dt=min(dt,0.4*dx*dx/(4*D))
    for n in range(int(T/dt)):
        m.step(dt)  # sin flujo: u=v=0
    X,Y=np.meshgrid(m.xc,m.rc,indexing='ij')
    sexp=sig**2; sexp_t=sexp+2*D*T
    sexact=(sexp/sexp_t)*np.exp(-((X-4)**2+(Y-4)**2)/(2*sexp_t))
    l2=float(np.sqrt(np.mean((m.s-sexact)**2)))
    rows.append(["difusion",dx,round(float(m.s.max()),4),round(float(sexp/sexp_t),4),round(l2,5),f"{m.balance_residual():.1e}",f"{m.clip_mass:.1e}"])
    print(f"  dx={dx}: pico={m.s.max():.4f} exacto={sexp/sexp_t:.4f} L2={l2:.5f}")
errs=[r[4] for r in rows[3:6]]
if all(e>0 for e in errs): print(f"  orden L2 difusion: {math.log(errs[0]/errs[1])/math.log(2):.2f}, {math.log(errs[1]/errs[2])/math.log(2):.2f}")

# --- 3. Poiseuille laminar con fuerza volumica ---
print("== Poiseuille planar (f=0.04, nu=0.01, H=2) ==")
nu=0.01; H=2.0; f=0.04; umax=f*H*H/(8*nu)
for dx in (0.1,0.05,0.025):
    Lx=10.; nx=int(Lx/dx); nr=int(H/dx)
    m=MACJet2(nx,nr,Lx,H,axisym=False,nu=nu,Cs=0.0)
    y=m.rc; prof=umax*4*y*(H-y)/H**2
    m.u[1:-1,:]=prof[None,:]
    mask=np.ones(nr,bool); dt=0.2*dx/max(umax,1e-9)
    for n in range(int(3.0/dt)):
        m.step(dt,inlet_u=prof,inlet_mask=mask,inlet_s=0.0,fx=f)
    umid=0.5*(m.u[nx//2,:]+m.u[nx//2+1,:]) if False else 0.5*(m.u[nx//2,:][:nr]+m.u[nx//2,:][:nr])
    # perfil en centros x: u_celda = promedio de caras
    uc=0.5*(m.u[1:,:]+m.u[:-1,:]) if False else 0.5*(m.u[:-1,:]+m.u[1:,:])
    prof_mid=uc[nx//2,:]
    l2=float(np.sqrt(np.mean((prof_mid-prof)**2)))/umax
    rows.append(["poiseuille",dx,round(float(prof_mid.max()),4),round(float(umax),4),round(l2,5),"",""])
    print(f"  dx={dx}: umax_num={prof_mid.max():.3f} exacto={umax:.3f} errL2rel={l2:.4f} div={np.abs(m.divergence()).max():.1e}")
errs=[r[4] for r in rows[6:9]]
if all(e>0 for e in errs): print(f"  orden Poiseuille: {math.log(errs[0]/errs[1])/math.log(2):.2f}, {math.log(errs[1]/errs[2])/math.log(2):.2f}")

with open(OUT/"canonicos.csv","w",newline="") as fh:
    w=csv.writer(fh); w.writerow(["banco","dx","medida1","exacto","error_o_Dnum","balance_residual","clip_mass"]); w.writerows(rows)
print("OK ->",OUT)
