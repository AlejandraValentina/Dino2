# SCI-03 · Informe de implementación — Revisión de acceso TCC-III y alternativas

Rol: ingeniero. Fecha: 2026-12-20. Tarea `SCI-03` (stream `science`, depende de `SCI-01`).

Alcance: verificar el informe de investigación `SCI-03-research.md` contra el árbol de trabajo, registrar comandos y resultados, y documentar archivos, pruebas y limitaciones. Tarea documental: no se modificó código, ni controles, ni pruebas previas; no se hizo push.

## 1. Estado del checkpoint y de git

- Checkpoint de fase previa (`.git/dino2-autonomy/SCI-03-research-phase-memory.json`, leído con la herramienta read dentro del proyecto): solo lecturas/búsquedas y una escritura + una edición del informe de investigación (2026-12-20 20:07–20:09 UTC); sin pruebas registradas. La fase de investigación quedó completa en su entregable; esta sesión retoma sin repetir trabajo.
- Comandos de Git de lectura ejecutados (agrupados, solo lectura):
  - `git status --short` → sin entradas (árbol limpio).
  - `git branch --show-current` → `autonomous/work/sci-03`.
  - `git log --oneline -5` → HEAD `07267dd` «autonomy SCI-03: research», precedido de `a4db4a7` (SCI-02 review 1), `6905949` (SCI-02 implementation 1), `069d370` (SCI-02 research), `e21ec6b` (merge).
  - `git diff --stat` → vacío (sin cambios sin confirmar).
- No hay trabajo parcial pendiente: el único entregable de la fase anterior es `SCI-03-research.md`, ya versionado en `07267dd`.

## 2. Verificación de las citas del informe de investigación

Todas las referencias citadas por `SCI-03-research.md` se comprobaron contra el árbol de trabajo (read/grep). Resultado: **las citas son exactas; no fue necesaria ninguna corrección del informe de investigación**.

| Cita del informe | Comprobación | Resultado |
|---|---|---|
| `docs/validacion-experimental.md` línea 9 (TCC-III fired, DOI 10.7302/Z2H41PCD, metano/propano, HTTP 403, prohibición de asignar iso-octano) | read líneas 1–30 | Coincide; línea 9 confirma los cuatro puntos |
| `docs/validacion-experimental.md` líneas 10–13 (ETRF, Cruccolini, Yang, Darmstadt) y línea 14 (Metghalchi–Keck) | read líneas 1–30 | Coincide |
| `docs/validacion-experimental.md` §«Datos mínimos de un caso elegible» | read línea 18 | Existe como criterio mínimo |
| `docs/validacion-experimental.md` línea 3 (no se declara validación experimental) | read | Coincide |
| `docs/etapa16-calibracion.md` línea 28 (403/Cloudflare, PIV no observable 0D/1D) | grep `403\|Cloudflare` | Coincide |
| `docs/informe-4t.md` línea 116 (TCC-III identificada sin descarga, 403; ROTAX 912 S) | grep `TCC-III\|ROTAX` | Coincide |
| `evidence/experimental-validation-13/tcc-iii/fuente.md` (commit `8bba57f…`, 404 DOI motored, pico 18,2665 bar a 358,5° vs tabla A2 18,10 bar/358,6°, DOIs 10.2516/ogst/2015028 y 10.2516/ogst/2017036, huellas SHA-256, veredicto NOT VALIDATED) | read completo (33 líneas) | Coincide en líneas 3, 7, 9, 13–24, 25, 29–33 |
| `capacidad.csv` filas 9–10 (TCC-III B, NOT VALIDATED, «sobreestima pico…», «depósitos ideales; recuperar presión de puerto y caudal de la misma sesión») | read completo | Coincide |
| `calidad.csv` filas 18–19 (`BENCH-4T-004, TCCIII-Motored, B`; `BENCH-4T-005, TCCIII-Fired, D`) | read completo | Coincide |
| `incertidumbre.csv` líneas 2–8 (muestreo 0,5°, desviaciones intertanda, σ 16 kPa, 3,50 g/s σ 0,02, contorno/Cd sin probabilidad, discrepancia no atribuida) y línea 14 (fired: planificar otra campaña, propano o metano con coeficientes propios) | read completo | Coincide |
| `SCI-01-research.md` línea 160 (TCC-III fired como bloqueo) y líneas 106, 169 | read completo | Coincide |
| `INVENTARIO.md` líneas 34 y 45 (TCC-III 403, solo motored, combustible fuera del modelo) | read completo | Coincide |
| `THIRD-PARTY-NOTICES.md` §3–4 (§3 línea 51: TCC-III/ICengines commit; §3 líneas 57–58 y §4 línea 74: licencia ICengines no verificada) | read líneas 40–84 | Coincide; numeración de secciones correcta |
| `docs/biblioteca-validacion.md` línea 17 (pestaña Validación compara presión de arrastre TCC-III) | read líneas 14–17 | Coincide |
| `src/Dino2.Storage/ExperimentalValidation.cs` líneas 34–43 (caso `tcc-iii`, huella `DF6802…DA8`, 1440 muestras 0–719,5° paso 0,5°) y 100–109 (escenarios adiabático, pared exterior 310,05 K, Cd 0,60/0,80) | read líneas 30–114 | Coincide; la huella del código coincide con la de `fuente.md` línea 30 |
| `Q-DEL-01-LIC-01-7d41c9a3e8.md` línea 17 (licencia ICengines NO VERIFICADA) | read completo | Coincide |
| Buzón con 16 respuestas disponibles | glob `docs/autonomy/**/*` | 16 archivos `.md` en `answers/`; ninguna consulta de esta tarea |

