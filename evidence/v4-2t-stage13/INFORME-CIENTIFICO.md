# V4 monocilíndrico 2T — investigación integral, campaña 13

**Rama:** `research/2t-v4-predictive-development`
**Base reproducida:** commit `5daf967ad12d39a70273f7259f19efdf4dc04123`
**Fecha de campaña:** 2026-12-08 (UTC)
**Carácter:** investigación de diseño. No es validación ni certificación del V4 físico.

## Resumen ejecutivo

Se reprodujeron las configuraciones existentes de depósito, transferencia radial y cinco ductos independientes con mezcla por chorro. Los casos de depósito y cinco ductos cerraron periódicamente con balances de masa y energía numéricamente cerrados. Las variantes radiales fallan dentro del dominio termodinámico cerca del límite de 200 K o no alcanzan periodicidad bajo cambios de malla/contorno. No se adopta una corrección de esquema ni se relajan criterios.

El barrido de longitud de cinco ductos, 40–100 mm, fue periódico en los seis puntos a 14 000 rpm. El barrido de régimen 10 000–15 000 rpm fue periódico para las longitudes extremas de 40 y 100 mm. El resultado muestra sensibilidad calculada considerable, pero no identifica una geometría real ni permite declarar una configuración óptima: los ductos, puertos, coeficientes de descarga, escape y térmica no están medidos para el V4. La potencia simulada queda debajo de 45 CV (33.10 kW), incluso al mayor régimen explorado.

No se modificó el modelo físico. El único cambio de código agrega diagnóstico del estado conservado cuando una reconstrucción radial sale del dominio y una regresión sintética para verificar la descripción del estado. Por tanto, esta campaña no eleva el veredicto de validación previa.

## Procedencia y reproducibilidad

Los inputs originales y resultados previos están preservados bajo `original/`; las reproducciones de la rama bajo `reproduction/`; las matrices reproducibles y sus scripts bajo `radial/`, `transfers/` y `speed-sweep/`. Los originales no se sobrescriben. Los hashes de entrega se generan junto al paquete portátil. Las configuraciones de entrada explicadas por parámetro están en `parameter-ledger.csv`.

La ficha de LJ465Q y las notas de la biblioteca no son datos del V4. La campaña no encontró una sesión de banco independiente del V4, geometría metrológica, incertidumbres instrumentales, presión angular, o trazabilidad que permita calibrar o validar predicciones del V4. No existe base para separar calibración y validación usando una misma curva ausente.

## Reproducción base a 14 000 rpm

| Configuración | Estado | Potencia eje | Par | Masa fresca atrapada | Atrapamiento | Error periódico |
|---|---:|---:|---:|---:|---:|---:|
| depósito/reservorio | periódica, 36 ciclos | 24.204 kW | 16.509 Nm | 122.468 mg | 0.51634 | 1.144e-4 |
| cinco transferencias + mezcla por chorro | periódica, 21 ciclos | 22.637 kW | 15.441 Nm | 113.447 mg | 0.68475 | 1.076e-4 |
| transferencia radial | fuera del dominio, ciclo 4, 227.5101° | — | — | — | — | — |
| cinco transferencias radiales | fuera del dominio, ciclo 4 | — | — | — | — | — |

Los balances conservativos cerraron: en el reservorio, error de masa −1.60e−19 kg y energía 1.31e−12 J; en cinco ductos, −1.16e−18 kg y 8.53e−13 J. Esos balances internos no validan la fidelidad física.

La eficiencia de atrapamiento se define aquí como masa fresca atrapada dividida por fresca entregada más retorno fresco desde el escape. En el caso de cinco ductos esa razón aumenta frente al reservorio aunque la masa atrapada absoluta cae, porque el flujo suministrado cae más. El cociente no debe leerse como mayor potencia o mayor masa cargada.

## Sensibilidad de longitud y régimen

Los CSV íntegros de salida están en `transfers/` y `speed-sweep/`. A 14 000 rpm, la sensibilidad alargar 40→100 mm produjo 26.580→22.637 kW y 129.53→113.45 mg atrapados. Cada punto mantuvo estado periódico. La variación no incluye incertidumbre de dimensiones ni error de modelo: cuantifica solo sensibilidad numérica condicional al resto de los supuestos fijos.

