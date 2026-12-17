# Sensibilidad de arquitectura y benchmark

## Comparación de arquitectura a 4000 RPM (4T)

Resultados deterministas del bloque `supercharging-engines-full` en `verify-full.log`:

- Agregar Roots al L4 de referencia elevó el plenum medio a 251 kPa y absorbió 13.81 kW.
- Intercooler con el Roots de prueba redujo el plenum calculado a 207 kPa y la temperatura
  media a 343 K; el eje absorbió 9.30 kW. El resultado depende del acoplamiento presión,
  caudal, pérdidas y cooler; no se comparan intercoolers con el mismo punto de operación
  forzado.
- Tornillo+intercooler+bypass produjo 226 kPa y 341 K; el bypass integrado llevó un caudal
  firmado pequeño de `1.59 g/s`, y la potencia de compresor fue 8.94 kW.
- Centrífugo+intercooler produjo 187 kPa, 342 K y 7.59 kW absorbidos, con el punto dentro
  del mapa sintético de prueba.
- V8 común y por bancada dieron potencias de compresor de 30.56 y 27.61 kW. La diferencia
  es sensibilidad de topología/caudal compartido; no constituye un ranking universal.

Los casos comprueban sensibilidad entre compresores y topologías sin ocultar que también
cambian los puntos de operación. No son derivadas locales ni optimización de un hardware
fabricante.

## Tiempos medidos

Mediciones de un run Release local (`verify-full.log`), sin afirmar que sean una
comparación entre equipos:

| Caso | Tiempo de solver aproximado |
|---|---:|
| L4 Roots | 5.1 s |
| L4 Roots + intercooler | 6.1 s |
| L4 tornillo + intercooler + bypass | 6.6 s |
| L4 centrífugo + intercooler | 4.4 s |
| V8 Roots por bancada | 10.6 s |
| V8 Roots común | 7.8 s |
| W12 Roots por fila | 16.7 s |
| W16 Roots por bancada | 10.6 s |
| Bloque completo L4/V8/W12/W16 | 79.28 s |

El benchmark CLI 4T de regresión procesó 11 RPM en 746.8 ms para el caso de referencia
0D, no sobrealimentado. No debe extrapolarse a redes multibancada ni interpretarse como
benchmark de compresores.
