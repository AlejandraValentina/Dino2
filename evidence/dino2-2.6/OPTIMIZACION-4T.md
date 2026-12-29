# Optimización 4T

La campaña multi-parámetro ejecuta el solver 4T productivo. Admite alzadas, centros/duración de levas y parámetros de estudio; parámetros de conductos se habilitan sólo cuando existen. El checkpoint versionado conserva baseline/configuración, parámetros/rangos, objetivos/restricciones, semilla/presupuesto, estado de búsqueda y hashes de compatibilidad.

Objetivos: potencia/par pico y media, eficiencia volumétrica, BSFC, magnitud de trabajo de bombeo, presión máxima, carga dinámica estimada y banda útil sobre puntos RPM realmente calculados. Dinámica de válvula usa entrada de resorte explícita y es preliminar. Falta de datos vuelve el objetivo inelegible o hace fallar restricciones cerradas.

Desktop permite cancelar, guardar/reanudar, revalidar a ×1/×2/×4 y aplicar candidato como Variante B. La baseline A no se altera. Evidencia focal previa: Core 38/38, Studies 7/7, FourStroke 29/29; suites de regresión actuales anotadas aparte.

Límites: no se demuestra convergencia global; banda útil discreta y umbral fijo 0.9 en UI; dinámica simplificada sin contraste experimental.
