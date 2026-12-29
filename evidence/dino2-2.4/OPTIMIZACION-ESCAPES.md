# Optimización de escapes

La interfaz Pareto ya permite objetivos de potencia, atrapamiento, presión y cortocircuito, así como mallas de resolución y checkpoint. La nueva fuente geométrica queda integrada al núcleo que evalúa sus candidatos. El refinamiento de los candidatos 125 cc a paso angular 1x/2x/4x se ejecuta mediante `run_pareto_refinement.py`, con salidas en `campaigns/pareto-refinement/`.

Solo se deben usar candidatos que hayan convergido en ciclo y respeten sus restricciones físicas. Un candidato no periódico o de dominio no establecido no se recomienda aunque mejore potencia. La malla espacial dentro del estudio Pareto heredado se registra aparte de este refinamiento temporal; no se combina el índice angular con la cantidad de celdas.

No hay aquí una validación de motor 125 cc real que avale el óptimo. La exploración prueba integración/robustez computacional bajo modelos y parámetros indicados; no demuestra que el diseño sea óptimo experimentalmente.
