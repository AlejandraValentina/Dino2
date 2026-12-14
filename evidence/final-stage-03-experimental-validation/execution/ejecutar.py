"""Ejecuta la campaña sobre el CLI Release, preservando las entradas de la etapa 2."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import csv
import hashlib
import json
from pathlib import Path
import subprocess
from time import perf_counter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
FROZEN = ROOT / "evidence/final-stage-02-physical-consolidation/implementation"
SOLVER = "60e8c4e3dd9f5617f98238f611fd0bbf0127c61c"
BIN = ROOT / "src/Dino2.Cli/bin/Release/net10.0"
DOTNET = ROOT / ".tools/dotnet/dotnet.exe"
TCC = ROOT / "evidence/experimental-validation-13/tcc-iii/engine.json"
X30 = ("senior", "junior")


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def write_json(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(line for line in stream if not line.startswith("#")))


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def prepare(source, dest, rpm, change=None):
    project = load(source)
    c = project["project"]["current"]
    if rpm is not None:
        assert rpm in range(c["speeds"]["start"], c["speeds"]["end"] + 1, c["speeds"]["step"])
        c["speeds"].update(start=rpm, end=rpm)
    if change is not None:
        change(c)
    write_json(dest, project)
    return dest


class Runner:
    def __init__(self, out):
        self.out = out.resolve()
        self.out.mkdir(parents=True, exist_ok=True)
        self.binaries = {path.name: sha(path) for path in sorted(BIN.glob("Dino2.*.dll"))}
        self.cli = BIN / "Dino2.Cli.dll"
        assert self.cli.name in self.binaries

    def run(self, group, case, source, rpm=None, change=None, mode="2t"):
        run = self.out / group / case
        run.mkdir(parents=True, exist_ok=True)
        config = run / "proyecto.json"
        if rpm is not None or change is not None:
            prepare(source, config, rpm, change)
        else:
            config.write_bytes(source.read_bytes())
        inputs = {"solver_commit": SOLVER, "binaries": self.binaries,
                  "source": source.relative_to(ROOT).as_posix(), "source_sha256": sha(source),
                  "project_sha256": sha(config), "mode": mode}
        metadata = run / "corrida.json"
        if metadata.exists():
            saved = load(metadata)
            if saved["inputs"] == inputs and all((run / f).is_file() and sha(run / f) == digest
                                                 for f, digest in saved["outputs"].items()):
                return run
            raise ValueError(f"La corrida existente difiere de la entrada o binario solicitado: {run}")
        curve = run / "curva.csv"
        trace = run / "traza.csv"
        commands = [f"--{'4t' if mode == '4t' else '2t'}", str(config), str(curve)]
        if mode in ("cart", "cart-trace", "4t"):
            commands.append(str(trace))
        if mode == "cart":
            commands.append(str(run / "presion.csv"))
        before = perf_counter()
        result = subprocess.run([str(DOTNET), str(self.cli), *commands], capture_output=True, cwd=ROOT)
        wall = perf_counter() - before
        (run / "stdout.txt").write_bytes(result.stdout)
        (run / "stderr.txt").write_bytes(result.stderr)
        status = None
        if curve.exists():
            row = read_csv(curve)[0]
            status = row.get("status") or ("periodic" if result.returncode == 0 else "failed")
        if status is None:
            raise RuntimeError(f"{case}: CLI rc={result.returncode}, ver {run / 'stderr.txt'}")
        write_json(metadata, dict(inputs=inputs, outputs={p.name: sha(p) for p in run.iterdir()
                                                        if p.is_file() and p != config},
                                  returncode=result.returncode, wall_s=wall, status=status))
        print(f"{group}/{case}: {status}, {wall:.1f} s", flush=True)
        return run


def source(name):
    return FROZEN / "entradas" / (name + ".json")


def tasks_a(runner, pool):
    jobs = [pool.submit(runner.run, "A", name, source(name), mode="cart")
            for name in ("cartwright-d-24", "cartwright-c-24", "cartwright-d-24-plateau")]
    jobs.append(pool.submit(runner.run, "A", "tcc-iii", TCC, mode="4t"))
    coarse = (6500, 7500, 8500, 9500, 10500, 11500, 12500, 13500, 14500, 15500, 16000)

    def x30_job(label, rpm):
        return pool.submit(runner.run, "A", f"x30-{label}-{rpm}", source(f"x30-{label}-24"), rpm)

    jobs += [x30_job(label, rpm) for rpm in coarse for label in X30]
    for job in jobs:
        job.result()
    measured = read_csv(ROOT / "evidence/real-engines/x30-measured.csv")
    windows = set()
    for label in X30:
        observed = [r for r in measured if r["engine"].lower() == label]
        bank_peak = max(observed, key=lambda r: float(r["bank_power_kw"]))
        simulated = [r for rpm in coarse for r in read_csv(runner.out / "A" / f"x30-{label}-{rpm}" / "curva.csv")
                     if r["status"] == "periodic"]
        candidate_peaks = [int(bank_peak["rpm"])]
        if simulated:
            candidate_peaks.append(int(max(simulated, key=lambda r: float(r["p_shaft_w"]))["rpm"]))
        for peak in candidate_peaks:
            windows.update(r for r in (peak - 500, peak, peak + 500)
                           if 6500 <= r <= 16000 and r not in coarse)
    jobs = [x30_job(label, rpm) for rpm in sorted(windows) for label in X30]
    for job in jobs:
        job.result()


def set_value(section, name, value):
    def update(config):
        config[section][name] = value
    return update


def add_value(section, name, delta):
    def update(config):
        config[section][name] += delta
    return update


def scale_value(section, name, factor):
    def update(config):
        config[section][name] *= factor
    return update


def yamaha6(config):
    config["blair1990Scavenging"] = "Yamaha6"


def tcc_refine(config):
    config["solver"].update(maximumStepDeg=.25, relativeTolerance=5e-8, periodicTolerance=2.5e-7)


def ducts_48(config):
    config["intakeDuct"]["cells"] = 48
    config["expansion"]["cells"] = 128


def tasks_b(runner, pool):
    # Completes and verifies the baseline before creating any diagnostic variant.
    tasks_a(runner, pool)
    jobs = [pool.submit(runner.run, "B", name, source(name), mode="cart")
            for name in ("cartwright-c-48", "cartwright-d-48", "cartwright-d-48-plateau")]
    for label in X30:
        for rpm in (8500, 11500, 14500):
            jobs.append(pool.submit(runner.run, "B", f"x30-{label}-{rpm}-48", source(f"x30-{label}-48"), rpm))
        curve = [read_csv(p / "curva.csv")[0] for p in (runner.out / "A").glob(f"x30-{label}-*")]
        peak = max((r for r in curve if r["status"] == "periodic"), key=lambda row: float(row["p_shaft_w"]))
        rpm = int(peak["rpm"])
        if rpm not in (8500, 11500, 14500):
            jobs.append(pool.submit(runner.run, "B", f"x30-{label}-{rpm}-48",
                                    source(f"x30-{label}-24"), rpm, ducts_48))
    cart_d = source("cartwright-d-24-plateau")
    for variant, change in (
        ("perfil-yamaha6", yamaha6),
        ("avance-mas2", add_value("combustion", "advanceDeg", 2)),
        ("hohenberg-mas10pct", scale_value("thermal", "hohenbergMultiplier", 1.1)),
        ("cd-transfer-menos005", add_value("transfer", "cd", -.05)),
        ("cd-transfer-mas005", add_value("transfer", "cd", .05)),
        ("presion-cola-mas3pct", scale_value("tail", "pressurePa", 1.03)),
    ):
        jobs.append(pool.submit(runner.run, "B", f"cartwright-d-{variant}", cart_d,
                                change=change, mode="cart-trace"))
    x30 = source("x30-senior-24")
    for variant, change in (
        ("perfil-yamaha6", yamaha6),
        ("avance-mas2", add_value("combustion", "advanceDeg", 2)),
        ("cd-transfer-menos005", add_value("transfer", "cd", -.05)),
        ("cd-transfer-mas005", add_value("transfer", "cd", .05)),
        ("admisión-mas10pct", scale_value("intakeDuct", "lengthM", 1.1)),
    ):
        jobs.append(pool.submit(runner.run, "B", f"x30-senior-11500-{variant}", x30, 11500, change=change))
    for variant, change in (
        ("refinado", tcc_refine),
        ("pared-exterior", set_value("thermal", "wallTemperatureK", 310.05)),
        ("cd-admision-060", set_value("intakeValve", "dischargeCoefficient", .60)),
        ("cd-escape-060", set_value("exhaustValve", "dischargeCoefficient", .60)),
    ):
        jobs.append(pool.submit(runner.run, "B", f"tcc-iii-{variant}", TCC, change=change, mode="4t"))
    for job in jobs:
        job.result()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("campaign", choices=["A", "B"])
    parser.add_argument("--out", type=Path, default=ROOT / "artifacts/final-stage-03")
    parser.add_argument("--workers", type=int, default=4, choices=range(1, 7))
    args = parser.parse_args()
    subprocess.run(["python", str(FROZEN / "verificar.py")], check=True, cwd=ROOT)
    subprocess.run(["git", "diff", "--exit-code", SOLVER, "--", "src", "Directory.Build.props",
                    "Directory.Build.targets", "global.json"], check=True, cwd=ROOT)
    runner = Runner(args.out)
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        if args.campaign == "A":
            tasks_a(runner, pool)
        else:
            tasks_b(runner, pool)


if __name__ == "__main__":
    main()
