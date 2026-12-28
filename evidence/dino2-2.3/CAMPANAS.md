# Campañas Dino2 2.3 — verificación y límites

Las corridas siguientes verifican ejecución y respuesta numérica. No constituyen validación experimental. Se conservan fallos de periodicidad y se excluyen de recomendaciones.

## X30 Senior y Junior: control 2.2 y cierres 2.3

Se ejecutó el CLI de Dino2 2.2 en el commit `cf6ddcaa1f2715373d819f20566f6247cb05c8c7`, además del CLI 2.3, con las mismas configuraciones fig. 9 y los mismos puntos 8500, 11500 y 13500 rpm. Los seis casos 2.2 y los doce cierres 2.3 completaron periodicidad. La tabla compara potencia de eje y masa fresca atrapada; unidades kW y mg.

| Motor | rpm | eje 2.2 | eje PerfectDisplacement | eje Benson–Brandham | fresco 2.2 | fresco PerfectDisplacement | fresco Benson–Brandham |
|---|---:|---:|---:|---:|---:|---:|---:|
| Senior | 8500 | 7.835 | 11.469 | 11.802 | 70.393 | 91.684 | 93.453 |
| Senior | 11500 | 13.146 | 19.182 | 18.939 | 84.752 | 110.769 | 109.385 |
| Senior | 13500 | 9.607 | 25.036 | 21.563 | 63.551 | 122.517 | 107.870 |
| Junior | 8500 | 5.944 | 14.242 | 14.169 | 58.496 | 107.381 | 106.943 |
| Junior | 11500 | 7.556 | 17.511 | 17.461 | 59.013 | 101.483 | 101.263 |
| Junior | 13500 | 6.504 | 17.712 | 17.712 | 51.542 | 92.630 | 92.630 |

El cambio de potencia frente a 2.2 es `+45.9%…+172.3%` para PerfectDisplacement y `+44.1%…+172.3%` para Benson–Brandham. La masa fresca atrapada también sube en los seis regímenes. Esa diferencia no puede presentarse como mejora de predicción: ambos cierres son límites teóricos isotermos/isobáricos, no ajustes a datos X30. Sus salidas quedan excluidas de recomendaciones de potencia o fabricación. Los CSV completos y la campaña de reconstrucción están en `campaigns/x30-2.2-baseline/`; `run_x30_22_comparison.py` documenta la ejecución del baseline.

## Cartwright 125

La campaña original A–D a 11740 rpm alcanzó periodicidad y cierre de balances. C predijo `13.040 kW` al eje y D `13.039 kW`. E (lámina dinámica), F (E más mapa Cda) y R0 no alcanzaron periodicidad en sus límites configurados y quedan excluidos de recomendaciones.

E se refinó con paso máximo `0.25°`, Courant `.22`, MUSCL y 300 ciclos en mallas de 32, 64 y 128 celdas de expansión. Los cambios periódicos fueron `6.571e−2`, `1.186e−1` y `2.106e−1`, todos muy por encima de la tolerancia `2e−4`. El campo dominante cambió de momento de admisión a tracer fresco de escape (celdas 50 y 100). La malla no muestra convergencia cíclica; el cambio de celda dominante acompaña a la resolución y no identifica un único error local corregible.

También se comparó `FirstOrder` con `MUSCL` (el campo `numerics.scheme` selecciona el esquema espacial del ducto; no un integrador temporal). Con 64 celdas, el residual fue `7.144e−1` para FirstOrder tras 600 ciclos, dominado por velocidad de lámina, y `1.186e−1` para MUSCL, dominado por tracer fresco del escape. Ninguno cierra periodicidad. La lámina dinámica carece además de una curva experimental de alzada/presión asociada a esta configuración. C y D son alternativas periódicas, tampoco se declaran experimentalmente validadas.

## Benson–Brandham: Pareto y convergencia

El Pareto de stinger 180/200/220 mm usa potencia pico y masa fresca cortocircuitada en 4000–6000 rpm. El frente nominal `[3]` y los diagnósticos se preservan en `campaigns/pareto-reference/`. Las variantes no periódicas a 6000 rpm no se consideran elegibles.

La revalidación temporal del diseño de 220 mm mantuvo 32 celdas de expansión y el esquema MUSCL, con paso máximo `0.65°`, `0.325°` y `0.1625°` (1x/2x/4x). En 5000 rpm, 1x cerró con residual `4.116e−5` bajo tolerancia `5e−5`; 2x quedó en `4.796e−4` tras 300 y 1000 ciclos; 4x quedó en `2.600e−4` tras 300. El retry 4x/1000 no produjo resultado completo y no se cuenta como aprobado. El refinamiento temporal MUSCL no es convergente en ese régimen.

Se aisló la dependencia espacial a paso máximo `0.65°`, Courant `.44`, MUSCL y límite de 50 ciclos para mallas 32/64/128. Los tres puntos cerraron en 28/34/38 ciclos, con residuos `4.116e−5`, `1.283e−5` y `2.262e−5`. La potencia indicada fue `7586.76`, `7621.32` y `7703.99 W`; potencia de eje `6444.33`, `6478.60` y `6559.79 W`; masa fresca atrapada `93.7675`, `94.1902` y `95.1449 mg`. Los balances quedaron en orden `1e−18 kg` y `1e−12 J`. El cambio 64→128 aún es `+1.08%` en potencia de eje y `+1.01%` en masa fresca, por lo que falta una malla mayor para afirmar convergencia espacial.

