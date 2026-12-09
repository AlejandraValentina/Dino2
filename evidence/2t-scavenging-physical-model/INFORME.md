# Barrido 2T: investigación física focalizada

Fecha: 2026-12-09  
Rama: `research/2t-scavenging-physical-model`  
Base: `bd61212` (fast-forward local de `main` con `b315fe8` y `bd61212`).  
Estado: investigación reproducible; sin modificación del modelo ni simulaciones nuevas.

## Resumen ejecutivo

Se revisó el cierre de barrido de Ortenzi y Bossaglia (2023) y se distinguió de su modelo de turbulencia para combustión. El artículo usa para barrido un cierre termodinámico de dos zonas y una relación empírica entre eficiencia volumétrica de barrido y delivery ratio. Sus coeficientes son calibrados con datos experimentales. El modelo K–k–ε es un subsistema aparte para flujo medio, tumble, squish y turbulencia que alimenta la combustión y la transferencia térmica; no es la ecuación que calcula el cortocircuito.

Dino ya conserva inventarios por especies, energía y trazador fresco, intercambio jet–bulk, caudales con dirección, presiones, áreas efectivas, delivery ratio y métricas de atrapamiento. También resuelve impulso en los conductos 1D. No conserva dentro del cilindro un campo/estado de velocidad vectorial del jet, distribución espacial de especies o una variable de fracción de flujo fresco que alcanza el escape por cada fase. Tampoco hay datos X30 publicados/archivados aquí para calibrar la curva empírica de barrido o comprobar ese cortocircuito. Por tanto no se puede derivar una mejora predictiva con coeficientes defendibles a partir de los estados disponibles. No se añadió selector o fórmula experimental y se mantuvo intacto el cierre jet–bulk existente.

La comparación de los cinco regímenes solicitados se reproduce desde CSV archivados, sin recalcular termodinámica. La tabla incluye cortocircuito derivado por balance del trazador y potencia efectiva postprocesada con ambas correlaciones de fricción. Blair reduce la discrepancia de potencia a 11 500 rpm Senior, pero la empeora a 12 500 y 13 500 rpm; no hay mejora coherente de forma de curva atribuible a un modelo de barrido nuevo. No procede ejecutar una curva completa adicional.

## Qué modelo reporta el artículo

En §2, el artículo indica que durante el período con admisión y escape abiertos el cierre de barrido calcula cortocircuito, mezcla y desplazamiento perfecto mediante dos zonas termodinámicas: mezcla fresca entrante y gases quemados residuales. La eficiencia volumétrica se calcula como:

`SE_v = 1 − exp(k0 + k1·DR_v + k2·DR_v²)`

Los `k0`, `k1`, `k2` son empíricos y requieren calibración experimental. El artículo remite a Blair [7] y [19] para el procedimiento; no proporciona en el texto ni en sus resultados los tres coeficientes X30 para implementar una curva transferible. El modelo no deriva una fracción instantánea de cortocircuito del impulso vectorial de cada chorro.

En contraste, §2.2 presenta el modelo K–k–ε para estimar flujo no rotatorio, tumble, squish, energía turbulenta, disipación y escalas turbulentas. El artículo emplea variables como velocidad isentrópica en la garganta, caudal de entrada, radio de tumble, torque de pared y geometría de bore/altura. Estas ecuaciones se conectan a la velocidad de llama y al intercambio térmico. No constituyen el cierre de zonas ni sustituyen la relación de eficiencia de barrido en §2.

La geometría de lumbreras y áreas descubiertas por el pistón sí forma parte del modelo global del artículo; también usa mapas de coeficiente de descarga dependientes de aperturas y relación de presiones. Son entradas necesarias para representar correctamente condiciones de flujo, pero no determinan por sí solas el destino espacial del jet en el cilindro.

