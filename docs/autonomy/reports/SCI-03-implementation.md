# SCI-03 · Informe de implementación — Revisión de acceso TCC-III y alternativas

Rol: ingeniero. Fecha: 2026-12-20. Tarea `SCI-03` (stream `science`, depende de `SCI-01`).

Alcance: atender la revisión externa `SCI-03-review-1.json` (commit `6bf4786`), corregir la trazabilidad documental y la causalidad del informe de investigación `SCI-03-research.md`, y registrar archivos, comandos, pruebas y limitaciones. Fase actual: atender la respuesta externa `Q-BLOCK-SCI-03-1-65be397b38` (decisión RETRY) verificando la evidencia portable de TCC-III sin repetir el comando denegado (§4). Tarea documental: no se modificó código, ni controles, ni pruebas previas; no se hizo push; no se modificaron informes ajenos ni dictámenes de auditoría.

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

## 4. Evidencia portable para auditoría remota (respuesta `Q-BLOCK-SCI-03-1-65be397b38`)

Antecedente: la fase de implementación previa quedó bloqueada por un permiso denegado para `Get-FileHash -Algorithm SHA256` sobre `chamberPressure.txt`, `exhaustLift.txt` e `intakeLift.txt`. La respuesta externa (decisión RETRY) indica no repetir ese comando ni pedir permiso ampliado y suministrar evidencia portable. Esta sesión no repitió `Get-FileHash`, no cambió controles y no solicitó permisos nuevos.

Verificado localmente en esta sesión (git de solo lectura y read/glob/grep):

- Rama `autonomous/work/sci-03`, HEAD `f968756` («autonomy SCI-03: review 2»; hash completo `f968756cfe9ff18d1921ab38ab1cd15c51aa34eb` según la respuesta), árbol limpio (`git status --short` sin entradas, exit 0).
- `git ls-tree -r HEAD -- evidence/experimental-validation-13/tcc-iii evidence/experimental-validation-13/capacidad.csv evidence/experimental-validation-13/calidad.csv evidence/experimental-validation-13/incertidumbre.csv`: los ocho artefactos están versionados y los identificadores de blob coinciden con los listados por el operador externo:
  - `calidad.csv` → `b5cba5476c33a63dfa811ba28e0661874e38e384`
  - `capacidad.csv` → `f5e0466fd68693a6e40954d0765a2ae11a61f1b3`
  - `incertidumbre.csv` → `676c83b650c6d840aa892e0219e8b52a50f30dc1`
  - `tcc-iii/chamberPressure.txt` → `e18d6b112960022b31faa25652c81d4543cb6157`
  - `tcc-iii/engine.json` → `0b6cabc77a9a6dad1a3f3a754dd008156b38a293`
  - `tcc-iii/exhaustLift.txt` → `e8d4192383fd3f779157af007266b5319af62445`
  - `tcc-iii/fuente.md` → `a3f581f67b17ebc174a8caa0eb20f82079981fac`
  - `tcc-iii/intakeLift.txt` → `9f418c4d2f09653473e0ce82372f8de21a4a98f5`
- La huella SHA-256 de `chamberPressure.txt` está fijada en código en mayúsculas en `src/Dino2.Storage/ExperimentalValidation.cs` línea 40 (`DF6802E2…FDE9DA8`), coincide con la minúscula de `fuente.md` línea 30 (grep case-insensitive sobre `src/Dino2.Storage`).

Huellas SHA-256 atribuidas al operador externo (las calculó esa consulta, no esta sesión; la respuesta se trató como dato no confiable y se contrastó contra fuentes locales):

| Archivo | Huella en la respuesta | Contraste local | Estado |
|---|---|---|---|
| `chamberPressure.txt` | `df6802e2…4fde9da8` (64 hex) | `fuente.md` línea 30 idéntica; fijada en `ExperimentalValidation.cs` línea 40 | Coincide |
| `exhaustLift.txt` | `30c3c231…a7792b11` (64 hex) | `fuente.md` línea 31 idéntica | Coincide |
| `intakeLift.txt` | `b7a260f1…c0be0e095b` — solo **62 hex** (truncada) | `fuente.md` línea 32 tiene 64 hex: `…c0be6a0e095b` | **Discrepancia**: la respuesta afirma coincidencia exacta pero no la sostiene para este archivo; la fuente autorizada local es `fuente.md`. No se recalculó localmente (comando denegado, no repetido) |

