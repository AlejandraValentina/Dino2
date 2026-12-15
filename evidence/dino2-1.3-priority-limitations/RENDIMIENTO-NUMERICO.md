# Rendimiento numérico (L06/L16) — diagnóstico con hipótesis concreta

Hipótesis (de la etapa 1): la sensibilidad a la malla viene del conducto de
escape (tiempos de onda), no de la admisión (rellenado cuasi-estático).
Campaña mínima que la contrasta, caso de referencia a 6000 rpm
(`mesh.csv`), sin barridos abiertos:

| Familia | Celdas | Potencia eje | Tiempo |
|---|---:|---:|---:|
| Escape | 12 | 4125,7 W | 1,5 s |
| Escape | 24 | 4407,5 W (+6,8 %) | 1,7 s |
| Escape | 48 | 4511,9 W (+2,4 %) | 4,1 s |
| Escape | 96 | 4513,5 W (+0,03 %) | 12,3 s |
| Admisión | 8 / 12 / 24 / 48 | 4406,7 / 4407,5 / 4410,4 / 4411,2 W | 1,3–10,3 s |

- El escape converge recién hacia 48–96 celdas (24→48 todavía +2,4 %); la
  admisión es insensible (8→48 celdas: +0,1 %). La hipótesis se confirma:
  el coste útil está en resolver ondas del escape; refinar la admisión a
  48 celdas cuesta 6× sin cambiar el resultado.
- Consecuencia práctica (sin tocar ecuaciones ni presets): comparar
  configuraciones a igual malla de escape (24 celdas = preset rápido con
  sesgo conocido ~−2,3 % frente a 96; 48 = compromiso). Los valores
  absolutos a 12 celdas siguen sin ser publicables (coincide con el
  APTO CONDICIONADO de la etapa 1 y con L06).
- Conservación: balance de energía ~1e-13 J en toda la tabla; el error no
  es de conservación sino de fase de ondas.

## Periodicidad a alto régimen (L16, `highspeed-periodicity.csv`)

Mismo caso con `ResearchHighSpeed`, escape 24 celdas, barrido 12000–15000:

| rpm | Estado | Residuo periódico | Componente dominante |
|---:|---|---:|---|
| 12000 | Periodic (37 ciclos) | 2,9e-05 | escape · celda 1 · energía |
| 13500 | Periodic (53 ciclos) | 4,0e-05 | escape · celda 3 · momento |
| 15000 | OutsideDomain | — | validación de punto de operación |

El punto de 15000 rpm ni siquiera entra al integrador: la combustión
prescrita (355,4–454,4°) sale del tramo con lumbreras cerradas
(269,3–450,7°). Es un rechazo de dominio correcto y visible (no una
no-convergencia silenciosa): con avance/duración prescritos ese régimen
no es un punto utilizable sin rehacer la combustión. A 12000–13500 la
periodicidad se alcanza con el predominio en las primeras celdas del
escape, coherente con la sensibilidad de malla anterior.

## Estado

L06 **RESUELTA PARCIALMENTE** (diagnóstico cuantificado y regla de uso;
la convergencia formal <2 % exige 48+ celdas de escape en este caso).
L16 **RESUELTA PARCIALMENTE** (periodicidad verificada hasta 13500 en el
caso; 15000 bloqueado por dominio declarado, no por el integrador).
Sin optimizaciones de código en 1.3: ninguna hipótesis de coste/escalado
nuevo quedó demostrada como segura para las ecuaciones (los presets y el
diagnóstico de convergencia/auditoría numérica existentes se conservan).
