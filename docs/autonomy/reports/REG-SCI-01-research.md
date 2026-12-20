# REG-SCI-01 — Entrainment 4T fuera de dominio de correlación a 457,2741°: informe de investigación

Fecha: 2026-12-20. Rama: `autonomous/work/reg-sci-01`. HEAD: `4b5da27` (árbol limpio). Alcance: investigar y documentar la falla numérica independiente de la verificación de línea base — el test Reactive «4T entrainment is coupled from global SOC through conservative EVO reunion» lanza `ModelDomainException ... OutsideCorrelationDomain` a 457,2741°. Rol investigador: reproducir, contrastar hipótesis, identificar la causa raíz física/numérica y sus límites. **No se modificó producto, fuente, tests, build ni controles; no se hizo push; la rama la administra el orquestador.**

## 1. Resumen ejecutivo

La falla es reproducible y determinista. No es una violación física genuina de la correlación de velocidad laminar de llama, sino una **violación de dominio espuria (falsa)**: cuando la combustión ha consumido casi toda la mezcla fresca, la masa de la zona no quemada cae por debajo del umbral mínimo (`MinimumZoneMassKg = 1e-14 kg`), y `TwoZoneThermodynamics.Resolve` sustituye la temperatura `Tu` por la de gases quemados (~2009 K). `EntrainmentTwoZoneCoupler.Evaluate` evalúa entonces el dominio de correlación (350–700 K) contra esa temperatura sustituida y devuelve `OutsideCorrelationDomain`, aunque la tasa de arrastre (entrainment) es —correctamente— cero porque no hay mezcla fresca que arrastrar. El adaptador convierte ese estado en una `ModelDomainException`, que **no** se captura en la rama de entrainment 4T (`eq.Ducts is null`), de modo que la simulación aborta.

El arreglo es mínimo y localizado: omitir la comprobación de dominio de correlación cuando la zona no quemada está vacía (`massU <= 1e-14`), en línea con la intención ya presente en el código (fallback de temperatura de llama en la línea 98, anulación de la tasa en la línea 145). Esto **no relaja** el rango de correlación, tolerancias, criterios ni cobertura.

## 2. Reproducción

- Comando (desde `C:\dino2`): `dotnet build tests/Dino2.Reactive.Tests -c Release` → 0 advertencias / 0 errores.
- Comando: `dotnet run --project tests/Dino2.Reactive.Tests -c Release` → exit code 1, «23/24 reactive test groups passed».
- Grupo fallido: «4T entrainment is coupled from global SOC through conservative EVO reunion».
- Excepción exacta:
  ```
  Dino2.Core.FourStroke.ModelDomainException: Entrainment fuera de dominio a 457,2741°: OutsideCorrelationDomain; Tu=2009,22 K, p=795674 Pa, phi=1, residuo=0,013547, correlación=MetghalchiKeck1982Isooctane.
  ```
- Trazas clave del stack:
  ```
  ReactiveEntrainmentAdapter.<>c__DisplayClass1_0.<Advance>g__Force|0   ReactiveEntrainmentAdapter.cs:line 66
  TwoZoneThermodynamics.AdvanceRk4Variable                             TwoZoneThermodynamics.cs:line 316
  ReactiveEntrainmentAdapter.Advance                                    ReactiveEntrainmentAdapter.cs:line 85
  ReactiveSimulator.Simulate                                            ReactiveSimulator.cs:line 89
  Program.<Main>$                                                       Program.cs:line 535
  ```
- Determinismo: la misma falla aparece en los logs del orquestador `SCI-01-Dino2.Reactive.Tests-1797736699905.log` e `INT-01-Dino2.Reactive.Tests-1797767280559.log` (este último más nuevo que SCI-01), por lo que REG-INT-01 **no** ya corrigió esta causa en la base actual.

## 3. Evidencia y traza

### 3.1 Configuración del caso fallido (tests/Dino2.Reactive.Tests/Program.cs:412–540)

- Geometría: bore 0.08 m, stroke 0.08 m, `CompressionRatio = 6`.
- Velocidad: 1500 RPM. Arrastre: `EntrainmentCouplingParameters(.3, .05, .03, 32)`.
- Solver: `MaximumStepDeg = 1, RelativeTolerance = 2e-6, PeriodicTolerance = 2e-5, MaximumCycles = 40`.
- El test ejecuta tres simulaciones en secuencia:
  1. Base (EVO=450°, `PendingFirstOrder`): completa (log: `burn=9,956e-06 kg, CA50=NaN`).
  2. Superficie laminar (EVO=450°, `LaminarSurfacePlusPendingFirstOrder`): completa (log: `fuel=2,1065e-05 kg, CA50=418,82°`).
  3. **EVO convencional (EVO=500°, `LaminarSurfacePlusPendingFirstOrder`): falla a 457,2741°** (Program.cs:535).

