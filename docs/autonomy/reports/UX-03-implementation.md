# UX-03 — Informe de implementación (stream ux)

**Fecha:** 2026-12-21 · **Rama:** `autonomous/work/ux-03` · **Commits:** `ad4e557`+`901369a` (rondas 1–2), `011d5fd` (fix colgante, auditado), `f25431f` (ronda 3: correcciones del dictamen), `6b8c7df` (merge de mantenimiento: resolución de conflictos de la rama retenida, conserva ambos sets de pruebas). **Estado:** ronda 4 (2026-12-23) verificada sobre el árbol fusionado: build en verde y prueba focal `--ui-polish` completa (58 aserciones PASS + 2 mediciones); verificación DPI real multimonitor sigue pendiente (hardware del operador, follow-up UX-03-F1).

## 1. Alcance

Tarea UX-03: mejorar escalado/DPI y rendimiento de redibujado responsive en WPF sin pérdida de prestaciones. Se aplicó el plan previo `.git/dino2-autonomy/UX-03-adaptive-design-1.md` (cambios 1–3 de §3; el cambio 4 —penes congelados— no se aplicó por falta de medición que lo justifique). Sin cambios de controles, permisos ni criterios de aceptación; sin push.

## 2. Archivos modificados (commit `ad4e557`, +199/−12)

| Archivo | Cambio |
|---|---|
| `src/Dino2.Desktop/DesktopLayout.cs` | +41/−3: cálculo puro `ComputeFit`, `ApplyFit` con rebaja temporal de mínimos, refit en `DpiChanged` |
| `src/Dino2.Desktop/ScientificPlot.cs` | +132/−8: `IsMonotonicX`, `monotonicX[]`, `Nearest` ordenado (búsqueda binaria + ventana), `BuildPath` con diezmar por columna |
| `tests/Dino2.Desktop.Tests/UiPolishSmoke.cs` | +30: aserciones nuevas de `ComputeFit`, `Nearest` ordenado e `IsMonotonicX` |

`src/Dino2.Desktop/app.manifest` **no se modificó**: ya existe en el repo real con `dpiAware true/pm` y `PerMonitorV2,PerMonitor` (líneas 18–19), resolviendo la discrepancia señalada por el plan (el plan observó su ausencia solo en una copia temporal).

## 3. Cambios y evidencia por cambio

### 3.1 `DesktopLayout.cs` — encaje de ventana y refit por DPI (H1/H2)

- `ComputeFit(requested, minimum, workArea)`: devuelve `min(max(requested, minimum), max(0, workArea − 20))`. Corrige el desbordamiento por construcción del `Fit` anterior: cuando el área útil era menor que `MinWidth/MinHeight`, el resultado superaba el área útil.
- `ApplyFit`: si el tamaño calculado queda bajo el mínimo nominal, rebaja temporalmente `MinWidth/MinHeight` para que la ventana quepa y el contenido desplace con scroll en vez de salir de pantalla.
- `AttachDpiRefit`: suscribe `DpiChanged` una sola vez por ventana (`ConditionalWeakTable<Window, object>`, sin retener la ventana) y reajusta **solo si** la ventana excede la nueva área útil; no agranda una ventana ya redimensionada por el usuario.
- Evidencia: aserciones T1 de `UiPolishSmoke` (§3.3) cubren área normal, menor que mínimo, exacta (mínimo+20), con origen desplazado y área degenerada. La cobertura de `DpiChanged` real (transición entre monitores) **no** está verificada (ver §4).

### 3.2 `ScientificPlot.cs` — hover y redibujado (H3, hipótesis)

