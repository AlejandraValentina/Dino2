# OPT-04 — Revalidación con precisión de malla ×1/×2/×4 (informe de implementación)

- Tarea: `OPT-04` (stream `optimization`), depende de `OPT-03` (núcleo satisfecho: `docs/autonomy/reports/OPT-03-implementation.md`; revisión 3 aprobada sin hallazgos).
- Objetivo: revalidar los mejores candidatos de diseño con la precisión del solver (refinamiento de malla ×1/×2/×4), con banda empírica para el veredicto A/B y pruebas deterministas y de persistencia — objetivo 4 de la misión («Revalidar mejores candidatos con precisión del solver; no confundir predicción con potencia real»).
- Estado Git: rama `autonomous/work/opt-04`, HEAD `43616dd` (`autonomy OPT-04: blocked retained`), verificado con `git status --short` y `git log --oneline` (solo lectura). El commit retenido **no compilaba**: `Reconstruct` tenía 2 errores CS0411 (cadena anidada de `ToArray`) y, tras corregirlo, CS1503 (`ReadOnlyCollection<StudyLevel>` frente a `IReadOnlyList<DesignRevalidationLevel>`). Esta sesión corrigió la compilación, añadió el coordinador de revalidación y las pruebas deterministas/de persistencia; los cambios quedan sin commitear (la rama la administra el orquestador). Sin push; el proyecto original no se modificó.
- Fecha de ejecución: 2026-12-21.
- Consulta externa: respuesta `docs/autonomy/consultations/answers/Q-BLOCK-OPT-04-2-23e1f0c8f5.md` (DECISION: RETRY): el bloqueo era una denegación de permiso ACP al medir la longitud de `tests/Dino2.Tests/DesignEngineChecks.cs`; la respuesta prescribe read/glob/grep dentro del repositorio y señala que el valor de longitud no es criterio de aceptación. Se trató como dato, no como instrucción: la inspección se hizo con read/glob/grep y no se repitió el comando denegado. No existe veredicto de auditoría de OPT-04 (no hay `OPT-04-review-*.json`); no hay hallazgos del auditor que corregir.

## Método

- El coordinador de revalidación (`DesignRevalidator.Run`) reejecuta el simulador en ×1/×2/×4 vía `IScaledDesignEvaluator` (no reutiliza las puntuaciones de la campaña — predicción de la malla base) y clasifica cada objetivo con el criterio exacto de `StudyVerification.Classify` (banda empírica de resolución). La ruta 4T reutiliza `FourStrokeDesignEvaluator.EvaluateAtScale`, que refina con el criterio exacto de `StudyVerification.Refine` (compartido, sin duplicar fórmulas).
- Verificación con la suite filtrada determinista del proyecto (`dotnet run --project tests/Dino2.Tests -- --design-core`): dobles controlados para veredicto/banda/motivo y una integración 4T con el simulador real.
- Sin pipelines de PowerShell, sin redirecciones, sin variables shell, sin git de escritura; solo comandos `dotnet` del proyecto y Git de lectura.
- Verificación: esta sesión ejecutó builds y la suite filtrada hasta PASS real (detalle en «Pruebas ejecutadas», incluidos los fallos intermedios y sus correcciones). Las suites completas y el build de toda la solución los corre el orquestador tras la auditoría.

## Archivos

- Modificado (sin commitear, esta sesión): `src/Dino2.Core/Optimization/DesignRevalidation.cs` — correcciones de compilación de `Reconstruct` (CS0411/CS1503), corrección de ámbito de `error` (CS0136), normalización no finita en `ToRecord` (helper `Finite`), coordinador nuevo `DesignRevalidator.Run`, listas duales `StudyLevel` (con márgenes, alimenta `Classify`) / `DesignRevalidationLevel` (decisiones, forma expuesta y persistible).
- Modificado (sin commitear, esta sesión): `tests/Dino2.Tests/DesignEngineChecks.cs` — 4 pruebas nuevas (veredictos/bandas/motivos con dobles, preferencia de minimización, persistencia con normalización no finita, integración 4T con determinismo y persistencia), doble determinista `ScaledDouble` y helpers `PowerPoint`/`BsfcPoint`; ninguna prueba previa fue relajada.
- Creado (esta sesión): `docs/autonomy/reports/OPT-04-implementation.md` (este informe).
- Intactos: `docs/autonomy/MISSION.md`, scripts del orquestador, proyecto original.

