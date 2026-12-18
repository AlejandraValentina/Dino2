# Transiciones termodinámicas

`TwoZoneThermodynamics.MeasureConservativeReunion` evalúa el último estado zonal y la mezcla global a volumen fijo usando las mismas masas de especies y energía interna total. No añade energía ni fuerza la presión. Calcula entropía congelada por composición/zona antes y para la mezcla posterior.

| Referencia | EVO | p antes | p después | salto relativo | T_u / T_b antes | T mezclada después | ΔU | ΔS congelada |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 4T original | 450° | 525,727 kPa | 530,314 kPa | +0,8725% | 525,0 / 1450,8 K | 1245,0 K | 0 J | +0,04560 J/K |
| 2T original | 450,677° | 265,409 kPa | 268,608 kPa | +1,2053% | 533,8 / 1330,2 K | 1064,8 K | 0 J | +0,009144 J/K |

Los valores de `T_b` son de la región incorporada completa y no una temperatura de productos químicamente puros. La presión cambia porque a volumen y energía fijos la temperatura y el número de moles de una mezcla de composiciones distintas difieren de los de las dos zonas a presión común. La entropía congelada de mezcla aumenta en estos estados. No se impone igualación artificial de presión ni se añade energía.

Se deja la representación zonal activa hasta EVO, incluso en el caso 4T representativo donde se alcanza CA90 antes de abrir escape. La cola pendiente no es cero y el adaptador no modela reacción durante la fase abierta; no hay base para apagar dos zonas antes de EVO.
