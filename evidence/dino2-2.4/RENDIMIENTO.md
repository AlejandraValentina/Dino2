# Rendimiento

La optimización de buffers de cierres zonales en 2T conserva resultados y balances medidos, pero no redujo el tiempo de pared en la medición disponible. En el cierre PerfectDisplacement bajó la asignación mediana por corrida de 46,458,560 B a 27,275,816 B (−41.290%); el tiempo observado subió levemente de 12.6–12.7 s a 12.8–13.0 s. El caso sin zonas mantuvo unas 5.4 MB y resultado idéntico. Datos crudos: `RENDIMIENTO.csv`; método y límites: este archivo.

No se ha identificado mejora de tiempo de solver por esta optimización; solo menor presión de GC/memoria temporal. El cambio MUSCL de fuente geométrica busca precisión y no se presenta como aceleración. Los tiempos son ejecuciones locales únicas por configuración, no benchmark estadístico de plataforma.