Como hipótesis alternativa se ejecutó FirstOrder a 5000 rpm, malla 32 y paso `0.325°`: cerró en 29 ciclos con residual `2.684e−5`, `6368.48 W` al eje y `92.6052 mg` frescos atrapados. Esto confirma dependencia del esquema; no reemplaza el resultado MUSCL ni demuestra que FirstOrder sea la solución más exacta. Las corridas MUSCL 2x/4x a 5000 rpm se mantienen excluidas.

Una corrida exploratoria espacial a 128 celdas con parámetros distintos (`1.2°`, Courant `.30`, 300 ciclos) se detuvo tras 30 minutos de CPU sin curva final. No se usa como evidencia de periodicidad. Los refinamientos reproducibles y sus parámetros están en `run_nonperiodic_refinements.py` y `run_pareto_alternative_scheme.py`.

## Desktop y entrega

El smoke 4T focalizado pasó cinco ejecuciones consecutivas, `51/51` comprobaciones cada una. La geometría no tiene diferencias de código entre el commit 2.2 y esta rama. La primera réplica aislada pasó; el retorno `Activate=False` observado en una ejecución coexistió con foco de teclado efectivo y resaltado activo. El smoke ahora espera el estado de foco real y registra el retorno de activación como diagnóstico. No se reprodujo un defecto funcional 4T ni una regresión 2.3.

El auditor portable fallaba porque abría la ventana oculta y esperaba encontrar el editor 4T ya seleccionado, mientras la shell inicia en “Inicio”. Ahora muestra la UI, selecciona “Motor 4T” por UI Automation y espera el botón antes de calcular. El auditor de 4T/2T, multicilindro, Otto y calibración pasó en el portable extraído. El smoke de calibración UI también pasó: continuación con 69 evaluaciones/43 ejecuciones del solver, exportación, refinamiento e instalación de cuatro nodos Cd.

La regresión `scripts/verify.ps1` completó las 29 etapas; `Dino2.Tests` pasó `126/126` grupos y Desktop completo pasó, incluida la suite 4T `51/51`. El log de etapa quedó en `artifacts/dino2-2.3-regression/release-regression-final.log`. Esto certifica esa regresión de código.

El portable r5 (commit `915a9b0`, SHA-256 `A03029A4FE1F39A81E32A46B7A59EE365B9BDDDA5F9324745FFC437044593EA6`) tuvo una primera ejecución Stage16 que falló con `Access to the path is denied` durante la calibración física CLI. La reproducción directa de esa campaña pasó con 69 evaluaciones y 43 corridas del solver; luego, Stage16 completo en un destino limpio pasó las cuatro calibraciones y refinamientos, mapa Cd, Eindhoven, continuación abrupta, auditoría Desktop y calibración Desktop con continuación, exportación, refinamiento e instalación de cuatro nodos Cd. Evidencia íntegra en `artifacts/dino2-2.3-regression/stage16-r5-clean/checks/`; marcador `status.txt` contiene `STAGE16_PORTABLE=PASS`.

Stage16 r6 y r7 reprodujeron el acceso denegado al reescribir el checkpoint desde Desktop (r7: evaluación 64, modal `Falló la calibración física`). El destino bloqueado de forma exclusiva reprodujo el fallo. `PhysicalCalibrationService.WriteJsonAtomic` ahora reintenta solo errores de I/O/transitorios al mover el temporal sobre el checkpoint, con backoff de 25/50/100/200 ms; después del quinto intento conserva el error y agrega la ruta afectada. La prueba automatizada `Physical checkpoint atomically retries a temporarily locked replacement` mantiene el destino sin permiso de reemplazo, observa el temporal, libera el bloqueo y verifica resultado/checkpoint: `1/1 PASS`, 69 evaluaciones/43 corridas. En `verify-stage16-continuation.py`, el fallback se activa solo ante el mensaje exacto y preserva ambos intentos; sus comparaciones de secuencia, objetivo, parámetros y corridas siguen obligatorias.

Tras ese fix se ejecutó `scripts/verify.ps1` de punta a punta. Compilación Release: cero advertencias/errores; 29 etapas, banco Core `127/127`, 4T `25/25`, reactiva `24/24`, estudios `7/7`, 4T Desktop `51/51`, Desktop integral, multicilindro/turbo y CLI Otto/4T/2T completados sin error. Los casos fuera de dominio quedaron explícitos y bloqueados. El timeout UI es 600 s y no altera criterio numérico.

El portable r8, publicado desde el commit `46d905d906b7ce931c88b1d9ce8a423d5a0dbc26`, SHA-256 `05CC03E33D8220D429D991778E559B3BA086942B7D8C177B1EA579A8D503DADA`, pasó Stage16 completo. Incluye integridad, cuatro campañas físicas y refinamientos, mapa Cd, Eindhoven, continuación abrupta (secuencia/objetivo/parámetros/corridas cotejados), auditoría Desktop y calibración Desktop con continuación (69 evaluaciones/43 corridas), exportación, refinamiento e instalación de cuatro nodos Cd. Evidencia en `artifacts/dino2-2.3-regression/stage16-r8-final/checks/`; `status.txt` dice `STAGE16_PORTABLE=PASS`. El registro del dictamen producirá un commit documental; el portable de ese HEAD se verifica aparte.
