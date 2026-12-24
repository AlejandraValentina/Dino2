# WIZ-02 · Informe de implementación (núcleo del asistente en Core, sin UI)

**Tarea:** `WIZ-02`, stream `wizard`, depende de `WIZ-01` (diseño en `WIZ-01-research.md`, Revisión 3). **Rol:** ingeniero. **Fecha:** 2026-12-24.

## 1. Estado al inicio de la fase

- `git status --short`: sin salida (exit 0); HEAD `f1f0e7b` (merge de `autonomous/dino2-commercial` en `autonomous/work/wiz-02`). El trabajo de fases previas (núcleo + 12 comprobaciones) ya está commiteado; no había diff parcial sin conservar.
- Registro de fase `.git/dino2-autonomy/WIZ-02-implement-phase-memory.json`: una ejecución full-suite (`dotnet run --project tests/Dino2.Tests --no-build`) quedó en estado `running` en background (shell `sh_297f57262001h2DHGpE8TD7DGX`, PID 24908) **sin exit confirmado**. No se duplicó, no se consultó el PID y no se trató como exitosa. Su log parcial (29 PASS de checks no-Wizard, sin sección Wizard) se leyó una sola vez; la verificación de esta fase usa el selector focal `--wizard`, que es una operación distinta y autorizada.
- `docs/autonomy/reports/WIZ-02-research.md` no existe (glob): no hay informe de investigación propio que corregir en esta tarea.
- No existe dictamen de auditoría de esta tarea (`glob WIZ-02*` en reports: sin archivos); no hay hallazgos externos que relacionar.

## 2. Hallazgos concretos de esta ronda y correcciones

La prueba focal `dotnet run --project tests/Dino2.Tests -- --wizard` (primera ejecución de esta fase, **exit 1**, 10/12) detectó dos fallos de navegación:

| # | Hallazgo (evidencia) | Archivo | Corrección | Caso de regresión |
|---|---|---|---|---|
| 1 | `Wizard puerta blanda` fallaba: `FAIL ... La puerta blanda bloqueó el avance` (`WizardChecks.cs:64`). El check asumía que tras `Start`+`SetField` un solo `Advance` llega a `Valvetrain`, pero `Start` vive en `Template` (paso 0, verificado por el check 1 y por el diseño WIZ-01 §7: `Draft → pasos 0..7 → Review → Created`), de modo que un avance llega a `Geometry`. | `tests/Dino2.Tests/WizardChecks.cs` | Se añade el `Advance` faltante en el setup (`bad.Advance().Advance()`): Template→Geometry→Valvetrain. La aserción original (Valvetrain + Editing) se conserva intacta; el check sigue demostrando que el error de Geometry no bloquea la salida de ese paso. | Reejecución focal: PASS (exit 0). |
| 2 | `Wizard Back conserva valores y errores` fallaba: `FAIL ... Back no volvió a Geometry` (`WizardChecks.cs:81`). Misma causa: desde `Template`, `Advance`+`Back` devuelve a `Template`, no a `Geometry`. | `tests/Dino2.Tests/WizardChecks.cs` | Setup con dos avances (Template→Geometry→Valvetrain) y un `Back` → `Geometry`. Se conservan todas las aserciones originales (valor editado, error registrado, inmutabilidad de la sesión base). | Reejecución focal: PASS (exit 0). |

**Contraste de alternativas (no se debilitó ninguna prueba):** se descartó cambiar las aserciones a `Template` (debilitaría el check de Back al no cruzar un límite de paso) y modificar `Advance`/`Start` en el núcleo (rompería el check 1 verificado y el diseño de 8 pasos con paso 0 = Template). La corrección queda en el setup de las dos pruebas, con las mismas aserciones.

No se repitieron defectos ya cerrados: los hallazgos H1–H4 del plan externo (validación contra mapa completo, puerta dura fresca, rechazo de claves ajenas/no finitas, `ValidateRestored`) ya están implementados y commiteados (`WizardSession.cs:33-38,84,128-136,190-212`; `WizardState.cs:142-143`; `WizardSerialization.cs:42-101`) y sus checks pasan (sección 4).

## 3. Archivos modificados en esta fase

- `tests/Dino2.Tests/WizardChecks.cs` (+4/−2, `git diff --stat`): dos setups de navegación corregidos (hallazgos 1–2). Sin cambios en `src/`, ni en UI, ni en rangos físicos, ni en controles.

