# Dictamen final — Dino2 1.9

## Veredicto

**Rechazado como entrega de precisión predictiva o como simulador comercial validado.** El software 1.9.0 compila, pasa la regresión integrada y tiene portable Windows x64 íntegro; esos resultados justifican un **aprobado con reservas de software**, pero no cumplen el objetivo científico de demostrar una reducción predictiva del error. No hay holdout experimental compatible, los errores heredados de TCC/X30 no bajan y no se implementó una corrección identificable para el modelo 2T.

## Hallazgos clasificados

| Prioridad | Hallazgo | Evidencia / ubicación | Consecuencia |
|---|---|---|---|
| P0 | Ningún P0 confirmado. | Regresión final exit 0; integridad portable PASS. | No se detectó bloqueo crítico de compilación, integridad o ejecución automatizada en Windows x64. |
| P1 | Falta validación experimental independiente y reservada para predicción de motor fired. | [`VALIDACION-EXPERIMENTAL.md`](VALIDACION-EXPERIMENTAL.md), [`MATRIZ-VERIFICACION.md`](MATRIZ-VERIFICACION.md). | No se puede sostener precisión predictiva ni uso comercial de diseño sin contraste con un banco compatible. |
| P1 | No se alcanzó el objetivo de mejora cuantitativa X30 (>50 % de RMSE o <2 kW). El solver 2T quedó sin cambio físico justificado. | [`COMPARACION-1.8-VS-1.9.md`](COMPARACION-1.8-VS-1.9.md), [`MEJORAS-2T.md`](MEJORAS-2T.md); Senior 7,0618 kW, Junior 7,0218 kW en 15 puntos. | La brecha de potencia y la causalidad del error siguen sin resolverse; cuatro puntos Junior siguen fuera de dominio. |
| P2 | 4T pseudoaire usa el combustible corregido como fuente de calor, pero no incorpora masa/especies de combustible al estado de gas. | [`FourStrokeSimulator.cs`](../../src/Dino2.Core/FourStroke/FourStrokeSimulator.cs#L96), [`LIMITACIONES.md`](LIMITACIONES.md). | El cierre AFR del trazador fresco pasa; no debe describirse como conservación completa de combustible/especies. |
| P2 | La campaña de calibración/sensibilidad automatizada es lenta. | [`REGRESION.log`](REGRESION.log): Dino2.Tests 1624,96 s; marginal ports-v4 con callbacks a 4:12, 8:26 y 12:46. | Aumenta el coste de desarrollo y de análisis; el callback espaciado complica observar progreso. No afecta la corrección del resultado PASS. |
| P2 | La comparación TCC/X30 no permite separar masa atrapada, ondas, combustión, fricción y transferencia térmica. | [`DIAGNOSTICO-FISICO.md`](DIAGNOSTICO-FISICO.md). | No se deben ajustar cierres correlacionados a una única curva publicada. |
| P3 | CLI.2T escribe una advertencia de contorno histórico no especificado a stderr. | [`REGRESION.stderr.log`](REGRESION.stderr.log), [`REGRESION.log`](REGRESION.log). Aislado: exit 0, CSV generados. | La ruta PowerShell lo presenta como `NativeCommandError` por stderr, aunque el exit code sigue siendo 0. El caso está marcado `LEGACY / NO PREDICTIVO`; conservar la advertencia es correcto. |

## Cambios entregados

- Corregido `m_fuel = m_air / AFR` en [`FourStrokeSimulator.cs`](../../src/Dino2.Core/FourStroke/FourStrokeSimulator.cs#L96). Antes se calculaba `m_air/(AFR+1)`, incorrecto porque el valor es masa de aire fresco y no masa total de mezcla.
- Añadida la prueba focalizada `--fuel-mass-balance` en [`Program.cs`](../../tests/Dino2.FourStroke.Tests/Program.cs#L5). La suite 4T terminó 25/25.
- Regenerados el fixture sintético F-69 y su truth bajo el solver corregido; el smoke integrado volvió a obtener 69 evaluaciones, 43 corridas y residuo 1,9175e-5 W. Ver [`physical-4t-friction-campaign.json`](../../examples/physical-4t-friction-campaign.json#L30) y [`physical-4t-friction-truth.json`](../../examples/physical-4t-friction-truth.json#L13).
- Publicado localmente el portable 1.9.0 con manifiesto e integridad verificados y dos pruebas de ejecución del EXE extraído.

La corrección 4T elevó el combustible calculado 6,37 % frente a la fórmula anterior a AFR 14,7 y cambió el ejemplo 3000 rpm. Ese cambio es una corrección de consistencia de masa, no ajuste a medición. TCC es motored y X30 2T; sus vectores permanecen idénticos entre 1.8 y 1.9 (TCC N=1440; X30 Senior 19 y Junior 15 in-domain).

## Distinción de validación

**Verificación numérica aprobada:** casos automatizados muestran convergencia periódica, balances, sensibilidad a refinamiento y comportamiento de UI/persistencia dentro de los contratos probados.

**Validación experimental independiente pendiente:** TCC y X30 son datos heredados del desarrollo y no holdout; TCC no cubre combustión y X30 no incluye los canales para aislar trapping y pérdidas. Las campañas sintéticas solo comprueban el software de calibración. La evidencia no respalda declarar exactitud, reducción de error o equivalencia con AVL BOOST/GT-POWER.

## Preparación comercial

El ejecutable portable es instalable y verificable en Windows x64. Comercialmente, Dino2 1.9 puede presentarse como herramienta de **estudios preliminares condicionados a dominio y entradas declaradas**, pero no como predictor validado ni como sustituto de simuladores comerciales o ensayo. No se recomienda vender garantías de potencia, presión o eficiencia con la evidencia actual.

## Plan priorizado

1. **P1 — Conseguir un conjunto fired independiente y reservado** para una familia 4T declarada: presión angular, geometría/alzada, condiciones de admisión/escape, caudal de aire/combustible, incertidumbres, pérdidas y repetición. Publicar protocolo y criterios antes de abrir el holdout.
2. **P1 — Medir una campaña 2T compatible** con presión sincronizada en cilindro/ductos, entrega y trapping de masa fresca o composición, topología completa de escape y pérdidas. Verificar el dominio del Junior antes de ampliar correlaciones.
3. **P1 — Reportar incertidumbre predictiva** y residuales por régimen/canal con datos reservados; no recalibrar sobre el mismo holdout.
4. **P2 — Completar masa de combustible/especies en 4T fired** si el modelo pretende cerrar balances de mezcla, no solo AFR de combustible para calor.
5. **P2 — Reducir el coste de calibración con profiling y benchmarks** sin reducir silenciosamente las tolerancias, perturbaciones ni pruebas. Mejorar progreso/ETA y reanudación verificable.
6. **P2 — Caracterizar transferencia, Cd, ondas y fricción** con canales que separen sus contribuciones y rangos geométricos/operativos.
7. **P3 — Mantener avisos de legacy/no predictivo** visibles y asegurar que wrappers guardan stdout, stderr y exit code por separado.

## Commit y artefactos

Rama local: `feature/dino2-1.9-physics-accuracy`. No se modificó `main` ni se hizo push. Portable: commit `9e817f64482cef33079b87f9a3ca61b3ab22053a`, SHA-256 `857D5C31D37FEEAECE1C15CAEA512221065FF6EB7EE5F9E9CA265E772F8BA29C`. Evidencia de regresión, cobertura, comparación y límites se indexa en [`REGRESION.log`](REGRESION.log), [`MATRIZ-VERIFICACION.md`](MATRIZ-VERIFICACION.md), [`COMPARACION-1.8-VS-1.9.md`](COMPARACION-1.8-VS-1.9.md) y [`LIMITACIONES.md`](LIMITACIONES.md).
