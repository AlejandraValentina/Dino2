# OPT-02 — Núcleo del optimizador de diseño (informe de implementación)

- Tarea: `OPT-02` (stream `optimization`), depende de `OPT-01` (diseño satisfecho: `docs/autonomy/reports/OPT-01-implementation.md`).
- Objetivo: implementar el núcleo del optimizador de diseño en `Dino2.Core.Optimization` — muestreo reproducible, búsqueda adaptativa/multiobjetivo, presupuesto, pausa/reanudación/cancelación y detección de casos inválidos — con pruebas deterministas en `Dino2.Tests`.
- Estado Git: rama `autonomous/work/opt-02`, HEAD `4ec9e04` (`autonomy OPT-02: review 2`), verificado con `git status --short`, `git diff --stat`, `git branch --show-current` y `git log --oneline -3` (solo lectura). El núcleo y las pruebas de revisión 2 están commiteados; esta sesión deja sin commitear: `src/Dino2.Core/Optimization/DesignEngine.cs` (+19/−), `tests/Dino2.Tests/DesignEngineChecks.cs` (+193/−) y este informe reescrito, según `git diff --stat`. Sin push; la rama la administra el orquestador.
- Fecha de ejecución: 2026-12-21 (sesión de corrección de tres defectos demostrados y pruebas de continuación multidimensional).
- Consulta externa: `docs/autonomy/consultations/answers/Q-BLOCK-OPT-02-2-40810f3f74.md` (dictamen `DECISION: RETRY`). Sus datos se tratan como no confiables; la propuesta se verificó contra el código y las pruebas de esta sesión. El dictamen exige (línea 20) corregir este informe para describir solo comparaciones realmente realizadas y distinguir pruebas escritas de pruebas ejecutadas y aprobadas; esa exigencia motiva esta reescritura.

## Método