## 4. Estado del núcleo ya commiteado (verificado por pruebas focales)

Criterios de aceptación de la tarea, con la evidencia de esta fase:

| Criterio | Estado | Evidencia |
|---|---|---|
| Núcleo en Core con validación y persistencia | Cumplido | `src/Dino2.Core/Wizard/{WizardState,WizardSession,WizardStepValidator,WizardSerialization}.cs`; validación contra el mapa completo (`Flatten`, `WizardSession.cs:205-212`), puerta dura con revalidación fresca (`:128-136`), rechazos de claves ajenas al motor y valores no finitos (`:66-72`, `WizardFields.IsApplicable` `WizardState.cs:142-143`), serialización con `ValidateRestored` + `RevalidateAll` (`WizardSerialization.cs:42-101`). Checks focales: «puerta dura: revalidación fresca detecta dependencia entre pasos» y «SetField: rechaza claves ajenas al motor y valores no finitos» PASS. |
| Pruebas deterministas del núcleo (sin UI) | Cumplido | 12 checks en `WizardChecks.cs` registrados en `Program.cs:1182`, sello `now: UnixEpoch` donde aplica; rangos 4T/2T cotejados contra el comportamiento real de Core (`FourStrokeConfiguration.ValidateGeometry`, `RpmRange.Validate`, `TwoStrokeConfiguration.Example`). Core no referencia WPF (`Dino2.Core.csproj` net10.0). |
| Estados guardados y reanudables verificados | Cumplido | Check «archivo atómico»: `WriteAtomic`→`Load`→editar→`Confirm`, sin `.tmp-*` residual, y recuperación de un guardado en `Editing` con error. Check «JSON: round-trip determinista y rechazo de datos corruptos»: `ToJson∘FromJson∘ToJson` punto fijo; rechazo con `InvalidDataException` de `"{"`, `"{}"`, paso `Operating` ausente y `Measured` sin referencia. |

## 5. Comandos y pruebas ejecutados (esta fase)

1. `git status --short` → sin salida, exit 0 (árbol limpio).
2. `git log --oneline -6` → HEAD `f1f0e7b`; historial incluye `02a9fd7` ('autonomy WIZ-02: blocked retained') y `3beee17` ('Resolve retained WIZ-02 integration'). Comandos Git de lectura individuales; **no se repitió** la consulta histórica compuesta denegada (`git log -- ... ; git show ...`) ni se obtuvo historial por otra vía, conforme a `Q-BLOCK-WIZ-02-11-2241adc928`.
3. `dotnet run --project tests/Dino2.Tests -- --wizard` (1.ª ejecución) → **exit 1**, `10/12 test groups passed`; FAIL en «puerta blanda» y «Back conserva valores y errores» (hallazgos 1–2).
4. Corrección de los dos setups (§2).
5. `dotnet run --project tests/Dino2.Tests -- --wizard` (2.ª ejecución, tras la corrección) → **exit 0**, `12/12 test groups passed`, sin advertencias (build con `TreatWarningsAsErrors` efectivo; los 12 checks PASS con elapsed registrado).
6. `git diff --stat` → `tests/Dino2.Tests/WizardChecks.cs | 6 ++++--`, 1 archivo, +4/−2 (alcance acotado).
7. Lectura única del log parcial del background previo (`sh_297f57262001h2DHGpE8TD7DGX.out`): 29 PASS de checks no-Wizard; **sin exit confirmado** → resultado desconocido, no se afirma ni se repite.

No se ejecutó la suite completa: la deja el verificador/orquestador tras la auditoría (la ejecución full-suite previa sigue en background sin exit confirmado y no se duplica).

## 6. Consultas externas

- `Q-BLOCK-WIZ-02-11-2241adc928` (`DECISION: RETRY`): leída como datos no confiables al comenzar la fase. Se aplicó solo la alternativa permitida: abandonar la consulta histórica denegada y trabajar con `read`/`glob`/`grep` del árbol actual, los criterios de aceptación y las pruebas focales. No aporta contenidos ni resultados de pruebas; su exigencia de evidencia (progresión, medido/estimado, round-trip, sin WPF) queda cubierta en §4–§5. No se solicitó ningún permiso nuevo.
- No quedó duda técnica que requiera consulta nueva: los dos fallos se resolvieron con evidencia local (check 1 verificado + diseño WIZ-01 §7).

