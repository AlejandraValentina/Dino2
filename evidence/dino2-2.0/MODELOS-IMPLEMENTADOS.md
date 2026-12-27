# Modelos implementados

## Correlación de Wiebe global 2T de Galindo et al. (2011)

- **Selección:** `combustion.correlation = "Galindo2011Global"`; `null` conserva el modelo 1.9. La UI expone esta opción en el editor 2T y en **Opciones científicas**; el wizard permite elegirla en **Combustión → Parámetros avanzados**. Proyectos antiguos sin esta propiedad se leen sin cambios.
- **Entradas de cada ciclo:** densidad geométrica a la chispa, velocidad media del pistón, avance y fracción residual calculada por el solver.
- **Salidas:** duración y exponente Wiebe. El punto calculado guarda modelo, referencia, entradas, salidas y avisos en `CombustionCorrelation`; el explorador de ciclo usa la duración calculada.
- **Dominio:** correlación global publicada para dos motores pequeños SI 2T; `x_r < 1/2,06`. El estado fuera de dominio queda registrado como `OutsideDomain`.
- **Compatibilidad:** excluyente con Wiebe/duración manuales y con turbulencia/entrainment. La ley histórica y sus parámetros quedan intactos cuando la opción es `null`.

## Integrador 2T

El integrador ahora acota `h` al extremo de combustión que se calcula al inicio de cada ciclo. Se aplica tanto al modelo empírico nuevo como al modelo reducido de duración turbulenta ya existente. No se alteran los límites de CFL, los criterios de periodicidad ni el esquema de integración.

## Subsistemas existentes reutilizados

Se conserva el flujo transitorio por lumbreras, los ductos 1D de transferencia y escape, el estado de especies del cilindro/cárter, el cierre energético, las válvulas de láminas y los modelos de barrido Blair/perfect-mixing disponibles. Esta entrega no afirma que dichos modelos sean validaciones experimentales nuevas.
