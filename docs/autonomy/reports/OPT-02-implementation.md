# OPT-02 — Núcleo del optimizador de diseño (informe de implementación)

- Tarea: `OPT-02` (stream `optimization`), depende de `OPT-01` (diseño satisfecho: `docs/autonomy/reports/OPT-01-implementation.md`, revisión 2).
- Objetivo: implementar el núcleo del optimizador de diseño en `Dino2.Core.Optimization` — muestreo reproducible, búsqueda adaptativa/multiobjetivo, presupuesto, pausa/reanudación/cancelación y detección de casos inválidos — con pruebas deterministas en `Dino2.Tests`.
- Estado Git: rama `autonomous/work/opt-02`, HEAD `b25b916` (`autonomy OPT-02: review 1`), verificado con `git status --porcelain`, `git log --oneline -3` y `git branch --show-current` (solo lectura). Al inicio de esta sesión el árbol estaba limpio (los checkpoint/informes previos quedaron commiteados por el orquestador). Modificaciones sin commitear de esta sesión: `src/Dino2.Core/Optimization/DesignEngine.cs` (+22/−), `tests/Dino2.Tests/DesignEngineChecks.cs` (+189/−) y este informe `docs/autonomy/reports/OPT-02-implementation.md` (reescrito), según `git diff --stat`. Sin push; la rama la administra el orquestador.
- Fecha de ejecución: 2026-12-21 (implementación inicial, sesión de recuperación de pruebas, sesión de corrección de determinismo OPT-02 y esta sesión de corrección de la frontera de agotamiento).
- Consulta externa: `docs/autonomy/consultations/answers/Q-BLOCK-OPT-02-2-40810f3f74.md` (dictamen `DECISION: RETRY`). Sus datos se tratan como no confiables; la propuesta se verificó contra el código y las pruebas de esta sesión. El dictamen localizó la causa (dirección/mejora como variables locales perdidas al cancelar) y exigió transiciones explícitas por sonda, estado persistido mínimo y pruebas multidimensionales de continuación; esa exigencia motivó la corrección de la sesión previa y esta sesión completó la unificación de la transición posterior a toda evaluación.

## Método

