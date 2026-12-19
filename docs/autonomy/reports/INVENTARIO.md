# Inventario del repositorio Dino2 y evidencias recientes

Rol: dirección técnica. Fecha de auditoría: 2026-12-19. Alcance: auditar el repositorio y las evidencias recientes y compararlos con `docs/autonomy/MISSION.md`. Este informe solo registra referencias comprobadas en el árbol de trabajo; no ejecuta pruebas nuevas ni declara validación experimental.

## 1. Estado verificado del repositorio

- Rama de trabajo: `autonomous/dino2-commercial` (la indicada por la misión). HEAD: `76b2f2f6afff06db38ed6e1e00f712b9aa1f2f9e` (2026-12-19).
- Base de la misión: `be1a07b`. HEAD está 3 commits por delante: `c95f4da` (controlador + misión), `f313a96` (comandos Git de lectura), `76b2f2f` (buzón de consultas). Ninguno modifica `src`, `tests`, ejemplos ni ecuaciones.
- Otras ramas locales: `feature/dino2-1.7-entrainment`, `import/dino2-latest`; remota: `origin/feature/dino2-1.7-entrainment`. **No hay etiquetas locales** (`git tag` vacío): las etiquetas citadas en `docs/consolidacion-etapa16-main.md` (`dino2-stage16-desktop-integrated-7b0ad24`, etc.) pertenecen al repositorio de integración `E:\dino2-integration`, no a este checkout.
- Árbol de trabajo limpio (`git status --short` sin entradas).
- Versión de producto: `1.7.0` (`Directory.Build.props`, `VersionPrefix`).
- Build base (suministrado por el orquestador, no reejecutado aquí): Release, SDK .NET 10.0.405, **0 advertencias / 0 errores**; los 11 proyectos compilan (Core, Storage, Cli, Desktop y 7 suites de pruebas).
- Limitación de esta sesión: el comando `dotnet run --project tests/Dino2.Tests -c Release --no-build` fue rechazado por permiso. No se reintentó; este inventario se apoya en el build base aportado y en la evidencia documentada del repositorio.

## 2. Proyectos y arquitectura

- `Dino2.Core`: Otto, FourStroke, TwoStroke, Multicylinder, GasDynamics, Thermochemistry, Combustion, Numerics, Studies, Calibration, Supercharging, DesignTools. Configuraciones inmutables, validación de dominio, solvers de ciclo.
- `Dino2.Storage`: JSON versionado, `PhysicalCalibrationService`, `ExperimentalValidation`. No invoca el solver.
- `Dino2.Cli`: reproducción de modelos, casos experimentales, calibración física, refinamiento, instalación de mapas Cd, importación de perfiles CFD.
- `Dino2.Desktop`: WPF con `MahApps.Metro 2.4.11` + `MahApps.Metro.IconPacks.Material 6.2.1`. Shell lateral, ventanas 4T/2T/multicilíndrico/Otto/Calibración, estudios, A/B, explorador de ciclo, mapas Cd, informes.
- 7 proyectos de pruebas con ejecutores de consola propios (sin descubrimiento `dotnet test`): `Dino2.Tests`, `FourStroke.Tests`, `TwoStroke.Tests`, `Multicylinder.Tests`, `Reactive.Tests`, `Studies.Tests`, `Desktop.Tests`.
- Solución `Dino2.slnx`; `net10.0` / `net10.0-windows`; `TreatWarningsAsErrors=true`.

## 3. Pruebas y pipeline de verificación

- `scripts/verify.ps1`: build Release + consistencia de versión + todos los ejecutores de pruebas + reproducciones CLI (Otto, 4T, 2T). Opción `-SkipDesktop` para hosts sin sesión gráfica.
- `scripts/verify-stage16.ps1`, `scripts/publish.ps1`, `scripts/publish-portable.ps1`, `scripts/verify-version-consistency.ps1`, `scripts/audit-desktop.ps1`.
- Evidencia documentada: `evidence/stage16-final-r3/README.md` (Core 34/34, Desktop 24/24, `STAGE16_REGRESSION=PASS`, campaña de fricción 4T con 69 evaluaciones/43 corridas del solver); `evidence/dino2-1.3-final-consolidation/` (informe general, inventario funcional, matriz de limitaciones).

## 4. Estado científico

