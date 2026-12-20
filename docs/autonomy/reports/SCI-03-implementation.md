# SCI-03 · Informe de implementación — Revisión de acceso TCC-III y alternativas

Rol: ingeniero. Fecha: 2026-12-20. Tarea `SCI-03` (stream `science`, depende de `SCI-01`).

Alcance: atender la revisión externa `SCI-03-review-1.json` (commit `6bf4786`), corregir la trazabilidad documental y la causalidad del informe de investigación `SCI-03-research.md`, y registrar archivos, comandos, pruebas y limitaciones. Tarea documental: no se modificó código, ni controles, ni pruebas previas; no se hizo push; no se modificaron informes ajenos ni dictámenes de auditoría.

## 1. Estado del checkpoint y de git

- Checkpoint de fase de implementación previa (`.git/dino2-autonomy/SCI-03-implement-phase-memory.json`, leído con read dentro del proyecto): solo lecturas/búsquedas (2026-12-20 20:28–20:33 UTC), sin pruebas registradas. Esta sesión retoma desde ahí sin repetir exploración completa.
- Revisión externa recibida: tres correcciones pedidas — (a) trazabilidad de `evidence/` para cifras e incertidumbre de TCC-III, (b) causalidad que mezcla el 404 motored con el bloqueo fired, (c) redacción de alternativas (Deep Blue y Michigan son vías del mismo banco; ICengines motored no sustituye fired).
- Comandos de Git de lectura ejecutados (agrupados, solo lectura):
  - `git status --short` → sin entradas (árbol limpio).
  - `git branch --show-current` → `autonomous/work/sci-03`.
  - `git log --oneline -5` → HEAD `6bf4786` «autonomy SCI-03: review 1», precedido de `22ae3c8` (SCI-03 implementation 1), `07267dd` (SCI-03 research), `a4db4a7` (SCI-02 review 1), `6905949` (SCI-02 implementation 1).
  - `git ls-files evidence/experimental-validation-13/tcc-iii/ evidence/experimental-validation-13/capacidad.csv evidence/experimental-validation-13/calidad.csv evidence/experimental-validation-13/incertidumbre.csv` → los archivos citados están versionados: `chamberPressure.txt`, `engine.json`, `exhaustLift.txt`, `fuente.md`, `intakeLift.txt`, `capacidad.csv`, `calidad.csv`, `incertidumbre.csv`.
- Buzón de consultas al inicio de fase: 16 respuestas y 16 requests en `docs/autonomy/consultations/`; ninguna es de esta tarea; no hay respuesta pendiente que condicione la fase.

## 2. Correcciones aplicadas al informe de investigación (documentadas por corrección)

Corrección permitida: solo `SCI-03-research.md` de esta tarea; hallazgos y decisión final se preservan.

| # | Corrección | Localizador afectado | Hallazgo preservado |
|---|---|---|---|
| C1 | Separar el 403 fired, el 404 motored y la incompatibilidad de combustible; el 404 del DOI motored no es causa del bloqueo fired, es dato de procedencia del conjunto motored | §1.1 (viñeta «Acceso fired») y §3 (causas de la decisión) | El 403 fired, el 404 motored y el combustible fuera del modelo siguen registrados como hechos |
| C2 | Aclarar que Deep Blue y el sitio Michigan son vías de acceso al mismo banco TCC-III, no alternativas independientes | §2, filas 2–3 de la tabla | Ambas siguen bloqueadas; la evaluación de aptitud no cambia |
| C3 | Aclarar que ICengines motored no sustituye un conjunto fired | §2, fila 1 de la tabla | El contraste motored sigue siendo diagnóstico, no validación fired |
| C4 | Nota de corrección en el encabezado del informe de investigación, con fecha y alcance | Encabezado (tras «Alcance») | Sin cambios de contenido más allá de C1–C3 |

## 3. Verificación de trazabilidad de `evidence/` (cierra la observación del auditor)

