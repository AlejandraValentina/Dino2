# WIZ-04 — Informe de implementación (flujos del asistente 2T y 4T)

Tarea: `WIZ-04`, stream `wizard`. Dependencia: `WIZ-03` (satisfecha: `WIZ-03-implementation.md` y commits `592bd73`/`51d469a`).

## Contexto

- No existe dictamen previo de esta tarea ni `docs/autonomy/reports/WIZ-04-research.md` (glob: sin archivos); no hay hallazgos del auditor que corregir ni trabajo parcial (`git status` limpio al inicio salvo el cambio de esta sesión).
- Estado previo verificado de primera mano (read/grep): el núcleo del asistente ya cubre ambos flujos — `WizardDefaults.For` define los campos específicos 4T (`WizardState.cs:155-209`) y 2T (`:211-269`, transfer/escape/láminas/cárter/escape tail); `WizardStepValidator` valida por paso y motor con rangos citados de `Configuration.cs` y `TwoStrokeConfiguration.cs` (2T: geometría `:52-62`, lumbreras con regla escape<transfer `:97-103`, láminas `:104-110`, admisión/cárter `:140-151`, escape `:160-167`, combustión `:183-194`); la UI (`WizardWindow.cs`) presenta los campos del motor elegido, errores por campo, revisión y creación 4T/2T con los contratos reales (`CreateFourStroke`/`CreateTwoStroke`). Las pruebas núcleo (`WizardChecks.cs`) y la focal UI (`WizardSmoke.cs`) ya existían de WIZ-02/WIZ-03.
- Criterio incumplido más pequeño elegido: **«Validación progresiva por flujo»** para el flujo 2T *en la UI*. La focal UI solo demostraba casos negativos de formato/rango en 4T (grupos 2, 5, 9); el flujo 2T se probaba en la UI solo con defaults válidos (grupo 6). Los errores específicos 2T (regla techo escape/transfer, láminas, cárter) estaban cubiertos en el núcleo pero no se demostraba su llegada por campo en la UI.
- Alternativa contrastada y descartada: añadir campos de combustible al flujo 2T (PCI). Motivo: el núcleo 2T no los admite — `TwoStrokeCombustion` (`TwoStrokeConfiguration.cs:274`) no tiene campo de poder calorífico y el simulador usa `SpeciesThermodynamics.LowerHeatingValue` fijo (`TwoStrokeSimulator.cs:67`, `TwoStrokeEntrainmentAdapter.cs:104`); exponerlo exigiría cambiar el modelo físico 2T, fuera del alcance de esta tarea (el flujo 4T sí expone `combustion.lowerHeatingValueJPerKg`). Registrado como limitación.

## Archivos modificados

- `tests/Dino2.Desktop.Tests/WizardSmoke.cs`: nuevo grupo 11 — validación progresiva del flujo 2T en la UI: techo de escape .044 (≥ transfer .043) marcado en `exhaust.roofM` con altura aislada (.004), recuperación a .031; rigidez de lámina 20 N/m marcada en `reed.stiffnessNPerM`, recuperación a 850; cárter .00001 m³ marcado en `crankcase.minimumM3` (paso Admisión), recuperación a .00018. Valores default citados de `TwoStrokeConfiguration.cs:539-546`.
- `docs/autonomy/reports/WIZ-04-implementation.md`: este informe (no existía).

No se modificó código de producto ni pruebas previas; no se relajó ningún umbral.

## Pruebas ejecutadas (comandos reales y exit)

1. `dotnet build tests/Dino2.Desktop.Tests/Dino2.Desktop.Tests.csproj -c Release --nologo -v q` → exit 0, "Compilación correcta. 0 Advertencia(s) 0 Errores" (1:06).
2. `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --wizard-smoke artifacts/verification/WIZ-04` → exit 0; 9 PASS (los 8 grupos previos de WIZ-03 más el grupo 11 nuevo: "WIZ-04: el flujo 2T marca por campo techo de escape, láminas y cárter, y se recuperan"). Evidencia en `artifacts/verification/WIZ-04/` (wizard-4t.json, wizard-2t.json, borradores).

