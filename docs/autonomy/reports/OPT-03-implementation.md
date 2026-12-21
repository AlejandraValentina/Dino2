# OPT-03 — Sensibilidad, interacciones y resultados clasificados (informe de implementación)

- Tarea: `OPT-03` (stream `optimization`), depende de `OPT-02` (núcleo satisfecho: `docs/autonomy/reports/OPT-02-implementation.md`).
- Objetivo: añadir sensibilidad e interacciones de parámetros, y clasificación de resultados con curvas A/B y cambios recomendados con evidencia — con pruebas deterministas en `Dino2.Tests`.
- Estado Git: rama `autonomous/work/opt-03`, HEAD `93b53b9` (`autonomy OPT-03: review 1`), verificado con `git status --short` (árbol limpio al inicio), `git diff --stat` y `git log --oneline -5` (solo lectura). El núcleo de insights (`src/Dino2.Core/Optimization/DesignInsights.cs`) y `StudyVerification.ClassifySingle` (`src/Dino2.Core/Studies/StudyVerification.cs`) están commiteados en sesiones previas (`6d82a11`, `2099aaf`). Esta sesión deja sin commitear: `src/Dino2.Core/Optimization/DesignInsights.cs` (58 cambios: corrección de los dos defectos de la revisión 1) y `tests/Dino2.Tests/DesignEngineChecks.cs` (+66: 2 regresiones nuevas y 2 comentarios actualizados), según `git diff --stat`. Sin push; la rama la administra el orquestador.
- Fecha de ejecución: 2026-12-21 (sesión de corrección de los defectos demostrados en `docs/autonomy/reports/OPT-03-review-1.json`).
- Consulta externa: el buzón `docs/autonomy/consultations/` está vacío (verificado con glob); no hubo respuestas que consultar al inicio de la fase. Los dos defectos de la revisión se resolvieron con evidencia local (código y pruebas del proyecto); no se necesitó permiso adicional ni consulta externa.

## Método