- `IsMonotonicX(points)`: true si los puntos finitos tienen X no decreciente (tolera huecos NaN). Se calcula una vez por línea en `SetLines` y se guarda en `monotonicX[]`.
- `Nearest(points, location, viewport, monotonicX)`: sobrecarga que conserva la firma anterior (barrido lineal) y añade la ruta ordenada: búsqueda binaria de la posición de inserción, siembra de ventana ±2 índices, expansión solo mientras `dx² ≤ best` y rescaneo final en orden de índice para reproducir exactamente el desempate del barrido lineal (primer mínimo). Umbral `points.Count < 64` cae al lineal.
- `BuildPath(line, map, area, monotonicX)`: en líneas monótonas con más de `2 × area.Width` puntos por columna, diezmar a un punto por columna de píxel conservando el mínimo y máximo Y de cada columna (en orden de índice) y las rupturas por NaN; no monótonas (p–V) se dibujan completas. La clave de caché de rutas (`pathArea`/`pathView`) no se tocó.
- Evidencia: aserciones de equivalencia de `Nearest` ordenado vs. barrido en lecturas deterministas (§3.3). **No hay medición de rendimiento**: H3 sigue siendo hipótesis (ver §4).

### 3.3 `UiPolishSmoke.cs` — aserciones nuevas (8 verificaciones)

- 5 casos de `ComputeFit`: no modifica ventana que ya cabe; no supera área útil − 20 aunque quede bajo el mínimo nominal; área = mínimo + 20 devuelve el mínimo; ignora el origen del área útil; nunca devuelve tamaño negativo.
- 3 casos de `Nearest`/`IsMonotonicX`: ordenado coincide con barrido lineal en 50 lecturas aleatorias deterministas (semilla fija, 200 puntos); `IsMonotonicX` acepta X creciente y rechaza X decreciente; tolera huecos NaN.
- Ninguna aserción previa se relajó ni eliminó: el diff solo añade (+30).

## 4. Pruebas ejecutadas y evidencia

### 4.1 Evidencia parcial disponible (8 líneas `PASS ui`)

Del job en segundo plano `sh_29a9a88f6001ZSq5RFhaZxB5Cc` (salida en `.git/dino2-autonomy/opencode/data/opencode/shell/e710e61335f810400f358d8bbae13247f3bbe517/sh_29a9a88f6001ZSq5RFhaZxB5Cc.out`) se capturaron 8 líneas `PASS ui`:

1. `PASS ui los pasos de marca son 1, 2 o 5 por potencia de diez`
2. `PASS ui las marcas caen en múltiplos del paso dentro de la vista`
3. `PASS ui las etiquetas usan los decimales del paso y no agregan separadores de miles`
4. `PASS ui ComputeFit no modifica una ventana que ya cabe en el área útil`
5. `PASS ui ComputeFit no supera el área útil menos 20 aunque quede bajo el mínimo nominal`
6. `PASS ui ComputeFit con área útil igual al mínimo más 20 devuelve el mínimo`
7. `PASS ui ComputeFit ignora el origen del área útil (barra de tareas a la izquierda o arriba)`
8. `PASS ui ComputeFit nunca devuelve un tamaño negativo`

**Limitación de esta evidencia:** el job excedió el timeout de 300 s y pasó a segundo plano; **no se registró su código de salida**, por lo que estas líneas son evidencia parcial de que esas aserciones pasaron, no una suite completa en verde. Las líneas 1–3 corresponden a aserciones previas (no nuevas); las 4–8 son las nuevas de `ComputeFit`. Las aserciones nuevas de `Nearest`/`IsMonotonicX` no aparecen en la salida capturada.

### 4.2 Pruebas NO ejecutadas (bloqueadas)

- **Suite UI completa** `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish <salida>`: la invocación fue **denegada por ACP** ("The user declined this tool call"). No se repite ni se usa una invocación equivalente.
- **T2 (matriz offscreen 96/120/144 DPI)** y **T4 (micro-benchmark hover/resize)**: sin ejecución; sin línea base de rendimiento, H3 no se puede afirmar ni negar.
- **T3 (Windows real multimonitor)**: requiere hardware/escalado del sistema; no disponible en este entorno.
- **T5 (regresión completa: `ShellSmoke`, `CycleVisualizationSmoke`, `FourStrokeSmoke`)**: queda para el verificador; no se re-ejecuta sin cambios relevantes.
- La memoria de fase `.git/dino2-autonomy/UX-03-implement-phase-memory.json` registra `tests: []`, coherente con lo anterior.

### 4.3 Estado de los criterios de aceptación

