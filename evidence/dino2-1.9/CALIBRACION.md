# Calibración, optimización e identificabilidad

## Cambios 1.9

No se ajustaron Cd, barrido, transferencia térmica, fricción, residuales ni combustión con las curvas X30/TCC. El error de conversión aire/combustible 4T se corrigió por identidad de unidades y definición, no mediante ajuste de residuo experimental.

## Herramientas comprobadas en 1.8

La base ya contiene búsqueda multi-parámetro, datos con incertidumbre, restricciones de dominio, sensibilidad/covarianza, checkpoint reanudable y campañas físicas por el solver. El test determinista de campaña sintética `--int-04-campaign` terminó con exit 0, 1/1 grupo, en 1577,485 s. El marginal ports-v4 tomó 1366,616 s; el callback de evaluación 3 ocurrió a 771,218 s y siguió trabajo interno sin callback. Se mantiene etiquetado como verificación algorítmica sintética, no calibración experimental.

## Limitación de rendimiento

La propagación diferencial ejecuta el solver físico en perturbaciones centrales de dos tamaños por modo y más el centro. El tiempo alto es consistente con ese presupuesto y no se observó deadlock. ETA más granular y optimización del tiempo interno siguen pendientes; no se redujeron perturbaciones, tolerancias, modos ni puntos para aparentar progreso. No se repitió la campaña de 26 minutos en este bloque porque no hubo cambio en calibrador ni modelo de barrido 2T.

## Diseño de una campaña válida

1. Separar una sesión/región de operación reservada antes de ajustar.
2. Declarar qué parámetros son de medición, bibliografía, estimación o ajuste y sus cotas con unidades.
3. Ajustar múltiples observables que separen carga atrapada, barrido, combustión, trabajo y pérdidas.
4. Inspeccionar rango/Jacobiano, sensibilidades, perfiles y correlaciones de parámetro antes de interpretar una solución como identificable.
5. Guardar cada checkpoint con sus datos, semilla, presupuesto, modelo y versión; reanudar solo con entradas idénticas.
6. Congelar parámetros y evaluar holdout, balances y convergencia sin reajustar.

Con los datos 1.8 no se satisfacen los pasos 1–3 para motor completo X30 o TCC. Por eso no se presenta una calibración física 1.9 inventada.
