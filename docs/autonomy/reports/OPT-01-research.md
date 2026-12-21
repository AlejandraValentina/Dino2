# OPT-01 — Diseño del motor de optimización de diseño (informe de investigación)

- Tarea: `OPT-01` (stream `optimization`, `docs/autonomy/plan.json:186-197`), depende de `INT-01`.
- Objetivo: diseñar el motor de optimización de diseño independiente de UI: objetivos de potencia pico y potencia/par en intervalo RPM, restricciones físicas y de fabricación, línea base inmutable, parámetros y límites editables, muestreo inicial reproducible; sin duplicar Studies/StudyRunner (rejilla) ni la calibración física.
- Estado Git al inicio: rama `autonomous/work/opt-01`, HEAD `91c7630`, árbol de trabajo limpio (verificado con `git status -sb` y `git rev-parse --short HEAD`, solo lectura).
- Fecha de ejecución: 2026-12-20.
- Consultas externas: no se crearon solicitudes ni permisos; todas las decisiones se resuelven con evidencia local del repositorio. No hay respuestas en `docs/autonomy/consultations/answers/` para OPT-01 (verificado con `glob`).

## Método

- Exploración estática con `read`/`glob`/`grep` sobre `src/Dino2.Core`, `src/Dino2.Storage` y el registro de fase `.git/dino2-autonomy/OPT-01-research-phase-memory.json`.
- El registro de fase confirma que la ronda anterior solo hizo lecturas/búsquedas (sin pruebas ni escrituras); no hay informe previo que corregir. Los `jsonl` de sesiones previas (`OPT-01-research-*.jsonl`) son registros de streaming de la sesión interrumpida, sin conclusiones adicionales.
- No se modificó código de producto ni controles; único entregable es este informe.
- No se ejecutaron suites: es una tarea de diseño sin cambios de código, y las suites completas ya están registradas en `docs/autonomy/reports/INT-01-implementation.md` (build 0/0, FourStroke 25/25, Reactive 23/24 con FAIL C1, Multicylinder PASS, TwoStroke PASS, Studies 7/7). No hay causa concreta que justifique repetirlas (instrucción de presupuesto).

## Estado existente (evidencia con referencia a código)

### Lo que ya existe y NO se debe duplicar

| Componente | Qué hace | Referencia |
|---|---|---|
| `StudyPlan` | Rejilla determinista de 1–3 parámetros con incremento fijo; ≤96 variantes, ≤240 puntos RPM (120 con conductos), tope de trabajo 1D; valida incrementos que alcanzan el final exacto | `src/Dino2.Core/Studies/StudyPlan.cs:12-18,34-87,105-122` |
| `StudyRunner` | Ejecuta la rejilla con ≤4 workers, línea base id 0 primero, clasifica fallos (`Completed/Inadmissible/NonConverged/NumericalFailure`) y rankea por objetivo | `src/Dino2.Core/Studies/StudyRunner.cs:6,29-114` |
| `StudyObjective` | Objetivos escalares: `PeakPower`, `PeakTorque`, `MeanPower`, `MeanTorque`, `HighTorqueLimitedLowLoss`, `MinimumBsfc`, con bandas RPM y promedio trapecial uniforme; `ObjectiveValue` con exclusión | `src/Dino2.Core/Studies/StudyObjective.cs:3-6,36-60,66-73,78-81` |
| `StudyParameters` | 18 parámetros de estudio con límites físicos (`Minimum`/`Maximum`) y lectura/escritura sobre la configuración | `src/Dino2.Core/Studies/StudyParameters.cs:6-11,24-56` |
| `StudyVerification` | Revalidación por refinamiento ×1/×2/×4 del solver (paso angular, tolerancias, celdas ≤256) y clasificación `Superior/Inferior/Indistinguishable/DiscretizationSensitive/Unavailable` con banda empírica; `Classify` es función pura pública reutilizable; `Refine` es `private` y exclusivo de 4T (`StudyVerification.cs:97-112`) | `src/Dino2.Core/Studies/StudyVerification.cs:43-85,97-112,114-136` |
| `CalibrationEngine` | Ajuste por mínimos cuadrados acotado a observaciones físicas: PRNG sembrado (`Random(seed)`, semilla 1601 por defecto), multiarranque, búsqueda coordinate/simplex, estado de continuación `CalibrationSearchState`, checkpoints, presupuesto `maximumEvaluations` | `src/Dino2.Core/Calibration/CalibrationEngine.cs:12-57`; `CalibrationSearchState.cs` |
| `EngineSimulation.Run` | Punto de entrada 4T: despacha sobrealimentación media / termoquímico / Otto según la configuración | `src/Dino2.Core/Thermochemistry/ReactiveSimulator.cs:9-16` |
| `TwoStrokeStudy` / `MultiTwoStrokeStudy` | Rejilla 2T que reutiliza `StudyObjective`/`StudyStatus`; tope propio de costo (160) y puntos (36) | `src/Dino2.Core/TwoStroke/MultiTwoStrokeStudy.cs:20-30,34-48` |
| Persistencia y procedencia | JSON con hash SHA256 de entrada (`src/Dino2.Storage/PhysicalCalibrationService.cs:425-427`), `ResultProvenance.Capture` (`StudyRunner.cs:74`), archivos de estudio en `Dino2.Storage` (`StudyFiles.cs:72`, `MultiFiles.cs:231`) | ver referencias |
| Patrón de consumo UI | Desktop ejecuta `StudyRunner.Run` en `Task.Run` con progreso (`src/Dino2.Desktop/StudyPanel.xaml.cs:219,306`); el núcleo no depende de WPF | ver referencia |

