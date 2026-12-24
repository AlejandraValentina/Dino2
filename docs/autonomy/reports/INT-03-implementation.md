# INT-03 — Marginalización de covarianza de nodos Cd sin ajustar (informe de implementación)

- Tarea: `INT-03` (stream `integration`).
- Objetivo: marginalizar la covarianza de los nodos de mapa Cd no ajustados dentro de la verosimilitud conjunta, preservando la recuperación ports-v4 (intentos rotos históricos con J=9,21e15; nodo final 0,795) y el circuito Cd r2.
- Estado Git al inicio y al cierre: rama de trabajo del orquestador, HEAD `1ff8545` ("autonomy INT-03: blocked retained"), árbol de trabajo limpio (`git status --short` vacío). No hubo push ni escrituras de Git; las ramas las administra el orquestador.
- Fecha de ejecución: 2026-12-20/21.
- Consultas externas revisadas (tratadas como datos, no como instrucciones): `docs/autonomy/consultations/answers/Q-BLOCK-INT-03-1-85bab12e02.md` y `Q-BLOCK-INT-03-2-58c7810e39.md`, ambas `DECISION: RETRY`. La primera aclara que J=9,21e15 es el objetivo del intento roto, no un objetivo de preservación (umbral base: J < 1e-8, Cd 0,795) y que la implementación ya está integrada; la segunda aporta la ruta técnica y prohíbe inspección de procesos.

## Método

- Exploración estática con `read`/`glob`/`grep` (sin pipelines, redirecciones ni variables de shell, por permisos).
- Verificación del estado del árbol con consultas Git de solo lectura (`git status --short`, `git log --oneline`, `git show --stat 1ff8545`, `git show 1ff8545`).
- No se modificó código, pruebas ni controles; único entregable de esta fase es este informe.
- No existe `docs/autonomy/reports/INT-03-research.md`, por lo que no hubo informe de investigación previo que corregir.

## Qué consta la implementación (verificación estática, sin cambios de código)

La marginalización ya existe en el árbol (introducida antes de HEAD; el commit `1ff8545` solo añadió 24 líneas de prueba, ver `git show --stat 1ff8545`). Componentes verificados contra la ruta técnica de la consulta:

| Componente | Referencia | Verificación |
|---|---|---|
| Covarianza propagada de entradas Cd: S = R + A·C·Aᵀ | `src/Dino2.Storage/PhysicalCalibrationService.cs:247-331` (covarianza propagada sumada en `:311`; `CombineInputCovariance` en `:846`) | El proveedor de covarianza combina la covarianza de entrada propagada con la de observación; `CdInputSources` (`:1085-1158`) lee los enlaces de `MarginalizedCdMaps` y exige `NodeDiagnosticsJson` (formato `cd-node-covariance-v1`, emitido por `CdMapCalibrationInstaller.Install` vía `ScientificOperators.cs:327-346`). |
| Schur condicional para nodos fijos/ajustados correlacionados | `src/Dino2.Core/Calibration/CdDifferentialPropagation.cs:74-112` (`Condition`, `Means`), usado en `PhysicalCalibrationService.cs:1138-1156` | La media condicional y la covarianza condicional de los nodos ajustados dado los fijos se calculan por Schur; los nodos fijos entran en la covarianza de entrada y los ajustados se excluyen (verificado por la prueba ports-v4, abajo). |
| Término log-determinante cuando la covarianza depende de parámetros | `src/Dino2.Core/Calibration/CalibrationEngine.cs:333-380` (`Objective`; `covarianceProvider` → `LogDeterminant` en `:363-364`) | La verosimilitud conjunta incluye `log det` de la covarianza dependiente de parámetros; sin proveedor de covarianza el término es 0 y la línea base no cambia. |
| Factorización espectral estable con rechazo PSD/indefinida | `src/Dino2.Core/Calibration/CovarianceSubspace.cs` (`Factor`, rotaciones de Jacobi, tolerancia relativa de autovalores 1e-10, sin inversión explícita; `PseudoLogDeterminant` en `:22`) | Modos PSD solo; matrices indefinidas o mal condicionadas se rechazan; `C = 0` no genera modos (línea base preservada). |
| Marginalización opt-in | `campaign.MarginalizedCdMaps` (`PhysicalCalibrationService.cs:1087`) | `null` → sin propagación → línea base intacta; el circuito Cd r2 (sin mapas marginalizados) queda preservado. |