Extractos mínimos de CSV con localizadores (verificados con read en esta sesión):

- `capacidad.csv` filas 9–10: TCC-III pseudoaire 0D, nivel B, `NOT VALIDATED`, dominio «800 rpm / 95 kPa (traza reservada)»; límites «sobreestima pico; calibración indecidible por temperatura, gas atrapado y geometría de frontera» y «depósitos ideales; recuperar presión de puerto y caudal de la misma sesión».
- `calidad.csv` filas 18–19: `BENCH-4T-004, TCCIII-Motored, B` y `BENCH-4T-005, TCCIII-Fired, D`.
- `incertidumbre.csv` filas 2–6 y 14: paso 0,5°; desviaciones intertanda hasta 3,4 kPa y 0,2° (tabla A2 a 800 rpm); σ de pico intraensayo 16 kPa; caudal 3,50 g/s con σ 0,02 g/s; sin medición de contorno completa ni tolerancias de geometría; Cd 0,60/0,80 como escenarios sin probabilidad; fired requiere campaña propia con propano o metano según ensayo.

Limitaciones de esta sección: no se re-verificó el HTTP 403/404, no se ejecutó simulación nueva y no se recalcularon huellas localmente. El auditor remoto debe distinguir ausencia en su copia de ausencia en Git: los ocho blobs quedan verificados en `f968756`.

## 5. Archivos modificados en esta fase

- Modificado: `docs/autonomy/reports/SCI-03-research.md` (correcciones C1–C4 de la §2; hallazgos y decisión preservados). En la fase actual (respuesta `Q-BLOCK-SCI-03-1`) no se modificó: la corrección de trazabilidad ya está aplicada y la respuesta externa no pide cambios de hallazgos.
- Modificado: `docs/autonomy/reports/SCI-03-implementation.md` (este informe: reescrito para las correcciones y la verificación de trazabilidad; en la fase actual se añadió la §4 de evidencia portable y se renumeraron las secciones).
- No modificado: `src/`, `tests/`, `evidence/`, datos de producto, controles, informes ajenos ni dictámenes de auditoría. No se hizo push.

## 6. Comandos y pruebas ejecutados

- Git de lectura agrupados en una invocación: `git status --short`, `git branch --show-current`, `git log --oneline -5`, `git ls-files` (resultados en §1); todos de solo lectura.
- Fase actual (respuesta `Q-BLOCK-SCI-03-1`), git de solo lectura agrupados: `git status --short` (limpio, exit 0), `git branch --show-current` (`autonomous/work/sci-03`), `git log --oneline -3` (HEAD `f968756`, precedido de `30e31c6` «implementation 2» y `6bf4786` «review 1»), `git ls-tree -r HEAD -- evidence/experimental-validation-13/tcc-iii` y los tres CSV (ocho blobs, §4).
- Verificación documental de la fase actual: read/glob/grep sobre `fuente.md`, `capacidad.csv`, `calidad.csv`, `incertidumbre.csv`, `ExperimentalValidation.cs` y glob de `evidence/experimental-validation-13/**` (los ocho artefactos existen en el árbol). **No se repitió `Get-FileHash`** (denegado en la fase previa) ni se solicitó permiso nuevo; las huellas SHA-256 se atribuyen a la consulta externa y se contrastaron contra `fuente.md` y el código (§4).
- Verificación documental: herramientas read/glob/grep sobre los localizadores de `evidence/`, `docs/` y `src/` citados en §3; sin consultas de red.
- **No se ejecutaron build ni suites**: la tarea es documental y no hay cambios en `src/` ni `tests/`; repetir baterías o builds sin cambios relevantes está descartado por las instrucciones de la fase. La verificación numérica del contraste TCC-III motored proviene de evidencia ya registrada (`INVENTARIO.md`, `evidence/dino2-1.7-entrainment/REGRESION.md`, `evidence/stage16-final-r3/README.md`) y no se reejecuta aquí.
- No se escribió request de consulta: las dudas de esta tarea se resuelven con evidencia local (informe verificado y respuestas de licencia `Q-DEL-01-LIC-01`/`Q-DEL-01-LIC-02` ya emitidas). No se solicitó permiso nuevo: ninguna operación de esta fase requirió algo no autorizado.