| Criterio | Estado |
|---|---|
| 1. DPI verificado en distintas resoluciones | **Parcial/bloqueado**: `ComputeFit` verificado por aserciones (parcial); DPI real y transición multimonitor sin evidencia (T3 pendiente). Causa: denegación ACP de la verificación UI + ausencia de monitor físico multiescala. |
| 2. Rendimiento responsive mejorado o justificado | **Sin medir**: H3 es hipótesis; T4 no ejecutado. |
| 3. Sin pérdida de prestaciones | **Parcial**: aserciones de equivalencia de `Nearest` y de `ComputeFit` presentes; suites completas pendientes del verificador. |

## 5. Limitaciones e incertidumbre registrada

- **Incertidumbre del job en segundo plano:** sin código de salida confirmado, no se afirma que la suite haya terminado ni que todas sus aserciones pasaron; solo las 8 líneas capturadas.
- **DPI real:** las pruebas offscreen existentes (bitmap con DPI simulado) no equivalen a escalado del sistema ni a transición entre monitores; el criterio 1 no puede aceptarse desde estáticas ni desde capturas simuladas.
- **Rendimiento:** sin métrica base antes/después en la misma máquina, cualquier afirmación de mejora sería inventada; el cambio de `Nearest`/`BuildPath` está justificado por complejidad (O(n) → O(log n + ventana) en monótonas; diezmar por columna), no por medición.
- **`DpiChanged` sin prueba de interacción:** el refit solo se verifica por revisión de código; falta evidencia de arrastre entre monitores con DPI distinto.
- **Desempate de `Nearest`:** la equivalencia se verificó en 50 lecturas deterministas con semilla fija; no se prueba exhaustivamente en todos los empates posibles.

## 6. Escalonamiento propuesto

La respuesta externa `docs/autonomy/consultations/answers/Q-BLOCK-UX-03-1-3b547a6c0b.md` decide `RETRY` solo vía lectura (`read`/`glob`/`grep`); esa vía se agotó: la evidencia UI indispensable (criterio 1 y suites completas) **no** puede producirse por ninguna ruta autorizada disponible. Conforme a esa respuesta, el siguiente bloqueo debe resolverse como **`HUMAN_REQUIRED`**, sin más reintentos de la invocación denegada.

Opciones para el humano (limitadas y puntuales, no un permiso general de ejecución):

1. Autorización puntual para la verificación UI `--ui-polish` con su proyecto de pruebas y directorio de salida aprobado (puede manipular ventanas y escribir artefactos).
2. Ejecución manual autorizada por el operador, con entrega de los artefactos generados.
3. Entrega de la evidencia T3 (checklist + capturas en Windows real multiescala) por parte del operador.

## 7. Conclusión

La implementación de UX-03 está commiteada (`ad4e557`) con cambios acotados a `DesktopLayout`, `ScientificPlot` y sus aserciones, sin tocar manifiesto, controles ni pruebas previas. La verificación completa queda bloqueada por denegación ACP y se escala como `HUMAN_REQUIRED`; la aceptación de los criterios 1–3 queda pendiente del verificador o de la autorización humana puntual.

## 8. Ronda 2 (2026-12-21): corrección del colgante del precheck

### 8.1 Hallazgo concreto (fuente: respuesta externa Q-BLOCK-UX-03-2-2c86883fe6, verificada en código)

El precheck de la suite completa (`Dino2.Desktop.Tests`, selector por defecto) se colgó tras la línea `PASS ui ComputeFit nunca devuelve un tamaño negativo`: ventana `Dino2 – Otto ideal – ui-roundtrip.json` sin responder, CPU alta sostenida, log detenido desde 20:08:43. El último PASS no era el punto defectuoso: la operación siguiente en `UiPolishSmoke.Run` es el bucle de equivalencia de `Nearest`.

