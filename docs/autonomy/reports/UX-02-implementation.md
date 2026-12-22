# UX-02 — Informe de implementación (ronda de corrección/verificación)

Tarea: "Errores accionables y unidades alternativas" (stream ux). Objetivo: errores accionables (qué corregir y dónde) y unidades SI con alternativas conmutables, reduciendo duplicación sin perder prestaciones.

Estado de esta ronda: **sin cambios de código nuevos**. La implementación quedó commiteada en rondas previas; el bloqueo anterior era solo la ejecución de la prueba `--ui-polish` con una ruta TEMP externa rechazada por ACP. Esta ronda aplicó la alternativa permitida de la consulta externa y verificó con pruebas focales reales.

## Hallazgos del auditor anterior

No existe dictamen de auditoría de UX-02: no hay `UX-02-review*` en `docs/autonomy/reports/` ni registros `UX-02-review*` en `.git/dino2-autonomy/`. Tampoco existe `docs/autonomy/reports/UX-02-research.md`. No hay, por tanto, hallazgos concretos que corregir ni defectos previos cerrados que repetir. La verificación de esta ronda cubre los criterios de aceptación y casos negativos directamente.

## Rondas previas (commits conservados)

- `7d5045a` — implementación principal: `FieldValidation` (etiqueta inline + ayuda accesible + criterios de parseo compartidos), `ParameterUnits`/`UnitFactors` (factores históricos exactos), `DisplayPreferences` (magnitudes de gráficos), `EngineeringReport`, ventanas 4T/Otto/2T/multicilindro/sobrealimentación/calibración, pruebas `DisplayUnitsSmoke`, `UiPolishSmoke`, `UxPhase1Smoke`.
- `b587744`, `c9f4f2d`, `7a99d74` — retenciones de bloqueo con ajustes menores en validación de campos y `UiPolishSmoke` (borrador Otto movido al directorio bin, no TEMP).
- Bloqueo: `dotnet run ... -- --ui-polish C:\Users\...\Temp\opencode\ux02-ui-polish` rechazado por ACP (ruta absoluta externa). Consulta `Q-BLOCK-UX-02-5-198151c114` respondida con `DECISION: RETRY`: no repetir la invocación con ruta TEMP; usar `--display-units` (sin directorio de salida) y el verificador oficial para la suite Desktop completa.

## Criterios de aceptación y evidencia

1. **Errores accionables mostrados por campo/flujo** — `FieldValidation.Apply` marca el campo (resaltado), escribe etiqueta inline visible, fija `AutomationProperties.HelpText` y limpia al corregir; campos deshabilitados no se marcan. Cobertura: ventana 4T (`FourStrokeWindow`), flujo Otto (`MainWindow`), flujo de bloqueo de cálculo (`UxPhase1Smoke` T13). Casos negativos verificados: `8o`, `1.500,5`, `NaN`, `Infinity`, decimal en campo entero, entero fuera de rango, campo deshabilitado.
2. **Unidades SI y alternativas conmutables** — datos del proyecto en SI; solo presentación convertida. `SettingsWindow` conmuta potencia (kW/HP), presión (bar/kPa/psi), temperatura (K/°C) y par (N·m/lbf·ft); `DisplayPreferences` persiste y notifica; `ParameterUnits.For` etiqueta y convierte parámetros; `PlotUnits` convierte gráficos compartidos. Casos negativos verificados: temperatura de pared se conserva en K (offset 0), `shared: false` no convierte, round-trip sin acumulación, factores exactos contra literales históricos.
3. **Pruebas de flujo actualizadas** — `UiPolishSmoke` (matriz de parseo, etiqueta inline, ayuda accesible, selector dividido 0–8, flujo Otto), `DisplayUnitsSmoke` (factores, round-trips, gráficos), `UxPhase1Smoke` (etiqueta inline en flujo de bloqueo).

## Archivos modificados por la tarea (commits previos, árbol limpio)

- `src/Dino2.Desktop/FieldValidation.cs`, `ParameterUnits.cs`, `DisplayPreferences.cs`, `EngineeringReport.cs`, `FourStrokeWindow.xaml.cs`, `MainWindow.xaml.cs`, `CalibrationWindow.xaml.cs`, `GeneralizedMulticylinderWindow.xaml.cs`, `MultiTwoStrokeWindow.xaml.cs`, `MulticylinderWindow.xaml.cs`, `SuperchargingEditor.cs`, `TwoStrokeEditor.cs`
- `tests/Dino2.Desktop.Tests/UiPolishSmoke.cs`, `DisplayUnitsSmoke.cs`, `UxPhase1Smoke.cs`

## Pruebas ejecutadas en esta ronda (comandos y resultados reales)

| Comando | Resultado |
|---|---|
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | Exit 0; "Compilación correcta. 0 Advertencia(s), 0 Errores" |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --display-units` | 16 líneas `PASS units ...` y `DISPLAY_UNITS=PASS`; sin excepciones |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish artifacts/ux02-ui-polish-20261221a` | 34 líneas `PASS ui ...` (parseo, etiqueta inline, ayuda accesible, modelos 0–8, flujo Otto); sin excepciones |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ux-phase1 artifacts/ux02-ux-phase1-20261221a` | `PASS phase 1 ...` y `PASS T6 ...`; traza `artifacts/ux02-ux-phase1-20261221a/flujos-verificados.csv` con T5, T11, T10, T12, T9, T13, T6; sin excepciones |

La salida de `--ui-polish` usa una ruta relativa única dentro de `artifacts/` (gitignore, carpeta estándar del proyecto), conforme a la respuesta de la consulta; no se repitió la invocación rechazada con ruta TEMP. El ejecutor no reportó error ni excepción en ninguna ejecución; en `--ux-phase1` la traza confirma que los `Check` se ejecutaron (lanzarían excepción al fallar).

## Limitaciones e incertidumbre

- La suite Desktop completa y las suites de aceptación las ejecuta el verificador oficial tras la auditoría; esta ronda solo corrió pruebas focales afectadas. No se trata ninguna suite omitida como PASS.
- El ejecutor no muestra el código de salida explícitamente para `dotnet run`; la evidencia son las secuencias PASS completas y la ausencia de salida de error (en `RunWpf`, cualquier excepción se imprime y produce exit 1).
- `--ui-polish` no escribe archivos en su argumento de salida (el borrador Otto vive en el directorio bin y se elimina en `finally`); la carpeta `artifacts/ux02-ui-polish-20261221a` queda creada pero vacía.
- No existe dictamen de auditoría ni investigación previa de UX-02; si la auditoría emite hallazgos, esta ronda no los cubre.
- Sin cambios de código en esta ronda: no se repitió build ni baterías completas sin cambios relevantes.