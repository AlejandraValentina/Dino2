# REG-SCI-01-FU-02 — Definir y probar la correlación laminar 1977 en zona no quemada agotada

**Informe de investigación — Rol investigador**

- **Destino previsto:** `docs/autonomy/reports/REG-SCI-01-FU-02-research.md` (este texto es su contenido completo; en esta sesión no se ha guardado ningún archivo).
- **Estado:** hipótesis principal **confirmada por inspección estática**, con una trampa adicional de presión identificada por cálculo algebraico pendiente de medición en la reproducción. Comportamiento recomendado definido en §4. **Corrección no implementada en esta tarea.**
- **Método y límites de sesión:** solo lectura de esta copia temporal. No se ejecutaron pruebas ni compilaciones, no hubo terminal ni acceso web, y no se editó producto. El manifiesto declara que en esta copia no hay `.git` y que «los tests no se ejecutaron en esta copia» (`_hybrid_evidence/manifest.json:20`); los logs de `.git/dino2-autonomy/` citados en el objetivo no están disponibles aquí, lo que no permite concluir su ausencia en el repositorio real. Los resultados de ejecuciones anteriores se atribuyen a los informes que los registran.

---

## 0. Resumen y veredicto

La guarda introducida por REG-SCI-01 (`massU <= 1e-14 ||`, `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs:90`) omite el chequeo de dominio de **ambas** correlaciones cuando la zona no quemada está agotada. Para 1982 eso basta en la dimensión temperatura porque `ConditionedBurn.LaminarSpeed` no tiene cota superior de temperatura y extrapola la ley de potencias. Para 1977 **no basta**: tras la guarda, el acoplador llama a `Metghalchi1977IsooctaneSpeed(flameTemperature, …)` (`EntrainmentTwoZoneCoupler.cs:123-124`) con la temperatura de gases quemados sustituida, y esa función rechaza todo lo que salga de 298–750 K lanzando `ArgumentOutOfRangeException` (`src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:22-24`). La excepción escapa de `Evaluate` sin convertirse en el estado `OutsideCorrelationDomain` que los adaptadores sí convierten en `ModelDomainException` con contexto.

El comportamiento coherente recomendado (§4) es: en zona agotada y solo para la correlación 1977, **no evaluar la correlación a la temperatura sustituida fuera de dominio**, sino obtener un `sl` de cierre finito y positivo proyectando las entradas sobre el dominio de la propia correlación 1977 (298–750 K, 0,4–40 atm, φ=1, residuo 0–0,2), con la tasa de arrastre exactamente cero y `tau = scale/sl` finito para que la mezcla pendiente siga quemando. Ese `sl` debe documentarse como **valor de cierre no físico**, no como velocidad de llama válida a temperatura de gases quemados. La rama 1982, la rama de mezcla fresca (que sigue rechazando fuera de dominio devolviendo `OutsideCorrelationDomain`) y las tolerancias quedan intactas.

---

## 1. Hipótesis contrastadas