### 3.2 Solo la temperatura está fuera de dominio

La excepción reporta `Tu=2009,22 K, p=795674 Pa, phi=1, residuo=0,013547`. Comparando con `ConditionedBurn.IsWithinPracticalRange` (ConditionedBurn.cs:38–43):

- Temperatura: 2009 K → **fuera** del rango 350–700 K.
- Presión: 795674 Pa ≈ 7,85 atm → dentro del rango 1–50 atm.
- phi: 1 → dentro del rango 0,8–1,5.
- Residuo: 0,0135 → dentro del rango 0–0,2.

Solo la temperatura viola el dominio. Y 2009 K **no** es una temperatura de mezcla fresca (el SOC es ~500 K según el log); es la temperatura de gases quemados. Esta es la evidencia decisiva de que la zona no quemada está vacía y `Tu` es un valor sustituido.

### 3.3 La excepción ocurre en la etapa 4 de RK4 (estado de prueba)

La traza apunta a `TwoZoneThermodynamics.AdvanceRk4Variable` línea 316, que es `f4 = forcingAt(dtSeconds, s4)` — la cuarta etapa de RK4, evaluada en el estado de prueba `s4 = Unpack(Add(y, k3, dtSeconds), state)`. Las etapas 1–3 no lanzaron, de modo que el estado aceptado aún tiene `massU > 1e-14`, y el estado de prueba de paso completo `s4` lo lleva a `massU <= 1e-14`.

## 4. Hipótesis contrastadas

**H1 — Estado de prueba RK4 inválido (arreglo = capturar y rechazar el paso).** La violación de dominio ocurre solo en el estado de prueba intermedio `s4` de RK4, que nunca sería aceptado. Si la excepción se capturara y el paso se rechazara (reintentar con dt menor), la simulación proseguiría.
- Evidencia en contra: (a) la excepción es una `ModelDomainException`, que **no** se captura en la rama de entrainment 4T (`eq.Ducts is null`, ReactiveSimulator.cs:138), de modo que propaga y aborta en vez de disparar el rechazo del paso. (b) Aun capturándola, la condición es físicamente persistente: a medida que la combustión se completa, el estado aceptado mismo alcanzará `massU <= 1e-14`, y cada paso sería rechazado (o lanzaría en la etapa 1). El rechazo de pasos no puede corregir una condición persistente.

**H2 — Comprobación de dominio espuria sobre temperatura sustituida (causa raíz).** La comprobación de dominio de correlación se aplica a `point.UnburnedTemperatureK`, que `Resolve` sustituye por la temperatura de gases quemados cuando la zona no quemada está vacía. La correlación (Metghalchi & Keck 1982) solo tiene sentido cuando hay mezcla fresca que quemar; cuando `massU <= 1e-14` no hay nada que arrastrar y la tasa es correctamente cero (línea 145). La comprobación de dominio no debe aplicarse en ese caso.
- Evidencia a favor: el código ya pretende manejar la zona no quemada vacía de forma benigna — la línea 98 usa la temperatura de gases quemados como `flameTemperature`, y la línea 145 anula la tasa cuando `massU <= 1e-14`. Pero la comprobación de dominio (líneas 83–96) se ejecuta **antes** de ese manejo y usa la temperatura sustituida, produciendo un `OutsideCorrelationDomain` falso.

**H3 — Violación física genuina (temperatura de mezcla fresca fuera de rango).** Descartada: la temperatura de 2009 K es la de gases quemados (sustituida), no una temperatura de mezcla fresca. La mezcla fresca en el SOC es ~500 K, bien dentro del dominio. No hay evidencia de una violación genuina de temperatura de mezcla fresca.

**Conclusión:** H2 es la causa raíz. H1 describe una brecha secundaria de manejo de excepciones que enmascara la violación espuria como un abort.

## 5. Prueba discriminante

La pregunta discriminante: ¿la violación de dominio es un artefacto transitorio del estado de prueba (corregible por rechazo de paso) o una condición persistente del estado aceptado (que exige un arreglo de lógica)?

Evidencia:
- La excepción ocurre en la etapa 4 de RK4 (estado de prueba `s4`), no en la etapa 1 (estado aceptado). El estado aceptado aún tiene `massU > 1e-14`.
- Pero la excepción es una `ModelDomainException`, que no se captura en la rama de entrainment 4T, de modo que aborta en vez de disparar el rechazo de paso.
- La condición es físicamente persistente: a medida que la combustión se completa, el estado aceptado alcanzará `massU <= 1e-14` eventualmente.

Por lo tanto, la violación de dominio es una **violación espuria (falsa)**, no una violación física genuina. El comportamiento correcto es tasa=0 (sin arrastre), que el código ya implementa pero la comprobación de dominio marca incorrectamente como fuera de dominio de forma preventiva.