### Hallazgos de INT-01 relevantes para el diseño (dependencia satisfecha)

- **C1 — guardas de dominio**: con EVO tardío, el acoplamiento de entrainment lanza `ModelDomainException` (`OutsideCorrelationDomain`) de forma determinista (`docs/autonomy/reports/INT-01-implementation.md:30-34`). El optimizador debe tratar esto como candidato **inválido/infeasible clasificado**, nunca como fallo del motor ni como crash.
- **C2 — sobrealimentación media**: las pulsaciones intra-ciclo del compresor no se resuelven en el modo medio (`src/Dino2.Core/Supercharging/FourStrokeSupercharging.cs:14-15`). El optimizador no debe atribuir a la optimización ganancias de pulsaciones no modeladas.
- Los solvers 0D/1D están acoplados y verificados por las suites existentes; el optimizador se apoya en ellos sin reescritura.

## Diseño propuesto

### Ubicación y contorno

- Nuevo espacio de nombres `Dino2.Core.Optimization` (proyecto `Dino2.Core`, sin referencia a WPF). La UI (Desktop/CLI) consume el motor con el mismo patrón que `StudyPanel` (`Task.Run` + `IProgress`), por lo que el núcleo es independiente de UI (criterio de aceptación).
- El motor expone: `DesignCampaign` (definición + presupuesto), `DesignEngine.Run(campaign, workers, cancellation, progress)`, `DesignEngine.Pause/Resume` vía estado serializable, y `DesignResult` con candidatos clasificados.

### Contratos de evaluación (sin duplicar Studies ni Calibration)

- **Reutilizar, no reimplementar**: `StudyObjective` (ya cubre potencia pico y potencia/par en banda RPM), `StudyStatus` (clasificación de fallos), `StudyVerification.Classify` (función pura de veredictos) y `StudyParameters.All` (límites físicos de referencia). El optimizador agrega encima: restricciones, muestreo aleatorio reproducible, búsqueda adaptativa y multiobjetivo.
- **Contrato común de curva: `StudyPoint`, no un tipo nuevo** (corrección: antes se proponía `DesignPoint`): `StudyObjective.Evaluate` solo acepta `IReadOnlyList<StudyPoint>` (`StudyObjective.cs:36`) y `StudyPoint` contiene campos ausentes de una curva mínima (`StudyRunner.cs:8-12`: potencia indicada, eficiencia volumétrica, trabajo neto, ciclos, error periódico, residuos de masa/energía, extrapolación de correlación de llama). Un `DesignPoint` obligaría a un adaptador de conversión no especificado o a reimplementar fórmulas de objetivos, contrariando "no duplicar". El mapeo ya está demostrado: el adaptador 2T construye `StudyPoint` desde la curva multicilíndrico (`MultiTwoStrokeStudy.cs:115-125`, función `Points` dentro de `Score`) y el 4T vía `StudyPoint.From(FourStrokePoint)` (`StudyRunner.cs:14-18`). `DesignEvaluator` produce `IReadOnlyList<StudyPoint>` directamente y llama a `StudyObjective.Evaluate` sin reimplementar sus fórmulas. Los fallos se mapean a `StudyStatus` con el mismo criterio que `StudyRunner.Solve` (`StudyRunner.cs:87-100`), incluyendo `ModelDomainException` → `Inadmissible` (INT-01 C1).
- **Diferencia frente a Calibration**: la calibración ajusta parámetros a observaciones medidas por mínimos cuadrados (`CalibrationEngine.cs:8-9`); el optimizador de diseño maximiza objetivos de desempeño bajo restricciones de fabricación/física. Contratos, objetivos y salidas distintos; no hay solapamiento funcional.

