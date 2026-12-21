# OPT-03 — Sensibilidad, interacciones y resultados clasificados (informe de implementación)

- Tarea: `OPT-03` (stream `optimization`), depende de `OPT-02` (núcleo satisfecho: `docs/autonomy/reports/OPT-02-implementation.md`).
- Objetivo: añadir sensibilidad e interacciones de parámetros, y clasificación de resultados con curvas A/B y cambios recomendados con evidencia — con pruebas deterministas en `Dino2.Tests`.
- Estado Git: rama `autonomous/work/opt-03`, HEAD `6d82a11` (`autonomy OPT-03: retained implement progress`), verificado con `git status --short`, `git diff --stat` y `git log --oneline -3` (solo lectura). El núcleo de insights (`src/Dino2.Core/Optimization/DesignInsights.cs`, 334 líneas) y `StudyVerification.ClassifySingle` (`src/Dino2.Core/Studies/StudyVerification.cs`, +23) están commiteados en `6d82a11` (sesiones previas). Esta sesión deja sin commitear: `src/Dino2.Core/Optimization/DesignInsights.cs` (17 +/−: corrección numérica de `LeastSquares`), `tests/Dino2.Tests/DesignEngineChecks.cs` (+241: helper `Near` y 7 pruebas nuevas) y este informe, según `git diff --stat`. Sin push; la rama la administra el orquestador.
- Fecha de ejecución: 2026-12-21 (sesión de corrección de errores de compilación, corrección de un defecto numérico demostrado y pruebas de OPT-03).
- Consulta externa: no hay solicitudes ni respuestas en `docs/autonomy/consultations/` (buzón verificado vacío); no se usó ningún dato externo. Las dudas técnicas se resolvieron con el código y las pruebas del proyecto.

## Método

