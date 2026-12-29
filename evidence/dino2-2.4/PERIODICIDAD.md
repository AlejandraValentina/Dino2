# Periodicidad y convergencia

## Caso X30 no periódico

En la campaña X30 con malla y paso angular base, 17/18 casos alcanzaron periodicidad. Senior a 11500 rpm con DisplacementThenMixing no cierra: tras 160 ciclos el cambio es 0.07947, dominado por `escape · celda 32 · marcador fresco`. Aumentar el máximo a 300 ciclos conserva 0.07947 y NonConverged. Duplicar celdas de expansión sin cambiar paso angular da 0.1615 tras 300 ciclos, dominado por escape/celda 64/marcador fresco. El refinamiento espacial no rescata el caso.

Reducir a la mitad el paso angular sí alcanza periodicidad en 27 ciclos; Pshaft=18977.47 W, fresh=1.09545e-4 kg, error periódico=1.25347e-4, balance de masa=−6.10e-19 kg y energía=1.08e-12 J. Esto revela sensibilidad temporal. No demuestra que la nueva solución sea una órbita física correcta ni que el valor base sea incorrecto; hace falta una secuencia ciclo a ciclo y comparación adicional de pasos con mayor precisión.

## Refinamiento de los candidatos Pareto

Se verificaron dos cierres en un motor 125 cc, 4000/5000/6000 rpm y pasos angulares 1x/2x/4x; los seis barridos fueron periódicos. Las potencias 1x→4x variaron: PerfectDisplacement −0.0045%, +0.0231%, −0.0302%; DisplacementThenMixing −0.0326%, +0.0438%, −0.0233% para 4000/5000/6000 rpm. La masa fresca varió entre −0.033% y +0.031%. Esta estabilidad de paso temporal aplica a estos tres regímenes y dos cierres, no al caso X30 problemático ni a la convergencia espacial.

## Verificación espacial suave

La boquilla isentrópica analítica de 24/48/96 celdas da orden observado 1.00 FirstOrder y 1.89 MUSCL con fuente geométrica integrada; residual de balance ≤2.05e-15. Es una prueba de convergencia espacial de estado estacionario suave, no convergencia global del motor. No se cambió tolerancia ni se declara periodicidad por estar cerca de un estado final.
