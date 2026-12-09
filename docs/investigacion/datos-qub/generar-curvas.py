"""Generate published-fit reference curves, NOT raw experimental observations."""
import csv, math
from pathlib import Path
root=Path(__file__).resolve().parent
with (root/'blair-1996-fig3-16.csv').open(encoding='utf-8-sig') as f:
    fits=list(csv.DictReader(f))
rows=[]
for fit in fits:
    a,b,c=[float(fit[k]) for k in ('k0','k1','k2')]
    for i in range(1,41):
        sr=i/20
        e=math.exp(a+b*sr+c*sr**2)
        se=1-e
        te=se/sr
        # Pure fresh incoming flow, constant volume, pressure and temperature.
        purity=1+(b+2*c*sr)*e
        valid=0<=se<=min(sr,1) and 0<=te<=1 and 0<=purity<=1
        rows.append(dict(cylinder=fit['cylinder'],SRv=sr,SEv=se,TEv=te,exhaust_fresh_purity_v=purity,physical_bounds_ok=valid,evidence='derived_from_published_fit',range_not_verified=True))
with (root/'curvas-derivadas.csv').open('w',newline='',encoding='utf-8') as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
print(f'{len(rows)} derived points; {sum(x["physical_bounds_ok"] for x in rows)} pass physical bounds. Validity range not certified.')
