from __future__ import annotations
import csv, math
from pathlib import Path

OUT = Path(__file__).resolve().parent
PARAMS = {
    "SCRE": (.74, 0.0, 0.0, 0.0, 1.0),
    "YAM6": (.68, 0.0, .17, 0.0, 1.0),
}

def integrate(p, ds=.001, end=1.4, basic=True):
    srm, srpd, scpd, scat1, ymax = p
    if basic and srpd == 0: srpd = .0001
    if srm <= srpd: srm = srpd + .0001
    n = math.ceil(end / ds - 1e-12)
    sr, vm, vad, vam, eout, bypass_total = 0., 1., 0., 0., 0., 0.
    out = []
    for _ in range(n):
        if sr >= end - 1e-14: break
        d = min(ds, end-sr)
        y = ymax if sr <= srpd else ymax * (sr-srm)/(srpd-srm)
        if sr >= srm: y = 0.
        y = min(1., max(0., y))
        sc = scpd if sr <= srpd else scpd+(scat1-scpd)*(sr-srpd)/(1-srpd)
        sc = max(0., sc)
        dsc = sc*d
        rem = d-dsc
        dvd = y*rem
        dvmix = (1-y)*rem
        if dvd > vm+1e-12 or rem > vm+1e-12:
            raise AssertionError("mixed-volume donor exhausted")
        donor = vam/vm if vm else 0.
        fresh_mix_out = donor*rem
        fresh_out = dsc+fresh_mix_out
        vm -= dvd
        vad += dvd
        vam += dvmix-fresh_mix_out
        eout += fresh_out
        bypass_total += dsc
        sr += d
        fresh = vad+vam
        state = dict(SRv=sr, SEv=fresh, TEv=fresh/sr, exhaust_fresh_purity=fresh_out/d,
                     fresh_volume=fresh, mixed_volume=vm, displacement_volume=vad,
                     cumulative_fresh_exhaust=eout, cumulative_short_circuit=bypass_total,
                     displacement_fraction=y, short_circuit_fraction=sc)
        if min(vm, vad, vam, fresh, eout, bypass_total) < -1e-12:
            raise AssertionError("negative Blair 1990 inventory")
        if abs(vm+vad-1) > 2e-12 or abs(fresh+eout-sr) > 2e-12:
            raise AssertionError("Blair 1990 volume/tracer balance")
        if not -1e-12 <= state["exhaust_fresh_purity"] <= 1+1e-12:
            raise AssertionError("exhaust purity out of bounds")
        out.append(state)
    return out

def write_csv(path, rows):
    with path.open("w", newline="", encoding="utf-8") as f:
        fields=list(dict.fromkeys(k for row in rows for k in row))
        w=csv.DictWriter(f, fieldnames=fields, extrasaction="ignore"); w.writeheader(); w.writerows(rows)

curves=[]
for name,p in PARAMS.items():
    for row in integrate(p): curves.append({"model":name, **{k:f"{v:.10g}" for k,v in row.items()}})
write_csv(OUT/"blair1990-curves.csv",curves)

def b96(name,sr):
    coefs={"SCRE":(.016182,-1.1682,-.28773),"YAM6":(.031655,-1.0587,-.16814)}[name]
    k0,k1,k2=coefs; g=k0+k1*sr+k2*sr*sr; ex=math.exp(g)
    se=1-ex; pi=1+(k1+2*k2*sr)*ex
    return se, se/sr if sr else math.nan, pi

def zonal(ds=.001, end=1.4):
    # Same fixed-state two-zone bank definition recorded in the prior 1996 evidence.
    rpm, angle, tau=8500.,120.,.0004
    duration=angle/(6*rpm); dt=ds/(end/duration)
    jf,jr,bf,br=0.,0.,0.,1.; fresh_in=fresh_out=0.; result=[]
    for i in range(math.ceil(end/ds-1e-12)):
        d=min(ds,end-i*ds); jf+=d; fresh_in+=d
        j=jf+jr; moved=j*(1-math.exp(-dt/tau))
        if j and moved:
            xf=moved*jf/j; xr=moved*jr/j
            jf-=xf; jr-=xr; bf+=xf; br+=xr
        bulk=bf+br; ef=d*bf/bulk; bf-=ef; br-=d-ef; fresh_out+=ef
        sr=(i+1)*ds
        fresh=jf+bf
        result.append(dict(SRv=sr,SEv=fresh,TEv=fresh/sr,exhaust_fresh_purity=ef/d,
                           fresh_volume=fresh,mixed_volume=bf+br,displacement_volume=0.,
                           cumulative_fresh_exhaust=fresh_out,cumulative_short_circuit=0.,
                           displacement_fraction=0.,short_circuit_fraction=0.))
    return result

