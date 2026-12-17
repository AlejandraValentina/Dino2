# Arquitectura turbina, eje y compresor

El modelo del lado del gas y la mecánica del eje son componentes distintos. Cada eje tiene una turbina y un compresor. Las topologías probadas son un turbo simple y dos turbos paralelos con intercooler común:

```text
colector → turbina A → eje A → compresor A ┐
colector → turbina B → eje B → compresor B ├→ plenum/intercooler común
colector → wastegate A/B → frontera       ┘
```

`GenericTurbineModel` resuelve la expansión total-total con eficiencia prescrita. `TurbineMap` aporta una cobertura estacionaria de capacidad y eficiencia cuando se dispone de datos con trazabilidad. `TurboShaftModel` conserva inercia y balance de potencia. `CentrifugalCompressorModel` continúa evaluándose con su mapa existente y un régimen de eje como entrada explícita; no se crea otra implementación de compresor.

`PhysicalGasCycle` integra la energía de cada eje en el mismo estado que colectores y cilindros. La velocidad se obtiene de la energía almacenada en cada etapa. El ledger distingue energía extraída del gas, potencia mecánica de turbina, carga del compresor y pérdidas. Las pruebas L4 simple y biturbo paralelo alcanzan periodicidad, permanecen dentro de los límites declarados y cierran el balance energético con áreas y eficiencias sintéticas. No representan mapas comerciales ni validación experimental.

`TurbocompressorNetworkBuilder.ApplySingleTurbo` construye la topología asistida simple, y `ApplyParallelTurbos` agrega cualquier cantidad de turbocompresores paralelos independientes en un plenum/colector común, con intercooler común opcional y wastegate por turbo. Todavía no hay constructor asistido para separar por bancadas, twin-scroll ni turbo secuencial.