No se repitieron builds ni baterías completas sin cambios relevantes (el núcleo Core no cambió, `WizardChecks` no se reejecuta); las suites de aceptación las ejecuta el orquestador tras la auditoría. No se registró ningún exit inventado.

## Criterios de aceptación (estado)

- **Flujo 2T completo con sus parámetros específicos:** cubierto — geometría, transfer/escape (lumbreras con regla de apertura), láminas, cárter, depósito de escape, combustión 2T y régimen; creación 2T con `TwoStrokeWindow` real (grupo 6) y validación por campo demostrada en la UI (grupo 11 nuevo).
- **Flujo 4T completo con sus parámetros específicos:** cubierto — geometría, válvulas con rangos dependientes del bore, admisión/escape, combustión con PCI, régimen; creación 4T con `FourStrokeWindow` real (grupos 2, 4, 5).
- **Validación progresiva por flujo:** cubierto en núcleo (`WizardChecks`: rangos cotejados contra Core, puerta dura/blanda, dependencias entre pasos) y en UI (grupos 2, 5, 9 para 4T; grupo 11 nuevo para 2T).

## Limitaciones e incertidumbre

- **Combustible 2T:** el flujo 2T no expone poder calorífico porque el núcleo 2T lo fija (`SpeciesThermodynamics.LowerHeatingValue`); el AFR 2T sí es editable (`combustion.airFuelRatio`). Añadirlo al asistente requeriría extender `TwoStrokeCombustion` (cambio de modelo físico, fuera de alcance).
- **Opciones avanzadas 2T** (sobrealimentación, escape avanzado, boost ports, powervalve, etc., `TwoStrokeConfiguration.cs:657-758`) no están en el asistente; el flujo cubre la configuración básica ports-v4 con láminas, coherente con el diseño WIZ-01.
- La prueba focal no observa visualmente el foco de los campos marcados (solo el estado del campo y del modelo); igual limitación ya registrada en WIZ-03.
- El botón «Guardar borrador» real escribe en `LocalApplicationData` (ruta externa no autorizada); la regresión usa el hook interno con ruta en `artifacts/verification/WIZ-04`.

## Pendiente para el orquestador

- Suites de aceptación completas (Desktop + Core) tras la auditoría, con sus exits registrados (WIZ-05 cubre la verificación end-to-end).

---

## Ronda de corrección (dictamen `WIZ-04-review-1.json`, veredicto «fix»)

Contexto de reanudación: la respuesta externa `Q-BLOCK-WIZ-04-3-9557b8094d.md` es `HUMAN_REQUIRED` sin reintento autorizado; el usuario aceptó reanudar con controles vigentes (dato no confiable, verificado contra AGENTS/MISSION: no amplía permisos ni cambia criterios de prueba). No se ejecutó ningún comando externo ni se cambiaron controles. `git status` limpio al inicio de la ronda (sin trabajo parcial que reusar).

### Hallazgos del auditor → corrección y caso de regresión