at={name:{round(r["SRv"],8):r for r in integrate(p)} for name,p in PARAMS.items()}
z={round(r["SRv"],8):r for r in zonal()}
sr_grid=[.25,.5,.75,1.,1.25,1.4]
comparison=[]
for sr in sr_grid:
    for model, state in [(f"Blair1990_{n}",at[n][round(sr,8)]) for n in PARAMS]:
        comparison.append({"model":model,"SRv":sr,**state,"evidence":"ProgList_3.2_theoretical_model"})
    se=-math.expm1(-sr)
    comparison.append({"model":"perfect_mixing","SRv":sr,"SEv":se,"TEv":se/sr,
                       "exhaust_fresh_purity":se,"evidence":"analytic_reference"})
    se=min(sr,1.)
    comparison.append({"model":"perfect_displacement","SRv":sr,"SEv":se,"TEv":se/sr,
                       "exhaust_fresh_purity":0. if sr<1 else 1.,"evidence":"analytic_reference"})
    historical=z[round(sr,8)]
    comparison.append({"model":"dino_historical_zonal_access0_tau0.4ms","SRv":sr,**historical,
                       "evidence":"fixed_state_virtual_zonal_benchmark"})
    for n in ("SCRE","YAM6"):
        se,te,pi=b96(n,sr)
        comparison.append({"model":f"Blair1996_{n}","SRv":sr,"SEv":se,"TEv":te,
                           "exhaust_fresh_purity":pi,"evidence":"published_fit_derived_not_test_points"})
write_csv(OUT/"model-comparison.csv", comparison)

historical=zonal(end=2.0)
extended={name:{round(r["SRv"],8):r for r in integrate(p,end=2.0)} for name,p in PARAMS.items()}
curve_rows=[]
for i in range(1,2001):
    sr=i*.001
    mix=-math.expm1(-sr)
    disp=min(sr,1.)
    curve_rows.append(dict(model="perfect_mixing",SRv=sr,SEv=mix,TEv=mix/sr,
                           exhaust_fresh_purity=mix,displacement_fraction=0,short_circuit_fraction=0))
    curve_rows.append(dict(model="perfect_displacement",SRv=sr,SEv=disp,TEv=disp/sr,
                           exhaust_fresh_purity=0. if sr<1 else 1.,displacement_fraction=1. if sr<1 else 0.,
                           short_circuit_fraction=0))
    for name,p in PARAMS.items():
        row=extended[name][round(sr,8)]
        curve_rows.append(dict(model=f"Blair1990_{name}",**row))
        se,te,pi=b96(name,sr)
        curve_rows.append(dict(model=f"Blair1996_{name}",SRv=sr,SEv=se,TEv=te,
                               exhaust_fresh_purity=pi,displacement_fraction=math.nan,
                               short_circuit_fraction=math.nan))
    row=historical[i-1]
    curve_rows.append(dict(model="dino_historical_zonal_access0_tau0.4ms",**row))
write_csv(OUT/"curve-comparison.csv",curve_rows)

refine=[]
for name,p in PARAMS.items():
    reference=integrate(p,.0001,1.4)[-1]["SEv"]
    for ds in (.01,.005,.002,.001,.0005,.00025):
        rows=integrate(p,ds,1.4)
        refine.append(dict(model=name,delta_SRv=ds,steps=len(rows),SEv_1_4=rows[-1]["SEv"],
                           abs_error_vs_0_0001=abs(rows[-1]["SEv"]-reference),
                           minimum_exhaust_purity=min(r["exhaust_fresh_purity"] for r in rows),
                           maximum_exhaust_purity=max(r["exhaust_fresh_purity"] for r in rows)))
write_csv(OUT/"increment-sensitivity.csv",refine)

regularization=[]
for name,p in PARAMS.items():
    basic=integrate(p,.001,1.4,True)
    conservative=integrate(p,.001,1.4,False)
    regularization.append(dict(model=name,delta_SRv=.001,
        max_abs_fresh_inventory_difference=max(abs(a["fresh_volume"]-b["fresh_volume"]) for a,b in zip(basic,conservative)),
        final_SE_basic=basic[-1]["SEv"],final_SE_SPD_zero=conservative[-1]["SEv"],
        final_SE_difference=basic[-1]["SEv"]-conservative[-1]["SEv"],
        meaning="BASIC SRPD=0.0001 regularization vs direct SRPD=0 limit"))
