import csv, os
HERE = os.path.dirname(__file__)
rows = list(csv.DictReader(open(os.path.join(HERE, "results.csv"), encoding="utf-8", errors="replace")))
bank = {8500: 12.957, 11500: 21.345, 13500: 18.211}  # X30 Senior Fig.10 digitised (kW)
print(f"{'variant':16s} {'rpm':6s} {'Pshaft':>8s} {'err%':>7s} {'PI':>8s} {'DR':>6s} {'TE':>6s} {'SE':>6s} {'trap_mg':>8s} {'ret_mg':>7s} {'lateMax':>16s} {'minFace':>15s} {'perErr':>9s}")
for r in rows:
    if not r["p_shaft_w"]:
        print(f"{r['variant']:16s} {r['rpm']:6s}  {r['status']}"); continue
    rpm = int(r["rpm"]); p = float(r["p_shaft_w"]) / 1000
    err = 100 * (p - bank[rpm]) / bank[rpm]
    print(f"{r['variant']:16s} {rpm:6d} {p:8.3f} {err:+7.2f} {float(r['pi_w'])/1000:8.3f} "
          f"{float(r['delivery_ratio']):6.3f} {float(r['trapping_efficiency']):6.3f} {float(r['scavenging_efficiency']):6.3f} "
          f"{float(r['fresh_trapped_kg'])*1e6:8.2f} {float(r['fresh_exhaust_return_kg'])*1e6:7.2f} "
          f"{float(r['exh_face_max_late_kpa']):7.1f}@{float(r['exh_face_max_late_angle']):6.1f} "
          f"{float(r['exh_face_min_kpa']):7.1f}@{float(r['exh_face_min_angle']):6.1f} {float(r['periodic_error']):9.2e}")
# deltas vs A1-exh0
print("\nDeltas vs historic (A1-exh0), % in shaft power / trapped fresh:")
base = {(r["variant"], r["rpm"]): r for r in rows}
for r in rows:
    b = base.get(("A1-exh0", r["rpm"]))
    if not b or not r["p_shaft_w"] or r["variant"] == "A1-exh0": continue
    dp = 100 * (float(r["p_shaft_w"]) / float(b["p_shaft_w"]) - 1)
    dt = 100 * (float(r["fresh_trapped_kg"]) / float(b["fresh_trapped_kg"]) - 1)
    print(f"{r['variant']:16s} {r['rpm']:6s} dP={dp:+.3f}% dTrap={dt:+.3f}%")
