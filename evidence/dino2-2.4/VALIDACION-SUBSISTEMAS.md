# Verificación cuantitativa de área variable

## Boquilla isentrópica

El banco 4T `DuctChecks` integra una boquilla convergente de diámetro lineal de 55 a 40 mm, con `p0=120 kPa`, `T0=320 K` y flujo analítico de `0.06 kg/s`. El estado analítico se calcula celda a celda con la relación isentrópica de aire `γ=1.4`; los lados abiertos se inicializan con la misma solución. Se ejecutaron 24, 48 y 96 celdas con `FirstOrder` y `MUSCL` a Courant 0.45. Métrica: RMS relativo del caudal `ρuA` frente a 0.06 kg/s.

| Esquema | 24 celdas | 48 celdas | 96 celdas | Orden observado 24→96 | Máximo residuo de balance |
|---|---:|---:|---:|---:|---:|
| FirstOrder | 4.3950e−3 | 2.1900e−3 | 1.0931e−3 | 1.00 | 2.06e−15 |
| MUSCL + fuente integrada | 1.1504e−4 | 3.1793e−5 | 8.3577e−6 | 1.89 | 1.73e−15 |

La columna MUSCL corresponde a la nueva integración `∫p dA`; el contraste FirstOrder conserva la fuente anterior. La mejora espacial aparece en la observable de caudal y mantiene los balances por debajo de `3e−15`. Los valores fila por fila están en [NOZZLE-CONVERGENCE.csv](NOZZLE-CONVERGENCE.csv).

La regresión Release focal `Dino2.FourStroke.Tests` terminó con exit 0 y `25/25` grupos, incluyendo Sod, pulso acústico, reflexión rígida, frontera de depósito, choque fuerte, equilibrio estático en área variable, convergencia temporal y este banco de boquilla. Una primera compilación encontró un nombre local duplicado (`width`); se corrigió a `cellLength` y la ejecución completa posterior pasó. No se cambió ninguna tolerancia.

Esta es verificación numérica de la discretización, no validación experimental de un escape de motor.