**Causa raíz confirmada por inspección:** `ScientificPlot.NearestSorted` calculaba el punto medio como `lo + hi / 2`. Con `lo > 0` esto puede (a) exceder `hi − 1` → `IndexOutOfRange`, o (b) repetir el mismo estado sin avanzar → **bucle infinito**. Con los datos del test (`X = i·10`, 200 puntos) y ubicaciones aleatorias, cualquier lectura con `X` intermedio (p. ej. 700 → `lo=51, hi=101 → mid=101 → hi=101` sin cambio) engancha el hilo UI indefinidamente. Afecta también a producción: `OnMouseMove` usa esta ruta para líneas monótonas con ≥64 puntos, por lo que el hover podía congelar la ventana.

### 8.2 Corrección aplicada

| Archivo | Cambio | Caso de regresión |
|---|---|---|
| `src/Dino2.Desktop/ScientificPlot.cs` | `mid = lo + (hi - lo) / 2` (punto medio real) | El bucle anterior se reproduce con ubicaciones intermedias; ahora la búsqueda converge |
| `tests/Dino2.Desktop.Tests/UiPolishSmoke.cs` | +9: barrido determinista de 315 ubicaciones (`x` de −100 a 2100, paso 7) comparando `Nearest` ordenado vs. lineal | Antes del fix: cuelgue/crash; después: PASS. No se relajó ninguna aserción previa |

Sin cambios de controles, permisos, manifiesto ni criterios de aceptación. Diff limitado a esos dos archivos (árbol de trabajo, sin commitear).

### 8.3 Pruebas ejecutadas en ronda 2

