# REG-SCI-01-FU-01 — Informe de implementación

**Tarea:** Documentar la constante de tiempo de combustión extrapolada en zona agotada.
**Estado:** COMPLETADO (parche documental). Sin cambio de física, rango de correlación ni tolerancias.

## Hallazgos del auditor previo

No existe dictamen de auditoría para esta tarea en `docs/autonomy/reports/` (solo el informe de investigación `REG-SCI-01-FU-01-research.md`), por lo que no hay hallazgos concretos que corregir ni casos de regresión asociados a dictámenes. Se tomó como base el informe de investigación, cuyo estado es «hipótesis confirmada por inspección estática».

| Hallazgo (investigación §2) | Archivo | Corrección | Caso de regresión |
|---|---|---|---|
| §2.2/§2.8: el comentario del acoplador no divulga que `sl`/`tau` se evalúan a la temperatura sustituida ni que es extrapolación | `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs` (líneas 105–120) | Comentario nuevo antes de `flameTemperature` documentando la extrapolación 1982, el acortamiento de `tau`, la tasa cero y la incertidumbre | Grupo «Two-zone flame geometry…» con `--two-zone-thermo-only` (caso agotado `InsideDomain` + tasa 0; guarda a 800 K) |
| §2.8: el informe de implementación de REG-SCI-01 no divulga la extrapolación | `docs/autonomy/reports/REG-SCI-01-implementation.md` | No se modificó (informe ajeno); la divulgación queda en el comentario de código y en este informe | — |

## Cambios realizados

- `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs`: +13 líneas de comentario (solo documentación) antes de `flameTemperature`/`sl`/`tau`. El comentario explica:
  - En zona agotada (`massU <= 1e-14`) no hay mezcla fresca que arrastrar (tasa cero más abajo).
  - `sl` de la correlación Metghalchi y Keck 1982 se evalúa a la temperatura de gases quemados sustituida (~2009 K en el caso REG-SCI-01), fuera del rango práctico 350–700 K.
  - `ConditionedBurn.LaminarSpeed` no tiene cota superior de temperatura: `sl` es una extrapolación de la ley de potencias y `tau = scale/sl` queda acortado (orden de magnitud o más frente a cualquier temperatura fresca dentro del rango).
  - Es aceptable solo como cierre que no cancela la combustión: el arrastre es cero y la mezcla pendiente sigue quemándose de primer orden mediante ese `tau`.
  - La magnitud extrapolada no está validada físicamente y es incierta; no es una velocidad de llama de mezcla fresca. La correlación de 1977 en cambio rechaza temperaturas > 750 K.
  - Se declara explícitamente que no se cambia física, rango ni tolerancias.

`git diff --stat`: 1 archivo, 13 inserciones, 0 supresiones. Ninguna línea ejecutable ni literal numérico alterado.

## Pruebas ejecutadas

1. `dotnet build tests/Dino2.Reactive.Tests -c Release --nologo` → **0 Advertencias / 0 Errores** (criterio de aceptación 4 cumplido).
2. `dotnet run --project tests/Dino2.Reactive.Tests -c Release --no-build -- --two-zone-thermo-only` → **2/2 grupos PASS**, incluyendo «Two-zone flame geometry couples pending fresh volume and flags correlation limits» (caso agotado `InsideDomain` con tasa 0 y guarda de dominio a 800 K). Exit real de la operación, sin simulación.

No se ejecutaron suites completas ni builds adicionales: el cambio es solo comentario y el verificador ejecutará las suites de aceptación requeridas.

## Criterios de aceptación

1. ✅ Documentado (comentario de código) que `tau` en zona agotada usa `sl` extrapolado a ~2009 K fuera del rango 350–700 K.
2. ✅ Explicado por qué la tasa de arrastre cero hace aceptable el uso de la extrapolación para la mezcla pendiente (cierre que no cancela la combustión de primer orden).
3. ✅ Sin alteración de física, rango de correlación ni tolerancias (diff solo de comentarios).
4. ✅ Compilación 0 advertencias / 0 errores.

## Limitaciones e incertidumbre

- La magnitud del acortamiento de `tau` (~10–21× según el cálculo algebraico del informe de investigación §2.6) no se midió en ejecución en esta sesión; se documenta como incertidumbre, no como valor validado.
- ~2009 K es la temperatura de gases quemados del caso registrado REG-SCI-01, no una constante universal.
- La conducta de la rama 1977 en zona agotada (lanza `ArgumentOutOfRangeException` a >750 K) queda diferida a una tarea separada; el comentario se acota a la correlación 1982.
- No se modificó el informe de investigación ni informes ajenos; no hay dictamen de auditoría previo para esta tarea.