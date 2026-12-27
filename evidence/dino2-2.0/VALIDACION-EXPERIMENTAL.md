# Validación experimental

## Resultado para 2.0

La correlación de Galindo et al. tiene base experimental en dos motores pequeños SI 2T. La evidencia publicada indica ajuste de IMEP con la correlación global de R² 0,93 para el motor de 50 cc y 0,91 para el de 125 cc. Esas cifras describen su conjunto de datos y su flujo de diagnosis/calibración; no son validación de Dino2.

El ciclo implementado en Dino2 se verificó en un caso sintético derivado de geometría Cartwright, pero sus lumbreras/admisión/cárter se alteraron para obtener un estado en dominio. No se usaron medidas de ese motor para estimar la correlación ni se comparó el resultado con potencia o presión experimentales. La corrida sintética no cuenta como validación experimental.

## X30 y Cartwright

No se generó una curva experimental holdout nueva para X30 Senior/Junior o Cartwright 125 en esta etapa. Las curvas ya versionadas se identifican como conjuntos de desarrollo previos, no como muestras independientes. El RMSE de 1.9 reportado anteriormente no se vuelve a etiquetar como resultado 2.0.

## Estado

**Validación predictiva independiente de Dino2 2.0: pendiente.** Hace falta un conjunto de presión/IMEP y geometría independiente, más un rango operativo que coincida con el dominio de la correlación.