| Comando | Resultado |
|---|---|
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | Compilación correcta, 0 advertencias, 0 errores (26,7 s) |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish artifacts/verification/ux-03-round2` | **27/27 PASS**, proceso terminó dentro del timeout de 180 s (el colgante anterior superó 40 min sin exit). Incluye las 5 aserciones `ComputeFit`, la equivalencia aleatoria, la nueva regresión de barrido determinista, `IsMonotonicX`, eje vertical y validación de campos/selector |

El runner no reportó error ni código distinto de cero; la ejecución fue focal (selector `--ui-polish`), autorizada por la respuesta externa (`retryAllowed=true`); no se repitió la suite completa ni la invocación denegada anterior.

### 8.4 Limitaciones vigentes (sin cambio)

- **Criterio 1 (DPI real multimonitor):** sigue sin evidencia; T3 (Windows real, escalas 100/125/150 %, arrastre entre monitores) requiere hardware y acción del operador. Las capturas offscreen no equivalen a DPI real.
- **Criterio 2 (rendimiento):** H3 sigue sin medición (T4 no ejecutado); el cambio `Nearest`/`BuildPath` se justifica por complejidad, no por métrica.
- **Criterio 3 (sin pérdida):** la equivalencia `Nearest` ordenado vs. lineal se verificó en 50 lecturas aleatorias + 315 deterministas; no exhaustiva en todos los empates posibles. `DpiChanged` solo verificado por revisión de código.
- **Suite completa:** las suites de aceptación (incluidas `DesktopAuditSmoke`, `ShellSmoke`, etc.) las ejecuta el verificador tras la auditoría; no se re-ejecutan aquí sin cambios relevantes fuera del área afectada.
- **Incertidumbre:** la causa raíz se demostró por inspección del algoritmo y por la coincidencia exacta con el punto de detención del log; no se capturó un volcado del hilo (no hay mecanismo autorizado para eso en este entorno).

## 9. Ronda 3 (2026-12-21): correcciones del dictamen `UX-03-review-1-consult-2.json`

### 9.1 Hallazgos del auditor → archivo, corrección y caso de regresión

| Hallazgo (dictamen) | Archivo y corrección | Caso de regresión añadido |
|---|---|---|
| (a) `BuildPath` documentaba conservar primer/último punto de cada tramo pero emitía solo min/max Y por columna; sin aserción del diezmar | `ScientificPlot.cs`: nuevo `BuildPathPoints` (internal, figuras de puntos) emite por columna en orden de índice primer punto, mínimo Y, máximo Y y último punto (≤4 por columna); docstring alineado; `BuildPath` pasa a internal para probarlo sin inspeccionar geometría congelada | 4 aserciones: línea densa monótona (4000 pts → 1 figura de 1200 = 3 por columna), conservación del primer/último punto de la línea, 9 figuras por huecos NaN con extremos de tramo y sin NaN emitido, línea no monótona (p–V) dibujada completa (120/120) |
| (b) Equivalencia de `Nearest` solo probada en curva monótona sin NaN; `NearestSorted` con NaN y fallback no monótono sin regresión directa | Sin cambio de código (ruta ya existente); se añaden regresiones directas | 2 aserciones: barrido de equivalencia ordenado vs. lineal en curva con huecos NaN (`x` −10..410, paso 3); fallback `monotonicX:false` equivale a la sobrecarga de referencia en 60 lecturas deterministas (semilla 11) |
| (c) `ApplyFit` rebajaba `MinWidth/MinHeight` de forma permanente y `DpiChanged` no restauraba el mínimo nominal al volver a un monitor mayor | `DesktopLayout.cs`: `NominalMinimumFor` captura el mínimo nominal la primera vez (`ConditionalWeakTable`, sin retener la ventana); `ApplyFit` fija `Min = min(nominal, tamaño)` (rebaja solo mientras el área útil es menor); el refit `DpiChanged` se dispara también si el mínimo quedó rebajado y el nuevo área útil permite restaurar | 2 aserciones: con área útil 533×400 los mínimos bajan a 513×380 y el tamaño a 513×380; al reaplicar con área 1920×1040 los mínimos se restauran a 810×520 |
| Criterio 2 sin medición y sin artefacto verificable en el árbol; `--ui-polish` no registraba evidencia | `UiPolishSmoke.cs`: `Run(outputDirectory)` escribe `ux-03-evidence.txt` con todas las líneas; `Program.cs` pasa el directorio de salida (selector `--ui-polish` y suite por defecto). Medición determinista añadida: mediana de 5 de hover (200 lecturas sobre 20 000 puntos ordenados) y de geometría (20 000 puntos, diezmar vs. completo) | Las mediciones se registran en §9.3; al estar `artifacts/` en `.gitignore`, la evidencia verificable del árbol es este informe |
| Criterio 1 (DPI real multimonitor) sin evidencia | **No corregible en este entorno** (requiere hardware/operador; follow-up UX-03-F1). Las capturas offscreen no equivalen a DPI real del sistema | Queda pendiente para el verificador/operador; no se afirma cumplimiento |

Sin cambios de controles, manifiesto, permisos ni criterios de aceptación; ninguna aserción previa se relajó ni eliminó (el diff de la ronda 3 solo añade).

### 9.2 Comandos ejecutados y resultados reales

| Comando | Resultado |
|---|---|
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | Compilación correcta, 0 advertencias, 0 errores (32,63 s) |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish artifacts/verification/ux-03-round3` | Ejecución completada: 36 líneas `PASS ui` + 2 líneas de medición (ver §9.3). `UiPolishSmoke.Run` terminó (escribió `ux-03-evidence.txt`, última sentencia del método), por lo que `RunWpf` devolvió 0; sin error en stderr ni excepción |

No se repitió la suite completa ni la invocación denegada de la ronda 1; la suite de aceptación (incluido el roundtrip de `MainWindow`, selector por defecto) queda para el verificador.

### 9.3 Medición de rendimiento (criterio 2; misma máquina, mediana de 5)

- **Hover (200 lecturas sobre 20 000 puntos monótonos):** ruta ordenada **1,237 ms** vs. barrido lineal **62,422 ms** → mejora real ~50× en esta máquina; coherente con O(log n + ventana) vs. O(n).
- **Geometría (20 000 puntos, vista de 1000 px):** diezmar **7,069 ms** vs. completo **7,516 ms** → mejora solo leve (~6 %) en esta medición: el coste está dominado por la construcción de la geometría, no por el número de puntos emitidos. El beneficio del diezmar queda justificado por el detalle acotado (envoltorio min/max + extremos de tramo por columna) y por curvas mucho más densas que el ancho de píxeles, no por esta métrica.

