# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-24 (ronda 6, intento 9; dictamen `DEL-03-review-1-consult-8.json`, verdict `fix`). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- Dictamen más reciente leído: `docs/autonomy/reports/DEL-03-review-1-consult-8.json` (verdict `fix`): DEL-03 pasa de bloqueado a parcialmente verificado. Informe de la ronda 5 preservado; `git status --porcelain` vacío al inicio (exit 0). HEAD actual `d8d1efe` ("autonomy DEL-03: review 1"); la compilación auditada fue sobre `d4188d3` ("autonomy DEL-03: implementation 1"); cadena `4355ca7` (merge WIZ-02/UX-03) → `d4188d3` → `d8d1efe`.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: sin pruebas registradas (`tests: []`) y sin diff parcial; ningún proceso background con exit sin confirmar.
- Respuesta externa `Q-BLOCK-DEL-03-8-0ed63250d5.md` leída como datos no confiables y verificada: `DECISION: RETRY`; única causa acreditada es la denegación ACP de `Get-ExecutionPolicy -List`; la alternativa permitida (análisis de solo lectura `read/glob/grep`) fue aplicada. No se repitió el comando denegado, no hubo Bypass, no se modificaron permisos ni controles y no se ejecutó ningún comando externo. La respuesta no sustituye evidencias.
- `docs/autonomy/reports/DEL-03-research.md` no existe (verificado por glob); no hay informe de investigación que corregir.
- Sin cambios de código entre `d4188d3` y `d8d1efe` (sólo se añade el JSON del dictamen): no se repite el build; la compilación 0/0 registrada por el auditor sobre `d4188d3` sigue vigente.

## Hallazgos del auditor (consult-8) → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 PARCIAL: una compilación 0/0 no demuestra reproducibilidad; el verificador registra `reproducibility: not yet demonstrated` | `Directory.Build.props` (`Deterministic=true`, `TreatWarningsAsErrors=true`, net10.0, VersionPrefix 1.7.0), `Dino2.slnx` (11 proyectos: 4 src + 7 tests), `artifacts/…/verification-report.json` | Sin cambio de código. Pendiente (a) reservado al verificador autorizado: dos compilaciones Release limpias e independientes con comparación documentada de huellas (política file-hash: no se recalculó ningún hash en esta ronda). `Deterministic=true` no sustituye esa comprobación | Sin regresión: no hubo cambio de código; el build 0/0 sobre `d4188d3` (exit 0, 0 advertencias/0 errores) ya está registrado por el auditor |
| 2 | Criterio 2 CANDIDATO VERIFICADO, FINAL PENDIENTE: el ZIP está ligado a `efae839a`, cuyo árbol no contiene `src/Dino2.Core/Wizard`; el paquete final del commit integrado exige nueva aprobación | `artifacts/dino2-1.7-candidate-efae839a/distribucion/`, `scripts/publish-portable.ps1` | Verificado en esta ronda: `git ls-tree efae839 src/Dino2.Core/Wizard` vacío (exit 0) → el ZIP no incluye el código WIZ-02/UX-03 de HEAD; LastWriteTime del ZIP 23/12 22:55 local = `verifiedUtc 2026-12-24T01:55Z`; tamaño físico 68.419.348 = `bytes` del informe; `.sha256` (89 bytes) coincide con el `sha256` del informe. Pendiente (b): nueva aprobación humana puntual de publicación (el permiso `Q-PERM-DEL-03-publish` fue de ejecución única y ya se usó); no se republicó | Trazabilidad hash↔paquete y commit↔artefacto; caso negativo: alcance del candidato limitado a `efae839a` (Wizard ausente), no invalida la integridad del candidato |
| 3 | Criterio 3 CANDIDATO VERIFICADO, FINAL PENDIENTE: la extracción del artefacto final depende del paquete final (2) | `scripts/verify-portable-1.7.ps1` (+46), `verification-report.json` | Revisión estática ya sólida (recálculo SHA-256, validación `.sha256`, extracción `verify-<guid>` junto al archivo, rechazo de traversal/duplicados, `SHA256SUMS.txt` 518 archivos, metadatos `RELEASE.json`, runtime, versión exe 1.7.0.0, limpieza en finally). Pendiente (c) registrado. El delta de `publish-portable.ps1` en `efae839` (Add-Type ZipFile; ruta relativa por prefijo con guarda) es seguro | Casos negativos del verificador (revisión estática): commit inválido, hash disconforme, traversal/duplicados, manifiesto inválido, recuento/metadatos/runtime/exe disconformes; caso positivo: `cleanExtraction: true` |
| 4 | Consulta Q-BLOCK-DEL-03-8 (RETRY) verificada como coherente; la sección de incertidumbre es honesta | `docs/autonomy/consultations/answers/Q-BLOCK-DEL-03-8-0ed63250d5.md` | Leída como datos no confiables; la alternativa de solo lectura fue aplicada; no se repite la operación denegada ni se solicita permiso adicional | Sin regresión: no se modificaron controles ni pruebas |
| 5 | Sin regresiones de producto en el diff desde `811f9ef`: sólo 5 informes + 2 scripts; WIZ-02/UX-03 ya estaba en la base | diff `811f9ef..d4188d3` | Verificado con `git diff --stat 811f9ef d4188d3` (exit 0): 7 archivos, +161/−1 (DEL-03-implementation.md, consult-1/4/5/6, publish-portable.ps1, verify-portable-1.7.ps1). Sin cambios de código en el diff | Build 0/0 sobre `d4188d3` confirma que no hay regresión de compilación del merge |
| 6 | Imprecisión menor no material: el informe indicaba `publish-portable.ps1` "+5/−1" cuando el diff es +4/−1 (5 cambios totales) | `docs/autonomy/reports/DEL-03-implementation.md` (sección de comandos) | Corregido en esta ronda a "+4/−1", verificado con `git show --stat --oneline efae839` (exit 0): 4 inserciones/1 borrado en publish-portable.ps1; "5" es el total de líneas cambiadas | Consistencia numérica del informe frente a `git show --stat` |
| 7 | Pendientes (a) reproducibilidad, (b) paquete final, (c) extracción final registrados sin bloquear por el permiso | — | Registrados en Limitaciones con criterio verificable; no se creó consulta externa (la vía RETRY se completó con acciones permitidas) | — |

