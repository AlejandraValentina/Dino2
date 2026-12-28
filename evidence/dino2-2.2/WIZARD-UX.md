# Flujo de optimización

El flujo integrado conserva la pestaña Plan para elegir motor actual, A o base abierta, y definir uno o dos parámetros con límites y paso. La navegación guiada enlaza ocho páginas del flujo: motor, plan, optimización, ejecución, frente, candidatos, aplicación e informe. La pestaña Optimizador Pareto reúne objetivos, banda, límites de presión/intercambio, presupuesto, resolución y ejecución; Frente Pareto permite filtrar y seleccionar candidatos; Candidatos conserva verificación numérica, curvas A/B, diagnóstico RPM y aplicación como B. La salida CSV etiqueta objetivos, parámetros y unidades.

Las entradas numéricas usan unidades visibles. Los límites de presión, atrapamiento y cortocircuito son opcionales y vacíos significan que no se activa esa restricción. La validación rechaza bandas fuera de la grilla y configuraciones inadmisibles. La etiqueta de estado distingue factible, frente, no convergido e incumplimiento.

El progreso comunica candidatos terminados, estado y ETA estimada por velocidad observada. El checkpoint se guarda tras cada candidato completo, distingue estado intermedio de terminal y se reabre con validacion de huella y contenido. El boton reanudar requiere que coincidan motor, parametros, objetivos y restricciones. Solo una campana terminada y un candidato revalidado en 1x/2x/4x se pueden aplicar como B.
