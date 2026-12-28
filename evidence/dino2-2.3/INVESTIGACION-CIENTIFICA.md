# Investigación científica del barrido — corte inicial

## Fuentes consultadas

| Fuente | Contenido usado aquí | Alcance y acceso |
|---|---|---|
| G. P. Blair, *Design and Simulation of Two-Stroke Engines*, SAE R-161 (1996), cap. 3, ec. 3.1.18–3.1.22 | límites de mezcla perfecta y desplazamiento perfecto; modelo de dos etapas | [texto público del capítulo](https://www.dragonfly75.com/motorbike/2StrokeDesign.pdf#page=235); libro/edición SAE citado en la bibliografía del repositorio |
| Blair, mismo cap. 3 | curva ideal de mezcla: `SEv=1−exp(−SRv)`; atrapamiento `TEv=SEv/SRv`; desplazamiento `SEv=min(SRv,1)` | ecuaciones de banco a presión/temperatura de referencia; no son una validación del barrido real de un motor |
| Benson y Brandham, modelo combinado descrito por Blair, ec. 3.1.21–3.1.22 | fase de desplazamiento hasta `SRpd`, seguida por mezcla perfecta | `SEv=SRv` si `SRv≤SRpd`; `SEv=1−(1−SRpd)exp(SRpd−SRv)` si `SRv>SRpd` |
| Heywood, MIT 2.61, *Gas Exchange Processes*, diapositiva 8 | definiciones de relación de entrega, atrapamiento y barrido; curvas ideales | [notas docentes MIT](https://web.mit.edu/2.61/www/Lecture%20notes/Lec.%2008%20Gas%20exchange%20processes.pdf#page=8); síntesis docente, no medición de X30 |
| Merker y Gerstle, “Evaluation on Two Stroke Engines Scavenging Models”, SAE 970358 (1997), DOI 10.4271/970358 | clasifica modelos de una zona, multizona y fluido-mecánicos; identifica CREST como compromiso | [registro/abstract](https://staging1.eurekamag.com/research/103/187/103187902.php); no se atribuyen ecuaciones completas al abstract |
| Bozza y Gimelli, “A Comprehensive 1D Model for the Simulation of a Small-Size Two-Stroke SI Engine”, SAE 2004-01-0999, DOI 10.4271/2004-01-0999 | cierre de dos zonas que relaciona mezcla y cortocircuito con turbulencia, velocidades de entrada/salida y régimen | [registro bibliográfico y resumen](https://eurekamag.com/research/103/172/103172919.php); sin coeficientes transferidos al código porque el texto y datos completos no están disponibles aquí |

## Qué respaldan estas fuentes

Los modelos ideales dan cotas y protocolos de verificación. No predicen por sí solos la curva de un cilindro de lazo, transversal o uniflow. Blair distingue SR, SE y TE; por tanto, una curva `SE(SR)` no debe tratarse como curva de potencia. El trabajo de Bozza y Gimelli respalda que un cierre multizona puede ligar cortocircuito al estado del flujo, pero el resumen público no aporta parámetros ni una tabla experimental suficiente para reproducir su correlación. No se trasladaron sus parámetros al solver.

El cierre de referencia añadido usa las ecuaciones anteriores con SR volumétrico, un `SRpd` explícito y una fracción directa de cortocircuito `SC`. Con cortocircuito constante, se define `SR_eff=(1−SC)SR`; para Benson–Brandham se aplica `SE=SR_eff` mientras `SR_eff≤SRpd`, y después `SE=1−(1−SRpd)exp[−(SR_eff−SRpd)]`. El límite de mezcla perfecta usa `SE=1−exp(−SR_eff)` y el de desplazamiento `SE=min(SR_eff,1)`. Son bancos isobáricos/isotermos; no se extrapolan a geometría o régimen sin datos.

## Datos que faltan para una correlación predictiva

- curvas medidas de SR, SE, TE, pureza de escape y tracer por fase para el cilindro objetivo;
- geometría de cada transfer y escape, dirección de chorro y estados de presión/temperatura de los planos de medición;
- presión `p(θ)` simultánea en cilindro y escape y caudal de transferencia por régimen;
- repetición temporal, incertidumbre instrumental y definición del denominador de cada eficiencia.

Las fuentes locales de Blair y los bancos ya existentes están inventariados en `evidence/2t-advanced-predictive-research/BIBLIOGRAFIA.md`. Los datos de geometría y potencia X30 no constituyen una curva independiente de SE/TE ni un rig de tracer.

