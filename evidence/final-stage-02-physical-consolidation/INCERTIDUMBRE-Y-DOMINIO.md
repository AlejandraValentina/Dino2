# Incertidumbre, dominio y parámetros que dominan el resultado

## Parámetros: qué se estima y qué se mide

| Parámetro | ¿Desde geometría? | ¿Exige medición? | Banda honesta sin medir | Sensibilidad observada |
|---|---|---|---|---|
| Perfil SEv(SR) / SRM-SCPD | Solo prior categórico (arquitectura) | Sí: rig de trazador/O₂ o CFD validado contra rig | SEv ±0,03 (familia hermana) a ±0,05–0,07 (nueva); atrapado ±7–10 % | Dominante: histórico→SCRE duplica el atrapado en Cartwright |
| Extracción (protegida/volumen/JetReach) | Parcial: Lj y ángulo si hay geometría de chorro | Sí (κ o Lj/H) | Entre cota protegida y cota por volumen (en Cartwright, 139 frente a 67 mg: no es una banda pequeña) | Dominante y acoplada al perfil |
| Cd escalar / mapas | Estimación `Estimated` por familia de lumbrera | Sí: banco de flujo por puerto y sentido | ±0,05–0,10 | ±10 % Cd → −5,3/+4,1 % potencia (Cartwright) |
| Mapa Cda (escape) | No (medido por k y P) | Sí | Fuera del casco: sin valor (`Throw`); plateau = extrapolación | Plateau 76–79 % de muestras en Cartwright D |
| Wiebe `a, m`, SOC, duración, Cburn | No | Sí: `p(θ)` (CA10/50/90) | Declarar por motor; sin dato, banda de fase/duración | Potencia ≤2 %; pmax 5–13 % (CA50 −2° → +4,7 % pmax; duración −20 % → +13,5 %) |
| Térmica (Hohenberg×mult., T_pared) | Parcial (áreas) | Sí: T_pared / balance de energía | Annand frente a Hohenberg ≈ ×1,8 en Q | Q pared 43 frente a 74 J/ciclo (D); ≈1 % pmax por 10 % de h |
| Fricción | Prior Blair por familia | Sí: motored o indicated−shaft | ±50 % sobre el prior | ≤3 % de potencia; no compensa barrido |
| Lámina (dinámica) | Parcial (geometría/material si se publica) | Sí: lift/Δp | Sin lift, período-2 = hipótesis | Alta sensibilidad a tracto/amortiguamiento no publicados |
| Malla de runners | No | Verificación 24→48 | Residual 48→96: +2,23 % potencia (caso etapa 1) | 12→48: +8,52 % potencia, +5,63 % masa |
| SR (definición) | — | — | Coincide con ambiente ±2° solo si entrega ~1 atm | Fuera de ahí diverge (§1.5/SV+CV) |

## Orden de dominancia (evidencia conjunta)

1. Perfil + extracción de barrido (atrapado: correlación con potencia +0,96).
2. Cd/Cda y su extrapolación (x30/Cartwright: plateau y escalares heredados).
3. Resolución espacial de transfers (etapa 1: fuente dominante numérica).
4. Fase/duración de combustión (dominante sobre `p(θ)`, casi invisible en potencia).
5. Correlación térmica elegida (×1,8 en Q entre Hohenberg y Annand).
6. Fricción mecánica.

Corolario: calibrar contra potencia sola es no-identificable (manifolds
iso-potencia: 11/240 casos a ±1 % en potencia con pmax desviado >5 %).
Cada parámetro necesita su observable: atrapado→DR/TE armonizados y BSFC;
fase/duración→`p(θ)`; calor→T_esc y balance; fricción→motored o
indicated−shaft; Cd→caudal estacionario o `p_esc(θ)`.

## Cómo comunicar la incertidumbre sin pedir datos imposibles

- Toda salida lleva: nivel de información (medido/derivado/estimado por
  subsistema), malla numérica, y banda por propagación de, como mínimo,
  perfil (familias extremas disponibles) y Cd ±0,05–0,10 cuando no sean medidos.
- Preferir intervalos («potencia al eje 26–31 kW con prior SCRE y Cd estimado;
  28,5–29,5 kW con perfil y Cd medidos — ilustrativo del formato, no un resultado»)
  a curvas únicas con decimales.
- Si el usuario no conoce un parámetro, el valor por defecto se nombra
  («prior genérico Scre», «Cd Estimated 0,7») y su sensibilidad se reporta;
  nunca se presenta como dato del motor.
- Dominios duros a declarar en cada corrida: dominio SR del perfil (p. ej.
  Yamaha14 ≤1,8; CFD ≤1,199), casco (k,P) del mapa Cda y fracción en plateau,
  φ≤25/17 de la oxidación parcial, y malla 12/24/48.