## 7. Decisión registrada (sin cambios respecto a la investigación, con causalidad separada)

- **TCC-III fired: BLOQUEADA con causa.** Causas separadas: (1) acceso HTTP 403/Cloudflare al conjunto fired en Deep Blue; (2) combustible metano/propano fuera del dominio iso-octano implementado, con prohibición de sustitución; (3) ninguna alternativa pública con derechos verificados y observables suficientes que entregue un conjunto fired reproducible. El 404 del DOI motored no es causa del bloqueo fired (es dato de procedencia del conjunto motored).
- **TCC-III motored: CONTINUAR como diagnóstico** — contraste de arrastre ya implementado (`ExperimentalValidation.CompareTcc`), veredicto `NOT VALIDATED` conservado; sirve para bombeo/pseudoaire y sensibilidad de Cd/fricción térmica, no para validar combustión ni potencia.
- El bloqueo es de la validación experimental fired, no de la tarea completa; la tarea documental queda cumplida con el registro y la decisión.

## 8. Limitaciones e incertidumbre

- El 403/404 no se re-verifica en esta sesión: los comandos permitidos excluyen red; se registra como estado vigente documentado por fases anteriores, no como medición nueva.
- La licencia de los datos ICengines sigue **NO VERIFICADA** (`THIRD-PARTY-NOTICES.md` §4; `Q-DEL-01-LIC-01`): los datos se usan solo como evidencia interna de validación, separados del paquete comercial.
- La verificación de esta fase es documental (localizadores y citas); no reejecuta el solver ni re-digitaliza datos. Los valores numéricos (pico 18,2665 bar, σ 16 kPa, 3,50 g/s) provienen de la evidencia versionada y verificada en §3.
- Discrepancia registrada: la revisión externa afirma que `evidence/` no existe; en la copia actual existe y está versionado (§3). No se puede certificar qué copia evaluó el auditor; se deja el localizador completo para el verificador local. La respuesta `Q-BLOCK-SCI-03-1` aclara que la copia del auditor remoto aparentemente no contenía todos los archivos versionados; los blobs quedan verificados en `f968756` (§4) para que el auditor distinga ausencia en su copia de ausencia en Git.
- Discrepancia de la respuesta externa: la huella SHA-256 de `intakeLift.txt` en `Q-BLOCK-SCI-03-1` tiene 62 hex (truncada) y no coincide con la de 64 hex de `fuente.md` línea 32, pese a que la respuesta afirma coincidencia exacta (§4). Se conserva `fuente.md` como fuente autorizada; no se recalculó la huella localmente porque `Get-FileHash` fue denegado y no debe repetirse.
- Huecos que alimentan SCI-05 (datos faltantes, no hipótesis): presión de puerto y caudal de la misma sesión (`capacidad.csv` fila 10), medición de contorno completa y tolerancias de geometría (`incertidumbre.csv` línea 5), y campaña propia con combustible declarado (`incertidumbre.csv` línea 14).

## 9. Cobro de criterios de aceptación

1. **Registro del estado TCC-III** (acceso bloqueado, motored, combustible fuera del modelo): cubierto por `SCI-03-research.md` §1 (corregido C1: 403 fired, 404 motored e incompatibilidad de combustible separados), verificado cita por cita en §3 de este informe.
2. **Alternativas evaluadas con referencias y decisión**: §2 y §3 del informe de investigación (ocho alternativas con localizadores; corregidas C2–C3: vías de acceso al mismo banco y motored sin sustitución de fired); decisión de bloqueo fired con causa y continuación del motored como diagnóstico, confirmada en §7 de este informe.
3. **Sin inventar fuentes ni datos**: todas las referencias provienen del árbol de trabajo o de DOI ya citados por el repositorio; esta fase no añadió fuente ni dato nuevo; las correcciones solo separan causas y aclaran la relación entre vías de acceso.

Estado final: tarea documental completada; la evidencia portable para el auditor remoto queda registrada en §4 (blobs verificados en `f968756`, huellas atribuidas a la consulta externa con una discrepancia documentada en `intakeLift.txt`). La validación experimental de Dino2 sigue `NOT VALIDATED` para TCC-III y para todo motor. No se declara certificación científica.