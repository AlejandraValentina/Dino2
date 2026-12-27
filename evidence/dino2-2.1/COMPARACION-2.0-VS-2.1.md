# Comparación 2.0 frente a 2.1

La misma configuración histórica de Dino2 2.0 se reprodujo al inicio de 2.1. Como el cambio de 2.1 incorpora una herramienta de ranking Pareto y no alteró aún las ecuaciones físicas del simulador, la predicción 2T para las entradas congeladas es la misma por construcción.

| Motor | Métrica 2.0 reproducida en rama 2.1 | Resultado de solver de 2.1 | Mejora física demostrada |
|---|---:|---:|---|
| X30 Senior | RMSE 7,209 kW (20 puntos) / 7,062 kW (6.500–15.500; 19 puntos); MAE 6,658 kW; pico 13,146 kW/11.500 rpm | Igual; el solver no fue modificado | No |
| X30 Junior | RMSE 7,022 kW; MAE 6,704 kW; 5/20 OutsideDomain | Igual; 5 casos siguen fuera de dominio | No |
| Cartwright 125 | histórico 13,04 kW @11.740 rpm | Igual | No |

El orden Pareto nuevo fue probado con tres variantes sintéticas geométricas del ejemplo genérico, no con el banco usado para computar los RMSE. La prueba valida el producto del optimizador, no una reducción de error experimental. No se aplica Wiebe/Galindo para atribuir a barrido una diferencia de combustión. La evidencia comparativa está en `phase1-x30-{matched,summary}.csv`, trazas bajo `artifacts/dino2-2.1-baseline/` y pruebas focalizadas.