| ID | Hipótesis | Contraste en esta copia | Veredicto |
|---|---|---|---|
| H1 | Con `massU <= 1e-14`, `Tb > 750 K` y correlación 1977, `Evaluate` lanza `ArgumentOutOfRangeException` pese a la guarda REG-SCI-01 | Guarda omitida en `:90-99`; `flameTemperature = point.BurnedTemperatureK` en `:118`; llamada 1977 en `:123-124`; rechazo en `ConditionedBurn.cs:22-24`. La construcción de test existente ya genera `Tb` objetivo de 1800 K (`tests/Dino2.Reactive.Tests/Program.cs:331-334`), luego la temperatura por sí sola basta para predecir el lanzamiento | **Confirmada por inspección estática.** Reproducción ejecutable pendiente (paso P1 de §7) |
| H2 | Basta con acotar/tratar solo la temperatura para que el caso agotado existente devuelva `InsideDomain` con 1977 | La construcción existente calcula el volumen a 500 K/2 MPa (`Program.cs:286-287`) y pone productos a 1800 K; la presión de `Resolve` resultante es del orden de 2 MPa × (1800/500) ≈ 7 MPa > 40 atm (4,05 MPa), el límite de presión 1977 (`ConditionedBurn.cs:10`). Estimación algebraica de orden de magnitud, no medición: el implementador debe registrar `point.PressurePa` antes de `Evaluate` | **En riesgo / insuficiente.** Aunque la estimación fallara para este caso concreto, un cierre solo-T seguiría lanzando por presión/φ/residuo en otros estados agotados. El cierre debe tratar todas las dimensiones (§4) |
| H3 | Devolver `OutsideCorrelationDomain` en zona agotada-1977 es coherente | Los adaptadores convierten cualquier estado ≠ `InsideDomain` en `ModelDomainException` que aborta la simulación (`ReactiveEntrainmentAdapter.cs:65-68`; `TwoStrokeEntrainmentAdapter.cs:33-34`). Reproduce el patrón de aborto espurio de REG-SCI-01 en un estado con arrastre correctamente cero | **Rechazada** |
| H4 | Extrapolar la fórmula 1977 a `Tb` sin chequeo, en paralelo a 1982 | Crearía un segundo evaluador sin dominio para una correlación cuyo contrato explícito es rechazar fuera de 298–750 K (`ConditionedBurn.cs:14-24`; test `Reject(751 K)` en `Program.cs:378`). A 1800–2009 K amplifica `sl` ~6–10× sobre el valor en el borde del dominio (§5) | **Rechazada como recomendación primaria** (ver §3) |
| H5 | Usar la correlación 1982 como respaldo solo para `tau` en zona agotada-1977 | Sustituiría silenciosamente un ajuste por otro; el resultado exporta `LaminarSpeedMPerS` sin campo de correlación (`ReactiveEntrainmentAdapter.cs:135`; `TwoStrokeEntrainmentAdapter.cs:97`), así que la traza atribuiría el valor 1982 a una configuración 1977 | **Rechazada** |
| H6 | En zona agotada basta `sl = NaN/0` o `tau = Infinity` porque el arrastre es cero | `NaN` envenena el término de superficie laminar `rho·A·sl` (0·NaN = NaN; `ReactiveEntrainmentAdapter.cs:79-81`, `TwoStrokeEntrainmentAdapter.cs:42-44`). `tau = ∞` detiene la quema de pendiente (`pending/tau` = 0 y topes proporcionales a 1/`tau`; `TwoZoneThermodynamics.cs:209,219-222`). `tau = 0` produce derivadas infinitas | **Rechazada** (detalle en §2.4) |

---

## 2. Cadena de evidencia

### 2.1 Sustitución de temperatura en zona agotada

- El umbral es `MinimumZoneMassKg = 1e-14` (`src/Dino2.Core/Combustion/TwoZoneThermodynamics.cs:136`).
- En `Resolve`, si `mu <= MinimumZoneMassKg`, la temperatura no quemada `tu` se sustituye por la de gases quemados: `TwoZoneThermodynamics.cs:145-147`. La presión común se calcula con esa `tu` (`:151`) y se exige fina y positiva (`:152`).
- El caso real que originó REG-SCI-01 reportó `Tu = 2009,22 K`, `p = 795674 Pa`, `phi = 1`, residuo `0,013547` con la correlación 1982 (`docs/autonomy/reports/REG-SCI-01-FU-01-research.md:33`). Ese ~2009 K es del caso registrado, no una constante universal.

### 2.2 La guarda REG-SCI-01 omite el dominio para ambas correlaciones, pero solo protege el pre-chequeo

- `rho = 0` si `massU <= 1e-14` (`EntrainmentTwoZoneCoupler.cs:80`).
- `inCorrelationDomain` comienza con `massU <= 1e-14 ||` y solo si hay masa fresca evalúa el `switch` por correlación: 1982 → `IsWithinPracticalRange(350–700 K, …)` (`:92-94`); 1977 → `IsWithinMetghalchi1977IsooctaneRange(point.UnburnedTemperatureK, …)` (`:95-97`). Si no hay masa fresca, la expresión cortocircuita a `true` para las dos.
- Si el pre-chequeo falla con masa fresca, `Evaluate` devuelve `OutsideCorrelationDomain` con `sl/tau = NaN` (`:100-103`) sin llamar nunca a la función de velocidad. **Esa es la única protección**: la guarda evita el pre-chequeo en zona agotada, pero no evita la llamada posterior.

### 2.3 La llamada posterior: 1982 extrapola, 1977 rechaza