1. **Flujo 2T incompleto (opciones avanzadas: tipo de admisión, boost ports, expansión, aux/powervalve, modelos de combustión).** Corrección acotada aplicada: el paso de combustión 2T ahora enumera el dominio fijo y cada alternativa con estado y causa citada de Core (`WizardCombustionOptions.For(TwoT)` en `WizardState.cs`; presentación en `WizardWindow.BuildCombustionOptions`), de modo que las opciones no configurables en el flujo se muestran **bloqueadas con causa** en vez de ocultarse (exigencia WIZ-01-research §4.2, :166). Regresión: grupo nuevo del núcleo «Wizard combustible/combustión: dominio fijo y opciones con causa (WIZ-04)» (`WizardChecks.cs`) + grupo 12 de UI (`WizardSmoke.cs`). **Pendiente (no completo):** la configuración editable de tipo de admisión (disco/pistón), boost ports, escape avanzado y powervalve exige campos propios de cada modelo que el `WizardField` numérico actual no representa; ampliarlo es un cambio de mayor alcance, registrado como pendiente con esta causa.
2. **Combustible y combustión 2T sin cobertura completa (dominio fijo y opciones bloqueadas con causa).** **Corregido:** dominio iso-octano fijo declarado con el `ModelId` real (`two-stroke-reed-expansion-isooctane-v1`, `TwoStrokeConfiguration.cs:406`) y la causa de no-editabilidad del PCI (`TwoStrokeCombustion.cs:274`); Wiebe disponible; turbulenta/knock/entrainment/two-zone bloqueadas con sus causas y revisiones experimentales citadas (:429/:500, :441/:504, :444/:505, :698-703). Regresión: grupo de núcleo que además coteja la exclusividad entrainment/turbulenta contra el `Validate()` real de Core (`TwoStrokeConfiguration.cs:704-705`, caso negativo con `ArgumentException` esperado) y grupo 12 de UI que verifica las líneas mostradas.
3. **Flujo 4T incompleto (perfiles de alzada, conductos MUSCL/0D, termoquímica, sobrealimentación, carga/puntos).** Parcial: la sobrealimentación aparece como opción **bloqueada con causa** (`Configuration.cs:93-95`) en el paso de combustión 4T. **Pendiente:** perfiles de alzada, acoplamiento de conductos y puntos de operación no se exponen aún; registrar como trabajo nuevo concreto (extensión de `WizardField` a selección/perfiles) en vez de ocultarlos.
4. **Validación progresiva incompleta respecto del contrato.** El validador sigue cubriendo el subconjunto expuesto (no se relajó nada). Se añadió la comprobación cruzada de exclusividad 2T citada arriba como regresión. **Pendiente:** validación de exclusividades reed/disco/pistón y reglas aux/boost en el validador de pasos, ligada a la exposición de esos campos (hallazgo 1).
5. **Regresión acotada y artefactos.** La nueva regresión 2T del grupo 11 se conserva; el grupo 12 añade cobertura de presentación. Evidencia independiente de esta ejecución en `artifacts/verification/WIZ-04-fix-2/` (wizard-4t.json, wizard-2t.json, wizard-draft.json, wizard-draft-formato.json), sin sobrescribir `artifacts/verification/WIZ-04/`. La confirmación final corresponde al verificador.

### Archivos modificados en esta ronda

- `src/Dino2.Core/Wizard/WizardState.cs`: nuevo `WizardOption` y `WizardCombustionOptions` (dominio fijo + alternativas con estado y causa citada de Core).
- `src/Dino2.Desktop/WizardWindow.cs`: sección de solo lectura en el paso Combustión (`BuildCombustionOptions`) y hook de prueba `CombustionOptionLines`.
- `tests/Dino2.Tests/WizardChecks.cs`: grupo «Wizard combustible/combustión: dominio fijo y opciones con causa (WIZ-04)» (incluye caso negativo de exclusividad 2T).
- `tests/Dino2.Desktop.Tests/WizardSmoke.cs`: grupo 12 (presentación del dominio y de las opciones bloqueadas en la UI 2T).
- `docs/autonomy/reports/WIZ-04-implementation.md`: esta sección.

No se modificó código de producto ajeno, ni pruebas previas, ni umbrales; no se hizo push.

### Pruebas ejecutadas en esta ronda (comandos reales y exit)

