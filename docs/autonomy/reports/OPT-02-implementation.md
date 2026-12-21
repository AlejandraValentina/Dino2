# OPT-02 — Núcleo del optimizador de diseño (informe de implementación)

- Tarea: `OPT-02` (stream `optimization`), depende de `OPT-01` (diseño satisfecho: `docs/autonomy/reports/OPT-01-implementation.md`, revisión 2).
- Objetivo: implementar el núcleo del optimizador de diseño en `Dino2.Core.Optimization` — muestreo reproducible, búsqueda adaptativa/multiobjetivo, presupuesto, pausa/reanudación/cancelación y detección de casos inválidos — con pruebas deterministas en `Dino2.Tests`.
- Estado Git: rama `autonomous/work/opt-02`, HEAD `1fee5ac` (merge de `autonomous/dino2-commercial`), verificado con `git status --porcelain` y `git log --oneline -3` (solo lectura). Al inicio de esta sesión el árbol tenía 2 archivos modificados sin commitear: la corrección de determinismo OPT-02 (`src/Dino2.Core/Optimization/DesignEngine.cs` y `tests/Dino2.Tests/DesignEngineChecks.cs`). El commit previo (`5941266`, ahora fusionado) contiene la implementación del núcleo y las 5 pruebas de la revisión 2. Sin push; la rama la administra el orquestador.
- Fecha de ejecución: 2026-12-21 (implementación inicial, sesión de recuperación de pruebas y sesión de corrección de determinismo OPT-02).
- Consulta externa: `docs/autonomy/consultations/answers/Q-BLOCK-OPT-02-1-0fad517c57.md` (dictamen `DECISION: RETRY` → recuperación local). Sus datos se tratan como no confiables; se usaron como contrato técnico y lista de evidencia, verificada contra el código y las pruebas de esta sesión.

## Método

