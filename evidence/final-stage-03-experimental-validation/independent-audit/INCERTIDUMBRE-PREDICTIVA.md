# Incertidumbre predictiva — presupuesto y naturaleza de las bandas

Ninguna banda de este documento es un intervalo estadístico demostrado (no hay
ensembles con distribuciones ni repeticiones experimentales propagadas): son
**bandas orientativas** construidas desde sensibilidades publicadas en los
bancos. Se distinguen explícitamente para no venderlas como intervalos de
confianza.

| Fuente | Magnitud observada (evidencia) | Efecto típico sobre potencia/`p(θ)` | Naturaleza |
|---|---|---:|---|
| Discretización (malla runners) | Etapa 1, caso sintético: 12→24→48→96 = 2.648/2.756/2.874/2.938 W; 48→96 +2,23 % | A 24 celdas: residual ~6 % frente a 96 en ese caso; a 48: ~2,2 % | Orientativa (un caso, un motor sintético). Paso temporal a malla fija <0,03 % |
| Geometría desconocida (runners X30) | Sensibilidad sintética con longitudes hipotéticas: −7,7 % a −43,6 % | Potencialmente dominante en X30 | Orientativa de diseño experimental, no estadística |
| Barrido: perfil entre familias | SEv(SR=1) 0,681–0,787 (10 familias Blair); prior categórico ±0,03, geometría nueva ±0,07 (modelo C) | Atrapado ±7–10 % sin perfil propio | Dispersión entre familias publicadas (no IC) |
| Barrido: extracción | Protegida vs volumen en Cartwright: 139 frente a 67 mg atrapados | Factor ~2 en el caso extremo (acoplado) | Sesgo de modelo acotado entre dos realizaciones, no banda continua |
| Combustión | CA50 −2° → pmax +4,7 %; duración −20 % → pmax +13,5 %; potencia ≤2 % | Dominante sobre `p(θ)`, menor sobre potencia | Sensibilidad 0D documentada |
| Térmica | Hohenberg vs Annand: Q ×1,8 (43 frente a 74 J en D); colapso C con Annand | ~1 % pmax por 10 % de h; caso C/Annand fuera de escala | Elección de correlación (alternativas discretas) |
| Fricción | Prior Blair ±50 % congelado | X30 a 11 500 rpm: FMEP 65 kPa ±32 kPa ≈ ±0,8 kW (~4 %) | Banda editorial del prior |
| Cd | ±10 % en Cd → −5,3/+4,1 % potencia (Cartwright) | Escalar sin medir: banda ±0,05–0,10 en Cd | Sensibilidad local del banco |
| Medición X30 | Lectura ±0,2 kW (excluye sesgo de banco y condiciones) | ±0,2 kW por punto; ±0,4 kW en el diferencial | Cota de digitalización, no incertidumbre total |
| Medición Cartwright | σ por punto: 1,5 bar (expansión), 0,08 (escape), 0,7 kW (potencia), 0,03 (TE/DR/CE) | TE: la ambigüedad de denominador (±0,14 entre definiciones) domina sobre σ=0,03 | σ de lectura; el denominador es incertidumbre de definición |
| Medición TCC-III | Dispersión entre sesiones de la tabla A2 (sin σ transferible a esta curva) | Perfiles fase: admisión ±0,02 bar de acuerdo; expansión/compresión con sesgo +0,23/+0,30 bar (etapa 13) | Sin emparejar sesión↔curva: no propagable |

## Incertidumbres dominantes (orden, con evidencia)

1. **Barrido (perfil + extracción)** en motores sin rig: +0,96 de correlación
   con potencia en el estudio LHS previo; en X30 explica a la vez la magnitud
   (−20 % en pico) y el desplazamiento del máximo (+1 000/+2 500 rpm en el
   banco previo).
2. **Cd/Cda y su extrapolación:** el plateau de Cartwright D (76,3 % de
   muestras) convierte la «validación» del escape en extrapolación contada;
   ±10 % en Cd mueve ±5 % la potencia.
3. **Discretización de runners** a 24 celdas (~4–6 % frente a 48/96 en el caso
   de referencia): menor que (1)–(2), mayor que la fricción.
4. **Fase de combustión** para `p(θ)` (invisible en potencia): sin `p(θ)` no hay
   forma de acotarla.
5. **Correlación térmica** (×1,8 en Q) y **fricción** (±50 % del prior): bandas
   menores salvo el caso patológico Annand-C.

## Dominios de uso razonable derivados

- Tendencias y diferenciales con la misma configuración congelada (escape,
  régimen, restricción): incertidumbres (1)–(3) se cancelan en gran parte.
- Potencia absoluta: solo con perfil, Cd y Wiebe **medidos** del motor
  concreto; con priors, banda de orden ±10–20 % y pico ±1 000 rpm o peor.
- `p(θ)` absoluto: exige además T_pared y fase medidas; de lo contrario,
  sesgos de varios bar (Cartwright: RMSE provisional 9,0 bar en expansión con
  σ de lectura 1,5 bar) dominan sobre la discretización.
