# Detonación — indicador experimental (B4, L04)

## Implementado

- **Puro** (`KnockRisk2T`): tiempo de inducción de Douaud–Eyzat
  `τ = 0,01768·(ON/100)^3,402 · p[atm]^(−1,7) · exp(3800/T)` [s] e integral de
  Livengood–Wu `I=∫dt/τ` con trapecio sobre historias (ángulo, p, T) del gas
  no quemado; devuelve integral, ángulo de onset (I=1) y τ mínimo.
- **En el solver** (opción `Knock = TwoStrokeKnockOptions(OctaneNumber)`):
  estado acumulador por ciclo que integra `1/τ` solo durante la combustión,
  con `p` = presión actual del cilindro y `T_u` por compresión isentrópica
  desde el estado al encendido (`T_u=T_soc·(p/p_soc)^((γ−1)/γ)`, γ del gas
  atrapado). Se expone en traza (`KnockIntegral`) y en el punto del ciclo.
  Es diagnóstico: no altera la combustión ni penaliza potencia.
- **Combustible**: entra únicamente el ON **declarado por el usuario**
  (rango de correlación 70–110). La gasolina comercial de 95 RON **no** se
  convierte en una composición química: sin constantes propias de motor,
  el integral es un índice de riesgo con la incertidumbre de la correlación
  PRF extrapolada. `I<1` no declara seguridad; `I≥1` indica riesgo según
  la correlación. Ninguna CR ni avance se declara seguro con este indicador.

## Verificación

Anclas puras: τ(20 bar, 900 K, ON95)=6,4 ms (banda 5,5–7,5 ms verificada);
τ decrece con T y crece con ON; historia caliente 1100 K supera I=1 con
onset interior; historia suave no.

Solver (`knock.csv`, caso de referencia a 7000 rpm, sin efecto en potencia):

| ON declarado | Avance 15° | 19° (base) | 23° |
|---|---:|---:|---:|
| 90 | 0,433 | 0,571 | 0,729 |
| 95 | 0,360 | 0,475 | 0,607 |
| 100 | 0,302 | 0,399 | 0,510 |

Monótono en ON (a menor octanaje, τ menor) y en avance (más avance → más
tiempo de gas caliente a alta presión antes del fin de quemado). En este
caso sintético ningún punto alcanza I=1 antes del fin de la combustión
prescrita. La presión pico 28,7 / 32,9 / 37,1 bar acompaña al avance.

## Estado

**MODELO EXPERIMENTAL IMPLEMENTADO** como indicador de riesgo con
incertidumbre explícita. Para cerrar L04 hacen falta ensayos p(θ) con
detección de knock en un prototipo 2T (y recalibrar A, n, B por combustible);
subir CR/avance con Súper 95 sin esos ensayos sigue siendo inseguro.
