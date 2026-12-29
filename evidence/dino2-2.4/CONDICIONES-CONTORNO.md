# Condiciones de contorno y alcance verificado

El cambio de Dino2 2.4 no reemplaza fronteras. Los estados de frontera de ductos y los acoplamientos a depósitos/cilindro se mantienen en su implementación previa; la nueva fuente geométrica solo cambia el término integrado de cantidad de movimiento dentro de celdas MUSCL con área variable. La referencia FirstOrder conserva exactamente `pCentro·(AR−AL)`.

En los casos de X30, `ports-v4` y la configuración de proyecto se fijaron iguales entre modelos. Las métricas de conservación y periodicidad están en `COMPARACION-X30.csv`; no se usaron como medición de reflexión. No hay una prueba de impedancia radiativa ni una caracterización de extremos abiertos instrumentada en esta rama, así que no se afirma que sean no reflectantes ni se cuantifica aquí la reflexión física frente a la numérica.

Cambios de área continuos: ver `NOZZLE-CONVERGENCE.csv`, con solución isentrópica analítica. Choques, uniones múltiples y fronteras sónicas continúan dependiendo del flujo HLLC/HLL y de las condiciones existentes; no se modificaron en 2.4.
