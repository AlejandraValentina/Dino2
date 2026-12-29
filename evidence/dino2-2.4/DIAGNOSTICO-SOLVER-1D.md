# Diagnóstico inicial del solver 1D y reproducción de fallos

## Identidad de ejecución

- Rama: `feature/dino2-2.4-gas-dynamics`.
- Base/HEAD al iniciar: `47a134be9c5417e8fe8506b10f40133485269d43`.
- SDK: .NET `10.0.404`, desde `.tools/dotnet/dotnet.exe`.
- No se modificaron `main`, `global.json` ni los scripts del orquestador.

## Temperatura reconstruida de `3.322517510126129e-10 K`

El stack recibido ubica la excepción en `GasEquation.EncodeFace`, llamada desde `TwoStrokeSimulator.Evaluate` al codificar el donante del cilindro/escape (`TwoStrokeSimulator.cs`, alrededor de la línea 657). No aparece `DuctReconstruction` ni el cálculo de una cara MUSCL en ese stack. La revisión histórica del código identifica el origen como agotamiento de la zona bulk y selección inválida del donante en el acoplamiento 0D del cilindro con la cara 1D de escape:

- Antes del arreglo, el estado zonal conservaba `BulkTemperatureK=0` al quedar el bulk vacío, y el donante de escape se normalizaba dividiendo sus especies por `Bulk.MassKg`. Ese estado podía contaminar la mezcla de entalpía; la bisección usada por `MixedDonorTemperature` podía entonces devolver temperatura casi cero, que llegaba a `EncodeFace`.
- El commit heredado `36a2342` corrigió esa transición: usa la zona jet como donante cuando bulk está vacío, evita dividir sus especies por masa bulk cero, asigna el caudal de escape a la zona activa y conserva las extensivas al fusionar el estado zonal. El registro de transición y sus capturas están en `evidence/dino2-2.3/VALIDACION-MATEMATICA.md`.

Por tanto, el origen no es una cara reconstruida por MUSCL: es una transición zonal que se propagaba por el acoplamiento 0D/1D. El fallo exacto de `3.3225e-10 K` no se reprodujo en la base 2.4 actual, que ya contiene ese arreglo.

La prueba focal `--scavenging-reference-closures` atraviesa los cierres `PerfectMixing`, `PerfectDisplacement` y `DisplacementThenMixing`, e incluye flujo inverso postagotamiento y repetición con medio paso para los cierres zonales. Terminó tres veces con exit 0 y resultados deterministas. Los balances reportados quedaron entre `8.53e-14` y `7.82e-13 J`, y el residual de trazador entre `4.74e-20` y `2.44e-19 kg`. La suite completa 2T también terminó con exit 0.

Comandos:

```powershell
.\.tools\dotnet\dotnet.exe run --project tests/Dino2.TwoStroke.Tests -c Release -- --scavenging-reference-closures
.\.tools\dotnet\dotnet.exe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build
```

En esta rama no se reprodujo la temperatura inválida en una corrida focal ni en tres repeticiones adicionales del mismo banco. Tampoco se cambiaron límites termodinámicos, ni se recortó masa/energía, ni se forzó convergencia. La causa estructural del stack queda explicada por el diff de `36a2342`; queda pendiente reproducir el valor decimal exacto sobre el estado histórico previo al arreglo, ya no disponible como rama activa.

## `physical-4t-friction`

La primera ejecución solicitada contra el CLI fuente completó la generación sintética y el ajuste: exit 0, 69 evaluaciones, 43 corridas del solver, objetivo ponderado `1.470685742852523e-13`. El parámetro identificado fue `friction_constant = 61999.99809265137 Pa` frente al valor sintético declarado de `62000 Pa`.

Se repitió usando el CLI extraído de `artifacts/dino2-2.3-regression/stage16-r9-final/extracted`. Generación y ajuste terminaron con exit 0 y el mismo recorrido de 69 evaluaciones/43 corridas. El registro aprobado de 2.3 en `stage16-r9-final/checks/physical-4t-friction.log` contiene el mismo objetivo y resultado; `status.txt` contiene `STAGE16_PORTABLE=PASS`.

Así, la falla observada en una ejecución previa no se reprodujo ni en el CLI fuente de 2.4 ni en el portable r9 de 2.3. La evidencia disponible apunta a un fallo de ejecución/paquete de aquella corrida, pero no basta para atribuirlo al controlador o a un archivo concreto porque no se conservó su stdout, stderr y exit code junto a esa ejecución.

## Estado del cambio

La falla de temperatura permanece pendiente de reproducción exacta; la optimización de memoria de buffers se documenta por separado en [RENDIMIENTO.md](RENDIMIENTO.md) y no altera el cierre termodinámico. Las pruebas actuales distinguen verificación numérica de validación experimental; los casos sintéticos no constituyen validación de motor.