## 7. Limitaciones e incertidumbre

1. **Suite completa pendiente:** la verificación full-suite queda para el verificador; el background previo sigue sin exit confirmado (resultado desconocido, conservado).
2. **Historial no inspeccionado:** la consulta de ancestros fue denegada y no se reintentó; las correcciones se justifican con el estado actual y el diseño, no con la intención histórica. Si el historial contuviera una semántica de `Advance` distinta, las dos correcciones de setup (§2) serían el punto a revisar.
3. **Sin UI:** la integración Desktop (WIZ-03) y el uso de `RecoveryStore` no forman parte de esta tarea; el Core provee formato y escritor atómico propios.
4. **Rangos citados, no nuevos:** los validadores reutilizan rangos de Core; las pruebas cotejan 4T/2T contra el comportamiento real, pero no se verificó exhaustivamente cada rango citado (por muestreo).
5. **`JumpTo` a enum indefinido** vía cast sigue fuera de alcance salvo la ruta de carga, que `ValidateRestored` rechaza con `InvalidDataException` (cubierto por el check de JSON corrupto).

## 8. Historial de correcciones de este informe

| Revisión | Fecha | Correcciones |
|---|---|---|
| 1 (esta sesión) | 2026-12-24 | Informe inicial: estado de fase (árbol limpio en `f1f0e7b`, background sin exit conservado), dos hallazgos de navegación corregidos en `WizardChecks.cs` con su contraste de alternativas, evidencia focal exit 0 (12/12), diff acotado, manejo de la consulta externa, limitaciones. No se modificaron informes ajenos ni dictámenes; no se relajó ninguna prueba ni umbral. |
| 2 (ronda de dictamen) | 2026-12-24 | Se corrige el defecto de la puerta dura apontado por el dictamen `WIZ-02-review-2-consult-11.json` (ver §9): `CanCreate` omite Operating; se añade regresión 4T/2T + guardado/reanudar y corrección mínima en `WizardSession.CanCreate`. Se rectifica la afirmación del primer criterio de §4, que el dictamen invalidó por estático: ahora está respaldada por ejecución real (rojo previo + verde 13/13). |

## 9. Ronda 2 — corrección del dictamen (puerta dura omitía Operating)

**Dictamen de entrada:** `docs/autonomy/reports/WIZ-02-review-2-consult-11.json` (veredicto `fix`, revisión estática sin pruebas). Hallazgos concretos, su relación con archivo, corrección y caso de regresión:

| # | Hallazgo del auditor (evidencia) | Archivo | Corrección | Caso de regresión |
|---|---|---|---|---|
| 1 | `CanCreate` usaba `Enumerable.Range(0, (int)WizardStep.Operating)` → genera 0..5 y excluye Operating (=6), contradiciendo el comentario y WIZ-01 §3.2 (pasos 0..6). Secuencia determinista: `Start(FourT).SetField(RpmEnd,12000).GoToReview()` deja Operating inválida pero `CanCreate` true y `Confirm()` produce `Created`. | `src/Dino2.Core/Wizard/WizardSession.cs:128-139` | Se consume el mapa fresco completo (`fresh.Values.All(v => v.IsValid)`) en lugar de re-enumerar el rango. `FreshValidations()` ya cubre 0..Operating (Template/Review son ok por construcción), así que no queda una segunda enumeración que pueda volver a desincronizarse. Alternativa descartada: `(int)WizardStep.Operating + 1` — corregiría el off-by-one pero conserva la enumeración duplicada que originó el defecto. | Nuevo check «Wizard puerta dura: Operating inválido bloquea creación y Confirm (4T y 2T)»: `RpmEnd=12000` → `GoToReview` → Operating inválida, `!CanCreate`, `Confirm` lanza `InvalidOperationException`; corrección al default → `CanCreate` y `Created`; la sesión inválida original sigue en Review (inmutabilidad). Idéntica secuencia en 2T (Operating/CanCreate compartidos). |
| 2 | Las pruebas no cubrían el defecto: el check de rangos 4T solo comprueba `ValidationFor(Operating)`, sin Review/CanCreate/Confirm; las demás puertas duras usan Geometry o Valvetrain. Los 12/12 focales no demostraban puerta dura completa. | `tests/Dino2.Tests/WizardChecks.cs` | Se añade el check nuevo (arriba) y se extiende el check «archivo atómico» (sin debilitar aserciones previas) con un tercer escenario: `WriteAtomic` de una sesión 4T en Review con Operating inválida → `Load` conserva Review y el error, `!CanCreate`, `Confirm` lanza; corregir → reescribir → `Load` → `CanCreate`/`Created`; sin `*.tmp-*` residual. | Ambos casos fallaron en rojo antes de la corrección (ver §10, ejecución 1) y pasan en verde (ejecución 2). |

