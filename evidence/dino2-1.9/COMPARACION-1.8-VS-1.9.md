# Comparación cuantitativa Dino2 1.8 contra 1.9

## Método

Se compararon los datos de línea base capturados desde el commit 1.8 verificado `21ef0a8fd1d3e838734d64f765ecc1593b325f5f` con ejecuciones del CLI de 1.9 usando las mismas fuentes y configuraciones. La salida por muestra se conserva en [`tcc-iii-comparison.csv`](tcc-iii-comparison.csv) y [`x30-comparison.csv`](x30-comparison.csv). El script [`plot_comparison.py`](plot_comparison.py) regenera las figuras adjuntas.

La única modificación del modelo activo en estas comparaciones es la masa de combustible del 4T pseudoaire: `m_fuel = m_air/AFR`. TCC es una simulación motored y X30 usa el solver 2T; por eso ambos conjuntos deben permanecer iguales.

## Resultados

| Caso y métrica | Dino2 1.8 | Dino2 1.9 | Cambio |
|---|---:|---:|---:|
| TCC-III presión RMSE [bar], N=1440 | 0,2485471569 | 0,2485471569 | 0 |
| TCC-III presión MAE [bar] | 0,1019952822 | 0,1019952822 | 0 |
| X30 Senior potencia RMSE [kW], N=19 | 7,0618215806 | 7,0618215806 | 0 |
| X30 Junior potencia RMSE [kW], N=15 dentro de dominio | 7,0217574583 | 7,0217574583 | 0 |
| Ejemplo 4T a 3000 rpm: trabajo indicado [J] | 458,6500114475 | 488,6931277437 | +30,0431162962 |
| Ejemplo 4T a 3000 rpm: potencia de freno [W] | 9752,0960368284 | 10481,7780361615 | +729,6819993331 |
| Ejemplo 4T a 3000 rpm: eficiencia volumétrica [-] | 0,8723947407 | 0,9323430520 | +0,0599483114 |

Los vectores de presión TCC y las predicciones X30 comparables son idénticos en ambas versiones. No se alcanzan los objetivos de reducción de RMSE >50 % o RMSE <2 kW para X30. Los cuatro puntos Junior altos permanecen fuera del dominio declarado y no se extrapolan.

El aumento del ejemplo 4T es una consecuencia de aplicar el AFR definido al trazador de aire fresco atrapado. Es una verificación de coherencia física y un cambio de predicción del modelo; no es una mejora demostrada frente a un banco.

## Fixture sintético de calibración actualizado

La regresión integral detectó que el fixture sintético F-69 de 1.8 codificaba la predicción vieja (9631,458878930547 W) para `friction_constant = 62000 Pa`. Después de corregir el combustible, la misma configuración predice 10361,140878263652 W. Se regeneraron campaña y truth con `PhysicalCalibrationService.GenerateSynthetic` y el mismo diseño/semilla/parámetro de verdad. El smoke alojado volvió a obtener 69 evaluaciones, 43 corridas del solver, parámetro 61999,99809265137 Pa y residuo 1,9175e-5 W. No se relajaron presupuestos ni tolerancias.

## Qué no demuestra la comparación

TCC y X30 se utilizaron durante el desarrollo de la línea base y no son holdout independiente. TCC no valida combustión. X30 entrega potencia por régimen, sin masa atrapada, presión angular sincronizada, trapping ni pérdidas desglosadas para aislar causas. La coincidencia de 1.8/1.9 en esos casos solo confirma que el cambio 4T no se activa en esos solvers. El estado comercial predictivo requiere datos experimentales independientes y específicos de motor.

## Sello de las ejecuciones finales

Las salidas finales se volvieron a generar desde un árbol limpio en el commit `ac1a0704ecb8d3ca08bfb67af6746b9d70cd3a3b`, con `Dino2 1.9.0.0+ac1a0704…`; CLI TCC-III y X30 devolvieron código 0. Sus stdout/stderr y JSON crudos permanecen bajo `artifacts/dino2-1.9/final/` como artefactos locales. Las tablas y figuras reproducibles se conservan aquí en el repositorio.
