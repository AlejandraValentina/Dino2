# Campaña X30 y ablación de 2.4

## Procedimiento

Se ejecutaron Senior y Junior a 8500, 11500 y 13500 rpm con la misma geometría `fig9-sweep`, la misma calibración/configuración de referencia, MUSCL y `ports-v4`. Para cada punto se compararon el cierre histórico `Legacy`, `PerfectDisplacement` y `DisplacementThenMixing`. Los proyectos, curva, traza y capturas de proceso quedan en `campaigns/x30-ablation/`; la unión con el baseline 2.2 (`cf6ddcaa…`) y el resultado 2.3 está en `COMPARACION-X30.csv`.

## Resultados observados

Hay 18 casos 2.4: 17 periódicos y uno no periódico (Senior, 11500 rpm, DisplacementThenMixing). En los 17 que cierran, el residual de masa es del orden de 1e-18 kg y el residual energético del orden de 1e-12 J. El cierre Legacy 2.4 queda cerca del baseline 2.2 (−0.18% a +0.14% en potencia al eje, según punto). Los dos cierres zonales cambian la masa fresca atrapada y la potencia frente al baseline; el tamaño depende de motor y régimen. La tabla entrega porcentajes completos y no rellena el caso sin potencia periódica.

Para los 12 pares zonales coincidentes periódicos disponibles entre 2.3 y 2.4, la comparación del poder al eje se encuentra en `COMPARACION-X30.csv`; los cambios son pequeños, consistentes con que la corrección 2.4 actúa sobre la fuerza de área 1D y no cambia la formulación zonal. Senior 11500 DTM no tiene par cuantitativo válido por falta de periodicidad en 2.4.

## Interpretación física

La ablación cambia el cierre de barrido como un paquete, por eso no descompone causalmente el incremento entre masa atrapada, corto circuito, ondas, presión de barrido, flujo inverso, Cd, bombeo, combustión y fricción. El aumento simulado no es un aumento demostrado de exactitud. Se necesita presión sincronizada de cilindro/escape, geometría y condiciones de frontera medidas, y validación experimental trazable para discriminar mecanismos. Los límites de dominio se mantienen en diagnósticos de configuración/solver y el caso no periódico queda fuera de recomendaciones.
