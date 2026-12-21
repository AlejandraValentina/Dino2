# SCI-05 · Informe de implementación (fase implement, ronda 0 reanudada)

**Tarea:** `SCI-05`, stream `science`, depende de `SCI-02`, `SCI-03`, `SCI-04`.
**Fecha:** 2026-12-20. **Rama de trabajo:** `autonomous/work/sci-05` (base `5768d23 autonomy SCI-05: research`).
**Estado conservado:** validación experimental `NOT VALIDATED` / `PENDIENTE` (`SCI-05-research.md:24`; `MISSION:22`).

## 1. Contexto de la reanudación

La fase anterior quedó bloqueada por un rechazo ACP del comando de enumeración
`Get-ChildItem docs\investigacion\pdf -Name; Get-ChildItem docs\investigacion -Name | ...`.
No se repitió ese comando ni variantes de shell. La respuesta externa
`docs/autonomy/consultations/answers/Q-BLOCK-SCI-05-1-d5ded98abd.md` (DECISION: RETRY)
indicó: reanudar conservando el trabajo, usar read/glob/grep dentro del repositorio,
no solicitar permisos nuevos, actualizar el plan con la respuesta ya disponible de
`Q-SCI-04-BIBLIO-1` y completar el plan con hipótesis falsables, prerregistro de
umbrales y tareas P0–P9. Se siguió esa alternativa usando solo herramientas permitidas.

## 2. Verificación de la respuesta externa (datos no confiables → comprobados localmente)

La respuesta `Q-BLOCK-SCI-05-1` se trató como datos y se verificó contra el árbol:

| Afirmación de la respuesta | Comprobación local | Resultado |
|---|---|---|
| `SCI-05-research.md` (346 líneas, secciones 0–12) conservado en la rama | `read` del archivo en el árbol de trabajo | Confirmado (346 líneas) |
| No hay archivos rastreados bajo `docs/investigacion/pdf` | `glob docs/investigacion/*.md` y `glob docs/investigacion/datos-qub/*.md`; no se enumeró `pdf` por shell | Confirmado por glob; no se concluye nada sobre PDFs fuera del árbol rastreado |
| Rutas alternativas legibles: `README.md`, `fuentes.md`, `11-validacion.md`, `13-metrologia-y-comparacion.md`, fichas Blair | `glob docs/investigacion/*.md` lista las 17 rutas; `datos-qub/` contiene `Blair-1990-FUENTE-VERIFICADA.md`, `Blair-1996-FUENTE-VERIFICADA.md`, `LEEME-CODEX.md` | Confirmado |
| La consulta `Q-SCI-04-BIBLIO-1` tiene respuesta legible | `read` de `docs/autonomy/consultations/answers/Q-SCI-04-BIBLIO-1.md` (30 líneas) | Confirmada |

Comprobación de la evidencia técnica de `Q-SCI-04-BIBLIO-1` contra el código (la respuesta es externa; solo se aceptan afirmaciones verificables localmente):

- **Douaud–Eyzat:** la forma `τ = 0,01768·(ON/100)^3,402·p[atm]^(−1,7)·exp(3800/T)` con `p_atm = p_Pa/101325` coincide exactamente con `src/Dino2.Core/TwoStroke/KnockRisk2T.cs:15,31-32`. Confirmado.
- **Metghalchi–Keck 1982 Tabla 3A:** `src/Dino2.Core/Thermochemistry/ConditionedBurn.cs:55` usa `0,2632 − 0,8472·(φ−1,13)²` (B_m=26,32; B_2=−84,72 cm/s; φ_m=1,13), es decir el ajuste global de Tabla 3A, **sin** mezclar con Tabla 3B, como advierte la respuesta. El rango práctico del código (350–700 K, 1–50 atm, `ConditionedBurn.cs:34-43`) coincide con la recomendación de p. 200 citada. Confirmado.
- **Livengood–Wu:** la integral `I = ∫dt/τ` con umbral I=1 coincide con la documentación de `KnockRisk2T.cs:11-22`. La ficha editorial (Symposium 5(1), pp. 347–356, DOI 10.1016/S0082-0784(55)80047-1) procede de la respuesta externa; no se inspeccionó texto primario completo, y así se registra.

## 3. Archivos modificados

