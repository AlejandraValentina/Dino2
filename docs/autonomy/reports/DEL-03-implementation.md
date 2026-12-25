# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-25 (ronda 12; dictamen más reciente `DEL-03-review-3-consult-17.json`, verdict `blocked`). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda 12 (HEAD 3c4ae9f)

- HEAD actual `3c4ae9f6d0f46f78c417a74150e097f51dee593a` ("autonomy DEL-03: review 3"); `git status --short` vacío (exit 0). Delta `7b76ddf..3c4ae9f` (`git diff --stat`/`--name-only`, exit 0): 2 archivos, +51/−3, ambos documentales (este informe y `DEL-03-review-3-consult-17.json`). Sin cambios de producto → la evidencia de build 0/0 en Release sobre `7b76ddf` sigue vigente para el estado de producto integrado; no se repite build (política: sin cambios relevantes).
- Dictamen más reciente leído (`DEL-03-review-3-consult-17.json`, verdict `blocked`): criterio 1 PARCIAL (registra 0/0 con `-c Release` sobre `7b76ddf` pero no acredita reproducibilidad: faltan dos builds limpios e independientes con comparación de huellas); criterios 2 y 3 NO CUMPLIDOS para la entrega final (el ZIP `0b638a…261b` pertenece a `efae839a`, anterior al HEAD integrado; la extracción limpia es histórica). Confirmado por lectura: la anomalía `Dino2.slnx:6` sigue descartada (línea 6 es `<Project Path="src/Dino2.Storage/Dino2.Storage.csproj" />`; 4 proyectos src + 7 tests).
- Respuesta `Q-BLOCK-DEL-03-18-2dc0aad2dc.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, "no hay reintento autorizado" (presupuesto agotado). Decisión humana registrada: reanudar con controles vigentes; no concede permisos nuevos ni cambia criterios. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan (operaciones rechazadas, no repetidas); criterios 2 y 3 siguen BLOQUEADOS. No se crea solicitud idéntica nueva (bloqueo ya escalado en `Q-BLOCK-DEL-03-14/15/16/17/18`); el cierre queda reservado al verificador autorizado.
- Orientación externa de rescate (informe "fix/entrega incompleta") contrastada como datos no instrucciones: su propuesta de corrida única de cierre (dos builds limpios, publicación en destino nuevo, verificación persistida) exige ejecutar los scripts rechazados y recalcular huellas, lo cual no está autorizado con los controles vigentes (política file-hash; sin reintento). Sus hechos comprobables coinciden con los dictámenes locales; no se ejecuta nada de la propuesta.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json` leído: `tests: []`; solo lecturas/ediciones previas; checkpoint e informes conservados; sin procesos background.
- `artifacts/` vacío en esta copia (glob confirmado): el ZIP histórico no está presente ni rastreado; su contenido queda transcrito en informes anteriores y se preserva.
- `docs/autonomy/reports/DEL-03-research.md` no existe (glob confirmado en rondas anteriores); no hay informe de investigación que corregir.

