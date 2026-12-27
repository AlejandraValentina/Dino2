# Informe ejecutivo · auditoría científica Dino2 1.8

## Alcance y base

Auditoría independiente sobre `feature/dino2-1.8-scientific-validation`, base `1fe6d61803b06653c4a937cf3b106ddf24504f6a`. Se reprodujo el CLI desde fuente y se revisaron modelos 2T/4T, intercambio térmico/gaseoso, solver, calibración, sensibilidad, multicilindro, sobrealimentación, optimizer, Wizard, persistencia, pruebas y antecedentes del portable 1.7.1. No se modificó `main` ni se hizo push.

## Hallazgos ejecutivos

- La línea base coincide con evidencia anterior: TCC-III RMSE 0,248547 bar; X30 Senior 7,061822 kW; X30 Junior 7,021757 kW en 15 puntos dentro del dominio. Cuatro puntos Junior quedan explícitamente fuera de dominio.
- TCC mantiene +1,094705 bar de error de pico y sesgo en compresión/expansión. Refinamiento de esa prueba cambia presión a lo sumo 0,0006123 bar; el error físico no queda explicado por la discretización ensayada.
- La evidencia TCC no ata inequívocamente curva y sesión; X30 es curva digitalizada ya vista durante desarrollo. Ninguna constituye validación predictiva independiente.
- Compresión térmica, valvetrain/Cd, contornos, short-circuit/trapping, escape resonante y fricción muestran sensibilidad, pero la evidencia disponible no identifica una causa única ni justifica cambios de ecuación.
- El código implementa modelos 0D/1D amplios, balances instrumentados y estados explícitos de dominio/convergencia. Esto prueba capacidades del modelo, no una exactitud externa universal.
- Suite focalizada 4T: 25/25 PASS. Estudios: 7/7 PASS. Núcleo de diseño: 38/38 PASS. Turbo centrífugo mapeado L4: tres puntos convergentes, dentro de dominio y con balances cerrados; mapas sintéticos, no experimento. La campaña sintética 0D/ports-v4 terminó 1/1 con exit 0 en 26:17; el marginal ports-v4 tomó 22:46. La latencia se explica por evaluaciones físicas de propagación y trabajo posterior sin callbacks, no por deadlock observado. El objetivo HighTorqueLimitedLowLoss pasó la prueba del CLI con tres filas factibles; la base fue el mejor resultado y se omitió la comparación A/B.
- Esta rama repitió Wizard 21/21, suites de rutas/checkpoints y la regresión integral con exit 0. Hard links/junctions/leases pasan; symlinks siguen pendientes por disponibilidad del host. El portable 1.8 con SHA y smokes reales también quedó verificado.

## Preparación comercial

El producto tiene amplitud de ingeniería y evidencia de verificación, pero todavía no está preparado para venderse como simulador predictivo de motores reales ni como sustituto de GT-POWER/AVL CRUISE M. Falta una campaña experimental de motor completa, trazable, compatible, con incertidumbre y holdout. Se recomienda separar presentación comercial de ingeniería exploratoria de cualquier claim de precisión, diseño seguro, certificación o equivalencia.

## Severidad

### P0

Ninguno identificado en el alcance científico de este checkout.

### P1

1. **Validación predictiva no establecida.** Sin holdout experimental compatible para 2T y 4T, no se puede cuantificar error de producto ni prometer precisión comercial. Evidencia: `BASE-EXPERIMENTAL.md`, `VALIDACION-2T.md`, `VALIDACION-4T.md`.

### P2

1. **Costo de W12/L4 turbo.** Medición fresca: W12 1,115 GB asignados acumulados, 67,3 MB de working set; L4 biturbo 1,372 GB asignados, 81,0 MB de working set. Falta una alternativa optimizada y comparación A/B antes de cambiar el solver.
2. **Campaña de calibración sintética costosa.** Reproducida con código 0 en 26:17; el marginal ports-v4 tarda 22:46 y varios minutos finales no emiten callbacks. La latencia reproducible limita la velocidad de iteración; no prueba fallo de convergencia ni validación experimental. Evidencia: `CALIBRACION-ETAPAS.csv`.
3. **T09 2T no periódico en malla intermedia.** Hallazgo previo conservado; no se interpola una banda ni se anuncia convergencia espacial.

### P3

1. **Cobertura visual manual** de UI/DPI/accesibilidad en esta ejecución no sustituida por smoke automatizado.
2. **Symlinks Windows** no cubiertos en este host; el expediente base pasó hard links/junctions y no declara PASS de symlink.

## Matriz de verificación

| Función | Estado actual de auditoría | Evidencia/límite |
|---|---|---|
| 4T 0D, gas/energía, Wiebe, paredes, fricción | Verificado numéricamente | 25/25 pruebas; TCC comparado, no holdout independiente |
| 2T, zonas/barrido, ductos, species/energy | Evidencia de implementación/verificación amplia | X30 diagnóstico heredado; Greeves requiere reconstrucción; 4 Junior fuera de dominio |
| Solvers, conservación, periodicidad, refinamiento | Parcial por casos | Balances y benchmarks internos; T09 intermedio no periódico |
| Multicilindro y turbo | Topologías hasta W16, W12 turbo agrupado y L4 turbo mapeado convergieron en pruebas sintéticas | W12: 64 ciclos, periodicidad 7,31e-6; 1,115 GB de asignaciones/67,3 MB peak working set |
| Diseño/optimización | 38/38 core, 7/7 studies y CLI HighTorqueLimitedLowLoss PASS | `OPTIMIZACION.md`; base quedó Pareto; revalidación A/B omitida de forma explícita |
| Wizard/persistencia | 21/21 Wizard y 126/126 grupos Dino2.Tests PASS | hard links/junctions/leases PASS; symlinks no disponibles en este host |
| UI Desktop | 51/51 4T, smoke Desktop, generalizado V12/W12/V16/W16 y sobrealimentación PASS | cobertura manual de DPI/accesibilidad pendiente |
| Rendimiento | W12/L4 biturbo y campaña Cd perfilados en 1.8 | cifras de solver sintético; no equivalen a rendimiento comercial ni comparación de hardware |
| Portable 1.8 | Verificado y smoke real PASS | `PORTABLE.md`; 519 archivos, 518 manifiesto, SHA-256 verificado y smokes MUSCL 5/5 + Pseudoaire 11/11 |
| Validación experimental integral | No aprobada | Datos compatibles/holdout faltantes |

## Dictamen tras regresión integral

**Rechazado para uso comercial predictivo** hasta cerrar validación experimental independiente. Build, regresión integral y portable 1.8 con smokes reales terminaron satisfactoriamente. CLI.2T emitió cinco advertencias históricas esperadas en stderr y devolvió código 0. La validación independiente 2T/4T sigue pendiente por ausencia de datos compatibles, sesiones identificadas y holdouts.
