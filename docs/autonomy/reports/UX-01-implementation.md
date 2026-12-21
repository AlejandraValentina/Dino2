# UX-01 — Auditoría UX: errores, unidades, escalado y rendimiento

Tarea: auditoría estática de `src/Dino2.Desktop` con lista de duplicaciones/complejidad y referencias a componentes. Fecha: 2026-12-21. Sin cambios de código en esta fase: la aceptación de UX-01 es el informe; las correcciones quedan propuestas y pendientes de evidencia dinámica.

## Contexto y estado previo

- No existían informes UX-01 ni dictámenes de auditoría previos (`glob docs/autonomy/reports/*` sin archivos UX-01; `docs/autonomy/reports/UX-01-research.md` no existe). No hay hallazgos de auditor anterior que corregir.
- `git status --short` y `git diff --stat`: árbol limpio (exit 0). Sin trabajo parcial que reutilizar.
- Consulta externa `Q-BLOCK-UX-01-4-82262f0366` (DECISION: RETRY): tratada como datos. Su ruta (glob/read/grep en `src/Dino2.Desktop`, sin shell de enumeración, organizar por criterios de aceptación, separar estático de dinámico) es coherente con los permisos vigentes y con lo verificado en el código; se aplicó. No se requirió ningún permiso nuevo.
- Registro de fase `.git/dino2-autonomy/UX-01-implement-phase-memory.json`: solo lecturas previas, `tests: []`. Política operativa: hay un diagnóstico en curso; no se lanzaron pruebas ni se consultó PID. Las suites obligatorias quedan al verificador.

## Hallazgos por área (estáticos verificados en código)

### 1. Errores accionables

Hecho:
- `FieldValidation.cs:14-23`: propiedades adjuntas `IsInvalid`/`Message`. `:29-53`: tres criterios de parseo (`Invariant`, `Flexible` delegando en `TwoStrokeWindow.Parse`, `CurrentOrInvariant`), con mensajes `NotANumber`/`NotAnInteger` (`:25-26`).
- `FieldValidation.cs:59-70` `Attach`: revalida en `TextChanged`/`IsEnabledChanged`; los campos deshabilitados nunca se marcan (decisión documentada en `:55-58`).
- `Styles.xaml:137-143`: el `TextBox` inválido cambia borde/fondo y expone `Message` como `ToolTip`. No hay `ErrorTemplate` ni texto de error inline en ese estilo.
- Recuperación accionable existe en 4T: `FourStrokeWindow.xaml.cs:523-529` `InputProblem_Click` salta a la pestaña y enfoca el campo inválido; `:1140-1144` resumen de validación con acción de foco; `MultiTwoStrokeWindow.xaml:55` botón "Problema de entrada que impide simular". `FieldValidation.Invalid` (`:73-75`) recorre el árbol lógico.
- Uso de `FieldValidation.Attach` en 7 puntos: `MainWindow.xaml.cs:43`, `FourStrokeWindow.xaml.cs:217`, `MultiTwoStrokeWindow.xaml.cs:188,197`, `MulticylinderWindow.xaml.cs:169`, `TwoStrokeEditor.cs:134`, `CalibrationWindow.xaml.cs:32`.

Hipótesis (pendiente de prueba dinámica):
- H1: error solo en `ToolTip` puede no ser visible/audible sin ratón (lectores de pantalla, foco por teclado). No hay evidencia de `AutomationProperties` enlazado al mensaje de error en los campos validados.

### 2. Unidades SI y alternativas