- `flameTemperature = massU > 1e-14 ? point.UnburnedTemperatureK : point.BurnedTemperatureK` (`EntrainmentTwoZoneCoupler.cs:118`). En zona agotada con productos presentes, ` point.BurnedTemperatureK` coincide con la `tu` sustituida de `Resolve`.
- El comentario FU-01 ya divulgado (`:105-117`) reconoce que para 1982 `sl` se evalúa a ~2009 K fuera del rango 350–700 K y que «The 1977 correlation instead rejects temperatures above 750 K» (`:115-116`), pero no define qué debe hacer la rama 1977 en zona agotada.
- **1977:** `IsWithinMetghalchi1977IsooctaneRange` exige temperatura 298–750 K, presión 0,4–40 atm, `|phi−1| ≤ 1e-10` y residuo 0–0,2 (`ConditionedBurn.cs:7-12`); `Metghalchi1977IsooctaneSpeed` lanza `ArgumentOutOfRangeException(nameof(temperature), …)` si cualquier dimensión sale del rango (`:19-24`), y solo entonces aplica la tabla de ajuste estequiométrico de la tesis MIT (tablas 7/9, interpolación lineal en residuo) y la ley `s0·(T/298)^alpha·(p/101325)^beta` (`:14-31`).
- **1982:** `LaminarSpeed` solo exige estado finito y positivo, `phi ∈ [0,8; 1,5]` y residuo 0–0,2, **sin cota superior ni inferior de temperatura ni de presión** más allá de `p > 0` (`ConditionedBurn.cs:51-54`), y calcula la ley de potencias (`:55-57`). Por eso la omisión de la guarda «funciona» para 1982 en temperatura/presión: no porque el dominio se respete, sino porque la función no lo impone. Nótese que incluso 1982 sigue lanzando `ArgumentException` si φ/residuo salen de sus rangos algebraicos (`:53-54`): la omisión nunca fue una exención completa.

### 2.4 Qué consume `sl` y `tau` en zona agotada (por qué no pueden ser NaN/0/∞)

- `flameSpeed = sl + turbulence`, `scale = …`, `tau = scale / sl` (`EntrainmentTwoZoneCoupler.cs:131-133`). Los retornos tempranos por geometría no representable ya llevan ese `sl/tau` con tasa 0 (`:140-142`, `:149-151`), y el retorno `InsideDomain` lleva `rate = massU > 1e-14 ? rho·A·flameSpeed : 0` (`:165,169-171`): **el arrastre es cero en zona agotada independientemente de `sl`**.
- Los adaptadores pasan `coupling.BurnUpTimeS` como tiempo de quemado de primer orden al forzamiento de dos zonas (`ReactiveEntrainmentAdapter.cs:82-83`; `TwoStrokeEntrainmentAdapter.cs:45-46`) y el término laminar superficial `UnburnedDensity·FlameArea·LaminarSpeed` (`ReactiveEntrainmentAdapter.cs:79-81`; `TwoStrokeEntrainmentAdapter.cs:42-44`), que en zona agotada vale 0 solo si `sl` es finito (`rho = 0`).
- En `TwoZoneThermodynamics.Evaluate`, la tasa de quema de la mezcla pendiente es `pending / BurnUpTimeS` (`:209`), con topes por combustible y oxígeno que también dividen por `BurnUpTimeS` (`:219-222`); el arrastre interno también se anula en zona agotada (`:206`). Es decir: **en zona agotada, `tau` es el único canal por el que `sl` afecta a la dinámica** (la quema de la pendiente ya arrastrada), además de los campos de traza `LaminarSpeedMPerS`, `EffectiveFlameSpeedMPerS` y `BurnUpTimeS` que exportan ambos adaptadores (`ReactiveEntrainmentAdapter.cs:135-140`; `TwoStrokeEntrainmentAdapter.cs:97-102`).
- Ninguno de los dos adaptadores envuelve `Evaluate` en `try/catch`: la llamada de los RK4 (`ReactiveEntrainmentAdapter.cs:62-64,85-87`; `TwoStrokeEntrainmentAdapter.cs:28-32,49-52`) y la llamada final de geometría (`ReactiveEntrainmentAdapter.cs:113-118`; `TwoStrokeEntrainmentAdapter.cs:74-80`) dejan escapar la `ArgumentOutOfRangeException` tal cual, sin el contexto `Tu/p/phi/residuo/correlación` que sí lleva la `ModelDomainException` de dominio (`ReactiveEntrainmentAdapter.cs:65-68`). Alcance de esta afirmación: los adaptadores leídos; no se inspeccionaron los llamadores superiores.

### 2.5 Estado actual de las pruebas (huecos exactos)

