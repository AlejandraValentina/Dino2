# Dictamen final - Dino2 1.8

## Resultado

**RECHAZADO para uso comercial predictivo de motores reales.** La calidad de ingeniería y la verificación numérica son amplias, pero no hay un holdout experimental compatible y trazable para 2T ni 4T que permita establecer la precisión predictiva. Esta decisión no afirma que el software no compile o no funcione: el build, la regresión automatizada y los smokes ejecutados terminaron con exit code 0.

Rama: `feature/dino2-1.8-scientific-validation`. La línea base científica reproducida es `1fe6d61803b06653c4a937cf3b106ddf24504f6a`. El cierre de versión cambió metadatos a 1.8.0 en un commit separado. No se modificó `main` ni se hizo push.

## Clasificación

| Dimensión | Dictamen | Alcance comprobado |
|---|---|---|
| Calidad técnica | Aprobada con reservas | Build Release 0/0; verificación integral exit 0; UI, persistencia, exportación y portable 1.8 todavía por cerrar en este dictamen. |
| Corrección física | Parcial y condicionada al dominio | Balances y cierres pasan casos analíticos/sintéticos; las formulaciones 0D/1D, cierres y correlaciones no sustituyen CFD ni identificación por motor. |
| Verificación numérica | Aprobada para los casos ensayados | 126/126 grupos Dino2.Tests, 25/25 FourStroke, 24/24 Reactive, 7/7 Studies; familias 2T, multicilindro, turbo y Desktop completaron. No equivale a validación experimental. |
| Validación experimental 2T | No aprobada | X30 Senior RMSE 7,061822 kW; Junior 7,021757 kW en 15 puntos dentro de dominio y 4 puntos fuera. Curvas digitalizadas ya participaron en desarrollo; faltan sesión de banco, incertidumbre y holdout. |
| Validación experimental 4T | No aprobada | TCC-III RMSE 0,248547 bar con error de pico +1,094705 bar. Identidad de sesión y condiciones de contorno no están enlazadas de forma suficiente; no es un holdout predictivo. |
| Capacidad predictiva en dominio probado | No establecida | Se comprobaron convergencia/repetibilidad interna y sensibilidad numérica, no exactitud contra ensayos independientes de los motores y configuraciones objetivo. |
| Preparación comercial | Rechazada para predicción de rendimiento real | No reclamar exactitud comercial, equivalencia GT-POWER/AVL, idoneidad de seguridad ni certificación. Puede presentarse como herramienta de ingeniería exploratoria en sus dominios declarados. |

## Severidad

### P0

Ningún defecto P0 de seguridad del software fue demostrado en este alcance.

### P1

1. **Validación predictiva independiente ausente.** TCC no tiene trazabilidad completa de sesión/contornos y X30 reutiliza datos digitalizados de desarrollo. Faltan holdouts compatibles 2T/4T con condiciones, incertidumbre, calibración congelada y datos crudos verificables. Bloquea claims predictivos comerciales.

### P2

1. **Coste del solver multicilíndrico turbo.** W12 agrupado fresco: 24,837 s, 1 115 299 424 bytes asignados acumulados y 67 256 320 bytes peak working set. L4 biturbo: 31,074 s, 1 371 523 296 bytes asignados y 80 990 208 bytes working set. No se midió una alternativa optimizada; no inferir que las asignaciones sean RAM residente.
2. **Propagación marginal ports-v4 lenta.** La campaña sintética completa pasó, pero tardó 26:17; solo el marginal ports-v4 tomó 22:46. Un tramo posterior a los callbacks no reporta progreso. No es deadlock observado; la ejecución usa CPU y termina con asserts PASS.
3. **T09 en malla intermedia no periódico**, conservado como límite documentado. No interpolar ni publicar ese punto como estable.

### P3

1. **Symlinks Windows no probados** por disponibilidad/permisos del host. Hard links, junctions y leases concurrentes sí pasaron; no se declara cobertura symlink.
2. **Revisión humana de UX** en escalado DPI, accesibilidad y uso manual no sustituida por automatización WPF.

## Archivos y líneas relevantes

Cambios efectuados:

- `Directory.Build.props:3`: versión del producto a 1.8.0.
- `tests/Dino2.Tests/Program.cs:733-851`: telemetría de preparación, truth, fit y propagación marginal del test Cd; no se cambiaron límites ni assertions.
- `tests/Dino2.Studies.Tests/Program.cs:74-84`: checks del score de torque alto, pérdida excedida y pérdida permitida en el límite.
- Evidencia bajo `evidence/dino2-1.8/`: resultados reproducidos, gráfico/métricas, calibración, benchmark, regresión y dictamen.

Rutas revisadas para la incidencia y costo:

- `src/Dino2.Cli/Program.cs:13-15,399-402`: advertencias del contorno 2T se escriben a stderr antes de resolver la simulación.
- `scripts/verify.ps1:131-133`: el verificador invoca CLI.2T y luego inspecciona `$LASTEXITCODE`; esta versión completa con stderr separado y exit 0.
- `src/Dino2.Storage/PhysicalCalibrationService.cs:260-310` y `src/Dino2.Core/Calibration/CdDifferentialPropagation.cs:9-42`: propagación central por modos/covarianza que explica las reevaluaciones físicas prolongadas.