- Esta sesión corrigió los dos defectos demostrables señalados por la revisión 1 (`OPT-03-review-1.json`, veredicto `fix`): (1) `DesignInsights.Compare` no exigía elegibilidad en los lados del contraste, permitiendo declarar `Superior` a un candidato infeasible; (2) `DesignInsights.Recommendations` podía emitir dirección y `ExpectedGain` contradictorias con el mejor resultado observado.
- Verificación con la suite filtrada determinista del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`), con funciones conocidas (dobles) y la integración 4T ya existente.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Se ejecutó la suite filtrada 1 vez en esta sesión (estado final corregido, 29/29 PASS, exit 0). No se repitieron suites completas ni builds de toda la solución sin cambios relevantes; esos los corre el orquestador tras la auditoría.

## Archivos

- Commiteados en sesiones previas: `src/Dino2.Core/Optimization/DesignInsights.cs` (registros `DesignSensitivity`, `DesignInteraction`, `DesignRecommendation`, `DesignComparison`; métodos `Sensitivity`, `Interactions`, `Recommendations`, `Compare`) y `src/Dino2.Core/Studies/StudyVerification.cs` (`ClassifySingle`).
- Modificado esta sesión: `src/Dino2.Core/Optimization/DesignInsights.cs` — corrección de los dos defectos de la revisión 1 (detalle en «Correcciones de esta sesión»).
- Modificado esta sesión: `tests/Dino2.Tests/DesignEngineChecks.cs` — 2 pruebas nuevas de regresión (ver tabla) y 2 comentarios actualizados al nuevo criterio de `ExpectedGain`/omisión; ninguna prueba previa fue relajada.

## Correcciones de esta sesión (defectos de la revisión 1)

1. **`Compare` clasificaba evaluaciones no elegibles**: la clase declara trabajar solo con evaluaciones elegibles, pero `Compare` no comprobaba `Status`, `Feasibility` ni `Eligible`. `FourStrokeDesignEvaluator.Build` puede producir una evaluación `Completed` con puntuación finita y `Feasibility=false` al violar una restricción dura (por sustitución, un candidato infeasible con score 6000 frente a una referencia válida con 5000 obtenía `Advantage=1000` y `StudyVerdict.Superior` — un diseño prohibido podía presentarse como superior). Corrección: tras las comprobaciones de contrato (ids distintos, puntuación presente), si `candidate` o `reference` no son `Eligible` (convergido + factible + puntuaciones finitas), la comparación se clasifica `Unavailable` con ventaja `null` (no se fabrica ventaja entre un lado inválido y uno válido) y las curvas se conservan. `ClassifySingle` ya devuelve `Unavailable` con ventaja ausente, así que no se duplica lógica de veredicto. Regresiones nuevas: candidato infeasible (Completed, score finito, `Feasibility=false`) vs referencia válida; referencia infeasible vs candidato válido; candidato no convergido con score finito. Los tres casos dan `Unavailable` sin ventaja; las curvas se conservan.
2. **`Recommendations` podía contradecir su propia evidencia**: con maximización, valores [15,10,20,30] y scores [50,150,140,140], el coeficiente lineal es 8/7 > 0 pero el mejor punto es id=1 en 10; el método antiguo recomendaba 15→10 y calculaba `ExpectedGain = (8/7)·(−5) = −40/7 < 0`, aunque la ganancia observada es +100 y el signo del coeficiente indica aumentar el parámetro. También emitía `CurrentValue==RecommendedValue` con `ExpectedGain=0` cuando la base es el mejor punto. Corrección: la recomendación se ancla en la evidencia observada — candidato recomendado = valor del parámetro en el mejor punto observado de la muestra (máxima preferencia, empate: primero, determinista); `ExpectedGain` = ganancia observada de preferencia base→mejor punto (`Preference(best) − Preference(base) > 0`), no una extrapolación lineal. El coeficiente lineal y el rango de pendientes se reportan como evidencia adicional y ya no condicionan la dirección. Se omite el parámetro si el mejor punto no cambia su valor respecto a la base, y no hay cambios si la base es el mejor punto (o empata con él). Se añadió `BestCandidateId` al registro `DesignRecommendation` para trazabilidad de la evidencia (el punto observado que la respalda). Regresiones nuevas: el caso no monótono exacto de la revisión (recomienda 15→10 con ganancia observada +100, `BestCandidateId=1`, coeficiente 8/7 conservado como evidencia) y el caso base óptima (lista vacía). Las pruebas previas siguen en PASS: en los casos lineales monótonos la ganancia observada coincide con la ganancia lineal que assertaban (15 y 5), y el parámetro constante se omite porque el mejor punto no cambia su valor (mismo resultado, criterio documentado actualizado).

## Contrato técnico (decisiones de diseño)

| Decisión | Implementación | Justificación |
|---|---|---|
| Reutilizar contratos existentes, no duplicar | `StudyObjective.Preference` para objetivos (signo según minimice/maximice); `StudyVerification.ClassifySingle` para el veredicto A/B | Criterio "no duplicar Studies" (OPT-01); `ClassifySingle` da veredicto de escala única sin banda empírica porque el refinamiento ×2/×4 es alcance de OPT-04 |
| Sensibilidad/interacciones solo sobre la muestra inicial elegible | `InitialSample`: evaluaciones con `CandidateId ≤ SampleSize`, factibles y con puntuación finita del objetivo | Evita el sesgo del afinado adaptativo (ids > SampleSize); los parámetros sin variación o sin pares se omiten (documentado) |
| Interacciones por pares con término cruzado identificable | Ajuste bilineal local con parámetros normalizados a [0,1] sobre su rango editable; diseño `[1, u_d, u_e, u_d·u_e]`; par omitido si rango < 4 | `c_de` es el contraste de esquinas; no se reporta `c_de = 0` como "sin interacción" cuando el término no es identificable |
| Comparación A/B solo entre evaluaciones elegibles | `Compare` exige `Eligible` en ambos lados; si no, `Unavailable` sin ventaja fabricada y curvas conservadas | Un diseño prohibido (restricción dura violada) o no convergido no puede declararse `Superior`; la ventaja entre un lado inválido y uno válido no es una comparación de preferencia meaningful (corrección revisión 1) |
| Cambios recomendados anclados en evidencia observada | Recomendación = valor del parámetro en el mejor punto observado; `ExpectedGain` = ganancia observada de preferencia base→mejor punto; `BestCandidateId` trazable; sin mejora observada (base óptima o empate) no hay cambios | Coherencia dirección↔evidencia: la ganancia reportada es la mejora real observada, no una extrapolación lineal que puede contradecirla (corrección revisión 1) |
| Mínimos cuadrados deterministas | Ecuaciones normales (XᵀX β = Xᵀy), eliminación gaussiana con pivoteo parcial y guarda de pivote con tolerancia relativa | Determinista y sin excepciones; la tolerancia distingue "coeficiente cero" de "no identificable" ante residuos de coma flotante (corrección de sesión previa) |

## Pruebas ejecutadas (resultados reales)

Comando: `dotnet run --project tests/Dino2.Tests -- --design-core` (compila `Dino2.Core` y `Dino2.Tests`). Una ejecución en esta sesión, estado final corregido: `29/29 test groups passed.` (exit 0).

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
| Design engine agotamiento desde sonda pendiente: dirección, mejora, base, pasos y dimensión idénticos a la referencia (regresión OPT-02) | PASS |
| Design engine OCE en sonda positiva: sonda pendiente positiva se recupera y coincide con la referencia | PASS |
| Design engine mejora negativa: pausa tras pasada con mejora de la sonda negativa persiste la nueva base | PASS |
| Design engine OCE en sonda negativa con mejora: el reintento actualiza base y trayectoria (regresión OPT-02) | PASS |
| Design engine pausa tras pasada sin mejora: reanudación conserva reducción de paso y avance de dimensión | PASS |
| Design engine puntuaciones no finitas: pausa, recarga JSON y continuación con NaN e infinitos (regresión OPT-02) | PASS |
| Design engine candidato inválido en sonda: pausa tras evaluación inválida y reanudación idéntica | PASS |
| Design engine restricciones no finitas: NaN/Inf rechazan y excluyen del frente | PASS |
| Design engine sensibilidad: pendientes y coeficiente lineal sobre función conocida | PASS |
| Design engine sensibilidad: no elegibles y refinamiento adaptativo excluidos; parámetro sin variación omitido | PASS |
| Design engine interacciones: término cruzado bilineal identificable en esquinas | PASS |
| Design engine interacciones: menos de cuatro muestras o columna degenerada omiten el par | PASS |
| Design engine cambios recomendados: dirección, ganancia y evidencia; sin base elegible no hay cambio | PASS (comentarios actualizados al nuevo criterio; aserciones sin cambios) |
| Design engine comparación A/B: veredictos, ventaja y curvas | PASS |
| Design engine comparación A/B: evaluaciones no elegibles no se clasifican (regresión revisión OPT-03) | PASS (nueva) |
| Design engine cambios recomendados: coherencia con la evidencia observada (regresión revisión OPT-03) | PASS (nueva) |
| Design engine insights integración 4T: conclusiones con simulador real y curvas | PASS |

Las pruebas están ejecutadas y en PASS; su aprobación corresponde a la revisión del orquestador, no se declaran aquí aprobadas. La integración 4T ejecuta simulaciones reales (campaña de un parámetro con paso continuo, evaluador `FourStrokeDesignEvaluator`, 3 puntos RPM por candidato) y verifica sensibilidad finita, recomendación dentro del rango editable y curvas A/B reales de 3 puntos.

## Traza de aceptación (criterios de la tarea OPT-03)

| Criterio | Evidencia |
|---|---|
| Sensibilidad/interacciones calculadas y expuestas | `DesignInsights.Sensitivity` (pendientes por pares |Δobjetivo/Δparámetro| con rango, coeficiente lineal de mínimos cuadrados y coeficiente normalizado × rango editable) y `DesignInsights.Interactions` (término cruzado c_de de ajuste bilineal con normalización [0,1], pares no identificables omitidos). Solo evaluaciones elegibles de la muestra inicial (id ≤ SampleSize). Pruebas: 4 grupos de sensibilidad/interacciones — todas PASS. |
| Resultados clasificados con curvas A/B | `DesignInsights.Compare` trae las curvas (`Points`) de candidato y referencia, calcula la ventaja de preferencia y clasifica el veredicto con `StudyVerification.ClassifySingle`; solo entre evaluaciones elegibles (corrección revisión 1: no elegibles → `Unavailable` sin ventaja). Pruebas: «comparación A/B: veredictos, ventaja y curvas», «comparación A/B: evaluaciones no elegibles no se clasifican» (candidato infeasible, referencia infeasible, candidato no convergido) y la integración 4T (curvas reales de 3 puntos RPM, veredicto consistente con la ventaja) — todas PASS. |
| Cambios recomendados con evidencia | `DesignInsights.Recommendations` exige línea base elegible (id 0), recomienda el valor del parámetro en el mejor punto observado y reporta la ganancia observada de preferencia base→mejor punto, coeficiente lineal, rango de pendientes, puntuaciones base/mejor y `BestCandidateId` (trazabilidad). Sin mejora observada no hay cambios. Pruebas: «cambios recomendados: dirección, ganancia y evidencia; sin base elegible no hay cambio», «cambios recomendados: coherencia con la evidencia observada» (caso no monótono de la revisión y base óptima) y la verificación de rango/evidencia finita en la integración 4T — todas PASS. |

## Limitaciones e incertidumbre

- **Curvas no persistidas en el checkpoint**: las evaluaciones recargadas del checkpoint traen `Points` vacíos (las curvas no se serializan, decisión de OPT-02). `Compare` sobre evaluaciones recargadas devuelve curvas vacías; las curvas A/B solo están disponibles en evaluaciones de la ejecución en curso. Documentado en el XML de `DesignComparison`.
- **Veredicto A/B de escala única**: `ClassifySingle` no aplica banda empírica; el refinamiento ×2/×4 con la precisión del solver es alcance de OPT-04. Un veredicto `Superior`/`Inferior` es una comparación de preferencia puntual, no una afirmación de superioridad revalidada.
- **Ganancia observada es efecto conjunto base→mejor punto**: en campañas multidimensionales, la recomendación por parámetro es el valor de ese parámetro en el mejor punto observado y la ganancia reportada es la mejora total observada, no una descomposición del efecto por parámetro. Documentado en el XML de `Recommendations`.
- **Sensibilidad lineal/local**: los coeficientes son estimadores de mínimos cuadrados sobre la muestra inicial (diferencias finitas por pares + ajuste lineal); con interacciones fuertes o respuesta no lineal, el coeficiente global puede sub/sobreestimar el efecto local. El coeficiente ya no condiciona la dirección de la recomendación (es evidencia adicional), pero sigue expuesto y puede divergir de la mejora observada en respuestas no monótonas.
- **Tolerancia numérica 1e-12**: una columna con señal real menor que escala × 1e-12 se trata como variable libre (par omitido). Limita la detección de interacciones de magnitud despreciable; umbral documentado en `LeastSquares`.
- **Sin validación experimental**: las conclusiones son predicciones del modelo simulado, no potencia de banco; la integración 4T usa presupuesto pequeño. No hay validación estadística ni de calidad frente a métodos de referencia.
- **Solo suite filtrada**: se ejecutó `--design-core` (29 grupos); las suites completas y los builds de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas.
- **Pruebas ejecutadas ≠ aprobadas**: todas las pruebas de la tabla están ejecutadas y en PASS; la aprobación corresponde a la revisión del orquestador. No se declaran aprobadas.
- **Empate base/mejor punto**: si la base empata con otro punto (preferencia igual), se conserva la base (orden determinista) y no hay cambios; no se distingue "mejora nula real" de "mejora no detectada".

## Pendientes / tareas derivadas

- **OPT-04** (depende de OPT-03): revalidación ×2/×4 con la precisión del solver (rutas 4T `StudyVerification.Compare` / 2T `MultiTwoStrokeStudy.Verify`, o exponer el refinamiento 4T como helper `internal` compartido conservando su criterio exacto), banda empírica para el veredicto A/B y pruebas deterministas y de persistencia.
- **OPT-05** (depende de OPT-04): flujo end-to-end del optimizador (definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar) con integración CLI/Desktop y evidencia reproducible.
- **Persistencia de conclusiones**: si se quiere exponer sensibilidad/interacciones/recomendaciones tras una reanudación, hace falta persistirlas o recalcularlas desde las propuestas (hoy las curvas A/B de evaluaciones recargadas vienen vacías).
- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las correcciones de esta sesión.