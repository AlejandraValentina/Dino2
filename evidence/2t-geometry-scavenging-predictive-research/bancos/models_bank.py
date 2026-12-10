"""Bancos A-D de barrido (rig isobarico + modo motor termodinamico), sin solver Dino.

A Empirico    : Blair90 incremental (publicados SCRE/YAM6; reconstruidos por ajuste B96 en el resto)
B Geometrico  : params = media de la categoria (arquitectura) de las DEMAS familias (LOCO)
C Dinamico    : Lj Hill-Ouellette (C=3, L=C sqrt(t)(Mdot/rho_a)^1/4; cercano lineal 0.5Ut) -> Y,S
D Entrainment : nucleo fc=exp(-1.5 Lj/Lpath) a desplazamiento + intercambio Ricou-Spalding + salida por volumen
Rig: V=1, entrada fresca pura, salida=dVol. Zonas (Vd,Vm,fd,fm). SE=fd+fm.
Motor: V(theta) Cartwright, pulsos transfer/escape prescritos (+retorno), zonas con energia, p comun.
Salidas: resultados/modelos_rig.csv, modelos_motor.csv, fig_modelos.png
"""
import csv, math, pathlib
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
ROOT = pathlib.Path(__file__).parent.parent.parent.parent
OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)
K96 = {r["cylinder"]:(r["architecture"],(float(r["k0"]),float(r["k1"]),float(r["k2"]))) for r in csv.DictReader(open(ROOT/"docs/investigacion/datos-qub/blair-1996-fig3-16.csv"))}
RECON = {r["cylinder"]:(float(r["SRM_reconstr_B90"]),float(r["SCPD_reconstr_B90"])) for r in csv.DictReader(open(OUT/"perfiles_blair.csv"))}
EXACT = {"SCRE":(0.74,0.0),"YAM6":(0.68,0.17)}
NPORT = {"ported_uniflow":1,"2_port_loop":2,"3_port_loop":3,"4_port_deflector":4,"qub_cross":4,"gpb_cross":4,"5_port_loop":5}
def se96(sr,k): return 1-math.exp(k[0]+k[1]*sr+k[2]*sr*sr)
def plan90(sr,srm,scpd):
    srpd=0.0001
    y=1.0 if sr<=srpd else (0.0 if sr>=srm else (sr-srm)/(srpd-srm))
    y=min(1,max(0,y)); s=scpd if sr<=srpd else scpd*(1-sr)/(1-srpd)
    return y,max(0.0,s)
B=0.056; APORT=0.02*B*B
def Lj_HO(t,Uj,Aj,rhoj=1.15,rhoa=0.55):
    dj=math.sqrt(4*Aj/math.pi); Mdot=rhoj*Uj*Uj*Aj
    Lfar=3.0*math.sqrt(max(t,0))*(Mdot/rhoa)**0.25; Lnear=0.5*Uj*t
    return Lnear if Lnear<12*dj else Lfar

def rig_step(model, st, d, sr, t, faminfo, sexp):
    vd,vm,fd,fm = st; arch=faminfo[0]; nport=NPORT[arch]; Aj=nport*APORT
    Uj=45.0; Lj=Lj_HO(t,Uj,Aj); Lpath=B*1.4+B; r=Lj/Lpath
    if model in ("A","B"):
        y,s=plan90(sr,sexp[0],sexp[1]); bypass=s*d; rem=d-bypass; disp=y*rem
        don=fm/vm if vm>0 else 0.; out_f=bypass+don*rem
        vm-=disp; vd+=disp; fd+=disp; fm+=(1-y)*rem-don*rem
    elif model=="C":
        s=min(0.35,max(0.0,(r-0.65)/0.7))*0.35; y=min(1,max(0.,1-r*0.85))*(1-s)
        bypass=s*d; rem=d-bypass; disp=y*rem
        don=fm/vm if vm>0 else 0.; out_f=bypass+don*rem
        vm-=disp; vd+=disp; fd+=disp; fm+=(1-y)*rem-don*rem
    else:  # D
        fc=math.exp(-r*1.5); s=min(0.3,max(0.,(r-0.8)/0.8))*0.3
        bypass=s*d; rem=d-bypass; disp=fc*rem
        vd2=vd+disp; vm2=vm+rem-disp; fd2=fd+disp; fm2=fm+(rem-disp)
        tot=vd2+vm2; fdout=(vd2/tot)*rem; fmout=rem-fdout
        out_f=bypass+(fm2/vm2*fmout if vm2>0 else 0)+(fd2/vd2*fdout if vd2>0 else 0)
        if vd2>0: fd2-=fd2/vd2*fdout
        if vm2>0: fm2-=fm2/vm2*fmout
        vd,vm,fd,fm = vd2-fdout, vm2-fmout, fd2, fm2
        # intercambio de entrainment (volumen igual en ambos sentidos, donantes propios)
        dj=math.sqrt(4*Aj/math.pi); ex=0.32*(Lj/dj)*math.sqrt(0.55/1.15)*rem
        ex=min(ex,0.5*min(vm,vd)) if min(vm,vd)>0 else 0.
        if ex>0:
            a=ex/vm; b=ex/vd; fm,fd = fm*(1-a)+fd*b, fd*(1-b)+fm*a
    return (vd,vm,fd,fm)