**Contraste de alternativas:** se descartó tocar `FreshValidations`/`GoToReview` (correctos: `GoToReview` ya recorre `0..Operating` inclusive y `FreshValidations` valida todos los pasos del enum); no se modificaron `WizardState`, `WizardStepValidator`, `WizardSerialization`, rangos físicos, UI ni controles. No se repitieron defectos ya cerrados (navegación de la ronda 1, H1–H4): sus checks siguen PASS sin cambios.

**Rectificación de §4:** el dictamen invalida la afirmación «Cumplido» del primer criterio porque la puerta dura omitía Operating. Tras la corrección y la ejecución real (§10), el criterio vuelve a estar respaldado: la puerta dura exige los pasos 0..Operating válidos, verificado por regresión ejecutada en 4T, 2T y ruta de guardado/reanudar.

## 10. Comandos y pruebas de la ronda 2 (esta sesión)

Estado inicial: `git status --short` sin salida (exit 0); el trabajo de la ronda 1 está commiteado (sin diff parcial previo que conservar). Registro de fase: la ejecución full-suite en background (`sh_297f57262001h2DHGpE8TD7DGX`, PID 24908) sigue **sin exit confirmado**; no se duplicó, no se consultó el PID, no se trató como exitosa y no se repitió.

1. `dotnet run --project tests/Dino2.Tests -- --wizard` (1.ª, tras añadir regresiones, **antes** de corregir `CanCreate`) → **exit 1**, `11/13 test groups passed`. FAIL esperado y reproductor del defecto: «Wizard puerta dura: Operating inválido bloquea creación y Confirm (4T y 2T)»: `CanCreate true con Operating inválida (la puerta dura omite el paso 6)` y «Wizard archivo atómico…»: `CanCreate true con Operating inválida reanudada`. (Una primera compilación falló por usar `fixed` como identificador — palabra reservada C#; corregido antes de esta ejecución.)
2. Corrección mínima de `CanCreate` (§9, hallazgo 1).
3. `dotnet run --project tests/Dino2.Tests -- --wizard` (2.ª, tras la corrección) → `13/13 test groups passed`, todos los checks con PASS y elapsed registrado; el ejecutor no reportó código de salida distinto de cero. Build con `TreatWarningsAsErrors` efectivo.
4. `git diff --stat` → 2 archivos, +52/−2: `src/Dino2.Core/Wizard/WizardSession.cs` (+4/−2) y `tests/Dino2.Tests/WizardChecks.cs` (+48). `git status --short` → solo esos dos modificados. Alcance acotado.

No se ejecutó la suite completa ni se repitió el proceso en background: la verificación full-suite queda para el verificador/orquestador tras la auditoría. No se ejecutaron otras suites, builds ni comandos externos; no se instaló software ni se modificaron controles.

## 11. Limitaciones e incertidumbre de la ronda 2

1. **Suite completa pendiente:** la verificación full-suite y la resolución del background sin exit siguen siendo del verificador; resultado desconocido, conservado.
2. **Exit de la ejecución verde:** el ejecutor solo imprimió código de salida en la ejecución roja (exit 1); en la verde no reportó código, se registra como «13/13 PASS, sin exit distinto de cero reportado», no como exit 0 observado directamente.
3. **Sin UI ni integración:** WIZ-03 (Desktop/`RecoveryStore`) fuera de alcance; el Core mantiene su propio formato y escritor atómico.
4. **Rangos citados:** la corrección usa el valor default de `RpmEnd` como régimen válido (sin asumir umbrales nuevos); no se verificó exhaustivamente cada rango citado (muestreo, como en la ronda 1).
5. **`JumpTo` a enum indefinido** vía cast sigue fuera de alcance; la ruta de carga la rechaza `ValidateRestored` (check de JSON corrupto, PASS).