- **Validación experimental abierta.** El README documenta (etapa 3, conservada) `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED`. La matriz de capacidad `evidence/experimental-validation-13/capacidad.csv` conserva veredictos `NOT VALIDATED` / `RESTRICTED` por fenómeno. No se declara validación experimental de Dino2 (`docs/validacion-experimental.md`).
- **X30 Senior/Junior:** geometrías reconstruidas de Fig. 9, potencia de banco digitalizada (Fig. 10); `NOT VALIDATED` con sesgo y huecos (`evidence/real-engines/`, `evidence/experimental-validation-13/x30-root-cause`). El contraste Fig.10 ya se usó en diagnóstico: no es independiente.
- **TCC-III (Michigan):** acceso al repositorio Deep Blue bloqueado (HTTP 403); solo motored; combustible metano/propano fuera del modelo iso-octano. No se usó para validación.
- **Blair 1990/1996:** implementado como bancos de referencia (clases `analytical` / `experimental-digitized`), no como validación de motor.
- **Entrainment y combustión:** escalones implantados; el banco de entrainment está bloqueado para simulación normal (predeterminada Wiebe). Indicador de detonación = diagnóstico, no declara seguridad.
- **Etapa 16:** «técnicamente completa dentro del dominio declarado / aceptación experimental abierta» (`docs/consolidacion-etapa16-main.md`). Puertas A0/A1/A4/A5 abiertas; A2/A3 parciales.
- **Pendientes de software (r3, `docs/etapa16-r3-matriz-pendientes.md`):** continuación real del optimizador (RNG/caché/reservas), marginalización de covarianza nodal Cd (un intento rompió la recuperación ports-v4 `J=9.21e15` y se retiró), integración de operadores L/T/A/J/C/F, refinamiento orquestado por observable, flujo Desktop de instalación/refinamiento sin smoke específico.

## 5. Estado de prestaciones por flujo de la misión

### 5.1 Ciencia
- Validación experimental **abierta**: etapa 3 conservada `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED` (`README.md`, `docs/validacion-experimental.md`); matriz de capacidad `evidence/experimental-validation-13/capacidad.csv` con veredictos `NOT VALIDATED` / `RESTRICTED`.
- **X30 Senior/Junior:** geometrías reconstruidas de Fig. 9 y potencia de banco digitalizada de Fig. 10; `NOT VALIDATED` con sesgo y huecos documentados (`evidence/real-engines/`, `evidence/experimental-validation-13/x30-root-cause`). El contraste Fig. 10 ya se usó en diagnóstico, no es independiente.
- **TCC-III (Michigan):** acceso al repositorio Deep Blue bloqueado (HTTP 403); solo motored; combustible metano/propano fuera del modelo iso-octano. No usado para validación.
- **Blair 1990/1996:** implementado como bancos de referencia con clases `analytical` / `experimental-digitized`, no como validación de motor.
- **Entrainment/combustión:** escalones implantados; banco de entrainment bloqueado para simulación normal (predeterminada Wiebe); indicador de detonación (Livengood–Wu/Douaud–Eyzat) es diagnóstico, no declara seguridad.
- **Etapa 16:** «técnicamente completa dentro del dominio declarado / aceptación experimental abierta» (`docs/consolidacion-etapa16-main.md`); puertas A0/A1/A4/A5 abiertas, A2/A3 parciales.

### 5.2 Integración
- Proyectos acoplados verificados en `src/`: `Dino2.Core` (Otto, FourStroke, TwoStroke, Multicylinder, GasDynamics, Thermochemistry, Combustion, Numerics, Studies, Calibration, Supercharging, DesignTools), `Dino2.Storage` (JSON versionado, `PhysicalCalibrationService`, `ExperimentalValidation`, sin invocar el solver), `Dino2.Cli`, `Dino2.Desktop`.
- Pendientes r3 de integración de software (`docs/etapa16-r3-matriz-pendientes.md`): continuación real del optimizador de calibración (hoy solo `exact-replay` y `approximate-restart`), covarianza de nodos Cd no ajustados, aceptación de los seis operadores L/T/A/J/C/F ligados al solver, refinamiento orquestado por observable, smoke Desktop de instalación de mapa y exploración de refinamiento.
- Estado por operador (tabla de la matriz r3): L parcial (banco modal aparte), T parcial (binding 4T solo `thermal.hohenbergMultiplier`), A parcial (solver de ductos aparte), J parcial (`scavenging.jetMixingTimeS`, `exhaustJetAccess`), C parcial (simulador reactivo 4T), F aceptado sintéticamente (campaña 4T con 69 evaluaciones).

