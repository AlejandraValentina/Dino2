"""Transfer-duct wall friction on the root-cause transfer-1D X30 config.

Secondary study (changes scavenging closure vs the historic config, so
compare only wall=null vs wall=20um within this config): branches are
45/45/40 mm ducts; wall friction there is the transfer-duct effect that
the historic aggregate (0D nozzle) model cannot represent at all.
"""
import csv, json, os, subprocess, tempfile, time
HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
CLI = os.path.join(ROOT, "src", "Dino2.Cli", "bin", "Release", "net10.0", "Dino2.Cli.exe")
BASE = os.path.join(ROOT, "evidence", "experimental-validation-13", "x30-root-cause", "transfer-1d-scavenging-input.json")
TMP = tempfile.mkdtemp(prefix="x30trans-")
rows = []
for um in (0, 20, 50):
    for rpm in (11500, 13500):
        d = json.load(open(BASE))
        c = d["project"]["current"]
        c["speeds"] = {"start": rpm, "end": rpm, "step": 500}
        for p in c["independentTransfers"]["paths"]:
            p["geometry"]["wall"] = None if um == 0 else {"roughnessM": um * 1e-6, "temperatureK": None}
        cfg = os.path.join(TMP, "cfg.json"); json.dump(d, open(cfg, "w"))
        curva = os.path.join(TMP, "c.csv")
        p = subprocess.run([CLI, "--2t", cfg, curva, os.path.join(TMP, "t.csv"), os.path.join(TMP, "p.csv")],
                           capture_output=True, text=True, timeout=1800)
        row = dict(variant=f"T1d-wall{um}", rpm=rpm, rc=p.returncode)
        if os.path.exists(curva):
            lines = [l for l in open(curva, encoding="utf-8", errors="replace") if not l.startswith("#")]
            if len(lines) >= 2:
                r = list(csv.DictReader(lines))[0]
                for k in ["status", "p_shaft_w", "pi_w", "delivery_ratio", "trapping_efficiency",
                          "fresh_trapped_kg", "fresh_exhaust_return_kg", "periodic_error"]:
                    row[k] = r.get(k, "")
        print(row, flush=True); rows.append(row)
with open(os.path.join(HERE, "transfers-results.csv"), "w", newline="") as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
print("wrote transfers-results.csv")
