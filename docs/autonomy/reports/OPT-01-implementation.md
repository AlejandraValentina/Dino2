# OPT-01 — Diseño del motor de optimización de diseño (informe de implementación)

- Tarea: `OPT-01` (stream `optimization`, `docs/autonomy/plan.json:186-197`), depende de `INT-01` (satisfecha: `docs/autonomy/reports/INT-01-implementation.md`).
- Objetivo: diseño del motor de optimización de diseño independiente de UI (objetivos de potencia pico y potencia/par en banda RPM, restricciones físicas y de fabricación, línea base inmutable, parámetros y límites editables, muestreo inicial reproducible); la implementación corresponde a `OPT-02`.
- Estado Git al inicio de esta fase: rama `autonomous/work/opt-01`, HEAD `46c1520` ("autonomy OPT-01: review 1"), árbol de trabajo limpio (verificado con `git status --porcelain` y `git log --oneline -8`, solo lectura). Esta sesión corrige el diseño tras la revisión 1 (dictamen `docs/autonomy/reports/OPT-01-review-1.json`, no modificado).
- Fecha de ejecución: 2026-12-20; revisión 2 (correcciones de la revisión 1): 2026-12-21.
- Consultas externas: sin respuestas OPT-01 en `docs/autonomy/consultations/answers/` (verificado con `read` del directorio y `glob` de requests); no se crearon solicitudes ni permisos; todas las decisiones se resuelven con evidencia local.

## Método

- Reuso del checkpoint de investigación: el diseño está en `docs/autonomy/reports/OPT-01-research.md` (commit `6979513`, revisado por `46c1520`); esta sesión no reescribe ni reinicia desde cero, solo corrige las inconsistencias señaladas por la revisión 1 (ver "Correcciones").
- Verificación de las referencias de código del diseño con `read`/`glob`/`grep` (sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura).
- Tarea de diseño sin cambios de código: no hay pruebas afectadas ni fallo que reproducir; no se repiten suites ni builds sin cambios relevantes (presupuesto de comandos). La verificación del diseño es la comprobación estática de referencias (tabla siguiente).
- Registro de fase `.git/dino2-autonomy/OPT-01-implement-phase-memory.json`: solo lecturas previas en esta fase; sin pruebas ni escrituras registradas antes de esta sesión.

## Verificación de referencias del diseño (evidencia de esta sesión)

| Referencia del diseño | Verificación |
|---|---|
| `StudyPlan`: ≤96 variantes, ≤240/120 puntos RPM, workers ≤4, `DuctWork` | Confirmado en `src/Dino2.Core/Studies/StudyPlan.cs:12-18,91-97` |
| `StudyObjective`: 6 objetivos (`PeakPower`, `PeakTorque`, `MeanPower`, `MeanTorque`, `HighTorqueLimitedLowLoss`, `MinimumBsfc`), bandas RPM, promedio trapecial uniforme | Confirmado en `src/Dino2.Core/Studies/StudyObjective.cs:3,36-60,66-73` |
| `StudyRunner.Solve`: `ModelDomainException`→`Inadmissible`, base id 0 primero, workers ≤4, `ResultProvenance.Capture` | Confirmado en `src/Dino2.Core/Studies/StudyRunner.cs:37,57,74,87-100` |
| `StudyParameters.All`: 18 parámetros con límites físicos (`Minimum`/`Maximum`) y lectura/escritura vía `with` | Confirmado en `src/Dino2.Core/Studies/StudyParameters.cs:6-11,24-56` |
| `StudyVerification`: refinamiento ×1/×2/×4, paso angular ≥0,025°, celdas ≤256; `Classify` pública y reutilizable; `Refine` es `private` y exclusivo de 4T (corrección de esta sesión) | Confirmado en `src/Dino2.Core/Studies/StudyVerification.cs:97-112,114-136` |
| `MultiTwoStrokeStudy`: costo estimado ≤160, puntos ≤36, `Cost` | Confirmado en `src/Dino2.Core/TwoStroke/MultiTwoStrokeStudy.cs:27-29,34-48` |
| `CalibrationEngine`: `Random(seed)` semilla 1601, coordinate/simplex, estado de continuación | Confirmado en `src/Dino2.Core/Calibration/CalibrationEngine.cs:12-14,37-53` |
| `EngineSimulation.Run` despacha sobrealimentación media / termoquímico / Otto | Confirmado en `src/Dino2.Core/Thermochemistry/ReactiveSimulator.cs:9-16` |
| INT-01 C2: pulsaciones intra-ciclo no resueltas en el modo medio | Confirmado en `src/Dino2.Core/Supercharging/FourStrokeSupercharging.cs:14-15` |
| Patrón de consumo UI: `Task.Run` + progreso, `Rank` | Confirmado en `src/Dino2.Desktop/StudyPanel.xaml.cs:219,306` |
| Archivos de estudio con procedencia | Confirmado en `src/Dino2.Storage/StudyFiles.cs:72-77`, `src/Dino2.Storage/MultiFiles.cs:231` |
| Hash SHA256 de identidad de campaña/configuración | Confirmado en `src/Dino2.Storage/PhysicalCalibrationService.cs:425-427` (corrección de cita, ver abajo) |