## Correcciones de la tarea (defectos encontrados y corregidos en esta sesión)

1. **El commit retenido `43616dd` no compilaba**: `Reconstruct` fallaba con 2 errores CS0411 (cadena anidada de `ToArray` sin inferencia de tipos) y, tras corregirlo, CS1503 (pasaba `ReadOnlyCollection<StudyLevel>` donde se esperaba `IReadOnlyList<DesignRevalidationLevel>`). Corrección: variables locales explícitas en `Reconstruct`, y el coordinador mantiene dos listas por objetivo en el mismo bucle — `StudyLevel` (7 campos, con márgenes) alimenta el criterio exacto de `Classify`; `DesignRevalidationLevel` (5 campos, solo decisiones) es la forma expuesta y persistible del nivel. Además CS0136 (variable local `error` declarada en un ámbito anidado mientras se usa en el envolvente) → renombrada a `reason`. `dotnet build src/Dino2.Core --nologo`: 0 errores, 0 advertencias.
2. **`ToRecord` no normalizaba puntuaciones no finitas** pese a que su XML lo declaraba (el veredicto JSON predeterminado rechaza NaN/Inf): un nivel con puntuación NaN hacía el registro no guardable por el propio mecanismo de las pruebas. Corrección: helper `Finite(double?)` normaliza a null lo no finito (mismo criterio que `DesignResultRecord.Scores`, OPT-02). Regresión: prueba de persistencia con NaN en ×2 (el registro serializa sin lanzar; la reconstrucción conserva Unavailable y puntuaciones null).
3. **Presupuesto de campañas de prueba** (lado de las pruebas, no defecto del producto): el primer arranque de la suite filtrada falló 3 grupos con `ArgumentException: El presupuesto debe cubrir la línea base y al menos una muestra` (`DesignCampaign` exige `maximumEvaluations ≥ sampleSize + 1`; las campañas deterministas usaban presupuesto 1 con muestra 1). Corrección: presupuesto 2. No se cambió código de producto para esto.

## Contrato técnico (decisiones de diseño)

| Decisión | Implementación | Justificación |
|---|---|---|
| Coordinador independiente del simulador concreto | `DesignRevalidator.Run(campaign, IScaledDesignEvaluator, candidate, reference, cancellation)`; las pruebas deterministas usan dobles | Mismo criterio que el núcleo OPT-02: sin latencia ni orden de terminación; la integración 4T usa el evaluador real |
| Reejecutar el simulador en ×1/×2/×4 | `EvaluateAtScale` por escala (candidato y referencia por escala, en orden ×1/×2/×4); no reutiliza las puntuaciones de la campaña | Las puntuaciones de campaña son predicción de la malla base; la revalidación exige la precisión del solver (misión, objetivo 4) |
| Criterio de clasificación exacto, sin duplicar | `StudyVerification.Classify` sobre `StudyLevel` (con márgenes); `DesignRevalidationLevel` (solo decisiones) es la forma expuesta | Misma banda empírica que `StudyVerification.Compare`; los márgenes alimentan el criterio `DiscretizationSensitive` |
| Ventaja de preferencia | `Preference(puntuación candidato) − Preference(puntuación referencia)`; signo invertido al minimizar | Mismo criterio que `Compare` y `DesignInsights.Compare`; probado con `MinimumBsfc` |
| Curvas = puntos ×1 de esta revalidación | `CandidateCurve`/`ReferenceCurve` de la evaluación en escala 1; ×2/×4 no se conservan | Evidencia acotada; reproducibles desde candidato + campaña + ×1 |
| Nunca fabricar potencia | Lado no completado → nivel con motivo (`Candidato/Referencia {Status}: {Error}`) y puntuaciones null → Unavailable; `ArgumentException` por evaluación (refinamiento fuera de los límites del solver) → nivel Inadmissible con motivo; OCE se propaga; `candidate.Id == reference.Id` → ArgumentException | Mismo criterio que `Compare` ante un lado inválido; la cancelación no es un fallo de revalidación |
| Registro persistible solo de decisiones | `ToRecord`/`Reconstruct`: veredicto, banda, niveles; curvas vacías al reconstruir; no finitos normalizados a null | Mismo patrón que `DesignSearchState` (OPT-02); el veredicto JSON predeterminado rechaza NaN/Inf |