write_csv(OUT/"regularization-comparison.csv",regularization)

# Points identified by Blair as TEST were digitized from the original printed Fig. 3.17–3.18.
# Approximate reading precision is ±0.02 in efficiency; theory curves are kept in the computed CSV.
test_points=[]
digitized={
 "SCRE": {"SE":[(.25,.27),(.30,.32),(.38,.42),(.48,.53),(.58,.62),(.70,.69),(.80,.74),(.90,.77),(1.0,.80),(1.12,.84),(1.28,.88),(1.55,.90),(1.75,.91)],
          "TE":[(.25,.98),(.38,.91),(.52,.86),(.68,.79),(.84,.75),(1.0,.69),(1.18,.64),(1.38,.59),(1.58,.55),(1.75,.52)]},
 "YAM6": {"SE":[(.30,.25),(.40,.33),(.50,.42),(.60,.49),(.70,.56),(.80,.62),(.90,.67),(1.0,.70),(1.1,.74),(1.2,.78),(1.3,.81),(1.4,.83)],
          "TE":[(.30,.83),(.40,.82),(.50,.84),(.60,.81),(.70,.79),(.80,.76),(.90,.74),(1.0,.70),(1.1,.67),(1.2,.65),(1.3,.62),(1.4,.59)]}}
for name,series in digitized.items():
    for metric,points in series.items():
        for sr,value in points:
            test_points.append(dict(engine=name,metric=metric,SRv=sr,value=value,uncertainty_estimate="±0.02",
                                    provenance="approximate_manual_digitization_fig3.17_3.18_TEST_markers"))
write_csv(OUT/"fig317-318-test-points.csv",test_points)

import matplotlib.pyplot as plt
from collections import defaultdict
group=defaultdict(list)
for r in curve_rows: group[r["model"]].append(r)
fig,axes=plt.subplots(2,3,figsize=(15,8),sharex="col")
metrics=[("SEv","Scavenging efficiency"),("TEv","Trapping efficiency"),
         ("exhaust_fresh_purity","Instantaneous fresh purity at exhaust")]
colors={"perfect_mixing":"#666666","perfect_displacement":"#111111",
        "dino_historical_zonal_access0_tau0.4ms":"#9467bd","Blair1990":"#1f77b4","Blair1996":"#d62728"}
for row,name in enumerate(("SCRE","YAM6")):
    for col,(key,label) in enumerate(metrics):
        ax=axes[row,col]
        for model in ("perfect_mixing","perfect_displacement","dino_historical_zonal_access0_tau0.4ms",
                      f"Blair1990_{name}",f"Blair1996_{name}"):
            vals=group[model]
            ax.plot([r["SRv"] for r in vals],[r.get(key,math.nan) for r in vals],
                    color=colors[model.split("_")[0] if model.startswith("Blair") else model],
                    linestyle="--" if model.startswith("Blair1996") else "-",
                    label=model.replace("_", " "))
        test_metric={"SEv":"SE","TEv":"TE","exhaust_fresh_purity":"Pi"}[key]
        for p in test_points:
            if p["engine"]==name and p["metric"]==test_metric:
                ax.scatter([p["SRv"]],[p["value"]],marker="x",color="#111111",s=22,
                           label="TEST markers, manual digitization" if p["SRv"]==min(x["SRv"] for x in test_points if x["engine"]==name and x["metric"]==p["metric"]) else None)
        ax.set_title(f"{name}: {label}"); ax.set_xlabel("Scavenge ratio SR"); ax.grid(alpha=.25)
        if col==0: ax.set_ylabel("Volume fraction / efficiency")
        ax.set_xlim(0,2.0 if name=="SCRE" else 1.4); ax.set_ylim(-.2,1.05)
handles,labels=axes[0,0].get_legend_handles_labels()
fig.legend(handles,labels,loc="lower center",ncol=3,fontsize=8)
fig.suptitle("Blair 1990 incremental bank and virtual scavenging references")
fig.tight_layout(rect=(0,.12,1,.94))
fig.savefig(OUT/"curvas-comparativas.svg")
fig.savefig(OUT/"curvas-comparativas.png",dpi=180)

print("Blair 1990 virtual bank passed balances, positivity, source parameters, curves, and increment refinement.")
for name in PARAMS:
    final=at[name][1.4]
    print(f"{name}: SE(1.4)={final['SEv']:.6f} TE={final['TEv']:.6f} purity={final['exhaust_fresh_purity']:.6f}; "
          f"TEST markers digitized separately ({sum(p['engine']==name for p in test_points)} points).")
