# Auditoría de optimización

Los motores de búsqueda son Core/Storage y el Desktop consume los resultados. La campaña 2T Pareto y 4T multiparámetro conservan línea base, parámetros/bindings, límites, objetivo, seed/presupuesto, clasificación de evaluaciones, curvas, checkpoint, cancelación/continuación, revalidación ×1/×2/×4 y aplicación explícita como variante B.

Verificación: contratos deterministas de dominancia y restricciones, checkpoint JSON, reanudación/cancelación, bindings contra solver, revalidación e integración real 4T; el controlador Release y campañas Stage16 completan la evidencia de la revisión final. La evidencia 2.6 está en `OPTIMIZACION-4T.md`, `design-2t-pareto.md` y suites Core/Studies/TwoStroke/FourStroke.

Riesgo residual: no se certifica optimalidad global ni beneficio real. Un candidato puede ser solo no dominado entre puntos muestreados; los inválidos/no convergidos/fuera de dominio no son recomendaciones. Revalidación numérica con solver refinado no prueba una mejora en banco. El presupuesto y la sensibilidad se deben reportar con las restricciones/observaciones del proyecto, no como receta universal.
