# Calibración y trazabilidad

Use calibración solo con observaciones y sus incertidumbres/procedencia. Cree el diseño/JSON de campaña, declare solver y bindings, revise coberturas, límites y matriz de covarianza; después inspeccione la campaña antes de ejecutar. Para CSV, revise encabezados/unidades y que sensores/condiciones correspondan a la campaña.

Guarde checkpoints, registre seed/presupuesto y use reanudación compatible. La continuación exacta necesita el mismo runtime y contrato. Exporte el resultado, residuales, estado de solver y presupuesto. Las diferencias del ajuste no certifican parámetros identificables si los observables/experimentos no los restringen.

Las campañas `synthetic` verifican el algoritmo y su integración, no calibran un motor real. No convertir datos de entrenamiento/desarrollo en validación independiente.
