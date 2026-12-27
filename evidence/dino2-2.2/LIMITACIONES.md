# Limitaciones

- Búsqueda de grilla de hasta 96 puntos y dos parámetros; no es optimizador adaptativo ni continuo.
- Resolución/solver según modelos integrados. Falta sensibilidad estadística, optimización bajo incertidumbre y perturbación Monte Carlo automática.
- No se certifican interferencias 3D, fabricabilidad, fatiga, materiales, ruido, emisiones normativas ni durabilidad.
- BSFC solo tiene valor donde el punto del solver publica BSFC positivo; un candidato sin valores válidos queda excluido para ese objetivo.
- La UI expone tres clases de restricciones de rendimiento. Las validaciones geométricas generales proceden del modelo; reglas de fabricación quedan como recomendación.
- No hay validación experimental nueva de estos candidatos. Más resolución numérica no equivale a más exactitud física ni a validación comercial predictiva.