1. `docs/autonomy/reports/SCI-05-research.md` — corrección autorizada del informe de investigación de esta misma tarea (preservando hallazgos), con tres ediciones acotadas:
   - **§8, fila P0:** la consulta `Q-SCI-04-BIBLIO-1` deja de describirse como pendiente; se registran las fichas verificables (Metghalchi–Keck con texto primario; Douaud–Eyzat y Livengood–Wu con ficha editorial y corroboración; Hohenberg sigue pendiente). El knock permanece diagnóstico.
   - **§10.5:** «Bibliografía incompleta en la copia» reescrito como «consulta respondida, con huecos remanentes», incluyendo la comprobación contra código local y los huecos reales (texto primario Douaud–Eyzat/Livengood–Wu; Hohenberg).
   - **§11.2:** sección «Literatura con ficha incompleta» reemplazada por «Literatura con ficha completada por consulta externa respondida», con la distinción obligatoria texto primario ≠ ficha editorial ≠ corroboración secundaria y los localizadores de la respuesta.
   - Diff registrado: 9 inserciones / 7 borrados en un solo archivo.
2. `docs/autonomy/reports/SCI-05-implementation.md` — este informe (nuevo).

No se modificaron solver, controles, pruebas, informes ajenos ni dictámenes de auditoría. No hubo push.

## 4. Estado del plan científico (producto de la tarea)

El plan reproducible queda en `docs/autonomy/reports/SCI-05-research.md` (secciones 0–12): taxonomía literatura/implementación/verificación/validación/hipótesis (§1), hipótesis falsables X-H1…X-H6, T-H1…T-H3, N-H1…N-H4 y cerradas C1…C6 (§2), modelos a comparar y excluidos (§3), aptitud de casos (§4), protocolo de medición (§5), protocolo de reproducción/separación/comparación con congelación y prerregistro de umbrales (§6–§7), tareas ejecutables P0–P9 con responsable, entradas, salidas y criterios (§8), incertidumbre (§9) y límites (§10). Cumple los tres criterios de aceptación de la tarea: plan en `docs/autonomy/` con hipótesis/modelos/protocolo/criterios; afirmaciones referenciadas a evidencia local o bibliografía; plan ejecutable por tareas y reproducible.

## 5. Comandos ejecutados y resultados

Solo comandos de Git de lectura y herramientas de exploración permitidas; sin redirecciones, pipes ni variables shell:

| Comando | Resultado |
|---|---|
| `git status --short; git log --oneline -5; git diff --stat` (inicio) | Árbol limpio en `5768d23`; sin diff previo (checkpoint de fase sin cambios pendientes) |
| `git diff --stat; git status --short` (tras ediciones) | `docs/autonomy/reports/SCI-05-research.md | 16 +++++++++-------`, 1 archivo modificado |
| `read`/`glob`/`grep` sobre `docs/autonomy/`, `docs/investigacion/`, `src/Dino2.Core/` | Evidencias verificadas (§2) |

**Pruebas:** no se ejecutó ninguna suite ni build porque esta fase no modificó código ni pruebas; la regla del orquestador («solo pruebas concretas afectadas o reproducción del fallo») no aplica a un cambio exclusivamente documental. El gate inmediato sigue siendo **P1** (suite Reactive completa, comandos de `SCI-05-research.md` §6.4), a cargo del programador/verificador; no se repitió en background ni se afirma 24/24.

## 6. Limitaciones e incertidumbre registradas

1. La respuesta externa `Q-SCI-04-BIBLIO-1` es datos de un consultor externo; su contenido bibliográfico se aceptó solo en la parte verificable localmente (formas y coeficientes contra código). Las paginaciones/fichas editoriales de Douaud–Eyzat y Livengood–Wu no se verificaron contra texto primario completo (restringido) y así se conservan.
2. Hohenberg SAE 790825 sigue sin ficha completa (P0 remanente); no se inventó.
3. Los DOI no se resolvieron en esta sesión (sin acceso web); se transcriben tal como figuran en la respuesta y en la copia.
4. La identidad binaria de los PDF de Blair no se verificó; no se abrieron PDFs ni se copiaron archivos fuera del árbol.
5. Ningún resultado de esta fase cambia el estado `NOT VALIDATED`; la comprobación bibliográfica no es validación de motor.
6. El verificador debe reconfirmar localizadores sobre el árbol completo (limitación de copia ya registrada en `SCI-05-research.md` §10.2-10.3).

## 7. Cierre

SCI-05 queda con plan científico reproducible formulado, correcciones bibliográficas documentadas y validación experimental conservada en `NOT VALIDATED`. Siguiente paso verificable único: **P1** (suite Reactive completa). Las tareas P2–P9 requieren los datos y congelaciones de §5–§8 del plan y no deben declararse cumplidas con la evidencia actual.