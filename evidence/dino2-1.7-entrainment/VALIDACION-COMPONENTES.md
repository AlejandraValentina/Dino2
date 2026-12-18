# Verificación independiente de componentes

Pruebas agregadas a `tests/Dino2.Tests/Stage13Checks.cs` bajo “1.7 entrainment components”:

- Esfera completa y semiesfera cotejadas con fórmulas cerradas independientes de volumen y área.
- Corte por pared lateral del bore y bujía desplazada.
- Convergencia al duplicar la cuadratura axial.
- Incorporación constante y solución cerrada del consumo de primer orden.
- Agotamiento de mezcla disponible, orden de masas y combustible pendiente.

Comando focalizado reproducible: `scripts/verify-entrainment-components.ps1`. Registro: `verify-components.log`; **1/1 grupo pasó**. En la regresión Release completa del código final, el grupo volvió a pasar dentro de los **62/62 grupos** de `Dino2.Tests`.

La primera corrida de regresión detectó una expectativa errónea de monotonicidad del estimador de refinamiento en un cruce de pared. La segunda detectó que el centro desplazado elegido todavía dejaba la esfera dentro del bore. Se preservaron ambas salidas en `verify-preliminary.log` y `verify-preliminary-2.log`; el test ahora compara contra una referencia más fina y usa un centro que sí cruza la pared. La prueba focalizada y la regresión final pasan. Esto no cubre zonas, solver acoplado ni validación experimental.