def rig_model(model,fam,sexp=None,dsr=0.002,sr_max=2.0):
    st=(0.,1.,0.,0.); sr=0.; t=0.; rows=[]
    nport=NPORT[K96[fam][0]]; dtdsr=(nport*APORT*45.0)/(B**3)
    while sr<sr_max-1e-12:
        d=min(dsr,sr_max-sr); dt=d/dtdsr; t+=dt
        vd,vm,fd,fm=st
        # pureza de salida del paso: reconstruir por balance (salida fresca = entrada - d inventario) salvo D
        before=fd+fm
        st=rig_step(model,st,d,sr,t,K96[fam],sexp)
        sr+=d; vd,vm,fd,fm=st
        out_f = d-(fd+fm-before)  # fresco saliente en el paso (balance exacto, incluye bypass)
        rows.append((sr,fd+fm,out_f/d if d>0 else 0.))
    return rows

def rmse_se(rows,k):
    SR=np.linspace(0.2,1.6,71); xs=np.array([r[0] for r in rows]); ys=np.array([r[1] for r in rows])
    pred=np.interp(SR,xs,ys); true=np.array([se96(s,k) for s in SR])
    return float(np.sqrt(np.mean((pred-true)**2))), float(np.max(np.abs(pred-true)))

print("Rig RMSE SE vs B96 (SR 0.2-1.6). A=exacto/reconstr B=LOCO C=Lj D=entrainment")
rows=[]; curves={}
for fam,(arch,k) in K96.items():
    A=EXACT.get(fam,RECON[fam])
    same=[RECON[f] for f,(a2,_) in K96.items() if a2==arch and f!=fam]
    pool=same if same else [v for f,v in RECON.items() if f!=fam]
    Bp=(float(np.mean([p[0] for p in pool])),float(np.mean([p[1] for p in pool])))
    curves[fam]={}; res={}
    for model,sexp in [("A",A),("B",Bp),("C",None),("D",None)]:
        rr=rig_model(model,fam,sexp); curves[fam][model]=rr; res[model]=rmse_se(rr,k)
    rows.append([fam,arch]+[f"{res[m][0]:.4f}" for m in "ABCD"]+[f"{res[m][1]:.4f}" for m in "ABCD"])
    print(f"  {fam:8s} A:{res['A'][0]:.4f} B:{res['B'][0]:.4f} C:{res['C'][0]:.4f} D:{res['D'][0]:.4f}")
