# Arquitectura turbina, eje y compresor

El modelo del lado del gas y la mecánica del eje son componentes distintos. Cada eje tiene una turbina y un compresor. Las topologías probadas son un turbo simple y dos turbos paralelos con intercooler común:

```text
colector → turbina A → eje A → compresor A ┐
colector → turbina B → eje B → compresor B ├→ plenum/intercooler común
colector → wastegate A/B → frontera       ┘
```

`GenericTurbineModel` resuelve la expansión total-total con eficiencia prescrita. `TurbineMap` aporta una cobertura estacionaria de capacidad y eficiencia cuando se dispone de datos con trazabilidad. `TurboShaftModel` conserva inercia y balance de potencia. `CentrifugalCompressorModel` continúa evaluándose con su mapa existente y un régimen de eje como entrada explícita; no se crea otra implementación de compresor.

`PhysicalGasCycle` integra la energía de cada eje en el mismo estado que colectores y cilindros. La velocidad se obtiene de la energía almacenada en cada etapa. El ledger distingue energía extraída del gas, potencia mecánica de turbina, carga del compresor y pérdidas. Las pruebas L4 simple y biturbo paralelo alcanzan periodicidad, permanecen dentro de los límites declarados y cierran el balance energético con áreas y eficiencias sintéticas. No representan mapas comerciales ni validación experimental.

`ApplySingleTurbo` construye la topología asistida simple. `ApplyParallelTurbos` admite ejes independientes en un plenum y colector comunes con intercooler compartido o ramas de refrigeración propias. `ApplyGroupedTurbos` conecta parejas exclusivas de grupos con un eje, un intercooler y una wastegate por pareja. La topología por grupo se ha verificado por bancada y por fila. Twin-scroll y turbo secuencial quedan fuera del dominio de las redes asistidas.
