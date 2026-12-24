# REG-SCI-01-FU-01 — Informe de investigación

## Documentar la constante de tiempo de combustión extrapolada en zona agotada

**Estado del análisis:** hipótesis de la tarea **confirmada por inspección estática del código**. La divulgación propuesta es necesaria y el parche debe limitarse a documentación/comentario. No se ejecutaron pruebas en esta sesión; los resultados de ejecuciones anteriores se atribuyen a los informes previos que los registran.

**Alcance:** analizar exclusivamente esta copia de Dino2. El manifiesto (`_hybrid_evidence/manifest.json:9-20`) enumera 550 archivos copiados, sin evidencia adicional clasificada como copiada y sin `.git`; por tanto, los logs de `.git/dino2-autonomy/` no están disponibles en esta copia aislada y no se afirma su inexistencia en el repositorio real. No se editó producto.

---

## 1. Hipótesis

### H1 — Principal: `tau` en zona agotada usa una velocidad laminar extrapolada

Cuando `massU <= 1e-14 kg`, la temperatura usada para calcular la velocidad laminar es la de gases quemados, no la de la mezcla fresca pendiente. En el caso registrado de la falla original esa temperatura fue ≈2009 K, fuera del rango práctico 350–700 K. Como `ConditionedBurn.LaminarSpeed` no impone una cota superior de temperatura, la ley de potencias se extrapola y produce una `sl` mayor, con lo que `tau = scale/sl` queda artificialmente acortado.

### H2 — Alternativa: la extrapolación es inocua porque la tasa de arrastre es cero

**Parcialmente verdadera, pero incompleta.** Es cierto para el canal de arrastre: sin masa fresca no hay entrainment. Es **falsa como justificación completa**, porque el mismo `tau` extrapolado controla la combustión de primer orden de la mezcla ya arrastrada y pendiente (`pending/tau`). La revisión previa ya señaló esta laguna: los informes afirman «pending keeps burning» y «tau no diverge», pero no divulgan que ese `tau` procede de una velocidad laminar extrapolada (`docs/autonomy/reports/REG-SCI-01-review-1-consult-5.json:10`).

### H3 — Alternativa: el comportamiento extrapolado se aplica igual a ambas correlaciones laminares

**Rechazada por inspección.** Solo la correlación Metghalchi y Keck 1982 (`ConditionedBurn.LaminarSpeed`) extrapola sin cota superior de temperatura. La correlación Metghalchi 1977 (`Metghalchi1977IsooctaneSpeed`) lanza `ArgumentOutOfRangeException` fuera de 298–750 K. Por tanto, cualquier texto divulgativo debe limitarse explícitamente a la correlación 1982.

---

## 2. Cadena de evidencia en esta copia

### 2.1 Sustitución de la temperatura cuando la zona no quemada está agotada

- El umbral es `MinimumZoneMassKg = 1e-14` en `src/Dino2.Core/Combustion/TwoZoneThermodynamics.cs:136`.
- En `Resolve`, si `mu <= MinimumZoneMassKg`, la temperatura no quemada `tu` se sustituye por la temperatura de gases quemados (o 300 K si tampoco hay masa quemada): `TwoZoneThermodynamics.cs:145-147`.
- El caso real que originó REG-SCI-01 reportó `Tu=2009,22 K`, `p=795674 Pa`, `phi=1`, residuo `0,013547`, correlación `MetghalchiKeck1982Isooctane` (`docs/autonomy/reports/REG-SCI-01-research.md:18`). Ese valor de ~2009 K es **del caso registrado**, no una constante universal: la temperatura de gases quemados depende del estado.

### 2.2 Omisión de la guarda de dominio en el acoplador

- `EntrainmentTwoZoneCoupler.Evaluate` calcula `rho = 0` si `massU <= 1e-14` (`src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs:80`).
- La expresión `inCorrelationDomain` comienza con `massU <= 1e-14 ||`, omitiendo la comprobación de dominio solo en zona agotada (`EntrainmentTwoZoneCoupler.cs:90`). El comentario existente (`EntrainmentTwoZoneCoupler.cs:83-89`) explica la sustitución, la tasa cero y que la mezcla pendiente sigue quemando, pero **no menciona que `sl` y `tau` se evalúan con la temperatura sustituida ni que eso es una extrapolación**.
- La guarda sigue vigente con masa fresca: el test de regresión exige `OutsideCorrelationDomain` para mezcla fresca a 800 K (`tests/Dino2.Reactive.Tests/Program.cs:346-349`), y el caso agotado exige `InsideDomain` con tasa cero (`Program.cs:340-343`).

