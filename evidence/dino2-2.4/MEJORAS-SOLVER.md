# Mejoras del solver 1D

## Implementada

En `DuctMesh.Rates`, la fuente de área del momento MUSCL ahora integra exactamente el producto del perfil lineal reconstruido de presión con el cambio geométrico de área. FirstOrder mantiene el resultado anterior. No se alteraron flujos de Riemann, CFL, limitador, energía, especies ni condiciones de frontera.

## Verificación

Prueba focal añadida en `tests/Dino2.FourStroke.Tests/DuctChecks.cs`: boquilla convergente isentrópica con 24, 48 y 96 celdas, ambos esquemas. Los errores de caudal MUSCL son 1.1504e-4, 3.1793e-5 y 8.3577e-6 (orden observado 1.89); FirstOrder da 4.3950e-3, 2.1900e-3 y 1.0931e-3 (orden 1.00). Residuales de balance de momento reportados en `NOZZLE-CONVERGENCE.csv` son ≤2.05e-15.

Esta mejora es concreta y queda acoplada al solver 1D usado por los proyectos, incluido el camino que ejecuta Desktop. No se afirma segundo orden global ni mejora de shocks, extremos, ramas o calor/fricción: la evidencia cubre el término de área con una solución suave estacionaria.
