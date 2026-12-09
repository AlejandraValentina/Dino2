# Banco termodinámico independiente de barrido 2T — fase 1

**Estado:** fase termodinámica base verificada; todavía sin mecanismos Blair.
**Rama base:** `research/2t-scavenging-physical-model`, commit `4a320a9`.

## Modelo

`BlairThermodynamicBank` mantiene dos inventarios extensivos, llamados zona de desplazamiento y zona de mezcla. Cada uno contiene las siete especies del modelo termoquímico, energía interna y masa de trazador fresco. No persiste P, T ni ρ como entradas independientes: `ScavengingZones.ClosePressure` deriva la presión común, los volúmenes parciales y las temperaturas a partir de esos inventarios y del volumen total impuesto.

Las corrientes prescritas identifican origen y destino. El donante de una zona aporta composición, temperatura, trazador y entalpía calculados de su estado actual. Una corriente externa declara composición, temperatura y fracción de trazador; por tanto, el retorno desde transfers o escape conserva las propiedades que quien prescribe ese caudal le asigna. Una corriente externa directa a escape modela bypass sin volumen de almacenamiento. Corrientes internas aplican fuentes opuestas a las zonas y se cierran con el trabajo interno p·dV. El trabajo externo del pistón se integra una vez como p·ΔV; la energía de las corrientes entra/sale como entalpía. No se añadió fuente de calor.

La integración es explícita de primer orden con subpasos por fracción de volumen/masa y por evento de agotamiento. Un agotamiento proporcional del inventario completo se maneja como evento analítico del integrador y deja la zona vacía exacta. Si se prescribe caudal después de que el donante se agotó, el banco falla explícitamente; no limita el caudal ni proyecta estado/composición. Una corriente de composición distinta que conduzca una especie a un límite se subdivide antes del agotamiento.

## Verificaciones

Se ejecutaron problemas sintéticos pequeños con condiciones controladas: sistema cerrado, compresión y expansión adiabáticas, dos temperaturas bajo presión común, entrada/salida simultánea, intercambio interzonal, bypass, retornos externos con composición/temperatura/trazador especificados, nacimiento de zona vacía, agotamiento exacto y rechazo de sobrecaudal. Para cada caso se midieron residuos absolutos y relativos de masa, especies, trazador y primera ley.

Los máximos entre casos ejecutados fueron:

- Masa: `4.01e−20 kg` absoluta, `1.34e−16` relativa.
- Especie: `2.71e−20 kg` absoluta, `1.69e−15` relativa.
- Trazador: `6.58e−21 kg` absoluta, `5.48e−17` relativa.
- Energía: `1.23e−6 J` absoluta, `2.02e−8` relativa (evento de agotamiento, 690 subpasos).
- Compresión adiabática: al reducir el máximo cambio de volumen de `1e−2` a `1e−3`, el error absoluto de entropía congelada bajó de `1.3547` a `0.1356 J/(kg·K)` (relación `0.1001`).

Los valores de cada caso están en [phase1-conservation.csv](phase1-conservation.csv); refinamiento en [phase1-refinement.csv](phase1-refinement.csv). El comando `dotnet run --project tests/Dino2.TwoStroke.Tests -c Release -- --blair-thermodynamic-bank` reproduce los problemas; `--blair-scavenging-bank` confirma que el banco volumétrico B90 anterior permanece sin regresión.

## Alcance y transición

La fase 1 pasa como motor de balances 0D independiente. No constituye aún validación de los mecanismos incrementales de Blair, no reproduce todavía las curvas SCRE/Yamaha 6 con las dos zonas termodinámicas y no modifica el solver ni ejecuta un motor.

El avance a mecanismos requiere definir, sin imponer pureza de escape, los volúmenes equivalentes de aporte y referencia; el intercambio directo de desplazamiento entre inventarios/corrientes; y la evacuación de la zona mezclada de acuerdo con los balances incrementales publicados. Tras implementarlos se debe volver a probar recuperación del banco fijo y documentar las diferencias por densidad/temperatura antes de considerar retornos no estacionarios.
