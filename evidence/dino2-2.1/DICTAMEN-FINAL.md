# Dictamen Dino2 2.1

## Dictámenes separados

1. **Calidad del software:** aprobado para la pequeña API nueva de Pareto tras build Release sin advertencias y prueba focalizada. No es dictamen de toda la aplicación.
2. **Verificación numérica:** aprobado dentro de las pruebas y dominios ejecutados; campañas X30/Cartwright cierran en los casos periódicos reportados. Cinco RPM Junior siguen fuera de dominio.
3. **Fidelidad física:** con reservas. Se mantienen modelos 0D/1D, perfiles de barrido y cierres conservativos existentes. El nuevo Pareto no cambia la física ni resuelve el déficit de carga; orientación 3D de ports no se infiere.
4. **Validación experimental:** pendiente. Las comparaciones históricas no equivalen a una campaña 2.1 independiente; no se redujo el RMSE mediante un modelo físico nuevo.
5. **Utilidad para diseño/optimización:** parcial, no lista completa de objetivos. La búsqueda de grilla 2D multobjetivo funciona; faltan persistencia/reanudación, perturbaciones robustas, límites multi-parámetro, más objetivos y UI de entrega.
6. **Aptitud comercial predictiva:** no aprobada. No hay evidencia independiente suficiente para prometer potencia predictiva comercial.

## Dictamen global

**INCOMPLETO / aprobado con reservas para software experimental**, no una entrega comercial predictiva terminada. La evidencia confirma reproducción del baseline y una herramienta Pareto útil, pero no implementa todavía un nuevo cierre físico de barrido calibrable con mediciones independientes, ni satisface la integración Desktop, la campaña completa, y la verificación portable pedida. Estas carencias no se deben encubrir con el resultado de la prueba sintética de Pareto.

## Prioridades siguientes

1. Construir y verificar portable 2.1.0 desde commit limpio; ejecutar smoke 2T, optimizer, guardar/reabrir, manifiesto y SHA-256.
2. Ejecutar la regresión integral una vez y registrar stdout, stderr y exit code separados.
3. Exponer solicitudes Pareto persistibles y reanudables en CLI y flujo Desktop, con captura de cambios y restricciones.
4. Obtener datos con trazador y presión sincronizada en cilindro/transfer/escape, caracterizar Cd por port y validar el modelo sin ajustar y evaluar sobre la misma curva.
5. Ampliar dimensiones/objetivos solo con presupuestos de costo, restricciones físicas/fabricables explícitas y análisis de sensibilidad.
