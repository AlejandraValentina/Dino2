"""Extraccion zonal en slice 2D (v2) + confinado v2.
Trazador s=fresco; s2=edad (inicial 100 = residual viejo, inflow 0, fuente +1).
Observables en salida superior: pureza, edad media ponderada, fracciones por bins de edad,
inventario puro (s>0.9) vs mezclado, residual extraido. Angulos alpha=0/20.
"""
import sys, csv, math, time, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from jet_cfd2 import MACJet2
OUT = pathlib.Path(__file__).parent.parent/"resultados"

# --- confinado v2 (planar, paredes no-slip reales ahora) ---
print("== Confinado v2 ==")
def smooth(rc,c0,c1,w=0.07): return 0.5*(np.tanh((rc-c0)/w)-np.tanh((rc-c1)/w))
conf=[]
for Lx in (5.,10.):
    dx=0.05; nx=int(Lx/dx); nr=int(4/dx)
    out_mask=(smooth(np.arange(nr)*dx+dx/2,1.5,2.5)>0.5)
    m=MACJet2(nx,nr,Lx,4.,axisym=False,nu=1e-3,outlet_right=out_mask)
    mask=(m.rc>=1.3)&(m.rc<=2.7); prof=smooth(m.rc[mask],1.5,2.5)
    dt=0.15*dx/1.4; arr=None; sin=0.; sout=0.; t0=time.time()
    for n in range(int(30/dt)):
        t=n*dt; ramp=min(1.,t/0.5); Uin=ramp*ramp*(3-2*ramp)
        m.step(dt,inlet_u=Uin*prof,inlet_mask=mask,inlet_s=1.0)
        sin+=Uin*float(np.sum(prof))*m.dr*dt
        sout+=float(np.sum(m.u[-1,out_mask]*m.s[-1,out_mask]))*m.dr*dt
        if arr is None and np.max(m.s[-1,out_mask])>0.05: arr=t
    print(f"  Lx={Lx}: llegada={arr} cortocircuito={sout/max(sin,1e-9):.3f} ({time.time()-t0:.0f}s) bal={m.balance_residual():.1e}")
    conf.append([Lx,arr,round(sout/max(sin,1e-9),4)])
with open(OUT/"confinado_v2.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["Lx","t_llegada","cortocircuito_frac"]); w.writerows(conf)

# --- cylinder slice con edad ---
print("== Slice cilindro + edad (extraccion zonal) ==")
W,H=5.6,5.0; dx=0.04; nx=int(W/dx); nr=int(H/dx); Vdom=W*H
fig,axs=plt.subplots(1,2,figsize=(11,3.8))
for axi,alpha in enumerate((0.,20.)):
    a=math.radians(alpha)
    m_xc=(np.arange(nx)+0.5)*dx
    out_top=((m_xc>=W/2-0.6)&(m_xc<=W/2+0.6))
    m=MACJet2(nx,nr,W,H,axisym=False,nu=1e-3,outlet_right=np.zeros(nr,bool),outlet_top=out_top)
    m.s2[:]=100.0
    p1=(m.xc>=0.2)&(m.xc<=1.2); p2=(m.xc>=W-1.2)&(m.xc<=W-0.2)
    p1f=(m.xf>=0.2)&(m.xf<=1.2); p2f=(m.xf>=W-1.2)&(m.xf<=W-0.2)
    vin=np.zeros(nx); vin[p1]=math.cos(a); vin[p2]=math.cos(a)
    U=1.2; Q=2*1.0*U*math.cos(a); dt=0.15*dx/1.6; tend=2.0*Vdom/Q
    rows=[]; Vin=0.; age_bins=np.zeros(3); tr_out=0.; res_out=0.; t0=time.time()
    for n in range(int(tend/dt)):
        t=n*dt; ramp=min(1.,t/0.4); rr=ramp*ramp*(3-2*ramp)
        m.step(dt,inlet_bottom=vin*U*rr,inlet_s_bottom=1.0,inlet_s2_bottom=0.0,age_source=1.0)
        m.u[:,0]=np.where(p1f,-U*rr*math.sin(a),m.u[:,0]); m.u[:,0]=np.where(p2f,U*rr*math.sin(a),m.u[:,0]); m.u[0,:]=0.
        Vin+=Q*rr*dt
        vf=m.v[:,-1][out_top]; sf=m.s[:,-1][out_top]; af=m.s2[:,-1][out_top]
        fout=float(np.sum(np.maximum(vf,0)))*dx*dt
        tr_out+=float(np.sum(np.maximum(vf,0)*sf))*dx*dt
        res_out+=float(np.sum(np.maximum(vf,0)*(1-sf)))*dx*dt
        # bins de edad del trazador saliente (ponderados por flujo de trazador)
        wgt=np.maximum(vf,0)*sf*dx*dt
        age_bins[0]+=float(np.sum(wgt[af<1.0])); age_bins[1]+=float(np.sum(wgt[(af>=1.0)&(af<3.0)])); age_bins[2]+=float(np.sum(wgt[af>=3.0]))
        if n%80==0:
            SR=Vin/Vdom; SE=float(np.sum(m.s))*dx*dx/Vdom
            pure=float(np.sum(np.maximum(vf,0)*sf)/max(np.sum(np.maximum(vf,0)),1e-12))
            inv_puro=float(np.sum(m.s>0.9))*dx*dx/Vdom; inv_mez=float(np.sum((m.s>0.1)&(m.s<=0.9)))*dx*dx/Vdom
            rows.append((round(float(SR),4),round(SE,4),round(pure,4),round(inv_puro,4),round(inv_mez,4)))
    print(f"  alpha={alpha}: ({time.time()-t0:.0f}s) SE@SR~1={rows[len(rows)//2]} bins_edad_salida={np.round(age_bins/max(age_bins.sum(),1e-12),3)} res_extraido={res_out/Vdom:.3f}")
    with open(OUT/f"zonal_alpha{int(alpha)}.csv","w",newline="") as f:
        w=csv.writer(f); w.writerow(["SR","SEv","pureza_salida","inv_puro_frac","inv_mezclado_frac"]); w.writerows(rows)
    with open(OUT/f"zonal_alpha{int(alpha)}_resumen.csv","w",newline="") as f:
        w=csv.writer(f); w.writerow(["alpha_deg","frac_trazador_saliente_edad<1","frac_edad_1_3","frac_edad>3","residual_extraido_frac","trazador_saliente_total"])
        w.writerow([alpha]+[round(float(x/max(age_bins.sum(),1e-12)),4) for x in age_bins]+[round(float(res_out/Vdom),4),round(float(tr_out),4)])
    axs[axi].imshow(m.s.T,origin='lower',extent=[0,W,0,H],aspect='auto',vmin=0,vmax=1,cmap='viridis')
    axs[axi].set_title(f"alpha={alpha} trazador final"); axs[axi].set_xlabel("x")
fig.tight_layout(); fig.savefig(OUT/"fig_zonal.png",dpi=150)
print("OK ->",OUT)