Hecho:
- `ParameterUnits.cs:10-23`: convierte `[mm]→in`, `[kPa]→bar/psi`, `[K]→°C` (excluye claves `*WallT`, `:21`). Persistencia SI nativa; solo presentación.
- `DisplayPreferences.cs:45-59` `PlotUnits`: potencia `kW/W→HP` siempre (`:47`); presión/temperatura/par solo con `shared=true` y coincidencia textual: presión usa `Contains("[bar")` (`:50`), temperatura y par usan `EndsWith` (`:53,55`). Asimetría de criterio de coincidencia.
- `DisplayPreferences.cs:80-85`: factores de potencia consistentes (`WattsPerHp`, `Factor`); `AttachPowerGrid` (`:91-120`) conserva el binding original (`ColumnSource`, `:88`) para evitar conversión acumulada; round-trip cubierto por la prueba existente `--display-units` (`DisplayUnitsSmoke.cs:62-63`).
- Duplicación de factores de presión: `FourStrokeWindow.xaml.cs:892-895` `DisplayPressure` (1e5/1000/6894.757293168) frente a `ParameterUnits` (`:18-19`) y `DisplayPreferences.PlotUnits` (`:52`). Los valores numéricos coinciden, pero son tres rutas independientes.
- `DesktopLayout.FormatGrid` (`:73-87`): cuarto mapa de unidades por sufijo de propiedad (`W/kW/Nm/K/mg/bar/J/pct`).

Hipótesis:
- H4: captions con la unidad no al final (p. ej. `[K]` interno) o sin sufijo exacto pueden saltarse la conversión por coincidencia textual (`EndsWith` en `:53,55`). Pendiente de caso de prueba.

### 3. Gráficas de comparación

Hecho:
- `ScientificPlot.cs`: `PlotLine` multi-serie (`:13`), zoom con clamp 1/100..full (`:163-169`), teclado `+/-/flechas/Home/Esc` (`:216-232`), rectángulo de foco cuando tiene foco de teclado (`:347-348`), peer de automatización con texto de ayuda (`:72-79`), caché de `Geometry` por área/vista (`:312-316`), marcadores suprimidos si hay >100 puntos (`:323`), leyenda limitada a 3 filas (`:160`) y `DrawLegend` solo dibuja `min(lines.Count, LegendRows*columns)` (`:379`): con muchas series el resto no se dibuja ni se indica.
- Comparación A/B: `FourStrokeWindow.xaml.cs:904-921` `RenderTrace`/`CompareTrace` (`:909-913`) dibuja "A" discontinua + "Actual"; botón "Conservar como A" (`FourStrokeWindow.xaml:28`).
- Exportación PNG/CSV con errores visibles (`ScientificPlot.cs:439-454`).

### 4. Navegación y teclado

Hecho:
- `DesktopLayout.Shortcut` (`:34-41`): atajo equivale a clic solo con botón habilitado (`CanExecute = target.IsEnabled`). Registrado en MainWindow, FourStroke, TwoStroke, MultiTwoStroke, Multicylinder, Calibration (F5, Ctrl+O/S/Shift+S/E, Esc).
- `Styles.xaml:212-239` `ScrollableSideTabs`: `KeyboardNavigation.TabNavigation="Local"` en pestañas laterales y contenido.
- `AutomationProperties` extendido (40+ usos: `ParameterControl.cs:54,75`, `CampaignWizard.cs:31`, `MultiTwoStrokeWindow.xaml.cs:185,232`, XAML de CycleExplorer/DuctPressureView/GeneralizedMulticylinder, `Styles.xaml:301`).
- `ScientificPlot` es `Focusable` (`:59`) y se enfoca al hacer clic (`:192`).

### 5. Resolución y escalado

