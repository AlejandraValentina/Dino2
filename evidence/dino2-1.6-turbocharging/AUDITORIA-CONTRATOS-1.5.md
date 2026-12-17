# Auditoría de contratos Dino2 1.5 para turbo

Esta auditoría describe el punto de partida antes de integrar el eje. La red 4T ya pasa la energía rotacional por el integrador y transporta su régimen a la evaluación de los componentes. Véanse [BALANCE-EJE.md](BALANCE-EJE.md) y [VALIDACION-MOTORES.md](VALIDACION-MOTORES.md).

## Reutilizable

- `CentrifugalCompressorModel.Evaluate` recibe estado de admisión, velocidad de eje y presión de descarga explícitos. Sus mapas ya validan procedencia, referencias, líneas de velocidad y límites, y devuelven estado de dominio sin extrapolar.
- `GasLinkComponent.DriveSource` ya contiene `Crankshaft` y `TurboShaft`; en 1.5 `Validate()` rechaza este último deliberadamente. Esta rama retira el rechazo general y debe terminar de conducir la velocidad desde el estado de `TurboShaftModel` antes de conectar el modo a la red.
- `PhysicalGasNetwork` representa topología, no estado mecánico. `PhysicalGasCycle` evalúa etapas transitorias y acumula ledgers de masa, especies, energía, trabajo y calor. La extensión correcta tiene que pasar el estado de eje a esas evaluaciones y conservar el acoplamiento durante el ciclo.
- `MultiSimulator` agrega cilindros y `GeneralizedMultiConfiguration` persiste configuraciones. Las arquitecturas turbina/compresor necesitan identidad de eje para evitar conectar accidentalmente unidades independientes.
- `IntercoolerModel`, bypass y flujos de red se conservan. El compresor centrífugo no se duplica ni modifica.

## Límite identificado

La evaluación actual de componentes recibe régimen de motor, y el adaptador del compresor calcula `DriveRatio × engineSpeedRpm`. No existe aún estado de velocidad turbo en la evaluación de etapas del ciclo. Habilitar `TurboShaft` sin esa dependencia produciría una aceptación sintáctica sin accionamiento físico; por eso el nuevo modelo de turbina/eje queda aislado hasta implementar el transporte del estado a través del simulador.