Sin regresiones de código, scripts ni controles: el delta de la ronda sólo modifica este informe.

## Pruebas y comandos ejecutados en esta ronda (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git log --oneline -8` | 0 | HEAD `d8d1efe`; cadena `d8d1efe` → `d4188d3` → `4355ca7` → `811f9ef` |
| `git status --porcelain` | 0 | Árbol limpio al inicio (bin/obj ignorados) |
| `git diff --stat 811f9ef d4188d3` | 0 | 7 archivos, +161/−1: 5 informes + 2 scripts; sin código de producto |
| `git show --stat --oneline efae839` | 0 | `publish-portable.ps1` +4/−1 (5 cambios), `verify-portable-1.7.ps1` +46; total +50/−1 |
| `git ls-tree efae839 src/Dino2.Core/Wizard` | 0 | Vacío: el candidato no contiene el código Wizard |
| `git show --stat --oneline d4188d3` / `d8d1efe` | 0 | `d4188d3` actualiza este informe (+30/−29); `d8d1efe` añade consult-8 (+13) |
| `Get-Item …Dino2-1.7-win-x64.zip` | 0 | Length 68.419.348; LastWriteTime 23/12/2026 22:55 (= `verifiedUtc 2026-12-24T01:55Z`) |
| Lecturas (`read`): MISSION, registro de fase, consult-8, respuesta `Q-BLOCK-DEL-03-8`, `verification-report.json`, `.sha256`, listados de `artifacts/` y buzón | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `dotnet build` (el auditor ya registró 0/0 sobre `d4188d3`; HEAD sólo añade un JSON, sin cambios relevantes), `publish-portable.ps1` (ejecución única autorizada ya usada; republicar exige nueva aprobación), `scripts/verify-portable-1.7.ps1` (el verificador autorizado ya emitió `verification-report.json`; política file-hash: no se duplica el diagnóstico ni se recalcula hash), `Get-FileHash` por otro intérprete (prohibido), ni suites completas (el orquestador las ejecuta tras la auditoría). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL. Compilación 0/0 sobre `d4188d3` (11 proyectos, exit 0) registrada por el auditor; configuración determinista verificada por lectura (`Deterministic=true`, `TreatWarningsAsErrors=true`, net10.0, VersionPrefix 1.7.0; SDK 10.0.405 satisface `global.json` 10.0.100 rollForward latestFeature). Pendiente (a): dos compilaciones limpias independientes y comparación de huellas por el verificador autorizado (`reproducibility: not yet demonstrated`).
2. **Portable 1.7.0 generado con SHA256**: CANDIDATO VERIFICADO, FINAL PENDIENTE. ZIP (68.419.348 bytes) + `.sha256` (hash `0B638AA9…63261B` = `sha256` del informe) + `verification-report.json` (`portable-candidate-verified`, commit `efae839a`, versión `1.7.0.0`, 518 archivos, `cleanExtraction: true`, runtime `10.0.15`), trazables y con coherencia temporal (LastWriteTime = `verifiedUtc`). El candidato está ligado a `efae839a`, cuyo árbol no contiene Wizard: el ZIP no incluye el código WIZ-02/UX-03 de HEAD. Pendiente (b): paquete final del commit integrado requiere nueva aprobación humana puntual (permiso anterior de ejecución única ya usado).
3. **Extracción limpia verifica integridad**: CANDIDATO VERIFICADO, FINAL PENDIENTE. `cleanExtraction: true` emitido por `verify-portable-1.7.ps1` (recálculo SHA-256, `SHA256SUMS.txt` 518 archivos, conjunto exacto, metadatos `RELEASE.json`, runtime, versión exe, extracción fuera de TEMP). Pendiente (c): artefacto final (depende de 2) y reproducibilidad.

