# Validación experimental

## Protocolo y separación de datos

No se ha realizado una calibración nueva con las series de contraste de abajo. TCC-III y X30 ya formaban parte del desarrollo 1.8, por lo que permanecen etiquetados como diagnóstico no independiente. Las series sintéticas de las pruebas de calibración verifican el algoritmo, no el modelo contra un motor real.

| Datos | Uso en 1.9 | Observables disponibles | Límite / decisión |
|---|---|---|---|
| X30 Senior/Junior, Fig. 10 de Ortenzi y Bossaglia | Línea base y comparación diagnóstica heredada; no se ajusta | Potencia por RPM digitalizada | Sin incertidumbre de lectura, condiciones detalladas de banco ni sesión reservada. La geometría interna de escape X30 no está reconstruida como dato medido. |
| TCC-III, traza del tutorial ICengines | Contraste de arrastre heredado; no se ajusta | Presión por ángulo | La traza no se vincula de forma inequívoca a una sesión de la tabla experimental; contornos y canal no están completos. |
| Lisboa, AVL 5402, datos Mendeley DOI `10.17632/rg4tyrxv2j.1` | Candidato exploratorio; no se incorporó a calibración/validación Dino2 | Presión angular, volumen, HRR, MFB, CA10/50/90 e IMEP para methane/biogas, λ≈5,5 | Combustible/dilución fuera del dominio de llama actual. La página lo describe como disponible para revisión y acceso público tras aceptación del artículo; verificar estado y procedencia de cada archivo antes de usarlo. Licencia declarada CC BY 4.0. |
| Raj et al., datos Darmstadt/TUD | Candidato para gas exchange motored, no para combustión 4T | Geometría, alzada en figura, tabla de presión boundary, resultados CFD y contraste PIV | El artículo revisado no publica un holdout completo de presión real con todos los contornos. No tratar la curva/tabla CFD como medición independiente del solver. |
| Greeves 380, tesis QUB | Candidato 2T para reconstrucción de dominio | Descripción de banco, trazas de presión por múltiples ubicaciones y prestaciones tabuladas | Topología, lumbreras y configuración no coinciden con X30; las trazas todavía requieren extracción calibrada y reconstrucción del motor. |

## Resultados experimentales heredados

La reconstrucción 1.8 da TCC presión RMSE 0,248547 bar (N=1440), MAE 0,101995 bar, sesgo +0,093110 bar y pico simulado 1,094705 bar alto. El refinamiento probado cambia como máximo 0,0006123 bar. X30 Senior da 7,061822 kW de RMSE (19 puntos) y Junior 7,021757 kW (15 puntos dentro de dominio; cuatro regímenes fuera). Estos valores describen el estado base, no la mejora 1.9 ni predicción independiente.

## Requisito para cerrar validación independiente

Congelar antes de abrir el holdout: configuración, fuentes de parámetro, combustibles, mapas, dominio y salidas previstas. Para 2T se necesitan presión sincronizada de cilindro/puertos, masa fresca suministrada y retenida o composición, y geometría del ducto completo. Para 4T fired se necesitan trazas de presión por ángulo, geometría/distribución y alzada, condiciones de admisión/escape, caudal aire/combustible, pared y banco, además de incertidumbre y repetición. No se fabrican estos registros ni se convierten figuras en mediciones con precisión no publicada.

## Regresión observada y corregida

La primera regresión integrada posterior al cambio físico terminó con código 1 en `ShellSmoke`: F-69 esperaba la salida sintética congelada por Dino2 1.8. El fixture conservaba el dato sintético anterior, no una medición real. Se verificó el fallo de manera aislada, se regeneró el fixture con el diseño y parámetro de verdad ya declarados, y el test aislado volvió a pasar con 69/43 evaluaciones. El registro final de la suite completa se documenta en [`REGRESION.log`](REGRESION.log).
