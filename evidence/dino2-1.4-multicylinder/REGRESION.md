# Regresión y verificación inicial

Fecha: 2026-12-16. Rama `feature/dino2-1.4-multicylinder`; commit de partida `88045daabcc7d9463c19ccef5436521a079a4505`; árbol con modificaciones sin commit.

## Ejecución

Se ejecutó `pwsh -File scripts/verify.ps1` sobre el árbol de trabajo modificado. El build Release de la solución acabó con **0 advertencias y 0 errores**. El script terminó recorriendo las suites históricas y las reproducciones CLI finales; el proceso concluyó después de producir salidas de Otto, 4T y 2T. El script genera capturas y salidas reproducibles bajo `artifacts/verification/`.

Resumen visible de la salida:

- `Dino2.Tests`: 61/61 grupos aprobados; incluye balances V4 corregidos, boxer vs V180, encendidos 2T y escapes avanzados.
- `Dino2.FourStroke.Tests`: 25/25 grupos aprobados; incluye ductos, conservación y convergencia.
- `Dino2.Reactive.Tests`: 17/17 grupos aprobados.
- `Dino2.Studies.Tests`: 7/7 grupos aprobados.
- `Dino2.TwoStroke.Tests`: checks físicos y los casos multicilíndricos 2T de etapa 10 finalizaron con resultados periódicos para configuraciones de 1–4 cilindros y balances de volumen común. Los residuos registrados en consola para los casos informados fueron del orden de 1e-18 kg y 1e-12 J.
- Desktop: smoke checks concluyeron con `Desktop smoke checks passed`; se recorrieron documentos 4T/2T/multicilíndricos y capturas de shell.
- CLI: se emitieron salidas Otto, 4T y 2T desde ejemplos históricos.

La suite **no constituye por sí sola** aceptación de la nueva arquitectura generalizada 1.4. No se probó guardado y reapertura V12/W12 en Desktop.

## Pruebas focalizadas 1.4

Después de la pasada general se ejecutó `pwsh -File evidence/dino2-1.4-multicylinder/run-acceptance-smoke.ps1`. Los casos focalizados finalizaron según el resultado esperado: catálogos mecánicos, L4/L6, V8, B4, geometría distinta por cilindro, encendidos simultáneos 4T, V12/W12/V16/W16 4T, V4 2T simultáneo, escape auxiliar, colectores 2T por bancada, invariancia al invertir cilindros L6 y rechazo explícito de cárter compartido 2T no implementado. Salidas crudas: `runs/*.log`; matriz de códigos: `ACCEPTANCE-SMOKE.csv`.

El primer test de cárter compartido falló por una fórmula oráculo que invertía PMS/PMI. Corregido el oráculo, el solver experimental no convergió. El código ahora rechaza esa opción antes de simular por falta de un inventario termodinámico común. El test V4 auxiliar encontró que el resumen generalizado descartaba las masas de ramas; se preservó `ExhaustBranchMassKg` y el caso focalizado pasó.

## Regresión histórica

La salida mantiene los dictámenes históricos de incertidumbre: los ejemplos muestran mensajes de contorno ausente y “sin validación experimental”. No se encontró evidencia experimental nueva en esta ronda. La ejecución verifica compatibilidad de software en casos históricos, no accuracy/predicción absoluta.

## Reproducción

Desde la raíz: `pwsh -File scripts/verify.ps1`; para casos nuevos: `pwsh -File evidence/dino2-1.4-multicylinder/run-acceptance-smoke.ps1`. La suite general corrió antes de las últimas correcciones focalizadas; estas se compilaron al correr el arnés y los casos nuevos se repitieron con la configuración más reciente. No se repitió la suite histórica completa únicamente para duplicar su ejecución de varios minutos.