- **Caso agotado actual (1982):** productos estequiométricos escalados a 0,001 kg con energía a 1800 K, zona no quemada y pendiente a cero (`Program.cs:331-334`); se afirma `UnburnedTemperatureK > 700` tras la sustitución (`:337-338`) y `InsideDomain` con tasa 0 (`:339-343`), usando los parámetros por defecto, que son 1982 (`:301`; defecto en `EntrainmentTwoZoneCoupler.cs:32`). Este test **no afirma ningún valor de `sl` ni de `tau`** en zona agotada.
- **Guarda fresca actual (1982):** mezcla fresca a 800 K → `OutsideCorrelationDomain` (`Program.cs:346-349`). Correcta, pero es la guarda 1982 (350–700 K), no la 1977.
- **Nivel función 1977:** rango aceptado a 715 K, valores de referencia a 298 K (0,2700 / 0,2371 / 0,1850) y rechazo a 751 K y con φ=0,99 (`Program.cs:369-379`). Cubre `ConditionedBurn`, **no** la ruta del acoplador: no existe ningún caso con `LaminarCorrelation = Metghalchi1977ThesisIsooctaneStoichiometric` en zona agotada ni un rechazo de mezcla fresca 1977 a nivel `Evaluate`. Esos dos casos son exactamente los criterios 1 y 2 de la tarea.
- **Línea de trabajo previa:** FU-01 ya difirió esta cuestión («construir el estado agotado … con `Metghalchi1977…` y observar si `Evaluate` lanza `ArgumentOutOfRangeException`», `REG-SCI-01-FU-01-research.md:119`; reiterado en `REG-SCI-01-FU-01-implementation.md:45` y en el dictamen `REG-SCI-01-FU-01-review-1.json:10`). Esta tarea FU-02 es esa cuestión separada.

### 2.6 Dos trampas diagnósticas para la reproducción

1. **Trampa de presión (H2):** la construcción del test (`Program.cs:286-287,331-334`) combina volumen de mezcla fresca a 500 K/2 MPa con productos a 1800 K. La presión de `Resolve` para ese estado es del orden de 7 MPa, por encima de los 40 atm del ajuste 1977. Si se confirma al registrar `point.PressurePa`, el caso agotado existente viola el dominio 1977 en **dos** dimensiones (T y p), y un arreglo que solo acote T seguirá lanzando. La estimación es algebraica (cociente de moles producto/fresca de orden unidad); no se leyó `ExhaustMixture`/`FreshMixture` en esta sesión, así que el paso obligatorio es medir `PressurePa` en la reproducción.
2. **Trampa de diagnóstico:** `Metghalchi1977IsooctaneSpeed` siempre nombra el parámetro `temperature` en su excepción (`ConditionedBurn.cs:23`), aunque el fallo sea de presión, φ o residuo. El test de reproducción debe registrar `(BurnedTemperatureK, PressurePa, phi, residual)` de `Resolve` antes de `Evaluate` para atribuir correctamente la causa.

---

## 3. Alternativas contrastadas para el comportamiento en zona agotada-1977

| Opción | Descripción | Ventaja | Objeción decisiva | Veredicto |
|---|---|---|---|---|
| **A. Proyección de cierre sobre el dominio 1977 (recomendada)** | En zona agotada-1977, evaluar la correlación 1977 en el punto del dominio más próximo: `T` acotada a [298,750], `p` a [0,4–40 atm], residuo a [0,0,2], φ ≡ 1; `rate = 0`; `tau = scale/sl` finito | Nunca llama a la correlación fuera de su dominio; nunca lanza por la temperatura (ni presión/φ/residuo) sustituidos; reutiliza la función y tabla existentes sin tocar `ConditionedBurn`; la proyección es identidad si el estado ya estuviera en dominio | El `sl` resultante es un cierre, no una velocidad física a `Tb`; el φ impuesto a 1 es una hipótesis estequiométrica adicional | **Adoptar**, documentando cierre e incertidumbre (§4–§5) |
| B. Acotar solo T a 750 K | Evaluar 1977 a `min(Tb,750)` con p/φ/residuo reales | Mínima | Sigue lanzando si p > 40 atm (trampa §2.6.1, esperable en la construcción existente), φ ≠ 1 o residuo > 0,2 | Rechazada por insuficiente |
| C. Devolver `OutsideCorrelationDomain` | Mantener el rechazo pero sin excepción | Hallazgo H3 | Los adaptadores lo convierten en aborto de simulación con arrastre cero | Rechazada |
| D. Extrapolar la fórmula 1977 sin chequeo solo en zona agotada | Duplicar la ley de potencias sin rango en la rama agotada | Continuidad con el cierre 1982 ya documentado por FU-01; `tau` comparable entre correlaciones | Contradice el contrato de rechazo de la correlación y el objetivo de la tarea («sin declarar válida una extrapolación fuera de dominio»); exige un segundo evaluador o eliminar el chequeo de la función pública | Rechazada (si el revisor la prefiriera, exigiría la misma divulgación FU-01 y mantener el rechazo en fresco; no es la recomendación de este informe) |
| E. Respaldo 1982 para `tau` | Evaluar `LaminarSpeed(Tb,…)` solo en este caso | Una sola ley ya usada en el tail 1982 | Sustitución silenciosa entre correlaciones; la traza no distingue la fuente (H5) | Rechazada |
| F. `sl/tau` NaN, 0 o ∞ | Cortocircuitar la evaluación y rellenar con no-finitos | Simplicidad | NaN envenena el término superficial (0·NaN); ∞ cancela la quema de pendiente; 0 divide por cero (H6) | Rechazada |