Hecho:
- `DesktopLayout.Fit` (`:13-19`): limita al área de trabajo con `Math.Max(MinWidth/MinHeight, …)`. Si el área de trabajo es menor que el mínimo, la ventana conserva el mínimo y puede desbordar (H2; lógica estática, sin medición).
- Mínimos por ventana: MainWindow/FourStroke/TwoStroke 810×520, MultiTwoStroke 820×520, Multicylinder 805×540, GeneralizedMulticylinder 980×620, Shell 960×540, Calibration 760×480, Settings 440×310. Columnas laterales ≈330+380 (`FourStrokeWindow.xaml:103`), 230-290+380 en 2T/multicilíndricas.
- Evidencia de layout compacto ya capturada: `Program.cs:202-204` (`--capture-4t`) fija 810×520 y captura `4t-compact.png`.
- Corrección (auditoría UX-01 review 1, hallazgo 3): sí existen renders a 144 dpi (=150 %) vía `RenderTargetBitmap` con parámetro `dpi`: `FourStrokeSmoke.cs:107,136-143`, `CycleVisualizationSmoke.cs:127,168,238`, `UxPhase1Smoke.cs:94`, `ShellSmoke.cs:148-155`, `ProductReleaseSmoke.cs:91`, `FourStrokeReferenceSmoke.cs:97-98`, `UxPhase0Smoke.cs:61`. Esos renders son bitmap con dpi simulado, **no** escalado DPI real del sistema. La afirmación correcta queda acotada a: no hay prueba de escalado DPI real del sistema (125/150 %) ni de área de trabajo menor que `MinWidth/MinHeight` (H2 sigue sin comprobación).
- Sin `VirtualizingStackPanel` explícito (grep sin coincidencias); los `DataGrid` de MahApps virtualizan por defecto, pero las listas laterales (`ScrollableSideTabs`, `Dino2.NavList`) usan `StackPanel`/`ItemsPresenter` sin virtualización explícita.

### 6. Rendimiento

Hipótesis (sin métricas; no se declara nada comprobado):
- H3: `OnMouseMove` (`ScientificPlot.cs:234-252`) ejecuta `Nearest` O(n) por línea en cada movimiento (`:258-271`); `RefreshUnits` (`:83-88`) recrea todos los arrays al cambiar unidades. Con curvas muy densas puede costar. Pendiente de medición (T5).
- `BuildPath` reconstruye `StreamGeometry` solo cuando cambia área/vista/líneas (`:312-316`): mitigación ya presente.

## Lista de duplicaciones/complejidad a reducir

1. **Parsers ad hoc fuera de `FieldValidation`** (prioridad alta; riesgo de criterios divergentes): `MainWindow.xaml.cs:86`, `TwoStrokeWindow.xaml.cs:276-278`, `GeneralizedMulticylinderWindow.xaml.cs:668-669`, `SuperchargingEditor.cs:297-298`, `MulticylinderWindow.xaml.cs:209-210`, `StudyPanel.xaml.cs:478`, `CampaignWizard.cs:98-100`, `DesignToolsWindow.cs:51`, `CalibrationWindow.xaml.cs:32,254`. Corrección propuesta: unificar en `FieldValidation` un `TryParseNumber(text, integer, out value)` que preserve mensajes e idioma actuales y migrar solo los citados. Regresión: matriz de casos (vacío, `1,5`, `1.500,5`, `NaN`, infinito, exponente, entero fuera de rango, decimal en campo entero, deshabilitado).
2. **Factores de unidades en 4 rutas** (prioridad media): `ParameterUnits.For`, `DisplayPreferences.PlotUnits`, `FourStrokeWindow.DisplayPressure/DisplayTorque` (`:890-895`), `DesktopLayout.FormatGrid` (`:79`). Corrección propuesta: tocar solo si T1 muestra fuga ida/vuelta o caption no reconocido; mantener exclusión `WallT` y persistencia SI. Regresión: round-trip `mm/in`, `kPa/bar/psi`, `K/°C` con offset, `W/kW/HP`, idempotencia.
3. **Boilerplate de atajos** (prioridad media): ~6 líneas de `DesktopLayout.Shortcut` repetidas en 6 ventanas. Corrección propuesta: helper único que registre el conjunto estándar; bajo riesgo.
4. **Patrón `MessageBox.Show(ex.Message, …)`** (prioridad baja): `CalibrationWindow.xaml.cs:78,86,113,123,143,204,270,324` (lista completada según auditoría; grep `ex.Message` confirma 8 usos con `MessageBoxImage.Error`), `ScientificPlot.cs:453`. Corrección propuesta: helper de error con título/imagen consistentes; no urgente. Regresión: cada flujo de error muestra el mismo título/imagen y conserva el mensaje original.
5. **Leyenda deScientificPlot sin indicador de series ocultas** (`:379`): agregar contador "… +N series" cuando `lines.Count > visible`. Cambio pequeño, sin pérdida de prestaciones.