La revisión externa afirma que «no existe el directorio evidence/». En la copia actual del árbol de trabajo ese directorio existe y los archivos citados están versionados (verificado con `git ls-files` y read en esta sesión). Las cifras e incertidumbre de TCC-III son por tanto auditables con localizadores concretos; no hubo que marcar extremos como no comprobados:

| Afirmación de los informes | Archivo verificado | Localizador | Resultado |
|---|---|---|---|
| Procedencia ICengines, commit `8bba57f7e004c57d3a36b6df0f972bcc7c4c82a1`, 800 rpm, pico 18,2665 bar a 358,5° vs tabla A2 (18,10 bar/358,6°), 404 del DOI motored, veredicto NOT VALIDATED | `evidence/experimental-validation-13/tcc-iii/fuente.md` | líneas 3, 25 | Confirmado; el texto afirma que no se recuperó clave de sesión que vincule el archivo a la tabla A2 |
| Huellas SHA-256 de los archivos de fuente | `evidence/experimental-validation-13/tcc-iii/fuente.md` | líneas 27–33 | Confirmado; la huella de `chamberPressure.txt` (`df6802…da8`) coincide con la fija en `src/Dino2.Storage/ExperimentalValidation.cs` línea 40 (grep `DF6802`) |
| TCC-III B, NOT VALIDATED, «sobreestima pico…», «depósitos ideales; recuperar presión de puerto y caudal de la misma sesión» | `evidence/experimental-validation-13/capacidad.csv` | filas 9–10 | Confirmado |
| `BENCH-4T-004, TCCIII-Motored, B` y `BENCH-4T-005, TCCIII-Fired, D` | `evidence/experimental-validation-13/calidad.csv` | filas 18–19 | Confirmado |
| Muestreo 0,5°, desviaciones intertanda, σ 16 kPa, 3,50 g/s σ 0,02, contorno/Cd sin probabilidad, discrepancia no atribuida, y fired: campaña propia con propano/metano | `evidence/experimental-validation-13/incertidumbre.csv` | líneas 2–8 y 14 | Confirmado |
| HTTP 403 fired, metano/propano, prohibición de sustituir por iso-octano | `docs/validacion-experimental.md` | línea 9 (grep `403\|Cloudflare`) | Confirmado |

Observación registrada (no ocultar): la revisión externa parece haber evaluado una copia que solo contenía el diff (dos informes documentales), no el árbol completo; en el árbol actual `evidence/` existe y está versionado. Si el verificador local observa lo contrario, debe re-evaluar sobre el árbol completo. Las citas verificadas en la fase de implementación anterior (localizadores de `docs/`, `SCI-01-research.md`, `INVENTARIO.md`, `THIRD-PARTY-NOTICES.md`, `biblioteca-validacion.md`, `ExperimentalValidation.cs`) siguen vigentes; esta fase re-verificó únicamente las dependencias de `evidence/` señaladas por la revisión.

## 4. Archivos modificados en esta fase

- Modificado: `docs/autonomy/reports/SCI-03-research.md` (correcciones C1–C4 de la §2; hallazgos y decisión preservados).
- Modificado: `docs/autonomy/reports/SCI-03-implementation.md` (este informe, reescrito para reflejar las correcciones y la verificación de trazabilidad).
- No modificado: `src/`, `tests/`, `evidence/`, datos de producto, controles, informes ajenos ni dictámenes de auditoría. No se hizo push.

## 5. Comandos y pruebas ejecutados

