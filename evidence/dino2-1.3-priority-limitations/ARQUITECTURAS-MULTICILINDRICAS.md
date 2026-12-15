# Arquitecturas multicilíndricas (A3, L15)

## Implementación

`src/Dino2.Core/Multicylinder/CrankArchitecture.cs` (código nuevo, sin tocar
el solver gaseoso):

- Layouts **en línea, V y bóxer** con ángulo entre bancadas, fases de
  muñequilla, pines compartidos (`PinGroupId`) o independientes, estaciones
  axiales y masa recíproca por cilindro (más momento rotante desequilibrado
  declarado por muñequilla).
- Por cilindro: ángulo de PMS propio `ψ=θ+φ−δ`, recorrido/velocidad/aceleración
  exactos biela-manivela, fuerza de inercia a lo largo del eje, par de inercia
  conjugado `F·ds/dψ`, y —si el llamante declara fuerza de gas por cilindro—
  par de gas, par combinado y momentos `p×F` sobre el origen del cigüeñal.
- Barrido de 360°: resultantes **primaria (k=1), secundaria (k=2) y cuarta
  (k=4)** por proyección de Fourier de la aceleración exacta, resultante total
  exacta, momento de vuelco máximo y rango de par de inercia.
- Encendidos 2T en el PMS propio: eventos, intervalos, orden y fases relativas
  al cilindro 1. `FiringPhases2T()` convierte a `FiringPhases` solo si los
  encendidos son representables (distintos); con pines compartidos de
  encendido simultáneo lo rechaza explícitamente (el solver gaseoso exige
  fases distintas) y el Desktop lo muestra como información cinemática sin
  modificar las fases gaseosas.
- Desktop (ventana multicilíndrica 2T): selector de arquitectura con las
  presets de abajo; aplica las fases cuando son representables y resume
  eventos/intervalos/fuerzas (masa de referencia 0,25 kg/cil. declarada).
- El solver multicilíndrico existente ya sumaba par gaseoso por cilindro con
  fases; la arquitectura aporta la mecánica que faltaba (fases derivadas,
  inercia, momentos). Admisión/escape por cilindro o compartidos siguen las
  opciones existentes de la red. **No es cálculo estructural, fatiga ni
  certificación del cigüeñal** (aviso en código, Desktop y este documento).

## Verificación contra el cálculo independiente del V4 (`architecture.csv`)

Geometría del script V4: r=27,25 mm, λ=r/L=0,2477 (biela 110 mm), 12000 rpm,
1 kg recíproco por cilindro. Amplitud de un cilindro `r·ω² = 43 031,5 N/kg`
(el informe lo redondea a «43,0 kN/kg» ✓).

| Configuración | Primaria máx | Secundaria máx | 4º armónico | Total exacto | Intervalos |
|---|---:|---:|---:|---:|---|
| V90 pines compartidos (A) | **60 855,7 N/kg** | ~0 (3,7e-11) | 484,9 | 61 340,7 | 180-90-0-90 |
| V90 pines independientes (B) | **86 063,0 N/kg** | ~0 (4,5e-11) | 484,9 | 86 064,3 | 90-90-90-90 |
| Inline-4 plano (referencia) | ~0 | 43 314,0 | 685,7 | 44 012,1 | 0-180-0-180 |
| Bóxer twin | 86 063,0 (=2,000×) | ~0 | ~0 | 86 063,0 | 180-180 |
| Inline-4 uniforme 2T | ~0 | ~0 | 685,7 | 685,9 | 90-90-90-90 |

El script histórico (`viabilidad.py`, solo-armónicos-1/2) daba A=60 856,
B=86 063, inline secundaria=42 636: los nuevos valores exactos reproducen
A y B a <0,001 % y la secundaria inline con +1,6 % (el término k=2 exacto
incluye la corrección `λ²/4` que la aproximación `λ·cos2ψ` omite).
El «0» secundario del script en A/B es el k=2; el k=4 residual (485 N/kg,
0,8 % de la primaria) no existía en aquel cálculo y aquí queda cuantificado.

### Corrección de la normalización del informe V4 (hallazgo)

El informe (`CIGUENAL-Y-EQUILIBRADO.md`, **no modificado** por las
restricciones del encargo) rotula A como «60 856 (0,71× un cilindro)» y B
como «86 063 (1,00×)». Esas razones usan como unidad 86 063 = **2·r·ω²**
(el máximo de B), no la amplitud de un cilindro (43 031,5). Relativo a un
cilindro, lo correcto es **A = √2 = 1,414×** y **B = 2,000×** (así lo reporta
`PrimaryRelativeToSingleCylinder`: 1,41421356 y 1,99999999). Las fuerzas
absolutas del informe sí son correctas (p. ej. A con 0,25 kg/cil.:
60 856·0,25 ≈ 15,2 kN, como afirma el texto). La corrección es solo de
normalización/comparación entre calados, y por tanto de la frase «el
primario no cancela nada (1,00×)»: B duplica la amplitud de un cilindro,
no la iguala. El nuevo módulo obliga a declarar la normalización
(`SingleCylinderPrimaryAmplitudeN = m₁·r·ω²`).

Momentos de vuelco máximos (estaciones equiespaciadas de referencia):
A/B 9582,6 Nm por kg·(m de estación), inline plano 3961,1, bóxer twin
3221,5, inline uniforme 7735,1 — dependen de las estaciones declaradas;
el script histórico no los calculaba (sin posiciones axiales).

## Estado

**RESUELTA PARCIALMENTE**: mecánica de arquitecturas especiales
representada y verificada contra un cálculo independiente (con la
normalización corregida); cierre estructural del V4 sigue fuera del
simulador y en el plan de prototipo del proyecto V4.
