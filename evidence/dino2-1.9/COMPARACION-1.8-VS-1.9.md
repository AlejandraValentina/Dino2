# Comparación cuantitativa 1.8 contra 1.9

## Reproducción equivalente

Los dos CLI del caso de referencia se ejecutaron desde `21ef0a8fd1d3e838734d64f765ecc1593b325f5f` antes del cambio. Las configuraciones/datos son los mismos de 1.8: TCC-III y X30 Senior/Junior. El cambio 1.9 modifica solo el cálculo de combustible en `FourStrokeSimulator` pseudoaire al IVC; no se ejecuta en el TCC motored ni en el solver 2T X30.

| Caso y métrica | Dino2 1.8 | Dino2 1.9 tras corrección actual | Delta | Evidencia |
|---|---:|---:|---:|---|
| TCC RMSE presión [bar] | 0,2485471569 | 0,2485471569 | 0 | Ecuación tocada no está activa en el caso motored. |
| TCC MAE presión [bar] | 0,1019952822 | 0,1019952822 | 0 | Idem. |
| X30 Senior RMSE potencia [kW] | 7,0618215806 | 7,0618215806 | 0 | Solver 2T no cambió. |
| X30 Junior RMSE potencia [kW] (15 comunes) | 7,0217574583 | 7,0217574583 | 0 | Solver 2T no cambió; cuatro puntos siguen fuera de dominio. |
| Ejemplo 4T 3000 rpm: trabajo indicado [J] | 458,6500114475 | 488,6931277437 | +30,0431162962 | Prueba `Dino2.FourStroke.Tests`, corrección de AFR. |
| Ejemplo 4T 3000 rpm: potencia de freno [W] | 9752,0960368284 | 10481,7780361615 | +729,6819993331 | Misma configuración, no es dato de banco. |
| Ejemplo 4T 3000 rpm: eficiencia volumétrica | 0,8723947407 | 0,9323430520 | +0,0599483114 | Calculada de `fuel × AFR` sobre masa de referencia. |

Las cuatro filas de X30/TCC son una comparación reproducible para el único cambio activo, pero requieren confirmación final desde el CLI de versión 1.9 y la suite integrada. La mejora en el ejemplo 4T es verificación de consistencia de masa AFR y no reducción de error experimental. Ningún RMSE de X30/TCC mejora por este cambio; los objetivos de reducción >50 % e inferior a 2 kW no se alcanzan.

## Observables no comparados todavía

No hay CA10/50/90 medidos y emparejados para estos casos (TCC es arrastre; X30 no aporta presión angular). Tampoco hay presión máxima/cilindro de X30, caudales, masa atrapada, ni masa de especies experimental para comparar. Masa, energía, especies y periodicidad se verifican en pruebas, pero no existe referencia experimental independiente compatible en el expediente actual. Tiempo/memoria final 1.9 y barrido de convergencia se agregarán al cierre de la regresión/portable.