### 5.3 Wizard
- `src/Dino2.Desktop/WelcomeView.cs`: vista de bienvenida con plantillas de apertura (Motor 2T, Multicilíndrico 2T, Multicilíndrico 4T, Otto, investigación, documentos) y opción «omitir bienvenida» persistida (`UxPreferences.SkipWelcome`).
- `src/Dino2.Desktop/FourStrokeWorkspace.cs:294`: diálogo «Nuevo motor 4T» con seis entradas; ejercitado por `UxWorkflowReplay.VerifyWizard` T1 (`tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs`, PASS T1 con intervalo 4000–10000 guardado sin redondeo).
- `src/Dino2.Desktop/CampaignWizard.cs`: asistente de campaña de calibración de fricción 4T (no es un asistente de creación de motor).
- **No existe** asistente de creación paso a paso 2T/4T con validación progresiva, diferenciación medido/estimado, revisión final, guardado/reanudación ni navegación atrás/adelante.

### 5.4 Optimización
- Estudios paramétricos en rejilla: `src/Dino2.Core/Studies/` (`StudyRunner`, `StudyPlan` con `MaximumVariants = 96`, `StudyObjective`, `StudyParameters`, `StudyVerification`); paneles Desktop `StudyPanel.xaml`, `TwoStrokeStudyPanel.cs`, `MulticylinderStudies.cs`, `MultiTwoStrokeStudies.cs`; sensibilidad `StudySensitivity.cs`; comparación A/B en Desktop.
- Calibración física: `src/Dino2.Core/Calibration/` (`CalibrationEngine`, `CalibrationSimplexSearch`, `CalibrationSearchState`, `LikelihoodProfiles`, `CovarianceSubspace`, `CdDifferentialPropagation`, `ScientificOperators`, `PhysicalTraceObservations`, `AcousticMouthObservation`); CLI `--refine-physical`; `PhysicalCalibrationService` en Storage con verificación de SHA256 de campaña.
- Herramientas de diseño: `src/Dino2.Core/DesignTools/` (`PortDesigner`, `ExpansionDesigner`, `AreaTimeCalculator`) — dimensionamiento de puertos/expansión, no búsqueda de diseño.
- **No existe** motor de optimización de diseño independiente de UI con objetivos de potencia pico y potencia/par en intervalo RPM, restricciones físicas/fabricación, línea base inmutable, muestreo reproducible, presupuesto, pausa/reanudación, reclasificación de casos inválidos ni revalidación de candidatos.

### 5.5 UX
- Shell lateral (`ShellWindow.xaml`), ventanas por tipo de motor (4T/2T/multicilíndrico/Otto/Calibración), explorador de ciclo (`CycleExplorer.xaml`), mapas de descarga (`DischargeMapView.xaml`), presión de conductos (`DuctPressureView.xaml`), informes (`EngineeringReport.cs`), presentación de resultados (`ResultPresentation.cs`, `CyclePresentation.cs`).
- Unidades y validación de campos: `ParameterUnits.cs`, `ParameterControl.cs`, `ParameterReference.cs`, `FieldValidation.cs`, `TechnicalReference.cs`.
- Preferencias y persistencia de sesión: `UxPreferences.cs`, `DisplayPreferences.cs`, `RecoveryStore.cs`.
- Pruebas de flujo documentadas: `UxWorkflowReplay.cs` (T1 asistente 4T, T11 reapertura sin simulación, T12 informe PNG autocontenida, T13 recálculo de dos variantes) y `UxPhase1Smoke.cs` (T10–T13).

### 5.6 Entrega
- Scripts de verificación/publicación: `scripts/verify.ps1`, `verify-stage16.ps1`, `verify-version-consistency.ps1`, `publish.ps1`, `publish-portable.ps1`, `audit-desktop.ps1` y smoke por capacidad (`smoke-two-stroke.ps1`, `smoke-studies.ps1`, `smoke-multicylinder*.ps1`, etc.).
- Evidencia de entrega: `evidence/stage16-final-r3/` (README, campaigns/, refinement.json, portable.sha256.txt) y registros SHA256/integridad en la raíz de `evidence/` (`stage16-delivery-SHA256.txt`, `stage16-portable-integrity.log`, etc.).
- **Sin archivo LICENSE** en la raíz del repositorio (glob `LICENSE*` vacío) y sin archivo de atribución de dependencias (MahApps.Metro 2.4.11, IconPacks.Material 6.2.1).
- `README.md` encabezado: «Dino2 1.3 consolidado en main» frente a versión de producto `1.7.0` (`Directory.Build.props`) — documentación desactualizada.

