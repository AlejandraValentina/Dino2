"""Banco independiente de barrido (sin solver Dino).
Compara: mezcla perfecta, desplazamiento perfecto, Blair 1996 (K0,K1,K2),
Blair 1990 incremental (SCRE, YAM6, YAM14 derivado) y reparto de salida
en motor sintetico (protegido / masa / volumen / penetracion).
Salida: ../resultados/scavenging_curves.csv, scavenging_outflow.csv, fig1_scanenging.png
"""
import math, csv, pathlib
import numpy as np
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)

# --- Blair 1996 fits (docs/investigacion/05-barrido.md, Blair1996Scavenging.cs) ---
K96 = {"SCRE": (0.016182,-1.1682,-0.28773), "YAM6": (0.031655,-1.0587,-0.16814),
       "YAM12": (-0.014568,-0.84285,-0.28438), "YAM14": (0.029204,-1.0508,-0.34226)}
def se96(sr, k):
    k0,k1,k2 = k; return 1-math.exp(k0+k1*sr+k2*sr*sr)
def purity96(sr,k):
    k0,k1,k2=k; return 1+(k1+2*k2*sr)*math.exp(k0+k1*sr+k2*sr*sr)

# --- Blair 1990 incremental (Prog 3.2): parametros (SRM, SRPD, SCPD, SCAT1, YMAX) ---
def plan90(sr, p):
    srm,srpd,scpd,scat,ymax = p
    srpd = 0.0001 if srpd==0 else srpd
    y = ymax if sr<=srpd else (0.0 if sr>=srm else ymax*(sr-srm)/(srpd-srm))
    y = min(1.0,max(0.0,y))
    s = scpd if sr<=srpd else scpd+(scat-scpd)*(sr-srpd)/(1-srpd)
    return y, max(0.0,s)
def bank90(p, dsr=0.001, sr_max=2.0):
    sr=0.0; vmix=1.0; vdisp=0.0; fmix=0.0; fexh=0.0
    rows=[]
    while sr < sr_max-1e-12:
        d=min(dsr, sr_max-sr); y,s = plan90(sr,p)
        bypass=s*d; rem=d-bypass; disp=y*rem; mixin=(1-y)*rem
        don = fmix/vmix if vmix>0 else 0.0
        fout = bypass + don*rem
        vmix -= disp; vdisp += disp; fmix += mixin - don*rem; fexh += fout; sr += d
        rows.append((sr, vdisp+fmix, fout/d if d>0 else 0.0))
    return rows
P90 = {"SCRE":(0.74,0,0,0,1), "YAM6":(0.68,0,0.17,0,1), "YAM14*":(0.945,0.114,0,0,1)}
# YAM14*: ajuste en familia estandar sobre curva SEv YAM14 (auditoria previa, yam14_bank.py)

SR = np.linspace(0,2.0,401)
fig, ax = plt.subplots(1,2,figsize=(11,4.2))
data={}
for name,k in K96.items():
    se=np.array([se96(s,k) for s in SR]); pu=np.array([purity96(s,k) for s in SR])
    data[f"B96-{name}"]=(se,pu); ax[0].plot(SR,se,label=f"B96 {name}")
    ax[1].plot(SR,pu,label=f"B96 {name}")
for name,p in P90.items():
    r=bank90(p); sr=[x[0] for x in r]; se=[x[1] for x in r]; pu=[x[2] for x in r]
    data[f"B90-{name}"]=(np.array(se),np.array(pu)); ax[0].plot(sr,se,label=f"B90 {name}")
    ax[1].plot(sr,pu,label=f"B90 {name}")
ax[0].plot(SR,1-np.exp(-SR),":k",label="mezcla perfecta"); ax[0].plot(SR,np.minimum(SR,1),"--k",label="despl. perfecto")
ax[0].set_xlabel("SR (delivery ratio volumico)"); ax[0].set_ylabel("SEv"); ax[0].set_title("Eficiencia de barrido SEv(SR)"); ax[0].grid(alpha=.3); ax[0].legend(fontsize=7)
ax[1].set_xlabel("SR"); ax[1].set_ylabel("pureza fresca en escape"); ax[1].set_title("Pureza instantanea de salida"); ax[1].set_ylim(-.1,1.05); ax[1].grid(alpha=.3); ax[1].legend(fontsize=7)
fig.tight_layout(); fig.savefig(OUT/"fig1_scavenging.png",dpi=150)

with open(OUT/"scavenging_curves.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["SR"]+[f"SEv_{k}" for k in data]+[f"purity_{k}" for k in data])
    for i,s in enumerate(SR):
        row=[round(float(s),4)]
        for k,(se,pu) in data.items():
            xs = SR if len(se)==len(SR) else np.array([x[0] for x in bank90(P90[k.split('-',1)[1]])])
            row.append(round(float(np.interp(s,xs,se)),6))
        for k,(se,pu) in data.items():
            xs = SR if len(pu)==len(SR) else np.array([x[0] for x in bank90(P90[k.split('-',1)[1]])])
            row.append(round(float(np.interp(s,xs,pu)),6))
        w.writerow(row)

# --- Reparto de salida en motor sintetico: historial inflow/outflow tipo Cartwright ---
# Ventana angular esquematica: blowdown (solo salida) -> entrega+salida -> cierre.
# Inventarios: desplazamiento (D) y mezcla (M), masa total fija normalizada a 1 al abrir transfers.
# Reglas de salida: protegida (solo M), masa, volumen, penetracion (peso=vol * exp(-Lj/H)).
def outflow_trial(rule, fk=0.95, LjH=0.6):
    # fases: (dSR_in, dOut) en unidades de volumen de referencia
    phases = [(0.0,0.0,0.55),(0.15,0.9,0.30),(0.30,0.7,0.22),(0.35,0.45,0.15),(0.30,0.25,0.10),(0.18,0.05,0.05),(0.0,0.0,0.03)]  # (din, Y, dout); Y decrece con SR como en Blair
    md=mm=0.0; vd=vm=0.0; trapin=0.0
    # estado inicial: todo residual en mezcla
    vm=1.0
    for din,y,dout in phases:
        vd+=y*din; vm+=(1-y)*din; md+=y*din*fk; mm+=(1-y)*din*fk
        # salida
        if vd+vm<=0: continue
        if rule=="protegida": wd=0.0
        elif rule=="masa": wd=md+ (vd-md)  # masa total zona ~ volumen a igual densidad (proxy)
        elif rule=="volumen": wd=vd
        elif rule=="penetracion": wd=vd*math.exp(-LjH)
        else: raise ValueError(rule)
        wm=vm
        if rule=="protegida":
            fd = min(dout, vm)
            # todo sale de mezcla, en proporcion a su pureza
            out_f = mm/vm*fd if vm>0 else 0; mm-=out_f; vm-=fd
        else:
            tot=wd+wm; fd=wd/tot*dout if tot>0 else 0; fm=dout-fd
            if vd>0: md-=md/vd*fd if vd>0 else 0
            if vm>0: mm-=mm/vm*fm if vm>0 else 0
            vd-=fd; vm-=fm
    return md+mm
print("SR=1 comparison (SEv):  [B96 directo; B90 por interpolacion]")
for name,k in K96.items(): print(f"  B96-{name}: SEv={se96(1.0,k):.4f} purity={purity96(1.0,k):.4f}")
for name,pp in P90.items():
    r=bank90(pp); s1=[x for x in r if abs(x[0]-1.0)<0.0006][0]; print(f"  B90-{name}: SEv={s1[1]:.4f} purity={s1[2]:.4f}")
print("Outflow allocation, fresh trapped (normalized, fk=0.95):")
rows=[]
for rule in ["protegida","masa","volumen","penetracion"]:
    for LjH in ([0.0] if rule!="penetracion" else [0.3,0.6,1.2,2.0]):
        v=outflow_trial(rule,LjH=LjH); rows.append((rule,LjH,round(v,4))); print(f"  {rule} Lj/H={LjH}: {v:.4f}")
with open(OUT/"scavenging_outflow.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["regla_salida","Lj_sobre_H","fresco_atrapado_norm"]); w.writerows(rows)
print("OK ->", OUT)
