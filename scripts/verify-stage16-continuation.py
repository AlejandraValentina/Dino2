"""Check Windows CLI continuation against an uninterrupted physical run."""
from argparse import ArgumentParser
import json
from pathlib import Path
import signal
import subprocess
from time import monotonic, sleep


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proposals(output):
    return [line for line in output.splitlines() if line.startswith("evaluations=")]


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("cli", type=Path)
    parser.add_argument("campaign", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--publication", action="store_true", help="Interrupt after the diagnostic checkpoint.")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    cli = str(args.cli.resolve())
    original = args.campaign.resolve()
    campaign = read(original)
    campaign["configurationFile"] = str((original.parent / campaign["configurationFile"]).resolve())
    campaign["resumeFrom"] = None
    campaign["starts"] = 3
    campaign["maximumEvaluations"] = 48
    case = output / "campaign.json"
    case.write_text(json.dumps(campaign, indent=2), encoding="utf-8")

    def run(label, command, expected=(0, 3)):
        target = output / f"{label}.json"
        result = subprocess.run([cli, command, str(case), str(target)], capture_output=True, text=True, errors="replace")
        log = result.stdout + result.stderr
        if result.returncode not in expected and result.stderr.strip().casefold() == "access to the path is denied.":
            retry_target = output / f"{label}-retry.json"
            retry = subprocess.run([cli, command, str(case), str(retry_target)], capture_output=True, text=True, errors="replace")
            log += "\nTRANSIENT_ACCESS_DENIED_RETRY\n" + retry.stdout + retry.stderr
            result, target = retry, retry_target
        (output / f"{label}.log").write_text(log, encoding="utf-8")
        assert result.returncode in expected, (label, result.returncode, result.stderr)
        return result, target

    reference, reference_path = run("reference", "--calibrate-physical")
    interrupted_path = output / "interrupted.json"
    with subprocess.Popen([cli, "--calibrate-physical", str(case), str(interrupted_path)],
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace") as process:
        prefix = []
        for line in process.stdout:
            prefix.append(line)
            if line.startswith("evaluations=8 "):
                process.kill()
                break
        process.wait(timeout=30)
    (output / "interrupted.log").write_text("".join(prefix), encoding="utf-8")
    checkpoint = Path(str(interrupted_path) + ".checkpoint.json")
    snapshot = read(checkpoint)
    completed = snapshot["completedEvaluations"]
    assert 8 <= completed < 48 and not interrupted_path.exists()
    assert snapshot["continuationState"]["search"]["pending"] is not None
    assert proposals("".join(prefix)) == proposals(reference.stdout)[:8]

    def resume(label, source, expected, input_case=case):
        target = output / f"{label}.json"
        result = subprocess.run([cli, "--continue-physical", str(input_case), str(target), str(source)],
                                capture_output=True, text=True, errors="replace")
        log = result.stdout + result.stderr
        if result.returncode not in expected and result.stderr.strip().casefold() == "access to the path is denied.":
            retry_target = output / f"{label}-retry.json"
            retry = subprocess.run([cli, "--continue-physical", str(input_case), str(retry_target), str(source)],
                                   capture_output=True, text=True, errors="replace")
            log += "\nTRANSIENT_ACCESS_DENIED_RETRY\n" + retry.stdout + retry.stderr
            result, target = retry, retry_target
        (output / f"{label}.log").write_text(log, encoding="utf-8")
        assert result.returncode in expected, (label, result.returncode, result.stderr)
        return result, target

    continued, continued_path = resume("continued", checkpoint, (0, 3))
    assert proposals(continued.stdout) == proposals(reference.stdout)[completed:]
    left, right = read(reference_path), read(continued_path)
    assert left["solverEvaluations"] == right["solverEvaluations"]
    for key in ("evaluations", "starts", "weightedObjective", "parameters", "budgetExhausted"):
        assert left["optimization"][key] == right["optimization"][key], key

    truncated = output / "truncated.checkpoint.json"
    truncated.write_bytes(checkpoint.read_bytes()[: len(checkpoint.read_bytes()) // 2])
    resume("truncated-rejected", truncated, (1,))
    campaign["observations"][0]["standardUncertainty"] *= 2
    incompatible = output / "incompatible-campaign.json"
    incompatible.write_text(json.dumps(campaign, indent=2), encoding="utf-8")
    rejected, _ = resume("incompatible-rejected", checkpoint, (1,), input_case=incompatible)
    assert "observations/sigmas" in rejected.stderr
    cancel_path = output / "cancelled.json"
    with subprocess.Popen([cli, "--calibrate-physical", str(case), str(cancel_path)],
                          stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace",
                          creationflags=subprocess.CREATE_NEW_PROCESS_GROUP) as process:
        messages = []
        for line in process.stdout:
            messages.append(line)
            if line.startswith("evaluations=5 "):
                process.send_signal(signal.CTRL_BREAK_EVENT)
                break
        messages.append(process.communicate(timeout=30)[0])
        assert process.returncode == 130
    (output / "cancelled.log").write_text("".join(messages), encoding="utf-8")
    cancelled = read(Path(str(cancel_path) + ".checkpoint.json"))
    assert cancelled["completedEvaluations"] >= 5 and not cancel_path.exists()
    summary = {"committedBeforeKill": completed, "objectiveEvaluations": left["optimization"]["evaluations"],
               "solverRuns": left["solverEvaluations"], "objective": left["optimization"]["weightedObjective"],
               "continuedSequenceMatches": True, "truncatedAndIncompatibleRejected": True,
               "committedAtCancellation": cancelled["completedEvaluations"]}

    if args.publication:
        search_target = output / "finished-search.json"
        search_checkpoint = Path(str(search_target) + ".checkpoint.json")
        with subprocess.Popen([cli, "--calibrate-physical", str(case), str(search_target)],
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace") as process:
            messages = []
            for line in process.stdout:
                messages.append(line)
                if line.startswith(f"evaluations={summary['objectiveEvaluations']} "):
                    process.kill()
                    break
            process.wait(timeout=30)
        (output / "finished-search.log").write_text("".join(messages), encoding="utf-8")
        search_snapshot = read(search_checkpoint)["continuationState"]
        assert search_snapshot["search"]["pending"] is None and not search_target.exists()
        assert search_snapshot["finalEvaluation"] is None

        diagnostic_target, diagnostic_checkpoint = search_target, search_checkpoint
        if search_snapshot["diagnosticFit"] is None:
            diagnostic_target = output / "diagnostic-kill.json"
            diagnostic_checkpoint = Path(str(diagnostic_target) + ".checkpoint.json")
            with (output / "diagnostic-kill.log").open("w", encoding="utf-8") as log:
                with subprocess.Popen([cli, "--continue-physical", str(case), str(diagnostic_target), str(search_checkpoint)],
                                      stdout=log, stderr=subprocess.STDOUT, text=True) as process:
                    # With the search complete, the first new checkpoint is the durable diagnostic.
                    # Check existence only, so Windows never has to replace an open file.
                    deadline = monotonic() + 180
                    while process.poll() is None and not diagnostic_checkpoint.exists() and monotonic() < deadline:
                        sleep(.004)
                    if process.poll() is None:
                        process.kill()
                    process.wait(timeout=30)
        saved_diagnostic = read(diagnostic_checkpoint)["continuationState"]
        assert saved_diagnostic["diagnosticFit"] is not None
        assert saved_diagnostic["finalEvaluation"] is None and not diagnostic_target.exists()

        post_diagnostic, post_diagnostic_path = resume("post-diagnostic", diagnostic_checkpoint, (0, 3))
        assert not proposals(post_diagnostic.stdout)
        finalized = read(post_diagnostic_path)
        assert finalized["optimization"] == saved_diagnostic["diagnosticFit"]
        assert finalized["solverEvaluations"] == saved_diagnostic["solverEvaluations"] + finalized["finalSolverRuns"]
        assert finalized["solverEvaluations"] == left["solverEvaluations"]

        publication_checkpoint = Path(str(post_diagnostic_path) + ".checkpoint.json")
        republished, republished_path = resume("republished", publication_checkpoint, (0, 3))
        assert not proposals(republished.stdout)
        published_again = read(republished_path)
        for key in ("optimization", "finalRuns", "solverEvaluations", "searchSolverRuns", "diagnosticSolverRuns", "finalSolverRuns"):
            assert published_again[key] == finalized[key], key
        summary.update(diagnosticCheckpointReused=True, finalCheckpointReused=True,
                       committedBeforePublication=saved_diagnostic["solverEvaluations"])

    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
