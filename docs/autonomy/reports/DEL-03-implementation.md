# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-24 (ronda 7; dictamen `DEL-03-review-2-consult-11.json`, verdict `fix`). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- Dictamen más reciente leído: `docs/autonomy/reports/DEL-03-review-2-consult-11.json` (verdict `fix`): los tres criterios siguen abiertos; el candidato `efae839a` es histórico; la reproducibilidad no está demostrada; la respuesta `Q-BLOCK-DEL-03-11` es `HUMAN_REQUIRED`.
- HEAD actual `a6531e4ef3dfb9a2b431e1542cb58d9c4378b106` ("autonomy DEL-03: review 2"); `git status --porcelain` vacío al inicio (exit 0); SDK 10.0.405 (`dotnet --version`, exit 0) satisface `global.json`.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: sin pruebas registradas (`tests: []`); checkpoint e informes de rondas anteriores preservados; ningún proceso background con exit sin confirmar.
- Respuesta externa `Q-BLOCK-DEL-03-11-644181e137.md` leída como datos no confiables y verificada: `DECISION: HUMAN_REQUIRED`, sin reintento autorizado. Consecuencia: `publish-portable.ps1` y `verify-portable-1.7.ps1` NO se ejecutan en esta ronda (requieren aprobación humana puntual); se continúa sólo con acciones permitidas e independientes (lecturas, Git de lectura, `dotnet build` de proyecto). No se repiten operaciones denegadas, no se amplían permisos ni controles.
- Anomalía de `Dino2.slnx` señalada por la orientación externa: DESCARTADA con evidencia local. Lectura de `Dino2.slnx`: la línea 6 es `<Project Path="src/Dino2.Storage/Dino2.Storage.csproj" />` (elemento correcto, idéntico a las demás entradas). Además, ambas compilaciones de esta ronda reconocieron y compilaron `Dino2.Storage` (11 proyectos: 4 src + 7 tests). No se tocó la solución.
- `docs/autonomy/reports/DEL-03-research.md` no existe; no hay informe de investigación que corregir.