### Línea base inmutable

- `DesignBaseline` captura la configuración base una sola vez al crear la campaña: registro inmutable + hash SHA256 de la configuración serializada (patrón `ResultProvenance`/`src/Dino2.Storage/PhysicalCalibrationService.cs:425-427`).
- Todos los candidatos se derivan con `with` (copia funcional, como `StudyParameters`); ninguna operación modifica la base. La base se reevalúa en cada revalidación con la precisión del solver, y los veredictos se expresan como ventaja contra la base (patrón `StudyVerification`).

### Parámetros y límites editables

- `DesignParameterSpec`: id, etiqueta, unidad, mínimo/máximo (editable por campaña, validados contra los límites físicos de `StudyParameters.All` como cota), paso de fabricación (continuo o discreto), y lectura/escritura sobre la configuración.
- Los límites editables son metadatos de la campaña (JSON), no del proyecto original; cambiar límites no reescribe el proyecto base salvo aceptación explícita (misión, objetivo 4).
- 2T: los parámetros específicos de 2T (barrido, transfer, reed) se añaden como specs propios del evaluador 2T sin tocar los specs 4T existentes.

### Restricciones (físicas y de fabricación)

- Registro `DesignConstraint` con clasificación **dura** (rechaza el candidato) o **blanda** (penalización/orden Pareto). **Cierre de clasificación de restricciones duras** (corrección: antes se pedía clasificar como `Infeasible`, estado inexistente): `StudyStatus` solo define `Completed`, `Inadmissible`, `NonConverged` y `NumericalFailure` (`StudyRunner.cs:6`); el diseño no inventa un valor del enum. La violación de restricción dura se registra en un resultado propio del optimizador, `DesignFeasibility` (`Feasible` / `Infeasible` con motivos estructurados: id de restricción, valor observado y límite), que conserva **separadamente** el `StudyStatus` del solver y el veredicto de restricciones. En la clasificación persistida de inválidos, un candidato que viola una restricción dura se reporta con `StudyStatus.Inadmissible` y el motivo estructurado de la restricción (mismo criterio que `ModelDomainException` → `Inadmissible` en `StudyRunner.Solve`), sin confundir el estado del solver con el resultado de restricciones:
  - Físicas duras: presión pico máxima, temperatura pico máxima, convergencia requerida (`NonConverged` → inválido), completitud de la banda RPM, guardas de dominio de correlación (`OutsideCorrelationDomain` → inválido, INT-01 C1).
  - Físicas blandas: margen de par en baja (patrón `HighTorqueLimitedLowLoss`), BMEP mínimo.
  - Fabricación: ajuste a paso discreto (alzadas, diámetros normalizados, relación de compresión entera, incrementos de longitud de conducto). **No se inventan tolerancias**: los pasos son metadatos editables de la campaña; los valores por defecto quedan pendientes de entrada del usuario/ingeniería (registrado en Pendientes).
- Detección y clasificación de casos inválidos: todo candidato no convergido, fuera de dominio o que viola restricción dura se clasifica y se registra con motivo (criterio de aceptación de OPT-02).

### Muestreo inicial reproducible

- **Alternativas contrastadas**:
  1. Rejilla fija: descartada — duplica `StudyPlan` (criterio de aceptación).
  2. Aleatorio uniforme sembrado: reproducible pero con cobertura pobre en pocas dimensiones.
  3. **Latin hypercube (LHS) con PRNG propio documentado**: elegido. Estratificación por dimensión (permutación sembrada por dimensión, muestra en el centro de cada estrato), reproducible especificando el algoritmo y la semilla en el estado. Cota inicial: ≤6 parámetros libres (justificación: el presupuesto de evaluaciones y el precedente de ≤3 ejes en Studies; más dimensiones exigen muestreo mayor).
  4. Secuencias Sobol: mejor cobertura, pero requiere implementación documentada de números de dirección; se pospone hasta que OPT-02 lo justifique con mediciones de costo.