Todas las referencias del diseño coinciden con el código actual; ninguna decisión de diseño queda sin sustento local.

## Correcciones a los informes de esta tarea (documentadas)

Todas las correcciones de esta sesión se hicieron solo en `docs/autonomy/reports/OPT-01-research.md` (informe de investigación de esta misma tarea) y en este informe; se preservaron hallazgos y decisiones previas. No se modificó ningún otro informe ni el dictamen de auditoría (`OPT-01-review-1.json`).

- Corrección 1 (sesión anterior): las citas `PhysicalCalibrationService.cs:426-428` (3 lugares: fila de persistencia/procedencia, "Línea base inmutable", "Presupuesto, pausa y reanudación") se corrigieron a `src/Dino2.Storage/PhysicalCalibrationService.cs:425-427`. Motivo: el archivo vive en el proyecto `Dino2.Storage` (no en `Dino2.Core`), y la verificación de identidad (hash SHA256 de la campaña y de la configuración base, con `InvalidDataException` si no coincide) ocupa las líneas 425-427; la línea 428 es una sentencia ajena al patrón.
- Corrección 2 (esta sesión, contrato de objetivos incompleto): el diseño proponía una curva común `DesignPoint` que no es compatible con `StudyObjective.Evaluate`, que solo acepta `IReadOnlyList<StudyPoint>` (`StudyObjective.cs:36`), y `StudyPoint` contiene campos ausentes de `DesignPoint` (`StudyRunner.cs:8-12`), sin adaptador especificado. Se corrigió la sección "Contratos de evaluación": el contrato común es `StudyPoint`, siguiendo el precedente del adaptador 2T que ya construye `StudyPoint` desde la curva multicilíndrico (`MultiTwoStrokeStudy.cs:115-125`) y del mapeo 4T `StudyPoint.From(FourStrokePoint)` (`StudyRunner.cs:14-18`). No se reimplementan fórmulas de objetivos; se elimina el tipo paralelo `DesignPoint`.
- Corrección 3 (esta sesión, clasificación de restricciones no cerrada): el diseño pedía clasificar la violación de restricción dura como `Infeasible`, pero `StudyStatus` solo define `Completed`, `Inadmissible`, `NonConverged` y `NumericalFailure` (`StudyRunner.cs:6`). Se corrigió la sección "Restricciones": la violación dura se registra en un resultado propio `DesignFeasibility` (`Feasible`/`Infeasible` con motivos estructurados: id de restricción, valor observado, límite) que conserva separadamente el `StudyStatus` del solver; en la clasificación persistida de inválidos, la violación dura se reporta como `Inadmissible` con motivo estructurado (mismo criterio que `ModelDomainException` → `Inadmissible`). No se inventa un valor del enum `StudyStatus`.
- Corrección 4 (esta sesión, falsa reutilización de refinamiento): este informe afirmaba (y el diseño usaba) que se reutiliza `StudyVerification.Classify`/`Refine`, pero `Refine` es `private` y exclusivo de `FourStrokeConfiguration` (`StudyVerification.cs:97-112`); solo `Classify` es público. Además ya existe una vía 2T específica: `MultiTwoStrokeStudy.Verify` (pública, `MultiTwoStrokeStudy.cs:128-133`) → `MultiTwoStrokeComparison.Verify`/`Refine` (`internal`, `MultiTwoStrokeStudy.cs:164-235`). Se corrigió la sección "Revalidación" del diseño y la traza de aceptación de este informe: la revalidación usa las rutas 4T/2T existentes (o, como cambio mínimo en OPT-04, exponer el refinamiento 4T como helper `internal` compartido conservando su criterio exacto), sin copiar el algoritmo de refinamiento.

## Archivos

- Modificado: `docs/autonomy/reports/OPT-01-research.md` — sesión anterior: corrección de citas (3 reemplazos); esta sesión: 5 reemplazos documentados arriba (contrato común `StudyPoint` en "Contratos de evaluación", cierre de clasificación de restricciones duras en "Restricciones", revalidación sin `Refine` privado en "Revalidación", nota de `Refine` private en la tabla de `StudyVerification`, y limitación del adaptador 2T actualizada a `MultiTwoStrokeStudy.cs:115-125`). Hallazgos y decisiones preservados.
- Modificado: `docs/autonomy/reports/OPT-01-implementation.md` (este informe: estado Git, tabla de referencias, correcciones, traza y limitaciones actualizadas).
- Sin cambios de código de producto, pruebas, controles ni orquestador; sin push; la rama la administra el orquestador. El dictamen `docs/autonomy/reports/OPT-01-review-1.json` no se modificó.

## Pruebas ejecutadas