---

## 4. Comportamiento recomendado (especificación para el implementador)

### 4.1 Regla

1. **Mezcla fresca (`massU > 1e-14`): sin cambios.** La guarda `inCorrelationDomain` (`EntrainmentTwoZoneCoupler.cs:90-99`) sigue devolviendo `OutsideCorrelationDomain` fuera de rango para ambas correlaciones, y la llamada a la función solo ocurre dentro de dominio. En particular, una mezcla fresca 1977 a 800 K debe seguir devolviendo `OutsideCorrelationDomain` (no lanzar).
2. **Zona agotada + 1982: sin cambios.** Se mantiene exactamente el brazo actual (`:121-122`) y el comentario FU-01 (`:105-117`), incluida su extrapolación documentada. No tocar ese texto ni su comportamiento (criterio 4).
3. **Zona agotada + 1977: cierre proyectado.** No llamar a `Metghalchi1977IsooctaneSpeed` con `flameTemperature`/`PressurePa`/φ/residuo reales si salen del dominio. En su lugar, evaluar la **misma función pública** en el punto proyectado:
   - `T_cierre = clamp(point.BurnedTemperatureK, 298, 750)`
   - `p_cierre = clamp(point.PressurePa, 0,4·101325, 40·101325)`
   - `residuo_cierre = clamp(residualFraction, 0, 0,2)`
   - `phi_cierre = 1` (única condición del ajuste estequiométrico, `ConditionedBurn.cs:11,14-18`)
   
   Con ese `sl_cierre`: `flameSpeed`, `scale` y `tau = scale/sl_cierre` se calculan por el camino común (`:131-133`), la geometría se resuelve igual, y `rate = 0` (`:165`). Los retornos por geometría no representable llevan igualmente el `sl/tau` de cierre con tasa 0, en coherencia con el camino 1982 (`:140-142,149-151`).
4. **`ConditionedBurn.cs` no se toca.** La función 1977 conserva su rechazo fuera de dominio (sigue fijado por el test a 751 K, `Program.cs:378`), los rangos prácticos no cambian y no aparece ningún segundo evaluador.

La proyección es la identidad cuando el estado agotado ya estuviera dentro del dominio (p. ej. `Tb ≤ 750 K` sintético), de modo que el cambio solo actúa donde hoy hay excepción.

### 4.2 Boceto de implantación (pseudocódigo, para el implementador)

```csharp
// Solo en el brazo 1977 del switch de sl (EntrainmentTwoZoneCoupler.cs:123-124),
// o en un helper privado junto a Evaluate que no altere el brazo 1982:
double Exhausted1977ClosureSpeed(point, residualFraction) =>
    ConditionedBurn.Metghalchi1977IsooctaneSpeed(
        Math.Clamp(point.BurnedTemperatureK, 298, 750),
        Math.Clamp(point.PressurePa, .4 * 101325, 40 * 101325),
        1.0,
        Math.Clamp(residualFraction, 0, .2));
```

Las constantes son las ya declaradas en `ConditionedBurn.cs:9-12`; no son tolerancias nuevas.

### 4.3 Justificación y divulgación exigida

- **Por qué proyectar y no extrapolar:** la proyección usa únicamente valores dentro del ajuste publicado; no se afirma validez alguna a `Tb`. Es un cierre numérico para el tail de quemado, análogo en función —no en forma— al de 1982: allí `sl` extrapolado mantiene `tau` finito sin declarar validez física (FU-01); aquí el valor en el borde del dominio mantiene `tau` finito sin salir del dominio.
- **Por qué φ ≡ 1:** el ajuste 1977 solo existe para mezcla estequiométrica (rechaza φ=0,99, `Program.cs:379`). En una trayectoria integrada el φ es constante por configuración (`ReactiveEntrainmentAdapter.cs:60`; `TwoStrokeEntrainmentAdapter.cs:29,77`), así que un φ≠1 ya habría sido rechazado en fresco antes de agotar la zona; el φ=1 del cierre solo es alcanzable en llamadas directas al acoplador o en el tail ya agotado. Debe quedar escrito en el comentario.
- **Por qué no devolver `Outside…`:** abortaría la simulación por un estado sin mezcla que arrastrar (H3).
- **Comentario a añadir junto a la rama 1977 agotada** (sin alterar el comentario 1982 de `:105-117`), con contenido equivalente:

  > Exhausted unburned zone with the 1977 correlation: there is no fresh mixture to entrain (rate = 0 below), and the substituted burned-gas temperature/pressure may lie outside the thesis fit (298–750 K, 0.4–40 atm, phi = 1, residual 0–0.2). `sl` here is a closure value obtained by projecting the state onto that fit domain (phi = 1); it is not a physical flame speed at the burned temperature. It only keeps `tau = scale/sl` finite and positive so pending mixture keeps burning first-order. The timing carries a several-fold uncertainty versus any extrapolated or in-range fresh value. With fresh mass present the 1977 domain guard above still rejects out-of-range states.