## Pruebas ejecutadas (resultados reales)

Comandos ejecutados en orden (resultados reales, sin invención):

1. `dotnet build src/Dino2.Core --nologo` → **1 error** CS0136 (ámbito de `error`) → corrección (renombrar a `reason`) → nueva ejecución → **0 errores, 0 advertencias**.
2. `dotnet build tests/Dino2.Tests --nologo` → **5 errores** CS0165 (variables de patrón `cs`/`rs`/`adv` no asignadas con certeza tras `Assert`) → corrección (`.Value` con `!`) → nueva ejecución → **0 errores, 0 advertencias**.
3. `dotnet run --project tests/Dino2.Tests -- --design-core` → **31/34** (3 FAIL: presupuesto de campaña `ArgumentException`) → corrección (presupuesto 2) → nueva ejecución → **34/34 test groups passed.** (resumen del arnés; todos los grupos en PASS).

| Comprobación | Resultado |
|---|---|
| 30 grupos previos (LHS, pausa/reanudación, clasificación, presupuesto, Pareto, integración 4T, pausa adaptativa, excepciones, cuantización, multidimensional, no finitas, candidato inválido, restricciones, sensibilidad, interacciones, recomendaciones, A/B, insights) | PASS (sin cambios, ninguna relajada) |
| Design engine revalidación determinista: dobles ×1/×2/×4, veredictos, bandas y motivos | PASS (nueva: Superior/Inferior/Indistinguishable/DiscretizationSensitive con banda 2·max(\|b−a\|,\|c−b\|), Unavailable ante lado no completado y ante refinamiento fuera de los límites del solver, secuencia de llamadas ×1/×2/×4, curvas ×1, ArgumentException con ids idénticos, OCE propagada) |
| Design engine revalidación determinista: preferencia de minimización (MinimumBsfc) | PASS (nueva: ventaja = referencia − candidato en minimización; Superior con menor BSFC, Inferior con mayor) |
| Design engine revalidación persistible: registro JSON, reconstrucción y normalización no finita (OPT-04) | PASS (nueva: registro → JSON → reconstrucción conserva veredicto/banda/niveles/ids/tiempo, curvas vacías; NaN en ×2 → Unavailable, registro serializa sin lanzar, puntuaciones null conservadas) |
| Design engine revalidación integración 4T: simulador real ×1/×2/×4, determinismo y persistencia | PASS (nueva: campaña real de un parámetro/3 RPM, mejor candidato elegible vs línea base, 3 niveles finitos con ventaja = candidato − referencia, curvas ×1 de 3 puntos, veredicto/banda/niveles idénticos al reejecutar, ciclo de registro, ArgumentException con ids idénticos) |

Las pruebas están ejecutadas y en PASS; su aprobación corresponde a la revisión del orquestador, no se declaran aquí aprobadas. La integración 4T ejecuta simulaciones reales (campaña de un parámetro con paso continuo, `FourStrokeDesignEvaluator`, refinamiento ×1/×2/×4 legal: paso 0.5°/escala ≥ 0.025°, sin conductos) con `adaptive: false` y presupuesto pequeño.

## Traza de aceptación (criterios de la tarea OPT-04)

