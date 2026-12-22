# REG-SCI-01-FU-02 — Informe de implementación

**Tarea:** Definir y probar la correlación laminar 1977 en zona no quemada agotada.
**Estado:** Corrección local implementada y pruebas focales superadas. La suite completa y la verificación independiente quedan para el verificador local.

## Hallazgos concretos y correcciones

No existe dictamen de auditoría específico para REG-SCI-01-FU-02 en `docs/autonomy/reports/`. El antecedente usable es el hallazgo no bloqueante registrado en `REG-SCI-01-FU-01-review-1.json:10` y el informe de investigación `REG-SCI-01-FU-02-research.md`.

| Hallazgo | Archivo y evidencia | Corrección | Caso de regresión |
|---|---|---|---|
| Con `massU <= 1e-14`, la rama 1977 evaluaba `Metghalchi1977IsooctaneSpeed` con la temperatura quemada sustituida y lanzaba `ArgumentOutOfRangeException` por T > 750 K | `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs:123-126`; `src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:19-24`; reproducción antes del parche con exit 1 | Cierre proyectado solo en zona agotada: T a [298,750], p a [0.4,40] atm, residuo a [0,0.2], φ=1; arrastre cero y `tau` finito | `tests/Dino2.Reactive.Tests/Program.cs:345-377`: estado agotado con `BurnedTemperatureK > 750`, `InsideDomain`, tasa 0, `sl/tau` finitos y valor de cierre exacto |
| La trampa de presión del informe (§2.6) era real: el punto agotado medido tenía `PressurePa = 7616365.066876474 Pa > 40 atm`; un cierre solo-T habría seguido rechazando | `artifacts/stage2/reg-sci-01-fu-02-exhausted-1977.json` (salida ignorada por git) | La proyección incluye presión; el caso usa `ClosurePressurePa = 4053000 Pa` | Misma prueba; el valor de cierre se recalcula desde el punto resuelto, por lo que un cambio silencioso de la proyección la rompe |
| El rechazo de mezcla fresca 1977 fuera de 298–750 K debía permanecer cubierto | `tests/Dino2.Reactive.Tests/Program.cs:379-388`; `ConditionedBurn.cs:7-12,22-24` | No se alteró la guarda ni la evaluación de mezcla fresca | Fresca a 800 K con parámetros 1977 → `OutsideCorrelationDomain`; se conservan el caso 1982 a 800 K y `Reject(751 K)` |
| No se debían alterar 1982, tolerancias ni correcciones de REG-SCI-01/FU-01 | Diff revisado en `EntrainmentTwoZoneCoupler.cs` y `Program.cs` | La rama 1982, `ConditionedBurn.cs`, rangos y tolerancias quedan intactos; solo se divide la rama 1977 entre masa fresca y zona agotada | Casos 1982 agotado/fresca existentes y pruebas de función 1977 siguen en el mismo grupo |

## Archivos modificados

- `src/Dino2.Core/Combustion/EntrainmentTwoZoneCoupler.cs`: la rama 1977 usa evaluación original solo cuando hay masa fresca; en zona agotada llama a `ExhaustedMetghalchi1977Closure` (`:123-126`, `:176-191`). El comentario de 1982 de REG-SCI-01-FU-01 no se modificó.
- `tests/Dino2.Reactive.Tests/Program.cs`: casos 1977 agotado y fresco, aserciones de cierre y evidencia del punto resuelto (`:345-388`).
- `docs/autonomy/reports/REG-SCI-01-FU-02-implementation.md`: este informe.
- Evidencia local ignorada por git: `artifacts/stage2/reg-sci-01-fu-02-exhausted-1977.json`.

No se modificó `ConditionedBurn.cs`, ni informes ajenos, ni controles, ni el repositorio original. No hubo push.

## Tratamiento elegido, justificación e incertidumbre

- `sl` en zona agotada-1977 es un **valor de cierre**, no una velocidad de llama física a la temperatura de gases quemados. Se proyecta el estado al dominio del ajuste 1977 y se usa la misma función pública, sin un segundo evaluador ni extrapolación silenciosa.
- `tau = scale/sl` queda finito y positivo; el arrastre es cero porque `massU <= 1e-14`. La mezcla pendiente continúa quemándose de primer orden mediante `pending/BurnUpTimeS` (`TwoZoneThermodynamics.cs:204-222`).
- φ se fija a 1 porque el ajuste 1977 solo existe para mezcla estequiométrica. En trayectorias integradas, φ fuera de ese valor ya habría sido rechazado en mezcla fresca; en llamadas directas al acoplador el cierre supone pendiente estequiométrica.
- Incertidumbre: respecto de una extrapolación hipotética a T ≈ 1800 K, el cierre en 750 K acorta `sl` entre aproximadamente 5.7 y 8.1 veces según α; la proyección de presión aporta un factor menor. No hay datos experimentales en la evidencia disponible que calibren el quemado de pendiente en este cierre, por lo que no se declara validado ni se afirma inocuidad sobre SOC/CA50/EVO.

## Pruebas y compilación ejecutadas

1. **Reproducción antes de la corrección**  
   `dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --two-zone-thermo-only`  
   Resultado real: **exit 1**, `1/2` grupos; `ArgumentOutOfRangeException` en `ConditionedBurn.cs:23` vía `EntrainmentTwoZoneCoupler.cs:124`. El parámetro informado es `temperature`, aunque la medición posterior mostró que la presión también estaba fuera de dominio.
2. **Prueba focal después de la corrección**  
   Mismo comando. Resultado real: **exit 0**, `2/2 reactive test groups passed`, incluyendo el grupo `Two-zone flame geometry couples pending fresh volume and flags correlation limits`.
3. **Compilación del proyecto de pruebas afectado**  
   `dotnet build tests/Dino2.Reactive.Tests -c Release --nologo`  
   Resultado real: **exit 0**, `0 Advertencia(s)`, `0 Errores`.
4. **Evidencia del punto agotado**  
   `BurnedTemperatureK = 1799.9999999999998`, `PressurePa = 7616365.066876474`, `ClosureTemperatureK = 750`, `ClosurePressurePa = 4053000`, φ=1, residuo=0.

No se ejecutó la suite Reactive completa ni el selector 2T: el cambio está cubierto por la ruta focal del acoplador y las suites de aceptación corresponden al verificador local. No se repitió ninguna batería completa ni un build sin cambios relevantes.

## Limitaciones

- La verificación independiente de compilación y suites completa queda pendiente para el verificador; este informe no la simula ni la declara superada.
- No se cuantificó dinámicamente el efecto del cierre sobre una simulación con pendiente no quemada al agotarse la zona; solo se prueba su finitud, positividad y coherencia con `tau`.
- La referencia bibliográfica completa de la tesis MIT de 1977 no está disponible en los archivos consultados; no se inventó título, página o identificador.
- Las rutas con `CorrelationOverrides` pueden fallar antes del acoplador por exigir densidad no quemada positiva; quedan fuera del alcance de esta tarea.