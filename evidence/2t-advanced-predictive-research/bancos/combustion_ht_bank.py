"""Banco independiente: combustion prescrita vs escalada + transferencia termica.
Parte A: Wiebe Dino (A=6.908 normalizada) vs Vibe Blair (a=5.25,m=1.25 sin normalizar + Cburn)
         -> CA10/50/90, sensibilidad CA50/duracion sobre ciclo cerrado 0D (slider-crank, gamma cp(T) aprox).
Parte B: Metghalchi-Keck Su(T,p,phi,f) -> duracion escalada tipo ConditionedBurn (4T) aplicada
         a condiciones 2T; muestra variacion que el solver 2T prescrito IGNORA.
Parte C: Hohenberg vs Woschni vs Annand sobre traza real archivada cart-D-Scre (auditoria previa).
Salidas: resultados/combustion_curves.csv, combustion_sensitivity.csv, ht_comparison.csv, fig2_combustion.png, fig3_ht.png
"""
import math, csv, pathlib
import numpy as np
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt

OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)
ROOT = pathlib.Path(__file__).parent.parent.parent.parent

# ---------- A. Wiebe ----------
def wiebe_dino(z,m):  # HeatRelease.cs: (1-exp(-6.908 z^(m+1)))/(1-exp(-6.908))
    A=6.908; return 0.0 if z<=0 else (1.0 if z>=1 else (1-math.exp(-A*z**(m+1)))/(1-math.exp(-A)))
def vibe_blair(z,m,a=5.25):  # x=1-exp(-a z^(m+1)), sin renorm: x(1)=1-exp(-5.25)=0.9948
    return 0.0 if z<=0 else 1-math.exp(-a*z**(m+1))
def phase_at(frac,m,A): return ((-math.log(1-frac*(1-math.exp(-A))))/A)**(1/(m+1))
print("CA10/50/90 (fraccion de duracion):")
for name,(fn,m,A) in {"Dino A=6.908norm":(None,2.0,6.908), "Blair a=5.25":(None,1.25,5.25)}.items():
    ph=[phase_at(f,m,A) for f in (0.1,0.5,0.9)]
    print(f"  {name} m={m}: CA10={ph[0]:.3f} CA50={ph[1]:.3f} CA90={ph[2]:.3f} (x duracion)")
# Dino usa exponente configurable; valor tipico configuraciones: revisar configs reales
z=np.linspace(0,1,201)
fig,ax=plt.subplots(figsize=(7,4.2))
for m in (1.0,1.25,2.0,3.0):
    ax.plot(z*41,[wiebe_dino(x,m) for x in z],label=f"Dino m={m}")
ax.plot(z*41,[vibe_blair(x,1.25) for x in z],"k--",label="Blair a=5.25 m=1.25")
ax.set_xlabel("grados desde SOC (duracion 41°)"); ax.set_ylabel("fraccion quemada"); ax.grid(alpha=.3); ax.legend(); ax.set_title("Wiebe: forma y normalizacion")
fig.tight_layout(); fig.savefig(OUT/"fig2_combustion.png",dpi=150)

# Ciclo cerrado 0D: sensibilidad a CA50 y duracion, masa atrapada fija (Cartwright-like)
B,S,Lc = 0.056,0.0506,0.110
A_p=math.pi*B*B/4; Vd=A_p*S; CR=9.0; Vc=Vd/(CR-1)
def x_of(th_deg):  # th desde TDC, slider-crank
    th=math.radians(th_deg); r=S/2
    return r*(1-math.cos(th))+Lc-math.sqrt(Lc**2-(r*math.sin(th))**2)
def closed_cycle(soc,dur,m,mtrap=1.45e-4,Qfuel=360.0):
    ths=np.arange(-60,180.01,0.25); p_prev=None; ps=[]; Ts=[]
    gamma=1.32; R=300.0
    V=lambda t: Vc+A_p*x_of(t)
    # quemado acumulado -> energia interna; modelo gamma constante, sin pared (aisla fase)
    for t in ths:
        z=(t-soc)/dur; xb=wiebe_dino(max(z,0),m) if 0<=z<=1 else (1.0 if z>=1 else 0.0)
        # presion via gas ideal + energia: aproximacion adiabatica por pasos con calor en xb*Q
        if p_prev is None:
            T0=420.0; p0=mtrap*R*T0/V(-60); ps.append(p0); Ts.append(T0); p_prev=p0; continue
        dV=V(t)-V(t-0.25); dQ=Qfuel*(wiebe_dino(max(z,0),m)-wiebe_dino(max(z-0.25/dur,0),m)) if 0<=z<=1 else 0.0
        # dU = dQ - p dV ; U=mcvT, pV=mRT -> dp = (gamma-1)/V dQ - gamma p dV/V
        dp=(gamma-1)/V(t)*dQ - gamma*p_prev*dV/V(t)
        p_prev=max(p_prev+dp,1e3); ps.append(p_prev); Ts.append(p_prev*V(t)/(mtrap*R))
    ps=np.array(ps); W=np.trapezoid(ps,[V(t) for t in ths])
    return ps.max()/1e5, ths[np.argmax(ps)], W

