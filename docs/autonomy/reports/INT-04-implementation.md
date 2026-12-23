# INT-04 — Informe de implementación

Tarea: Aceptación de operadores L/T/A/J/C/F y smoke Desktop de instalación/refinamiento.

## Matriz de operadores (evidencia por canal)

| Op | Canal | Contrato | Estado | Evidencia |
|----|-------|----------|--------|-----------|
| L (lámina) | `reed_cycle_seat_impulse_ns`, `reed_cycle_stop_impulse_ns`, `reed_cycle_impact_loss_j` (2T, ledger de ciclo completo, lámina dinámica) | `cycle-ledger-v1` vía `PhysicalTraceObservations.Validate` | Aceptado (ya cableado) | Prueba existente "Integrated reed and local duct cycle ledgers…" (`tests/Dino2.Tests/Program.cs:550-567`); lámina estática → `ObservableUnavailable`, no cero |
| T (térmico) | `local_duct_cycle_heat_j` (ledger) y `intake_duct_wall_temperature_k` / `exhaust_expansion_wall_temperature_k` (`duct-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Mismas pruebas; `LumpedThermalOperator` queda como banco auxiliar independiente, no canal del solver |
| A (acústico) | `reflection_real` / `reflection_imag` en boca de escape (`pressure-wave-ratio-v1`) | `AcousticMouthObservation.Validate/Predict` | Aceptado (ya cableado) | Prueba "Archived acoustic mouth…" (`:490-531`), banda certificada y estatuaria con pérdida |
| J (transporte/scavenging) | fracciones molares (`bulk-wet-mole-fraction-v1`) y ramas de transporte (`transfer-interface-v1`, `transfer-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Prueba "Transfer branch operators…" (`:568-588`); rama inexistente → NaN, no sustitución |
| C (combustión) | `heat_released_j` en métricas 4T y escalar por cilindro multi-4T (`member.Trace[^1].HeatReleasedJ`, mismo patrón que `wall_heat_j`) | **Nuevo:** `combustion-heat-release-v1:heat_released_j` (rutas four-stroke, multi-four-stroke; componente cylinder; plano solver-derived; J) | Aceptado en 4T (escalar global) y multi-4T (escalar por cilindro); **bloqueado en 2T** (sin métrica de liberación; Wiebe por defecto, entrainment opt-in según README) | Pruebas INT-04: Run positivo 4T y Run positivo multi-4T por cilindro (ronda 2); ronda 3 añade rechazo temprano sin cilindro explícito |
| F (fricción) | `friction_work_j` solo en métricas 4T | **Nuevo:** `friction-work-v1:friction_work_j` (ruta four-stroke; componente engine; plano solver-derived; J) | Aceptado en 4T; no registrado en 2T/multi por ausencia de métrica | Prueba nueva INT-04 (registro + extremos + Run end-to-end) |

## Cambios de código

1. `src/Dino2.Core/Calibration/ScientificOperators.cs`: `Dino2ExperimentalObservationOperators` añade `FrictionWork`, `CombustionHeatRelease`, `SolverDerivedOperatorFor(observable)` y `CreateSolverDerivedRegistry()` con metadatos completos (ruta/componente/plano/unidad). Solo se registran canales con predictor real del solver.
2. `src/Dino2.Storage/PhysicalCalibrationService.cs`: registro `SolverDerivedOperators` y despacho en `ValidateCampaign` (plano `solver-derived`): si la observación trae `OperatorId`, se exige familia coincidente con el observable, ruta/componente/posición explícitos, `o.Route == c.SolverKind`, `AngleDeg` nulo (cycle-scalar) y `Resolve` contra el registro (unidad exacta, ruta registrada). Sin `OperatorId` se conserva el comportamiento anterior. Ronda 2: `ExtractMultiFourStroke` añade `heat_released_j` como escalar por cilindro (`member.Trace[^1].HeatReleasedJ`). No se tocaron solvers.
3. `tests/Dino2.Tests/Program.cs`: tres grupos `INT-04` (registro/resolución con casos negativos: ruta 2T para F, unidad Pa, componente erróneo, observable sin operador, posición negativa; validación de campaña 4T con `Run`: familia errónea, ruta no registrada, permutación 4T→multi-4T, fase informada, unidad inválida, posición ausente, Run positivo con presupuesto 2 de F y de C; validación multi-4T: ruta cruzada multi-4T→4T, fase informada, Run positivo de C por cilindro). Filtro `--int-04-operators` siguiendo el patrón `--design-core`.
4. `src/Dino2.Desktop/CalibrationWindow.xaml`: nombre `InstallCdMapButton` para el smoke.
5. `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs`: comprueba RefineButton deshabilitado antes de correr y habilitado tras el resultado, estado del panel de instalación (destino, índice de ruta deshabilitado en destino 0) y rechazo visible de cara no declarada al pulsar Instalar. Ronda 2: además ejercita `InstallCdMap` (instalación positiva recargable + negativa por cara vacía) y `RefinePhysicalAsync` (refinamiento solver-in-the-loop con 4 categorías) mediante los puntos de entrada internos sin diálogos.
6. `tests/Dino2.Desktop.Tests/Program.cs`: selector focalizado `--calibration-smoke <salida>` (patrón existente).

## Ronda de corrección (dictamen del auditor)

Hallazgos del auditor y correcciones (misma causa raíz, dos grupos INT-04 en FAIL):

| Hallazgo | Archivo | Corrección | Caso de regresión |
|---|---|---|---|
| `ArgumentException: Duplicate observation operator combustion-heat-release-v1:heat_released_j` en `CreateSolverDerivedRegistry` (registro repetido del mismo Id para `four-stroke` y `multi-four-stroke`; `Register` rechazaba Ids duplicados) | `src/Dino2.Core/Calibration/ScientificOperators.cs` | Clave compuesta `(Id, Route)` en `ObservationOperatorRegistry`; `Resolve` busca por Id y exige coincidencia de ruta/componente/plano, conservando los mensajes de error previos ("Unknown observation operator", "do not match the registered operator"). El contrato C queda registrado por ruta sin cambiar el Id público `combustion-heat-release-v1:heat_released_j` exigido por la validación de campaña. | Grupos INT-04 (resolución multi-4T aceptada, 2T rechazada, unidad/componente/ruta erróneos rechazados, Id desconocido rechazado) |
| `TypeInitializationException` en `PhysicalCalibrationService..cctor` | `src/Dino2.Storage/PhysicalCalibrationService.cs` (sin cambios; efecto del duplicado) | Se corrige con el mismo cambio de registro; el `.cctor` ya no lanza. | Grupo INT-04 de validación de campaña (`Run` end-to-end) |
| Fragmento esperado `"input unit is invalid"` en la prueba de campaña que el camino real no produce: la validación rechaza primero en la puerta de unidades del observable (`PhysicalCalibrationService.cs:597`, mensaje "friction_work_j requires units J, not Pa") | `tests/Dino2.Tests/Program.cs:1125` | Se ajusta el fragmento esperado a `"requires units J, not Pa"`; el caso sigue exigiendo rechazo con `InvalidDataException` antes de optimizar (no se relaja: la puerta de unidades es más estricta que `Resolve`). | `RejectCampaign(wrong-unit)` |

Nota de proceso: el primer `dotnet build` fue Debug y la prueba corre en Release; el binario Release estaba desactualizado y reprodujo el fallo viejo. Se compiló con `-c Release` antes de reejecutar.

## Ronda 2 de corrección (dictamen INT-04-review-2)

Hallazgos del auditor y correcciones:

| Hallazgo | Archivo | Corrección | Caso de regresión |
|---|---|---|---|
| C aceptado para multi-four-stroke sin predictor escalar: `RunMultiFourStroke` no publica `heat_released_j` y `ExtractMultiFourStroke` no lo admite; una observación escalar terminaba en `ObservableUnavailable` | `src/Dino2.Storage/PhysicalCalibrationService.cs` (`ExtractMultiFourStroke`, rama escalar por cilindro) | Se añade `heat_released_j` como escalar por cilindro con `member.Trace[^1].HeatReleasedJ`, exactamente el patrón ya usado para `wall_heat_j` (misma traza del cilindro, sin física nueva). La ruta multi-4T queda respaldada por predictor real; el registro `(Id, Route)` se conserva | Prueba nueva "INT-04 combustion heat release reaches the multi-4T solver per cylinder…": Run positivo multi-4T con `Cylinder=1` (predicción resuelta por el solver, no `ObservableUnavailable`) |
| La ruta del observador no quedaba ligada a la campaña: una campaña 4T podía declarar `Route=multi-four-stroke`, superar `Resolve` y recibir valores del solver 4T | `src/Dino2.Storage/PhysicalCalibrationService.cs` (`ValidateCampaign`, rama solver-derived) | Se exige `o.Route == c.SolverKind` con mensaje específico ("declares route X, but the campaign solver is Y") antes de `Resolve` | Casos cruzados en ambos sentidos: 4T con `Route=multi-four-stroke` rechazado; multi-4T con `Route=four-stroke` rechazado. El caso previo `wrong-route` (two-stroke) ahora se rechaza por igualdad de ruta (fragmento actualizado) |
| El contrato cycle-scalar no fijaba la fase: con `AngleDeg` informado, `heat_released_j` cambiaba al extractor de traza y `friction_work_j` llegaba a un canal inexistente | `src/Dino2.Storage/PhysicalCalibrationService.cs` (`ValidateCampaign`, rama solver-derived) | Se rechaza `AngleDeg` no nulo para operadores solver-derived cycle-scalar ("do not accept a crank phase; use a phase-resolved observable channel") | Casos negativos con `AngleDeg=100` en 4T y multi-4T, rechazados antes de optimizar |
| El smoke Desktop no ejecutaba instalación de mapa ni refinamiento: solo comprobaba estados del panel | `src/Dino2.Desktop/CalibrationWindow.xaml.cs` + `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs` | Se extraen puntos de entrada internos sin diálogos: `RefinePhysicalAsync(outputPath, fitPath)` (ejecuta `PhysicalCalibrationService.Refine`, publica estado y categorías) e `InstallCdMap(fitPath, projectPath, outputPath)` (valida cara/índice, ejecuta `CdMapCalibrationInstaller.Install` y publica estado). `Refine_Click`/`InstallCdMap_Click` conservan su flujo con diálogos delegando en estos métodos | Smoke Desktop ampliado: instalación positiva con ajuste Cd sintético (`CdMapCalibrator.Fit`, 8 observaciones) sobre `examples/2t-125cc.json` destino `aggregate-transfer-0d`, verificación de `GridNodes=4`, cobertura 1, `SourceSha256`, recarga del proyecto con `TwoStrokeFiles.Load` y `Transfer.DischargeMap` no nulo; negativa por cara vacía tanto por botón (estado visible) como por entrada interna (`InvalidDataException`); refinamiento positivo ejecutando las 4 categorías con `SolverEvaluations >= 1` y archivo de resultado. Se conservan los casos negativos previos |

## Comandos y resultados

- `dotnet build --nologo -v q` (Debug) → Compilación correcta, 0 advertencias, 0 errores (exit 0). No bastaba para la prueba Release.
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` (binario Release viejo) → 0/2 FAIL, exit 1 (duplicado, como dictaminó el auditor).
- `dotnet build -c Release --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (exit 0).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → 1/2 (grupo de registro PASS; campaña falló por el fragmento `wrong-unit`), exit 1.
- Tras el ajuste del fragmento y rebuild Release: `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → `PASS INT-04 solver-derived friction and combustion operators accept the solver contract and reject wrong channels`, `PASS INT-04 campaign validation binds solver-derived operators to route, component and observable`, 2/2 test groups passed, exit 0.
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --calibration-smoke artifacts/verification/calibration-int04` → completado en primer plano, 4 PASS (cancelación+checkpoint, reanudación idéntica, exploración de refinamiento y validación de instalación Cd, carga/clasificación/diagnósticos); el ejecutor no reportó exit distinto de cero y quedaron escritos 7 artefactos en `artifacts/verification/calibration-int04` (resultados, checkpoint y campaña de cancelación).

Ronda 2 (tras el dictamen INT-04-review-2):

- `dotnet build -c Release --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (exit 0).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → 3/3 PASS (registro/resolución; campaña 4T con ruta/posición/unidad/fase y Run positivo de F y C; multi-4T con ruta cruzada, fase y Run positivo de C por cilindro), exit 0.
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --calibration-smoke artifacts/verification/calibration-int04-round2` → 5 PASS en primer plano (cancelación+checkpoint, reanudación idéntica, instalación Cd recargable + cara vacía rechazada, refinamiento solver-in-the-loop con 4 categorías, carga/clasificación/diagnósticos); el ejecutor no reportó exit distinto de cero y quedaron 10 artefactos en `artifacts/verification/calibration-int04-round2`, incluidos `calibration-installed-2t.json` (proyecto 2T instalado) y `calibration-refinement.json` (exploración de refinamiento).

Ronda 3 (tras el dictamen INT-04-review-3):

- `dotnet build -c Release --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (exit 0).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → 3/3 PASS (registro/resolución; campaña 4T con ruta/posición/unidad/fase y Run positivo de F y C; multi-4T con ruta cruzada, fase, caso negativo sin cilindro y Run positivo de C por cilindro), exit 0.
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --calibration-smoke artifacts/verification/calibration-int04-round3` → 6 PASS en primer plano (cancelación+checkpoint, reanudación idéntica, instalación Cd recargable + cara vacía rechazada, refinamiento con 4 categorías `Evaluated` registradas en el artefacto, rechazo de exploración all-`Failed`, carga/clasificación/diagnósticos); el ejecutor no reportó exit distinto de cero y quedaron 10 artefactos en `artifacts/verification/calibration-int04-round3`, incluido `calibration-refinement.json` con 4× `status: Evaluated`, `additionalNominalSolverRuns: 1` por variante, `solverEvaluations: 5` y `numericalIdentificationStatus: LimitedByNumericalSpread`.

## Ronda 3 de corrección (dictamen INT-04-review-3)

La consulta externa Q-BLOCK-INT-04-1-032d6a30ca (respondida: RETRY) confirmó los dos defectos restantes; sus propuestas se contrastaron con el código y se aplicaron las permitidas. Hallazgos y correcciones:

| Hallazgo | Archivo | Corrección | Caso de regresión |
|---|---|---|---|
| Falsa aceptación de C multi-4T sin cilindro: el contrato declara `component=cylinder` y el predictor es por cilindro (`member.Trace[^1].HeatReleasedJ`), pero `ValidateCampaign` sólo validaba el valor cuando `Cylinder` ya era entero; una observación con `Cylinder=null` superaba la validación y terminaba en `ObservableUnavailable` (:1572) | `src/Dino2.Storage/PhysicalCalibrationService.cs` (`ValidateCampaign`, rama solver-derived) | Tras `Resolve`, se exige cilindro explícito para operadores con `Component=cylinder` en redes multi-cilindro ("requires an explicit cylinder selection"), con la misma semántica del operador de presión (:625). Se conserva la comprobación de rango para enteros (:641); no se introduce una reducción global de calor liberado (semántica científica no definida) | Caso negativo nuevo `missing-cylinder` (`Cylinder=null`) rechazado antes de optimizar; el positivo con `Cylinder=1` se conserva y sigue llegando al solver |
| El smoke de refinamiento podía aprobarse con todas las variantes `Failed`: las 4 categorías se crean siempre, los fallos quedan registrados como `Failed` y las corridas *baseline* incrementan `SolverEvaluations`, por lo que `SolverEvaluations >= 1` se satisfacía trivialmente | `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs` | `ValidateRefinementEvidence` exige las cuatro categorías esperadas como `Evaluated`, cada una con `AdditionalNominalSolverRuns >= 1` (corridas atribuibles a la variante, no a la *baseline*) y `ErrorBudget` no nulo (resultado de comparación); la misma condición se aplica al artefacto deserializado de `calibration-refinement.json` (estados registrados). Caso controlado: un `PhysicalRefinementResult` sintético con 4 categorías `Failed` y `SolverEvaluations=3` (solo *baseline*) debe ser rechazado | Smoke positivo con refinamiento real (artefacto: 4× `Evaluated`, `additionalNominalSolverRuns=1` por variante, `solverEvaluations=5`) + caso negativo nuevo "rejects an exploration where all variants failed". Ninguna prueba previa se eliminó ni relajó |

Nota: el caso controlado all-`Failed` verifica la condición de aceptación del smoke directamente sobre un resultado sintético, porque un fallo end-to-end determinista de todas las variantes exigiría no convergencia del solver, no reproducible; no se fabricó un exit.

## Ronda 4 — verificación del estado comprometido y evidencia ejecutada

Estado al inicio de la ronda (checkpoint reusado, no se empezó de cero):

- Las rondas 1–3 están comprometidas por el orquestador (`git log`: `cafaf0b` implementation 3, `db58b7c` review 3, `e59f521`); el único cambio del árbol de trabajo es la instrumentación del runner de pruebas en `tests/Dino2.Tests/Program.cs:1195` (líneas START/PASS con `elapsed`), que produjo las observaciones del precheck del orquestador. No hubo cambios de código fuente desde la ronda 3.
- `docs/autonomy/reports/INT-04-research.md` no existe; no hay informe de investigación de esta tarea que corregir.
- Artefactos de las rondas 1–3 conservados en `artifacts/verification/calibration-int04`, `-round2`, `-round3` (gitignore); la ronda 4 usa una carpeta nueva y única.

Último dictamen (`INT-04-review-3.json`, verdict `fix`): hallazgos contrastados con el código y confirmados como corregidos (correcciones de la ronda 3, verificadas esta ronda por lectura):

| Hallazgo | Archivo | Corrección verificada | Caso de regresión |
|---|---|---|---|
| Falsa aceptación de C multi-4T con `Cylinder=null`: contrato `component=cylinder` con predictor por cilindro; la observación superaba la validación y terminaba en `ObservableUnavailable` | `src/Dino2.Storage/PhysicalCalibrationService.cs:621-622` | Tras `Resolve`, los operadores con `Component=cylinder` en redes multi-cilindro exigen cilindro explícito ("requires an explicit cylinder selection"); se conserva la comprobación de rango para enteros (:645-646); no se inventó una reducción global | `missing-cylinder` (`tests/Dino2.Tests/Program.cs:1171`) rechazado antes de optimizar; el positivo `Cylinder=1` llega al solver |
| El smoke de refinamiento podía aprobarse con las cuatro variantes `Failed`: las categorías se crean siempre y las corridas *baseline* cuentan en `SolverEvaluations` | `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs:135-148` | `ValidateRefinementEvidence` exige las cuatro categorías `Evaluated`, `AdditionalNominalSolverRuns >= 1` por categoría y `ErrorBudget` no nulo; se aplica al resultado vivo y al artefacto deserializado | Caso controlado all-`Failed` (CalibrationSmoke.cs:113-127) rechazado; smoke positivo ejercitado con refinamiento real |

La respuesta externa Q-BLOCK-INT-04-1-032d6a30ca (DECISION: RETRY) se leyó como dato no confiable: sus dos propuestas coinciden con las correcciones ya aplicadas en la ronda 3 y verificadas en código esta ronda; no requirió cambios adicionales. Su exigencia de evidencia ejecutada queda cubierta por las corridas de abajo.

Observación del precheck del orquestador (`INT-04-precheck-Dino2.Tests`): la suite completa fue interrumpida por el watchdog ("limite total de ejecucion; prueba interrumpida, resultado NO APROBADO") en el último grupo "Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver" (START sin PASS). Todos los grupos anteriores PASSaron, incluidos los pesados (contratos de observación física 10.3 s, observadores de fase mono 2T 10.7 s, calor de pared en red 13.2 s). La interrupción es por límite total de ejecución, no por fallo de prueba; no se repitió la suite (las suites de aceptación corresponden al verificador del orquestador). El último grupo (campaña física completa 0D + mapa Cd ports-v4) es el que agota el límite; el límite es un control del orquestador y no se tocó.

Comandos y resultados (esta ronda):

- `dotnet build -c Release --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (tiempo 00:00:36.68).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → 3/3 PASS, sin líneas FAIL (contrato del runner: exit 0 cuando `failures == 0`): registro/resolución con casos negativos (0.04 s), campaña 4T con ruta/posición/unidad/fase y Run positivos de F y C (2.81 s), multi-4T con ruta cruzada, fase, caso negativo sin cilindro y Run positivo de C por cilindro (69.2 s).
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --calibration-smoke artifacts/verification/calibration-int04-round4` → 6 PASS en primer plano (cancelación+checkpoint, reanudación idéntica, instalación Cd recargable + cara vacía rechazada, refinamiento con 4 categorías, rechazo de exploración all-`Failed`, carga/clasificación/diagnósticos); `RunWpf` solo retorna 0 si el smoke completa sin excepción, y se imprimió la última línea tras `window.Close()`. 10 artefactos en la carpeta nueva `artifacts/verification/calibration-int04-round4`; `calibration-refinement.json` registra 4× `status: Evaluated`, `additionalNominalSolverRuns: 1` por variante, `solverEvaluations: 5` y `numericalIdentificationStatus: LimitedByNumericalSpread` (`power-5000` supera el presupuesto σ=0.3; resultado científico registrado en el artefacto, no condición de aceptación del smoke).

## Ronda 5 — verificación del estado comprometido tras el precheck interrumpido

Estado al inicio (checkpoint reusado, sin reexploración general):

- `git status`/`git diff`: árbol de trabajo limpio; los cambios de las rondas 3–4 (incluida la instrumentación START/PASS del runner) están comprometidos (`git log`: `4cd3cc6` implementation 2, `e59f521` implementation 1, `db58b7c` review 3, `cafaf0b` implementation 3). No hay trabajo parcial sin comprometer.
- Último dictamen (`INT-04-review-3.json`, verdict `fix`): sus dos hallazgos ya fueron corregidos en la ronda 3 y verificados en la ronda 4; esta ronda solo confirmó por lectura que las correcciones siguen en el código comprometido:
  - Falsa aceptación de C multi-4T con `Cylinder=null` → `src/Dino2.Storage/PhysicalCalibrationService.cs:622` exige cilindro explícito para operadores `Component=cylinder` en redes multi ("requires an explicit cylinder selection"); caso de regresión `missing-cylinder` en `tests/Dino2.Tests/Program.cs`.
  - Smoke de refinamiento débil → `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs:135` `ValidateRefinementEvidence` exige 4 categorías `Evaluated`, `AdditionalNominalSolverRuns >= 1` y `ErrorBudget` no nulo, aplicado al resultado vivo y al artefacto; caso negativo all-`Failed` en `:123`.
- No hay dictamen posterior a review-3 ni respuesta externa nueva pendiente; la respuesta Q-BLOCK-INT-04-1-032d6a30ca (RETRY) ya fue procesada en la ronda 3.
- Observación del precheck del orquestador (`INT-04-precheck-Dino2.Tests`, watchdog, límite total de ejecución en el último grupo "Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver"): ya registrada en la ronda 4; es un límite de tiempo del orquestador, no un fallo de prueba, y no se repitió la suite completa (corresponde al verificador autorizado).

Comandos y resultados (esta ronda, sin cambios de código; no se repitió el build porque el binario Release comprometido coincide con el árbol):

- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → 3/3 PASS, sin líneas FAIL, exit 0: registro/resolución (0.02 s), campaña 4T con ruta/posición/unidad/fase y Run positivos de F y C (2.84 s), multi-4T con ruta cruzada, fase, caso negativo sin cilindro y Run positivo de C por cilindro (58.74 s).
- No se repitió el smoke Desktop: no hubo cambios de código desde la ronda 4, y sus artefactos quedan conservados en `artifacts/verification/calibration-int04-round4` (10 artefactos, `calibration-refinement.json` con 4× `Evaluated`).

## Ronda 6 — ejecución aislada del grupo agotado por el watchdog (respuesta Q-BLOCK-INT-04-2-2847989875)

La respuesta externa (DECISION: RETRY) se leyó como dato no confiable: señala que el log `INT-04-precheck-Dino2.Tests-1797993789138.log` termina por watchdog de tiempo total durante el grupo "Physical campaigns calibrate active 0D and ports-v4 Cd map nodes through the solver", sin aserción fallida demostrada, y solicita una ejecución aislada de esa prueba con presupuesto suficiente, registrando duración, progreso y resultado; sin reducir cobertura ni declarar PASS por timeout. El log citado no existe en el árbol de trabajo (estado del orquestador fuera del árbol), por lo que su contenido solo se toma como referencia del dictamen externo.

Acción mínima contrastada: en lugar de repetir la suite completa (corresponde al verificador) ni tocar el timeout del orquestador, se añadió un selector focalizado para ese único grupo, siguiendo el patrón existente (`--dino2-1.7-components`, `--design-core`, `--int-04-operators`): `tests/Dino2.Tests/Program.cs` — `--int-04-campaign` conserva exactamente las pruebas cuyo nombre coincide con el grupo agotado; no se elimina ni relaja ninguna otra prueba.

Comandos y resultados (esta ronda):

- `dotnet build -c Release --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (tiempo 00:00:54.87, exit 0).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-campaign` → ejecutado en primer plano; no terminó dentro de la espera de 1500 s y el ejecutor lo movió a background (shell `sh_2a1e9f3eb001bu5jPAqGGNQHz7`). Exit desconocido hasta la confirmación del ejecutor; no se duplicó ni se consultó su PID (política process-status). El resultado se registrará en esta misma sección cuando llegue la notificación; si el presupuesto vigente impide completarlo, se escala al responsable para ajustar exclusivamente el timeout del verificador, como indica la respuesta externa.

## Limitaciones e incertidumbre

- El smoke Desktop ejecuta instalación y refinamiento reales mediante puntos de entrada internos sin diálogos (`InstallCdMap`, `RefinePhysicalAsync`); los diálogos WPF de selección de archivos no se automatizan, pero el flujo positivo (instalación recargable y refinamiento con 4 categorías) queda ejercitado desde Desktop, no solo en Core.
- C en 2T queda bloqueado por canal (sin métrica de liberación de calor); no se inventa un predictor.
- F solo en four-stroke: las métricas multi-2T/multi-4T no producen `friction_work_j`.
- C en multi-4T es escalar por cilindro (`member.Trace[^1].HeatReleasedJ`); no existe escalar global de liberación en las métricas multi-4T, y desde la ronda 3 la validación exige además cilindro explícito para el operador `Component=cylinder` en redes multi (rechazo temprano, sin reducción global inventada).
- El smoke de refinamiento exige las cuatro categorías `Evaluated` para la campaña 2T adaptadora (tiene controles espaciales, temporales y periódicos, por lo que `joint` también es refinable); si una variante fallara legítimamente en otra máquina, el smoke fallaría por diseño (estricto según el dictamen).
- `numericalIdentificationStatus: LimitedByNumericalSpread` en el artefacto ronda 3 indica que alguna observable superó el presupuesto numérico σ=0.3 declarado; es un resultado científico registrado en el artefacto, no una condición de aceptación del smoke.
- El caso controlado all-`Failed` del smoke verifica la condición de aceptación sobre un resultado sintético (no end-to-end), porque un fallo determinista de todas las variantes exigiría no convergencia del solver.
- Resultados de INT-02/INT-03 en background siguen sin exit confirmado; no se usan como evidencia de ejecución.
- El cambio de registro toca código compartido (`ObservationOperatorRegistry`); solo se ejecutaron las pruebas focales afectadas y el smoke Desktop de calibración (que ejercita la ruta de presión de cilindro con el nuevo registro). La batería completa queda para el verificador del orquestador.
- La suite completa `Dino2.Tests` quedó sin exit confirmado: el precheck del orquestador fue interrumpido por el watchdog en el último grupo (límite total de ejecución, NO APROBADO por tiempo, no por fallo de prueba). No se repitió en esta ronda; corresponde al verificador autorizado.
- La instrumentación del runner (START/PASS/`elapsed`) en `tests/Dino2.Tests/Program.cs` queda sin comprometer en el árbol de trabajo; los commits y ramas los administra el orquestador. No se hizo push.
- Los exit codes se registran según el contrato de los runners (salida "N/N test groups passed" sin FAIL; `RunWpf` retorna 0 solo sin excepción): el ejecutor no imprimió códigos numéricos explícitos en esta ronda.