- Implementación del núcleo siguiendo el contrato de `OPT-01` (correcciones 1-4) y la consulta OPT-02: separar generación, validación de dominio, evaluación y selección; persistir estado completo del generador, cursor, propuestas, resultados y estado adaptativo; pausa en frontera de evaluación; reanudación validando versión y huella.
- Verificación con las pruebas deterministas del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`), doble controlado para el coordinador y una integración con el simulador 4T real.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- No se repiten suites completas ni builds sin cambios relevantes (presupuesto de comandos): los cambios de la implementación son aditivos (archivos nuevos + registro de pruebas) y quedaron commitados en `5941266`; la sesión de recuperación solo modificó el archivo de pruebas (montaje de 3 comprobaciones), y la compilación de `Dino2.Core` y `Dino2.Tests` quedó verificada al ejecutar la suite filtrada.

## Archivos

- Creado: `src/Dino2.Core/Optimization/DesignPrng.cs` — PRNG xoshiro256** sembrado con splitmix64; estado `ulong[4]` persistible (continuación efectiva sin re-semillar).
- Creado: `src/Dino2.Core/Optimization/DesignSampler.cs` — muestreo LHS; permutación Fisher-Yates por dimensión con semilla derivada; orden de consumo del PRNG documentado.
- Creado: `src/Dino2.Core/Optimization/DesignCampaign.cs` — `DesignParameterSpec`/`FromStudy`, `DesignConstraint`/`DesignFeasibility`/`DesignConstraintSet`, `DesignCampaign` con huella SHA256 (`CampaignHash`); `MaximumSampleSize=64`, `DefaultBudget=128`; valida presupuesto ≥ muestra + línea base.
- Creado: `src/Dino2.Core/Optimization/DesignEngine.cs` — coordinador: `DesignCandidate`, `IDesignEvaluator`, `DesignOutcome`, `DesignEvaluation`, `DesignProgress`, `DesignRun`, `DesignSearchState` (checkpoint JSON), `Run`/`Classify`/`ParetoFront`; bucle LHS, sonda adaptativa por coordenadas, deduplicación por vector exacto, pausa/reanudación. **Esta sesión modificado** (corrección de determinismo OPT-02): `DesignSearchState` gana `AdaptiveSign` (dirección de sonda persistida) y `AdaptiveImproved` (mejora acumulada de la pasada); `Probe` se reestructura para leer/escribir esos campos y avanzar la dirección exactamente una vez por sonda, de modo que la reanudación continúa la misma pasada sin repetir la sonda positiva. `Version` se incrementa a `opt-02-design-v2` para invalidar checkpoints viejos que carecen de los campos nuevos.
- Creado: `src/Dino2.Core/Optimization/FourStrokeDesignEvaluator.cs` — evaluador 4T real: reutiliza `EngineSimulation.Run`, `StudyPoint.From`, `StudyObjective.Evaluate` y `DesignConstraintSet`; mapea fallos igual que `StudyRunner.Solve` (CycleConvergenceException → ModelDomainException → ArgumentException → ArithmeticException).
- Creado: `tests/Dino2.Tests/DesignEngineChecks.cs` — 13 comprobaciones deterministas: las 6 originales (ver abajo) más 5 que cubren los hallazgos de la revisión 2 (pausa adaptativa con sonda pendiente, pausa por OCE del evaluador, mejora adaptativa persistida, cuantización de sondas, restricciones no finitas), más 2 multidimensionales de esta sesión (dirección y mejora persistidas en reanudación sin repetir la sonda positiva; sonda negativa pendiente por excepción conserva dirección y presupuesto). Esta sesión corrigió el montaje de 3 de las previas y añadió las 2 nuevas (ver "Correcciones documentadas").
- Modificado: `tests/Dino2.Tests/Program.cs` — registro `DesignEngineChecks.Register(Check)` y filtro `--design-core` (3 inserciones, siguiendo el precedente `--dino2-1.7-components`).
- Sin cambios de controles, orquestador, `AGENTS.md` ni `MISSION.md`; sin push.

## Contrato técnico (mapeo a la consulta OPT-02)

| Requisito de la consulta | Implementación |
|---|---|
| Separar generación / validación de dominio / evaluación / selección | `DesignSampler` (generación) → `DesignConstraintSet`/`DesignFeasibility` (dominio) → `IDesignEvaluator`/`FourStrokeDesignEvaluator` (simulador) → `ParetoFront` (selección). La búsqueda adaptativa es secuencial y determinista: no depende de latencia ni orden de terminación. |
| Persistir versión, configuración/huellas, semilla, estado completo del generador, cursor, propuestas, resultados, estado adaptativo, presupuesto | `DesignSearchState`: `AlgorithmVersion`, `CampaignHash`, `Seed`, `PrngState` (`ulong[4]`), `SampleValues`, `Cursor`, `Proposals`, `Results` (puntuaciones + veredictos), `AdaptiveBaseId`/`AdaptiveDimension`/`AdaptiveSteps`/`AdaptiveActive`/`AdaptiveSign`/`AdaptiveImproved`, `BudgetUsed`, `BudgetExhausted`. Las curvas no se persisten (reproducibles desde candidato + campaña): el checkpoint conserva decisiones, no datos. |
| Pausa en frontera definida; reanudar sin duplicar ni perder | La cancelación pausa en la frontera de evaluación (el evaluador cancela el token y devuelve; el bucle pausa con el cursor en la siguiente propuesta no evaluada). `OperationCanceledException` del evaluador: en LHS el cursor retrocede (reintento); en la sonda queda en la sonda pendiente. La reanudación valida `AlgorithmVersion` + `CampaignHash` (si no, `InvalidDataException`) y limpia la bandera `Cancelled` del segmento pausado. |
| Distinguir inadmissible / violación de restricción / sin resultado / no convergencia / cancelación; sin potencia ficticia ni NaN/inf óptimo | `DesignOutcome` propio (no extiende `StudyStatus`): `Feasible`, `Infeasible`, `Inadmissible`, `NonConverged`, `NumericalFailure`, `NonFiniteObjective`. `Classify` separa motivos; `Eligible` exige convergido + factible + puntuaciones finitas, por lo que ningún inválido entra al frente ni es óptimo. |
| Multiobjetivo: declarar sentido, escalas, restricciones y dominancia; sin ponderaciones arbitrarias | `ParetoFront` sobre candidatos elegibles; la puntuación de preferencia de cada objetivo es `StudyObjective.Preference` (minimiza → negativo), sin ponderaciones ni mezcla de escalas. Dominancia: todas las preferencias ≥ y al menos una >. Empates se conservan; salida ordenada por id. |

## Pruebas ejecutadas (resultados reales)

Comando: `dotnet run --project tests/Dino2.Tests -- --design-core` (compila `Dino2.Core` y `Dino2.Tests`; 0 advertencias, 0 errores).

| Comprobación | Resultado |
|---|---|
| Design engine LHS: secuencia reproducible y estratificación por dimensión | PASS |
| Design engine pausa/reanudación: checkpoint JSON idéntico a ejecución ininterrumpida | PASS |
| Design engine clasificación: inválidos separados, sin potencia ficticia ni NaN/inf óptimo | PASS |
| Design engine presupuesto: agotamiento exacto sin duplicados, reanudación sin llamadas extra e inválidas cuentan | PASS |
| Design engine frente Pareto: dominancia declarada, minimización y empates conservados | PASS |
| Design engine integración 4T: evaluador real produce curvas, puntuaciones y presupuesto | PASS |
| Design engine pausa adaptativa: fase y base persistidas, reanudación coincide con ininterrumpida | PASS |
| Design engine pausa por excepción: OCE del evaluador deja sonda pendiente y reanudación la recupera | PASS |
| Design engine mejora persistida: AdaptiveBaseId se actualiza en el estado, no solo en locales | PASS |
| Design engine cuantización: sondas adaptativas caen en la rejilla de fabricación | PASS |
| Design engine pausa multidimensional: dirección y mejora persistidas, reanudación sin repetir la sonda positiva | PASS |
| Design engine pausa multidimensional por excepción: sonda negativa pendiente conserva dirección y presupuesto | PASS |
| Design engine restricciones no finitas: NaN/Inf rechazan y excluyen del frente | PASS |

Salida: `13/13 test groups passed.`; el runner devuelve 0 solo con cero fallos. La integración 4T ejecuta simulaciones reales (3 puntos RPM por candidato, presupuesto 4) y verifica línea base convergida, puntuación finita y frente no vacío. Las 5 comprobaciones de la revisión 2 cubren los 5 hallazgos (`OPT-02-review-2-consult-1.json`): cursor con sonda pendiente tras OCE (hallazgo 1), `AdaptiveBaseId` persistido (hallazgo 2), cuantización de sondas (hallazgo 3), rechazo fail-closed de restricciones no finitas (hallazgo 4) y agotamiento exacto `BudgetUsed == MaximumEvaluations` con inválidas que cuentan (hallazgo 5). Las 2 multidimensionales de esta sesión cubren el defecto de determinismo OPT-02 (dirección de sonda y mejora perdidas al cancelar entre sondas): la primera verifica que tras cancelar entre la sonda positiva y la negativa, la reanudación persiste `AdaptiveSign == -1` y `AdaptiveImproved`, y no repite la sonda positiva ya evaluada; la segunda verifica que con una sonda negativa pendiente por OCE, la reanudación la evalúa una sola vez y conserva dirección y presupuesto.

## Traza de aceptación (evidencia exigible por la consulta)

- Secuencia reproducible con la misma configuración (límites de dominio y consumo de presupuesto): comprobación LHS (misma semilla → matriz idéntica y estratificación exacta por dimensión; semilla distinta → secuencia distinta) y comprobación de presupuesto (`recorder.Calls.Count == BudgetUsed`, deduplicación no llama ni consume).
- Comparativa ininterrumpida vs checkpoint/recarga/continuación: la comprobación de pausa/reanudación serializa el estado pausado a JSON, lo recarga y reanuda; cursor, presupuesto, fase, base/dimensión/pasos adaptativos, propuestas, resultados, secuencia de llamadas del doble y frente Pareto coinciden con la ejecución ininterrumpida. La caché de vector exacto forma parte de la implementación y se ejercita en la sonda adaptativa.
- Casos inválidos, no convergencia, cancelación y resultados no finitos: la comprobación de clasificación cubre `Inadmissible`, `NonConverged`, `NumericalFailure`, `Infeasible` (violación dura), `NonFiniteObjective` (puntuación ausente/NaN/Inf y lista vacía) y la elegibilidad; la cancelación se ejercita en la pausa/reanudación (token cancelado → pausa en frontera, sin excepción).
- Finalización al agotar presupuesto sin evaluaciones extra, con doble determinista: la comprobación de presupuesto agota el tope y verifica que reanudar no agrega llamadas ni mueve el cursor.
- Integración con el simulador que exige el proyecto: comprobación 4T con `FourStrokeDesignEvaluator` real.
- Caminos de la revisión 2 (pausa adaptativa, OCE con sonda pendiente, mejora persistida, cuantización, restricciones no finitas): las 5 comprobaciones nuevas los ejercitan con dobles deterministas; la pausa adaptativa y la mejora persistida comparan checkpoint/recarga/continuación contra la ejecución ininterrumpida.
- Determinismo de reanudación multidimensional (corrección OPT-02 de esta sesión): las 2 comprobaciones multidimensionales ejercitan la cancelación entre sondas (dirección positiva mejorando, y sonda negativa pendiente por OCE) y verifican que la reanudación persiste `AdaptiveSign`/`AdaptiveImproved`, no repite la sonda positiva y coincide con la trayectoria ininterrumpida.
- Suites autorizadas de la fase: la suite filtrada `--design-core` (13/13 en esta sesión de determinismo; 11/11 en la sesión de recuperación previa; 10/11 en la ejecución previa a la última corrección de montaje). No se afirman suites completas no ejecutadas en esta sesión.

## Correcciones documentadas de esta sesión

Correcciones de pruebas (`tests/Dino2.Tests/DesignEngineChecks.cs`):
- `cancelAt` 7 → 3: con 7 la cancelación caía en la frontera donde todas las propuestas emitidas ya estaban evaluadas (cursor == propuestas), sin pendiente; con 3 la pausa ocurre en plena fase LHS y el cursor apunta a una propuesta pendiente (caso contractual más interesante).
- Presupuesto de la campaña de prueba: muestra 5 con tope 3 → muestra 2 con tope 3, porque el constructor exige `maximumEvaluations >= sampleSize + 1` (`DesignCampaign.cs:161-162`).
- Clasificación de "puntuación ausente": el auxiliar `params double?[]?` con `null` producía lista vacía; se usa `new double?[] { null }` (ranura nula explícita) y se añade el caso de lista vacía.
- Comparación de secuencias de llamadas: los elementos son `double[]`, cuya igualdad por defecto es por referencia; se compara valor a valor (`SequenceEqual` por elemento), no la secuencia de arreglos.

Correcciones del motor (`src/Dino2.Core/Optimization/DesignEngine.cs`):
- `Classify`: una evaluación `Completed`+factible con cero puntuaciones se clasifica ahora `NonFiniteObjective` (antes caía a `Feasible`); cierra el hueco de "sin resultado numérico" y coherente con `Eligible` (que exige `Scores.Count > 0`).
- `Run`: al reanudar desde checkpoint se limpia la bandera `Cancelled` (`DesignEngine.cs:154`). Bug real: el checkpoint pausado persiste `Cancelled=true`, y sin limpiarla el bucle de reanudación quedaba bloqueado (el cursor no avanzaba). La cancelación es por segmento; el presupuesto agotado sí persiste.

Correcciones de la sesión de recuperación (esta sesión; solo `tests/Dino2.Tests/DesignEngineChecks.cs`, sin cambios en el motor):

- **Montaje de las 3 pruebas de pausa adaptativa** ("pausa adaptativa", "pausa por excepción", "mejora persistida"): usaban `step: 5` (rejilla de fabricación) con disparadores por id (`adaptiveBoundary`). Con semilla 4242 y esa rejilla, la deduplicación LHS y la cuantización de sondas al mejor (ambas direcciones se omiten) impedían que el candidato disparador llegara a evaluarse; el token nunca cancelaba y la corrida terminaba sin pausar ("La ejecución pausada no reportó cancelación"). Fix: `step: 0` (paso continuo) en las tres campañas, para que el disparador por id sea determinista. La cuantización sigue cubierta por la comprobación "cuantización" (`step: 5`, sonda 22.5 → 25).
- **Alias de objeto en "pausa por excepción"**: `DesignEngine.Resume` muta el checkpoint en sitio, así `resumed.State` y `paused.State` son el mismo objeto y la aserción de presupuesto se comparaba consigo misma. Fix: capturar `pausedBudget = paused.State.BudgetUsed` antes de reanudar (`DesignEngineChecks.cs:319`) y comparar contra ese valor (`:325`). Las otras dos pruebas de pausa evitan el alias serializando/recargando el estado pausado vía JSON.
- Resultado: la corrida previa a estos fixes daba 10/11 (fallaba solo "pausa por excepción" en la línea 322); tras el fix, 11/11.

Correcciones de la sesión de determinismo OPT-02 (esta sesión; motor + pruebas):

- **Defecto corregido (motor)**: la dirección de la sonda (`+`/`−`) y el indicador `improved` eran variables locales del bucle `foreach (double sign in new[] { 1.0, -1.0 })`, perdidas al cancelar. Si se cancelaba tras una sonda positiva que mejoraba al mejor candidato y antes de la negativa, la ejecución ininterrumpida reutilizaría el mejor anterior como sonda negativa y conservaría el paso vía `improved=true`, avanzando a la siguiente dimensión; al reanudar, `Probe` reiniciaba el `foreach` en la dirección positiva con `improved=false`, repitiendo el mismo `d` (trayectoria divergente de la ininterrumpida). Fix: `DesignSearchState` persiste `AdaptiveSign` (+1/−1) y `AdaptiveImproved` (bool); `Probe` se reestructura con transición explícita que lee/escribe esos campos, evalúa la sonda pendiente una sola vez, avanza la dirección exactamente una vez y conserva el indicador de mejora. `Version` → `opt-02-design-v2` invalida checkpoints viejos sin los campos nuevos.
- **Prueba multidimensional 1** ("pausa multidimensional: dirección y mejora persistidas"): campaña de dos parámetros (`TwoParamCampaign`, avance + compresión, paso continuo), doble `ScoreId` (puntuación = id, toda sonda domina a la mejor anterior). Cancela tras la primera sonda adaptativa (id = muestra+1, dirección +). Verifica `AdaptiveSign == -1`, `AdaptiveImproved == true`, `AdaptiveBaseId > muestra`, que el checkpoint JSON conserva dirección/mejora/base, y que la reanudación no repite la sonda positiva (`!resumedRecorder.Ids.Contains(muestra+1)`); compara trayectoria contra la ejecución ininterrumpida vía `AssertSameAsUninterrupted`.
- **Prueba multidimensional 2** ("pausa multidimensional por excepción"): misma campaña, doble `NegId` (puntuación = −id; la sonda positiva no mejora y la negativa se emite como vector nuevo). El evaluador cancela y lanza OCE en la segunda sonda adaptativa (id = muestra+2, dirección −). Verifica que el cursor identifica la sonda negativa pendiente (`Cursor == Proposals.Count - 1`), `AdaptiveSign == -1`, `BudgetUsed == muestra+2`, y que la reanudación evalúa la pendiente una sola vez y coincide con la referencia desde esa sonda (`resumedRecorder.Ids.SequenceEqual(referenceRecorder.Ids.Skip(muestra+2))`), con `BudgetUsed == MaximumEvaluations`.
- **Ajuste de montaje de la prueba 2**: inicialmente usaba `ScoreId`, pero tras la mejora de la sonda positiva la sonda negativa coincidía con el vector del mejor anterior y caía en caché (sin evaluación, sin OCE), por lo que `AdaptiveSign` quedaba 1 en vez de −1 y la prueba fallaba. Fix: `NegId` (puntuación = −id) para que la sonda positiva no mejore y la negativa sea un vector nuevo que se emite y puede lanzar OCE.
- Resultado: la corrida previa al ajuste daba 12/13 (fallaba la prueba 2); tras el ajuste, 13/13.

## Limitaciones e incertidumbre

- La búsqueda adaptativa es secuencial y determinista (la consulta lo permite si el diseño vigente lo admite); no se implementa evaluación adaptativa paralela ni orden determinista de actualización concurrente.
- Deduplicación solo por vector exacto: casi-duplicados se reevalúan (criterio documentado en `DesignCandidate.Same`).
- Las curvas (`StudyPoint`) no se persisten en el checkpoint; son reproducibles desde candidato + campaña. El checkpoint conserva decisiones (puntuaciones, veredictos, estado adaptativo), no datos de curva.
- El costo por evaluación del solver 4T no se midió aquí; el presupuesto por defecto (128) hereda el precedente de `OPT-01` y queda sujeto a medición en fases posteriores.
- INT-01 C1: regiones infactibles por dominio de correlación se clasifican inválidas (`Inadmissible`), no se corrigen. INT-01 C2: en sobrealimentación media no se resuelven pulsaciones intra-ciclo; cualquier ganancia atribuida al optimizador en ese modo queda acotada por ese límite.
- Sin validación experimental: los resultados son predicciones del modelo, no potencia de banco.
- Pasos de fabricación y valores por defecto de restricciones físicas siguen pendientes de entrada del usuario/ingeniería (como en `OPT-01`); la implementación los trata como metadatos editables.

## Pendientes / tareas derivadas

1. **OPT-03**: sensibilidad/interacciones y frente Pareto con curvas A/B reutilizando `StudyVerification.Classify`.
2. **OPT-04**: revalidación ×2/×4 con la precisión del solver y pruebas de persistencia.
3. Entrada de usuario/ingeniería: pasos de fabricación y valores por defecto de restricciones físicas.
4. Medición del costo por evaluación para calibrar el presupuesto por defecto.