## Hallazgos del auditor (consult-11) → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 NO CUMPLIDO: falta doble build Release limpio e independiente con comparación de huellas; el registro del auditor usaba `dotnet build Dino2.slnx --nologo -v q` sin `-c Release` | `Dino2.slnx`, `Directory.Build.props`, este informe | Avance ejecutado sobre el commit final `a6531e4`: dos compilaciones Release completas con `-c Release` explícito, ambas exit 0 y 0 advertencias/0 errores sobre los 11 proyectos (la segunda con `--no-incremental`, recompilación completa). Comparación física: mismos 11 destinos de salida; tamaños registrados (`Dino2.Desktop.exe` 162816, `Dino2.Core.dll` 2263552, `Dino2.Storage.dll` 386048, LastWriteTime 24/12 12:36). Pendiente (a): comparación de huellas SHA-256 de las salidas y builds en árboles limpios e independientes — reservada al verificador autorizado (política file-hash: no se recalculan huellas por otro intérprete; borrar `obj/bin` no está entre los comandos permitidos) | Sin regresión: no hubo cambio de código; las dos compilaciones 0/0 confirman que HEAD integra sin errores ni advertencias |
| 2 | Criterio 2 ENTREGA FINAL NO CUMPLIDA: el ZIP verificado pertenece a `efae839a` (anterior al HEAD integrado); se requiere portable del commit final | `artifacts/dino2-1.7-candidate-efae839a/`, `scripts/publish-portable.ps1` | BLOQUEADO por permiso: la respuesta `Q-BLOCK-DEL-03-11` es `HUMAN_REQUIRED` sin reintento; no se ejecuta `publish-portable.ps1`. Revisión estática confirma que el script cumple el cierre exigido cuando se autorice: `-c Release -r win-x64 --self-contained`, `RuntimeFrameworkVersion=10.0.15`, `SourceRevisionId=<commit>`, guarda de árbol limpio, guarda de ZIP/hash preexistentes (no sobrescribe), `RELEASE.json` con commit/versión/configuration, `SHA256SUMS.txt`, `.sha256`. El candidato histórico se conserva como registro; su hash no se copia como evidencia final | Criterio verificable de cierre: ZIP nuevo en `artifacts/dino2-1.7-final-<commit>/distribucion` con `.sha256` recalculado y `RELEASE.json` ligado a `a6531e4…`; caso negativo ya cubierto por el script: árbol sucio o ZIP preexistente abortan |
| 3 | Criterio 3 SOLO EVIDENCIA HISTÓRICA: falta extracción limpia del artefacto final | `scripts/verify-portable-1.7.ps1` | BLOQUEADO por permiso (depende de 2): no se ejecuta el verificador. Revisión estática reconfirmada: validación de commit (40 hex), recálculo SHA-256 vs `.sha256`, rechazo de traversal/duplicados/rutas externas, manifiesto `SHA256SUMS.txt` con hashes por archivo, conjunto exacto (recuento + no listados), metadatos `RELEASE.json` (product/version/commit/configuration/rid/runtime/selfContained/cleanTree), entradas de runtime y versión exe `1.7.0.0`, limpieza en `finally`, salida JSON `ok/cleanExtraction` | Criterio verificable de cierre: `verification-report.json` con exit 0, `ok=true`, `cleanExtraction=true`, hash y commit finales; casos negativos (manipulación: byte alterado, archivo no listado) deben fallar |
| 4 | Orientación externa: anomalía de `Dino2.slnx:6` (entrada sin `<Project`) | `Dino2.slnx` | Descartada: la copia del repositorio tiene la línea 6 correcta y `Dino2.Storage` compila en ambas corridas. No se modificó la solución | No aplica; hallazgo sin efecto en esta copia |
| 5 | Orientación externa: no cambiar `Directory.Build.props`, scripts ni código salvo fallo observado | — | Cumplido: sin cambios de código, scripts ni controles en esta ronda; sólo se actualiza este informe | — |
| 6 | Dictamen: el delta desde `e5b7152` no muestra regresión de producto | — | Confirmado: el delta son informes y scripts; las dos compilaciones 0/0 de esta ronda sobre `a6531e4` reafirman la ausencia de regresión de compilación | — |

Sin cambios de código, scripts ni controles: el delta de la ronda sólo modifica este informe.

## Pruebas y comandos ejecutados en esta ronda (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio (salida vacía) |
| `git rev-parse HEAD` | 0 | `a6531e4ef3dfb9a2b431e1542cb58d9c4378b106` |
| `git log --oneline -5` | 0 | `a6531e4` → `a111af5` (merge) → `e5b7152` → `c3f491a` → `02b32d1` |
| `dotnet --version` | 0 | 10.0.405 |
| `dotnet build Dino2.slnx -c Release --nologo` | 0 | Compilación correcta: 11 proyectos (4 src + 7 tests, incluido `Dino2.Storage`), 0 Advertencia(s), 0 Errores; 1:52.61 |
| `dotnet build Dino2.slnx -c Release --nologo --no-incremental` | 0 | Recompilación completa: mismos 11 proyectos, 0 Advertencia(s), 0 Errores; 59.38 |
| `Get-ChildItem` de `Dino2.Desktop.exe`, `Dino2.Core.dll`, `Dino2.Storage.dll` (bin/Release) | 0 | 162816 / 2263552 / 386048 bytes; LastWriteTime 24/12/2026 12:36 |
| Lecturas (`read`): MISSION, registro de fase, respuesta `Q-BLOCK-DEL-03-11`, dictamen consult-11, dictamen consult-8, informe anterior, `Dino2.slnx`, `Directory.Build.props`, `scripts/publish-portable.ps1`, `scripts/verify-portable-1.7.ps1` | — | Verificación de hallazgos; sin cambios |

