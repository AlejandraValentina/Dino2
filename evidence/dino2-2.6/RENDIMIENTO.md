# Rendimiento

Build Release incremental: 11.60 s, 0 advertencias/errores. Aceptación Desktop turbo completa: 136.00 s; incluye interacción, solver, exportación/reapertura y capturas; L4, V8, W12 y 2T. No es tiempo puro de solver.

`Dino2.Tests` integral: 2159.23 s. Calibración marginal 0D/ports-v4 focal: 34 min 24 s, 3 evaluaciones; ports-v4 marginal 29 min 28 s. Mediciones en esta máquina y fixture sintético. En código la derivada requiere diferencias centrales a dos escalas por cada modo activo de covarianza y cada predicción pasa por el solver periódico. No se redujeron perturbaciones, escalas ni modos. Se necesita investigar memoización por configuración y demostrar equivalencia en observables/covarianza para optimizarlo.

Suite de motor 4T registró barrido de 11 RPM: mediana 556.1 ms, 13.73 MB asignados, 1,307,988 evaluaciones RHS (benchmark Release registrado en el proceso `Dino2.FourStroke.Tests`). No hay perfil before/after ni evaluación equivalente entre workers.