Fuente primaria abierta: Ortenzi y Bossaglia, “A One-Dimensional Numerical Model for High-Performance Two-Stroke Engines”, *Energies* 16(13), 4947 (2023), [DOI: 10.3390/en16134947](https://doi.org/10.3390/en16134947). Se archiva una copia PDF en `source/ortenzi-bossaglia-2023.pdf` (SHA-256 `C7D6F01FD0B11F5B4F3D69B0AB271FB568B3424416B512DC9AE68F10DB9E5860`).

## Variables disponibles y ausentes en Dino

| Fenómeno | Disponible en el solver | Falta para un cierre de chorro predictivo |
|---|---|---|
| Estado termodinámico | Presión/temperatura del cilindro y cárter; inventarios y energía por zona; presión y temperatura de conductos | Estado local dentro del cilindro a lo largo de cada penacho |
| Masa y especies | Flujo entrante/retorno por transfer y escape; masa fresca entregada, atrapada y expulsada; composición y marcador fresco | Fracción de masa de cada chorro que llega a cada zona o escapa, dependiente del ángulo y de la geometría real |
| Geometría | Bore, carrera, ventana de lumbrera, área geométrica/efectiva, fracción de área y fases por ramas; malla 1D de transfer | Orientación tridimensional de cada salida, área efectiva espacial por fase, dirección del flujo y distancias jet–escape en el cilindro |
| Flujo e impulso | Conservación de momento y estados de gas en conductos 1D; caudal firmado en las caras | Velocidad vectorial y flujo de momento de los jets dentro del cilindro; reparto entre velocidad axial/tangencial; tumble medido o calculado |
| Mezcla y residencia | Tiempo de mezcla global `JetMixingTimeS`; intercambio conservativo jet–bulk; duración de eventos de lumbrera y volumen instantáneo | Energía turbulenta `k`, disipación `ε`, escala integral, difusividad de mezcla, volumen recorrido y tiempo local de residencia |
| Escape/cortocircuito | Flujo de marcador fresco por el escape y flujo de retorno | Fracción de corto circuito independiente medida por trazador/pureza de escape y su fase; perfiles de presión/velocidad sincronizados |

La velocidad media escalar de una cara podría estimarse como `ṁ/(ρ A_eff)` cuando densidad, caudal y área sean compatibles. Eso no proporciona el vector de salida ni la fracción del penacho que se comunica con la lumbrera de escape. Los conductos 1D tienen campos de momento, pero el estado del cilindro es de volumen concentrado con dos inventarios termodinámicos; no hay malla 3D que transporte el chorro.

## Comparación focalizada archivada

`focused-comparison.csv` se regenera ejecutando `python evidence/2t-scavenging-physical-model/reproduce_comparison.py`. Fuente: corridas Senior zonales y Junior históricas en `evidence/x30-friction-scavenging/reference/`, más postproceso de fricción de `selected-comparison.csv`. `short_circuit_fraction_of_net_transfer` se define explícitamente como:

`(fresh_exhaust_out − fresh_exhaust_return) / (fresh_delivered − fresh_transfer_return)`

Es un indicador calculado desde el balance de trazador del modelo; no es una medición de banco ni un sustituto de `1 − trapping_efficiency` si las convenciones de masa base difieren. Los balances frescos archivados cierran numéricamente. La eficiencia de barrido (`fresh trapped / total trapped`) y la eficiencia de atrapamiento (`fresh trapped / fresh delivered` según los resultados guardados) son magnitudes distintas.

| Motor / rpm | Pi (kW) | Eje Legacy (kW) | Eje Blair (kW) | Fresca atrapada (mg) | Cortocircuito / transferencia neta | Eficiencia de barrido |
|---|---:|---:|---:|---:|---:|---:|
| Senior / 8 500 | 11,787 | 9,212 | 10,942 | 79,313 | 0,376 | 0,930 |
| Senior / 11 500 | 22,260 | 17,829 | 20,715 | 106,885 | 0,257 | 0,931 |
| Senior / 12 500 | 25,643 | 20,468 | 23,817 | 113,536 | 0,209 | 0,909 |
| Senior / 13 500 | 33,293 | 27,228 | 31,163 | 133,639 | 0,156 | 0,917 |
| Junior / 11 500 | 11,738 | 7,556 | 10,192 | 59,013 | 0,467 | 0,715 |

La reducción del indicador de cortocircuito a altas RPM coincide con un gran incremento de masa atrapada y potencia indicada, pero la métrica deriva del mismo modelo cuyos límites se investigan. No demuestra que el cortocircuito real deba seguir esa tendencia. Para discriminarlo hacen falta datos de trazador/pureza de escape, caudal/velocidad de lumbreras o CFD validado. La diferencia entre potencia indicada y banco a 13 500 rpm sigue siendo sustancial incluso con Blair; modificar acceso o mezcla sin nueva evidencia repetiría el ajuste por potencia ya rechazado en la investigación previa.

## Decisión de implementación y ensayos

No se implementa la ecuación de `SE_v(DR_v)` como selector porque faltan los coeficientes X30 `k0–k2`, la definición/datos de calibración compatibles y una política de conservación instantánea para mapear su eficiencia cíclica a los flujos de cada fase. Inventar esos parámetros dejaría una etiqueta física sin poder predictivo comprobable. Tampoco se implementa `τ = lT/u′`: Dino no calcula `lT`, `u′` o `k, ε` en el cilindro, y el artículo deriva esos valores para turbulencia/combustión, no los presenta como fórmula validada para la fracción de cortocircuito.

La investigación se limita a los cinco puntos pedidos y reutiliza los CSV previos, incluidos los estudios de sensibilidad documentados. No se corrieron nuevas simulaciones ni barrido completo. La relación de `ExhaustJetAccess` y `JetMixingTimeS` permanece seleccionable exactamente como está, sin retocar constantes. Masa, especies, trazador y energía del modelo existente no se modificaron.

## Regresión, reproducibilidad y estado

No hubo cambios de código, así que no se ejecutaron regresiones de solver. La transformación de datos es reproducible con el script Python incluido y usa solo archivos versionados existentes; el CSV de salida contiene los cinco puntos exigidos y ambas potencias efectivas.

`main` recibió localmente fast-forward de `b315fe8` y `bd61212`, está limpio en `bd61212`, y conserva `LegacyCoefficients` como valor predeterminado. Esta evidencia y la investigación se guardan en la rama actual para revisión; no se hizo push ni integración posterior en `main`.

## Bloqueo concreto para una siguiente iteración

Solicitar/recuperar, para las variantes X30 Senior y Junior: (1) coeficientes `k0–k2` y definición exacta de `DR_v`/`SE_v` usada en el artículo o su implementación; (2) datos independientes de eficiencia de barrido, trapping y/o pureza de escape por régimen; (3) mapa de velocidad y dirección de cada transfer y fracción de área efectiva, o CFD validado contra mediciones; (4) datos sincronizados de presión/caudal angular que permitan comprobar la fase del cortocircuito. Hasta disponer de ello, la alternativa física queda bloqueada por datos y no por falta de una fórmula candidata.