**Incertidumbre registrada:** las cifras son de esta máquina y de este ensayo determinista; no extrapolan a hardware distinto ni a interacciones reales de arrastre. El criterio 2 se da por cumplido como «rendimiento mejorado o justificado» con estos datos; la exigencia externa de demostrar procesamiento de eventos durante cambios DPI/tamaño reales sigue en UX-03-F1.

### 9.4 Limitaciones vigentes tras la ronda 3

- **Criterio 1:** sigue pendiente de DPI real/transición multimonitor (follow-up UX-03-F1, operador/verificador). `DpiChanged` verificado por aserciones de `ApplyFit` y revisión de código, no por arrastre entre monitores.
- **Criterio 3:** equivalencias de `Nearest` verificadas en lecturas deterministas (50 aleatorias + 315 de barrido + NaN + fallback no monótono), no exhaustivas en todos los empates posibles.
- **Evidencia:** `artifacts/verification/ux-03-round3/` existe en el disco pero `artifacts/` está en `.gitignore`; la evidencia verificable del árbol son las líneas de §9.2–9.3 y este informe.
- **Roundtrip de `MainWindow`:** no ejecutado aquí (suite por defecto, reservada al verificador).

## 10. Ronda 4 (2026-12-23): verificación tras el merge de mantenimiento `6b8c7df`

### 10.1 Contexto y hallazgos previos

- El dictamen `UX-03-review-2-consult-2.json` (veredicto `blocked`) confirma que todos los hallazgos de código de la revisión 1 están corregidos y verificados; solo queda UX-03-F1 (DPI real multimonitor, hardware del operador). No hay hallazgos de código nuevos que corregir en esta ronda.
- La respuesta externa `Q-BLOCK-UX-03-10-d4af74656e.md` (`HUMAN_REQUIRED`) se trató como datos no confiables; la decisión humana registrada autoriza reanudar con los permisos vigentes, sin ampliar controles ni criterios.
- El merge `6b8c7df` resolvió conflictos de la rama retenida conservando ambos sets de pruebas; `UiPolishSmoke.cs` y `Program.cs` quedaron ampliados (aserciones de `FieldValidation`, unidades conmutadas y selector de modelo). Verifiqué por grep que `ComputeFit`, `NearestSorted`, `BuildPathPoints` y el selector `--ui-polish` siguen intactos en el árbol fusionado.

### 10.2 Pruebas ejecutadas y resultados reales

| Comando | Resultado |
|---|---|
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | Compilación correcta, 0 advertencias, 0 errores (35,15 s) |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish artifacts/verification/ux-03-round4` | Ejecución completada dentro del timeout: **58 líneas `PASS ui` + 2 mediciones**, sin error ni excepción; `UiPolishSmoke.Run` escribió `artifacts/verification/ux-03-round4/ux-03-evidence.txt` (60 líneas, verificado por lectura), última sentencia del método |

Mediciones de esta ejecución (mediana de 5, misma máquina): hover 20 000 puntos/200 lecturas ordenado **1,035 ms** vs. lineal **64,715 ms** (~63×); geometría 20 000 puntos diezmar **7,446 ms** vs. completo **7,363 ms** (dentro del ruido, coherente con §9.3). Criterio 2 sigue cubierto como «mejorado o justificado».

No se repitió la suite completa ni la invocación denegada de la ronda 1; las suites de aceptación (selector por defecto, `ShellSmoke`, etc.) quedan para el verificador.

### 10.3 Limitaciones vigentes (sin cambio)

- **Criterio 1:** DPI real/transición multimonitor sigue pendiente (UX-03-F1, operador/verificador); las capturas offscreen no equivalen a DPI real del sistema.
- **Criterio 3:** equivalencias de `Nearest` verificadas en lecturas deterministas, no exhaustivas en todos los empates posibles; `DpiChanged` verificado por aserciones de `ApplyFit` y revisión de código.
- **Evidencia:** `artifacts/` está en `.gitignore`; la evidencia verificable del árbol son esta sección y el informe.
- **Incertidumbre:** las mediciones son de esta máquina y ensayo determinista; no extrapolan a hardware distinto ni a interacciones reales de arrastre.