### 2.3 Evaluación de `sl` a la temperatura de gases quemados

- Si hay masa fresca, `flameTemperature = point.UnburnedTemperatureK`; en caso contrario, `point.BurnedTemperatureK` (`EntrainmentTwoZoneCoupler.cs:105`).
- Para la correlación 1982 se llama a `ConditionedBurn.LaminarSpeed(flameTemperature, ...)` (`EntrainmentTwoZoneCoupler.cs:109`); para la de 1977, a `Metghalchi1977IsooctaneSpeed(flameTemperature, ...)` (`EntrainmentTwoZoneCoupler.cs:111`).
- A continuación: `flameSpeed = sl + turbulence`, `scale = ...`, `tau = scale / sl` (`EntrainmentTwoZoneCoupler.cs:118-120`).
- La tasa de arrastre devuelta es cero en zona agotada: `rate = massU > 1e-14 ? rho * FrontArea * flameSpeed : 0` (`EntrainmentTwoZoneCoupler.cs:152`). Existe una segunda guarda equivalente en el consumo de zonas: `rateE = massU <= MinimumZoneMassKg ? 0 : ...` (`TwoZoneThermodynamics.cs:206`).

### 2.4 La ley de potencias de 1982 no tiene cota superior de temperatura

- El rango práctico auditado es 350–700 K y 1–50 atm (`src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:34-43`). Es una declaración de dominio de la correlación, no una restricción algebraica de `LaminarSpeed`.
- `LaminarSpeed` solo exige estado finito, `temperature > 0`, `pressure > 0`, `phi` en 0,8–1,5 y residuo en 0–0,2 (`ConditionedBurn.cs:51-54`), y calcula

  `sl = (0,2632 − 0,8472(phi−1,13)²) · (T/298)^(2,18−0,8(phi−1)) · (p/101325)^(−0,16+0,22(phi−1)) · (1−2,1·residuo)`

  (`ConditionedBurn.cs:55-57`).
- Con entradas admisibles, `sl > 0` y finito: el factor de referencia es positivo en todo `phi ∈ [0,8; 1,5]` y `(1−2,1·residuo) > 0` para residuo ≤ 0,2. Por eso la afirmación previa «`tau` no diverge» (`REG-SCI-01-research.md:125`) es cualitativamente correcta; lo que falta es divulgar que el valor es extrapolado.

### 2.5 ¿Dónde se usa el `tau` extrapolado?

- El adaptador 4T pasa `coupling.BurnUpTimeS` como tiempo de combustión de primer orden (`src/Dino2.Core/Thermochemistry/ReactiveEntrainmentAdapter.cs:82-83`).
- En el avance de dos zonas, la tasa de quema de la mezcla pendiente es `pending / BurnUpTimeS` cuando hay pendiente (`TwoZoneThermodynamics.cs:209`), con topes por combustible y oxígeno que también dividen por `BurnUpTimeS` (`TwoZoneThermodynamics.cs:219-222`). Esos topes **no corrigen** la extrapolación: escalan con el mismo `tau`.
- El término laminar superficial `rho*A*sl` del adaptador (`ReactiveEntrainmentAdapter.cs:79-81`) es cero en zona agotada porque `rho = 0`, pero la traza exporta igualmente `LaminarSpeedMPerS`, `EffectiveFlameSpeedMPerS` y `BurnUpTimeS` extrapolados (`ReactiveEntrainmentAdapter.cs:135-140`), con riesgo de lectura física indebida si no se documenta.
- Conclusión intermedia: la extrapolación es aceptable **como cierre numérico que no cancela la combustión pendiente ni el arrastre (correctamente cero)**, pero **no está validada físicamente** y acorta el tiempo de quema de la pendiente en un factor que debe declararse incierto.

### 2.6 Cuantificación analítica del acortamiento (cálculo derivado, no ejecución)

Para el mismo `phi`, presión y residuo, los factores de presión y residuo se cancelan en el cociente y queda

`sl(Tb)/sl(Tref) = (Tb/Tref)^(2,18 − 0,8(phi−1))`, `tau_extrapolado/tau_ref = inverso`.

Con `phi = 1` (exponente 2,18), `Tb = 2009,22 K` (caso registrado) y `Tref ≈ 500 K` (temperatura fresca en el encendido, según `REG-SCI-01-implementation.md:9`):