## Pruebas y comandos ejecutados

- `git status --short` → exit 0, salida vacía (árbol limpio).
- `git diff --stat` → exit 0, salida vacía.
- Lecturas: `read`/`glob`/`grep` sobre `src/Dino2.Desktop`, `tests/Dino2.Desktop.Tests`, `docs/autonomy`. Exit de herramientas de lectura: completadas.
- **No se ejecutaron pruebas**: la política operativa de fase indica un diagnóstico en curso; no se duplicó ni se consultó PID. Pruebas pendientes para el verificador (propuestas focalizadas, no ejecutadas). Cobertura existente verificada antes de reformular (corrección de auditoría, hallazgos 2 y 4):
  - T1 Unidades: `DisplayPreferences.PlotUnits` con `shared=true` ya está cubierto por `Phase2Smoke.cs:65-71` (presión kPa, offset °C −273.15, escala lbf·ft 1.3558179483314) y el round-trip por `--display-units` (`DisplayUnitsSmoke.cs:62-63`). Falta solo: captions límite (unidad no al final, sin sufijo, `Contains("[bar")` vs `EndsWith`) y round-trip directo de `ParameterUnits.For` (grep de `ParameterUnits` en `tests/` sin coincidencias).
  - T2 Parsing/validación: **ampliar** lo existente, no crear desde cero. Ya cubierto: `UiPolishSmoke.cs:42-54` (`GetIsInvalid`/`GetMessage`, `NotANumber`, `NotAnInteger`, campo deshabilitado, recorrido `Invalid`), `UxPhase0Smoke.cs:44` y `UxPhase1Smoke.cs:117` (validación en flujo con botón deshabilitado). Ampliación propuesta: miles (`1.500,5`), `NaN`/infinito, exponente, entero fuera de rango, error en pestaña no visible.
  - T3 Plot: **ampliar** lo existente. Ya cubierto: `UiPolishSmoke.cs:19-26` (`NiceStep`, `Ticks`, `TickLabel`) y `:29-33` (eje Y redondo desde cero). Falta: `Bounds` (grep `ScientificPlot.Bounds` en `tests/` sin coincidencias), vacío, un punto, todo NaN, `x0=x1`, zoom al límite y cambio de unidad con zoom activo.
  - T4 UI WPF: flujo a 800×600 y 150 % DPI, error→foco→campo, plot por teclado; capturas. (`--capture-4t` ya cubre 810×520 sin DPI.)
  - T5 Rendimiento: cronometrar hover/render y conmutación de unidades con la curva más densa; sin métrica H3 queda hipótesis.

## Limitaciones e incertidumbre

- Auditoría estática: comportamiento dinámico, capturas, accesibilidad real (H1), desbordamiento a área de trabajo menor que el mínimo (H2) y rendimiento (H3) quedan **no comprobados**, no aprobados.
- Corrección (auditoría, hallazgo 2): la afirmación anterior "no hay tests unitarios de `FieldValidation`, `ParameterUnits`, `NiceStep/Ticks/Bounds`" era falsa en parte. Cobertura real: `FieldValidation` en `UiPolishSmoke.cs:42-54`, `UxPhase0Smoke.cs:44`, `UxPhase1Smoke.cs:117`; `NiceStep/Ticks/TickLabel` en `UiPolishSmoke.cs:19-26`. Sin test directo: `ParameterUnits.For` y `ScientificPlot.Bounds` (verificado por grep en `tests/`).
- La respuesta externa se verificó contra el código (ruta glob/read/grep aplicable; sin comandos externos); no se concluye ausencia de problemas en dinámico.
- No se modificó código, controles, permisos ni informes ajenos. No hubo push.