- **Informe de implementación:** registrar la misma divulgación, la regla de proyección y la incertidumbre de §5, con remisiones a `EntrainmentTwoZoneCoupler.cs:90-99,118-133,165` y `TwoZoneThermodynamics.cs:209,219-222`. Debe advertirse que `LaminarSpeedMPerS`/`EffectiveFlameSpeedMPerS`/`BurnUpTimeS` exportados en traza en estado agotado-1977 son valores de cierre.

---

## 5. Incertidumbre del tratamiento de `sl`, `tau` y la pendiente (cálculo algebraico, no ejecución)

Para el mismo φ y residuo, la ley 1977 es `sl ∝ T^alpha · p^beta` con `alpha ∈ [1,99; 2,39]` según residuo interpolado y `beta ∈ [−0,37; −0,18]` (`ConditionedBurn.cs:25-31`). De ahí, sin ejecutar Dino2:

| Comparación (misma p y residuo) | Cociente |
|---|---|
| `sl` extrapolado a Tb=1800 K frente a `sl` de cierre a 750 K | `(1800/750)^alpha` ≈ **5,7–8,1×** |
| `sl` extrapolado a Tb=2009 K frente a cierre a 750 K | `(2009/750)^alpha` ≈ **7–10×** |
| `sl` de cierre a 750 K frente a fresco a 500 K | `(750/500)^alpha` ≈ **2,2–2,6×** |

Es decir, `tau_cierre` es ~6–10 veces más largo que el que daría una extrapolación de la fórmula a la temperatura de quemados, y ~0,4 veces el que daría la mezcla fresca a 500 K. La proyección de presión (p. ej. ~70 → 40 atm) mueve `sl` solo un factor `(40/70)^beta` ≈ 1,1–1,2, despreciable frente al de temperatura.

Consecuencias honestas:

- **Si la pendiente en el agotamiento es nula** (como en la construcción `Program.cs:334`, pendiente a cero), el valor de `tau` no afecta a la dinámica (`TwoZoneThermodynamics.cs:209` lo anula por el ternario) y solo importa su finitud para la traza. Éste es el caso del test de aceptación.
- **Si hay pendiente no quemada al agotarse la zona**, su tiempo de quemado hereda una incertidumbre de orden varios × en `tau`. No hay en esta copia ningún dato experimental de quemado de pendiente que calibre el cierre; por tanto no debe presentarse como validado. El efecto sobre SOC/CA50/EVO de un tail concreto no está cuantificado en la evidencia disponible y no debe afirmarse inocuidad.
- La proyección de φ a 1 añade una incertidumbre no acotada cuando la mezcla real no es estequiométrica; en trayectorias integradas ese caso queda bloqueado en fresco (ver §4.3), pero en llamadas directas al acoplador el implementador debe ser consciente de que el cierre supone pendiente estequiométrica.

---

## 6. Bibliografía comprobable en la copia y huecos

- **Metghalchi (1977), tesis del MIT, tablas 7/9:** ajuste estequiométrico de iso-octano distinto del de 1982, con parámetros de residuo medidos en 0 / 0,10 / 0,20 interpolados linealmente. Única cita en la copia: el comentario de código (`src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:14-18`) y la matriz de SCI-01 (`docs/autonomy/reports/SCI-01-research.md:79`). **Hueco:** en los archivos consultados no consta título completo de la tesis, páginas ni identificador; no debe inventarse. Paso verificable para el consultor: obtener la referencia completa desde el registro de la tesis MIT o desde `evidence/dino2-1.7-entrainment/VELOCIDAD-LAMINAR.md` en el repositorio completo (no presente en esta copia) antes de citarla en el informe de implementación.
- **Metghalchi & Keck (1982):** *Combustion and Flame* 48, pp. 191–210, DOI `10.1016/0010-2180(82)90127-4`, ecs. 16–18 y Tabla 3A, tal como se transcribe en `docs/autonomy/reports/REG-SCI-01-FU-01-research.md:96` y en el comentario `ConditionedBurn.cs:34-37`. Su resolución web no se comprobó en esta sesión (sin acceso a red). Reproducir el ajuste publicado no valida Dino2 como motor.
- Ningún dato experimental en la copia respalda usar velocidad laminar alguna (extrapolada o en el borde) como velocidad física de la mezcla pendiente a temperatura de gases quemados; por eso §4 la define como cierre. Esto sigue el contrato de la misión: distinguir implementación, verificación numérica y validación experimental, y no declarar validado nada sin datos reproducibles (`docs/autonomy/MISSION.md:7`).

