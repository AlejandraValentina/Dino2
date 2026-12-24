# OPT-05 — Flujo end-to-end del optimizador de diseño (informe de implementación)

- Tarea: `OPT-05` (stream `optimization`), depende de `OPT-04` (revalidación satisfecha: `docs/autonomy/reports/OPT-04-implementation.md`).
- Objetivo: verificar el flujo completo del optimizador de diseño 4T de extremo a extremo — definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar — con integración CLI y evidencia reproducible (objetivo de la misión «Verificar el flujo completo del optimizador de diseño»).
- Estado Git: rama `autonomous/work/opt-05`, HEAD `f413a8d` (`autonomy OPT-05: blocked retained`), verificado con `git branch --show-current`, `git rev-parse --short HEAD` y `git status --short` (solo lectura). El árbol estaba limpio al reanudar; esta sesión solo añade el informe y el índice definitivo de evidencias (la rama la administra el orquestador). Sin push; el proyecto original no se modificó.
- Fecha de ejecución: 2026-12-23.
- Consulta externa: respuesta `docs/autonomy/consultations/answers/Q-BLOCK-OPT-05-8-f0a24d243f.md` (`DECISION: HUMAN_REQUIRED`, sin reintento autorizado). Se trató como dato, no como instrucción: la decisión humana está registrada y el trabajo se reanuda con los controles vigentes, ejecutando solo acciones permitidas e independientes. No se pidieron permisos nuevos ni se modificaron controles.

## Método

- El flujo end-to-end vive en `src/Dino2.Cli/DesignOptimizationCommand.cs`: carga la solicitud JSON (objetivos, parámetros, restricciones, semilla, muestra, presupuesto), construye la campaña sobre el proyecto base 4T de solo lectura, ejecuta `DesignEngine.Run` con el evaluador 4T real, pausa de forma determinista tras N evaluaciones (`--pause-after`), reanuda desde el checkpoint JSON (`--resume-design-4t`), clasifica cada evaluación y revalida el mejor candidato con la precisión del solver (`DesignEngine.RevalidateBest`, ×1/×2/×4, sin consumir presupuesto de campaña).
- La revalidación ya está cableada al flujo (heredado de la sesión previa, commiteado en `f413a8d`): `DesignSearchState.Revalidation` persiste el registro y `DesignEngine.RevalidateBest` lo intenta siempre, saltando con motivo explícito en pausa. No se añadió cableado nuevo al núcleo en esta sesión.
- Verificación con la suite filtrada determinista del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`): incluye los grupos de revalidación tras pausa/reanudación, motivos explícitos de salto y rechazo de checkpoint alterado.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Verificación: esta sesión ejecutó el build de tests y la suite filtrada hasta PASS real (detalle en «Pruebas ejecutadas»). Las suites completas y el build de toda la solución los corre el orquestador tras la auditoría; no se repitieron aquí.

## Archivos

- Modificado (esta sesión): `evidence/OPT-05/README.md` — índice definitivo de evidencias (sustituye al placeholder temporal; los artefactos JSON se conservan sin editar ni regenerar).
- Creado (esta sesión): `docs/autonomy/reports/OPT-05-implementation.md` (este informe).
- Intactos (verificados por `git status --short`): `src/Dino2.Cli/DesignOptimizationCommand.cs`, `src/Dino2.Cli/Program.cs`, `src/Dino2.Core/Optimization/DesignEngine.cs`, `src/Dino2.Core/Optimization/DesignRevalidation.cs`, `tests/Dino2.Tests/DesignEngineChecks.cs`, `examples/design-4t-e2e.json`, todos los artefactos JSON de `evidence/OPT-05/`, `docs/autonomy/MISSION.md`, scripts del orquestador y proyecto original.

## Integración CLI (documentada)

Despacho en `src/Dino2.Cli/Program.cs` (líneas ~222–233) y cadena de uso (~237):

| Invocación | Efecto |
|---|---|
| `--design-4t solicitud.json checkpoint.json resultado.json` | Campaña nueva; exige que el checkpoint **no** exista. |
| `--design-4t solicitud.json checkpoint.json resultado.json --pause-after n` | Campaña nueva que pausa de forma determinista tras `n` evaluaciones (entero ≥ 1). |
| `--resume-design-4t solicitud.json checkpoint.json resultado.json` | Reanuda desde el checkpoint **existente** hasta terminar. |

Códigos de salida (contrato de `DesignOptimizationCommand.Execute`): `0` = completada (puede agotar presupuesto), `3` = pausada, `1` = error (excepción capturada en el despacho), `2` = uso inválido (cadena de uso). La pausa es determinista: `PauseAfter` cancela de forma síncrona en el informe de progreso, de modo que la frontera siguiente pausa sin excepción y el cursor queda identificando la propuesta pendiente.

Escritura atómica de checkpoint y resultado: archivo temporal (`Guid.NewGuid()`) + `File.Move(temporary, destination, true)`, con limpieza del temporal en `finally` (mismo patrón que `FourStrokeFiles.Save`). El proyecto base se carga con `FourStrokeFiles.Load` en solo lectura; el proyecto original no se modifica.

Solicitud de ejemplo (`examples/design-4t-e2e.json`): campaña `opt-05-e2e`, proyecto `examples/4t-400cc.json`, semilla `20261221`, `sampleSize` 3, `maximumEvaluations` 6, `adaptiveProbe` true, parámetro `Spark` 10–30 paso 1, objetivos `MeanPower` banda 3000–5000 y `PeakPower` banda 2000–6000. Huella de campaña `7DAF3C1F2721EFCFE8DEADA6BE8EA8FBAF62919E51215CEE3CA2472A27067759`, versión de algoritmo `opt-02-design-v2`.

## Flujo end-to-end verificado (pasos y evidencia)

| Paso | Implementación | Evidencia |
|---|---|---|
| Definir objetivos | `BuildCampaign` valida parámetros/objetivos/restricciones contra la grilla RPM del proyecto base (mismo criterio que `StudyPlan`). | `examples/design-4t-e2e.json`; huella determinista en todos los artefactos. |
| Ejecutar | `DesignEngine.Run` con `FourStrokeDesignEvaluator` (evaluador 4T real, solo lectura). | `run-20261222-resultado-continuo.json`: `BudgetUsed` 6, `ParetoFront` [2,3,4], 6 evaluaciones clasificadas. |
| Pausar | `--pause-after n` + `PauseAfter` (cancelación síncrona determinista). | `run-20261222-resultado-pausado.json`: `Cancelled` true, `BudgetUsed` 2; `run-20261221b-resultado-pausado.json` idéntico. |
| Reanudar | `--resume-design-4t` carga el checkpoint y continúa hasta terminar. | `resultado-reanudado.json`: `BudgetUsed` 6, `ParetoFront` [2,3,4] (coincide con la corrida continua). |
| Clasificar | `DesignEngine.Classify` por evaluación (estado, resultado, factibilidad, violaciones). | Campos `Status`/`Outcome`/`Feasible`/`Violations` en todos los resultados. |
| Revalidar | `DesignEngine.RevalidateBest` (×1/×2/×4, sin consumir presupuesto); registro persistido en `DesignSearchState.Revalidation`. | `run-20261222-resultado-continuo.json`: `CandidateId` 3 vs `ReferenceId` 0, veredictos `Superior` y `DiscretizationSensitive`; en pausa `RevalidationSkipped` = "pausado: la revalidación se reintenta al reanudar". |

## Reproducción de la evidencia

Comandos para regenerar evidencia equivalente con la CLI del proyecto (los artefactos commiteados en `evidence/OPT-05/` fueron producidos por este mismo flujo en la sesión previa; estos comandos documentan el procedimiento, no se re-ejecutaron aquí para no duplicar corridas ya registradas):

```
# Corrida continua (campaña nueva, agota presupuesto → salida 0)
dotnet run --project src/Dino2.Cli -- --design-4t examples/design-4t-e2e.json <checkpoint>.json <resultado>.json