- Git de lectura agrupados en una invocación: `git status --short`, `git branch --show-current`, `git log --oneline -5`, `git ls-files` (resultados en §1); todos de solo lectura.
- Verificación documental: herramientas read/glob/grep sobre los localizadores de `evidence/`, `docs/` y `src/` citados en §3; sin consultas de red.
- **No se ejecutaron build ni suites**: la tarea es documental y no hay cambios en `src/` ni `tests/`; repetir baterías o builds sin cambios relevantes está descartado por las instrucciones de la fase. La verificación numérica del contraste TCC-III motored proviene de evidencia ya registrada (`INVENTARIO.md`, `evidence/dino2-1.7-entrainment/REGRESION.md`, `evidence/stage16-final-r3/README.md`) y no se reejecuta aquí.
- No se escribió request de consulta: las dudas de esta tarea se resuelven con evidencia local (informe verificado y respuestas de licencia `Q-DEL-01-LIC-01`/`Q-DEL-01-LIC-02` ya emitidas). No se solicitó permiso nuevo: ninguna operación de esta fase requirió algo no autorizado.

## 6. Decisión registrada (sin cambios respecto a la investigación, con causalidad separada)

- **TCC-III fired: BLOQUEADA con causa.** Causas separadas: (1) acceso HTTP 403/Cloudflare al conjunto fired en Deep Blue; (2) combustible metano/propano fuera del dominio iso-octano implementado, con prohibición de sustitución; (3) ninguna alternativa pública con derechos verificados y observables suficientes que entregue un conjunto fired reproducible. El 404 del DOI motored no es causa del bloqueo fired (es dato de procedencia del conjunto motored).
- **TCC-III motored: CONTINUAR como diagnóstico** — contraste de arrastre ya implementado (`ExperimentalValidation.CompareTcc`), veredicto `NOT VALIDATED` conservado; sirve para bombeo/pseudoaire y sensibilidad de Cd/fricción térmica, no para validar combustión ni potencia.
- El bloqueo es de la validación experimental fired, no de la tarea completa; la tarea documental queda cumplida con el registro y la decisión.

## 7. Limitaciones e incertidumbre

- El 403/404 no se re-verifica en esta sesión: los comandos permitidos excluyen red; se registra como estado vigente documentado por fases anteriores, no como medición nueva.
- La licencia de los datos ICengines sigue **NO VERIFICADA** (`THIRD-PARTY-NOTICES.md` §4; `Q-DEL-01-LIC-01`): los datos se usan solo como evidencia interna de validación, separados del paquete comercial.
- La verificación de esta fase es documental (localizadores y citas); no reejecuta el solver ni re-digitaliza datos. Los valores numéricos (pico 18,2665 bar, σ 16 kPa, 3,50 g/s) provienen de la evidencia versionada y verificada en §3.
- Discrepancia registrada: la revisión externa afirma que `evidence/` no existe; en la copia actual existe y está versionado (§3). No se puede certificar qué copia evaluó el auditor; se deja el localizador completo para el verificador local.
- Huecos que alimentan SCI-05 (datos faltantes, no hipótesis): presión de puerto y caudal de la misma sesión (`capacidad.csv` fila 10), medición de contorno completa y tolerancias de geometría (`incertidumbre.csv` línea 5), y campaña propia con combustible declarado (`incertidumbre.csv` línea 14).

## 8. Cobro de criterios de aceptación

1. **Registro del estado TCC-III** (acceso bloqueado, motored, combustible fuera del modelo): cubierto por `SCI-03-research.md` §1 (corregido C1: 403 fired, 404 motored e incompatibilidad de combustible separados), verificado cita por cita en §3 de este informe.
2. **Alternativas evaluadas con referencias y decisión**: §2 y §3 del informe de investigación (ocho alternativas con localizadores; corregidas C2–C3: vías de acceso al mismo banco y motored sin sustitución de fired); decisión de bloqueo fired con causa y continuación del motored como diagnóstico, confirmada en §6 de este informe.
3. **Sin inventar fuentes ni datos**: todas las referencias provienen del árbol de trabajo o de DOI ya citados por el repositorio; esta fase no añadió fuente ni dato nuevo; las correcciones solo separan causas y aclaran la relación entre vías de acceso.

Estado final: tarea documental completada; la validación experimental de Dino2 sigue `NOT VALIDATED` para TCC-III y para todo motor. No se declara certificación científica.