---

## 7. Plan de validación concreto para implementador y verificador

Sin repetir suites ya registradas sin causa: la única causa nueva es la rama 1977 en zona agotada. Orden propuesto:

**P1 — Reproducción previa a la corrección (diagnóstico, en el grupo existente).**
En `tests/Dino2.Reactive.Tests/Program.cs`, junto al caso agotado actual (`:324-349`), añadir un caso que reuse `exhaustedZone`/`volume`/`chamber` con parámetros 1977 (`new EntrainmentCouplingParameters(.1,.05,.001,32, PendingFirstOrder, LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric)`, φ=1, residuo=0). Antes de `Evaluate`, afirmar `exhaustedPoint.BurnedTemperatureK > 750` y registrar `PressurePa, φ, residuo` (assert con mensaje o comentario con los valores obtenidos en ejecución). Ejecutar solo ese grupo con el selector ya usado por FU-01 (`docs/autonomy/reports/REG-SCI-01-FU-01-implementation.md:30`):
`dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --two-zone-thermo-only`
Resultado esperado **antes** del parche: `ArgumentOutOfRangeException` procedente de `ConditionedBurn.cs:22-24` vía `EntrainmentTwoZoneCoupler.cs:124`. Si el mensaje nombra la temperatura pero `PressurePa > 40·101325`, queda confirmada la trampa §2.6.1 y queda demostrado que un cierre solo-T no basta.

**P2 — Corrección acotada.**
Aplicar §4 en `EntrainmentTwoZoneCoupler.cs` (solo brazo 1977 agotado + comentario §4.3, sin tocar el brazo 1982 ni `ConditionedBurn.cs`). Comprobar con `git diff` que no cambian `LaminarSpeed`, rangos, tolerancias ni el comentario FU-01 de 1982.

**P3 — Aserciones tras la corrección (mismo grupo, mismo caso P1).**
- `Status == InsideDomain` y `EntrainmentRateKgPerS == 0`.
- `LaminarSpeedMPerS` finito y > 0, y `BurnUpTimeS` finito y > 0, con `BurnUpTimeS ≈ IntegralScaleM / LaminarSpeedMPerS` (tolerancia del propio test).
- Fijar la definición de cierre: `LaminarSpeedMPerS` igual a `ConditionedBurn.Metghalchi1977IsooctaneSpeed(clamp(Tb,298,750), clamp(p,0.4·101325,40·101325), 1, 0)` calculado desde el punto de `Resolve` (en este caso residuo=0), para que un cambio silencioso del cierre rompa el test.

**P4 — Regresión de mezcla fresca 1977 (criterio 2).**
Nuevo caso en el mismo grupo: `TwoZoneState.Initialize(fresh, 800)` (construcción ya usada en `Program.cs:346`; a 800 K la presión en ese volumen es ~3,2 MPa < 40 atm, luego la única violación es T=800 > 750) con parámetros 1977 → afirmar `Status == OutsideCorrelationDomain` **sin excepción**. Mantener intactos el caso 1982 a 800 K (`:346-349`) y el `Reject(751)` a nivel función (`:378`).

**P5 — Compilación y suites (verificador).**
- `dotnet build tests/Dino2.Reactive.Tests -c Release` → 0 advertencias / 0 errores.
- `dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --two-zone-thermo-only` → grupo del caso agotado en verde (diagnóstico acotado; no sustituye la suite completa).
- Suite completa Reactive por el verificador: `dotnet run --project tests/Dino2.Reactive.Tests -c Release` → debe superar el conteo previo (24/24 si ningún otro fallo ajeno se registra) y mantener el caso EVO=500° de REG-SCI-01 sin excepción espuria.
- Opcional, solo si el verificador quiere cubrir el adaptador 2T (usa el mismo `Evaluate`, `TwoStrokeEntrainmentAdapter.cs:28-34`): selector `-- --two-stroke-entrainment-only` como diagnóstico. No es sustituto de ninguna suite completa.

