# Rendimiento y límites

Los trabajadores se eligen entre 1, 2 y 4 en Desktop. Los perfiles aplican topes de 12, 36 y 95 candidatos; el límite de costo del solver 1D también permanece vigente. Variantes con configuración idéntica comparten barrido. La ETA se calcula del tiempo observado y puede variar con la carga del equipo y con candidatos de distinto costo.

El checkpoint se reemplaza atómicamente tras terminar una evaluación. No hay cache persistente aparte de esos resultados completos ni checkpoint intrínseco durante un candidato; al cancelar, el candidato en curso se vuelve a ejecutar. Los límites de puntos de `TwoStrokeStudy` y de verificación evitan campañas sin cota.

No se reportan benchmarks representativos de distintos equipos hasta ejecutar la campaña final de Release. Los tiempos de una sola máquina no son una promesa de rendimiento.
