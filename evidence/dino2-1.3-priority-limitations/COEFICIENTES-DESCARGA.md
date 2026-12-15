# Coeficientes de descarga (B2, L03)

## Estado de partida (sin cambio en 1.3)

- Mapa Cda de Blair A2.3 para el escape de Cartwright (medido en rig, con
  política fuera-de-dominio explícita): la única medición de puerto con
  trazabilidad completa del conjunto.
- Mapas `DischargeMap` genéricos (ports-v4 capacidad equivalente / área
  prescrita / tobera 0D) con rechazo fuera del casco: ningún mapa certifica
  fuera de su dominio.
- Escalares históricos (escape 0,74 / transfer 0,73 / lámina 0,72 en los
  ejemplos): hipótesis declaradas, no mediciones de estos motores.

## Implementado en 1.3

`src/Dino2.Core/GasDynamics/CdLibrary.cs`: biblioteca trazable de mapas con
dominio declarado (apertura × relación de presiones), dirección, fuente y
clase de dato (`Measured`/`Derived`/`Assumption`/...):

- Presets escalares-con-dominio para escape, transfer, admisión por pistón,
  láminas y disco (constantes en su grilla; la grilla es interpolación
  declarada). Fuera del dominio el mapa **rechaza** (nunca extrapola; sin
  plateau salvo la política explícita preexistente del Cda).
- `FromMeasuredGrid(...)` para grillas medidas del usuario (banco de flujo),
  exigiendo fuente y clase de dato.

No se inventan mapas «de literatura» sin fuente por puerto: para transfers,
láminas y disco de estos motores no hay mediciones con geometría fiel en el
repositorio (Fleck et al. SAE 972738 mide láminas en otro banco). Los mapas
Cd de las caras de escape auxiliares/boost usan el mismo contrato que el
principal (discharge 0D o ports-v4 con conducto propio).

## Evidencia (`cd-domain.csv`, caso de referencia a 5000 rpm)

| Variante | Estado | Potencia eje | Consultas al mapa de escape | Fuera de dominio |
|---|---|---:|---:|---:|
| Cd escalar histórico | ok | 5090,9 W | — (sin mapa) | no medible |
| Mapa biblioteca (0,74, ratio ≥0,05) | ok | 4818,0 W | 147 | **0 (0 %)** |

Con el dominio inicial del preset (ratio ≥0,2) la corrida era **rechazada**
fuera de dominio en el blowdown (comportamiento correcto, sin saturación
silenciosa); el dominio se amplió a 0,05 y la fracción fuera de dominio en
este caso es 0 %. La diferencia de potencia (−5,4 %) entre escalar y mapa
ports-v4 refleja el cierre distinto (capacidad equivalente resuelta al
estado mezclado), no un ajuste: ambos coeficientes son el mismo 0,74
declarado. En el caso Cartwright D de la etapa 3 el plateau cubría el 77 %
de las muestras (131/170 a 24 celdas): esa extrapolación sigue señalizada y
no la cura ningún preset.

Dependencias investigadas (dirección, apertura, presión): el contrato ya
separa forward/reverse y apertura×presión; Reynolds/Mach no se modelan
porque las fuentes disponibles no los resuelven para estos puertos — queda
declarado, no oculto.

## Estado

**RESUELTA PARCIALMENTE**: biblioteca con dominios trazables y medición de
la fracción fuera de dominio en el caso de referencia; la medición de
Cd/Cda por puerto y sentido en banco de flujo sigue siendo necesaria para
certificar escapes concretos (L03 no se cierra sin datos).