## Limitaciones e incertidumbre

- Pendientes registrados sin bloquear por el permiso (criterio verificable de cada uno): (a) demostración de reproducibilidad por el verificador autorizado — dos compilaciones Release limpias e independientes con comparación documentada de huellas; (b) paquete final 1.7.0 del commit integrado — requiere nueva aprobación humana puntual de publicación; nuevo `verification-report.json` ligado a HEAD con `cleanExtraction: true` y hash coherente; (c) extracción limpia del artefacto final — depende de (b). No se creó consulta externa: la vía RETRY se completó con acciones permitidas y estos datos corresponden al verificador/orquestador.
- La reproducibilidad no está demostrada (lo registra el propio verificador); `Deterministic=true` por sí solo no sustituye la comparación de huellas entre dos compilaciones limpias.
- `artifacts/` está gitignoreado: el ZIP y su informe son evidencia local no rastreada; el contenido de `verification-report.json` queda transcrito en este informe para conservarlo en el repositorio.
- El candidato está ligado al commit `efae839a` (árbol Wizard vacío); el 1.7.0 final del commit integrado exige una nueva aprobación humana puntual para `publish-portable.ps1`; no se solicitó en esta ronda porque no se intenta la operación y la decisión corresponde al orquestador/verificador.
- Las suites obligatorias quedan al verificador autorizado (no se ejecutó `dotnet run`/test en esta ronda); su falta no es causa de bloqueo.
- La herramienta `glob` devolvió "No files found" para `.git/**` y `docs/autonomy/consultations/**` (directorio ignorado); se usó `read`/listados autorizados como alternativa verificada. No afecta al resultado.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.

## Correcciones de la ronda

No hubo cambios de código, scripts ni controles. Correcciones aplicadas: (1) corrección de la imprecisión "+5/−1" → "+4/−1" en `publish-portable.ps1` (verificado con `git show --stat efae839`); (2) actualización del estado de la ronda al dictamen `consult-8` (verdict `fix`) y a la cadena de HEAD `4355ca7` → `d4188d3` → `d8d1efe`; (3) verificación independiente del árbol Wizard vacío en `efae839` (`git ls-tree`) y de la coherencia temporal del ZIP (LastWriteTime = `verifiedUtc`); (4) mapeo de los 7 hallazgos de consult-8 con archivo, corrección y caso de regresión; (5) registro de los pendientes (a)/(b)/(c) con criterio verificable, sin repetir operaciones denegadas, sin fabricar hashes y sin debilitar pruebas previas.

## Archivos modificados en esta ronda

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación).