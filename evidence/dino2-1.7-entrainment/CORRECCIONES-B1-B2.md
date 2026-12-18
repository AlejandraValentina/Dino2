# Correcciones B1/B2 — inventario, volumen y kernel

## Convención de estado

- La zona no incorporada contiene `AvailableMassKg - EntrainedMassKg` y sus especies y energía sensible/termoquímica.
- La zona incorporada contiene exactamente `EntrainedMassKg`: mezcla fresca pendiente más productos. Su volumen completo es el volumen geométrico encerrado por el frente. No se suma otra vez el volumen de la fracción pendiente.
- `BurnedMassKg` es el avance acumulado de reacción. `PendingFreshSpeciesKg` identifica explícitamente la parte fresca de la zona incorporada y tiene masa `Me - Mb`.
- La tasa de consumo se limita por el inventario de combustible y oxígeno dentro de la zona incorporada. El transporte hacia ella conserva las especies donantes.

## Cambios geométricos y de inicialización

El contacto de camisa compara `offsetXY + radius` con el radio interior; una llama centrada pequeña ya no toca la camisa por construcción. Culata, pistón y camisa se informan individualmente.

`InitializeWithKernel` calcula la esfera recortada por la cámara, usa la densidad de la carga global y transfiere su masa y especies de la mezcla no incorporada a la incorporada. Ambas energías se vuelven a evaluar a la temperatura inicial con las propiedades NASA. No se introduce masa quemada ni energía de chispa.

## Límites comprobados

Los casos de banco cubren `Me=Mb`, `Me>Mb`, `Mb=0`, productos expandidos, agotamiento de mezcla no incorporada, consumo pendiente, área/contacto geométrico y limitación por combustible/oxígeno. El núcleo vacío no define un frente representable; el arranque del motor debe utilizar la inicialización con kernel.

La velocidad laminar para consumir la mezcla pendiente cuando `Mu=0` se evalúa con la temperatura de la zona incorporada, que puede ser rica en productos. Es una aproximación de cierre y no representa por sí misma una mezcla fresca real; la integración de motor deberá reportar este dominio/estado límite.

## Verificación

`Dino2.Reactive.Tests` focalizado: pruebas `Two-zone common pressure, interzone transfer, reaction and RK4 refinement` y `Two-zone flame geometry couples pending fresh volume and flags correlation limits`. No se atribuye aquí aceptación de motor; ésta requiere los adaptadores B3/B4.
