# Arquitectura turbina, eje y compresor

El modelo del lado del gas y la mecánica del eje son componentes distintos:

```text
red de escape → expansión de turbina → potencia al eje
                                         ↓
admisión ← compresor centrífugo existente ← eje común
```

`GenericTurbineModel` resuelve la expansión total-total con eficiencia prescrita. `TurbineMap` aporta una cobertura estacionaria de capacidad y eficiencia cuando se dispone de datos con trazabilidad. `TurboShaftModel` conserva inercia y balance de potencia. `CentrifugalCompressorModel` continúa evaluándose con su mapa existente y un régimen de eje como entrada explícita; no se crea otra implementación de compresor.

El solver de red de Dino2 1.5 aún no transporta velocidad/energía del turbo en sus etapas de integración. En consecuencia, los componentes nuevos no se presentan como un sistema de motor ya acoplado. La siguiente etapa debe agregar estado de eje a la evaluación del ciclo, incluir turbina en la red de escape con ledger de extracción y acoplar las potencias de escape/admisión hasta periodicidad. Solo después debe activarse `DriveSource=TurboShaft` para proyectos ejecutables.
