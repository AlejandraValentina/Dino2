# Acoplamiento con solver 4T

`CamLobeDesign.ApplyTo(PoppetValve)` guarda traza, eventos, diseño y SHA-256 en la válvula de la configuración. `EngineSimulation.Run(FourStrokeConfiguration)` sigue siendo el único ejecutor. Los estados interpolan esa alzada en `ValveFlow`; el solver usa la geometría de cortina/garganta y sus mapas Cd directos/reversos ya presentes. No se duplica Cd ni se inserta una restricción en serie adicional.

La prueba de ablación de `tests/Dino2.FourStroke.Tests/Program.cs` ejecuta misma configuración, RPM y cinemática de ciclo antes/después de sustituir la ley histórica sinusoidal por una tabla sintética 0–720°. Verifica que el torque indicado cambia y que la traza queda igual tras guardar/abrir. Es prueba de cableado funcional, no validación experimental ni una comparación de diseño de motor comercial.

El perfil afecta caudales/áreas de válvula instante a instante; el solver completo puede propagar cambios hacia masa fresca, residual, VE, bombeo y trabajo. La campaña 4T llama al mismo `EngineSimulation.Run` por candidato. Queda pendiente una matriz de regímenes comparable en un motor medido con mapas Cd propios y solución 1D, más evaluación completa de masa/residual/caudales con esos archivos.

Los mapas Cd existentes conservan metadatos, dirección y cobertura. Un valor escalar sin medición es estimado y debe permanecer identificado. El Core 4T usa casos sintéticos de 0D; el escritorio existente también prueba el acoplamiento de conductos MUSCL con 1D, pero aún no se ha ejecutado una campaña de leva en el conjunto X30/TCC-III.
