# Ecuaciones y dominios — barrido de referencia

Se usa SR volumétrico y SE volumétrica en el banco de referencia, ambas con el mismo volumen de normalización. `SC` es fracción de la entrega desviada directamente; `SR_eff=(1−SC)SR`.

| Cierre | Ecuación | Dominio del banco |
|---|---|---|
| Mezcla perfecta | `SE=1−e^(−SR_eff)` | `SR≥0`, `0≤SC<1` |
| Desplazamiento perfecto | `SE=min(SR_eff,1)` | `SR≥0`, `0≤SC<1` |
| Desplazamiento + mezcla | `SE=SR_eff` si `SR_eff≤SRpd`; de otro modo `SE=1−(1−SRpd)e^(−(SR_eff−SRpd))` | `SRpd>0`, `SRpd≤SR_eff,max`, `0≤SC<1` |

Para los tres cierres, `TE=SE/SR` cuando `SR>0`. La curva tabulada comienza en `(0,0)`, se muestrea cada `0.001` y se valida que `0≤SE≤min(1,SR)` y `0≤ΔSE≤ΔSR`; esto mantiene tracer fresco y pureza incremental entre cero y uno. El código no declara incertidumbre experimental para un límite analítico (`StandardUncertaintySe=0` significa que no se ajustó una distribución, no que el motor real tenga incertidumbre nula).

La implementación del ciclo de mezcla perfecta no fuerza una curva ideal contra un flujo 1D variable: utiliza la ruta de composición mezclada del estado agregado. En consecuencia, su `SE(SR)` resultante depende del ciclo completo y no tiene que coincidir exactamente con la ecuación de banco en una máquina real. Los otros dos perfiles son válidos como bancos analíticos; el evento de agotamiento de bulk impide hoy su uso como cierre de ciclo.

