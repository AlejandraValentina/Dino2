# REG-SCI-01 — Entrainment 4T fuera de dominio: informe de implementación

Fecha: 2026-12-20. Rama: `autonomous/work/reg-sci-01`. HEAD: `3697de4` (merge). Alcance: reparar la falla de verificación de línea base — el grupo Reactive «4T entrainment is coupled from global SOC through conservative EVO reunion» lanzaba `ModelDomainException ... OutsideCorrelationDomain` a 457,2741° (Tu=2009,22 K). Se aplicó el arreglo mínimo justificado, se agregó un test de regresión y se verificó el grupo afectado. **Sin cambios de control, sin push; la rama la administra el orquestador. Los cambios quedan sin commitear en el árbol de trabajo.**

## 1. Causa raíz (confirmada)

La falla es una **violación de dominio espuria**, no una violación física genuina de la correlación de velocidad laminar. Cuando la combustión agota la mezcla fresca, la masa de la zona no quemada cae por debajo del umbral `MinimumZoneMassKg = 1e-14 kg` (`TwoZoneThermodynamics.cs:136`). En ese caso `TwoZoneThermodynamics.Resolve` (líneas 145–147) **sustituye** `Tu` por la temperatura de gases quemados (~2009 K). `EntrainmentTwoZoneCoupler.Evaluate` evaluaba entonces el dominio de correlación (350–700 K, `ConditionedBurn.IsWithinPracticalRange`) contra esa temperatura sustituida y devolvía `OutsideCorrelationDomain`, aunque la tasa de arrastre es —correctamente— cero porque no hay mezcla fresca que arrastrar. El adaptador (`ReactiveEntrainmentAdapter.cs:65–68`) convierte ese estado en `ModelDomainException`, que no se captura en la rama 4T (`eq.Ducts is null`), abortando la simulación.

Evidencia decisiva: la excepción reporta `Tu=2009,22 K` con presión, phi y residuo **dentro** de rango; solo la temperatura viola el dominio, y 2009 K no es temperatura de mezcla fresca (el SOC es ~500 K), sino de gases quemados. Detalle completo en `docs/autonomy/reports/REG-SCI-01-research.md`.

## 2. Archivos modificados o creados

| Archivo | Acción | Contenido |
|---|---|---|
| `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs` | Editado (1 línea + comentario) | Se antepone `massU <= 1e-14 ||` a la expresión `inCorrelationDomain` (línea 90), de modo que la comprobación de dominio de correlación se omite **solo** cuando la zona no quemada está agotada. Se agrega comentario justificativo. |
| `tests/Dino2.Reactive.Tests/Program.cs` | Editado (+27 líneas) | Test de regresión REG-SCI-01 dentro del grupo «Two-zone flame geometry couples pending fresh volume and flags correlation limits» (~línea 324). |
| `docs/autonomy/reports/REG-SCI-01-implementation.md` | Creado | Este informe. |

`git diff --stat`: 2 archivos, 35 inserciones, 1 supresión. `git status --short`: solo los dos archivos de código (más este informe).

## 3. Decisión y justificación

- **Opción elegida (A):** omitir la comprobación de dominio cuando `massU <= 1e-14`. Es el umbral que ya usan `Resolve` (sustitución de temperatura), la densidad (`rho`, línea 80) y la anulación de tasa (línea 152), por lo que la guarda queda alineada con la intención existente del código. La tasa de arrastre sigue siendo cero y la mezcla pendiente continúa quemándose por su tiempo de combustión; **no se cancela la combustión**.
- **No se relaja nada:** el rango de correlación (350–700 K), tolerancias, criterios y cobertura se conservan. La guarda **sigue aplicándose** siempre que exista masa fresca (`massU > 1e-14`); una temperatura fresca genuinamente fuera de rango sigue siendo rechazada.
- **Opción rechazada (B):** capturar `ModelDomainException` en `ReactiveSimulator` para la rama 4T. Se descarta porque la condición es físicamente persistente (a medida que la combustión se completa el estado aceptado mismo alcanza `massU <= 1e-14`), de modo que no es la causa raíz ni un arreglo sostenible.
- **Test de regresión en vez de modificar aserciones existentes:** se fijan BOTH el comportamiento corregido (zona agotada → `InsideDomain` y tasa cero) y que la guarda sigue rechazando una temperatura fresca fuera de rango (800 K → `OutsideCorrelationDomain`). No se alteró ninguna aserción previa.