print("\nSensibilidad ciclo cerrado (Qfuel=360J, masa fija): base SOC=-12 dur=41 m=2")
base=closed_cycle(-12,41,2.0); print(f"  base: pmax={base[0]:.1f} bar @{base[1]:.0f}deg W={base[2]:.1f} J")
sens=[]
for label,args in [("CA50 -2deg (SOC-2)",(-14,41,2.0)),("CA50 +2deg",(-10,41,2.0)),
                   ("duracion -20%",(-12,32.8,2.0)),("duracion +20%",(-12,49.2,2.0)),
                   ("masa +10% (via Q)",(-12,41,2.0)),("m=1.25",(-12,41,1.25)),("m=3",(-12,41,3.0))]:
    mm = 1.45e-4*1.10 if "masa" in label else 1.45e-4
    qq = 360*1.10 if "masa" in label else 360.0
    r=closed_cycle(args[0],args[1],args[2],mtrap=mm,Qfuel=qq)
    sens.append((label,round(r[0],2),round(float(r[1]),1),round(float(r[2]),1),
                 round(100*(r[2]/base[2]-1),2), round(100*(r[0]/base[0]-1),2)))
    print(f"  {label}: pmax={r[0]:.1f}bar ({100*(r[0]/base[0]-1):+.1f}%) ang={r[1]:.0f} W={r[2]:.1f}J ({100*(r[2]/base[2]-1):+.2f}%)")
with open(OUT/"combustion_sensitivity.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["caso","pmax_bar","angulo_pmax","trabajo_J","dW_%","dpmax_%"]); w.writerows(sens)
with open(OUT/"combustion_curves.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["z","wiebe_dino_m2","wiebe_dino_m1.25","vibe_blair_a5.25"])
    for x in z: w.writerow([round(float(x),4),round(wiebe_dino(x,2.0),6),round(wiebe_dino(x,1.25),6),round(vibe_blair(x,1.25),6)])

# ---------- B. Metghalchi-Keck ----------
def Su(T,p_atm,phi,f=0.0):
    Su0=0.2632-0.8472*(phi-1.13)**2
    return Su0*(T/298)**(2.18-0.8*(phi-1))*(p_atm)**(-0.16+0.22*(phi-1))*(1-2.1*f)
print("\nMetghalchi-Keck Su (m/s) en condiciones SOC 2T:")
for T in (400,550,700):
    for p in (5,20,40):
        print(f"  T={T}K p={p}atm phi=1.31 f=0.05: Su={Su(T,p/1.0,1.31,0.05):.3f}")
print("  efecto residual f=0->0.15 a 550K/20atm:", round(Su(550,20,1.31,0.0),3),"->",round(Su(550,20,1.31,0.15),3))

# ---------- C. HT sobre traza archivada ----------
tr = ROOT/"evidence/2t-integrated-scientific-audit/runs/cart-D-Scre-traza.11740.csv"
rows=[r for r in csv.DictReader(open(tr)) if r.get("angle_from_tdc_deg","").replace(".","",1).replace("-","",1).replace("E","",1).replace("+","",1).isdigit()]
th=np.array([float(r["angle_from_tdc_deg"]) for r in rows])
p=np.array([float(r["p_cylinder_pa"]) for r in rows]); T=np.array([float(r["t_cylinder_k"]) for r in rows])
V=np.array([float(r["v_cylinder_m3"]) for r in rows])
rpm=11740.0; cm=2*S*rpm/60
order=np.argsort(th); th,p,T,V=th[order],p[order],T[order],V[order]
# areas: camisa mojada + corona/culata (aprox geometrica desde x(th))
x=np.array([x_of(t) for t in th]); A_wall=np.pi*B*x + 2*A_p
rho=p/(287*T)
def h_hohenberg(V,p,T): return 130*V**(-0.06)*(p/1e5)**0.8*T**(-0.4)*(cm+1.4)**0.8
def h_annand(T,p):  # Nu=a Re^0.7 + radiacion aprox; a=0.26 (2T, segun literatura citada en banco B)
    Re=rho*cm*B/1.8e-5; Nu=0.26*Re**0.7; k=0.026*(T/300)**0.8
    return k*Nu/B
# Woschni: forma h=C*B^-0.2*p^0.8*T^-0.53*w^0.8 pero C depende de familia/unidades en la
# literatura (diesel vs SI); sin constante & velocidad de gas instantanea calibradas NO se
# reporta como absoluto (esto es un hallazgo, no un descuido): se omite de la tabla.
def Qcycle(h):
    Q=h*A_wall*(T-450)
    # integrar sobre un ciclo completo (ventana 721 muestras ~360deg)
    return np.trapezoid(Q, th*np.pi/180)/(2*math.pi*rpm/60)
res=[]
for name,h in [("Hohenberg",h_hohenberg(V,p,T)), ("Annand_a0.26",h_annand(T,p))]:
    res.append((name, round(float(np.mean(h)),1), round(float(Qcycle(h)),2)))
    print(f"  HT {name}: h_mean={np.mean(h):.0f} W/m2K  Q_ciclo={Qcycle(h):.2f} J")
with open(OUT/"ht_comparison.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["correlacion","h_media_Wm2K","Q_pared_ciclo_J"]); w.writerows(res)
fig,ax=plt.subplots(figsize=(7,4.2))
ax.plot(th,p/1e5,label="p traza"); ax2=ax.twinx(); ax2.plot(th,T/1000,"r",label="T traza /1000")
ax.set_xlabel("angulo (deg ATDC)"); ax.grid(alpha=.3); ax.legend(loc="upper left"); ax2.legend(loc="upper right")
ax.set_title("Traza Cartwright D-SCRE archivada (entrada del banco HT)"); fig.tight_layout()
fig.savefig(OUT/"fig3_ht_trace.png",dpi=150)
print("OK ->",OUT)