**Criterio de aceptación del parche:** P1 rojo antes / verde después; P3 y P4 en verde; diff limitado a `EntrainmentTwoZoneCoupler.cs` (rama 1977 agotada + comentario), `tests/Dino2.Reactive.Tests/Program.cs` (casos P1/P3/P4) y el informe de implementación con la divulgación de §4.3/§5. Si P1 revela que `PressurePa ≤ 40 atm` en la construcción existente, la proyección de presión es identidad en ese caso y el parche sigue siendo válido; debe constar el valor medido.

---

## 8. Límites e incertidumbres de este informe

- **Sin ejecución:** todo lo anterior es inspección estática de esta copia más cálculo algebraico (§5 y la estimación de presión de §2.6.1). Ninguna cifra de suites se ha reproducido en esta sesión; las de informes previos se citan como tales.
- **Copia parcial:** el manifiesto clasifica 556 archivos sin evidencia adicional copiada y sin `.git` (`_hybrid_evidence/manifest.json:1-21`); no se han podido re-analizar los logs de `.git/dino2-autonomy/`, `evidence/dino2-1.7-entrainment/` ni los llamadores superiores de los adaptadores. No se concluye que esos archivos no existan en el repositorio real; si hicieran falta para cerrar la trampa de presión o la referencia completa de la tesis, corresponde revisión con el repositorio completo.
- **Presión del caso agotado:** la estimación ~7 MPa depende de los totales molares de `FreshMixture`/`ExhaustMixture`, no leídos aquí. La conclusión de diseño (proyectar todas las dimensiones) no depende de esa estimación: incluso con presión en rango, φ/residuo pueden sacar el cierre del dominio en llamadas directas.
- **Rutas adyacentes fuera de alcance:** con los overrides de turbulencia/escala 1982 por flujo de entrada, `CorrelationOverrides` ya lanza en zona agotada antes de llegar al acoplador (`ReactiveEntrainmentAdapter.cs:23-38,61`), porque exige densidad no quemada positiva. Corregir el acoplador no arregla esa ruta; esta tarea se limita a la correlación laminar con los parámetros por defecto del test existente. Se registra como limitación, no como parte del criterio.
- **Pendiente real:** no hay en la copia trazas ejecutadas que midan cuánta pendiente queda al agotarse la zona en una simulación 1977; el impacto dinámico del cierre (§5) queda por cuantificar si el verificador lo considera necesario.
- No se encontró en esta copia un informe parcial previo de FU-02 que conservar; la línea de trabajo procede de REG-SCI-01, REG-SCI-01-FU-01 y su dictamen.

## 9. Conclusión y mapa a los criterios de aceptación

La omisión de la guarda en zona agotada no evita una excepción espuria en la ruta 1977 porque la protección era solo el pre-chequeo (`EntrainmentTwoZoneCoupler.cs:90-99`) y la función llamada después sí impone su dominio (`ConditionedBurn.cs:22-24`). El tratamiento coherente es un **cierre proyectado y divulgado** (§4): arrastre cero, `sl` dentro del ajuste 1977 sin declarar validez fuera de dominio, `tau` finito para la combustión pendiente, y rechazo intacto en mezcla fresca.

| Criterio | Cómo queda cubierto por este diseño/plan |
|---|---|
| 1. Test agotado con Tb > 750 K por ruta 1977, sin excepción espuria por la temperatura sustituida | P1+P3: mismo estado agotado existente con parámetros 1977; tras el parche, `InsideDomain`, tasa 0, `sl/tau` finitos, sin excepción por T (ni por p/φ/residuo, §2.6) |
| 2. Rechazo de mezcla fresca fuera de 298–750 K | P4: fresca 1977 a 800 K → `OutsideCorrelationDomain`; se conservan `Reject(751)` (`Program.cs:378`) y el caso 1982 a 800 K (`:346-349`) |
| 3. Tratamiento de `sl`, `tau` y pendiente justificado y con incertidumbre, sin extrapolación silenciosa | §4.3 (regla y comentario) + §5 (factores ~2–10× según referencia): cierre en el borde del dominio, nunca extrapolación 1977; 1982 no se toca |
| 4. Sin alterar 1982, tolerancias ni comportamientos REG-SCI-01/FU-01 | P2: diff limitado al brazo 1977 agotado; `ConditionedBurn.cs` y el comentario FU-01 intactos; casos 1982 existentes como regresión |
| 5. Compilación 0/0 y suites pertinentes | P5: build + selector acotado por el implementador; suite Reactive completa por el verificador. **Pendiente de ejecución: no se afirma cumplido en este informe** |
