from __future__ import annotations
import csv, json
from pathlib import Path

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
TARGET={8500,11500,12500,13500}
def read_rows(path: Path):
    with path.open(encoding='utf-8-sig',newline='') as f:
        return [r for r in csv.DictReader(line for line in f if not line.startswith('# provenance='))
                if r.get('rpm','').isdigit()]
def rows(path: Path): return {int(r['rpm']):r for r in read_rows(path)}

with (ROOT/'evidence/experimental-validation-13/x30-comparacion.csv').open(encoding='utf-8-sig',newline='') as f:
    bank={(r['serie'],int(float(r['coordenada']))):float(r['banco']) for r in csv.DictReader(f) if r['coordenada'].replace('.','',1).isdigit()}
geom=json.loads((HERE/'source/X30-Senior-zones.dino2').read_text(encoding='utf-8-sig'))['project']['current']['geometry']
stroke=float(geom['strokeM']); displacement=3.141592653589793/4*float(geom['boreM'])**2*stroke
datasets=[
 ('Senior original',HERE/'reference/Senior-legacy.csv','Senior'),
 ('Senior transfer 1D + zones',HERE/'reference/Senior-zones-legacy.csv','Senior'),
 ('Junior original',HERE/'reference/Junior-legacy.csv','Junior'),
]
out=[]
for label,path,series in datasets:
    for rpm,r in sorted(rows(path).items()):
        if rpm not in TARGET or (series=='Junior' and rpm!=11500): continue
        pi=float(r['pi_w']); legacy=float(r['p_shaft_w'])
        loss_legacy=pi-legacy
        fmep_legacy=loss_legacy*60/rpm/displacement
        fmep_blair=105*stroke*rpm
        loss_blair=fmep_blair*displacement*rpm/60
        bank_kw=bank.get((series,rpm))
        common={'case':label,'series':series,'rpm':rpm,'indicated_power_w':pi,
            'trapped_fresh_mg':float(r['fresh_trapped_kg'])*1e6,
            'scavenging_efficiency':float(r['scavenging_efficiency']),
            'periodic_error':float(r['periodic_error']),'cycles':int(r['cycles']),
            'legacy_fmep_pa':fmep_legacy,'blair_fmep_pa':fmep_blair,
            'legacy_loss_kw':loss_legacy/1000,'blair_loss_kw':loss_blair/1000,
            'legacy_effective_power_w':legacy,'blair_effective_power_w':pi-loss_blair,
            'bank_power_kw':bank_kw,
            'legacy_error_kw':legacy/1000-bank_kw if bank_kw is not None else None,
            'blair_error_kw':(pi-loss_blair)/1000-bank_kw if bank_kw is not None else None,
            'legacy_revision':r.get('numerical_revision','')}
        out.append(common)

# Verify the newly added selector against the already archived independent
# coefficient-substitution run at the same Senior zonal condition.
fresh=rows(HERE/'results/Senior-zones-Blair-11500.csv')[11500]
archived=rows(HERE/'reference/Senior-zones-Blair-legacy.csv')[11500]
for key in ('pi_w','p_shaft_w','fresh_trapped_kg','scavenging_efficiency'):
    a=float(archived[key]); b=float(fresh[key])
    if abs(a-b)>max(1e-8,abs(a)*1e-10): raise SystemExit(f'{key} differs from archived Blair run: {a} vs {b}')
(HERE/'selected-comparison.csv').open('w',newline='',encoding='utf-8').close()
with (HERE/'selected-comparison.csv').open('w',newline='',encoding='utf-8') as f:
    w=csv.DictWriter(f,fieldnames=list(out[0])); w.writeheader(); w.writerows(out)

scav=[]
for name,path in [('Senior zoned baseline',HERE/'reference/Senior-zones-legacy.csv'),
                  ('13500 access 0.5',HERE/'reference/13500-access05.csv'),
                  ('13500 access 1',HERE/'reference/13500-access1.csv'),
                  ('13500 angular-scaled tau',HERE/'reference/13500-tau-angular.csv'),
                  ('8500 angular-scaled tau',HERE/'reference/8500-tau-angular.csv')]:
    for rpm in (8500,11500,12500,13500):
        r=rows(path).get(rpm)
        if r:
            scav.append({'case':name,'rpm':rpm,'status':r['status'],'pi_w':r['pi_w'],'p_shaft_w':r['p_shaft_w'],
                'fresh_trapped_mg':float(r['fresh_trapped_kg'])*1e6,'scavenging_efficiency':r['scavenging_efficiency'],
                'periodic_error':r['periodic_error'],'cycles':r['cycles']})
with (HERE/'scavenging-sensitivity.csv').open('w',newline='',encoding='utf-8') as f:
    w=csv.DictWriter(f,fieldnames=list(scav[0])); w.writeheader(); w.writerows(scav)
summary={'new_selector_status':'PASS','comparison_rows':len(out),'scavenging_sensitivity_rows':len(scav),
 'reference_match_rpm':11500,'reference_match':True,'stroke_m':stroke,'displacement_m3':displacement,
 'formula':'FMEP_blair=105*stroke_m*rpm; work loss is deducted once from cylinder+crankcase indicated cycle work',
 'source_data':'archived X30 digitalized bank and prior simulation outputs; no new scavenging variants'}
(HERE/'analysis-summary.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf-8')
print(json.dumps(summary,indent=2))