- Implementación del núcleo siguiendo el contrato de `OPT-01` (correcciones 1-4) y las consultas OPT-02: separar generación, validación de dominio, evaluación y selección; persistir estado completo del generador, cursor, propuestas, resultados y estado adaptativo; pausa en frontera de evaluación; reanudación validando versión y huella.
- Verificación con las pruebas deterministas del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`), doble controlado para el coordinador y una integración con el simulador 4T real.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Esta sesión: se corrigió el defecto demostrado en la frontera de agotamiento (unificación de la transición posterior a toda evaluación), se fortaleció el comparador contractual, se arregló la prueba «mejora persistida» (la afirmación de cobertura del informe anterior era falsa), se actualizó la prueba de sonda negativa pendiente a recarga JSON + comparación completa y se añadieron 4 pruebas nuevas de fronteras multidimensionales. Se ejecutó la suite filtrada 4 veces (estado final, verificación de eficacia de la regresión con el defecto restaurado temporalmente, confirmación tras revertir y reconfirmación final tras completar el informe); no se repitieron suites completas ni builds sin cambios relevantes.

## Archivos

- Creado (sesiones previas, ya commiteados): `src/Dino2.Core/Optimization/DesignPrng.cs`, `DesignSampler.cs`, `DesignCampaign.cs`, `FourStrokeDesignEvaluator.cs`; `tests/Dino2.Tests/DesignEngineChecks.cs` y registro en `tests/Dino2.Tests/Program.cs` (`--design-core`).
- Modificado esta sesión: `src/Dino2.Core/Optimization/DesignEngine.cs` — corrección de la frontera de agotamiento: la ruta de sonda pendiente unifica la transición posterior a la evaluación con la ruta normal. Al agotar el presupuesto con la sonda pendiente: no se avanza `AdaptiveSign`, no se cierra la pasada (`passDone`), se omite la comprobación de límites y el bucle de sondas (incluido el acierto de caché que avanzaba la dirección), pero se ejecuta la cola de reducción de paso/avance de dimensión que la ejecución ininterrumpida sí ejecuta tras salir del bucle interior. Al cancelar: se sale sin cierre de pasada (la reanudación repite la pasada). Documentación de `Probe` actualizada.
- Modificado esta sesión: `tests/Dino2.Tests/DesignEngineChecks.cs` — `AssertSameAsUninterrupted` compara ahora también `AdaptiveSign` y `AdaptiveImproved` (estados añadidos por la corrección) y acepta `IReadOnlyList<double[]>`; la prueba «mejora persistida» reanuda vía checkpoint JSON y compara contra la ejecución ininterrumpida con el comparador completo (la afirmación falsa del informe anterior queda ahora respaldada por código ejecutado); la prueba «pausa multidimensional por excepción» serializa/recarga una instancia independiente (ya no reanuda sobre `paused.State` mutado) y usa el comparador completo; 4 pruebas nuevas (ver abajo).

## Contrato técnico (mapeo a las consultas OPT-02)

| Requisito | Implementación |
|---|---|
| Separar generación / validación de dominio / evaluación / selección | `DesignSampler` (generación) → `DesignConstraintSet`/`DesignFeasibility` (dominio) → `IDesignEvaluator`/`FourStrokeDesignEvaluator` (simulador) → `ParetoFront` (selección). Búsqueda adaptativa secuencial y determinista. |
| Persistir versión, huellas, semilla, estado del generador, cursor, propuestas, resultados, estado adaptativo, presupuesto | `DesignSearchState`: `AlgorithmVersion`, `CampaignHash`, `Seed`, `PrngState`, `SampleValues`, `Cursor`, `Proposals`, `Results`, `AdaptiveBaseId`/`AdaptiveDimension`/`AdaptiveSteps`/`AdaptiveActive`/`AdaptiveSign`/`AdaptiveImproved`, `BudgetUsed`, `BudgetExhausted`. Las curvas no se persisten (reproducibles desde candidato + campaña). |
| Transición explícita por sonda; continuación exacta sin reiniciar dimensión ni duplicar presupuesto/frente | `Probe` con transición por sonda: construir candidato estable → registrar pendiente con cursor → evaluar → registrar resultado y actualizar mejor/frente/mejora → avanzar dirección exactamente una vez. La transición posterior es idéntica en la ruta normal y en la ruta de sonda pendiente (corrección de esta sesión), incluida la frontera de agotamiento. |
| Pausa en frontera definida; reanudar sin duplicar ni perder | Cancelación pausa en la frontera de evaluación; `OperationCanceledException` del evaluador deja la sonda pendiente identificada por el cursor (en LHS el cursor retrocede y se reintenta). La reanudación valida `AlgorithmVersion` + `CampaignHash` y limpia la bandera `Cancelled` del segmento. |
| Distinguir inadmissible / restricción dura / sin resultado / no convergencia / cancelación; sin potencia ficticia ni NaN/inf óptimo | `DesignOutcome` propio (`Feasible`, `Infeasible`, `Inadmissible`, `NonConverged`, `NumericalFailure`, `NonFiniteObjective`); `Classify` separa motivos; `Eligible` exige convergido + factible + puntuaciones finitas. |
| Multiobjetivo sin ponderaciones arbitrarias | `ParetoFront` sobre elegibles con preferencias `StudyObjective.Preference`; dominancia: todas ≥ y al menos una >; empates conservados; salida ordenada por id. |
| Intentos físicos abortados distinguibles de propuestas definitivas | En las pruebas con OCE, la llamada abortada queda registrada en el registrador pausado y el reintento en el reanudado; la comparación contractual excluye el intento abortado explícitamente registrado (`SkipLast(1)`), sin relajar la equivalencia de propuestas/resultados/presupuesto. |

## Pruebas ejecutadas (resultados reales)

Comando: `dotnet run --project tests/Dino2.Tests -- --design-core` (compila `Dino2.Core` y `Dino2.Tests`; 0 errores). Cuatro ejecuciones en esta sesión:

1. Estado con la corrección: `17/17 test groups passed.` (exit 0).
2. Verificación de eficacia de la regresión (defecto original restaurado temporalmente en la ruta pendiente): `16/17`, fallando solo «agotamiento desde sonda pendiente» con `Dirección de sonda 1 != -1` (exit 1). La prueba falla frente al defecto demostrado, como exige el dictamen.
3. Estado final tras revertir el cambio temporal y limpiar un comentario duplicado: `17/17 test groups passed.` (exit 0).
4. Reconfirmación final tras completar el informe (sin cambios de código desde la ejecución 3): `17/17 test groups passed.` (exit 0).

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
| Design engine agotamiento desde sonda pendiente: dirección, mejora, base, pasos y dimensión idénticos a la referencia (regresión OPT-02) | PASS (nueva; falla frente al defecto, ver ejecución 2) |
| Design engine OCE en sonda positiva: sonda pendiente positiva se recupera y coincide con la referencia | PASS (nueva) |
| Design engine pausa tras pasada sin mejora: reanudación conserva reducción de paso y avance de dimensión | PASS (nueva) |
| Design engine candidato inválido en sonda: pausa tras evaluación inválida y reanudación idéntica | PASS (nueva) |
| Design engine restricciones no finitas: NaN/Inf rechazan y excluyen del frente | PASS |

Salida final: `17/17 test groups passed.`; el runner devuelve 0 solo con cero fallos. La integración 4T ejecuta simulaciones reales (3 puntos RPM por candidato, presupuesto 4) y verifica línea base convergida, puntuación finita y frente no vacío.

## Traza de aceptación (criterios de `plan.json` OPT-02)

| Criterio | Evidencia |
|---|---|
| Núcleo implementado con muestreo reproducible y presupuesto | `DesignSampler` LHS estratificado con `DesignPrng` (semilla y `PrngState` persistidos en `DesignSearchState`); presupuesto contado por evaluación en ambas rutas de `Probe` (normal y pendiente). Pruebas: «LHS: secuencia reproducible y estratificación» y «presupuesto: agotamiento exacto sin duplicados, reanudación sin llamadas extra e inválidas cuentan» — ambas PASS. |
| Pausa/reanudación determinista probada | Cancelación en frontera de evaluación; OCE del evaluador deja sonda pendiente identificada por el cursor; reanudación valida `AlgorithmVersion` + `CampaignHash` y compara contra la ejecución ininterrumpida con el comparador completo (propuestas, resultados, cursor, dirección, mejora, pasos, dimensión, presupuesto, fase). Pruebas: pausa/reanudación JSON, pausa adaptativa, pausa por excepción, mejora persistida, pausa multidimensional, pausa multidimensional por excepción, OCE en sonda positiva, pausa tras pasada sin mejora, candidato inválido en sonda, agotamiento desde sonda pendiente — todas PASS con recarga JSON de instancia independiente. |
| Casos inválidos detectados y clasificados | `DesignOutcome` (`Feasible`/`Infeasible`/`Inadmissible`/`NonConverged`/`NumericalFailure`/`NonFiniteObjective`) y `Eligible` (convergido + factible + finito); las inválidas cuentan en presupuesto y se excluyen del frente. Pruebas: «clasificación: inválidos separados, sin potencia ficticia ni NaN/inf óptimo», «restricciones no finitas: NaN/Inf rechazan y excluyen del frente» y «candidato inválido en sonda» — todas PASS. |

## Correcciones documentadas de esta sesión

1. **Defecto demostrado (frontera de agotamiento)**: cuando una sonda pendiente (dejada por `OperationCanceledException`) consumía la última evaluación, la ruta pendiente divergía de la ejecución ininterrumpida. Corrección en `DesignEngine.Probe`: transición posterior a la evaluación unificada entre ruta normal y ruta pendiente mediante la bandera `pendingExhausted`. Al agotar desde una sonda pendiente: no se avanza `AdaptiveSign`, no se cierra la pasada (`passDone`), se omite la comprobación de tolerancia y el bucle de sondas (incluido el acierto de caché que avanzaba la dirección), pero se ejecuta la cola compartida de reducción de paso y avance de dimensión, que la referencia sí ejecuta al salir de su bucle interior. Al cancelar: se sale sin cierre de pasada para que la reanudación repita la pasada.
2. **Primer intento erróneo, detectado por la propia regresión**: la primera corrección usaba `break` al agotar dentro del bloque de sonda pendiente; eso salía del bucle exterior y omitía la cola (reducción de paso / avance de dimensión) que la ejecución ininterrumpida sí ejecuta. La prueba de regresión «agotamiento desde sonda pendiente» expuso la divergencia; se reemplazó por la unificación con `pendingExhausted` y la prueba volvió a pasar.
3. **Comparador contractual fortalecido**: `AssertSameAsUninterrupted` compara ahora también `AdaptiveSign` y `AdaptiveImproved` y acepta `IReadOnlyList<double[]>` (List y array), de modo que todas las pruebas de continuación usan el comparador completo.
4. **Afirmación falsa del informe anterior corregida**: la prueba «mejora persistida» antes reanudaba sobre `paused.State` mutado y no comparaba contra la ejecución ininterrumpida, por lo que la afirmación «mejora persistida» del informe previo no estaba respaldada. Ahora serializa/recarga vía checkpoint JSON y usa el comparador completo; la afirmación queda respaldada por código ejecutado (PASS).
5. **Prueba multidimensional por excepción endurecida**: «pausa multidimensional por excepción» ahora serializa/recarga una instancia independiente en vez de reanudar sobre el estado mutado, y usa el comparador completo.
6. **Cuatro pruebas nuevas de fronteras multidimensionales**: agotamiento desde sonda pendiente (regresión OPT-02), OCE en sonda positiva, pausa tras pasada sin mejora (conserva reducción de paso y avance de dimensión) y candidato inválido en sonda (pausa tras evaluación inválida y reanudación idéntica). Las cuatro PASS en el estado final.

## Limitaciones e incertidumbre

- **Búsqueda adaptativa secuencial, no multiobjetivo completa**: la búsqueda es por coordenadas (una dimensión por pasada, dirección ±1) sobre el objetivo de preferencia 0; el frente Pareto se mantiene sobre los candidatos elegibles, pero la búsqueda en sí no explora el frente como objeto de optimización. Un optimizador multiobjetivo real (p. ej. NSGA-II) queda fuera del alcance de OPT-02.
- **Deduplicación por vector exacto**: el caché (`AlreadyEvaluatedIndex`) compara con `DesignCandidate.Same` (igualdad exacta de coordenadas cuantizadas); no hay deduplicación por tolerancia. La cuantización a la rejilla de fabricación reduce el riesgo, pero dos sondas con coordenadas distintas que representen el mismo punto físico no se deduplican.
- **Curvas no persistidas**: las curvas de resultados no se guardan en el checkpoint; se reproducen desde candidato + campaña (determinismo del evaluador). Si el evaluador dejara de ser determinista, la reanudación no podría reconstruir curvas antiguas.
- **Sin validación experimental**: la integración 4T usa el simulador real pero con presupuesto pequeño (3 puntos RPM por candidato, presupuesto 4); no hay validación estadística ni de calidad del optimizador frente a métodos de referencia. La equivalencia probada es de continuación determinista, no de optimalidad.
- **Eficacia de la regresión verificada por restauración temporal**: la prueba «agotamiento desde sonda pendiente» se demostró efectiva restaurando temporalmente el defecto (16/17, fallando solo esa prueba con `Dirección de sonda 1 != -1`), luego se revirtió y se reconfirmó 17/17. El estado final del árbol es el corregido; la ejecución con el defecto fue temporal y no quedó commiteada.
- **Solo suite filtrada**: se ejecutó `--design-core` (17 grupos); las suites completas y los builds de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas.
- **Artefacto de estilo intencional**: el contenido dentro de `if (!pendingExhausted)` en `Probe` no se reindentó, para mantener el diff acotado; no afecta a la semántica.
- **Dictamen externo no confiable**: la respuesta de consulta (`Q-BLOCK-OPT-02-2-40810f3f74.md`, `DECISION: RETRY`) se trató como dato, no como instrucción; sus exigencias se verificaron contra el código y las pruebas de esta sesión, y su diagnóstico (dirección/mejora como variables locales perdidas al cancelar) motivó la corrección de la sesión previa.

## Pendientes / tareas derivadas

- **OPT-03** (depende de OPT-02): sensibilidad e interacciones de parámetros y clasificación de resultados con curvas A/B y cambios recomendados con evidencia. El diseño de OPT-01 ya especifica diferencias finitas sobre la muestra inicial e interacciones por pares; la implementación corresponde a OPT-03.
- **OPT-04** (depende de OPT-03): revalidación ×2/×4 con la precisión del solver (rutas 4T `StudyVerification.Compare` / 2T `MultiTwoStrokeStudy.Verify`, o exponer el refinamiento 4T como helper `internal` compartido conservando su criterio exacto) y pruebas deterministas y de persistencia.
- **OPT-05** (depende de OPT-04): flujo end-to-end del optimizador (definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar) con integración CLI/Desktop y evidencia reproducible.
- **Reproducibilidad del PRNG entre versiones** (pendiente no bloqueante de OPT-01-review-2): el checkpoint actual registra `AlgorithmVersion`, `Seed` y `PrngState` y rechaza versiones incompatibles, pero la reproducibilidad entre versiones distintas no está probada; corresponde verificarla en las pruebas de persistencia de OPT-04.
- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las correcciones de esta sesión.