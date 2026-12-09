# E0 — Referencia, refinamiento y fase de ondas

Fecha: 2026-12-09. Rama: `stage14/evaluacion-v4-2t`. Base de entrada: `evidence/v4-2t-stage13/speed-sweep/L40mm-15000rpm.dino2`.

## Resultado

La referencia se reprodujo a 15 000 rpm con 29,130 kW, 18,5447 Nm y 132,56 mg atrapados, tras 29 ciclos. A 14 000 rpm se obtuvieron 26,582 kW, 18,1312 Nm y 129,53 mg. Configuraciones, salidas y hashes están en `e0-reference`.

La campaña independiente y conjunta de malla y paso temporal está en `e0-refinement`. Refinar el escape de 48 a 96/192 celdas aumenta potencia aproximadamente 1,0–1,2 % y masa atrapada aproximadamente 0,8 %. El refinamiento de admisión y el paso temporal cambian menos de 0,03 %; transferencias cambian aproximadamente 0,14–0,24 %. En la malla base, DT2/DT4 difieren 0,006–0,009 %. Para la malla conjunta J192-96-32 no hay cambio medible entre DT2 y DT4, consistente con el límite CFL de la malla fina. E192 y J requirieron 36 ciclos para periodicidad.

La observación de presión se configuró a 1° sin cambiar la solución física: las curvas de rendimiento coinciden exactamente con sus contrapartes archivadas. La separación efectiva de muestras fue de mediana 1,0–1,3° y máximo menor de 2,1°, pues el observador sólo se evalúa al registrar la traza. No se afirma resolución inferior a 1°.

Frente a E192, la malla base presenta desplazamiento de valle de hasta 5° y RMS de presión de hasta 4,97 kPa en 0,10/0,23/0,30 m. E96 queda en ≤1,75° de desplazamiento de pico, ≤1,5° de valle y ≤2,35 kPa RMS. J192-96-32 alcanza 0,25° de pico, 0,75° de valle y 0,49 kPa RMS. E96 es la malla mínima provisional para barridos; J es la referencia fina para comparaciones, con coste aproximado de 338 s/caso a 15 000 rpm.

## Límites y veredicto

La potencia y masa no están plenamente convergidas respecto del refinamiento del escape: los cambios de 1,0–1,2 % superan el criterio propuesto de 1 % en parte de la comparación. La fase se estabiliza antes que la amplitud integral. No se dispone de registro directo del CFL real ni de transferencia de estado para semillas y barridos ascendente/descendente; multiplicidad de soluciones queda pendiente. La traza física no fue alterada por el muestreo de presión. El diagnóstico no constituye validación experimental.

**E0: referencia reproducida; verificación espacial parcialmente convergida; fase aceptable desde E96; NOT VALIDATED.** Evidencia cuantitativa y scripts: directorios `e0-reference`, `e0-refinement`, `e0-pressure` y `scripts` contiguos.

## Regresión de software

`scripts/verify.ps1` ejecutado con SDK .NET 10.0.404 desde `E:\dino2\.tools\dotnet`: Release, 0 advertencias y 0 errores; Core 43/43, 4T 25/25, Reactiva 17/17, Estudios 7/7, suite 2T, redes multicilindro, Desktop/shell y tres reproducciones CLI completados. El check particular de esta modificación, `dotnet run --project tests/Dino2.TwoStroke.Tests -c Release --no-build -- --pressure-sampling`, devuelve `PRESSURE_SAMPLING=PASS`. `git diff --check` no reporta errores.
