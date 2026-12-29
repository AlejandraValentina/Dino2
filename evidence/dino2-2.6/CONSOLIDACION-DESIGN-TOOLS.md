# Consolidación Design Tools

Las herramientas 2T (lumbreras, escape, conductos) y 4T (tapa, distribución, levas y resortes) mantienen flujos distintos. Geometría conceptual no equivale a condición de frontera del solver. La campaña 4T sí reutiliza parámetros de estudio y evalúa candidatos con el solver; no se acredita ese acoplamiento a cada control del editor.

La ventana de levas exporta CSV y DXF 2D. Informa la limitación de rocker/contacto. `DesignToolsChecks` cubre el generador conceptual de difusor y el contrato DXF. Falta prueba dimensional independiente y trazabilidad uno-a-uno de controles geométricos hasta el solver.

Solver en SI; DXF de leva declara mm. No STEP ni certificación de fabricación.
