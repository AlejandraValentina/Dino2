# DEL-02-FU-01 — Informe de investigación

**Rol:** investigador (análisis independiente sobre la copia temporal facilitada).
**Alcance:** prueba de regresión del rechazo de miembros no mapeados (`BurnLaw.EntrainmentTwoZone`) por el editor de opciones físicas de Desktop. Solo prueba; sin cambios de física, editor ni evidencias.
**Estado de ejecución:** en esta copia no se ejecutó ninguna prueba ni compilación (`_hybrid_evidence/manifest.json:47`). Todo lo afirmado procede de lectura estática y está referenciado a archivos de la copia; la confirmación experimental queda en el plan de validación (§5).

---

## 1. Hipótesis verificable

**H1 (principal).** Si se deserializa, a través de `ScientificOptionsWindow.Read<T>` (`src/Dino2.Desktop/ScientificOptionsWindow.cs:98`), un JSON que es válido para `TwoStrokeScientificOptions` / `FourStrokeScientificOptions` salvo por un miembro adicional `"burnLaw": "EntrainmentTwoZone"`, la deserialización lanza `JsonException` causada por `JsonUnmappedMemberHandling.Disallow` (`ScientificOptionsWindow.cs:94`) en **ambos** tipos. El mismo JSON sin ese miembro deserializa sin error.

Predicciones falsables:

- **P1.** `Read<TwoStrokeScientificOptions>(baseline2T + burnLaw)` → `JsonException`; `Read<TwoStrokeScientificOptions>(baseline2T)` → éxito.
- **P2.** Ídem para `FourStrokeScientificOptions`.
- **P3 (sensibilidad).** Si en el futuro se añade una propiedad `BurnLaw` a uno de los records, o `Disallow` pasa a `Skip`, el aserto correspondiente deja de lanzar y la prueba falla (deriva detectada, no silenciosa).
- **P4.** El mensaje de la excepción identifica al miembro no mapeado (`burnLaw`); esto distingue el rechazo por `Disallow` de cualquier otro `JsonException`.

**H2 (alternativa descartada): replicar un `JsonSerializerOptions` con `Disallow` en el propio test.** Refutada como diseño: probaría una copia local de las opciones, no el editor real; si mañana cambiara el `Json` privado del editor (`ScientificOptionsWindow.cs:89-96`) la prueba seguiría verde. Debe llamarse a `Read<T>` real.

**H3 (alternativa descartada): probar vía la ventana `Edit` (UI).** Innecesario y frágil: `Edit` abre un diálogo modal (`ScientificOptionsWindow.cs:148`) y su botón «Aplicar» deserializa precisamente con `Read<TOptions>(input.Text)` (`ScientificOptionsWindow.cs:134`), capturando `JsonException` (`:143-146`). `Read<T>` es la ruta exacta de producción sin automatizar WPF.

**H4 (incertidumbre abierta): basta un payload mínimo `{"burnLaw":"EntrainmentTwoZone"}`.** No garantizado: el editor usa `RespectRequiredConstructorParameters = true` (`ScientificOptionsWindow.cs:93`) y ambos records tienen parámetros de constructor (`:13-15` y `:63-64`). Un payload sin esos miembros podría lanzar `JsonException` por miembro requerido ausente —un falso positivo que también «pasaría» un test que solo afirma el tipo de excepción—. Por eso el diseño (§4) exige baseline válido + control positivo sin el miembro extra: así, la única diferencia causal es el miembro no mapeado.

## 2. Evidencia en esta copia