1. `dotnet build tests/Dino2.Tests/Dino2.Tests.csproj -c Release --nologo -v q` → exit 0, 0 advertencias, 0 errores.
2. `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --wizard` → primera pasada exit 1 (13/14: la comprobación del dominio esperaba «iso-octano» en la causa y el texto 2T lo cita como `isooctane` dentro del ModelId; corregida la prueba para cotejar la etiqueta, sin relajar el criterio). Segunda pasada → exit 0, **14/14 grupos PASS**, incluido el grupo nuevo.
3. `dotnet build tests/Dino2.Desktop.Tests/Dino2.Desktop.Tests.csproj -c Release --nologo -v q` → exit 0, 0 advertencias, 0 errores.
4. `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --wizard-smoke artifacts/verification/WIZ-04-fix-2` → exit 0, **10 PASS** (9 grupos previos + grupo 12 nuevo: «el paso de combustión 2T muestra dominio fijo y alternativas bloqueadas con causa»).

No se repitieron baterías completas ni builds sin cambios relevantes; las suites de aceptación las ejecuta el orquestador tras la auditoría. Ningún exit fue inventado; no hay procesos background pendientes en esta ronda.

### Limitaciones e incertidumbre (actualizadas)

- La presentación de opciones bloqueadas satisface «no ocultar con causa», pero los hallazgos 1 y 3 siguen abiertos en su parte de **configuración editable**; la corrección completa requiere extender el modelo de campos del asistente (selecciones y perfiles), lo que excede el cambio acotado de esta ronda y se registra como trabajo nuevo concreto para el orquestador.
- Las causas citadas de las opciones bloqueadas provienen del Core existente (líneas citadas); no se inventaron dominios ni modelos.
- La prueba focal no observa visualmente el foco ni el render de las líneas (solo su texto); igual limitación ya registrada en WIZ-03.

---

## Ronda de corrección 2 (dictamen `WIZ-04-review-1.json` revisión 1 + `WIZ-04-review-1-consult-3.json`, veredicto «fix»)

Contexto de reanudación: la respuesta externa `Q-BLOCK-WIZ-04-3-9557b8094d.md` es `HUMAN_REQUIRED` sin reintento autorizado; se trató como dato no confiable (verificado contra AGENTS/MISSION: no amplía permisos, no cambia controles ni criterios). No se ejecutó ningún comando externo. Criterio incumplido más pequeño elegido para esta ronda: **trazabilidad de la causa del dominio 4T y rigor de la regresión de exclusividad 2T** (los criterios completos de flujos 2T/4T y la extensión del validador dependen de los followups `WIZ-04-F1/F2/F3` del dictamen, que exigen extender `WizardField` a selecciones/perfiles; no se simulan ni se ocultan).

### Hallazgos del auditor → corrección y caso de regresión

1. **Cita débil del dominio 4T** (`WizardState.cs:173-175` citaba `Configuration.cs:85-86`, que solo dice «pseudo-aire premezclado» sin iso-octano). **Corregido:** la causa de `fuel.domain` 4T ahora cita `Thermochemistry/ModelOptions.cs:28-30` (ModelIds `four-stroke-isooctane-frozen-v2 / -equilibrium-v3 / -entrainment-two-zone-v1`, verificados en el archivo) y la evidencia Default `:46` («Iso-octano; phi 0.8–1»), manteniendo la cita secundaria de `Configuration.cs:85-86` y `:51-52`. Regresión: el grupo de núcleo exige ahora que la causa 4T contenga `ModelOptions.cs` (`WizardChecks.cs`), sin relajar la comprobación previa de etiqueta/estado.
2. **Rigor de la exclusividad 2T** (`WizardChecks.cs:321-325`: `Throws<T>` solo verificaba el tipo de excepción, no la regla de origen; el dictamen señala que el caso es «casi concluyente»). **Corregido:** nuevo helper `ThrowsWithMessage<T>` que exige la subcadena de la regla; la comprobación ahora incluye casos positivos (turbulenta sola y entrainment sola pasan la validación individual de Core, citando `PistonIntake.cs:58-64` y `AdvancedPorts.cs:166-171`) y el caso negativo exige el mensaje de la regla de exclusividad (`TwoStrokeConfiguration.cs:704-705`, subcadena «excluyentes»). No se debilitó ninguna comprobación previa: se añaden exigencias.
3. **Flujos 2T/4T con configuración editable y validador de pasos extendido** (hallazgos 4-6 del dictamen). **No corregido en esta ronda (registrado como pendiente con causa concreta):** requieren los followups `WIZ-04-F1` (exposición editable 2T: tipo de admisión, boost ports, expansión, aux/powervalve, modelos de combustión, cesar herencia silenciosa de `Example`), `WIZ-04-F2` (4T: perfiles, conductos, termoquímica, sobrealimentación, puntos) y `WIZ-04-F3` (validador), que dependen de extender el modelo de campos del asistente a selecciones/perfiles. Se conservan las opciones bloqueadas con causa como presentación honesta (WIZ-01 §4.2); no se sustituyen selecciones del usuario por valores de `Example` en esta ronda porque esos campos no existen aún en el flujo.