No se ejecutó: `publish-portable.ps1` y `verify-portable-1.7.ps1` (bloqueados por `HUMAN_REQUIRED` sin reintento; no se repiten operaciones denegadas), `Get-FileHash` por otro intérprete (prohibido por política file-hash), suites completas (el orquestador las ejecuta tras la auditoría). Sin procesos background, sin salidas TEMP y sin consultas de PID.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL-AVANZADO. Sobre el commit final `a6531e4` y SDK 10.0.405 se ejecutaron dos compilaciones Release con `-c Release` explícito, ambas exit 0 y 0/0 sobre los 11 proyectos (la segunda `--no-incremental`), con comparación física de destinos y tamaños. Pendiente (a): dos compilaciones en árboles limpios e independientes + comparación documentada de huellas SHA-256 por el verificador autorizado (`reproducibility: not yet demonstrated` en el registro histórico). `Deterministic=true` y `TreatWarningsAsErrors=true` verificados por lectura; no se cambian.
2. **Portable 1.7.0 generado con SHA256**: CANDIDATO HISTÓRICO VERIFICADO, FINAL BLOQUEADO. El ZIP `0b638a…261b` (68.419.348 bytes, commit `efae839a…`) es anterior al HEAD integrado y no representa el estado final; se conserva como registro. El portable final del commit `a6531e4…` requiere la aprobación humana puntual que la respuesta `Q-BLOCK-DEL-03-11` no concede; no se intenta la operación.
3. **Extracción limpia verifica integridad**: CANDIDATO HISTÓRICO VERIFICADO, FINAL BLOQUEADO. `cleanExtraction=true`/518 archivos/runtime 10.0.15 pertenecen al candidato histórico. La extracción del artefacto final depende del criterio 2 y del verificador autorizado; revisión estática del verificador reconfirmada como pertinente.

## Limitaciones e incertidumbre

- BLOQUEO registrado (no es fallo de producto): los criterios 2 y 3 exigen ejecutar `publish-portable.ps1` y `verify-portable-1.7.ps1` sobre el commit final; la respuesta externa `Q-BLOCK-DEL-03-11-644181e137.md` es `HUMAN_REQUIRED` sin reintento autorizado. No se concede permiso por esta vía; el orquestador/responsable debe aprobar la corrida puntual. Criterio verificable de cierre ya documentado en la tabla de hallazgos.
- Criterio 1 parcialmente avanzador: el cierre exige dos builds limpios e independientes con comparación de huellas; borrar `obj/bin` y recalcular SHA-256 no están entre los comandos permitidos en esta ronda (política file-hash y alcance de terminal). Queda reservado al verificador autorizado.
- `artifacts/` está gitignoreado: el ZIP y su informe son evidencia local no rastreada; el contenido del `verification-report.json` histórico queda transcrito en informes anteriores y se preserva.
- La comparación física de las dos compilaciones (destinos y tamaños) no sustituye la comparación de huellas; se registra como avance, no como cierre.
- Las suites obligatorias quedan al verificador autorizado; su falta no es causa de bloqueo.
- La herramienta `glob` no lista `bin/` (ignoradas por git); se usó `Get-ChildItem` simple y los listados del propio build como alternativa verificada.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.

## Correcciones de la ronda

1. Actualización del estado al dictamen `consult-11` (verdict `fix`) y al HEAD `a6531e4`; cadena y SDK registrados.
2. Descarte con evidencia de la anomalía de `Dino2.slnx:6` (línea correcta + `Dino2.Storage` compilado en ambas corridas); sin tocar la solución.
3. Avance del criterio 1: dos compilaciones Release con `-c Release` explícito sobre el commit final, 0/0 ambas, con comparación física de salidas; pendiente de huellas reservado al verificador.
4. Registro de bloqueo `HUMAN_REQUIRED` para criterios 2 y 3 con criterio verificable de cierre y revisión estática de ambos scripts; no se repiten operaciones denegadas, no se fabrican hashes ni se debilitan pruebas previas.
5. Mapeo de los 6 hallazgos con archivo, corrección y caso de regresión; correcciones anteriores de rondas previas (números `+4/−1`, trazabilidad del candidato) se conservan en los informes históricos.

## Archivos modificados en esta ronda

- `docs/autonomy/reports/DEL-03-implementation.md` (este informe; única modificación).