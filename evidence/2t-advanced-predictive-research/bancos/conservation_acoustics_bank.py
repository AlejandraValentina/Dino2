"""Banco de conservacion desde trazas archivadas + tiempos acusticos QUB-SP/Cartwright.
Recalcula INDEPENDIENTE de acumuladores del solver:
 - W = integral p dV (trapezoidal) vs work_cylinder_j del run auditado
 - flujo neto de masa por ciclo (celda cilindro: transfers-escapes) ~ 0 en periodico
 - tiempos de retorno acustico: t=2L/a para tubo QUB-SP (L=5.901 m) y escape Cartwright.
Salida: resultados/conservation.csv
"""
import csv, math, pathlib
import numpy as np
OUT = pathlib.Path(__file__).parent.parent / "resultados"; OUT.mkdir(exist_ok=True)
ROOT = pathlib.Path(__file__).parent.parent.parent.parent
AUD = ROOT/"evidence/2t-integrated-scientific-audit/runs"

def check(name):
    rows=[r for r in csv.DictReader(open(AUD/name)) if r.get("angle_from_tdc_deg","").replace(".","",1).replace("-","",1).replace("E","",1).replace("+","",1).isdigit()]
    th=np.array([float(r["angle_from_tdc_deg"]) for r in rows]); o=np.argsort(th); rows=[rows[i] for i in o]
    p=np.array([float(r["p_cylinder_pa"]) for r in rows]); V=np.array([float(r["v_cylinder_m3"]) for r in rows])
    rpm=float(rows[0]["rpm"]); dth=np.gradient(th)
    W=np.trapezoid(p,V)
    # caudal neto cilindro: transfer - exhaust_out (signos de traza: exhaust negativo = sale)
    tr=np.array([float(r["transfer_kg_s"]) for r in rows]); ex=np.array([float(r["exhaust_out_kg_s"]) for r in rows])
    dt=np.deg2rad(np.gradient(th))/ (2*math.pi*rpm/60)
    mnet=np.trapezoid(tr+ex, th*np.pi/180/(2*math.pi*rpm/60))
    print(f"{name}: W_ind={W:.2f} J  m_neto_ciclo={mnet*1000:.3f} mg  rango_ang={th.min():.0f}..{th.max():.0f}")
    return W, mnet
print("Conservacion recalculada desde trazas (no acumuladores):")
res={}
for n in ["cart-D-Scre-traza.11740.csv","cart-D-Historical-traza.11740.csv","cart-C-Scre-traza.11740.csv"]:
    W,m=check(n); res[n]=(round(float(W),2),round(float(m*1000),3))
print("Referencia auditoria previa: D-SCRE W_cyl=162.0 J, historico=79.0 J; flujos <=0.1 mg")

print("\nTiempos acusticos (a=sqrt(gamma R T)):")
for label,L,T,rpm in [("QUB-SP recto L=5.901m T=293K",5.901,293,None),
                      ("Cartwright escape ~1.1m a 800K",1.1,800,11740),
                      ("Cartwright escape ~1.1m a 500K",1.1,500,11740)]:
    a=math.sqrt(1.4*287*T); t=2*L/a
    extra = f" = {t*6*rpm:.0f} deg de cigueenal a {rpm} rpm" if rpm else " (Blair: pico estacion1 0.00384s, retorno 0.0382s)"
    print(f"  {label}: a={a:.0f} m/s, 2L/a={t*1000:.2f} ms{extra}")
print("  -> QUB-SP: 2L/a con T~293-450K da 17-29 ms; retorno observado 38.2 ms incluye")
print("     valvula, volumen recipiente y reflexiones no ideales: un banco honesto debe fijar")
print("     ley de apertura y T de tubo, no ajustar L/a para casar el retorno.")

with open(OUT/"conservation.csv","w",newline="") as f:
    w=csv.writer(f); w.writerow(["traza","W_independiente_J","flujo_neto_mg_ciclo"])
    for k,v in res.items(): w.writerow([k,v[0],v[1]])
print("OK ->",OUT)
