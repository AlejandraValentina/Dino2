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