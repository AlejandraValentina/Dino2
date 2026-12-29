# Integración Desktop y wizard

La corrección de la fuente geométrica reside en `DuctMesh.Rates`, común al solver 1D; no requiere que el usuario active un modo y se aplica a los proyectos que usan MUSCL. FirstOrder conserva la forma histórica. La prueba de boquilla se corre en el proyecto FourStroke.Tests, contra el mismo núcleo usado por CLI/Desktop.

La interfaz 2T existente ofrece cierres históricos y perfiles; la capa de estudio incluye ejecución y reanudación Pareto, selección de objetivos y verificación de candidatos (`TwoStrokeStudyPanel`). Este bloque 2.4 no agrega un control visual independiente para el integral de fuente geométrica ni una visualización espacio-tiempo nueva. Los resultados de X30 y la evidencia de pruebas focales se guardan como CSV/trazas fuera del flujo visual.

La regresión Release debe confirmar compilación y aceptación Desktop. Hasta que se registre su salida, no se declara cerrada la verificación de integración. Compatibilidad se cubre por el parseo de configuración existente; no se cambió formato de proyecto.