- **PRNG**: se especifica un generador autocontenido y version-estable (p. ej. splitmix64/xoshiro256** con semilla entera registrada en el estado), en lugar de `System.Random(seed)`: el algoritmo de `System.Random` cambió entre versiones de .NET y `CalibrationEngine.cs:44-45` solo garantiza la secuencia histórica dentro de la versión actual. La semilla y el algoritmo se guardan en el checkpoint para reproducibilidad exacta entre ejecuciones y versiones.

### Búsqueda adaptativa y multiobjetivo (cuando se justifique)

- Etapa 1: muestreo LHS sembrado (tamaño inicial ≤ presupuesto/4).
- Etapa 2: sonda adaptativa de mejora por coordenadas con reducción de paso (patrón de búsqueda local; distinto del simplex de calibración porque el contrato es maximización con restricciones, no ajuste).
- Etapa 3 (opcional, solo si queda presupuesto y ≥3 dimensiones activas): relleno con superficie RBF sobre las evaluaciones existentes; se justifica con mediciones de costo de OPT-02, no se presume.
- Multiobjetivo: con ≥2 objetivos activos se mantiene un frente Pareto (dominancia) en vez de un escalar único; la clasificación de resultados reutiliza `StudyVerification.Classify` (curvas A/B, veredictos) para OPT-03.
- Sensibilidad e interacciones (OPT-03): diferencias finitas sobre la muestra inicial (rango |Δobjetivo/Δparámetro|) e interacciones por pares mediante los términos cruzados del ajuste local; diseño aquí, implementación en OPT-03.

### Presupuesto, pausa y reanudación

- Presupuesto: contador de evaluaciones con tope editable (propuesta inicial 128, precedentes: `StudyPlan.MaximumVariants`=96 y tope de trabajo 1D), tope de tiempo de pared, workers ≤4 (`StudyPlan.MaximumWorkers`), y estimación de costo por evaluación reutilizando `StudyPlan.DuctWork` (4T) y `MultiTwoStrokeStudy.Cost` (2T) para acotar campañas antes de ejecutar.
- Pausa/cancelación/reanudación: `DesignSearchState` serializable (cursor, PRNG, mejor vector, evaluaciones, reservas) siguiendo el patrón `CalibrationSearchState` + checkpoint con hash SHA256 de la entrada de campaña (`src/Dino2.Storage/PhysicalCalibrationService.cs:425-427`). La reanudación es determinista: misma semilla + mismo cursor → misma secuencia de propuestas.
- Pruebas deterministas de pausa/reanudación y presupuesto quedan para OPT-02 (suite `Dino2.Tests`, para no crear un proyecto fuera de las suites autorizadas del verificador).

### Revalidación de mejores candidatos (diseño para OPT-04)

- Revalidación ×2/×4 **sin copiar algoritmos de refinamiento** (corrección: `StudyVerification.Refine` es `private` y exclusivo de `FourStrokeConfiguration`, `StudyVerification.cs:97-112`; no es reutilizable desde fuera y solo `Classify` es público). Rutas existentes a reutilizar: 4T vía `StudyVerification.Compare` (pública, sobre `StudyPlan`/`StudyRun`, `StudyVerification.cs:14-95`); si OPT-04 necesita refinar fuera de un `StudyPlan`, el cambio mínimo es exponer el refinamiento 4T como helper `internal` compartido, conservando su criterio exacto (paso angular /escala con mínimo 0,025°, tolerancias /escala², celdas ≤256) sin reimplementarlo. 2T vía la ruta ya existente `MultiTwoStrokeStudy.Verify` (pública, `MultiTwoStrokeStudy.cs:128-133`) → `MultiTwoStrokeComparison.Verify`/`Refine` (`internal`, `MultiTwoStrokeStudy.cs:164-235`). Veredicto con banda empírica vía `StudyVerification.Classify` (pública, `StudyVerification.cs:114-136`), reevaluando candidato y base con la precisión del solver.
- Documentado: la revalidación confirma consistencia numérica, **no** potencia real; no se confundir predicción con medición (misión, objetivo 4).

### Persistencia

