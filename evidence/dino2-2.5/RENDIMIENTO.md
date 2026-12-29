# Rendimiento observado

La prueba de sweep 4T Release en runtime 10.0.15 ejecutó 11 puntos RPM y registró tiempos `[566.36, 546.66, 539.36] ms`, mediana `546.66 ms`, `107981` pasos aceptados, `1018` rechazados y `1307988` evaluaciones RHS. Asignaciones entre `13.73–13.74 MB` por la métrica del test. Host de medición: 12 procesadores lógicos.

Este dato es el fixture de referencia de solver existente; no es benchmark comparativo de una leva 2.5 frente a 2.4. La campaña 4T evalúa cada candidato mediante todo el barrido configurado, de forma secuencial con el panel actual; no se midió aceleración por caché/paralelismo.