| Comando | Resultado |
|---|---|
| Ninguno | Tarea de diseño sin cambios de código: no hay pruebas afectadas ni fallo que reproducir. Las suites completas ya están registradas en `docs/autonomy/reports/INT-01-implementation.md` (build 0 advertencias/0 errores; FourStroke 25/25; Reactive 23/24 con FAIL C1; Multicylinder PASS; TwoStroke PASS; Studies 7/7) y no se repiten sin cambios relevantes (instrucción de presupuesto). |

La verificación de esta fase es estática (tabla de referencias): todas las referencias del diseño fueron comprobadas contra el código actual y coinciden, salvo la cita corregida arriba. No se inventa ningún PASS de suite en esta sesión.

## Traza de aceptación

- "Diseño documentado en docs/autonomy/ con objetivos, restricciones, presupuesto y muestreo": cubierto por `docs/autonomy/reports/OPT-01-research.md` (secciones "Diseño propuesto": contratos de evaluación, restricciones duras/blandas de fabricación y físicas, muestreo LHS con PRNG version-estable, presupuesto de 128 evaluaciones con workers ≤4 y tope de tiempo, pausa/reanudación con checkpoint).
- "Independiente de UI (Core)": espacio de nombres `Dino2.Core.Optimization` sin WPF; consumo vía el patrón `StudyPanel`/CLI (`Task.Run` + `IProgress`), verificado en `src/Dino2.Desktop/StudyPanel.xaml.cs:219`.
- "No duplica Studies ni Calibration": reutiliza `StudyObjective` (evaluando sobre el contrato común `StudyPoint`), `StudyStatus`, `StudyParameters.All`, `StudyVerification.Classify` (pública) y las rutas existentes de revalidación 4T (`StudyVerification.Compare`) y 2T (`MultiTwoStrokeComparison.Verify` vía `MultiTwoStrokeStudy.Verify`); `StudyVerification.Refine` es `private` y 4T-only, por lo que no se afirma su reutilización directa ni se copia el algoritmo (corrección 4); y los patrones de persistencia/procedencia. La búsqueda del optimizador de diseño (maximización con restricciones: LHS + sonda adaptativa por coordenadas + frente Pareto) es un contrato distinto del ajuste por mínimos cuadrados a observaciones de `CalibrationEngine`.

## Limitaciones e incertidumbre

- El costo por evaluación del solver (segundos–minutos según conductos/RPM) no se midió en esta sesión; el presupuesto inicial (128 evaluaciones) es una propuesta con precedente de tope de variantes (`StudyPlan.MaximumVariants`=96), sujeta a medición en OPT-02.
- Pasos de fabricación y valores por defecto de restricciones físicas (presión/temperatura pico máximas): sin fuente local; no se inventan; quedan como metadatos editables pendientes de entrada del usuario/ingeniería. Bloquea solo los valores por defecto, no el diseño ni la implementación.
- INT-01 C1: regiones de parámetros pueden ser infactibles por dominio de correlación (EVO tardío); el optimizador las clasifica como inválidas, no las corrige.
- INT-01 C2: en sobrealimentación media no se resuelven pulsaciones intra-ciclo; cualquier ganancia atribuida al optimizador en ese modo queda acotada por ese límite documentado.
- Sin validación experimental de resultados de optimización: son predicciones del modelo, no potencia de banco.
- La factibilidad del adaptador 2T queda demostrada: el mapeo de la curva 2T al contrato común `StudyPoint` ya existe en `MultiTwoStrokeStudy.Score` (`src/Dino2.Core/TwoStroke/MultiTwoStrokeStudy.cs:115-125`); el evaluador de diseño reutiliza ese patrón, no lo reinventa.
- `DesignFeasibility` (resultado propio de restricciones con motivos estructurados) y la exposición del refinamiento 4T como helper `internal` compartido son tipos/cambios mínimos que corresponden a OPT-02/OPT-04; esta tarea de diseño los especifica pero no los implementa. Si OPT-04 opta por no exponer el helper, la revalidación 4T queda limitada a la ruta pública `StudyVerification.Compare` sobre un `StudyPlan` de un candidato.
- Las pruebas deterministas de muestreo, pausa/reanudación y presupuesto corresponden a OPT-02 (suite `Dino2.Tests`), no a esta tarea de diseño.

## Pendientes / tareas derivadas

1. **OPT-02** implementa este diseño: `DesignCampaign`, `DesignEvaluator` (4T y 2T), LHS con PRNG documentado, presupuesto, pausa/reanudación determinista, clasificación de inválidos; pruebas en `Dino2.Tests`.
2. **OPT-03** añade sensibilidad/interacciones y frente Pareto con curvas A/B reutilizando `StudyVerification.Classify`.
3. **OPT-04** revalidación ×2/×4 con la precisión del solver y pruebas de persistencia; proyecto original intacto salvo aceptación explícita.
4. Entrada de usuario/ingeniería pendiente: pasos de fabricación y valores por defecto de restricciones físicas.