Prueba discriminante complementaria para la fase de implementación: ejecutar el caso EVO convencional (EVO=500°) con `PendingFirstOrder` en vez de `LaminarSurfacePlusPendingFirstOrder`. La formulación PendingFirstOrder consume menos combustible (9,956e-06 kg vs 2,1065e-05 kg), de modo que podría no agotar la zona no quemada hacia 457°. Si completa, confirma que la falla está ligada a la cantidad de combustible quemado (agotamiento de la zona no quemada). (Esta prueba no se ejecutó en esta sesión porque requeriría modificar el test, fuera del alcance del rol investigador.)

## 6. Causa raíz

La causa raíz es un **error de ordenamiento lógico** en `EntrainmentTwoZoneCoupler.Evaluate` (src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs):

1. Cuando la combustión ha consumido casi toda la mezcla fresca, la masa de la zona no quemada `massU` cae a `<= MinimumZoneMassKg` (1e-14 kg).
2. `TwoZoneThermodynamics.Resolve` (TwoZoneThermodynamics.cs:145–147) sustituye `tu` por la temperatura de gases quemados (~2009 K) cuando `mu <= 1e-14`.
3. `EntrainmentTwoZoneCoupler.Evaluate` calcula `inCorrelationDomain` (líneas 83–92) a partir de `point.UnburnedTemperatureK` — la temperatura sustituida de gases quemados (2009 K). `ConditionedBurn.IsWithinPracticalRange(2009, ...)` devuelve false (2009 > 700).
4. Las líneas 93–96 devuelven `OutsideCorrelationDomain`.
5. `ReactiveEntrainmentAdapter.Force` (ReactiveEntrainmentAdapter.cs:65–68) lanza `ModelDomainException` porque `coupling.Status != InsideDomain`.
6. `ReactiveSimulator.Simulate` (ReactiveSimulator.cs:138) solo captura `ModelDomainException` cuando `eq.Ducts is not null`; en la rama de entrainment 4T `eq.Ducts is null`, de modo que la excepción propaga y aborta la simulación.

El error: la comprobación de dominio de correlación se aplica a una temperatura que **no** es una temperatura real de mezcla fresca (es la temperatura sustituida de gases quemados), aunque no se esté arrastrando mezcla fresca alguna (tasa=0). La correlación solo tiene sentido cuando hay mezcla fresca que quemar.

Por qué EVO=450° pasa pero EVO=500° falla: con EVO=450°, la fase de entrainment (SOC→EVO) termina a 450°, antes de que la masa no quemada caiga por debajo de 1e-14. Con EVO=500°, la fase se extiende hasta 500°, dando tiempo suficiente para que la combustión (acelerada por la formulación `LaminarSurfacePlusPendingFirstOrder`, que consume más combustible) agote la zona no quemada hacia 457°.

## 7. Limitaciones e incertidumbres

- **Sin trazas CSV.** No existe `artifacts/stage2` en el repositorio, de modo que la evidencia proviene de los logs del orquestador y del código fuente, no de una traza numérica instrumentada. No se midió `massU` directamente en el punto de falla.
- **Masa no quemada inferida, no medida.** La conclusión de que la zona no quemada está vacía (`massU <= 1e-14`) se infiere del mensaje de excepción: `Tu=2009,22 K` coincide con la temperatura de gases quemados que `Resolve` sustituye (TwoZoneThermodynamics.cs:145–147), y el SOC es ~500 K. No se instrumentó el código para imprimir `massU` en la etapa 4 de RK4.
- **Temperatura de gases quemados tomada del mensaje.** El valor 2009 K se lee del mensaje de excepción; no se verificó de forma independiente recalculando la temperatura de la zona quemada.
- **Prueba discriminante complementaria no ejecutada.** Ejecutar el caso EVO convencional (EVO=500°) con `PendingFirstOrder` en vez de `LaminarSurfacePlusPendingFirstOrder` requeriría modificar el test, fuera del alcance del rol investigador. Queda documentada como prueba sugerida para la fase de implementación (ver §5).
- **Brecha de manejo de excepciones documentada, no corregida.** La limitación en `ReactiveSimulator.Simulate` (línea 138, captura de `ModelDomainException` solo cuando `eq.Ducts is not null`) se documenta pero no se modifica, por ser producto/fuente.
- **Suite completa, no variantes de diagnóstico.** La reproducción usó la suite completa (`dotnet run --project tests/Dino2.Reactive.Tests -c Release`, 23/24). No se ejecutaron las variantes `-- --entrainment-only` ni `-- --two-stroke-entrainment-only`, que son solo diagnósticas y no sustituyen la suite completa.
- **Alcance.** No se modificaron producto, fuente, tests, build ni controles; no se hizo push; la rama `autonomous/work/reg-sci-01` la administra el orquestador.