## 3. Archivos modificados en esta fase

- Creado: `docs/autonomy/reports/SCI-03-implementation.md` (este informe).
- No modificado: `SCI-03-research.md` (todas sus citas verificadas; no hubo correcciones que documentar), ningún archivo de `src/`, `tests/`, `evidence/` ni `docs/` de producto.

## 4. Comandos y pruebas ejecutados

- Verificación de comandos (sección 1): `git status --short`, `git branch --show-current`, `git log --oneline -5`, `git diff --stat` — todos de solo lectura, agrupados en una invocación; resultados arriba.
- Verificación documental (sección 2): herramientas read/grep sobre los localizadores citados; ninguna consulta de red.
- **No se ejecutaron build ni suites**: la tarea es documental y no hay cambios en `src/` ni `tests/`; repetir baterías o builds sin cambios relevantes está descartado por las instrucciones de la fase. La verificación numérica del contraste TCC-III motored proviene de evidencia ya registrada (`INVENTARIO.md`, `evidence/dino2-1.7-entrainment/REGRESION.md`, `evidence/stage16-final-r3/README.md`) y no se reejecuta aquí.
- No se escribió request de consulta: las dudas de esta tarea se resuelven con evidencia local (informe de investigación verificado y respuestas de licencia `Q-DEL-01-LIC-01`/`Q-DEL-01-LIC-02` ya emitidas). No se solicitó permiso nuevo: ninguna operación de esta fase requirió algo no autorizado.

## 5. Decisión registrada (de la investigación, verificada en esta fase)

- **TCC-III fired: BLOQUEADA con causa doble** — acceso Deep Blue HTTP 403/Cloudflare documentado en tres documentos del repositorio y registro DOI motored 404; además el combustible (metano/propano) está fuera del dominio iso-octano implementado, con prohibición de sustitución. Ninguna de las ocho alternativas evaluadas entrega, con derechos verificados y observables suficientes, un conjunto fired reproducible para el modelo.
- **TCC-III motored: CONTINUAR como diagnóstico** — contraste de arrastre ya implementado (`ExperimentalValidation.CompareTcc`), veredicto `NOT VALIDATED` conservado; sirve para bombeo/pseudoaire y sensibilidad de Cd/fricción térmica, no para validar combustión ni potencia.
- El bloqueo es de la validación experimental fired, no de la tarea completa; la tarea documental queda cumplida con el registro y la decisión.

## 6. Limitaciones e incertidumbre

- El 403/404 no se re-verifica en esta sesión: los comandos permitidos excluyen red; se registra como estado vigente documentado por fases anteriores, no como medición nueva.
- La licencia de los datos ICengines sigue **NO VERIFICADA** (`THIRD-PARTY-NOTICES.md` §4; `Q-DEL-01-LIC-01`): los datos se usan solo como evidencia interna de validación, separados del paquete comercial.
- La verificación de esta fase es documental (localizadores y citas); no reejecuta el solver ni re-digitaliza datos. Los valores numéricos citados (pico 18,2665 bar, σ 16 kPa, 3,50 g/s) provienen de la evidencia versionada.
- Huecos que alimentan SCI-05 (datos faltantes, no hipótesis): presión de puerto y caudal de la misma sesión (`capacidad.csv` fila 10), medición de contorno completa y tolerancias de geometría (`incertidumbre.csv` línea 5), y campaña propia con combustible declarado (`incertidumbre.csv` línea 14).

## 7. Cobro de criterios de aceptación

1. **Registro del estado TCC-III** (acceso bloqueado, motored, combustible fuera del modelo): cubierto por `SCI-03-research.md` §1, verificado cita por cita en §2 de este informe.
2. **Alternativas evaluadas con referencias y decisión**: §2 y §3 del informe de investigación (ocho alternativas con localizadores); decisión de bloqueo fired con causa y continuación del motored como diagnóstico, confirmada en §5 de este informe.
3. **Sin inventar fuentes ni datos**: todas las referencias provienen del árbol de trabajo o de DOI ya citados por el repositorio; esta fase no añadió fuente ni dato nuevo.

Estado final: tarea documental completada; la validación experimental de Dino2 sigue `NOT VALIDATED` para TCC-III y para todo motor. No se declara certificación científica.