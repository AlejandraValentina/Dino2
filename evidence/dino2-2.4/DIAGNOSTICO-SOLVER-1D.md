# Diagnóstico inicial del solver 1D y reproducción de fallos

## Identidad de ejecución

- Rama: `feature/dino2-2.4-gas-dynamics`.
- Base/HEAD al iniciar: `47a134be9c5417e8fe8506b10f40133485269d43`.
- SDK: .NET `10.0.404`, desde `.tools/dotnet/dotnet.exe`.
- No se modificaron `main`, `global.json` ni los scripts del orquestador.

## Temperatura reconstruida de `3.322517510126129e-10 K`

El stack recibido ubica la excepción en `GasEquation.EncodeFace`, llamada desde `TwoStrokeSimulator.Evaluate` al codificar el donante del cilindro/escape (`TwoStrokeSimulator.cs`, alrededor de la línea 657). No aparece `DuctReconstruction` ni el cálculo de una cara MUSCL en ese stack. Por ello, la observación localiza el rechazo en la interfaz termodinámica 0D del cilindro hacia el escape 1D; el valor puede venir del estado zonal o de la mezcla de donantes de escape previa a la codificación. El stack por sí solo no distingue entre esas dos causas.

La prueba focal `--scavenging-reference-closures` atraviesa los cierres `PerfectMixing`, `PerfectDisplacement` y `DisplacementThenMixing`, e incluye flujo inverso postagotamiento y repetición con medio paso para los cierres zonales. Terminó tres veces con exit 0 y resultados deterministas. Los balances reportados quedaron entre `8.53e-14` y `7.82e-13 J`, y el residual de trazador entre `4.74e-20` y `2.44e-19 kg`. La suite completa 2T también terminó con exit 0.

Comandos:

```powershell
.\.tools\dotnet\dotnet.exe run --project tests/Dino2.TwoStroke.Tests -c Release -- --scavenging-reference-closures
.\.tools\dotnet\dotnet.exe run --project tests/Dino2.TwoStroke.Tests -c Release --no-build
```

En esta rama no se reprodujo la temperatura inválida. No hay evidencia para atribuirla a MUSCL ni para modificar umbrales, recortar masa/energía o alterar temperaturas. Queda abierta la diferencia entre el estado del stack fallido y el caso actual que pasa; hasta capturar masas, energías, temperaturas y fracciones de ambas zonas en el punto fallido no se afirma una causa raíz.

## `physical-4t-friction`

La primera ejecución solicitada contra el CLI fuente completó la generación sintética y el ajuste: exit 0, 69 evaluaciones, 43 corridas del solver, objetivo ponderado `1.470685742852523e-13`. El parámetro identificado fue `friction_constant = 61999.99809265137 Pa` frente al valor sintético declarado de `62000 Pa`.

Se repitió usando el CLI extraído de `artifacts/dino2-2.3-regression/stage16-r9-final/extracted`. Generación y ajuste terminaron con exit 0 y el mismo recorrido de 69 evaluaciones/43 corridas. El registro aprobado de 2.3 en `stage16-r9-final/checks/physical-4t-friction.log` contiene el mismo objetivo y resultado; `status.txt` contiene `STAGE16_PORTABLE=PASS`.

Así, la falla observada en una ejecución previa no se reprodujo ni en el CLI fuente de 2.4 ni en el portable r9 de 2.3. La evidencia disponible apunta a un fallo de ejecución/paquete de aquella corrida, pero no basta para atribuirlo al controlador o a un archivo concreto porque no se conservó su stdout, stderr y exit code junto a esa ejecución.

## Estado del cambio

La falla de temperatura permanece pendiente de reproducción exacta; la optimización de memoria de buffers se documenta por separado en [RENDIMIENTO.md](RENDIMIENTO.md) y no altera el cierre termodinámico. Las pruebas actuales distinguen verificación numérica de validación experimental; los casos sintéticos no constituyen validación de motor.
