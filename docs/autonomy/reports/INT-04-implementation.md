# INT-04 — Informe de implementación

Tarea: Aceptación de operadores L/T/A/J/C/F y smoke Desktop de instalación/refinamiento.

## Matriz de operadores (evidencia por canal)

| Op | Canal | Contrato | Estado | Evidencia |
|----|-------|----------|--------|-----------|
| L (lámina) | `reed_cycle_seat_impulse_ns`, `reed_cycle_stop_impulse_ns`, `reed_cycle_impact_loss_j` (2T, ledger de ciclo completo, lámina dinámica) | `cycle-ledger-v1` vía `PhysicalTraceObservations.Validate` | Aceptado (ya cableado) | Prueba existente "Integrated reed and local duct cycle ledgers…" (`tests/Dino2.Tests/Program.cs:550-567`); lámina estática → `ObservableUnavailable`, no cero |
| T (térmico) | `local_duct_cycle_heat_j` (ledger) y `intake_duct_wall_temperature_k` / `exhaust_expansion_wall_temperature_k` (`duct-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Mismas pruebas; `LumpedThermalOperator` queda como banco auxiliar independiente, no canal del solver |
| A (acústico) | `reflection_real` / `reflection_imag` en boca de escape (`pressure-wave-ratio-v1`) | `AcousticMouthObservation.Validate/Predict` | Aceptado (ya cableado) | Prueba "Archived acoustic mouth…" (`:490-531`), banda certificada y estatuaria con pérdida |
| J (transporte/scavenging) | fracciones molares (`bulk-wet-mole-fraction-v1`) y ramas de transporte (`transfer-interface-v1`, `transfer-wall-temperature-v1`) | `PhysicalTraceObservations` | Aceptado (ya cableado) | Prueba "Transfer branch operators…" (`:568-588`); rama inexistente → NaN, no sustitución |
| C (combustión) | `heat_released_j` en métricas 4T y multi-4T | **Nuevo:** `combustion-heat-release-v1:heat_released_j` (rutas four-stroke, multi-four-stroke; componente cylinder; plano solver-derived; J) | Aceptado en 4T/multi-4T; **bloqueado en 2T** (sin métrica de liberación; Wiebe por defecto, entrainment opt-in según README) | Prueba nueva INT-04 (registro + rechazo de ruta 2T) |
| F (fricción) | `friction_work_j` solo en métricas 4T | **Nuevo:** `friction-work-v1:friction_work_j` (ruta four-stroke; componente engine; plano solver-derived; J) | Aceptado en 4T; no registrado en 2T/multi por ausencia de métrica | Prueba nueva INT-04 (registro + extremos + Run end-to-end) |

## Cambios de código

1. `src/Dino2.Core/Calibration/ScientificOperators.cs`: `Dino2ExperimentalObservationOperators` añade `FrictionWork`, `CombustionHeatRelease`, `SolverDerivedOperatorFor(observable)` y `CreateSolverDerivedRegistry()` con metadatos completos (ruta/componente/plano/unidad). Solo se registran canales con predictor real del solver.
2. `src/Dino2.Storage/PhysicalCalibrationService.cs`: registro `SolverDerivedOperators` y despacho en `ValidateCampaign` (plano `solver-derived`): si la observación trae `OperatorId`, se exige familia coincidente con el observable, ruta/componente/posición explícitos y `Resolve` contra el registro (unidad exacta, ruta registrada). Sin `OperatorId` se conserva el comportamiento anterior. No se tocaron solvers.
3. `tests/Dino2.Tests/Program.cs`: dos grupos `INT-04` (registro/resolución con casos negativos: ruta 2T para F, unidad Pa, componente erróneo, observable sin operador, posición negativa; validación de campaña con `Run`: familia errónea, ruta no registrada, unidad inválida, posición ausente, y Run positivo con presupuesto 2). Filtro `--int-04-operators` siguiendo el patrón `--design-core`.
4. `src/Dino2.Desktop/CalibrationWindow.xaml`: nombre `InstallCdMapButton` para el smoke.
5. `tests/Dino2.Desktop.Tests/CalibrationSmoke.cs`: comprueba RefineButton deshabilitado antes de correr y habilitado tras el resultado (exploración de refinamiento expuesta), estado del panel de instalación (destino, índice de ruta deshabilitado en destino 0) y rechazo visible de cara no declarada al pulsar Instalar.
6. `tests/Dino2.Desktop.Tests/Program.cs`: selector focalizado `--calibration-smoke <salida>` (patrón existente).

## Comandos y resultados

- `dotnet build --nologo -v q` → Compilación correcta, 0 advertencias, 0 errores (exit 0).
- `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --int-04-operators` → PENDIENTE (proceso en background, sin exit confirmado; se registrará al terminar).
- `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --calibration-smoke artifacts/verification/calibration-int04` → PENDIENTE (se ejecuta tras la prueba Core; usa la ruta autorizada artifacts/verification).

## Limitaciones e incertidumbre

- La instalación completa de mapa y el refinamiento vía diálogos WPF no automatizables; el smoke Desktop ejercita estados, validación de entrada y disponibilidad de Refinar. La instalación efectiva de mapas está cubierta a nivel Core (`CdMapCalibrationInstaller.Install`, prueba existente `:736-739`) y el refinamiento por `PhysicalCalibrationService.Refine`/`RefinementCampaigns.Compare` (pruebas `:1054-1062`).
- C en 2T queda bloqueado por canal (sin métrica de liberación de calor); no se inventa un predictor.
- F solo en four-stroke: las métricas multi-2T/multi-4T no producen `friction_work_j`.
- Resultados de INT-02/INT-03 en background siguen sin exit confirmado; no se usan como evidencia de ejecución.