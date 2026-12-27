# Flujo de optimización

El flujo integrado conserva la pestaña Plan para elegir motor actual, A o base abierta, y definir uno o dos parámetros con límites y paso; la pestaña Optimizador Pareto reúne objetivos, banda, límites de presión/intercambio, presupuesto, resolución y ejecución; Frente Pareto permite seleccionar un candidato; Candidatos conserva verificación numérica, curvas A/B, diagnóstico RPM y aplicación como B. La salida CSV permite llevar resultados a otras herramientas.

Las entradas numéricas usan unidades visibles. Los límites de presión, atrapamiento y cortocircuito son opcionales y vacíos significan que no se activa esa restricción. La validación rechaza bandas fuera de la grilla y configuraciones inadmisibles. La etiqueta de estado distingue factible, frente, no convergido e incumplimiento.

El progreso comunica candidatos terminados, estado y ETA estimada por velocidad observada. El checkpoint se guarda tras cada candidato completo. El botón reanudar requiere que coincidan motor, parámetros, objetivos y restricciones.
