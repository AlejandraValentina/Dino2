# UX-03 — Informe de implementación (stream ux)

**Fecha:** 2026-12-21 · **Rama:** `autonomous/work/ux-03` · **Commit:** `ad4e557 "autonomy UX-03: blocked retained"` · **Estado:** implementación commiteada; verificación UI completa **bloqueada** (ver §4).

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

