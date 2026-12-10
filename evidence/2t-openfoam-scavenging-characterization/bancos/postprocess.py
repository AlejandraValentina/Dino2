"""Postproceso de casos OpenFOAM: canal (probes perfil), chorro (penetracion por probes),
cilindro (SEv(SR) desde volIntegrate T, pureza ponderada, cortocircuito integral).
Uso: python postprocess.py <caso>   (caso en E:\\Dino2-CFD\\work\\<caso>)
"""
import sys, math, re, pathlib
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
WORK = pathlib.Path(r"E:\Dino2-CFD\work")
OUT = pathlib.Path(__file__).parent.parent/"resultados"; OUT.mkdir(exist_ok=True)
case = sys.argv[1]; d = WORK/case

def find_dat(case_dir, sub, name):
    cands = sorted((case_dir/"postProcessing"/sub/"0").glob(name+"*.dat"), key=lambda q: q.stat().st_size, reverse=True)
    cands = [c for c in cands if c.stat().st_size>0]
    return cands[0] if cands else None

def read_dat(p):
    rows=[]
    for l in open(p,encoding='utf-8',errors='ignore'):
        parts=l.split()
        if len(parts)>=2:
            try: rows.append((float(parts[0]),float(parts[1])))
            except ValueError: pass
    return np.array(rows) if rows else np.zeros((0,2))

if case=="canal":
    txt=open(d/"postProcessing/probes/0/U",encoding='utf-8').read()
    rows=[]
    for l in txt.splitlines():
        if l.startswith('#') or not l.strip(): continue
        nums=re.findall(r'[-+0-9.eE]+',l); rows.append([float(x) for x in nums])
    a=np.array(rows)  # t + (ux,uy,uz)x15 probes
    pts=a[:,1:].reshape(a.shape[0],15,3); ux=pts[:,:,0]
    prof=ux[-1]  # ultima escritura
    yv=np.array([0.1,0.5,1.0,1.5,1.9]*3).reshape(3,5)
    exact=2*4*yv*(2-yv)/4
    print("canal perfil x=25:",np.round(prof[10:15],3),"exacto:",np.round(exact[2],3))
    np.savetxt(OUT/"canal_perfil.csv", np.column_stack([yv[2],prof[10:15],exact[2]]), delimiter=",", header="y,ux_num,ux_exacta_desarrollada", comments="")
elif case=="chorro":
    txt=open(d/"postProcessing/probes/0/T",encoding='utf-8').read()
    rows=[]
    for l in txt.splitlines():
        if l.startswith('#') or not l.strip(): continue
        rows.append([float(x) for x in re.findall(r'[-+0-9.eE]+',l)])
    a=np.array(rows); tt=a[:,0]; TT=a[:,1:26]
    pen=np.array([np.max(np.where(r>0.05)[0])+1 if np.any(r>0.05) else 0 for r in TT])
    np.savetxt(OUT/"chorro_penetracion.csv", np.column_stack([tt,pen]), delimiter=",", header="t,Ltip_m", comments="")
    print("chorro penetracion (t,L):", list(zip(np.round(tt[::max(1,len(tt)//10)],2), pen[::max(1,len(tt)//10)])))
else:
    # cilindro: volT (volIntegrate), outPur (weightedAverage), outPhi (areaIntegrate phi)
    vol=read_dat(find_dat(d,"volT","volFieldValue"))
    pur=read_dat(find_dat(d,"outPur","surfaceFieldValue"))
    phi=read_dat(find_dat(d,"outPhi","surfaceFieldValue"))
    V=math.pi*0.07**2*0.11; Q=2*0.03*0.028*6.0
    # alinear tiempos (mismo writeInterval en pasos; usar interseccion por tiempo)
    t=vol[:,0]; SE=vol[:,1]/V; SR=Q*t/V
    # pureza y flujo en tiempos propios -> interpolar
    pur_i=np.interp(t,pur[:,0],pur[:,1]) if len(pur) else np.zeros_like(t)
    phi_i=np.interp(t,phi[:,0],phi[:,1]) if len(phi) else np.zeros_like(t)
    # cortocircuito: integral(phi_out * pur * dt) / (Q * t)  (fraccion del fresco inyectado que sale)
    sc=np.zeros_like(t)
    if len(phi)>2:
        integrand=np.maximum(phi_i,0)*np.clip(pur_i,0,1)
        cum=np.concatenate([[0],np.cumsum(0.5*(integrand[1:]+integrand[:-1])*np.diff(t))])
        sc=cum/np.maximum(Q*t,1e-12)
    np.savetxt(OUT/f"{case}_curvas.csv", np.column_stack([t,SR,SE,pur_i,phi_i,sc]), delimiter=",",
               header="t,SR,SEv,pureza_salida,phi_escape_m3s,cortocircuito_acum", comments="")
    fig,ax=plt.subplots(figsize=(7,4.4))
    ax.plot(SR,SE,label="SEv"); ax.plot(SR,np.clip(pur_i,0,1),label="pureza salida"); ax.plot(SR,sc,label="cortocircuito acum.")
    ax.set_xlabel("SR"); ax.grid(alpha=.3); ax.legend(); ax.set_title(f"Cilindro 3D {case} (OpenFOAM)")
    fig.tight_layout(); fig.savefig(OUT/f"fig_{case}.png",dpi=150)
    print(case, "SRmax",round(float(SR.max()),3),"SEv_fin",round(float(SE[-1]),3),"muestras",len(t))
print("OK")
