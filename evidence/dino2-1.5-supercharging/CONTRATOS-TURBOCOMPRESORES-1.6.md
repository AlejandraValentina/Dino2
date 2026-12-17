# Contratos preparados para Dino2 1.6 (sin turbocompresor en 1.5)

Dino2 1.5 no implementa turbinas ni turbocompresores. Se conservan contratos reutilizables
para el futuro:

- `CompressorMap` y `CentrifugalCompressorModel` reciben régimen de eje explícito y usan
  variables corregidas/procedencia; el solver del compresor no depende del cigüeñal.
- `GasLinkComponent.DriveSource` declara `Crankshaft` o `TurboShaft`; el segundo está
  rechazado de forma explícita durante 1.5.
- `CompressorInlet`, estados de salida, masa/flujo de especies, trabajo al gas, potencia de
  eje y pérdidas mecánicas son contratos separados.
- `GasLinkComponent` lleva los parámetros persistibles de compresor, intercooler y bypass.
  Los enlaces tienen balances integrados por ciclo para masa, energía y calor.
- La entrada de velocidad corregida se puede alimentar en 1.6 desde un estado de eje común.
  La turbina deberá aportar potencia/torque del eje y conservar su propia expansión,
  eficiencia, mapa, límites de régimen y libro de energía.

El acoplamiento futuro requerirá resolver simultáneamente potencia de turbina, compresor,
inercia/régimen del conjunto y demanda del motor. `TurboShaft` reservado no es funcional:
la validación lo rechaza con un mensaje que remite a 1.6. No se incorporaron entrainment,
correlaciones de turbina ni datos experimentales.
