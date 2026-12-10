# 01 — Barrido: modelos, protección y parametrización desde geometría

## 1. Estado en código (d18676f + Codex sin commitear)
- Blair 1990 incremental fiel al Prog. 3.2: `Blair1990Scavenging.cs:19-20` (solo SCRE/YAM6),
  `PlanIncrement` :54-78. Reservas BASIC reproducidas (SRPD 0→0,0001).
- Blair 1996: solo banco de constantes `Blair1996Scavenging.cs:12-19`; **no integrado**.
  Su derivada de pureza usa signo corregido respecto a ec. 3.3.12 impresa (:35) — verificado
  contra balance dSEv/dSRv = 1−Πe.
- Integración motor: zonas desplazamiento/mezcla como subconjunto/complemento
  (`TwoStrokeScavenging.cs:87-114`), presión común (`ScavengingZones.CloseRates`),
  SR como estado ODE a p instantánea. Escape y reversión de transfer salen **solo de mezcla**:
  `signedBulkOut` (`TwoStrokeSimulator.cs:401-407`). Bypass realizado contra outflow
  concurrente (:348-379, ≤32 iteraciones).
- Historico jet–masa con `ExhaustJetAccess` coexiste; `FreshExtractionRatio≠1` prohibido con Blair.

## 2. Comparación de modelos (banco nuevo `bancos/scavenging_bank.py`)
SEv en SR=1 (reproducido; B90 coincide con docs: SE(1,4)=0,872 SCRE):

| Modelo | SEv(SR=1) | Pureza salida (SR=1) | Coste | Parámetros a medir |
|---|---|---|---|---|
| Mezcla perfecta | 0,632 | 0,632 | 0D | ninguno |
| Desplazamiento perfecto | 1,000 | 1 (post-llenado) | 0D | ninguno |
| B96 SCRE | 0,763 | 0,587 | curva | K0,K1,K2 de rig |
| B96 YAM6 | 0,697 | 0,578 | curva | ídem |
| B96 YAM12 | 0,681 | 0,549 | curva | ídem (pureza(0)>0: artefacto de ajuste) |
| B96 YAM14 | 0,744 | 0,556 | curva | ídem |
| B90 SCRE | 0,757 | 0,614 | ODE incremental | SRM, SCPD, … |
| B90 YAM6 | 0,700 | 0,574 | ídem | ídem (+bypass) |
| B90 YAM14* (derivado) | 0,809 | 0,594 | ídem | SRM=0,945, SCPD=0,114 (ajuste a B96-YAM14) |

Lectura: B90 y B96 de la misma familia coinciden a ±0,01 en SEv — buena consistencia
cruzada. La dispersion **entre familias** (0,68–0,81) es el problema: es incertidumbre
de diseño, no de numérica. Literatura externa concuerda: Merker & Gerstle (SAE 970358)
clasifican mono/multizona/fluido-mecánico y avalan CREST multizona como compromiso;
Bozza & Gimelli (SAE 2004-01-0999) usan dos zonas con cortocircuito ligado a velocidades
de entrada/salida y régimen turbulento — es decir, parametrizan desde flujo, no desde
una curva prestada. Brynych et al. (SAE 2018-01-0166) resumen curvas de CFD 3D→1D;
Foteinos et al. (Energies 2019) y Liu et al. (Frontiers 2022) hacen lo propio en marino
uniflow (3 zonas / multi-etapa calibradas con CFD). Fleck et al. validan CFD de barrido
en el RS125 de Honda (SAE 2006, QUB) — la vía CFD→multizona es la referencia actual.

## 3. Protección de la zona de desplazamiento: crítica a la ponderación por volumen
La auditoría `d18676f` propuso repartir la salida según fracciones de volumen de
`ClosePressure`. Este trabajo la **cuestiona como solución definitiva** y propone una
familia parametrizada por penetración (banco `scavenging_bank.py`, historial sintético
con Y decreciente tipo Blair; no es un motor, es un banco de mecanismo):

