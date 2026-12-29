# Acoplamiento 0D/1D

## Hallazgo y estado

El stack recibido para `EncodeFace` con `3.322517510126129e-10 K` termina en `TwoStrokeSimulator.Evaluate` al codificar el donante cilindro/escape. No pasa por `DuctReconstruction`. La transición de agotamiento de zona y normalización por masa bulk nula ya se corrigió en el cambio heredado `36a2342` (Dino2 2.3), que es ancestro de 2.4. La revisión de ese diff y los ensayos focales apuntan a transición zonal dentro del acoplamiento 0D/1D; el decimal exacto no se reproduce en el HEAD 2.4.

La verificación focal de cierres en 2T conserva masa, energía y trazador a residuales de orden 1e-18 kg y 1e-12 J. Esto verifica el camino zonal probado, no todos los estados de fronteras del solver 1D. La evidencia y comandos están en `DIAGNOSTICO-SOLVER-1D.md` y `evidence/dino2-2.3/VALIDACION-MATEMATICA.md`.

## Cambio 2.4

La mejora nueva es el integral coherente del término geométrico de momento para presión MUSCL lineal. Se emplea el volumen real de celda; no modifica caudales de interfaz, ni añade fuentes o corrige balances mediante recortes. La comparación de convergencia isentrópica se registra en `NOZZLE-CONVERGENCE.csv`.

## Límites

No se ha demostrado una nueva ley de transferencia de entalpía ni una generalización de transición zonal respecto a 2.3. No se declara validación experimental 0D/1D. La campaña de alta resolución temporal del caso Senior X30 11500 rpm indica sensibilidad del ciclo, documentada en `PERIODICIDAD.md`.