No se modificaron ecuaciones físicas: el diagnóstico no identifica con datos independientes una causa única que justifique cambiar el solver o calibrar contra los mismos puntos usados para desarrollar.

## Matriz de funciones

| Área | Estado | Evidencia / pendiente |
|---|---|---|
| 2T 0D/1D, barrido, transferencias, reed, combustión y térmica | Verificado numéricamente por casos | Suites 2T y reactive; balance y estados de dominio explícitos. X30 aún no validado independientemente. |
| 4T, combustión zonal/entrainment, química, calor y fricción | Verificado numéricamente por casos | FourStroke 25/25 y Reactive 24/24; TCC comparativo, sin holdout. Combustión fuera de correlación queda rechazada explícitamente. |
| Solver, conservación y refinamiento | Parcial, con casos robustos | RK4, mallas, paso temporal, periodicidad y balances probados; T09 intermedio pendiente. |
| Multicilindro y turbo | Integración verificada con mapas sintéticos | Generalizado hasta W16; redes compartidas, W12 turbo, balances y sensibilidad L4/V8. Mapas sintéticos no validan turbocompresores reales. |
| Calibración/incertidumbre/optimización | Implementación e integración verificadas | Campaña sintética Cd exit 0; objective HighTorqueLimitedLowLoss clasifica banda alta y pérdida permitida exacta. Sin calibración de motor con experimento independiente. |
| Wizard, rutas, checkpoint y persistencia | Verificado automatizadamente | Wizard 21/21; 126/126; hard link/junction/leases PASS. Symlink pendiente por host. |
| Desktop y UX | Flujo automatizado verificado | 51/51 4T, 11/11 estudios, turbo/supercharging, multicilindro, guardado/reapertura/exportación. Cobertura manual accesible/DPI pendiente. |
| Portable 1.8 | Pendiente de cierre | La verificación histórica de portable 1.7.1 no acredita el nuevo artefacto. Publicar, verificar manifiesto/hash, extraer limpio y ejecutar smoke antes de distribuir. |
| Comparación comercial | Alcance funcional documentado | Sin benchmark común con GT-POWER/AVL CRUISE M; no se afirma equivalencia de precisión. |

## Reproducción y stderr histórico

La regresión completa se ejecutó con `scripts/verify.ps1`: 29 etapas registradas, build sin warnings/errors, todas las suites indicadas PASS y exit code 0. `Dino2.Tests` tomó 1633,69 s; el resto de tiempos consta en `REGRESION.log`. `CLI.2T` tomó 9,29 s y escribió cinco avisos intencionales de configuración histórica/no predictiva a stderr.

La evidencia MSI local 1.7 (`artifacts/dino2-1.7-manual-b84d9df7/verify-full.log` y `progress.log`) termina después de `CLI.4T`, registra `FAILED` ante el primer aviso CLI.2T y no tiene exit code nativo ni marcador CLI.2T. En esta rama, el mismo comando aislado devolvió exit 0 con los avisos intactos; el controlador PowerShell 5.1 con `$ErrorActionPreference = 'Stop'` también devolvió 0, y `scripts/verify.ps1` completo pasó. Se confirma la clasificación prematura por el controlador MSI histórico, no un fallo del CLI. No se silenció la advertencia ni se cambió el contorno.

## Trabajo prioritario

1. Conseguir conjuntos independientes 2T y 4T con trazas crudas, geometría, condiciones de borde sincronizadas, incertidumbre y derechos/licencia; declarar particiones de ajuste y holdout antes de calibrar.
2. Congelar/calibrar parámetros solo en la partición de entrenamiento; reportar CA10/50/90, IMEP/BMEP, presión pico, potencia, BSFC, errores por régimen, balances e intervalos predictivos en holdout.
3. Profilar y reducir asignaciones del turbo/multicilindro en una rama separada, con mismos datos/runtime y A/B de física, periodicidad y balances.
4. Dar progreso/cancelación explícita a la propagación marginal larga sin alterar modos, pasos diferenciales ni presupuesto estadístico.
5. Cerrar portable 1.8: publicar con árbol limpio, verificar SHA-256/manifest/RELEASE contra commit, extraer y auditar todos los archivos, correr el smoke sobre el exe extraído.
6. Probar la UI manualmente en escalas/DPI y con tecnologías de accesibilidad; probar symlinks en un host que los permita.

Referencias y procedimientos: `INVESTIGACION-CIENTIFICA.md`, `REFERENCIAS.md`, `BASE-EXPERIMENTAL.md`, `MODELOS-FISICOS.md`, `VALIDACION-2T.md`, `VALIDACION-4T.md`, `CALIBRACION.md`, `INCERTIDUMBRE.md`, `BENCHMARK.md`, `COMPARACION-COMERCIAL.md`, `LIMITACIONES.md` y `REGRESION.log`.
