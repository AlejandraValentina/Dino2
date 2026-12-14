"""Verifica las huellas congeladas y, opcionalmente, reproduce el banco Cartwright D."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PREDICTIVE = ROOT / "evidence/2t-predictive-solver-development"


def verify_manifest():
    manifest = json.loads((HERE / "MANIFIESTO-VALIDACION.json").read_text(encoding="utf-8"))
    entries = list(manifest["controls"])
    for case in manifest["cases"]:
        assert not case["calibration_runs_during_stage_02"]
        for key in ("configurations", "geometry", "data", "sources"):
            entries.extend(case.get(key, []))
    for entry in entries:
        digest = hashlib.sha256((ROOT / entry["path"]).read_bytes()).hexdigest()
        assert digest == entry["sha256"], entry["path"]
    print(f"MANIFIESTO_SHA256=PASS ({len(set(e['path'] for e in entries))} archivos locales)")


def verify_cartwright(out):
    sys.dont_write_bytecode = True
    spec = importlib.util.spec_from_file_location("predictive_bank", PREDICTIVE / "run_campaign.py")
    bank = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(bank)
    cli = ROOT / "src/Dino2.Cli/bin/Release/net10.0/Dino2.Cli.dll"
    out = out.resolve()
    out.mkdir(parents=True, exist_ok=True)
    variants = ("Scre", "Zonal", "Wiebe")
    references = {row["variant"]: row for row in bank.table(PREDICTIVE / "cartwright.csv")
                  if row["engine"] == "Cartwright-D"}
    with ThreadPoolExecutor(max_workers=3) as pool:
        results = list(pool.map(lambda v: bank.run(("Cartwright-D", 11740, v), out, cli, None), variants))
    for variant, result in zip(variants, results):
        ref = references[variant]
        assert result["status"] == "periodic" and result["returncode"] == 0, result
        assert result["input_sha256"] == ref["input_sha256"], result
        for metric in ("p_shaft_w", "fresh_trapped_kg", "ca50_deg_atdc", "ce_blair"):
            assert math.isclose(float(result[metric]), float(ref[metric]), rel_tol=1e-9), (variant, metric)

    stem = out / "Cartwright-D-11740-Scre"
    row = bank.table(stem.with_suffix(".curve.csv"))[0]
    trace = bank.table(stem.with_suffix(".trace.csv"))
    exhaust = next(d for d in json.loads(row["cd_domain_json"]) if d["face"] == "exhaust")
    queried = [r for r in trace if r["exhaust_map_cd"]]
    outside = sum(int(r["exhaust_map_out_of_domain_samples"]) > 0 for r in queried)
    assert exhaust["queriedSamples"] == len(queried)
    assert exhaust["outsideDomainSamples"] == outside
    assert exhaust["outsideDomainFraction"] == outside / len(queried)
    assert exhaust["plateauUsed"] and .76 <= exhaust["outsideDomainFraction"] <= .79
    for name in ("te_gross_transfer", "te_net_supply", "te_including_exhaust_return", "te_metered"):
        assert row[name] == references["Scre"][name], name
        assert float(row[name]) == float(row["fresh_trapped_kg"]) / float(row[name + "_denominator_kg"]), name

    no_trace = out / "Cartwright-D-11740-Scre.sin-traza.csv"
    subprocess.run([str(ROOT / ".tools/dotnet/dotnet.exe"), str(cli), "--2t",
                    str(stem.with_suffix(".json")), str(no_trace)], check=True)
    assert bank.table(no_trace)[0]["cd_domain_json"] == row["cd_domain_json"]
    print(f"CARTWRIGHT_D=PASS (plateau {outside}/{len(queried)} muestras)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cartwright", type=Path, metavar="CARPETA_DE_SALIDA")
    args = parser.parse_args()
    verify_manifest()
    if args.cartwright is not None:
        verify_cartwright(args.cartwright)