- Esta sesión corrigió tres defectos demostrados en el estado commiteado (revisión 2): (1) persistencia de puntuaciones no finitas en el checkpoint, (2) una prueba de pausa mal nombrada/mal posicionada, y (3) una afirmación de cobertura falsa en el informe anterior. Además fortaleció la prueba de excepción y añadió tres pruebas de continuación multidimensional.
- Verificación con las pruebas deterministas del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`), doble controlado para el coordinador y una integración con el simulador 4T real.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Se ejecutó la suite filtrada 4 veces (estado inicial con error de compilación, estado corregido, verificación de eficacia de la regresión con el defecto restaurado temporalmente, y reconfirmación final tras revertir). No se repitieron suites completas ni builds de toda la solución sin cambios relevantes; esos los corre el orquestador.

## Archivos

- Creados (sesiones previas, ya commiteados en `4ec9e04`): `src/Dino2.Core/Optimization/DesignPrng.cs`, `DesignSampler.cs`, `DesignCampaign.cs`, `FourStrokeDesignEvaluator.cs`, `DesignEngine.cs`; `tests/Dino2.Tests/DesignEngineChecks.cs` y registro en `tests/Dino2.Tests/Program.cs` (`--design-core`).
- Modificado esta sesión: `src/Dino2.Core/Optimization/DesignEngine.cs` — corrección del defecto de persistencia no finita: `Append` normaliza ahora las puntuaciones no finitas (NaN/±Inf) a ausencia (`null`) al persistir, con el mismo criterio que `DesignViolationRecord.Observed`. `Classify` conserva la clasificación `NonFiniteObjective` (trata puntuación ausente y no finita igual) y `Eligible`/`Pareto` siguen excluyéndolas. Documentación de `DesignSearchState` y `DesignResultRecord` actualizada.
- Modificado esta sesión: `tests/Dino2.Tests/DesignEngineChecks.cs` — se fortaleció «pausa por excepción» (recarga JSON de instancia independiente + comparador completo), se reescribió «pausa tras pasada sin mejora» (cancela tras la sonda negativa para que la transición de cierre ya esté aplicada), se corrigió un error de compilación (`.Count` → `.Length` sobre el array de puntuaciones) y se añadieron 3 pruebas nuevas (ver abajo).

## Contrato técnico (mapeo a las consultas OPT-02)

| Requisito | Implementación |
|---|---|
| Separar generación / validación de dominio / evaluación / selección | `DesignSampler` (generación) → `DesignConstraintSet`/`DesignFeasibility` (dominio) → `IDesignEvaluator`/`FourStrokeDesignEvaluator` (simulador) → `ParetoFront` (selección). Búsqueda adaptativa secuencial y determinista. |
| Persistir versión, huellas, semilla, estado del generador, cursor, propuestas, resultados, estado adaptativo, presupuesto | `DesignSearchState`: `AlgorithmVersion`, `CampaignHash`, `Seed`, `PrngState`, `SampleValues`, `Cursor`, `Proposals`, `Results`, `AdaptiveBaseId`/`AdaptiveDimension`/`AdaptiveSteps`/`AdaptiveActive`/`AdaptiveSign`/`AdaptiveImproved`, `BudgetUsed`, `BudgetExhausted`. Las curvas no se persisten (reproducibles desde candidato + campaña). El checkpoint es serializable con el veredicto JSON predeterminado: las puntuaciones no finitas se normalizan a ausencia al persistir (corrección de esta sesión). |
| Transición explícita por sonda; continuación exacta sin reiniciar dimensión ni duplicar presupuesto/frente | `Probe` con transición por sonda: construir candidato estable → registrar pendiente con cursor → evaluar → registrar resultado y actualizar mejor/frente/mejora → avanzar dirección exactamente una vez. La transición posterior es idéntica en la ruta normal y en la ruta de sonda pendiente. |
| Pausa en frontera definida; reanudar sin duplicar ni perder | Cancelación pausa en la frontera de evaluación; `OperationCanceledException` del evaluador deja la sonda pendiente identificada por el cursor (en LHS el cursor retrocede y se reintenta). La reanudación valida `AlgorithmVersion` + `CampaignHash` y limpia la bandera `Cancelled` del segmento. |
| Distinguir inadmissible / restricción dura / sin resultado / no convergencia / cancelación; sin potencia ficticia ni NaN/inf óptimo | `DesignOutcome` propio (`Feasible`, `Infeasible`, `Inadmissible`, `NonConverged`, `NumericalFailure`, `NonFiniteObjective`); `Classify` separa motivos; `Eligible` exige convergido + factible + puntuaciones finitas. Las puntuaciones no finitas se persisten como ausencia sin perder la clasificación (corrección de esta sesión). |
| Multiobjetivo sin ponderaciones arbitrarias | `ParetoFront` sobre elegibles con preferencias `StudyObjective.Preference`; dominancia: todas ≥ y al menos una >; empates conservados; salida ordenada por id. |
| Intentos físicos abortados distinguibles de propuestas definitivas | En las pruebas con OCE, la llamada abortada queda registrada en el registrador pausado y el reintento en el reanudado; la comparación contractual excluye el intento abortado explícitamente registrado (`SkipLast(1)`), sin relajar la equivalencia de propuestas/resultados/presupuesto. |

## Pruebas ejecutadas (resultados reales)

Comando: `dotnet run --project tests/Dino2.Tests -- --design-core` (compila `Dino2.Core` y `Dino2.Tests`). Cuatro ejecuciones en esta sesión:

1. Estado inicial: fallo de compilación (exit 1). `DesignEngineChecks.cs(743)`: `CS0019` (el operador `==` no se aplica a «grupo de métodos» e `int`) y `CS8602` (desreferencia posiblemente nula). Causa: `record.Scores` es `double?[]` (array, sin propiedad `Count`); `record.Scores.Count` resolvía al grupo de métodos de extensión `Enumerable.Count`. Los otros `.Scores.Count` del archivo son sobre `DesignEvaluation.Scores` (`IReadOnlyList<double?>`, que sí tiene `Count`) y compilan.
2. Tras corregir `.Count` → `.Length` (array): `20/20 test groups passed.` (exit 0).
3. Verificación de eficacia de la regresión (defecto de persistencia no finita restaurado temporalmente en `Append`): `19/20`, fallando solo «puntuaciones no finitas» con `La puntuación no finita debe persistirse normalizada a ausencia con su estado (puntuación NaN)` (exit 1). La prueba falla frente al defecto demostrado, como exige el dictamen.
4. Estado final tras revertir el cambio temporal (diff verificado idéntico al estado corregido): `20/20 test groups passed.` (exit 0).

| Comprobación | Resultado |
|---|---|
| Design engine LHS: secuencia reproducible y estratificación por dimensión | PASS |
| Design engine pausa/reanudación: checkpoint JSON idéntico a ejecución ininterrumpida | PASS |
| Design engine clasificación: inválidos separados, sin potencia ficticia ni NaN/inf óptimo | PASS |
| Design engine presupuesto: agotamiento exacto sin duplicados, reanudación sin llamadas extra e inválidas cuentan | PASS |
| Design engine frente Pareto: dominancia declarada, minimización y empates conservados | PASS |
| Design engine integración 4T: evaluador real produce curvas, puntuaciones y presupuesto | PASS |
| Design engine pausa adaptativa: fase y base persistidas, reanudación coincide con ininterrumpida | PASS |
| Design engine pausa por excepción: OCE del evaluador deja sonda pendiente y reanudación la recupera | PASS (fortalecida: recarga JSON + comparador completo) |
| Design engine mejora persistida: AdaptiveBaseId se actualiza en el estado, no solo en locales | PASS |
| Design engine cuantización: sondas adaptativas caen en la rejilla de fabricación | PASS |
| Design engine pausa multidimensional: dirección y mejora persistidas, reanudación sin repetir la sonda positiva | PASS |
| Design engine pausa multidimensional por excepción: sonda negativa pendiente conserva dirección y presupuesto | PASS |
| Design engine agotamiento desde sonda pendiente: dirección, mejora, base, pasos y dimensión idénticos a la referencia (regresión OPT-02) | PASS |
| Design engine OCE en sonda positiva: sonda pendiente positiva se recupera y coincide con la referencia | PASS |
| Design engine mejora negativa: pausa tras pasada con mejora de la sonda negativa persiste la nueva base | PASS (nueva) |
| Design engine OCE en sonda negativa con mejora: el reintento actualiza base y trayectoria (regresión OPT-02) | PASS (nueva) |
| Design engine pausa tras pasada sin mejora: reanudación conserva reducción de paso y avance de dimensión | PASS (reescrita: cancela tras la sonda negativa) |
| Design engine puntuaciones no finitas: pausa, recarga JSON y continuación con NaN e infinitos (regresión OPT-02) | PASS (nueva; falla frente al defecto, ver ejecución 3) |
| Design engine candidato inválido en sonda: pausa tras evaluación inválida y reanudación idéntica | PASS |
| Design engine restricciones no finitas: NaN/Inf rechazan y excluyen del frente | PASS |

Salida final: `20/20 test groups passed.`; el runner devuelve 0 solo con cero fallos. Las pruebas están ejecutadas y en PASS; su aprobación corresponde a la revisión del orquestador, no se declaran aquí aprobadas. La integración 4T ejecuta simulaciones reales (3 puntos RPM por candidato, presupuesto 4) y verifica línea base convergida, puntuación finita y frente no vacío.

## Traza de aceptación (criterios de `plan.json` OPT-02)

| Criterio | Evidencia |
|---|---|
| Núcleo implementado con muestreo reproducible y presupuesto | `DesignSampler` LHS estratificado con `DesignPrng` (semilla y `PrngState` persistidos en `DesignSearchState`); presupuesto contado por evaluación en ambas rutas de `Probe` (normal y pendiente). Pruebas ejecutadas: «LHS: secuencia reproducible y estratificación» y «presupuesto: agotamiento exacto sin duplicados, reanudación sin llamadas extra e inválidas cuentan» — ambas PASS. |
| Pausa/reanudación determinista probada | Cancelación en frontera de evaluación; OCE del evaluador deja sonda pendiente identificada por el cursor; reanudación valida `AlgorithmVersion` + `CampaignHash` y compara contra la ejecución ininterrumpida con el comparador completo (propuestas, resultados, cursor, dirección, mejora, pasos, dimensión, presupuesto, fase y frente). Esta sesión, cinco pruebas de continuación reconstruyen una instancia independiente vía recarga JSON y usan el comparador completo (verificadas en el diff): pausa por excepción, mejora negativa, OCE en sonda negativa con mejora, pausa tras pasada sin mejora y puntuaciones no finitas. No se afirma que todas las pruebas de continuación usen recarga de instancia independiente; las anteriores se comparan con el comparador completo sobre el estado persistido. Pruebas ejecutadas: todas las de la tabla PASS. |
| Casos inválidos detectados y clasificados | `DesignOutcome` (`Feasible`/`Infeasible`/`Inadmissible`/`NonConverged`/`NumericalFailure`/`NonFiniteObjective`) y `Eligible` (convergido + factible + finito); las inválidas cuentan en presupuesto y se excluyen del frente. Pruebas ejecutadas: «clasificación: inválidos separados, sin potencia ficticia ni NaN/inf óptimo», «restricciones no finitas: NaN/Inf rechazan y excluyen del frente», «candidato inválido en sonda» y «puntuaciones no finitas» (clasificación `NonFiniteObjective` conservada tras recarga) — todas PASS. |

## Correcciones documentadas de esta sesión

1. **Defecto demostrado (persistencia no finita)**: `Append` copiaba las puntuaciones sin normalizar; NaN/±Inf no son serializables con el veredicto JSON predeterminado, por lo que una pausa tras una evaluación `NonFiniteObjective` producía un checkpoint que el propio mecanismo de las pruebas no podía guardar/recargar. Corrección: normalizar a ausencia (`null`) en `Append`, mismo criterio que `Observed`. La clasificación se conserva porque `Classify` trata puntuación ausente y no finita igual; `Eligible`/`Pareto` siguen excluyéndolas. Eficacia verificada restaurando temporalmente el defecto (ejecución 3: 19/20, fallando solo la prueba de regresión).
2. **Defecto demostrado (prueba de pausa mal nombrada/posicionada)**: «pausa tras pasada sin mejora» cancelaba tras la sonda positiva (antes de la sonda negativa y de la transición de cierre), por lo que no ejercitaba el escenario que su nombre afirmaba (pausa tras una pasada completa sin mejora, con la transición ya aplicada). Corrección: reescrita para cancelar tras la sonda negativa (`adaptiveBoundary = SampleSize + 2`), de modo que al pausar la transición de cierre (paso reducido a la mitad, dimensión avanzada, indicador reiniciado) ya está aplicada; asserts de dimensión 1, paso `rango/16`, dirección +1, indicador reiniciado y presupuesto `SampleSize + 3`.
3. **Defecto demostrado (afirmación de cobertura falsa)**: el informe anterior afirmaba que todas las pruebas de pausa/reanudación usaban «recarga JSON de instancia independiente», pero «pausa por excepción» reanudaba sobre `paused.State` mutado (`Run` muta el checkpoint en sitio). Corrección: fortalecida esa prueba (serializa/recarga una instancia independiente y usa el comparador completo) y reescrita la traza de aceptación para describir solo las comparaciones realmente realizadas, distinguiendo pruebas escritas de ejecutadas y de aprobadas (exigencia del dictamen, línea 20).
4. **Error de compilación corregido**: `record.Scores.Count` → `record.Scores.Length` (el array `double?[]` no tiene `Count`; el compilador resolvía al grupo de métodos de extensión `Enumerable.Count`, de ahí `CS0019`, y `CS8602` en cascada).
5. **Tres pruebas nuevas de continuación multidimensional**: mejora negativa (la pasada con mejora de la sonda negativa persiste la nueva base y no reduce el paso), OCE en sonda negativa con mejora (el reintento actualiza base y trayectoria; regresión OPT-02) y puntuaciones no finitas (pausa → recarga JSON → continuación con NaN y ambos infinitos; regresión del defecto 1). Las tres PASS en el estado final y la de regresión falla frente al defecto (ejecución 3).

## Limitaciones e incertidumbre

- **Búsqueda adaptativa secuencial, no multiobjetivo completa**: la búsqueda es por coordenadas (una dimensión por pasada, dirección ±1) sobre el objetivo de preferencia 0; el frente Pareto se mantiene sobre los candidatos elegibles, pero la búsqueda en sí no explora el frente como objeto de optimización. Un optimizador multiobjetivo real (p. ej. NSGA-II) queda fuera del alcance de OPT-02.
- **Deduplicación por vector exacto**: el caché (`AlreadyEvaluatedIndex`) compara con `DesignCandidate.Same` (igualdad exacta de coordenadas cuantizadas); no hay deduplicación por tolerancia. Dos sondas con coordenadas distintas que representen el mismo punto físico no se deduplican.
- **Curvas no persistidas**: las curvas de resultados no se guardan en el checkpoint; se reproducen desde candidato + campaña (determinismo del evaluador). Si el evaluador dejara de ser determinista, la reanudación no podría reconstruir curvas antiguas.
- **Normalización de no finitas pierde el valor**: al persistir, una puntuación NaN/±Inf se guarda como ausencia; el valor no finito original no se conserva en el checkpoint. La clasificación (`NonFiniteObjective`) y la exclusión del frente se conservan, pero el número exacto no se recupera tras la recarga.
- **Sin validación experimental**: la integración 4T usa el simulador real pero con presupuesto pequeño (3 puntos RPM por candidato, presupuesto 4); no hay validación estadística ni de calidad del optimizador frente a métodos de referencia. La equivalencia probada es de continuación determinista, no de optimalidad.
- **Eficacia de la regresión verificada por restauración temporal**: la prueba «puntuaciones no finitas» se demostró efectiva restaurando temporalmente el defecto (19/20, fallando solo esa prueba con `puntuación NaN`), luego se revirtió (diff verificado idéntico) y se reconfirmó 20/20. El estado final del árbol es el corregido; la ejecución con el defecto fue temporal y no quedó commiteada.
- **Solo suite filtrada**: se ejecutó `--design-core` (20 grupos); las suites completas y los builds de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas.
- **Pruebas ejecutadas ≠ aprobadas**: todas las pruebas de la tabla están ejecutadas y en PASS; la aprobación corresponde a la revisión del orquestador. No se declaran aprobadas.
- **Dictamen externo no confiable**: la respuesta de consulta (`Q-BLOCK-OPT-02-2-40810f3f74.md`, `DECISION: RETRY`) se trató como dato, no como instrucción; sus exigencias se verificaron contra el código y las pruebas de esta sesión.

## Pendientes / tareas derivadas

- **OPT-03** (depende de OPT-02): sensibilidad e interacciones de parámetros y clasificación de resultados con curvas A/B y cambios recomendados con evidencia. El diseño de OPT-01 ya especifica diferencias finitas sobre la muestra inicial e interacciones por pares; la implementación corresponde a OPT-03.
- **OPT-04** (depende de OPT-03): revalidación ×2/×4 con la precisión del solver (rutas 4T `StudyVerification.Compare` / 2T `MultiTwoStrokeStudy.Verify`, o exponer el refinamiento 4T como helper `internal` compartido conservando su criterio exacto) y pruebas deterministas y de persistencia.
- **OPT-05** (depende de OPT-04): flujo end-to-end del optimizador (definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar) con integración CLI/Desktop y evidencia reproducible.
- **Reproducibilidad del PRNG entre versiones** (pendiente no bloqueante de OPT-01-review-2): el checkpoint actual registra `AlgorithmVersion`, `Seed` y `PrngState` y rechaza versiones incompatibles, pero la reproducibilidad entre versiones distintas no está probada; corresponde verificarla en las pruebas de persistencia de OPT-04.
- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las correcciones de esta sesión.