## Comandos de la ronda 12 (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --short` | 0 | Árbol limpio al inicio (salida vacía) |
| `git log --oneline -5` | 0 | `3c4ae9f` (review 3) → `82c3ede` (impl 3) → `7b76ddf` (review 3) → `5de6dc3` (impl 3) → `99fa8dc` (review 3) |
| `git rev-parse HEAD` | 0 | `3c4ae9f6d0f46f78c417a74150e097f51dee593a` |
| `git diff --stat 7b76ddf 3c4ae9f` | 0 | 2 archivos, +51/−3: solo informes; sin cambios de producto |
| `git diff --name-only 7b76ddf 3c4ae9f` | 0 | `DEL-03-implementation.md`, `DEL-03-review-3-consult-17.json` |
| Lecturas (`read`/`glob`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-18`, dictamen `DEL-03-review-3-consult-17.json`, informe anterior, `Dino2.slnx`, búsqueda `artifacts/**` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `dotnet build` (delta sólo documental; evidencia 0/0 sobre `7b76ddf` vigente), `publish-portable.ps1` y `verify-portable-1.7.ps1` (rechazadas por `HUMAN_REQUIRED` sin reintento; no repetidas), `Get-FileHash` por otro intérprete (prohibido por política file-hash), suites completas (las ejecuta el verificador autorizado). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Hallazgos del dictamen consult-17 → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección/acción de la ronda 12 | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 PARCIAL: falta dos builds limpios e independientes con comparación de huellas SHA-256 | `Dino2.slnx`, `Directory.Build.props`, este informe | Sin cambios de código/configuración. Delta `7b76ddf..3c4ae9f` sólo documental → evidencia 0/0 con `-c Release` vigente; cierre reservado al verificador autorizado (política file-hash) | Sin regresión: `Deterministic=true` y `TreatWarningsAsErrors=true` vigentes por lectura |
| 2 | Criterio 2 NO CUMPLIDO para entrega final: ZIP verificado pertenece a `efae839a`, no al HEAD integrado | `artifacts/` (vacío), `scripts/publish-portable.ps1` | BLOQUEADO (operación rechazada, no repetida; `Q-BLOCK-DEL-03-18` confirma HUMAN_REQUIRED sin reintento). Revisión estática vigente del script; candidato histórico conservado, su hash no se copia como evidencia final | Criterio de cierre verificable: ZIP nuevo en `artifacts/dino2-1.7-final-<commit>/distribucion` con `.sha256` y `RELEASE.json` ligados al commit final |
| 3 | Criterio 3 NO CUMPLIDO para entrega final: extracción limpia sólo histórica | `scripts/verify-portable-1.7.ps1` | BLOQUEADO (depende de 2; rechazado, no repetido). Revisión estática vigente del verificador | Criterio de cierre verificable: `verification-report.json` con exit 0, `ok=true`, `cleanExtraction=true`, hash y commit finales; casos negativos (byte alterado, archivo no listado) deben fallar |
| 4 | Anomalía propuesta por la orientación externa en `Dino2.slnx:6` | `Dino2.slnx` | Descartada de nuevo por lectura directa: línea 6 es elemento `<Project … />` correcto; no se tocó la solución | Sin regresión: la solución lista 4 src + 7 tests; `Dino2.Storage` compiló en las corridas registradas |

## Estado de los criterios tras la ronda 12

1. **Build Release reproducible 0/0**: PARCIAL. Evidencia vigente: 0/0 en Release explícito sobre `7b76ddf` (ronda 11) y sobre `a763c06` (ronda 9); el delta posterior es sólo documental. Cierre pendiente (verificador autorizado): dos builds limpios e independientes + comparación de huellas.
2. **Portable 1.7.0 con SHA256**: FINAL BLOQUEADO. Requiere `publish-portable.ps1` (rechazado, sin reintento). Candidato histórico `efae839a` conservado como histórico, no como evidencia final.
3. **Extracción limpia verifica integridad**: FINAL BLOQUEADO. Depende de 2 y del verificador autorizado.

## Archivos modificados en la ronda 12

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación). Sin cambios de código, scripts ni controles.

## Limitaciones e incertidumbre (ronda 12)

- BLOQUEO vigente (no es fallo de producto): criterios 2 y 3 exigen ejecutar `publish-portable.ps1` y `verify-portable-1.7.ps1` sobre el commit final. `Q-BLOCK-DEL-03-18-2dc0aad2dc.md` es `HUMAN_REQUIRED` sin reintento autorizado (presupuesto agotado); la decisión humana registrada reanuda con controles vigentes y no concede el permiso. No se crea una solicitud idéntica nueva: el bloqueo ya está escalado cinco veces (`Q-BLOCK-DEL-03-14` a `-18`).
- Criterio 1 parcialmente avanzado: el cierre exige dos builds limpios e independientes con comparación de huellas; borrar `obj/bin`, crear árboles independientes y recalcular SHA-256 no están entre los comandos permitidos (política file-hash). Reservado al verificador autorizado.
- La orientación externa de rescate propone una corrida de cierre completa; contrastada y no ejecutable bajo los controles vigentes (requiere los scripts rechazados y recálculo de huellas). Se registra como propuesta, no como evidencia.
- `artifacts/` está gitignoreado y vacío: el ZIP histórico es evidencia local no rastreada; se conserva transcrito en informes anteriores.
- Las suites obligatorias quedan al verificador autorizado; su falta no es causa de bloqueo.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.

## Estado de la ronda 11 (HEAD 7b76ddf)

- HEAD actual `7b76ddf39155f088cdeff6208ee87273f1648578` ("autonomy DEL-03: review 3"); `git status --porcelain` vacío (exit 0). Delta `99fa8dc..7b76ddf` (git diff --stat, exit 0): 2 archivos, +58/−6, ambos documentales (este informe y `DEL-03-review-3-consult-16.json`). Sin cambios de producto.
- Hallazgo concreto del dictamen review-3-consult-16 accionado en esta ronda: el comando de compilación citado por el auditor (`dotnet build Dino2.slnx --nologo -v q` sobre `5de6dc3e`) omitía `-c Release`, por lo que la evidencia 0/0 acreditaba configuración por defecto (Debug), no Release. Corrección: compilación Release explícita sobre el HEAD actual. Caso de regresión cubierto: `TreatWarningsAsErrors=true` y `Deterministic=true` siguen vigentes; 0/0 en Release no debilita ninguna prueba previa.
- **Build Release explícito sobre HEAD 7b76ddf**: `dotnet build Dino2.slnx -c Release --nologo` → exit 0, "Compilación correcta", 0 Advertencia(s), 0 Errores, 11 proyectos (4 src + 7 tests, incluye `Dino2.Storage`), ~1m03s. Criterio 1: evidencia 0/0 en Release explícita vigente sobre el estado de producto integrado; la comparación de huellas de dos builds limpios sigue reservada al verificador autorizado (política file-hash).
- Dictamen más reciente leído (`DEL-03-review-3-consult-16.json`, verdict `blocked`): criterios 2 y 3 NO CUMPLIDOS para la entrega final; el ZIP verificado pertenece a `efae839a` (histórico); los scripts exigen autorización. Confirmado por lectura: anomalía `Dino2.slnx:6` descartada (elemento `<Project … />` correcto).
- Respuesta `Q-BLOCK-DEL-03-17-2a5d11f899.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, "no hay reintento autorizado" (presupuesto agotado). Decisión humana registrada: reanudar con controles vigentes; no concede permisos nuevos ni cambia criterios. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan (operaciones rechazadas, no repetidas); criterios 2 y 3 siguen BLOQUEADOS. No se crea solicitud idéntica nueva (bloqueo ya escalado en `Q-BLOCK-DEL-03-14/15/16/17`); el cierre queda reservado al verificador autorizado.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json` leído: `tests: []`; solo lecturas/ediciones previas; checkpoint e informes conservados; sin procesos background.
- `docs/autonomy/reports/DEL-03-research.md` no existe (verificado en rondas anteriores); no hay informe de investigación que corregir.

## Comandos de la ronda 11 (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio (salida vacía) |
| `git rev-parse HEAD` | 0 | `7b76ddf39155f088cdeff6208ee87273f1648578` |
| `git log --oneline -3` | 0 | `7b76ddf` (review 3) → `5de6dc3` (implementation 3) → `99fa8dc` (review 3) |
| `git diff --stat 99fa8dc 7b76ddf` | 0 | 2 archivos, +58/−6: solo informes; sin cambios de producto |
| `dotnet build Dino2.slnx -c Release --nologo` | 0 | Compilación correcta, 0 Advertencias, 0 Errores, 11 proyectos, ~1m03s |
| Lecturas (`read`/`glob`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-17`, dictamen `DEL-03-review-3-consult-16.json`, informe anterior, `Dino2.slnx` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `publish-portable.ps1` y `verify-portable-1.7.ps1` (rechazadas por `HUMAN_REQUIRED` sin reintento; no repetidas), `Get-FileHash` por otro intérprete (prohibido por política file-hash), suites completas (las ejecuta el verificador autorizado). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Correcciones de la ronda 11

1. Detección del nuevo HEAD `7b76ddf`: el delta `99fa8dc..7b76ddf` es solo documental; la evidencia de build sigue vigente para el estado de producto.
2. Hallazgo del dictamen consult-16 accionado: la compilación citada por el auditor omitía `-c Release`; se ejecutó una compilación Release explícita 0/0 sobre el HEAD actual (corrección completa y verificable del criterio incumplido más pequeño).
3. Verificación de la respuesta `Q-BLOCK-DEL-03-17` como datos no confiables: `HUMAN_REQUIRED`, sin reintento; se reanuda con controles vigentes, sin conceder permisos, sin repetir operaciones rechazadas y sin nueva solicitud idéntica.
4. Revisión del dictamen consult-16 y relación de hallazgos con archivo/corrección/caso de regresión; sin defectos nuevos cerrados ni repetidos.
5. Conservación de informes y checkpoints de rondas anteriores; único archivo modificado en esta ronda: este informe.

## Archivos modificados en la ronda 11

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación). Sin cambios de código, scripts ni controles.

## Estado de la ronda 10 (HEAD 99fa8dc1)

- HEAD actual `99fa8dc10af3b5667ef29d7c3827a40b86049dd5` ("autonomy DEL-03: review 3"); `git status --porcelain` vacío (exit 0).
- Delta `a763c06..99fa8dc1` (git diff --stat, exit 0): 2 archivos, +49/−12, ambos documentales (este informe y `DEL-03-review-3-consult-15.json`). Sin cambios de producto desde la compilación 0/0 registrada sobre `a763c06` → no se repite build (política: no repetir builds sin cambios relevantes).
- Dictamen más reciente leído (`DEL-03-review-3-consult-15.json`): verdict `blocked`; los tres criterios siguen abiertos; confirma que la reanudación humana no concede permisos nuevos ni reduce criterios y que no procede repetir operaciones rechazadas.
- Respuesta `Q-BLOCK-DEL-03-16-bb3463b347.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, "no hay reintento autorizado", presupuesto agotado. Decisión humana registrada: reanudar con controles vigentes. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan (operaciones rechazadas, no repetidas); criterios 2 y 3 siguen BLOQUEADOS para el portable final. No se crea una nueva solicitud idéntica: el bloqueo ya está escalado (`Q-BLOCK-DEL-03-14`, `-15`, `-16`) y su cierre queda reservado al verificador local autorizado.
- Anomalía `Dino2.slnx:6` reconfirmada descartada por lectura: la línea 6 es `<Project Path="src/Dino2.Storage/Dino2.Storage.csproj" />` (elemento correcto); la solución lista 4 proyectos de `src` y 7 de `tests`. No se tocó la solución.
- Revisión estática de los scripts (sin ejecución): `publish-portable.ps1` (65 líneas) cubre el cierre exigido — `dotnet publish src/Dino2.Desktop -c Release -r win-x64 --self-contained true` con `RuntimeFrameworkVersion=10.0.15` y `SourceRevisionId=<commit>` (líneas 25-26), guardas de árbol limpio (15) y de ZIP/hash preexistentes (19-21), guarda de rutas de staging (47) y limpieza en `finally` con verificación de prefijo `staging-*` (56-64), `RELEASE.json` (42-44) y `SHA256SUMS.txt` + `.sha256` (45-54). `verify-portable-1.7.ps1` (46 líneas) cubre commit 40 hex (5), recálculo SHA-256 vs `.sha256` (7-9), rechazo de traversal/duplicados/rutas externas (18-20), manifiesto por archivo (26-34), conjunto exacto (35-37), metadatos `RELEASE.json` (38-39), entradas de runtime y versión exe `1.7.0.0` (40-42) y limpieza en `finally` (44-46). La revisión estática no sustituye la ejecución final.
- `Directory.Build.props` verificado por lectura: `VersionPrefix=1.7.0`, `net10.0`, `TreatWarningsAsErrors=true`, `Deterministic=true`; `global.json` exige SDK ≥ 10.0.100 con `rollForward=latestFeature`; SDK instalado 10.0.405 (`dotnet --version`, exit 0). Sin cambios.
- `artifacts/` vacío en esta copia (glob confirmado): el ZIP histórico verificado por el controlador no está presente ni rastreado; su contenido queda transcrito en informes anteriores y se preserva.
- `docs/autonomy/reports/DEL-03-research.md` no existe (glob confirmado); no hay informe de investigación que corregir.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: `tests: []`; solo lecturas/búsquedas previas; checkpoint e informes conservados; sin procesos background.

## Estado de la ronda 9 (HEAD fusionado)

- HEAD actual `a763c06754a759e1321cc08af1c6805196a93892` ("Merge branch 'autonomous/dino2-commercial' into autonomous/work/del-03"); `git status --porcelain` vacío (exit 0).
- Delta `fcfb0f6..a763c06` (git diff --stat, exit 0): 10 archivos, +885/−48. Incluye cambios de producto de WIZ-03 (`src/Dino2.Core/Wizard/WizardStepValidator.cs`, `src/Dino2.Desktop/WizardWindow.cs` nuevo, `MainWindow.xaml/.cs`, `tests/Dino2.Desktop.Tests/WizardSmoke.cs` nuevo) además de informes. Por tanto la verificación de build del auditor sobre `baf7f0c` YA NO aplica al HEAD integrado: se ejecutó una compilación concreta sobre el nuevo estado.
- **Build sobre HEAD fusionado**: `dotnet build Dino2.slnx -c Release --nologo` → exit 0, "Compilación correcta", 0 Advertencia(s), 0 Errores, 11 proyectos (incluye `Dino2.Storage`), SDK 10.0.405 (`dotnet --version`, exit 0), ~1m19s. Criterio 1: evidencia 0/0 vigente sobre el estado final integrado (un solo build; la comparación de huellas de dos builds limpios sigue reservada al verificador autorizado).
- Anomalía `Dino2.slnx:6` reconfirmada descartada por lectura: la línea 6 es `<Project Path="src/Dino2.Storage/Dino2.Storage.csproj" />` (elemento correcto); `Dino2.Storage` compiló en esta corrida.
- Respuesta `Q-BLOCK-DEL-03-15-ed9a10878f.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, "no hay reintento autorizado"; no concede permisos ni cambia criterios. Decisión humana registrada: reanudar con controles vigentes. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan (operaciones rechazadas, no repetidas); criterios 2 y 3 siguen BLOQUEADOS para el portable final.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: `tests: []`; solo lecturas/búsquedas previas; checkpoint e informes conservados; sin procesos background.
- `docs/autonomy/reports/DEL-03-research.md` no existe (glob confirmado); no hay informe de investigación que corregir.

## Estado de la ronda 8

- Dictamen más reciente leído: `docs/autonomy/reports/DEL-03-review-3-consult-11.json` (verdict `blocked`): los tres criterios siguen abiertos; el auditor verificó `dotnet build Dino2.slnx -c Release --nologo -v q` sobre `baf7f0c` (exit 0, 0/0, SDK 10.0.405); faltan dos builds limpios e independientes con comparación de huellas; el ZIP verificado pertenece a `efae839a` (histórico); los scripts siguen bloqueados por `Q-BLOCK-DEL-03-11 = HUMAN_REQUIRED` sin reintento.
- HEAD actual `fcfb0f60da30c382bccb326a99cdfd12f277a283` ("autonomy DEL-03: review 3"); `git status --porcelain` vacío (exit 0). `git diff --stat baf7f0c fcfb0f6`: único cambio `docs/autonomy/reports/DEL-03-review-3-consult-11.json` (+12) → sin cambios de producto desde la verificación de build del auditor; no se repite build (sin cambios relevantes).
- SDK 10.0.405 (`dotnet --version`, exit 0) satisface `global.json`.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: `tests: []`; solo lecturas/búsquedas registradas; checkpoint e informes de rondas anteriores preservados; ningún proceso background con exit sin confirmar.
- Respuesta externa `Q-BLOCK-DEL-03-14-0fad517c57.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, "no hay reintento autorizado". Decisión humana registrada por el orquestador: reanudar con controles vigentes; la decisión no autoriza herramientas nuevas ni cambia criterios de prueba. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan (operación rechazada, no repetida); se continúa sólo con acciones permitidas e independientes (lecturas y Git de lectura).
- Anomalía de `Dino2.slnx:6` (señalada en orientaciones externas): DESCARTADA de forma definitiva con evidencia local en rondas 7 y 8: la línea 6 es `<Project Path="src/Dino2.Storage/Dino2.Storage.csproj" />` (elemento correcto); `Dino2.Storage` compila en todas las corridas registradas. No se tocó la solución.
- `docs/autonomy/reports/DEL-03-research.md` no existe (glob confirmado); no hay informe de investigación que corregir.

## Hallazgos del auditor (review-3) → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección/acción de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 NO CUMPLIDO (avance parcial): falta doble build limpio e independiente con comparación documentada de huellas SHA-256; el cierre está reservado al verificador autorizado (política file-hash; borrar obj/bin no permitido) | `Dino2.slnx`, `Directory.Build.props`, este informe | Sin cambios de código ni de configuración. Evidencia acumulada vigente: auditor verificó 0/0 con `-c Release` sobre `baf7f0c`; ronda 7 documentó dos compilaciones Release sobre `a6531e4` (la segunda `--no-incremental`) con comparación física de destinos/tamaños. Delta `baf7f0c..fcfb0f6` = sólo el dictamen → la evidencia de build aplica al HEAD. No se repite build sin cambios relevantes | Sin regresión: delta sin cambios de producto; `Deterministic=true` y `TreatWarningsAsErrors=true` verificados por lectura, sin cambios |
| 2 | Criterio 2 ENTREGA FINAL BLOQUEADA: el ZIP verificado (`0b638a…261b`, 68419348 bytes) pertenece a `efae839a`, anterior al HEAD integrado; generar el portable final exige `publish-portable.ps1`, bloqueado por `Q-BLOCK-DEL-03-11` HUMAN_REQUIRED | `artifacts/dino2-1.7-candidate-efae839a/`, `scripts/publish-portable.ps1` | BLOQUEADO (operación rechazada, no repetida). La respuesta `Q-BLOCK-DEL-03-14` confirma HUMAN_REQUIRED sin reintento; la decisión humana reanuda con controles vigentes y no concede el permiso. Revisión estática vigente: el script implementa el cierre exigido (`-c Release -r win-x64 --self-contained`, `RuntimeFrameworkVersion=10.0.15`, `SourceRevisionId=<commit>`, guardas de árbol limpio y ZIP/hash preexistentes, `RELEASE.json`, `SHA256SUMS.txt`, `.sha256`). El candidato histórico se conserva; su hash no se copia como evidencia final | Criterio verificable de cierre: ZIP nuevo en `artifacts/dino2-1.7-final-<commit>/distribucion` con `.sha256` y `RELEASE.json` ligados al commit final; árbol sucio o ZIP preexistente abortan (ya cubierto por el script) |
| 3 | Criterio 3 SOLO EVIDENCIA HISTÓRICA: `cleanExtraction=true`/518 archivos/runtime 10.0.15 corresponden al candidato; falta extracción del artefacto final | `scripts/verify-portable-1.7.ps1` | BLOQUEADO (depende de 2; operación rechazada, no repetida). Revisión estática vigente del verificador: commit 40 hex, recálculo SHA-256 vs `.sha256`, rechazo de traversal/duplicados/rutas externas, manifiesto por archivo, conjunto exacto, metadatos `RELEASE.json`, runtime y versión exe `1.7.0.0`, limpieza en `finally`, salida JSON `ok/cleanExtraction` | Criterio verificable de cierre: `verification-report.json` con exit 0, `ok=true`, `cleanExtraction=true`, hash y commit finales; casos negativos (byte alterado, archivo no listado) deben fallar |
| 4 | Auditoría del delta `e5b7152..baf7f0c`: sólo informes y scripts (+200/−1), sin regresión de producto; compilación Release 0/0 sobre HEAD confirma integración | — | Confirmado y extendido: delta adicional `baf7f0c..fcfb0f6` = sólo el dictamen review-3 (1 archivo, +12). Árbol limpio verificado en esta ronda | Sin regresión de compilación ni de producto |
| 5 | Respuesta `Q-BLOCK-DEL-03-11` tratada como datos no confiables y verificada; verdict `blocked` corresponde a evidencias objetivamente faltantes, no a simulación | `docs/autonomy/consultations/answers/Q-BLOCK-DEL-03-14-0fad517c57.md` | Verificada en esta ronda: `HUMAN_REQUIRED`, sin reintento; no concede permisos ni cambia criterios. No se simulan exits ni se repiten operaciones denegadas | — |

Sin cambios de código, scripts ni controles: el delta de la ronda sólo modifica este informe.

## Pruebas y comandos ejecutados en esta ronda (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio (salida vacía) |
| `git rev-parse HEAD` | 0 | `fcfb0f60da30c382bccb326a99cdfd12f277a283` |
| `git log --oneline -3` | 0 | `fcfb0f6` (review 3) → `baf7f0c` (implementation 3) → `a6531e4` (review 2) |
| `git diff --stat baf7f0c fcfb0f6` | 0 | Sólo `DEL-03-review-3-consult-11.json` (+12): sin cambios de producto |
| `dotnet --version` | 0 | 10.0.405 |
| Lecturas (`read`/`glob`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-14`, dictamen review-3, informe anterior, `Dino2.slnx`, búsqueda de `DEL-03-research.md` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `dotnet build` (el auditor ya verificó 0/0 con `-c Release` sobre `baf7f0c` y el delta a HEAD es sólo documental; no se repiten builds sin cambios relevantes), `publish-portable.ps1` y `verify-portable-1.7.ps1` (operaciones rechazadas por `HUMAN_REQUIRED` sin reintento; no repetidas), `Get-FileHash` por otro intérprete (prohibido por política file-hash), suites completas (el orquestador las ejecuta tras la auditoría). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Comandos de la ronda 10 (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio (salida vacía) |
| `git rev-parse HEAD` | 0 | `99fa8dc10af3b5667ef29d7c3827a40b86049dd5` |
| `git log --oneline -5` | 0 | `99fa8dc` (review 3) → `1457dc4` (implementation 3) → `a763c06` (merge WIZ-03) |
| `git diff --stat a763c06 99fa8dc1` | 0 | 2 archivos, +49/−12: sólo informes; sin cambios de producto |
| `dotnet --version` | 0 | 10.0.405 |
| Lecturas (`read`/`glob`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-16`, dictamen review-3-consult-15, informe anterior, `Dino2.slnx`, `Directory.Build.props`, `global.json`, ambos scripts, búsqueda de `artifacts/**` y `DEL-03-research.md` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `dotnet build` (el delta a HEAD es sólo documental y la compilación 0/0 sobre `a763c06` sigue vigente para el estado de producto; no se repiten builds sin cambios relevantes), `publish-portable.ps1` y `verify-portable-1.7.ps1` (rechazadas por `HUMAN_REQUIRED` sin reintento; no repetidas), `Get-FileHash` por otro intérprete (prohibido por política file-hash), suites completas (las ejecuta el verificador autorizado). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL→AVANCE, con evidencia 0/0 en Release EXPLÍCITO vigente sobre el HEAD integrado. Ronda 11: `dotnet build Dino2.slnx -c Release --nologo` sobre `7b76ddf` → exit 0, 0/0, 11 proyectos, SDK 10.0.405. Ronda 9: misma forma sobre `a763c06` → exit 0, 0/0. Pendiente de cierre (reservado al verificador autorizado): dos builds limpios e independientes + comparación documentada de huellas SHA-256 de las salidas relevantes. `Deterministic=true` y `TreatWarningsAsErrors=true` verificados por lectura; no se cambian.
2. **Portable 1.7.0 generado con SHA256**: CANDIDATO HISTÓRICO VERIFICADO, FINAL BLOQUEADO. El ZIP `0b638a…261b` (68419348 bytes, commit `efae839a…`) es anterior al HEAD integrado y el dictamen review-3 confirma que el diff posterior contiene cambios de producto (WIZ-03 fusionado). El portable final requiere ejecutar `publish-portable.ps1`, operación rechazada (`HUMAN_REQUIRED` sin reintento, confirmado por `Q-BLOCK-DEL-03-14`, `Q-BLOCK-DEL-03-15` y `Q-BLOCK-DEL-03-16`); no se intenta ni repite.
3. **Extracción limpia verifica integridad**: CANDIDATO HISTÓRICO VERIFICADO, FINAL BLOQUEADO. Depende del criterio 2 y del verificador autorizado; revisión estática del verificador reconfirmada como pertinente.

## Comandos de la ronda 9 (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio (salida vacía) |
| `git rev-parse HEAD` | 0 | `a763c06754a759e1321cc08af1c6805196a93892` |
| `git log --oneline -5` | 0 | `a763c06` (merge) → `51d469a` (WIZ-03 review 1) → `592bd73` (WIZ-03 impl 1) → `d479de1` → `bb527ea` (DEL-03 review 3) |
| `git diff --stat fcfb0f6 a763c06` | 0 | 10 archivos, +885/−48; incluye cambios de producto WIZ-03 |
| `dotnet build Dino2.slnx -c Release --nologo` | 0 | Compilación correcta, 0 Advertencias, 0 Errores, 11 proyectos, ~1m19s |
| `dotnet --version` | 0 | 10.0.405 |
| Lecturas (`read`/`glob`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-15`, dictamen review-3-consult-14, informe anterior, `Dino2.slnx` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `publish-portable.ps1` y `verify-portable-1.7.ps1` (rechazadas por `HUMAN_REQUIRED` sin reintento; no repetidas), suites de pruebas (las ejecuta el verificador autorizado tras la auditoría; la compilación cubre la integración de WIZ-03), `Get-FileHash` por otro intérprete (prohibido por política file-hash). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Limitaciones e incertidumbre

- BLOQUEO vigente (no es fallo de producto): criterios 2 y 3 exigen ejecutar `publish-portable.ps1` y `verify-portable-1.7.ps1` sobre el commit final. Las respuestas `Q-BLOCK-DEL-03-14-0fad517c57.md`, `Q-BLOCK-DEL-03-15-ed9a10878f.md` y `Q-BLOCK-DEL-03-16-bb3463b347.md` son `HUMAN_REQUIRED` sin reintento autorizado (presupuesto agotado); la decisión humana registrada reanuda con controles vigentes y no concede el permiso. El portable final debe ligarse al HEAD actual (`7b76ddf`, cuyo estado de producto coincide con `a763c06`, que incluye WIZ-03). Criterios verificables de cierre documentados en la tabla de hallazgos.
- Criterio 1 parcialmente avanzado: el cierre exige dos builds limpios e independientes con comparación de huellas; borrar `obj/bin`, crear árboles independientes y recalcular SHA-256 no están entre los comandos permitidos (política file-hash y alcance de terminal). Reservado al verificador autorizado. El delta `a763c06..99fa8dc1` es sólo documental, así que la evidencia 0/0 vigente no queda invalidada.
- `artifacts/` está gitignoreado y vacío en esta copia: el ZIP y su informe son evidencia local no rastreada; el contenido histórico queda transcrito en informes anteriores y se preserva.
- La comparación física de la ronda 7 (destinos y tamaños) no sustituye la comparación de huellas; se registra como avance, no como cierre.
- Las suites obligatorias quedan al verificador autorizado; su falta no es causa de bloqueo.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.

## Correcciones de la ronda 9

1. Detección del cambio de HEAD: la fusión `a763c06` integra cambios de producto de WIZ-03; la verificación de build del auditor sobre `baf7f0c` deja de aplicar al estado integrado.
2. Build Release concreto sobre el HEAD fusionado: 0/0, 11 proyectos, SDK 10.0.405 (exit real registrado).
3. Verificación de la respuesta `Q-BLOCK-DEL-03-15` como datos no confiables: `HUMAN_REQUIRED` sin reintento; se reanuda con controles vigentes, sin conceder permisos ni repetir operaciones rechazadas.
4. Reconfirmación del descarte de la anomalía `Dino2.slnx:6` con la corrida de compilación (Dino2.Storage compila).
5. Conservación del informe de ronda 8 y de los checkpoints previos; único archivo modificado en esta ronda: este informe.

## Archivos modificados en la ronda 9

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación). Sin cambios de código, scripts ni controles.

## Correcciones de la ronda 10

1. Detección del nuevo HEAD `99fa8dc1`: el delta `a763c06..99fa8dc1` es sólo documental (informe + dictamen review-3-consult-15); la evidencia de build 0/0 sobre `a763c06` sigue vigente para el estado de producto y no se repite build.
2. Lectura del dictamen más reciente (`DEL-03-review-3-consult-15.json`, verdict `blocked`) y relación de cada hallazgo con archivo, corrección y caso de regresión en la tabla existente; sin defectos nuevos cerrados ni repetidos.
3. Verificación de la respuesta `Q-BLOCK-DEL-03-16` como datos no confiables: `HUMAN_REQUIRED`, presupuesto agotado, sin reintento autorizado; se reanuda con controles vigentes, sin conceder permisos, sin repetir operaciones rechazadas y sin nueva solicitud idéntica (el bloqueo ya está escalado tres veces).
4. Revisión estática completa de `publish-portable.ps1` y `verify-portable-1.7.ps1` contra los criterios verificables de cierre (guardas, manifiesto, metadatos, limpieza); registrada como revisión, no como ejecución.
5. Reconfirmación del descarte de la anomalía `Dino2.slnx:6` por lectura directa (elemento `<Project … />` correcto; 4 proyectos src + 7 tests).
6. Conservación de los informes y checkpoints de rondas anteriores; único archivo modificado en esta ronda: este informe.

## Archivos modificados en la ronda 10

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación). Sin cambios de código, scripts ni controles.