- `sl` extrapolado ≈ **20,7×** el valor a 500 K; `tau` ≈ **0,048×** (unas 21 veces más corto). Esto confirma la estimación «~20×» de la revisión previa (`REG-SCI-01-review-1-consult-5.json:10`).
- Frente al extremo superior del dominio, 700 K: cociente ≈ **9,97×** en `sl`. Es decir, incluso tomando la referencia más favorable dentro del rango, `tau` queda del orden de diez veces más corto.
- El exponente depende de `phi` (`phi=0,8 → 2,34`; `phi=1,5 → 1,78`), por lo que el factor exacto varía con el caso; la dirección (acortamiento fuerte) no.

Este cálculo es una consecuencia algebraica de `ConditionedBurn.cs:55-57`; no se midió ninguna salida de Dino2 para obtenerlo.

### 2.7 Asimetría con la correlación de 1977 (hallazgo adicional)

- `Metghalchi1977IsooctaneSpeed` exige 298–750 K, 0,4–40 atm, `phi = 1` y residuo 0–0,2, y lanza en caso contrario (`ConditionedBurn.cs:19-24`); el test fija el rechazo a 751 K (`Program.cs:378`).
- En zona agotada, la rama 1977 del acoplador evaluaría esa función a `Tb` (≈2009 K en el caso tipo), por lo que **lanzaría `ArgumentOutOfRangeException` en vez de extrapolar**, pese a que la omisión de dominio de la línea 90 se aplica a ambas correlaciones.
- Implicación para FU-01: el comentario/nota debe decir «correlación Metghalchi y Keck 1982». La conducta de la rama 1977 en zona agotada es una cuestión separada que requiere su propia decisión (paso siguiente verificable en §5); no debe resolverse cambiando física dentro de una tarea de documentación.

### 2.8 Estado actual de la divulgación (vacío confirmado)

- El comentario vigente en el acoplador (`EntrainmentTwoZoneCoupler.cs:83-89`) no menciona la extrapolación de `sl` ni el acortamiento de `tau`.
- El informe de implementación afirma que la mezcla pendiente continúa quemándose y que no se relaja el rango 350–700 K (`docs/autonomy/reports/REG-SCI-01-implementation.md:23-24`), sin divulgar la extrapolación.
- El test de regresión solo fija estado y tasa cero (`Program.cs:340-343`); no fija ningún valor de `LaminarSpeedMPerS` ni de `BurnUpTimeS` en zona agotada.
- Por tanto, los criterios 1 y 2 de aceptación de FU-01 **aún no están cumplidos en esta copia**.

---

## 3. Bibliografía comprobable en la copia

- Metghalchi, M. y Keck, J. C. (1982), *Combustion and Flame* 48, pp. 191–210, DOI `10.1016/0010-2180(82)90127-4`, ecuaciones 16–18 y tabla 3A para iso-octano: citado en `docs/validacion-experimental.md:14`, `docs/modelo-termoquimico.md:64` y con paginación en `docs/autonomy/reports/SCI-05-research.md:266` (vía grep). El comentario de código reproduce la misma atribución (`ConditionedBurn.cs:34-37`).
- Metghalchi (1977), tesis del MIT, tablas 7/9, ajuste estequiométrico distinto: `ConditionedBurn.cs:14-18`.
- Estos DOI se transcriben tal como figuran en el repositorio; su resolución web no se comprobó en esta sesión sin acceso a red. **Ningún dato experimental en la copia respalda la ley de potencias a ~2009 K aplicada a mezcla fresca pendiente**: la extrapolación es un cierre numérico, no evidencia de validez física. Reproducir el ajuste publicado no valida Dino2 (`docs/validacion-experimental.md:14`).

---

## 4. Recomendación de parche acotado (sin cambio de física)

1. **Comentario en `EntrainmentTwoZoneCoupler.cs`**, junto a `flameTemperature`/`sl`/`tau` (líneas 105–120) o extendiendo el de 83–89, con texto del siguiente tenor (a ajustar por el implementador, manteniendo la acotación a la correlación 1982):

   > Exhausted unburned zone (`massU <= 1e-14`): there is no fresh mixture to entrain (rate = 0 below), but `sl` for the 1982 correlation is still evaluated at the substituted burned-gas temperature (~2009 K in the REG-SCI-01 case), far outside the 350–700 K practical range. `ConditionedBurn.LaminarSpeed` has no upper temperature bound, so `sl` is a power-law extrapolation and `tau = scale/sl` is correspondingly shortened (roughly an order of magnitude or more versus any in-range fresh temperature). This is acceptable only as a non-cancelling closure: entrainment is zero, and pending mixture keeps burning first-order through this `tau`. The extrapolated magnitude is unvalidated and uncertain; it is not a physical fresh-mixture flame speed. The 1977 correlation instead rejects temperatures above 750 K.