| Afirmación | Referencia comprobable |
|---|---|
| Las opciones editables 2T no incluyen `BurnLaw` ni entrainment (sí `Wiebe`, `:23`) | `src/Dino2.Desktop/ScientificOptionsWindow.cs:13-30` |
| Las opciones editables 4T solo exponen oxidación parcial y secciones de ductos | `ScientificOptionsWindow.cs:63-64` |
| El `Json` del editor rechaza miembros no mapeados | `ScientificOptionsWindow.cs:94` (`UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow`), dentro de `:89-96` |
| `Read<T>` es la entrada de deserialización usada al aplicar | `ScientificOptionsWindow.cs:98` y `:134` |
| El enum existe en Core (4T termoquímico), pero no está expuesto en el editor Desktop | `src/Dino2.Core/Thermochemistry/ModelOptions.cs:5` (enum), `:18` (`ThermochemicalOptions(BurnLaw BurnLaw, …)`), `:32` (`UsesEntrainment`) |
| «Entrainment no activable desde Desktop» en la documentación de uso | `docs/manual-desktop.md:17` |
| Sin selector ni editor de entrainment en Desktop (1.7) | `evidence/dino2-1.7-entrainment/DESKTOP.md:3` |
| Desktop/persistencia **BLOQUEADO** (E13); condición: modelo de motor acoplado aceptado y trazas de solver | `evidence/dino2-1.7-entrainment/MATRIZ-LIMITACIONES.csv:14` |
| La limitación ya está registrada y la verificación fue solo por lectura | `docs/autonomy/reports/DEL-02-implementation.md:91` y `:110` (§8) |
| DEL-02 dejó el seguimiento creado expresamente como FU-01 | `docs/autonomy/reports/DEL-02-review-2-consult-1.json:20-23` |
| La suite Desktop ya consume internos del editor ( `From` en tests) | `tests/Dino2.Desktop.Tests/ProductReleaseSmoke.cs:48`; `tests/Dino2.Desktop.Tests/Phase2Smoke.cs:22` |
| Acceso formal a internos desde la suite | `src/Dino2.Desktop/Dino2.Desktop.csproj:11` (`InternalsVisibleTo Include="Dino2.Desktop.Tests"`) |
| Ruta 4T real del editor (single y multicilindro) | `src/Dino2.Desktop/FourStrokeWindow.xaml.cs:1055`; `src/Dino2.Desktop/MulticylinderWindow.xaml.cs:315` |
| Ruta 2T real del editor | `src/Dino2.Desktop/TwoStrokeWindow.xaml.cs:378`; `src/Dino2.Desktop/MultiTwoStrokeWindow.xaml.cs:475` |
| La ejecución por defecto de la suite termina en la secuencia de smokes `:140-148` y `exit = 0` | `tests/Dino2.Desktop.Tests/Program.cs:140-150` |
| No relajar pruebas existentes (método de la misión) | `docs/autonomy/MISSION.md:20` |

**Observaciones de contraste:**

- `TwoStrokeScientificOptions`/`FourStrokeScientificOptions` son `internal` (`ScientificOptionsWindow.cs:13,63`) y `Read<T>` es `internal static` (`:98`): accesibles desde `Dino2.Desktop.Tests` por el `InternalsVisibleTo` citado. No se requiere reflexión ni duplicar opciones.
- `Json` es `private` (`ScientificOptionsWindow.cs:89`): el test no puede (ni debe) reconstruirlo; debe usar `Read<T>`.
- Las opciones por defecto son Web (`JsonSerializerDefaults.Web`, `:89`): la serialización de la ventana escribe nombres en camelCase (`:124`), y `JsonStringEnumConverter` (`:95`) escribiría un hipotético enum como string. Por eso el payload de prueba natural es `"burnLaw": "EntrainmentTwoZone"`. Además, la coincidencia de nombres en modo Web es insensible a mayúsculas, así que el rechazo no depende de la capitalización.
- No existe informe parcial previo de DEL-02-FU-01 en la copia (solo los de DEL-02: implementación y reviews; `glob docs/autonomy/reports/DEL-02*`).

## 3. Riesgo que se evita (motivo de la tarea)

Hoy la garantía «entrainment no activable desde Desktop» descansa en lectura de código (`DEL-02-implementation.md:110`). Si alguien añade `BurnLaw` a uno de los records del editor o relaja `Disallow` sin actualizar `docs/manual-desktop.md:17`, `DESKTOP.md:3` ni E13 (`MATRIZ-LIMITACIONES.csv:14`), la documentación quedaría falsa en silencio. La prueba convierte esa garantía documental en un aserto ejecutable: cualquier exposición futura sin actualización documental rompe la suite, que es exactamente el comportamiento deseado.

La prueba **no** valida la física de entrainment ni su dominio en el solver: solo fija el rechazo en la frontera Desktop. E13 permanece BLOQUEADO por sus propios criterios (modelo aceptado + trazas reales).

## 4. Diseño concreto recomendado al implementador

1. **Archivo nuevo** `tests/Dino2.Desktop.Tests/ScientificOptionsRejectionSmoke.cs`, clase estática con un `Run()` sin dependencias de ventana (patrón `Check(bool, label)` ya usado en `ProductReleaseSmoke.cs:17-21`).
2. **Por cada tipo** (`TwoStrokeScientificOptions` y `FourStrokeScientificOptions`):
   - **Control positivo:** JSON literal válido con todos los parámetros de constructor presentes —2T: los 8 de `ScientificOptionsWindow.cs:13-15` (referencias a `null`, `researchHighSpeed: false`); 4T: los 3 de `:63-64` a `null`— sin propiedades init-only opcionales. Afirmar que `ScientificOptionsWindow.Read<T>(json)` no lanza y no devuelve `null` (un `null` lanzaría `ArgumentException`, `:99`).
   - **Caso negativo:** el mismo JSON más `"burnLaw": "EntrainmentTwoZone"`. Afirmar `JsonException`. Recomendado además: afirmar que el mensaje contiene `burnLaw` (P4) **capturando el mensaje real en la primera ejecución** y fijando la subcadena efectivamente observada; no debe darse por bueno ningún texto de framework no verificado. Si el wording difiriera, el control positivo ya aísla la causa y basta el tipo de excepción.
   - Un helper genérico `ExpectRejection<T>(string baseline)` evita duplicar la lógica entre 2T y 4T.