- Esta sesión corrigió dos defectos demostrados en el estado de trabajo: (1) errores de compilación en las pruebas nuevas de OPT-03, y (2) un defecto numérico en `DesignInsights.LeastSquares` que impedía omitir pares con columna degenerada, al contrario de lo que documenta la propia implementación.
- Verificación con las pruebas deterministas del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`), con funciones conocidas (dobles) y una integración con el simulador 4T real.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Se ejecutó la suite filtrada 3 veces (estado inicial con error de compilación, estado con el defecto numérico demostrado, y estado final corregido). No se repitieron suites completas ni builds de toda la solución sin cambios relevantes; esos los corre el orquestador.

## Archivos

- Commiteados en sesiones previas (`6d82a11`): `src/Dino2.Core/Optimization/DesignInsights.cs` (registros `DesignSensitivity`, `DesignInteraction`, `DesignRecommendation`, `DesignComparison`; métodos `Sensitivity`, `Interactions`, `Recommendations`, `Compare`) y `src/Dino2.Core/Studies/StudyVerification.cs` (`ClassifySingle`: veredicto de escala única).
- Modificado esta sesión: `src/Dino2.Core/Optimization/DesignInsights.cs` — corrección del defecto demostrado en `LeastSquares`: la guarda de pivote cero pasó de comparación exacta (`== 0`) a tolerancia relativa (`|pivote| ≤ escala × 1e-12`, con `escala` = mayor diagonal de la matriz normal original), tanto en la eliminación como en la retro-sustitución. Documentación del método actualizada.
- Modificado esta sesión: `tests/Dino2.Tests/DesignEngineChecks.cs` — se añadió el helper `Near` (comparación con tolerancia) y 7 pruebas nuevas de OPT-03 (ver tabla abajo); se corrigieron errores de compilación (inicializadores `new[]` que inferían `int[]` dentro de `double[][]` → `new double[]`; desreferencia nullable `Advantage.Value` → `Advantage!.Value` tras la aserción de no nulidad).

## Contrato técnico (decisiones de diseño)

| Decisión | Implementación | Justificación |
|---|---|---|
| Reutilizar contratos existentes, no duplicar | `StudyObjective.Preference` para objetivos (signo según minimice/maximice); `StudyVerification.ClassifySingle` para el veredicto A/B | Criterio "no duplicar Studies" (OPT-01); `ClassifySingle` da veredicto de escala única sin banda empírica porque el refinamiento ×2/×4 es alcance de OPT-04 |
| Sensibilidad/interacciones solo sobre la muestra inicial elegible | `InitialSample`: evaluaciones con `CandidateId ≤ SampleSize`, factibles y con puntuación finita del objetivo | Evita el sesgo del afinado adaptativo (ids > SampleSize); los parámetros sin variación o sin pares se omiten (documentado) |
| Interacciones por pares con término cruzado identificable | Ajuste bilineal local con parámetros normalizados a [0,1] sobre su rango editable (`u = (x−mín)/(máx−mín)`); diseño `[1, u_d, u_e, u_d·u_e]`; par omitido si rango < 4 | `c_de` es el contraste de esquinas f(1,1)−f(1,0)−f(0,1)+f(0,0); no se reporta `c_de = 0` como "sin interacción" cuando el término no es identificable (menos de cuatro muestras o columnas degeneradas) |
| Cambios recomendados con evidencia real | Requiere línea base elegible (id 0); candidato recomendado = valor del parámetro en el mejor punto observado de la muestra (máxima preferencia); ganancia esperada = coeficiente de preferencia × Δvalor desde la base | Evidencia observada, no extrapolación libre; sin base elegible no hay cambio defendible (lista vacía); parámetros sin señal lineal (coeficiente 0) se omiten |
| Comparación A/B con curvas | `Compare(campaign, candidate, reference)`: ventaja = Preference(candidato) − Preference(referencia); veredicto vía `ClassifySingle`; curvas traídas de las evaluaciones (`Points`) | Errores de contrato explícitos: mismo id y puntuación ausente lanzan `ArgumentException`; puntuación no finita → `Unavailable` sin ventaja fabricada; error del solver → `DiscretizationSensitive` |
| Mínimos cuadrados deterministas | Ecuaciones normales (XᵀX β = Xᵀy), eliminación gaussiana con pivoteo parcial y guarda de pivote con tolerancia relativa; variable libre → coeficiente 0, sin lanzar | Determinista y sin excepciones; la tolerancia distingue "coeficiente cero" de "no identificable" ante residuos de coma flotante (corrección de esta sesión) |

## Pruebas ejecutadas (resultados reales)

Comando: `dotnet run --project tests/Dino2.Tests -- --design-core` (compila `Dino2.Core` y `Dino2.Tests`). Tres ejecuciones en esta sesión:

1. Estado inicial: fallo de compilación (exit 1), sin pruebas ejecutadas. `DesignEngineChecks.cs`: `CS0029` (no se puede convertir `int[]` en `double[]`) en los inicializadores jagged de las líneas 855, 856, 877, 906, 929, 937, 949, 978 y 993 — `new[] { 15.0, 8 }` dentro de `double[][]` infería `int[]` por el elemento `8`; y `CS8629` (tipo que acepta nulos puede ser nulo) en la línea 1083 — `comparison.Advantage.Value` sin comprobación de nulidad conocida por el compilador.
2. Tras corregir la compilación: `26/27 test groups passed.` (exit 1). Falló «Design engine interacciones: menos de cuatro muestras o columna degenerada omiten el par»: `Con columna degenerada el par debía omitirse (no identificable).` Defecto demostrado en el estado commiteado: con Compression constante (u_e = 1/3 fijo), las columnas del diseño son linealmente dependientes (rango matemático 2 < 4) y el par debía omitirse, pero la guarda de pivote exacta (`== 0`) veía residuos de coma flotante (~1e-16) tras la eliminación, contaba rango 4 y reportaba el par con un `c_de` no identificable.
3. Tras corregir `LeastSquares` (tolerancia relativa): `27/27 test groups passed.` (exit 0).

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
| Design engine sensibilidad: pendientes y coeficiente lineal sobre función conocida | PASS (nueva) |
| Design engine sensibilidad: no elegibles y refinamiento adaptativo excluidos; parámetro sin variación omitido | PASS (nueva) |
| Design engine interacciones: término cruzado bilineal identificable en esquinas | PASS (nueva) |
| Design engine interacciones: menos de cuatro muestras o columna degenerada omiten el par | PASS (nueva; falló en la ejecución 2 frente al defecto demostrado) |
| Design engine cambios recomendados: dirección, ganancia y evidencia; sin base elegible no hay cambio | PASS (nueva) |
| Design engine comparación A/B: veredictos, ventaja y curvas | PASS (nueva) |
| Design engine insights integración 4T: conclusiones con simulador real y curvas | PASS (nueva) |

Salida final: `27/27 test groups passed.` (20 grupos previos + 7 nuevas); el runner devuelve 0 solo con cero fallos. Las pruebas están ejecutadas y en PASS; su aprobación corresponde a la revisión del orquestador, no se declaran aquí aprobadas. La integración 4T ejecuta simulaciones reales (campaña de un parámetro con paso continuo, evaluador `FourStrokeDesignEvaluator`, 3 puntos RPM por candidato) y verifica sensibilidad finita, recomendación dentro del rango editable y curvas A/B reales de 3 puntos.

## Traza de aceptación (criterios de `plan.json` OPT-03)

| Criterio | Evidencia |
|---|---|
| Sensibilidad/interacciones calculadas y expuestas | `DesignInsights.Sensitivity` (pendientes por pares |Δobjetivo/Δparámetro| con rango, coeficiente lineal de mínimos cuadrados y coeficiente normalizado × rango editable) y `DesignInsights.Interactions` (término cruzado c_de de ajuste bilineal con normalización [0,1], pares no identificables omitidos). Solo evaluaciones elegibles de la muestra inicial (id ≤ SampleSize). Pruebas ejecutadas: «sensibilidad: pendientes y coeficiente lineal sobre función conocida», «sensibilidad: no elegibles y refinamiento adaptativo excluidos; parámetro sin variación omitido», «interacciones: término cruzado bilineal identificable en esquinas», «interacciones: menos de cuatro muestras o columna degenerada omiten el par» — todas PASS. |
| Resultados clasificados con curvas A/B | `DesignInsights.Compare` trae las curvas (`Points`) de candidato y referencia, calcula la ventaja de preferencia y clasifica el veredicto con `StudyVerification.ClassifySingle` (Superior/Inferior/Indistinguishable/Unavailable/DiscretizationSensitive; sin banda empírica). Pruebas ejecutadas: «comparación A/B: veredictos, ventaja y curvas» (veredictos, ventaja positiva/negativa/cero, ventaja no fabricada con NaN, error del solver, errores de contrato) y «insights integración 4T: conclusiones con simulador real y curvas» (curvas reales de 3 puntos RPM, veredicto consistente con la ventaja) — ambas PASS. |
| Cambios recomendados con evidencia | `DesignInsights.Recommendations` exige línea base elegible (id 0), recomienda el valor del parámetro en el mejor punto observado (máxima preferencia) y reporta ganancia esperada (coeficiente de preferencia × Δvalor), coeficiente lineal, rango de pendientes y puntuaciones base/mejor. Pruebas ejecutadas: «cambios recomendados: dirección, ganancia y evidencia; sin base elegible no hay cambio» (maximización y minimización, sin base elegible, parámetro sin señal lineal) y la verificación de rango/evidencia finita en la integración 4T — PASS. |

## Correcciones documentadas de esta sesión

1. **Errores de compilación en las pruebas nuevas**: `CS0029` en nueve inicializadores jagged (`new[] { 15.0, 8 }` dentro de `double[][]` infería `int[]` por el elemento entero) → `new double[] { ... }`; `CS8629` en la integración 4T (`comparison.Advantage.Value` sin nulidad conocida por el compilador pese a la aserción previa) → `comparison.Advantage!.Value`, mismo criterio que el resto del archivo. La primera ejecución (exit 1) no ejecutó ninguna prueba.
2. **Defecto numérico demostrado (columna degenerada no omitida)**: la prueba «interacciones: menos de cuatro muestras o columna degenerada» falló (26/27, exit 1) en el estado commiteado. Causa: `LeastSquares` guardaba el pivote cero con comparación exacta (`== 0`); tras la eliminación gaussiana, las columnas linealmente dependientes (Compression constante → u_e fija → columna 2 = ⅓·columna 0, columna 3 = ⅓·columna 1) dejan residuos de coma flotante (~1e-16) que superaban la guarda, el rango se contaba como 4 y el par se reportaba con un `c_de` no identificable — contra lo que documenta la propia implementación («si no, el par se omite»). Corrección: tolerancia relativa `|pivote| ≤ escala × 1e-12` (escala = mayor diagonal original de la matriz normal) en la eliminación y en la retro-sustitución; las rutas de rango completo no cambian (pivotes de orden 1 ≫ tolerancia), así que los casos identificables conservan resultados idénticos. Reconfirmado: 27/27 (exit 0).

## Limitaciones e incertidumbre

- **Curvas no persistidas en el checkpoint**: las evaluaciones recargadas del checkpoint traen `Points` vacíos (las curvas no se serializan, decisión de OPT-02). `Compare` sobre evaluaciones recargadas devuelve curvas vacías; las curvas A/B solo están disponibles en evaluaciones de la ejecución en curso. Documentado en el XML de `DesignComparison`.
- **Veredicto A/B de escala única**: `ClassifySingle` no aplica banda empírica; el refinamiento ×2/×4 con la precisión del solver es alcance de OPT-04. Un veredicto `Superior`/`Inferior` es una comparación de preferencia puntual, no una afirmación de superioridad revalidada.
- **Sensibilidad lineal/local**: los coeficientes son estimadores de mínimos cuadrados sobre la muestra inicial (diferencias finitas por pares + ajuste lineal); con interacciones fuertes o respuesta no lineal, el coeficiente global puede sub/sobreestimar el efecto local. El rango de pendientes por pares acota la variación observada.
- **Ganancia esperada es extrapolación lineal local**: la recomendación usa el coeficiente lineal × Δvalor desde la base hasta el mejor punto observado; la mejor puntuación observada es la evidencia empírica, la ganancia es una estimación.
- **Tolerancia numérica 1e-12**: una columna con señal real menor que escala × 1e-12 se trata como variable libre (par omitido). Es el comportamiento numérico correcto para designs acotados, pero limita la detección de interacciones de magnitud despreciable; el umbral está documentado en `LeastSquares`.
- **Sin validación experimental**: las conclusiones son predicciones del modelo simulado, no potencia de banco; la integración 4T usa presupuesto pequeño. No hay validación estadística ni de calidad frente a métodos de referencia.
- **Solo suite filtrada**: se ejecutó `--design-core` (27 grupos); las suites completas y los builds de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas.
- **Pruebas ejecutadas ≠ aprobadas**: todas las pruebas de la tabla están ejecutadas y en PASS; la aprobación corresponde a la revisión del orquestador. No se declaran aprobadas.

## Pendientes / tareas derivadas

- **OPT-04** (depende de OPT-03): revalidación ×2/×4 con la precisión del solver (rutas 4T `StudyVerification.Compare` / 2T `MultiTwoStrokeStudy.Verify`, o exponer el refinamiento 4T como helper `internal` compartido conservando su criterio exacto), banda empírica para el veredicto A/B y pruebas deterministas y de persistencia.
- **OPT-05** (depende de OPT-04): flujo end-to-end del optimizador (definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar) con integración CLI/Desktop y evidencia reproducible.
- **Persistencia de conclusiones**: si se quiere exponer sensibilidad/interacciones/recomendaciones tras una reanudación, hace falta persistirlas o recalcularlas desde las propuestas (hoy las curvas A/B de evaluaciones recargadas vienen vacías).
- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las correcciones de esta sesión.