## 6. Brechas frente a la misión

| Objetivo de la misión | Estado actual verificado | Brecha |
|---|---|---|
| Ciencia | Inventario científico existente y evidencias por capacidad; validación experimental abierta (declarada, no ocultada) | Falta plan científico reproducible que revise X30/TCC-III/Blair/entrainment y distinga implementación/verificación/validación; este inventario es la base, no el plan. |
| Integración | 0D/1D acoplados y verificados; pendientes r3 documentados | Continuación real del optimizador, covarianza Cd nodal, aceptación L/T/A/J/C/F, refinamiento orquestado y smoke Desktop de instalación/refinamiento. |
| Wizard | Bienvenida con plantillas + diálogo 4T de seis entradas + CampaignWizard (calibración) | Falta asistente de creación 2T/4T paso a paso: validación progresiva, medido/estimado, revisión final, guardar/reanudar, errores claros. |
| Optimización | Rejilla de estudios (≤96 variantes) + calibración física simplex + DesignTools | Falta motor de diseño independiente de UI: objetivos de potencia, restricciones, presupuesto, reanudación, A/B, revalidación con precisión del solver. |
| UX | Shell, unidades, validación de campos, pruebas de flujo T1–T13 | Falta auditoría de errores accionables, unidades alternativas, escalado/resolución distintos y rendimiento responsive WPF; verificación de flujo completo tras cambios. |
| Entrega | verify.ps1 + publish/portable + evidencia SHA256 | Falta LICENSE/atribuciones, README actualizado a 1.7.0, artefacto portable de cierre para 1.7.0 e integridad de artefacto verificada. |

## 7. Buzón de consultas

- `docs/autonomy/consultations/requests/` y `docs/autonomy/consultations/answers/`: **sin archivos** (glob `docs/autonomy/consultations/**/*` vacío). No hay consultas pendientes ni respuestas que revisar en esta fase.
- Decisión de esta fase: no se requiere consulta externa; las dudas de planificación se resuelven con evidencia local del repositorio.

## 8. Referencias verificadas en esta sesión

- Git: rama `autonomous/dino2-commercial`, HEAD `76b2f2f6afff06db38ed6e1e00f712b9aa1f2f9e`, base `be1a07b`, 3 commits por delante (`c95f4da`, `f313a96`, `76b2f2f`), árbol limpio, sin etiquetas locales.
- Versión y dependencias: `Directory.Build.props` (`VersionPrefix 1.7.0`, `TreatWarningsAsErrors`, `Deterministic`), `src/Dino2.Desktop/Dino2.Desktop.csproj` (MahApps.Metro 2.4.11, IconPacks.Material 6.2.1, contenido TCC-III/X30 embebido).
- Código: `src/Dino2.Core/Studies/StudyPlan.cs` (`MaximumVariants = 96`), `src/Dino2.Desktop/FourStrokeWorkspace.cs:294` («Nuevo motor 4T»), `src/Dino2.Desktop/WelcomeView.cs`, `src/Dino2.Desktop/CampaignWizard.cs`, `src/Dino2.Core/Calibration/*`, `src/Dino2.Core/DesignTools/*`.
- Pruebas: `tests/Dino2.Desktop.Tests/UxWorkflowReplay.cs` (T1/T11/T12/T13), `tests/Dino2.Desktop.Tests/UxPhase1Smoke.cs`, siete proyectos de pruebas bajo `tests/`.
- Documentos y evidencias: `docs/consolidacion-etapa16-main.md`, `docs/etapa16-r3-matriz-pendientes.md`, `docs/etapa16-entrega-parcial.md`, `docs/validacion-experimental.md`, `docs/manual-desktop.md`, `docs/desarrollo.md`, `evidence/stage16-final-r3/`, `evidence/experimental-validation-13/`, `evidence/real-engines/`, `evidence/dino2-1.3-final-consolidation/`.
- Limitación de sesión: no se ejecutaron pruebas (permiso denegado en `dotnet run --project tests/Dino2.Tests`); el build base (0 advertencias/0 errores, SDK 10.0.405) fue aportado por el orquestador y no se reejecutó aquí.