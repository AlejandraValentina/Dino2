# E3 · Contraste de motor completo y datos restantes

Fecha: 2026-12-09. Revisión de fuentes y campañas archivadas. No se repitieron corridas.

## Honda RS125R · BENCH-2T-005

El registro del [artículo SAE 2004-01-3561](https://doi.org/10.4271/2004-01-3561) y su abstract indican pruebas de dinamómetro a plena carga entre 9000 y 13000 rpm, presiones de cilindro y escape sincronizadas con ángulo, y comparaciones de potencia, BMEP, delivery ratio y cambios de escape. El autor describe entradas de geometría, coeficientes de descarga, barrido y combustión para una simulación 1D. El texto completo, tablas y figuras no se encuentran en la biblioteca local ni en la ficha QUB; el acceso SAE sólo ofrece el resumen y canal editorial. Las prestaciones de otra fuente no sustituyen estos datos.

**Estado: `BLOCKED`.** Sin condiciones por punto, entradas ni series de presión no se puede preparar una configuración reproducible ni un holdout.

## IAME X30 Senior/Junior · BENCH-2T-002/003

No se repitió la curva Fig. 10 ni las corridas archivadas. El expediente [de causa raíz](../experimental-validation-13/x30-root-cause/INFORME.md) deja claro que la curva Senior empleada para formular hipótesis no es independiente. Sobre 19 puntos Senior, las variantes disponibles entregan RMSE/sesgo (simulación−banco) de 7,062/−6,505 kW para la referencia heredada, 4,580/−3,782 kW para transferencias 1D y 3,906/−1,304 kW para transferencias 1D más mezcla jet. El último caso desplaza el máximo a 13 500 rpm y 27,228 kW, frente a 21,345 kW medidos a 11 500 rpm. La mejora agregada no corrige los errores locales y parámetros añadidos son hipótesis, no mediciones.

Senior y Junior difieren en clase/escape, por lo que una variante no se considera automáticamente holdout de la otra. Las presiones angulares, Cd dinámico, atrapamiento y geometría interna suficiente no están disponibles en el expediente. **Estado: `NOT VALIDATED`; hallazgo diagnóstico dependiente ya archivado.**

## Greeves 380 · BENCH-2T-010

Se conservan los 41 puntos tabulados en `evidence/v4-2t-stage13/greeves/prestaciones.csv` (13 Mk I, 14 Mk II y 14 Mk III). Máximos de potencia de banco: Mk I 37,57 hp a 7000 rpm; Mk II 41,34 hp a 6750 rpm; Mk III 44,19 hp a 6750 rpm. La tesis de Cahoon describe tres versiones, presión-tiempo y gasto inducido medidos junto con THROUGH FLOW. En los archivos accesibles, la tabla de prestaciones sí está transcrita, pero no hay salida numérica original THROUGH FLOW ni geometría completa para reconstruir los tres motores. Las geometrías difieren en lumbreras y conductos además del cambio de potencia. Mk II−Mk I alcanza +5,49 kW interpolados a 6750 rpm, y Mk III−Mk I cambia de signo a regímenes superiores; esto describe las mediciones entre variantes, no un error de Dino2.

Los datos detallados y supuestos derivados se mantienen en `evidence/v4-2t-stage13/greeves/fuente.md` y `configuration-ledger.csv`; el análisis interpolado existente está en `evidence/experimental-validation-13/greeves-contrastes-comunes.csv`. No se inventa una asignación causal a geometría ni se digitaliza THROUGH FLOW como dato medido.

**Estado: mediciones de desempeño disponibles como `PROXY`; Dino2 `NOT VALIDATED`.** Harían falta geometría medida por variante y estados/predicciones originales que emparejen condiciones.

## Veredicto E3

La fuente Honda queda bloqueada por el texto completo no disponible. X30 es diagnóstico dependiente, no validación externa reservada. Greeves aporta prestaciones medidas de varias versiones, pero carece de configuración geométrica y salida base pareadas para valorar el solver. No se hicieron calibraciones ni se cambiaron los parámetros ya archivados.