En 10–15 krpm, 40 mm dio 10.02, 14.53, 19.47, 24.00, 26.58 y 29.13 kW; 100 mm dio 10.46, 13.36, 16.73, 20.37, 22.64 y 25.22 kW. Par, masa atrapada, BSFC, periodicidad y cierres por punto se entregan en `speed-sweep-summary.csv`. La potencia continúa aumentando a 15 krpm para ambas variantes y ninguna alcanza 33.10 kW. No se extrapola fuera del intervalo.

## Identificabilidad y procedencia física

Con las curvas de potencia únicamente serían mutuamente confundibles: área-tiempo efectiva de puertos y Cd, longitud/sección/volumen de ductos, masa atrapada, fase de ondas, intercambio térmico, fricción y combustión. No existe observación independiente para romper esas correlaciones en el V4. El ledger clasifica las dimensiones como especificación de los archivos/estimación, no como medición experimental del motor objetivo.

El caso de chorro usa tiempo de mezcla 0.4 ms, fijado fenomenológicamente; por tanto, su cambio frente al reservorio no identifica la física real del barrido. No hay Cd de banco del V4 ni presiones de escape pulsantes correspondientes a esta geometría.

Como referencia de componente se identificó Luján et al., *Applied Thermal Engineering* (2014), DOI [10.1016/j.applthermaleng.2014.04.045](https://doi.org/10.1016/j.applthermaleng.2014.04.045). El trabajo documenta instrumentación y contraste experimental de presión de escape y transferencia térmica en otro motor 125 cc; sus curvas no son datos V4 y la geometría/condiciones no se trasplantan. Se conserva en este informe como protocolo/fuente trazable, sin calibrar los parámetros del V4 con esas curvas. La tesis de Cahoon sobre Greeves 380 contiene 41 puntos en tres configuraciones con varios cambios simultáneos; las variantes no aíslan un parámetro geométrico y tampoco representan el V4. Ficha: [Queen’s University Belfast repository](https://pure.qub.ac.uk/en/studentTheses/unsteady-gas-flow-through-a-naturally-aspirated-two-stroke-intern/).

## Diagnóstico radial y robustez numérica

Con esquema de segundo orden, mallas 8, 12, 16, 24 y 32 celdas fallan cerca del piso de temperatura. Reducir el paso angular de 0.325° a 0.1625° y 0.08125° deja el evento prácticamente en el mismo ángulo y estado. El estado fallido tiene velocidad de −643.35 m/s, energía interna específica −156.76 kJ/kg y queda 3.56e−8 J/m³ por debajo del límite inferior energético que representa 200 K (aprox. 1.9e−10 K equivalente). Esto apunta a una expansión/rarefacción extrema en una celda de borde bajo flujo de salida; no es un problema de calentamiento alto. El margen es del orden de redondeo de energía, pero el estado no es admisible para la termodinámica configurada.

El esquema de primer orden converge en malla 8, pero no en malla 16, y altera la solución; no se acepta como solución física. Aumentar el radio exterior cambia la falla por pérdida de periodicidad; un end correction de 0.5 permite periodicidad, mientras 1.0 falla, sin medida experimental que justifique escoger 0.5. La hipótesis exclusivamente numérica no queda demostrada; para discriminar hacen falta estado de borde con salida no reflectante validada y una formulación robusta de rarefacción/subsónica/supersónica contrastada de forma independiente. No se clampa el estado, no se amplía el dominio termodinámico y no se debilita la periodicidad.

## Transferencia térmica y componentes independientes

La fuente de Luján reporta presión instantánea en tres estaciones de escape, datos de motor y tubería de referencia, y ajuste/contraste de un modelo térmico no estacionario. Es un contraste pertinente para un componente, no una calibración del motor V4. En esta campaña no se codificó su correlación empírica porque faltan las señales originales digitizadas con calibración de ejes, propiedades de pared y correspondencia del sistema de escape del V4; implantar una corrección sin esas condiciones sería sobreajuste transferido.

No se encontró dentro de esta campaña una fuente de banco específica con datos crudos trazables de atrapamiento, Cd, fricción arrastrada y mapas angulares que correspondan al V4. Las fichas secundarias de la biblioteca sirven para localizar candidatos, no se trataron como mediciones.

## X30 y veredictos por fenómeno

X30 queda como contraste secundario y sus configuraciones/resultados históricos se preservan sin reajustar múltiples parámetros contra su curva. No se usa para corregir el V4.

| Fenómeno | Veredicto en este modelo/campaña |
|---|---|
| Conservación masa/energía (casos periódicos) | Cierre numérico satisfactorio; validación física abierta |
| Periodicidad reservorio y 5 ductos | Reproducida para configs existentes |
| Curva de potencia V4 | No validada: sin ensayo V4 trazable; predicción condicional a supuestos |
| Respuesta a longitud de transferencia | Sensibilidad calculada; contraste experimental independiente ausente |
| Atrapamiento y barrido | No identificables desde la salida/potencia; modelo proxy |
| Presión pulsante de escape | Sin validación angular del V4 |
| Transferencia térmica | Sin identificación V4; referencia externa no implantada |
| Fricción y blow-by | Correlaciones/supuestos del modelo; no medidas del V4 |
| Modelo radial | No robusto a refinamiento; investigación abierta |
| Combustible/knock | Iso-octano parcial; RON95 y detonación no validados |

## Recomendación de siguiente experimento

Para convertir estas sensibilidades en identificación hacen falta, al menos: geometría medida de ductos/puertos y escape; fasado real; presión angular de cilindro, cárter y escape (varias estaciones); caudal de aire/masa combustible; par/potencia con incertidumbres; temperaturas de pared y refrigerante; y un ensayo de fricción arrastrada. Debe reservarse una sesión/configuración independiente para validación antes de calibrar Cd, transferencia térmica o mezcla.

## Cambios de software

Se añadió diagnóstico enriquecido al mensaje de estado radial inválido y una regresión sintética de ambos límites termodinámicos. Es una mejora de observabilidad sin cambio de resultado/criterio físico. Resultados de compilación, regresión integral, publicación portable y SHA-256 se agregan al cierre de la campaña.

## Barridos geométricos adicionales

Se ejecutaron nueve variaciones unifactoriales sobre la configuración de cinco ductos y mezcla por chorro, todas a 14 000 rpm y periódicas. Reducir el diámetro nominal de los ductos 21→19 mm dio 22.876 kW y 114.45 mg atrapados; aumentarlo a 23 mm dio 22.224 kW y 111.80 mg. Al representar tres paths (dos primarios y un secundario) y renormalizar las fracciones de área para conservar suma 1, la potencia calculada fue 23.630 kW y la masa atrapada 118.23 mg, frente a 22.637 kW y 113.45 mg con cinco paths. La renormalización cambia las áreas efectivas por path; este contraste no aísla el número de lumbreras en una geometría fabricable.

Variando el colector ±20% respecto de 146.625 mm, la salida fue 22.096–24.637 kW; con diámetro central ±10% respecto de 75 mm, fue 22.493–22.767 kW; con stinger ±10% respecto de 18 mm, fue 19.689–24.862 kW. Es la sensibilidad local del simulador. La amplitud calculada del stinger indica que la predicción depende de forma marcada de su impedancia; no es evidencia de que esa proporción tenga el mismo efecto en el hardware.

No se cambió la sección gradualmente, orientación/ángulo de los transfers, fases individuales, área-tiempo efectiva ni volumen de cárter: faltan planos y dimensiones del bloque/camisa para definir variantes coherentes. Tampoco se determinó espesor mínimo de camisa, puentes, holgura de segmentos o envolvente espacial. La factibilidad constructiva del V4 queda **no evaluada**, no aprobada.

En la configuración de cinco transfers, las fracciones 0.22, 0.22, 0.19, 0.19 y 0.18 suman 1. El flujo de código aplicado una sola vez a cada cara usa esa fracción para ponderar el área de cada rama; la corrida de sensibilidad se hizo sin volver a multiplicar el área global. No se encontró doble aplicación de la fracción en la ruta ensayada. Esto verifica contabilidad del código, no la correspondencia de las fracciones con el mapa físico real.

## Curva refinada, presión angular y objetivo de potencia

Se añadieron puntos cada 500 rpm entre 10 000 y 15 000 rpm para los ductos de 45 mm y puntos intermedios a 10 500, 11 500, 12 500 y 13 500 rpm para las referencias de 40 y 100 mm. Los CSV incluyen torque, masa atrapada, BSFC, estados periódicos y cierres. Los puntos confirmaron una respuesta suave para estas tres longitudes en esta discretización; no se hizo continuación ascendente/descendente con múltiples semillas, por lo que no se descarta histéresis o ramas periódicas múltiples.

Las figuras `plots/potencia-par-rpm.png` y `plots/presion-escape-angular-45mm-14000rpm.png` se generan con `plot-campaign.py`. La segunda muestra presión simulada en cinco posiciones del escape, no una comparación experimental. Los ángulos publicados se refieren al PMS interno del solver; no existe referencia angular de banco del V4 para alinear los eventos.

El objetivo de 45 CV por cilindro equivale a 33.10 kW aproximadamente. A 14 000 rpm supone BMEP ≈11.36 bar; la referencia de depósito entrega 24.204 kW y 8.311 bar, y cinco transfers 22.637 kW y 7.773 bar. Requeriría, respectivamente, alrededor de 37% y 46% más potencia de eje. No se deduce que ese aumento pueda lograrse variando solo masa atrapada o eficiencia de barrido. Con cinco transfers, el trabajo por ciclo es consistente con 130.247 J de trabajo de cilindro, −5.796 J de trabajo de bombeo del cárter y 27.435 J de pérdidas mecánicas configuradas, dejando aproximadamente 97.016 J al eje. El caso de depósito deja aproximadamente 103.730 J/ciclo a partir de 141.807 J, −10.279 J y 27.798 J. Estos son valores calculados por el balance actual, no mediciones de fricción.

`balance-summary.csv` contiene masa de aire inferida (masa fresca entregada menos combustible admitido, derivada), masas frescas y retornos, combustible suministrado/quemado, energía química, calor de pared, flujos sensibles, trabajos, pérdidas, potencias, presiones, temperaturas y cierres. `uncertainty-matrix.csv` separa rangos de sensibilidad simulada, error periódico y ausencia de incertidumbre de banco. Las incertidumbres experimentales del V4 son desconocidas; los intervalos de barrido no son intervalos de confianza.

## Estado de la validación cruzada

La biblioteca obligatoria se usó como mapa de procedencia. Para Greeves 380 se verificó que los 41 puntos corresponden a tres versiones con varias diferencias simultáneas; sin geometría suficiente y cambios aislados, no se usaron como si fuesen un ensayo mono-factor del V4 ni se calibró sobre los Mk II/III reservados a validación. Para el 125 cc con escape instrumentado, la publicación de Luján ofrece un camino válido de validación de subsistema, pero la presión y pared corresponden a otro motor y escape. Sus números no se ajustaron al V4. No se recuperó una sesión experimental primaria trazable para las dimensiones/condiciones del monocilíndrico objetivo.

Los 41 registros publicados de potencia/BMEP del Greeves sí se conservaron como transcripción trazable, con 13 Mk I, 14 Mk II y 14 Mk III y sin incertidumbre propagada por punto. Los máximos tabulados fueron 37.57 hp a 7000 rpm (Mk I), 41.34 hp a 6750 rpm (Mk II) y 44.19 hp a 6750 rpm (Mk III); el BMEP en el régimen de potencia máxima fue 91.6→104.5→111.7 psi. Los máximos de BMEP por separado fueron 100.1 psi a 5500 rpm (Mk I), 107.1 psi a 6500 rpm (Mk II) y 114.0 psi a 6000 rpm (Mk III). Es evidencia de respuesta experimental entre variantes, pero cada versión cambia varios factores. El ledger conserva aperturas y relaciones de compresión tabuladas/derivadas; el CR geométrico requiere verificar el supuesto de cierre simétrico. No se construyó una configuración Dino calibrable porque la biblioteca indica que la geometría de porting/ductos/escape completa y las trazas no están extraídas a nivel suficiente. Mk I queda como candidato de calibración y Mk II/III como contraste independiente multivariable, no como validación de una modificación aislada.

La figura `plots/greeves380-experimental-variants.png` muestra los valores de banco transcritos, sin curvas simuladas superpuestas. Los datos se pueden usar para evaluar después la respuesta de configuraciones Greeves congeladas, una vez recuperadas las dimensiones completas; no se ajustaron con los mismos puntos y luego se declararon validación.

En consecuencia no hay curva experimental angular del V4 ni curva experimental de potencia/par del V4 que comparar. La figura angular es simulada; no se debe presentar como contraste experimental. El resultado científico de esta etapa es cuantificar dependencias y fallos de robustez, con el veredicto V4 `NOT VALIDATED`.
