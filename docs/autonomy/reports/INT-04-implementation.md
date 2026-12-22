# INT-04 — Informe de implementación

Tarea: Aceptación de operadores L/T/A/J/C/F y smoke Desktop de instalación/refinamiento.

## Matriz de operadores (evidencia por canal)

| Op | Canal | Contrato | Estado | Evidencia |
|----|-------|----------|--------|-----------|
| L (lámina) | `reed_cycle_seat_impulse_ns`, `reed_cycle_stop_impulse_ns`, `reed_cycle_impact_loss_j` (2T, ledger de ciclo completo, lámina dinámica) | `cycle-ledger-v1` vía `PhysicalTraceObservations.Validate` | Aceptado (ya cableado) | Prueba existente "Integrated reed and local duct cycle ledgers…" (`tests/Dino2.Tests/Program.cs:550-567`); lámina estática → `ObservableUnavailable`, no cero |
| T (térmico) | `local_duct_cycle_heat_j` (ledger) y `intake_duct_wall_temperature_k` / `exhaust_expansion_wall_temperature_k` (`duct-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Mismas pruebas; `LumpedThermalOperator` queda como banco auxiliar independiente, no canal del solver |
| A (acústico) | `reflection_real` / `reflection_imag` en boca de escape (`pressure-wave-ratio-v1`) | `AcousticMouthObservation.Validate/Predict` | Aceptado (ya cableado) | Prueba "Archived acoustic mouth…" (`:490-531`), banda certificada y estatuaria con pérdida |
| J (transporte/scavenging) | fracciones molares (`bulk-wet-mole-fraction-v1`) y ramas de transporte (`transfer-interface-v1`, `transfer-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Prueba "Transfer branch operators…" (`:568-588`); rama inexistente → NaN, no sustitución |
| C (combustión) | `heat_released_j` en métricas 4T y escalar por cilindro multi-4T (`member.Trace[^1].HeatReleasedJ`, mismo patrón que `wall_heat_j`) | **Nuevo:** `combustion-heat-release-v1:heat_released_j` (rutas four-stroke, multi-four-stroke; componente cylinder; plano solver-derived; J) | Aceptado en 4T (escalar global) y multi-4T (escalar por cilindro); **bloqueado en 2T** (sin métrica de liberación; Wiebe por defecto, entrainment opt-in según README) | Pruebas INT-04: Run positivo 4T y Run positivo multi-4T por cilindro (ronda 2) |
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

## Limitaciones e incertidumbre

- El smoke Desktop ejecuta instalación y refinamiento reales mediante puntos de entrada internos sin diálogos (`InstallCdMap`, `RefinePhysicalAsync`); los diálogos WPF de selección de archivos no se automatizan, pero el flujo positivo (instalación recargable y refinamiento con 4 categorías) queda ejercitado desde Desktop, no solo en Core.
- C en 2T queda bloqueado por canal (sin métrica de liberación de calor); no se inventa un predictor.
- F solo en four-stroke: las métricas multi-2T/multi-4T no producen `friction_work_j`.
- C en multi-4T es escalar por cilindro (`member.Trace[^1].HeatReleasedJ`); no existe escalar global de liberación en las métricas multi-4T, y la validación exige componente `cylinder` registrado.
- Resultados de INT-02/INT-03 en background siguen sin exit confirmado; no se usan como evidencia de ejecución.
- El cambio de registro toca código compartido (`ObservationOperatorRegistry`); solo se ejecutaron las pruebas focales afectadas y el smoke Desktop de calibración (que ejercita la ruta de presión de cilindro con el nuevo registro). La batería completa queda para el verificador del orquestador.