with open(OUT/"modelos_rig.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["familia","arquitectura","RMSE_A","RMSE_B_LOCO","RMSE_C","RMSE_D","maxErr_A","maxErr_B","maxErr_C","maxErr_D"]); w.writerows(rows)
arr=np.array([[float(r[i]) for i in (2,3,4,5)] for r in rows])
print(f"Medias: A={arr[:,0].mean():.4f} B={arr[:,1].mean():.4f} C={arr[:,2].mean():.4f} D={arr[:,3].mean():.4f}")
fig,axs=plt.subplots(2,5,figsize=(13,5),sharex=True,sharey=True)
for ax,(fam,(arch,k)) in zip(axs.flat,K96.items()):
    SR=np.linspace(0,2,101); ax.plot(SR,[se96(s,k) for s in SR],"k-",lw=1.4)
    for model,ls in [("A","-"),("B","--"),("C","-."),("D",":")]:
        rr=curves[fam][model]; ax.plot([r[0] for r in rr],[r[1] for r in rr],ls,lw=1)
    ax.set_title(fam,fontsize=8); ax.grid(alpha=.3); ax.set_xlim(0,2); ax.set_ylim(0,1.05)
fig.suptitle("Rig: SEv(SR) A(solido) B(--) C(-.) D(:) vs B96 (negro)")
fig.tight_layout(); fig.savefig(OUT/"fig_modelos.png",dpi=150)

# --- Modo motor: zonas [fresco,resid,U], cv,cp const; pulsos gaussianos prescritos ---
def engine_mode(model,sexp):
    Bc,Sc,Lc=0.056,0.0506,0.110; Ap=math.pi*Bc*Bc/4; Vd=Ap*Sc; Vc=Vd/8; R=287.; cv=718.; rpm=11740.
    def Vol(th):
        th=math.radians(th); r=Sc/2; x=r*(1-math.cos(th))+Lc-math.sqrt(Lc**2-(r*math.sin(th))**2); return Vc+Ap*x
    def pulse(th,c,w,a): return a*math.exp(-0.5*((th-c)/w)**2)
    zd=[0.,0.,0.]; zm=[0.,1.5e-4,1.5e-4*cv*400]  # todo residual en mezcla
    srp=0.; short=0.; sup=0.; tstart=0.
    for th in np.arange(90,300,0.5):
        dt=0.5/(6*rpm); tstart+=dt; V=Vol(th)
        mtr=pulse(th,165,30,0.20)-pulse(th,282,8,0.030)
        mex=-pulse(th,125,42,0.17)+pulse(th,252,10,0.030)
        if mtr>0:
            Aj=5*APORT; Uj=mtr/(1.15*Aj); Lj=Lj_HO(max(tstart-0.0006,0),max(Uj,1.),Aj); r=Lj/(Bc*2.4)
            if model=="A": y,s=plan90(srp,sexp[0],sexp[1])
            elif model=="C": s=min(0.35,max(0.,(r-0.65)/0.7))*0.35; y=min(1,max(0.,1-r*0.85))*(1-s)
            elif model=="D": y=math.exp(-r*1.5); s=min(0.3,max(0.,(r-0.8)/0.8))*0.3
            else: y,s=0.,0.
            srp+=mtr*dt*287*350/(1.2e5*Vd) if model=="A" else 0.  # dV equiv. a p~1.2bar / Vd
            bypass=s*mtr; short+=bypass*dt; din=mtr-bypass; sup+=din*dt
            zd[0]+=y*din*dt; zd[2]+=y*din*dt*cv*350; zm[0]+=(1-y)*din*dt; zm[2]+=(1-y)*din*dt*cv*350
        elif mtr<0:
            tot=zm[0]+zm[1]; take=min(-mtr*dt,tot)
            if take>0:
                f=zm[0]/tot; e=take/tot; zm[0]-=f*take; zm[1]-=(1-f)*take; zm[2]-=e*zm[2]
        if mex<0:
            out=-mex*dt
            if model=="D":
                tot=zd[0]+zd[1]+zm[0]+zm[1]; wd=(zd[0]+zd[1])/tot if tot>0 else 0.
                for z,frac in ((zd,wd),(zm,1-wd)):
                    m=o=frac*out; o=min(m,z[0]+z[1])
                    if o>0 and z[0]+z[1]>0:
                        mm=z[0]+z[1]; f=z[0]/mm; e=o/mm
                        z[0]-=f*o; z[1]-=(1-f)*o; z[2]-=e*z[2]
            else:
                tot=zm[0]+zm[1]; take=min(out,tot)
                if take>0:
                    f=zm[0]/tot; e=take/tot; zm[0]-=f*take; zm[1]-=(1-f)*take; zm[2]-=e*zm[2]
        elif mex>0:
            zm[1]+=0.9*mex*dt; zm[0]+=0.1*mex*dt; zm[2]+=mex*dt*cv*800
        # trabajo p dV repartido por masa (conservativo total)
        tot=zd[0]+zd[1]+zm[0]+zm[1]
        if tot>0 and th>90:
            Td=zd[2]/((zd[0]+zd[1])*cv) if zd[0]+zd[1]>0 else 350.
            Tm=zm[2]/((zm[0]+zm[1])*cv) if zm[0]+zm[1]>0 else 350.
            p=((zd[0]+zd[1])*Td+(zm[0]+zm[1])*Tm)*R/V; W=p*(Vol(th+0.25)-Vol(th-0.25))
            if zm[0]+zm[1]>0: zm[2]-=W*(zm[0]+zm[1])/tot
            if zd[0]+zd[1]>0: zd[2]-=W*(zd[0]+zd[1])/tot
    trapped=zd[0]+zm[0]
    # balance de trazador: atrapado + cortocircuito + salidas netas = suministro (salidas no trackeadas aqui: reportar cierre parcial)
    return trapped,short,sup
print("\nModo motor (pulsos prescritos tipo Cartwright, NO es el solver Dino):")
mrows=[]
for label,model,sexp in [("A-SCRE","A",EXACT["SCRE"]),("A-YAM6","A",EXACT["YAM6"]),("C","C",None),("D","D",None)]:
    tr,sh,sup=engine_mode(model,sexp)
    mrows.append([label,round(float(tr*1e6),2),round(float(sh*1e6),2),round(float(sup*1e6),2),round(float(tr/sup),3) if sup>0 else 0])
    print(f"  {label}: atrapado={tr*1e6:.2f} mg cortocircuito={sh*1e6:.2f} mg suministro={sup*1e6:.2f} mg TE~atrap/sup={tr/sup:.3f}")
with open(OUT/"modelos_motor.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["modelo","fresco_atrapado_mg","cortocircuito_mg","suministro_neto_mg","TE_aprox"]); w.writerows(mrows)
print("OK ->",OUT)