# Corrida pausada tras 2 evaluaciones (salida 3)
dotnet run --project src/Dino2.Cli -- --design-4t examples/design-4t-e2e.json <checkpoint>.json <resultado>.json --pause-after 2

# Reanudar desde el checkpoint pausado hasta terminar (salida 0)
dotnet run --project src/Dino2.Cli -- --resume-design-4t examples/design-4t-e2e.json <checkpoint>.json <resultado>.json
```

Determinismo: con la misma solicitud (`examples/design-4t-e2e.json`, semilla `20261221`) la huella de campaña y la versión de algoritmo son fijas. La identidad de trayectoria entre pausa/reanudación y ejecución ininterrumpida la verifica el grupo de prueba «pausa/reanudación: checkpoint JSON idéntico a ejecución ininterrumpida»; a nivel de artefactos, `resultado-reanudado.json` coincide con `run-20261221a-resultado-continuo.json` en `BudgetUsed` (6) y `ParetoFront` ([2,3,4]).

## Pruebas ejecutadas (resultados reales)

Comandos ejecutados en orden (resultados reales, sin invención; no se repitieron baterías completas ni builds de toda la solución):

1. `dotnet build tests/Dino2.Tests --nologo` → **Compilación correcta. 0 Advertencia(s), 0 Errores** (Dino2.Core, Dino2.Storage, Dino2.Tests). Tiempo 00:00:43.99.
2. `dotnet run --project tests/Dino2.Tests -- --design-core` → **38/38 test groups passed.** (todos los grupos en PASS; resumen del arnés).

| Comprobación (grupo del arnés `--design-core`) | Resultado |
|---|---|
| Grupos previos del núcleo (LHS, pausa/reanudación, clasificación, presupuesto, Pareto, integración 4T, pausa adaptativa, excepciones, cuantización, multidimensional, no finitas, candidato inválido, restricciones, sensibilidad, interacciones, recomendaciones, A/B, insights) | PASS (sin cambios, ninguna relajada) |
| Design engine revalidación determinista: dobles ×1/×2/×4, veredictos, bandas y motivos | PASS |
| Design engine revalidación determinista: preferencia de minimización (MinimumBsfc) | PASS |
| Design engine revalidación persistible: registro JSON, reconstrucción y normalización no finita (OPT-04) | PASS |
| Design engine revalidación integración 4T: simulador real ×1/×2/×4, determinismo y persistencia | PASS |
| Design engine revalidación tras pausa/reanudación: registro persistido y determinismo | PASS (cableado OPT-05: la revalidación sobrevive a pausa/reanudación) |
| Design engine revalidación persistida en checkpoint: decisiones conservadas y curvas vacías | PASS |
| Design engine revalidación: motivos explícitos de salto (sin elegibles, base mejor) | PASS |
| Design engine checkpoint alterado: versión y huella inválidas rechazadas | PASS (rechazo de checkpoint con versión/huella inválida) |

Las pruebas están ejecutadas y en PASS; su aprobación corresponde a la revisión del orquestador, no se declaran aquí aprobadas. La integración 4T ejecuta simulaciones reales sobre `examples/4t-400cc.json` con el evaluador 4T.

## Traza de aceptación (criterios de la tarea OPT-05)

| Criterio | Evidencia |
|---|---|
| Flujo end-to-end verificado y registrado | Los seis pasos (definir objetivos, ejecutar, pausar, reanudar, clasificar, revalidar) están implementados en `DesignOptimizationCommand`/`DesignEngine` y cubiertos por la tabla «Flujo end-to-end verificado» y por los artefactos de `evidence/OPT-05/`. Suite filtrada `--design-core`: 38/38 PASS. |
| Integración CLI o Desktop documentada | Sección «Integración CLI»: despacho en `Program.cs` (~222–233), cadena de uso, códigos de salida 0/3/1/2, escritura atómica, pausa determinista y solicitud de ejemplo. |
| Evidencia reproducible en `evidence/` | Índice definitivo en `evidence/OPT-05/README.md`; artefactos JSON conservados (corridas continua/pausada/reanudada con huella y versión de algoritmo deterministas). Comandos de generación documentados en este informe. |
| Proyecto original intacto | Solo `evidence/OPT-05/README.md` (índice) y este informe; sin push, sin cambios de controles/permisos, sin instalaciones globales; proyecto base en solo lectura. |

## Limitaciones e incertidumbre

- **Solo suite filtrada**: se ejecutó `--design-core` (38 grupos); las suites completas y el build de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas ni se repitieron baterías completas.
- **Pruebas ejecutadas ≠ aprobadas**: todos los grupos de la tabla están ejecutados y en PASS; la aprobación corresponde a la revisión del orquestador. No se declaran aprobadas.
- **Revalidación no valida experimentalmente**: las potencias son del modelo simulado (×1/×2/×4), no de banco; la CLI lo declara en su salida («Predicción del modelo simulado, sin validación experimental»). Misma limitación que OPT-04.
- **Curvas no persistidas en el checkpoint**: la reconstrucción devuelve curvas vacías (reproducibles desde candidato + campaña + ×1); el registro persistido conserva solo decisiones. Mismo criterio que OPT-02/OPT-04.
- **Pausa determinista acotada a la frontera de evaluación**: `--pause-after` pausa tras N evaluaciones completas; no hay pausa en mitad de una evaluación. La cancelación es por segmento y la reanudación limpia la bandera del checkpoint pausado.
- **Artefactos iniciales sin prefijo de fecha**: los cinco archivos sin prefijo (`checkpoint-continuo/pausado`, `resultado-continuo/pausado/reanudado`) se conservan como referencia histórica de la primera sesión; el índice los describe de forma genérica sin afirmar una correspondencia exacta con una corrida fechada no verificada.
- **Cobertura de revalidación adaptativa**: la integración adaptativa completa (motor con `adaptive: true` revalidando el refinamiento adaptativo) queda cubierta vía dobles; una integración adaptativa real completa es alcance de una fase futura (heredado de OPT-04).
- **Ruta 2T no cubierta**: el flujo end-to-end verificado es 4T; la revalidación 2T requeriría su propio evaluador escalado (heredado de OPT-04).

## Pendientes / tareas derivadas

- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las corridas de CLI ya commiteadas.
- **Integración adaptativa end-to-end**: campaña real con `adaptive: true` que pause/reanude y revalide el refinamiento adaptativo (hoy cubierto con dobles y con la corrida continua de presupuesto pequeño).
- **Ruta 2T**: flujo end-to-end 2T con revalidación (requiere evaluador escalado 2T, heredado de OPT-03/OPT-04).
- **Integración Desktop**: la tarea menciona «CLI/Desktop»; esta sesión documenta la integración CLI. Si se requiere la ruta Desktop del optimizador, sería una tarea derivada (no hay evidencia de una superficie Desktop para el optimizador de diseño en el árbol actual).