3. **Enganche en la ruta por defecto:** una línea en la secuencia de `tests/Dino2.Desktop.Tests/Program.cs:140-148` (p. ej. junto a `UiPolishSmoke.Run()`). **No** basta un selector nuevo tipo `--xxx` (`Program.cs:17-48`): el verificador ejecuta la suite sin argumentos y esa ruta no se ejercitaría; `ProductReleaseSmoke` solo corre con `--product-1.0` (`Program.cs:17`) y no debe usarse como anfitrión único.
4. **Diff esperado:** 1 archivo nuevo de test + 1 línea en `Program.cs` (+ informe de implementación). Sin tocar `ScientificOptionsWindow.cs`, `ModelOptions.cs`, documentación ni evidencias; ninguna prueba existente se relaja.

## 5. Plan de validación (para implementador/verificador; no ejecutado aquí)

1. `dotnet build tests/Dino2.Desktop.Tests -c Release` → **0 advertencias / 0 errores** (criterio 3). Registrar la salida en el informe de implementación.
2. `dotnet run --project tests/Dino2.Desktop.Tests -c Release` → nuevas líneas `PASS …` de rechazo (2T y 4T) y `Desktop smoke checks passed` (`Program.cs:149`), exit 0.
3. **Comprobación de sensibilidad (opcional pero decisiva, con reversión):** mutar temporalmente *una* cosa en una copia —p. ej. `Disallow` → `Skip` en `ScientificOptionsWindow.cs:94`, o añadir una propiedad `BurnLaw` a un solo record— y confirmar que el aserto correspondiente pasa a rojo; revertir y verificar con el diff que solo quedan el test y su enganche. Esto demuestra P3 sin dejar rastro.
4. Si el baseline literal fallara por semántica de parámetros requeridos (H4), ajustar el **payload**, nunca debilitar el aserto; registrar el mensaje real observado.
5. No repetir suites de otras áreas (Reactive, Core, etc.): el cambio queda confinado a `Dino2.Desktop.Tests` y no hay causa concreta para re-ejecutarlas.

## 6. Límites e incertidumbre

- **Sin ejecución en esta copia** (manifiesto :47): H1 está fuertemente apoyada estáticamente, pero el tipo exacto de excepción, su mensaje y el orden de detección frente a `RespectRequiredConstructorParameters` (`:93`) quedan **pendientes de confirmación empírica** en el paso 5.1–5.2. No se afirma ningún PASS.
- No se consultaron los logs de `.git/dino2-autonomy/`: la propia copia declara que no existen `.git` (`_hybrid_evidence/manifest.json:47`); se han reutilizado en su lugar los informes DEL-02 y sus reviews presentes en la copia.
- Lecturas parciales por presupuesto: `FourStrokeWindow.xaml.cs:1055` y `Phase2Smoke.cs:22` se conocen por grep (línea exacta), no por lectura completa; el `.csproj` de la suite de tests no se leyó (la evidencia de acceso a internos procede del `InternalsVisibleTo` del proyecto Desktop y del uso real en tests).
- El archivo restringido `evidence/dino2-1.5-supercharging/proyectos/supercharging-v8-roots.d4m` (`manifest.json:37-41`) no es pertinente para esta tarea; su ausencia no afecta a ninguna conclusión.
- **Bibliografía:** no se requiere literatura externa para una regresión de configuración/serialización; no se han consultado fuentes web (sin acceso) y no se cita ninguna referencia que no conste en la copia. La semántica de `System.Text.Json` se trata como comportamiento de framework a confirmar en tiempo de ejecución (paso 5), no como cita.

## 7. Conclusión

**Proceder con la implementación tal como está acotada en la tarea**, siguiendo el diseño de §4: test nuevo en la suite Desktop, enganchado a la ruta por defecto, que ejercita `ScientificOptionsWindow.Read<T>` real con control positivo y caso negativo para 2T y 4T. La aceptación (rechazo con `JsonException` por `Disallow`, sin relajar pruebas ni tocar el editor, compilación limpia y suite en verde) queda por verificar con los comandos de §5. Hasta esa ejecución, el estado honesto es **PENDIENTE de verificación**, no aprobado.