| Regla | Fresco atrapado (norm.) | vs protegida |
|---|---|---|
| Protegida (actual) | 0,832 | — |
| Por volumen | 0,749 | −10,0 % |
| Por masa (≈volumen aquí) | 0,749 | −10,0 % |
| Penetración Lj/H=0,3 | 0,766 | −8,0 % |
| Penetración Lj/H=0,6 | 0,780 | −6,3 % |
| Penetración Lj/H=1,2 | 0,802 | −3,6 % |
| Penetración Lj/H=2,0 | 0,819 | −1,6 % |

En el motor real (réplica de la auditoría sobre flujos de traza D-SCRE) el salto
protegida→volumen es −7,3 % de atrapado (139,2→126,8 mg). Ambas referencias coinciden:
la protección total es un sesgo, pero el peso correcto depende del chorro.
**Propuesta física:** peso de desplazamiento en la salida
`w_d ∝ V_d · exp(−L_j/H_eff)`, con `L_j` = penetración estimada del chorro de transfer
(longitud de penetración ∝ velocidad del chorro × tiempo de residencia hasta la pared
de escape, limitada por la altura cilindro disponible H_eff(θ) y deflexionada por el
ángulo de transfer), y en reversión el peso se invierte según gradiente de presión.
Magnitudes que deben entrar: velocidad/momento del chorro (Cd·A·f(p_carter/p_cil)),
dirección (ángulo de salida del transfer, posición relativa al escape), altura de
lumbreras y del pistón, densidad (chorro frío vs residual caliente: relación de
densidades vía T), inversión de flujo y turbulencia residual. La ponderación por
volumen es el caso Lj→0; la protección actual es Lj→∞. Estimar Lj/H ∈ [0,3; 2] desde
correlación de chorros en espacio confinado es falsable contra rig de trazador.

## 4. Cómo obtener parámetros sin perfiles prestados (diseño de motor nuevo)
Vía escalonada, de menor a mayor coste:
1. **Rig de barrido del cilindro objetivo** (método Blair: suministro constante, análisis
   de O₂/trazador): mide SEv(SR) → ajuste K (B96) o SRM/SCPD/SCAT (B90). Es la única vía
   con estatus de medición. Coste: banco + cilindro prototipo.
2. **CFD 3D del cilindro** (como Fleck/Honda o Rothbauer 2006-32-0059): barrido con
   movimiento de pistón, trazador; extraer SEv(SR) y Lj/H(θ); reducir a multizona 1D
   (metodología Brynych 2018). Debe validarse con presión (CFD sola no valida).
3. **Correlación geometría→perfil**: regresión SRM/SCPD contra descriptores
   (ancho total de transfers / perímetro, altura de escape, ángulo de chorro, n.º de
   transfers, distancia transfer–escape). Hoy no existe dataset público suficiente;
   construirlo exige (1) o (2) en ≥3 cilindros. Hasta entonces, **prohibido** presentar
   SCRE/YAM6 aplicados a otro motor como predicción: es hipótesis comparativa acotada.

## 5. SR y bypass (conforme, con límites)
SR a p instantánea coincide con SR ambiente en Cartwright a ±2° (ambos promedian ~1 atm
en entrega); con entrega a presión muy distinta divergen — usar denominador §1.5
(SV+CV) o invertir vía B96 si se integra. Bypass realizado ≠ solicitado solo si
outflow<requested (acotado, S≤0,17 solo YAM6; pico 23 g/s). Sin impacto en SCRE.

## 6. Veredicto
La estructura de zonas es correcta y conservativa; el talón de Aquiles es la identidad
del perfil y la regla de salida. Recomendación: implementar la familia Lj/H (P2 en
`PROPUESTAS.csv`) con default Lj/H estimado desde geometría y banda de incertidumbre
exportada; simultáneamente, curva SEv propia por rig/CFD para cada motor nuevo (P1).
Nunca seleccionar perfil por potencia.
