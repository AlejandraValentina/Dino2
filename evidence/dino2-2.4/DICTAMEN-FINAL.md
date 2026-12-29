# Dictamen científico y funcional de Dino2 2.4

## Estado de la rama

Rama `feature/dino2-2.4-gas-dynamics`, sin cambios a `main` ni push. La mejora de 2.4 es el integral exacto del término de presión/área para presión MUSCL lineal. El cambio conserva el esquema FirstOrder, el flujo y el CFL. Evidencia y derivación: `MEJORAS-SOLVER.md`, `ECUACIONES-Y-METODOS.md`, `NOZZLE-CONVERGENCE.csv`.

## Dictámenes

| Eje | Dictamen | Evidencia y límite |
|---|---|---|
| Calidad de software | Release integral PASS | Build 2.4.0.0, 0 warnings/0 errors y suites enumeradas en `REGRESION.log`; portable Stage16 PASS, exit code 0. |
| Verificación matemática | PASS en los casos reportados | Boquilla analítica 24/48/96 celdas: error MUSCL 1.1504e‑4, 3.1793e‑5, 8.3577e‑6, orden 1.89; balance ≤2.05e‑15. |
| Convergencia numérica | Parcial y condicionada | Pareto 125 cc a paso 1x/2x/4x está estable (variación máxima de potencia 0.044% entre 1x y 4x). X30 Senior 11500 rpm DTM falla al paso base aun con 300 ciclos y malla doble, pero converge con semipaso. El caso queda excluido de recomendaciones. |
| Fidelidad física | No demostrada experimentalmente | No hay campaña de validación de presión/caudal/tracer del X30 ni coeficientes Cd/combustión/pérdidas recién medidos. Modelos ideales son referencia, no predictor. |
| Rendimiento | Menos asignación, tiempo no mejor | En PerfectDisplacement las asignaciones medianas bajaron 41.29%; el tiempo local creció levemente. No se declara aceleración. |
| Diseño/optimización | Herramienta de exploración condicionada | El núcleo 1D mejorado alimenta Desktop/CLI/Pareto. Candidatos fuera de dominio, no periódicos o sin convergencia se excluyen; robustez no sustituye validación de motor. |
| Validación experimental | No realizada en este encargo | Boquilla, bancos sintéticos y curvas de referencia son verificación; no datos de motor medidos. |
| Aptitud predictiva comercial | No establecida | No hay comparación experimental independiente ni evidencia para equivalencia con paquetes comerciales. |

## EncodeFace y physical-4t-friction

La temperatura `3.322517510126129e-10 K` no se reproduce en 2.4. El stack identifica `EncodeFace` al preparar donante de cilindro/escape en `TwoStrokeSimulator.Evaluate`; no pasa por `DuctReconstruction`. La evidencia de historial y el diff heredado `36a2342` atribuyen la causa al vaciado de la zona bulk y su selección/normalización en acoplamiento 0D/1D, corregido en 2.3. No se afirma una reproducción decimal sobre el estado histórico defectuoso.

`physical-4t-friction` completó tanto en CLI fuente 2.4 como en el portable Stage16 r9 de 2.3: 69 evaluaciones/43 corridas, objetivo 1.470685742852523e‑13 y recuperación de 61999.998 Pa frente a 62000 Pa sintéticos. La regresión Release 2.4 volvió a ejecutar Core/calibración y validó checkpoints. La falla previa no es reproducible con la evidencia disponible; sin sus stdout/stderr/exit code originales no se atribuye con certeza a un controlador específico.

## X30 y dominios

17/18 casos X30 2.4 fueron periódicos. El Senior 11500 DTM permanece `NonConverged` con el paso nominal y también a 300 ciclos y doble de celdas; con semipaso alcanza periodicidad. Las diferencias de potencia entre 2.2, 2.3 y 2.4 y balances están en `COMPARACION-X30.csv`. Las conclusiones por mecanismo quedan abiertas. Fuera de dominio y estados no convergidos no se recomiendan.

## Cierre

La rama entrega una mejora concreta del solver 1D con derivación, prueba analítica cuantitativa y uso por aplicaciones existentes. Esto sustenta una mejora numérica verificada, no fidelidad predictiva. Regresión Release y Stage16 portable están aprobados, sin fallos reportados. El ZIP y su SHA-256 verificado están documentados en `PORTABLE.md`; los logs Stage16 se conservan en `PORTABLE-STAGE16/`.
