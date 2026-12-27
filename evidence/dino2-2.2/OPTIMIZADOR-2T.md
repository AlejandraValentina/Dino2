# Optimizador de diseño 2T — Dino2 2.2

La pestaña **Optimizador Pareto** vive dentro de Estudios 2T. Reutiliza motor actual/original, dos ejes de `TwoStrokeStudy`, configuración y curvas del solver. Cada eje se define como mínimo, máximo e incremento; el plan no permite una malla por encima de 96 candidatos y el perfil seleccionado impone además 12, 36 o 95 candidatos. La resolución de búsqueda se elige en 1×, 2× o 4×; la comprobación final existente refina de nuevo ×1/×2/×4 respecto de la base elegida.

Hay diez objetivos disponibles: potencia pico, par pico, potencia media, par medio, banda útil (porción de la banda donde potencia supera el 80% del máximo de esa banda), BSFC, atrapamiento medio, eficiencia de barrido media, masa fresca neta al escape media y presión máxima. Dos se seleccionan para construir el frente. Las bandas usan extremos que coinciden con RPM configuradas. No se extrapolan puntos.

La interfaz admite límites máximos de presión de cilindro y de cortocircuito fresco, y un mínimo de atrapamiento. La configuración base pasa `TwoStrokeConfiguration.Validate`; cada candidato se vuelve a validar y cada punto fuera de dominio, incompleto o no convergido queda excluido. Se pueden comparar las curvas, revisar el diagnóstico por RPM, verificar a refinamientos crecientes y aplicar una variante B conservando A.

La búsqueda enumera una grilla discreta, no hace optimización continua, adaptación ni inferencia de un óptimo global. El resultado son predicciones del modelo con la geometría y condiciones declaradas.
