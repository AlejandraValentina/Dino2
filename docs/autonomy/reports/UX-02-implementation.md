# UX-02 — Informe de implementación (ronda de corrección de hallazgos del auditor)

Tarea: "Errores accionables y unidades alternativas" (stream ux). Objetivo: errores accionables (qué corregir y dónde) y unidades SI con alternativas conmutables, reduciendo duplicación sin perder prestaciones.

Estado de esta ronda: **correcciones aplicadas a los dos hallazgos del dictamen `UX-02-review-1-consult-5.json`** (veredicto "fix"), con pruebas focales reales. La implementación base quedó commiteada en rondas previas; el árbol tenía cambios sin commitear de esta ronda (diff de 3 archivos, 63 inserciones / 7 borrados).

## Hallazgos del auditor anterior (dictamen UX-02-review-1-consult-5) y correcciones

### Hallazgo 1 — La verificación 4T usaba la etiqueta nativa SI, no la mostrada
- **Archivo/corrección:** `src/Dino2.Desktop/FourStrokeWindow.xaml.cs`.
  - `FieldLabel` (antes estática, usaba `ParameterControl.Label(parameter.Label)` nativo) ahora es de instancia y usa `ParameterUnits.For(parameter, workshop?.Display).Label`, la etiqueta que `Populate` muestra realmente. `DescribeVerification` la inserta en el error de campo inválido.
  - `ApplyField` ahora lanza sus mensajes ("Número inválido en …", "Se requiere un entero en …") con la etiqueta mostrada, no con la nativa.
  - `ValidateInputs` empareja el mensaje de error con la etiqueta mostrada (`ParameterUnits.For(p, workshop?.Display).Label`) para seguir identificando el campo responsable; el respaldo por nombre sin unidad queda igual.
- **Caso de regresión añadido (`UiPolishSmoke`):** con el taller en `Length = "in"`, la etiqueta del campo muestra `[in]`; con el campo inválido, `DescribeVerification` nombra "Diámetro [in]" y no contiene "[mm]"; sin unidades conmutadas la etiqueta vuelve a `[mm]`.

### Hallazgo 2 — El flujo Otto no asociaba los errores de rango de RPM al campo responsable
- **Archivo/corrección:** `src/Dino2.Desktop/MainWindow.xaml.cs`, `Rpm(i)`.
  - El mensaje ahora incluye la etiqueta accesible del campo concreto ("RPM inicial", "RPM final", "Paso RPM"), se enfoca ese `TextBox` y se aplica `FieldValidation.Apply` (resaltado + etiqueta inline + ayuda accesible). `Guard` traslada el mensaje identificado a Status.
- **Caso de regresión añadido (`UiPolishSmoke`):** RPM inicial 35000 → error nombra "RPM inicial", campo marcado con etiqueta inline; corregido y paso 0 → error nombra "Paso RPM", el campo anterior queda limpio; corregir el paso limpia marca y etiqueta inline.

## Criterios de aceptación y evidencia

1. **Errores accionables mostrados por campo/flujo** — `FieldValidation.Apply` marca el campo, escribe etiqueta inline visible, fija `AutomationProperties.HelpText` y limpia al corregir; campos deshabilitados no se marcan. Cobertura: ventana 4T (`FourStrokeWindow`), flujo Otto (`MainWindow`), verificación (`DescribeVerification` con etiqueta mostrada), flujo de bloqueo (`UxPhase1Smoke`, ronda previa). Casos negativos: `8o`, `1.500,5`, `NaN`, `Infinity`, decimal en campo entero, entero fuera de rango, campo deshabilitado, **RPM fuera de rango 1–30000 por campo**.
2. **Unidades SI y alternativas conmutables** — datos del proyecto en SI; solo presentación convertida. `ParameterUnits.For` etiqueta y convierte; `DisplayPreferences` persiste y notifica; `PlotUnits` convierte gráficos. Casos negativos: pared en K (offset 0), `shared: false` no convierte, round-trip sin acumulación, factores exactos. **Nuevo:** la verificación y los mensajes de parseo usan la etiqueta mostrada (regresión de hallazgo 1).
3. **Pruebas de flujo actualizadas** — `UiPolishSmoke` (matriz de parseo, etiqueta inline, ayuda accesible, selector 0–8, flujo Otto, **rango de RPM por campo, unidades conmutadas en verificación**), `DisplayUnitsSmoke`, `UxPhase1Smoke`.

## Archivos modificados en esta ronda

- `src/Dino2.Desktop/FourStrokeWindow.xaml.cs` (FieldLabel, ApplyField, ValidateInputs)
- `src/Dino2.Desktop/MainWindow.xaml.cs` (Rpm)
- `tests/Dino2.Desktop.Tests/UiPolishSmoke.cs` (dos bloques de regresión)

Rondas previas (commits conservados): `7d5045a` (implementación principal), `b587744`, `c9f4f2d`, `7a99d74` (retenciones de bloqueo).

## Pruebas ejecutadas en esta ronda (comandos y resultados reales)

| Comando | Resultado |
|---|---|
| `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | Primer intento: exit 1, CS0136 (colisión de nombre `step` en la prueba). Corregido el nombre de la variable. Segundo intento: exit 0, "Compilación correcta. 0 Advertencia(s), 0 Errores" |
| `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ui-polish artifacts/ux02-ui-polish-20261222a` | 40 líneas `PASS ui …` completas, sin excepciones; incluye las 6 comprobaciones nuevas de los dos hallazgos. El ejecutor no imprimió código de salida explícito; la secuencia completa de PASS (hasta la última línea) confirma que `Run()` terminó sin lanzar (cualquier `Check` fallido lanza excepción y se imprime con exit 1) |

No se repitió `--display-units` ni `--ux-phase1`: esta ronda no cambió `ParameterUnits`/`DisplayPreferences` ni el flujo de bloqueo; no se repiten baterías completas sin cambios relevantes. Ruta de salida relativa única dentro de `artifacts/` (carpeta estándar del proyecto, gitignore); no se repitió la invocación rechazada con ruta TEMP externa.

## Limitaciones e incertidumbre

- La suite Desktop completa y las suites de aceptación las ejecuta el verificador oficial tras la auditoría; esta ronda solo corrió la prueba focal afectada (`--ui-polish`). No se trata ninguna suite omitida como PASS.
- El ejecutor no muestra el código de salida explícitamente para `dotnet run`; la evidencia son las 40 secuencias PASS completas y la ausencia de salida de error.
- `--ui-polish` no escribe archivos en su argumento de salida (el borrador Otto vive en el directorio bin y se elimina en `finally`); la carpeta `artifacts/ux02-ui-polish-20261222a` queda creada pero vacía.
- La marca de rango de RPM se aplica al validar/guardar y se limpia al reescribir el campo (el criterio en vivo solo comprueba formato, como el diseño existente); un valor fuera de rango que no se edita sigue marcado hasta la siguiente validación.
- La prueba de unidades conmutadas usa reflexión sobre el campo privado `workshop` y el método privado `Populate` para montar el escenario; si cambian esos nombres, la prueba falla de forma visible (no oculta el defecto).
- Sin cambios en la física, persistencia ni factores de conversión; los cambios son solo de presentación de mensajes/etiquetas y pruebas.