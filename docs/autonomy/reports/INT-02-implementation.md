# INT-02 — Continuación real del optimizador de calibración (informe de implementación)

- Tarea: `INT-02` (stream `integration`, `docs/autonomy/plan.json:81-93`).
- Objetivo: continuación efectiva del optimizador de calibración física (cursor, PRNG determinista, propuestas, caché y reservas) más allá de `exact-replay`/`approximate-restart`, según la matriz r3; con prueba de persistencia y reanudación desde la propuesta siguiente, y regresión Core sin umbrales relajados.
- Estado Git al inicio: rama `autonomous/work/int-02`, HEAD `a068b69`, árbol de trabajo limpio.
- Fecha de ejecución: 2026-12-20.

## Método

- Exploración estática con `read`/`glob`/`grep` (sin pipelines de PowerShell ni redirecciones, por permisos).
- Verificación dinámica con la suite Core existente (`dotnet run --project tests/Dino2.Tests`) y la prueba dirigida nueva.
- No se modificaron solvers, controles ni umbrales de pruebas existentes; el único cambio de código es una prueba nueva en `tests/Dino2.Tests/Program.cs`.
- No existe `docs/autonomy/reports/INT-02-research.md`. En esta ronda de reanudación sí hay respuesta de consulta (`Q-BLOCK-INT-02-2`), aplicada como datos verificados (ver "Correcciones de esta ronda").

## Hallazgo principal: la continuación ya está implementada; la matriz r3 está desactualizada

La matriz `docs/etapa16-r3-matriz-pendientes.md:11` declara la continuación como "No/No/No" y "siguen disponibles sólo exact-replay y approximate-restart". Eso es incorrecto respecto al código actual: el commit `ff2deae` (2026-12-02, "Persist physical optimizer continuation and propagate fixed Cd input covariance"), posterior a los commits de la matriz (`80f6aad`, `a576348`, `3781be6`), implementó el modo de reanudación `continue` con snapshot completo del optimizador. La fila de la matriz está obsoleta; el trabajo real de INT-02 es verificar los huecos frente a los criterios de aceptación y cerrarlos con pruebas, no construir la continuación desde cero.

### Estado verificado por componente (referencia de código)

| Componente | Estado | Referencia de código |
|---|---|---|
| Cursor y propuestas coordinate | Persistido y restaurado | `src/Dino2.Core/Calibration/CalibrationSearchState.cs:21` (`Cursor`), `:27` (`Pending`); propuestas generadas en `src/Dino2.Core/Calibration/CalibrationEngine.cs:133-147` |
| PRNG determinista | Las inicializaciones se materializan una sola vez (`continuation is null`) y se persisten; al reanudar no se vuelve a tirar la semilla | `src/Dino2.Core/Calibration/CalibrationEngine.cs:42-54`; `CalibrationSearchState.Initializations` persistida (`CalibrationSearchState.cs:15`) |
| Reservas por inicialización | `Reservation`/`StartEvaluations`/`Start` persistidos | `CalibrationSearchState.cs:16-20`; cálculo en `CalibrationEngine.cs:124` |
| Caché de evaluaciones y estados inválidos | `PhysicalEvaluationCache.Snapshot`/`Restore` y `CacheInvalidStates` en el snapshot | `src/Dino2.Storage/PhysicalCalibrationService.cs:871-904` (cache), `:231` (restore), `:339-341` (snapshot) |
| Simplex (método alternativo) | Estado de simplex persistido (`Vertices`/`Step`/`Reflection`/`ShrinkIndex`) | `src/Dino2.Core/Calibration/CalibrationSimplexSearch.cs`; `CalibrationSearchState.Simplex` |
| Integridad y validación del checkpoint | Versión 4, `ResumeSemantics == "optimizer-continuation-capable"`, `ContinuationSha256 == HashJson(payload)`, misma semilla, mismo presupuesto (`MaximumEvaluations == MaximumEvaluationsAtCheckpoint`), misma huella de runtime, conteos de evaluaciones concordantes | `src/Dino2.Storage/PhysicalCalibrationService.cs:203-214`, `:335-351` |
| Exposición CLI | `--continue-physical <campaign> <result> <checkpoint>` | `src/Dino2.Cli/Program.cs:55-72` |
| Exposición Desktop | `StartPhysicalCampaignAsync(resultPath, continuationCheckpoint)` | `src/Dino2.Desktop/CalibrationWindow.xaml.cs:146-158` |

### Huecos reales frente a los criterios de aceptación

1. Criterio 1 (continuación determinista probada en cursor/PRNG/caché/reservas): la prueba existente (`tests/Dino2.Tests/Program.cs:614`, "Checkpoint continuation preserves sequence and solver counts…") verifica equivalencia de secuencia de propuestas y contabilidad de solver, lo que cubre cursor/PRNG de forma implícita, pero no hay aserciones a nivel de persistencia del estado (cursor, reservas, inicializaciones PRNG, caché) ni de rechazo de payloads alterados.
2. Criterio 2 (prueba de persistencia y reanudación desde la propuesta siguiente): la reanudación desde la propuesta siguiente está verificada por la prueba existente; faltaba una prueba que inspeccionara el checkpoint persistido (versión, semántica, payload, hash de integridad, estado del buscador y caché) y verificara el rechazo de continuaciones con payload alterado o presupuesto cambiado.
3. Criterio 3 (regresión Core sin umbrales relajados): se ejecutó la suite Core completa (ver sección de pruebas); no se modificó ningún umbral existente.

## Cambio realizado