## 4. Verificaciones ejecutadas

- `dotnet build tests/Dino2.Reactive.Tests -c Release`: **Compilación correcta, 0 advertencias, 0 errores**.
- `dotnet run --project tests/Dino2.Reactive.Tests -c Release` (suite completa, dos ejecuciones en segundo plano): **23/24**. El grupo objetivo «4T entrainment is coupled from global SOC through conservative EVO reunion» pasó (**PASS**, ~88–201 s), confirmando que el arreglo resuelve la falla REG-SCI-01. La única falla era el test de regresión recién agregado, por un **defecto de construcción del test** (no del producto): usar `fresh[0]` completo como combustible consumido hacía que la masa de oxígeno redondeara a un valor ligeramente negativo, fallando `TwoZoneState.Validate` (non-negatividad).
- Corrección del test: los productos quemados se construyen ahora con `SpeciesThermodynamics.ExhaustMixture(StoichiometricAfr)` escalado a la masa arrastrada; `ExhaustMixture` clampa el oxígeno de redondeo a cero, manteniendo todas las especies no negativas y pasando `Validate` con la zona no quemada vacía (`massU = 0 <= 1e-14`).
- `dotnet build tests/Dino2.Reactive.Tests -c Release` (tras la corrección): **0 advertencias, 0 errores**.
- `dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-zone-thermo-only`: **2/2 grupos pasados**, incluyendo «Two-zone flame geometry couples pending fresh volume and flags correlation limits» (el grupo que contiene el test de regresión).
- `git status --short` / `git diff`: confirman cambios mínimos y acotados; sin commitear ni push.

## 5. Limitaciones e incertidumbres registradas

- **`massU` inferido, no medido directamente:** la sustitución de temperatura se infiere del camino de código (`Resolve` líneas 145–147) y de la evidencia `Tu=2009,22 K`; no se instrumentó la masa de zona en tiempo de ejecución.
- **Suite completa de 24 grupos no re-ejecutada de punta a punta en esta sesión**, conforme a la guía de pruebas acotadas (el orquestador corre la aceptación completa tras la auditoría). Se verificó el grupo afectado (regresión) y el grupo objetivo 4T (pasó en las ejecuciones previas); los otros 22 grupos no se ven afectados por un cambio localizado dentro de un solo grupo de test.
- **Los bloqueos de dominio de entrainment 2T en Tu≈750–752 K son violaciones genuinas** de temperatura fresca (`massU > 1e-14`); no los altera el arreglo y se capturan/registrar como esperado.
- **No se declara validación científica:** este es un arreglo de corrección numérica/de guarda de dominio, no una validación física de la correlación.
- Los artefactos generados (`artifacts/stage2/*.csv|json`) están en `.gitignore`; no contaminan el repo. No se inspeccionaron CSV con `find` (operación previamente denegada).
- Cambios sin commitear; la rama y el commit los administra el orquestador.

## 6. Criterios de aceptación

- Falla REG-SCI-01 resuelta (grupo 4T pasa): **cumplido** (verificado en ejecuciones de suite completa).
- Arreglo mínimo, sin relajar dominio/tolerancias/cobertura: **cumplido** (1 línea + comentario; guarda intacta cuando hay masa fresca).
- Test de regresión que fija comportamiento corregido y guarda efectiva: **cumplido** (grupo pasa 2/2 con filtro `--two-zone-thermo-only`).
- Sin push ni cambios de control: **cumplido**.