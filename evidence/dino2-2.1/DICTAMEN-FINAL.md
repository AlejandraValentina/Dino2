# Dictamen Dino2 2.1

## Dictámenes separados

1. **Calidad del software:** aprobado con reservas. Solución Release y regresión integral pasaron; el CLI Pareto y el portable se verificaron. La UI aún no integra el Pareto.
2. **Verificación numérica:** aprobado dentro de las pruebas y dominios ejecutados; la regresión integral terminó con código 0 y campañas X30/Cartwright cierran en los casos periódicos reportados. Cinco RPM Junior siguen fuera de dominio.
3. **Fidelidad física:** con reservas. Se mantienen modelos 0D/1D, perfiles de barrido y cierres conservativos existentes. El nuevo Pareto no cambia la física ni resuelve el déficit de carga; orientación 3D de ports no se infiere.
4. **Validación experimental:** pendiente. Las comparaciones históricas no equivalen a una campaña 2.1 independiente; no se redujo el RMSE mediante un modelo físico nuevo.
5. **Utilidad para diseño/optimización:** parcial. La búsqueda de grilla 2D multiobjetivo tiene API de núcleo y CLI; faltan persistencia/reanudación, perturbaciones robustas, límites de fabricación y UI Desktop.
6. **Aptitud comercial predictiva:** no aprobada. No hay evidencia independiente suficiente para prometer potencia predictiva comercial.

## Dictamen global

**APROBADO CON RESERVAS como incremento de software experimental; INCOMPLETO como proyecto científico/comercial predictivo.** Se reprodujo baseline, se añadió búsqueda Pareto de gas exchange, pasó la regresión integral (exit 0) y se verificó el portable x64 incluyendo CLI, guardado/reapertura por CLI, simulación 2T y optimización. No se añadió un nuevo cierre físico de barrido ni datos independientes para resolver la brecha de potencia; Desktop aún no expone la herramienta Pareto. La evidencia no sustenta precisión predictiva comercial.

## Prioridades siguientes

1. Integrar la CLI Pareto en Desktop, añadir checkpoints/reanudación y restricciones físicas y de fabricación explícitas.
2. Obtener datos con trazador y presión sincronizada en cilindro/transfer/escape, caracterizar Cd por port y validar el modelo sin ajustar y evaluar sobre la misma curva.
3. Desarrollar el cierre de barrido nuevo solo con soporte de datos/ecuaciones y contrastes de conservación; no calibrarlo y evaluarlo en la misma curva.
4. Ampliar dimensiones/objetivos solo con presupuestos de costo, restricciones físicas/fabricables explícitas y análisis de sensibilidad.
