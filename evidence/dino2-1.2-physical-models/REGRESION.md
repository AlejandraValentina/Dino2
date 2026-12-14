# Regresión 1.2

- Compilación Release de `Dino2.slnx`: 0 advertencias, 0 errores.
- `Dino2.Tests`: 51/51 grupos (43 previos + 5 de herramientas 1.1 + 3 nuevos
  de disco/láminas/turbulencia en 1.2).
- `Dino2.TwoStroke.Tests`: suite completa verde, incluidos los casos nuevos
  de admisión por pistón (periodicidad y rechazo de híbridos) y combustión
  turbulenta (periodicidad, CA10<CA50<CA90, presión pico física, diferencia
  efectiva frente a Wiebe). Los proyectos históricos sin los campos nuevos
  reproducen los resultados previos (la suite histórica es la evidencia:
  sin `pistonIntake` ni `turbulentCombustion` el camino de código es el mismo).
- Prueba Desktop real (`--design-tools-1.1`): ventana con 4 pestañas,
  captura de Admisión y combustión, aplicación de lumbrera al proyecto 2T.
- Matriz de aceptación CLI (`campana_aceptacion.py`, 5 000 rpm, un punto por
  caso): 6/6 periódicos — láminas estáticas 6,52 kW, dinámicas 6,40 kW,
  pistón 4,76 kW, disco 1,77 kW (geometría de demostración no emparejada),
  Wiebe 6,52 kW (CA50 1,13°), turbulenta 6,23 kW (CA50 11,13°).
  Resultados crudos y configuraciones en `resultados/` y `configuraciones/`.
- Sin campañas de 96/192 celdas; sin reabrir la validación experimental.
