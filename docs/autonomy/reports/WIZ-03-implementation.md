# WIZ-03 — Implementación (ronda de corrección del dictamen)

Tarea: UI del asistente en Desktop (wizard). Stream: wizard. Dependencia: WIZ-02.

## Contexto de la ronda

- El dictamen externo (Q-BLOCK-WIZ-03-5-750fb58417, leído como dato no confiable) señala dos defectos estáticos independientes del permiso y confirma que la implementación Desktop y la prueba focal ya existían en los checkpoints `968db9a`/`d479de1`; no corresponde rehacer el asistente. La respuesta del buzón es `HUMAN_REQUIRED` sin reintento autorizado; el orquestador instruyó reanudar con controles vigentes (read/glob/grep, Git de lectura, dotnet de proyecto, sin rutas externas ni AppData).
- `docs/autonomy/reports/WIZ-03-research.md` no existe; no hay informe previo de esta tarea que corregir.
- Hallazgos del dictamen relacionados con archivo, corrección y caso de regresión:
  1. **Texto ilegible descartado al navegar** (`src/Dino2.Desktop/WizardWindow.cs`): `OnFieldChanged` guarda `"abc"` solo en `_formatErrors`; `Back_Click`/`Forward_Click` llamaban a `RebuildStep`, que limpia errores y reconstruye desde la sesión. Corrección: guarda `EnsureNoFormatErrors()` al inicio de `Back_Click`, `Forward_Click`, `Create_Click` y `SaveDraft_Click`, con mensaje de estado y foco al campo marcado. Regresión: grupo 8 de `WizardSmoke.Run`.
  2. **Puerta de creación sin formato** (`WizardWindow.cs`): `UpdateCreateGate` solo miraba `CanCreate`. Corrección: `_createButton.IsEnabled = _formatErrors.Count == 0 && _session.CanCreate`. Se conserva la puerta blanda para valores fuera de rango (no se toca `WizardSession.Advance/CanCreate/Confirm` ni umbrales físicos).
  3. **Errores agregados en lugar de por campo** (`src/Dino2.Core/Wizard/WizardStepValidator.cs`): 4T geometría devolvía `"geometry"` y RPM `"speeds"`, que `RefreshErrors` enviaba al banner. Corrección: `FourTGeometry` usa `Reader.Range` con los rangos ya citados de Core (bore/carrera 0.02–0.2 m, biela 0.75·carrera–0.5 m, CR 4–16) e invoca `FourStrokeConfiguration.ValidateGeometry` solo si pasan; `Operating` usa `IntegerRange(RpmStart/RpmEnd, 500, 10000)` e `IntegerRange(RpmStep, 1, 10000)`, y `RpmRange.Validate` solo para reglas relacionales (fin ≥ inicio, ≤100 puntos), conservando `"speeds"` como clave agregada. Regresiones: grupos 9 y la aserción de campo bore 0.25 del grupo 2.
  4. **Cobertura ausente** (`tests/Dino2.Desktop.Tests/WizardSmoke.cs`): la prueba corregía `"abc"` antes de navegar. Corrección: grupos 8–10 nuevos (navegación con texto ilegible, errores por campo CR/RPM y regla agregada fin/inicio, borrador con formato inválido).

## Archivos modificados

- `src/Dino2.Desktop/WizardWindow.cs`: `EnsureNoFormatErrors()`, guarda en los cuatro manejadores, puerta de creación reforzada, propiedad interna `StatusText` (observación de pruebas) y hook interno `TrySaveDraft(path)` (guarda + escritura, para probar el borrador sin rutas externas).
- `src/Dino2.Core/Wizard/WizardStepValidator.cs`: errores específicos por campo en `FourTGeometry` y `Operating`; `Reader.ErrorCount` para decidir si invocar el validador agregado de Core. No se definieron rangos nuevos: se citan los existentes de `Configuration.cs:108-114` y `:61-67`.
- `tests/Dino2.Desktop.Tests/WizardSmoke.cs`: comentario actualizado (el error de bore ya llega por campo) y tres grupos de regresión nuevos (8, 9, 10).
- `docs/autonomy/reports/WIZ-03-implementation.md`: este informe (no existía).

## Pruebas ejecutadas (comandos reales y exit)

1. `dotnet build Dino2.slnx --nologo -v q` → exit 0, "Compilación correcta. 0 Advertencia(s) 0 Errores" (1:49.9).
2. `dotnet build tests/Dino2.Desktop.Tests/Dino2.Desktop.Tests.csproj -c Release --nologo -v q` → exit 0 (34.6 s).
3. `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --wizard-smoke artifacts/verification/WIZ-03` → exit 0; 8 PASS (acceso desde MainWindow, 4T navegable y editable, bloqueo con pasos inválidos, 2T editable, borrador, y las tres regresiones nuevas). Evidencia en `artifacts/verification/WIZ-03/` (wizard-4t.json, wizard-2t.json, wizard-draft*.json).
4. `dotnet build tests/Dino2.Tests/Dino2.Tests.csproj -c Release --nologo -v q` → exit 0 (7.6 s).
5. `dotnet run --project tests/Dino2.Tests -c Release --no-build -- --wizard` → exit 0; "13/13 test groups passed" (incluye rangos cotejados contra Core y puertas dura/blanda; las claves de error cambiadas no rompen aserciones porque esas pruebas solo verifican IsValid).

No se repitieron baterías completas ni builds sin cambios; las suites de aceptación las ejecuta el orquestador tras la auditoría.

## Criterios de aceptación (estado)

- **UI navegable con atrás/adelante:** cubierto (grupos 2, 8 y 9; `WizardSession.Back/Advance` intactos).
- **Errores claros por campo:** cubierto para formato (NotANumber/NotAnInteger), enteros y rangos atribuibles a un campo (bore, CR, RPM); las reglas realmente relacionales (fin ≥ inicio, ≤100 puntos) permanecen en un banner explícito, como acepta el dictamen.
- **Proyecto editable creado al completar:** cubierto (grupos 4 y 6: JSON recargable con `FourStrokeFiles.Load`/`TwoStrokeFiles.Load`, valor editado persistido, apertura real de `FourStrokeWindow`/`TwoStrokeWindow`).

## Limitaciones e incertidumbre

- El botón «Guardar borrador» real escribe en `LocalApplicationData` (ruta externa, política desktop-temp-output): la regresión del borrador usa el hook interno `TrySaveDraft` con ruta en `artifacts/verification/WIZ-03`; el manejador del botón comparte la misma guarda (`EnsureNoFormatErrors`) pero su escritura efectiva no se prueba aquí.
- No se verificó visualmente el foco/selección de `EnsureNoFormatErrors` (comportamiento WPF no observado en la prueba focal); solo se prueba que la navegación se bloquea, el texto se conserva y el mensaje de estado aparece.
- `TwoStrokeWindow.Parse` y el criterio `Flexible` de 2T no se tocaron; la guarda de formato aplica el criterio invariante existente del asistente.
- La respuesta externa del buzón fue `HUMAN_REQUIRED` (sin reintento autorizado); se procedió solo con las acciones permitidas por el orquestador y controles vigentes. No se concedieron permisos ni se repitieron operaciones rechazadas (`auxiliary-read`, `invalid-dotnet-run`, salidas externas).

## Pendiente para el orquestador

- Suites de aceptación completas (Desktop + Core) tras la auditoría, con sus exits registrados.