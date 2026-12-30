# Diseño de escape 2T

En Design Tools, seleccione “Cámaras de expansión”. Revise EVO, régimen objetivo, temperatura de gas, diámetros, longitud de colector y semiángulos. El generador emplea una estimación de tiempos de onda y valores geométricos explícitos; no resuelve una optimización global ni declara un escape óptimo.

Si el largo calculado de cámara es no positivo, corrija geometría, objetivo de RPM o supuestos: el programa debe rechazarlo, no recortarlo. Una dimensión corta positiva se mantiene y muestra aviso. Aplique al proyecto solo tras revisar dimensiones y supuestos. Exporte el CSV de dimensión completa o el patrón DXF del difusor.

El patrón DXF es un sector anular plano con unidades mm. No incorpora espesor, soldadura, tolerancia, curvatura de fabricación ni certificación estructural. El escape 1D del solver es la discretización/segmentación que el modelo admita; el patrón de chapa no sustituye análisis de ondas.
