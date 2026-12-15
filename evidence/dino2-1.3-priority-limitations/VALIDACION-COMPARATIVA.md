# Validación comparativa (B5, L01) y corrección de cifras de la auditoría

## Corrección documental (auditoría 1.2 vs originales de la etapa 3)

Las dos cifras de presión de la auditoría 1.2 no se contradicen: son
observables distintos de la misma campaña
(`evidence/final-stage-03-experimental-validation/execution/INFORME.md`):

- **Presión de cilindro en ventana de expansión** (Fig. 5.33, 5 nudos):
  RMSE 7,89 bar (contrato C escalar) / 9,01 bar (D plateau), sesgo
  −6,5/−7,6 bar, ruido de lectura ~1,5 bar. Es el «RMSE 9 bar (σ 1,5)» de
  la MATRIZ L01 (caso D).
- **Presión de escape a 100 mm** (p/p_atm, por subfases): RMSE 0,26–0,47,
  lectura σ≈0,08 p/p_atm. Es el «RMSE 0,34 con σ≈0,08» de
  AUDITORIA-CIENTIFICA (promedio de subfases, en unidades relativas).

La única cifra imprecisa es el «+12 %» de potencia de la MATRIZ L01:
a 11 740 rpm, eje 30,920 kW (C) y 28,421 kW (D plateau) frente a
26,0±0,7 kW de banco ⇒ **+18,9 % (C) / +9,3 % (D)**. La matriz actualizada
corrige ese valor. El veredicto de la etapa 3 (13 FAILED / 177 NOT VALIDATED
/ 0 VALIDATED) se conserva intacto: ninguna corrida 1.3 lo reevalúa.

## Comparativa 1.3 (X30 Senior, `x30-comparative.csv`)

Configuración de la biblioteca externa (solo lectura, rol
`held_for_comparison`), banco digitalizado de la misma biblioteca
(6500–10000 rpm). No se ajustó ningún parámetro a la potencia de banco.

| rpm | Banco | Base 1.2/zonas (error) | Perfil geométrico 1.3 |
|---:|---:|---:|---|
| 7000 | 8,88 kW | 9,72 kW (+0,85 kW, +9,5 %) | falla (ver abajo) |
| 8500 | 12,04 kW | 11,03 kW (−1,01 kW, −8,4 %) | falla |
| 10000 | 15,25 kW | 15,77 kW (+0,52 kW, +3,4 %) | falla |

Base: DR 1,09–1,15, SEv 0,92–0,93, TE 0,48–0,53 — magnitudes plausibles con
errores de ±4–10 % y signo alternante (forma de curva no reproducida, como
ya dictaminaba la etapa 3 para los proxies X30: FAILED en régimen del pico).

Perfil geométrico: la corrida colapsa el paso en el ciclo 2–4
(`NumericalStateException`, igual que en el caso sintético de
BARRIDO-GEOMETRICO). No hay, por tanto, mejora atribuible al modelo
geométrico en el solver: la curva de banco es utilizable como
caracterización, su realización protegida no.

## ¿Mejoran los modelos 1.3 la capacidad predictiva?

No de forma demostrable con los datos disponibles:

- Barrido geométrico: sin realización estable en el solver (arriba).
- Entrainment: peor que Wiebe/MK sin calibración con p(θ) (COMBUSTION).
- Powervalve/colectores/boost: representación nueva verificada, sin motor
  experimental con esas geometrías para contrastar.
- Cd de biblioteca: el caso de referencia queda dentro del dominio
  declarado (0 % fuera), pero eso no valida el coeficiente.

La capacidad predictiva absoluta sigue siendo **no validada**; la
comparativa condicionada de 1.2 se conserva. Caracterización y evaluación
quedan separadas: los casos X30/Cartwright de la etapa 3 no se usaron para
fijar ningún parámetro nuevo (los jets del perfil geométrico son hipótesis
declaradas; aun así el modelo no cierra en el solver).

## Estado L01

**NO RESUELTA** (sin datos experimentales nuevos por subsistema). La
auditoría queda corregida en los puntos anteriores.