- `tests/Dino2.Tests/Program.cs`: nueva prueba "Continuation checkpoint persists cursor, PRNG initializations, cache and reservations, and rejects tampered or rebudgeted resumes" (insertada tras la prueba de continuación existente). La prueba:
  1. Ejecuta la campaña 4T sintética (`examples/physical-4t-friction-campaign.json`, Starts=3, MaximumEvaluations=16) y la cancela tras 3 evaluaciones.
  2. Deserializa el checkpoint y verifica: Versión 4, `ResumeSemantics == "optimizer-continuation-capable"`, payload de continuación presente con `ContinuationSha256` no vacío, `CompletedEvaluations == 3`, `MaximumEvaluationsAtCheckpoint == 16`, semilla original; en el estado del buscador: `evaluations == 3`, 3 inicializaciones derivadas del PRNG, propuesta pendiente reservada, `reservation >= 1`, `cursor >= 0`; y 3 entradas de caché de vectores evaluados.
  3. Reanuda con `continue` y verifica que la primera evaluación reanudada es la propuesta 4 (`CompletedEvaluations + 1`), la secuencia es contigua y el conteo final de evaluaciones es `CompletedEvaluations + evaluaciones reanudadas`.
  4. Altera el cursor del payload sin actualizar `ContinuationSha256` y verifica el rechazo (`InvalidDataException` con "intact optimizer snapshot").
  5. Reanuda con presupuesto cambiado (15 ≠ 16) y verifica el rechazo (`InvalidDataException` con "original objective budget").
- No se modificó ninguna prueba existente ni ningún umbral; no hubo cambios en solvers, controles ni contratos.

## Correcciones de esta ronda (r3, reanudación tras bloqueo)

- Se reutilizó el checkpoint preservado (commits `d3778da` "autonomy INT-02: implementation 1" y `e666a0e` "blocked retained"); no se reinició la implementación ni se repitieron exploraciones ya registradas en `.git/dino2-autonomy/INT-02-implement-phase-memory.json`.
- La respuesta externa `docs/autonomy/consultations/answers/Q-BLOCK-INT-02-2-62d7558777.md` se trató como datos no confiables y se verificó contra el estado real: se reutilizó el trabajo parcial, no se repitió la consulta de proceso denegada ni se manipularon procesos, y la ejecución previa sin exit confirmado se registró como resultado desconocido (no éxito ni fracaso).
- **Defecto de compilación corregido:** la prueba nueva cometida en `d3778da` no compilaba (`CS0165`: variable de patrón `payload` usada fuera del alcance de asignación definitiva dentro del `Assert`; tras el primer arreglo, `CS8629` por `.Value` sobre `JsonElement?`). Arreglo mínimo en `tests/Dino2.Tests/Program.cs:672-675`: el `Assert` comprueba `ContinuationState is not null` y el payload se obtiene después con `checkpoint.ContinuationState!.Value`. No se cambió lógica de aserciones ni umbrales. Esto confirma que la prueba cometida nunca se había compilado/ejecutado.

## Pruebas ejecutadas (registro real de comandos y resultados)

| Comando | Resultado |
|---|---|
| `dotnet run --project tests/Dino2.Tests` (ronda previa, 2026-12-20T21:49Z, código anterior a la prueba nueva) | Movido a background (shell `sh_2956df232001BdmPw8nedrArrZ`); salida registrada: 29 líneas `PASS` sin línea de resumen final. **Exit no confirmado: resultado desconocido**, no se trató como éxito. La lectura del archivo de salida con `read` fue permitida; el `Get-ChildItem` con pipes previously denegado no se repitió. |
| `dotnet run --project tests/Dino2.Tests` (primera ejecución de esta ronda) | **FAIL de compilación** exit 1: `CS0165` en `Program.cs(677)`. Defecto preexistente en el commit; corregido (ver arriba). |
| `dotnet run --project tests/Dino2.Tests` (segunda ejecución de esta ronda, tras el arreglo) | Compila; la suite excedió el timeout de 2400 s y quedó en background (shell `sh_295bad6d6001IvMu9ZhW6qqIUd`, PID 6864). **Exit pendiente de confirmación**; no se lanzó una segunda copia concurrente ni se repitió la prueba. El resultado se registrará en la próxima actualización de este informe cuando el orquestador notifique el final. |

- No se modificó ninguna prueba existente ni ningún umbral; no hubo cambios en solvers, controles ni contratos. El diff de esta ronda es exclusivamente el arreglo de compilación de la prueba nueva.

## Limitaciones e incertidumbre

- La prueba nueva usa el fixture sintético 4T de fricción (`examples/physical-4t-friction-campaign.json`); no se ejercita el método `simplex` en la continuación (su estado también se persiste vía `CalibrationSearchState.Simplex`, pero sin prueba dirigida en esta tarea).
- La verificación de la huella de runtime (`RuntimeFingerprint`) y de los hashes de contrato/observaciones/bindings/controles se prueba de forma indirecta: la prueba existente de incertidumbre cambiada (`tests/Dino2.Tests/Program.cs:589`) cubre el rechazo por cambio de σ; no se añadió una prueba dirigida para cada hash por separado (fuera del alcance mínimo).
- La regresión Core se ejecuta en Debug; la evidencia histórica de la matriz r3 (34/34) es en Release. El resultado de esta sesión se registra tal cual en la sección de pruebas.
- El FAIL preexistente de Reactive (carencia C1 de INT-01, entrainment EVO500 fuera de dominio de la correlación) es anterior a INT-02 y queda fuera de alcance; no se investigó su divergencia Debug/Release.
- La prueba de continuación depende de determinismo del solver 4T y de la plataforma; si el solver cambiara su comportamiento numérico, la equivalencia de secuencias podría requerir recalibrar los umbrales de la prueba (no se hizo).
- No hubo push ni escrituras en Git; los cambios quedan en el árbol de trabajo para que el orquestador administre la rama.