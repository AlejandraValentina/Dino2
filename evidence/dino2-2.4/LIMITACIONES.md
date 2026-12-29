# Limitaciones 2.4

- La reconstrucción de presión y el integral de fuente se verificaron en una boquilla suave; shocks, bifurcaciones, apertura radiativa y ondas reflejadas no recibieron una nueva prueba cuantitativa específica.
- La temperatura de `3.322517510126129e-10 K` no se reproduce en esta rama. Evidencia de historia identifica la transición zonal en el acoplamiento 0D/1D, corregida en 2.3; no se ejecutó el commit defectuoso como contraprueba.
- Senior X30 a 11500 rpm con DisplacementThenMixing no converge con el paso base ni al ampliar a 300 ciclos. El semipaso converge; esto manifiesta sensibilidad, no resuelve por sí solo si hay órbita física multiciclo. Se excluye de recomendaciones.
- No se puede descomponer causalmente la diferencia de potencia entre modelos de barrido sin observables de presión/caudal y ablaciones de mecanismos individuales.
- Los Cd, combustión, pared, ruido acústico y frontera de boca no tienen calibración experimental nueva aquí.
- La optimización Pareto utiliza objetivos/restricciones del software y debe revalidarse; no equivale a validar una expansión comercial.
- Ningún banco sintético o analítico se presenta como validación experimental.
