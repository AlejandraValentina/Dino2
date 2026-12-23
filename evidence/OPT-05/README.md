# Evidencia OPT-05 — índice definitivo

Campaña de referencia: `opt-05-e2e`, semilla `20261221`, hash
`7DAF3C1F2721EFCFE8DEADA6BE8EA8FBAF62919E51215CEE3CA2472A27067759`,
versión de algoritmo `opt-02-design-v2`. Solicitud de ejemplo:
`examples/design-4t-e2e.json` (sampleSize 3, budget 6, Spark 10–30 paso 1,
MeanPower 3000–5000, PeakPower 2000–6000).

Los artefactos JSON se conservan tal como los produjo la CLI; no se editaron ni
regeneraron. Este índice sustituye al placeholder temporal anterior.

## Artefactos iniciales (sin prefijo de fecha)

Referencia histórica conservada de la primera sesión de ejecución.

| Archivo | Descripción |
| --- | --- |
| `checkpoint-continuo.json` | Checkpoint de una ejecución ininterrumpida (semilla 20261221). |
| `checkpoint-pausado.json` | Checkpoint de una ejecución pausada (semilla 20261221). |
| `resultado-continuo.json` | Resultado de ejecución ininterrumpida (budget 6, frente Pareto [2,3,4]). |
| `resultado-pausado.json` | Resultado de ejecución pausada (budget parcial). |
| `resultado-reanudado.json` | Resultado tras reanudar (budget 6, frente Pareto [2,3,4]). |

## Ejecución 20261221a — continua

| Archivo | Descripción |
| --- | --- |
| `run-20261221a-checkpoint.json` | Checkpoint persistido de la corrida continua. |
| `run-20261221a-resultado-continuo.json` | Resultado ininterrumpido: `BudgetUsed` 6, `ParetoFront` [2,3,4]. |

## Ejecución 20261221b — pausada

| Archivo | Descripción |
| --- | --- |
| `run-20261221b-checkpoint.json` | Checkpoint persistido en la pausa. |
| `run-20261221b-resultado-pausado.json` | Resultado pausado: `Cancelled` true, `BudgetUsed` 2, `ParetoFront` [0]. |

## Ejecución 20261222 — pausa/reanudación y revalidación

| Archivo | Descripción |
| --- | --- |
| `run-20261222-checkpoint-continuo.json` | Checkpoint de la corrida continua. |
| `run-20261222-checkpoint-pausado.json` | Checkpoint de la corrida pausada. |
| `run-20261222-resultado-continuo.json` | Resultado ininterrumpido con revalidación: `CandidateId` 3 vs `ReferenceId` 0, veredictos `Superior` y `DiscretizationSensitive`, `BudgetUsed` 6, `ParetoFront` [2,3,4]. |
| `run-20261222-resultado-pausado.json` | Resultado pausado: `Revalidation` null y `RevalidationSkipped` = "pausado: la revalidación se reintenta al reanudar". |

## Reproducibilidad

Las corridas se generan con la CLI del proyecto (ver
`docs/autonomy/reports/OPT-05-implementation.md` para los comandos exactos y
los resultados registrados). No se añadió ningún script de verificación
adicional porque el flujo ya está cubierto por los tests enfocados de
`tests/Dino2.Tests` (selector `--design-core`) y por estos artefactos.