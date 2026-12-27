# Portable Dino2 2.1.0 Windows x64

Artifact: `artifacts/dino2-2.1.0-final/distribucion/Dino2-2.1.0-win-x64.zip` (local ignored build output).

- SHA-256: `397A940D932C0DBC944E803892DA6C6C6B61058F63291B1609174832B952BA81` (matches `.sha256` sidecar).
- Embedded manifest: 713 file entries; every listed file was hashed after extraction and matched. The ZIP contains 714 entries including the manifest itself.
- Metadata: product 2.1.0.0, Windows x64, self-contained, .NET runtime 10.0.16, source commit `99245c465f0ece9681bc9b272eaa1a9d112f1280`.
- Contents include `Dino2.Desktop.exe`, `Cli/Dino2.Cli.exe`, their runtime files, 2T/4T examples, design request example, docs, license, notices and release metadata.

## Portable verification

```powershell
powershell.exe -NoProfile -File evidence/dino2-2.1/verify-portable.ps1 -ExtractTo artifacts/dino2-2.1.0-final/portable-verify-final
```

Result: `PORTABLE-verify-final.exitcode.txt = 0`; manifest/metadata/runtime checks passed. The extracted CLI saved an example 2T project, reopened it, simulated 4/5/6 krpm and exported curve, three angle traces and exhaust pressure. It then ran the 2T Pareto request: three complete/elegible designs, front `[0,1]`. Evidence and stdout/stderr for these actions are under `artifacts/dino2-2.1.0-final/portable-verify-final/portable-smoke/`.

The extracted Desktop executable started as `Dino2 · 2.1.0.0 · Inicio`, responded to the window close request and exited. Existing Desktop regression passed save/reopen and export checks against the same commit's build. There is no Pareto UI in Desktop yet; the portable optimization entry point is the included CLI.

## Verification history

`PORTABLE-verify.*` records an initial checker mistake: it expected one `trace.csv`, while the pressure-map export correctly wrote one trace file per RPM. The portable simulation itself exited 0 and produced all traces. The final checker uses the documented per-RPM filenames and exited 0. The initial record remains for traceability and does not count as the final checker result.