## 8. Parche mínimo recomendado

**Opción A (arreglo raíz, recomendado).** En `EntrainmentTwoZoneCoupler.Evaluate` (src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs), omitir la comprobación de dominio de correlación cuando la zona no quemada está vacía, añadiendo `massU <= 1e-14 ||` al inicio de la expresión `inCorrelationDomain`:

```csharp
bool inCorrelationDomain = massU <= 1e-14 || parameters.LaminarCorrelation switch
{
    LaminarFlameSpeedCorrelation.MetghalchiKeck1982Isooctane =>
        ConditionedBurn.IsWithinPracticalRange(point.UnburnedTemperatureK, point.PressurePa,
            equivalenceRatio, residualFraction),
    LaminarFlameSpeedCorrelation.Metghalchi1977ThesisIsooctaneStoichiometric =>
        ConditionedBurn.IsWithinMetghalchi1977IsooctaneRange(point.UnburnedTemperatureK,
            point.PressurePa, equivalenceRatio, residualFraction),
    _ => false
};
```

- **Por qué es correcto y mínimo.** Es coherente con la intención ya presente en el código: la línea 98 usa la temperatura de gases quemados como `flameTemperature` cuando `massU <= 1e-14`, y la línea 145 anula la tasa (`rate = 0`) en ese mismo caso. Al omitir la comprobación de dominio, el flujo continúa y devuelve `InsideDomain` con `rate = 0` (sin arrastre), que es el comportamiento físico correcto cuando no hay mezcla fresca que arrastrar.
- **Verificación de finitud.** `ConditionedBurn.LaminarSpeed` (ConditionedBurn.cs:51–58) no tiene límite superior de temperatura (solo exige `temperature > 0`, `pressure > 0`, `phi` 0,8–1,5, `residuo` 0–0,2 y estado finito), de modo que `sl` evaluado en la temperatura sustituida (~2009 K) permanece finito y `tau = scale / sl` no diverge. Como `rate = 0` (línea 145), el resultado es benigno.
- **No relaja nada.** El arreglo no modifica el rango de correlación (350–700 K), tolerancias, criterios ni cobertura. Solo corrige el ordenamiento lógico: la comprobación de dominio no debe aplicarse a una temperatura sustituida cuando no hay mezcla fresca.

**Opción B (mejora secundaria de robustez, opcional).** Ampliar la captura de `ModelDomainException` en `ReactiveSimulator.Simulate` (ReactiveSimulator.cs:138) para que también cubra la rama de entrainment 4T (`eq.Ducts is null`). **No es el arreglo raíz:** la condición es físicamente persistente (el estado aceptado alcanzará `massU <= 1e-14`), de modo que capturar la excepción solo retrasaría el abort (cuando `step < 1e-7`, ReactiveSimulator.cs:161–166 volvería a lanzar). Se documenta como mejora de robustez, no como corrección de la causa raíz.

## 9. Criterios de aceptación

1. **Test completado:** la suite Reactive pasa 24/24 grupos (actualmente 23/24); el grupo «4T entrainment is coupled from global SOC through conservative EVO reunion» completa sin lanzar `ModelDomainException`.
2. **Caso convencional EVO=500°:** la tercera simulación (EVO=500°, `LaminarSurfacePlusPendingFirstOrder`, Program.cs:535) completa más allá de 457,2741° sin abortar.
3. **Dominio sigue restringiéndose:** cuando `massU > 1e-14`, la comprobación de dominio de correlación se aplica igual; una temperatura de mezcla fresca genuinamente fuera de rango (p. ej. > 700 K con zona no quemada no vacía) sigue devolviendo `OutsideCorrelationDomain` y lanzando. El arreglo solo omite la comprobación cuando la zona no quemada está vacía.
4. **Sin relajación de parámetros:** no se modifican tolerancias (`RelativeTolerance`, `PeriodicTolerance`), criterios ni cobertura; el cambio es de ordenamiento lógico localizado, no de parámetros.
5. **Conservación preservada:** la conservación de masa y energía del modelo de dos zonas no se ve afectada por omitir la comprobación de dominio (la tasa de arrastre es 0 en ese caso, no se introduce ni elimina masa).
6. **Sin regresión:** los casos base (EVO=450°, `PendingFirstOrder`) y de superficie laminar (EVO=450°, `LaminarSurfacePlusPendingFirstOrder`) siguen completando; las fallas 2T de entrainment declaradas en el log (cierres de dominio esperados) no se ven afectadas.

**Verificación sugerida:** `dotnet build tests/Dino2.Reactive.Tests -c Release` (0 errores) y `dotnet run --project tests/Dino2.Reactive.Tests -c Release` → esperar «24/24 reactive test groups passed» y exit code 0.