## Correcciones de la ronda (auditoría UX-01 review 1)

Dictamen leído: `docs/autonomy/reports/UX-01-review-1-consult-4.json` (verdict `fix`). No hay dictamen `.md` de UX-01; el JSON es la fuente. Hallazgo → archivo → corrección → caso de regresión:

| # | Hallazgo del auditor | Archivo corregido | Corrección aplicada | Caso de regresión |
|---|---|---|---|---|
| 1 | Afirmaciones falsas de cobertura de pruebas (líneas 82 y 90 del informe) | `docs/autonomy/reports/UX-01-implementation.md` | T2/T3 reformulados como "ampliar" cobertura existente; limitación reescrita citando `UiPolishSmoke.cs:19-26,42-54`, `UxPhase0Smoke.cs:44`, `UxPhase1Smoke.cs:117`; `ParameterUnits.For` y `Bounds` declarados sin test directo | Verificación por grep: `ParameterUnits`/`ScientificPlot.Bounds` sin coincidencias en `tests/`; `UiPolishSmoke.cs` leído y contrastado |
| 2 | Afirmación imprecisa sobre DPI 125/150 % (línea 58) | ídem | Se reconocen los renders 144-dpi existentes y se acota a "escalado DPI real del sistema" y área de trabajo menor que el mínimo | Grep de `144` en `tests/` confirma los 8 archivos citados |
| 3 | Premisa desactualizada en T1 (línea 81) | ídem | T1 parte de `Phase2Smoke.cs:65-71` (`shared=true`, factores verificados) y añade solo captions límite y round-trip de `ParameterUnits.For` | Lectura de `Phase2Smoke.cs:61-74` contrasta los factores |
| 4 | Lista de duplicación incompleta del patrón `MessageBox` (línea 72) | ídem | Lista completada: `CalibrationWindow.xaml.cs:78,86,113,123,143,204,270,324` | Grep `ex.Message` en `CalibrationWindow.xaml.cs` → 8 coincidencias (`:360` es texto de estado, excluido) |
| 5 | Higiene: 83 artefactos bajo `--nologo/` | fuera de alcance de edición | Registrado: el orquestador ya los reubicó (commit `64d46e1` "autonomy: retain misrouted desktop test artifacts"; `evidence/stage15b1/desktop-verification/audit-large-project.json` existe). `git status --short` vacío | Glob de `audit-large-project.json` y `git log --oneline -3` |

Sin cambios en `src/` ni `tests/`: no hay regresión de código ni de pruebas.

## Pruebas y comandos de esta corrección

- `git status --short` → exit 0, salida vacía (árbol limpio antes y después de editar el informe).
- `git log --oneline -3` → `64d46e1`, `c5bfda6`, `97feae0`.
- `git show --stat --oneline 64d46e1 -- docs evidence artifacts` → exit 0, salida vacía (no afecta a esas rutas; la reubicación quedó registrada por el orquestador).
- Lecturas/grep: `UiPolishSmoke.cs`, `Phase2Smoke.cs:55-79`, `UxPhase0Smoke.cs:38-49`, `UxPhase1Smoke.cs:88-122`, `CalibrationWindow.xaml.cs` (grep `ex.Message`), grep `ParameterUnits|ScientificPlot.Bounds` en `tests/`, grep `144` en `tests/`, glob de `docs/autonomy/reports/*` y `**/audit-large-project.json`.
- No se ejecutaron pruebas ni build: no hubo cambios de código que los requieran; T1–T5 quedan al verificador.

## Conclusión

Hallazgos estáticos entregados por área con referencias archivo:símbolo/línea; duplicaciones priorizadas; hipótesis dinámicas separadas y marcadas como pendientes. Correcciones propuestas son mínimas y reversibles; su aplicación exige la evidencia T1–T5 en el repo completo.