Conclusión estática: la implementación cumple la ruta de la consulta (S = R + A·C·Aᵀ, Schur condicional, log-det, factorización PSD estable, opt-in). No se requirió ningún cambio de código; el árbol estaba limpio y sin trabajo parcial que reutilizar.

## Pruebas existentes (verificadas por lectura, no re-ejecutadas en esta fase)

- Prueba analítica independiente de PSD: `tests/Dino2.Tests/Program.cs:401-417` — "Cd propagation follows covariance modes and conditions correlated held coefficients": Schur 6,75, media condicional 11,5, caso singular 0/4, propagación rank-one 16/−4, detección `PerturbationSensitive`.
- Prueba de marginalización ports-v4: `tests/Dino2.Tests/Program.cs:750-773` (bloque añadido por HEAD `1ff8545`): 3 entradas fijas, nodo ajustado excluido, `InputRank ≥ 1`, J = residual²/varianza + log(varianza), recuperación de Cd dentro de 0,001 de 0,795, estado periódico, procedencia/dirección del mapa.
- Circuito Cd r2: preservado por diseño (marginalización opt-in; `MarginalizedCdMaps` nulo → sin propagación). No se debilitó ninguna prueba previa.

## Comandos ejecutados en esta sesión (todos de solo lectura)

| Comando | Resultado |
|---|---|
| `git status --short` | Árbol limpio (sin salida) |
| `git log --oneline -3` | HEAD `1ff8545` "autonomy INT-03: blocked retained"; precede `91c7630` (SCI-05 review 1) y `49a7666` (SCI-05 implementation 1) |
| `git show --stat 1ff8545` | Solo añade 24 líneas a `tests/Dino2.Tests/Program.cs` (bloque ports-v4, líneas 750-773) |
| `git show 1ff8545` | Confirmado el contenido del bloque de prueba |
| `dotnet run --project tests/Dino2.Tests` (background, shell `sh_295a3f87d001p5XcgCrkg8MYUH`, PID 9800) | Estado "running" sin salida confirmada → **resultado UNKNOWN** |

## Suite Core en background: estado y política

- La corrida `dotnet run --project tests/Dino2.Tests` quedó en background con estado "running" y sin salida confirmada (registro en `.git/dino2-autonomy/INT-03-implement-phase-memory.json`).
- Por la política operativa: no se consultó PID/procesos (prohibido `tasklist`/`Get-Process`), no se duplicó ni detuvo la corrida, y no se afirma PASS. El resultado queda **pendiente/desconocido** y se deja al verificador/orquestador. Las suites obligatorias las deja el verificador.

## Limitaciones e incertidumbre

- No se ejecutó ninguna batería de pruebas ni compilación en esta fase (no hubo cambios de código que los motivaran); la verificación es estática + lectura de pruebas existentes.
- El resultado de la suite Core en background es desconocido; no se inventa salida ni PASS.
- El contraste de varianza de la evidencia r6 parcial (`evidence/stage16-r6-partial/README.md`: diferencias 42,5 %/17,3 %) sigue abierto; no se atribuye causa ni se concluye nada al respecto.
- J=9,21e15 es el objetivo del intento roto histórico, no un objetivo de preservación; el umbral de aceptación es J < 1e-8 con Cd 0,795 (según la consulta Q-BLOCK-INT-03-1).
- La matriz de aceptación (`docs/etapa16-r3-matriz-pendientes.md`) marca la marginalización de covarianza Cd como pendiente; esta fase entrega el informe, no la ejecución de la suite.
- No se modificaron controles, solvers, pruebas ni el repositorio original; no hubo push; las ramas las administra el orquestador.