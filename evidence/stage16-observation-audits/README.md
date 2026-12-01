# Stage 16 observation-contract counterexamples

These checks use the archived independent audit fixtures and synthetic solver runs. They are software acceptance evidence only, not engine measurements.

| Counterexample | Archived result before the fix | Result after the fix |
|---|---|---|
| Transfer pressure | `campanas/auditoria-transfer/truth.json` reports both `cylinder_pressure_pa` and `transfer_pressure_pa` as 75,134.5875611784 Pa at 5,000 RPM and 140°. SHA-256: `7435A70016FFB690F5A3B9375A0C54952336E483B9631E52E007FD38A50AE319`. | [transfer-unavailable-after.log](transfer-unavailable-after.log) records `ObservableUnavailable`. The 0D observation operator has no branch/position transfer tap; the value is not replaced with cylinder pressure. |
| 4T network wall heat | `campanas/auditoria-calor-red/truth.json` reports 0 J for cylinder 1. SHA-256: `4CFCC2B9CA50A0CD4F7F69C650B4D4B79C5F7F076AADD9E39B43F9C232281AE3`. | [multi-4t-wallheat-truth.json](multi-4t-wallheat-truth.json) reports 150.69535702438918 J from the integrated cylinder trace; solver state remains periodic. |
| Physical sensor plane | `campanas/auditoria-plano/truth.json` was generated with `plano-fisicamente-incompatible`; the former DTO ignored that property. SHA-256: `CBF7A35C1F6266FADC7AA13A3FC318E5D8893491F7AC1976926F339A4F35D362`. | [arbitrary-plane-rejected-after.log](arbitrary-plane-rejected-after.log) records rejection before evaluation. |

`tests/Dino2.Tests` now runs these cases: an absent transfer tap must not produce a value, a parallel valid 6,000 RPM run remains in the failure record when the 5,000 RPM transfer channel is unavailable, the completed 5,000 RPM solver run is retained, arbitrary planes are rejected, and network wall heat is nonzero. The generated heat fixture and all its inputs are identified in the truth file.

The observation JSON requires specimen, installation, session, condition, channel, plane, clock, PMS, cycle, reduction, SI unit and standard uncertainty. Transfer pressure additionally requires branch, face and direction. The current physical operator only accepts `solver-derived` planes. An experiment cannot be admitted by declaring that label; its sensor plane and reduction still need to map to an implemented operator.

## Auditoría final-r1 · portable extraído

La auditoría anterior apuntaba a `^\d+ RPM`, pero el estado accesible es `11/11 RPM · …`. Con la expresión compatible se auditó el Desktop del portable en una extracción nueva: inicio 964 ms, 4T 2447 ms, 2T 9441 ms, capturas de 4T/2T/Otto generadas y proceso finalizado. La discrepancia fue el matcher del script, no una diferencia funcional del ejecutable ni un agotamiento del tiempo de simulación.

La aceptación científica del portable queda delimitada: fue verificado por hashes y se ejecutaron CLI acústica Eindhoven (estimación reproducida), térmica analítica, mapa Cd sintético y recuperación física F sintética. Estas ejecuciones comprueban capacidades software; no identifican un motor experimental.