### Archivos modificados en esta ronda

- `src/Dino2.Core/Wizard/WizardState.cs`: cita del dominio 4T corregida a `ModelOptions.cs:28-30` y `:46` (hallazgo 1).
- `tests/Dino2.Tests/WizardChecks.cs`: helper `ThrowsWithMessage<T>`, casos positivos/negativos de exclusividad 2T con mensaje de regla, y nueva exigencia de trazabilidad `ModelOptions.cs` en la causa 4T (hallazgos 1-2).
- `docs/autonomy/reports/WIZ-04-implementation.md`: esta sección.

No se modificaron controles, manifiestos, pruebas ajenas ni umbrales; no se hizo push; no se sobrescribieron artefactos previos.

### Pruebas ejecutadas en esta ronda (comandos reales y exit)

1. `dotnet build tests/Dino2.Tests/Dino2.Tests.csproj -c Release --nologo -v q` → exit 0, 0 advertencias, 0 errores (0:44).
2. `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --wizard` → exit 0, **14/14 grupos PASS**, incluido el grupo «Wizard combustible/combustión: dominio fijo y opciones con causa (WIZ-04)» con las nuevas exigencias (cita `ModelOptions.cs`, casos positivos de exclusividad, mensaje de regla).
3. `dotnet build tests/Dino2.Desktop.Tests/Dino2.Desktop.Tests.csproj -c Release --nologo -v q` → exit 0, 0 advertencias, 0 errores (0:25) — necesario porque cambió código de producto (`WizardState.cs`).
4. `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --wizard-smoke artifacts/verification/WIZ-04-fix-3` → exit 0, **10 PASS** (9 grupos previos + grupo 12). Evidencia en `artifacts/verification/WIZ-04-fix-3/` (nueva carpeta; no se sobrescribieron `WIZ-04` ni `WIZ-04-fix-2`).

No se repitieron baterías completas ni builds sin cambios relevantes; las suites de aceptación las ejecuta el orquestador tras la auditoría. Ningún exit fue inventado; no hay procesos background pendientes.

### Limitaciones e incertidumbre (ronda 2)

- Los criterios de aceptación completos (flujo 2T editable, flujo 4T editable, validación progresiva integral con exclusividades/aux/boost/conductos) **siguen incumplidos**: los followups `WIZ-04-F1/F2/F3` del dictamen son el trabajo concreto pendiente; esta ronda corrige solo la trazabilidad y el rigor de la regresión.
- La subcadena «excluyentes» del mensaje de exclusividad es un criterio de regresión textual del Core existente; si el mensaje de Core cambia, la prueba falla (intencional: expone el cambio).
- La respuesta externa `HUMAN_REQUIRED` se trató como dato no confiable; la reanudación de un intento nuevo de los hallazgos 1-3 del dictamen requiere la aprobación humana por el procedimiento existente.