2. **Nota en el informe de implementación** (`REG-SCI-01-implementation.md`, sección de limitaciones) o en el informe de implementación de FU-01: registrar la misma divulgación y la incertidumbre del factor de acortamiento, remitiendo a `EntrainmentTwoZoneCoupler.cs:105-120,152` y `TwoZoneThermodynamics.cs:209`.

3. No tocar: `massU <= 1e-14`, el rango 350–700 K, tolerancias, la ley de potencias ni ningún otro comportamiento.

---

## 5. Plan de validación concreto para el implementador/verificador

1. **Parche:** solo comentario y/o nota de informe según §4. Comprobar con `git diff` que no cambia ninguna línea ejecutable ni ningún literal numérico.
2. **Compilación (criterio 4):** `dotnet build tests/Dino2.Reactive.Tests -c Release` desde la raíz → debe dar 0 advertencias / 0 errores.
3. **Regresión acotada:** `dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --two-zone-thermo-only` → el grupo «Two-zone flame geometry…» debe seguir pasando, incluidos el caso agotado (`InsideDomain`, tasa 0) y la guarda a 800 K (`Program.cs:339-349`). Un cambio de solo comentario no debería alterar ningún resultado; la suite completa corresponde al verificador, como ya ocurriera en REG-SCI-01 (`REG-SCI-01-implementation.md:40`).
4. **Cuestión diferida (FU separada, no bloqueante si el texto se acota a 1982):** construir en `Dino2.Reactive.Tests` el estado agotado de `Program.cs:331-343` con `LaminarCorrelation = Metghalchi1977ThesisIsooctaneStoichiometric` y observar si `Evaluate` lanza `ArgumentOutOfRangeException` por la guarda de 750 K de `ConditionedBurn.cs:22-24`. El resultado decidirá si se abre una tarea de corrección de esa rama; FU-01 no debe anticiparla.

---

## 6. Limitaciones e incertidumbres

- **Sin ejecución en esta sesión:** todo lo anterior es inspección estática más un cálculo algebraico del cociente de velocidades. Los resultados «compilación 0/0», «23/24» y «2/2 con `--two-zone-thermo-only`» proceden de los informes previos (`REG-SCI-01-implementation.md:30-34`), no de una verificación propia.
- **`massU` del caso real inferido, no medido:** se deduce del mensaje `Tu=2009,22 K` y del camino de código; no se instrumentó en tiempo de ejecución (`REG-SCI-01-implementation.md:39`).
- **~2009 K no es universal:** es la temperatura de gases quemados del caso registrado; otros estados darán otros valores, siempre fuera del rango 350–700 K en régimen quemado.
- **Magnitud del impacto en la pendiente no cuantificada en esta copia:** si la masa pendiente en el agotamiento es pequeña, el efecto calorífico será pequeño, pero esa magnitud no está medida en la evidencia disponible; por eso la divulgación debe hablar de incertidumbre, no de inocuidad.
- **Logs no accesibles en esta copia:** el manifiesto declara ausencia de `.git` (`_hybrid_evidence/manifest.json:20`); las cifras de ejecuciones previas se aceptan solo como citas de informes, pendientes de re-verificación por el verificador con el repositorio completo.
- Esto es una corrección de **divulgación**, no una validación científica de la correlación ni de la extrapolación (`docs/autonomy/MISSION.md:7`).

---

## 7. Conclusión

La hipótesis de la tarea es correcta y está acotada: en zona agotada (`massU <= 1e-14`), con la correlación Metghalchi y Keck 1982, `sl` se evalúa a la temperatura de gases quemados sustituida (~2009 K en el caso registrado), fuera del rango práctico 350–700 K, y `tau = scale/sl` resulta del orden de **10–21 veces más corto** que a cualquier temperatura fresca dentro del rango. La tasa de arrastre cero hace aceptable el uso como cierre que no cancela la combustión pendiente, pero el `tau` extrapolado sí gobierna esa combustión de primer orden (`pending/tau`), de modo que su magnitud conlleva una incertidumbre que hoy no está divulgada ni en el comentario del acoplador ni en el informe de implementación. El parche correcto es exclusivamente documental, con mención expresa a la correlación 1982 y a la conducta distinta de la de 1977, seguido de compilación 0/0 y del grupo acotado de Reactive.