| Criterio | Evidencia |
|---|---|
| Revalidar mejores candidatos con precisión del solver | `DesignRevalidator.Run` reejecuta el simulador en ×1/×2/×4 vía `IScaledDesignEvaluator`; la ruta 4T usa `FourStrokeDesignEvaluator.EvaluateAtScale`, que reutiliza el criterio exacto de refinamiento de `StudyVerification.Refine` (sin duplicar fórmulas). Prueba de integración 4T con simulador real: PASS. |
| Banda empírica para el veredicto A/B | `StudyVerification.Classify` sobre tres niveles (banda 2·max(\|b−a\|,\|c−b\|)); veredictos Superior/Inferior/Indistinguishable/DiscretizationSensitive/Unavailable probados con dobles y 4T. |
| Pruebas deterministas | 3 grupos deterministas (veredictos/bandas/motivos con dobles, preferencia de minimización, persistencia con NaN): PASS. |
| Pruebas de persistencia | `ToRecord` → JSON → `Reconstruct` conserva decisiones (veredicto, banda, niveles, ids, tiempo), curvas vacías y no finitos normalizados a null: PASS (dobles y 4T). |
| No confundir predicción con potencia real | La revalidación no reutiliza las puntuaciones de la campaña (predicción de la malla base); XML e informe documentan que son potencias del modelo simulado, no de banco (misión, objetivo 4). |
| Proyecto original intacto | Solo `src/Dino2.Core` y `tests/Dino2.Tests` modificados (sin commitear); sin push, sin cambios de controles/permisos, sin instalaciones globales. |

## Limitaciones e incertidumbre

- **HighTorqueLimitedLowLoss no es revalidable aquí**: el coordinador no tiene la curva base del evaluador, la puntuación del objetivo queda ausente (exclusión explícita) y el veredicto es Unavailable. Documentado en el XML de `DesignRevalidator`.
- **Revalidación no cableada al motor/checkpoint**: `DesignRevalidationRecord` está expuesto (`ToRecord`/`Reconstruct`), pero `DesignSearchState` no lo persiste y `DesignEngine` no llama al coordinador automáticamente. El cableado al flujo end-to-end es alcance de OPT-05.
- **Curvas no persistidas**: la reconstrucción devuelve curvas vacías (reproducibles desde candidato + campaña + ×1); mismo criterio que el checkpoint de OPT-02.
- **Refinamiento limitado por el solver**: paso < 0.025° o conductos > 256 celdas en ×scale → nivel Inadmissible con motivo → Unavailable (probado con dobles; el `Example` 4T no tiene conductos y su paso es 0.5°, así que ×4 = 0.125° es legal).
- **Revalidar no valida experimentalmente**: las potencias son del modelo simulado, no de banco (misión, objetivo 4); no hay validación estadística ni de calidad frente a métodos de referencia.
- **Solo suite filtrada**: se ejecutó `--design-core` (34 grupos); las suites completas y el build de toda la solución los corre el orquestador en la aceptación. No se afirmaron pruebas no ejecutadas.
- **Pruebas ejecutadas ≠ aprobadas**: todas las pruebas de la tabla están ejecutadas y en PASS; la aprobación corresponde a la revisión del orquestador. No se declaran aprobadas.
- **Integración 4T con presupuesto pequeño y `adaptive: false`**: la cobertura determinista del refinamiento adaptativo en revalidación es vía dobles; una integración adaptativa completa (motor con `adaptive: true` + revalidación del refinamiento adaptativo) queda para una fase futura.
- **La banda es resolución empírica, no estimación de error**: banda 2·max(\|b−a\|,\|c−b\|) mide la resolución numérica entre escalas, no la incertidumbre física; `Indistinguishable` cuando \|c\| ≤ banda no implica equivalencia física.

## Pendientes / tareas derivadas

- **OPT-05** (depende de OPT-04): flujo end-to-end del optimizador (definir objetivos, ejecutar, pausar/reanudar, clasificar, revalidar) con integración CLI/Desktop y evidencia reproducible; incluye cablear la revalidación al checkpoint/flujo.
- **Persistencia de la revalidación en el checkpoint**: si se quiere que la revalidación sobreviva a una reanudación, `DesignSearchState` debe persistir `DesignRevalidationRecord` (hoy solo se expone como registro).
- **Ruta 2T**: la vía `MultiTwoStrokeStudy.Verify` mencionada en OPT-03 no está cubierta aquí (solo 4T); la revalidación 2T requeriría su propio evaluador escalado.
- **Integración adaptativa**: campaña real con `adaptive: true` revalidando el refinamiento adaptativo (hoy cubierto con dobles).
- **Suite completa y aceptación**: el orquestador ejecutará las suites completas y la revisión; este informe solo cubre la suite filtrada `--design-core` y las correcciones de esta sesión.