# Etapa 16 · Estado de entrega técnica

**Fecha:** 2026-12-01  
**Rama:** `stage16/calibration`  
**Base de identidad:** `bf677ef0efa7911aa4eaf4755d24c4a7cff0f130`, coincidente con la copia congelada declarada en el expediente de investigación.

## Dictamen

La infraestructura implementada permite campañas de recuperación sintética con cuatro solvers, contratos físicos explícitos, registros de fallo y condición, caché de evaluaciones, presupuesto dividido entre inicializaciones, covarianza experimental fija, residuos blanqueados, Jacobiano escalado y diagnóstico SVD. Desktop y CLI pueden abrir/ejecutar campañas físicas; Desktop permite cancelación y conserva checkpoints. Los resultados sintéticos no son calibración experimental.

**La misión científica integral no está cerrada ni se declara el calibrador listo para aceptación experimental definitiva.** El expediente no contiene series experimentales crudas admisibles de un motor seleccionado, banco identificado, incertidumbre metrológica completa ni reserva independiente. A0, A1, A4 y A5 siguen abiertas; A2 y A3 son parciales, según la matriz de [calibración](etapa16-calibracion.md#puertas-a0a5). No es posible reproducir estimaciones experimentales sin esos datos y sin operadores compatibles.

## Verificación ejecutada

- `dotnet build Dino2.slnx -c Release -m:1`: éxito, cero advertencias y cero errores.
- `scripts/verify-stage16.ps1`: `STAGE16_REGRESSION=PASS`; incluye regresión matemática, suites de 2T/4T/reactiva/multicilíndrico y Desktop, campañas sintéticas y la regresión certificada Stage 15.
- Banco de calibración: 17/17 grupos; incluye covarianza correlacionada, rechazo de plano, presión de transfer no disponible, conservación de ejecuciones paralelas exitosas, calor de pared de red y rechazo de checkpoint con incertidumbre cambiada.
- Recuperación 4T sintética independiente: fricción estimada 61 999,998 Pa, objetivo 1,47069e-13 y 69 evaluaciones. Evidencia de software sintética, no medición de motor.
- Auditorías archivadas reproducidas antes/después para presión de transfer, calor de pared y plano físico: [registros](../evidence/stage16-observation-audits/README.md).
- Desktop compilado: suite de ventana/calibración, cancelación/checkpoint, estudios y auditoría completa pasaron.
- Portable extraído en carpeta nueva: 692 entradas SHA-256 verificadas; CLI autocontenido completó el banco sintético de 10 casos y generó/ajustó una campaña 4T sintética con objetivo coincidente.
- La auditoría de UI sobre el Desktop extraído abrió la app (inicio medido 1 165 ms), pero el script `audit-desktop.ps1` agotó su espera de “Curva 4T”. La suite Desktop en el árbol de build sí pasó; esta discrepancia de auditoría portable queda registrada como límite de verificación del paquete.

## Bloques pendientes de implementación o aceptación

- No se completó calibración de mapas Cd, cobertura direccional ni incertidumbre de nodos. No se propagó incertidumbre geométrica.
- Bindings/observadores de láminas, térmica, acústica, barrido, fricción y combustión siguen parciales; en particular, no hay operador experimental de impedancia acústica ni presión por ciclo con contrato trazable.
- La covarianza implementada es fija y SPD. Faltan log-determinante/proyección de covarianza dependiente del estado, perfiles de verosimilitud con reoptimización y análisis de modos competidores en campañas físicas.
- Refinamientos por observable/condición y separación integral de incertidumbre numérica frente a experimental siguen incompletos.
- El checkpoint reanuda aproximadamente desde el mejor vector; no reproduce una continuación exacta del algoritmo.
- Los bancos auxiliares del expediente no se han admitido como mediciones de motor ni usado para atribuir estimaciones experimentales.

No se ajustaron parámetros físicos para ocultar errores de observación y no se ampliaron guardias certificadas de Stage 15. No se modificó el expediente independiente, no se inició Stage 17 y no se realizó push ni merge.

## Artefactos

- Portable: `artifacts/Dino2-win-x64.zip`
- SHA-256 ZIP: `061FFD70B9969C25D560DE82CFA0115D80ED5800BCD972D9760CEB07C3336975`
- SHA-256 del manifiesto interno: `289647DE96ACC829C7E3B616911AD31EEB2632CE3EC622F78F717A0951A4B864`
- Regresión integral: `artifacts/stage16-regression-final.log`
- Manifiesto por archivo del portable: `artifacts/win-x64/SHA256SUMS.txt`
- Diseños, campañas y truths reproducibles: `examples/physical-*-{design,campaign,truth}.json`

La revisión de entrega debe completar los bloques pendientes y mantener la barrera experimental: ninguna recuperación sintética convierte un motor en calibrado.