- Campaña y resultados como JSON en el directorio del proyecto (patrón `Dino2.Storage`): definición (objetivos, restricciones, límites, semilla), checkpoints de búsqueda, y resultados clasificados con curvas A/B y procedencia (`ResultProvenance`).
- El proyecto original no se modifica salvo aceptación explícita (misión, objetivo 4); el optimizador trabaja sobre copias `with` de la configuración base.

## Contraste de alternativas (resumen de decisiones)

| Decisión | Alternativa descartada | Justificación |
|---|---|---|
| Muestreo LHS sembrado | Rejilla fija | La rejilla duplica `StudyPlan` (criterio de aceptación de OPT-01) |
| PRNG autocontenido version-estable | `System.Random(seed)` | Algoritmo de `System.Random` cambió entre versiones de .NET; la semilla sola no garantiza reproducibilidad entre runtime (`CalibrationEngine.cs:44-45` documenta la dependencia de la secuencia histórica) |
| Sonda adaptativa por coordenadas + RBF opcional | Simplex de calibración reutilizado | Contrato distinto: maximización con restricciones vs mínimos cuadrados a observaciones (`CalibrationEngine.cs:8-9`); reutilizarlo mezclaría responsabilidades |
| Frente Pareto con ≥2 objetivos | Scalarización única | La misión exige multiobjetivo "cuando se justifique"; la dominancia evita pesos arbitrarios no evidenciados |
| Reutilizar `StudyObjective`/`StudyStatus`/`Classify` | Redefinir objetivos y veredictos | Criterio "no duplicar Studies"; los contratos existentes cubren potencia pico y potencia/par en banda RPM |
| Tests en `Dino2.Tests` | Nuevo proyecto de pruebas | Las suites autorizadas del verificador son fijas; un csproj nuevo quedaría fuera de la verificación obligatoria |

## Limitaciones e incertidumbre

- El costo por evaluación del solver (segundos–minutos según conductos/RPM) no se midió en esta sesión; el presupuesto inicial (128 evaluaciones) es una propuesta con precedente de tope de variantes, sujeta a medición en OPT-02.
- Los pasos de fabricación y los valores por defecto de restricciones físicas no tienen fuente local: no se inventan; quedan como metadatos editables pendientes de entrada del usuario (ver Pendientes).
- INT-01 C1 implica que regiones de parámetros pueden ser infactibles por diseño (dominio de correlación); el optimizador las clasifica, no las corrige.
- INT-01 C2: en sobrealimentación media no se resuelven pulsaciones intra-ciclo; cualquier ganancia atribuida al optimizador en ese modo queda acotada por ese límite documentado.
- No hay validación experimental de resultados de optimización: son predicciones del modelo, no potencia de banco.
- El adaptador 2T requiere mapear la curva de `TwoStrokeSimulator`/`MultiTwoStrokeEvaluation.Curve` al contrato común `StudyPoint`; la factibilidad ya está demostrada: el adaptador 2T existente construye `StudyPoint` desde la curva (`MultiTwoStrokeStudy.cs:115-125`) y `MultiTwoStrokeStudy` produce curvas evaluables (`MultiTwoStrokeStudy.cs:10-12,50`).

## Pendientes / tareas concretas derivadas

1. **OPT-02** implementa este diseño: `DesignCampaign`, `DesignEvaluator` (4T y 2T), LHS con PRNG documentado, presupuesto, pausa/reanudación determinista, clasificación de inválidos; pruebas en `Dino2.Tests`.
2. **OPT-03** añade sensibilidad/interacciones y frente Pareto con curvas A/B reutilizando `StudyVerification.Classify`.
3. **OPT-04** revalidación ×2/×4 y pruebas de persistencia; proyecto original intacto salvo aceptación explícita.
4. Entrada de usuario/ingeniería pendiente: pasos de fabricación y valores por defecto de restricciones físicas (presión/temperatura pico máximas). Bloquea solo los valores por defecto, no el diseño ni la implementación.

## Traza de aceptación

- "Diseño documentado en docs/autonomy/ con objetivos, restricciones, presupuesto y muestreo": cubierto por las secciones de Diseño (contratos, restricciones, muestreo, presupuesto).
- "Independiente de UI (Core)": `Dino2.Core.Optimization` sin WPF; consumo vía el patrón `StudyPanel`/CLI.
- "No duplica Studies ni Calibration": reutiliza `StudyObjective`, `StudyStatus`, `StudyParameters`, `StudyVerification.Classify` y los patrones de persistencia/procedencia; contratos de búsqueda distintos de `CalibrationEngine`.
