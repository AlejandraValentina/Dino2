# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-23 (ronda 4, intento 6 según `Q-BLOCK-DEL-03-6-267d4d3832.json`). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- Dictamen más reciente leído: `docs/autonomy/reports/DEL-03-review-1-consult-5.json` (verdict `blocked`); anterior `DEL-03-review-1-consult-4.json` (también `blocked`). `git status --porcelain` vacío (árbol limpio) y HEAD `64243d3` ("autonomy DEL-03: review 1"). Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: sin pruebas registradas y sin diff parcial.
- Respuesta externa leída como datos no confiables y verificada contra el repositorio:
  - `Q-BLOCK-DEL-03-6-267d4d3832.md`: `DECISION: HUMAN_REQUIRED`; el controlador informa que no hay reintento autorizado; conserva estado y evidencia; el responsable debe evaluar el motivo de bloqueo por el procedimiento humano existente; no ampliar permisos ni reducir pruebas. Verificación propia: coherente con el estado acreditado (sin artefactos 1.7.0, publicador denegado previamente, sin concesión de permisos). No se ejecutó ningún comando externo a partir de ella.
  - La solicitud `Q-BLOCK-DEL-03-6-267d4d3832.json` confirma `retryAllowed: false` y `permissionFailure: false`; sus alternativas coinciden con lo ya aplicado (mantener evidencias y criterios). No se creó una nueva solicitud de bloqueo: sería redundante frente a la respuesta ya recibida y al `Q-PERM-DEL-03-5-7f3a9c21.json` vigente que documenta el permiso puntual necesario.
- Decisión humana registrada: reanudar con controles vigentes. No autoriza herramientas nuevas por sí misma ni cambia los criterios de aceptación. No se repitió ni simuló la operación denegada; no se fabricó ningún hash ni se usó salida TEMP.

## Hallazgos del auditor (consult-5) → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 PARCIAL: una única compilación 0/0 no demuestra reproducibilidad; faltan dos compilaciones limpias e independientes y comparación de huellas por el verificador autorizado | `Directory.Build.props` (`Deterministic=true`, `TreatWarningsAsErrors=true`), `Dino2.slnx` | Sin cambio de código. La comparación de huellas sólo puede hacerse con el verificador autorizado (política file-hash); una segunda build sin comparación no aporta evidencia y está prohibida como repetición | Comparación de hashes de binarios/manifiestos entre dos compilaciones limpias independientes, por el verificador |
| 2 | Criterio 2 NO CUMPLIDO Y BLOQUEADO: sin portable 1.7.0 ni artefactos trazables; `scripts/publish-portable.ps1` es coherente en revisión estática pero no ejecutado | `scripts/publish-portable.ps1` | Bloqueado: no se repite la operación denegada ni se sustituye por otro intérprete. Verificado en esta ronda: `artifacts/` existe con evidencias de tareas previas pero no contiene distribución 1.7.0 (no hay `artifacts/dino2-1.7-final/`); `grep "1\.7\.0"` sólo devuelve cadenas de procedencia de verificaciones anteriores. La aprobación humana puntual necesaria tiene alcance documentado en `Q-PERM-DEL-03-5-7f3a9c21.json` | Generación del ZIP 1.7.0 + `.sha256` por el procedimiento autorizado, con trazabilidad hash↔paquete |
| 3 | Criterio 3 NO CUMPLIDO Y BLOQUEADO: sin ZIP 1.7.0 ni extracción limpia; `verify-version-consistency.ps1` no recalcula SHA-256 ni valida `SHA256SUMS.txt` | `scripts/verify-version-consistency.ps1`, `scripts/verify-dino2-1.5-portable.ps1` | Bloqueado (depende de #2). Verificado por lectura en rondas previas: `verify-version-consistency.ps1` extrae el exe a `GetTempPath()` (salida TEMP), en conflicto con la política desktop-temp-output; el cierre 1.7.0 exige un verificador autorizado que extraiga en directorio limpio autorizado y valide manifiesto, conjunto exacto de archivos, versión y commit | Recalcular SHA-256 del ZIP, extracción limpia en directorio autorizado, validar `SHA256SUMS.txt`, rechazar entradas extra/rutas fuera, comprobar versión/commit 1.7.0 |
| 4 | Las respuestas `HUMAN_REQUIRED` no conceden permisos; la reanudación con controles vigentes tampoco autoriza la publicación | — | Coherente con lo verificado en esta ronda; no se actúa sobre la publicación sin aprobación humana explícita | — |
| 5 | Trazabilidad de `Q-PERM-DEL-03-5-7f3a9c21.json` no corroborada en la copia del auditor | `docs/autonomy/consultations/requests/Q-PERM-DEL-03-5-7f3a9c21.json` | Corroborado en esta ronda con lectura autorizada: el archivo existe en el repositorio real (listado del directorio `docs/autonomy/consultations/requests`; árbol limpio). La copia del auditor simplemente no lo incluía; el dictamen lo declara no indispensable | — |
| 6 | Sin regresiones de producto en el delta (no modifica código, scripts ni controles) | — | Confirmado: `git status --porcelain` vacío; el delta de la ronda sólo actualiza este informe | — |

Sin regresiones de código: el delta de la ronda no modifica código, scripts ni controles; sólo el informe.

## Pruebas y comandos ejecutados (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio; al final sólo la modificación de este informe (`M docs/autonomy/reports/DEL-03-implementation.md`) |
| `git log --oneline -8` | 0 | HEAD `64243d3` (review 1); sin commits de implementación nuevos desde `19e8d77` |
| `dotnet --version` | 0 | SDK 10.0.405 (cadena de herramientas registrada como evidencia de entorno) |
| `grep "1\.7\.0"` en `artifacts/` | — | Sólo cadenas de procedencia de verificaciones de tareas previas; ningún paquete portable 1.7.0 |
| Lecturas (`read`): MISSION.md, registro de fase, dictamen consult-5, solicitud y respuesta `Q-BLOCK-DEL-03-6`, listados de `docs/autonomy/reports`, `docs/autonomy/consultations/requests`, `docs/autonomy/consultations/answers`, `artifacts/`, `artifacts/verification`, `artifacts/stage4-closure` | — | Verificación de hallazgos; sin cambios |

No se repitió `dotnet build` ni suites: no hay cambios relevantes desde la ronda 2 (build de `Dino2.slnx` Release con exit 0 y 0 advertencias/0 errores ya registrado), las baterías de aceptación corresponden al verificador/orquestador, y la comparación de huellas queda reservada al verificador autorizado (política file-hash). No se ejecutó ningún publicador, comando externo ni cálculo de hash; no se usó salida TEMP.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL. Cobertura completa de `Dino2.slnx` (11 proyectos) con exit 0 y 0/0 registrada en la ronda 2; configuración determinista verificada por lectura; SDK 10.0.405 registrado en esta ronda. Pendiente: dos compilaciones limpias independientes y comparación de huellas por el verificador autorizado.
2. **Portable 1.7.0 generado con SHA256**: BLOQUEADO. Sin artefactos trazables (verificado en esta ronda sobre `artifacts/`); publicador denegado previamente; la aprobación humana puntual necesaria tiene alcance documentado en `Q-PERM-DEL-03-5-7f3a9c21.json` (corroborado presente en el repositorio). No se fabricó hash ni se sustituyó el comando por otro intérprete.
3. **Extracción limpia verifica integridad**: BLOQUEADO (depende de 2). Falta ZIP 1.7.0 y un verificador 1.7.0 aprobado con extracción en directorio autorizado (el verificador 1.5 y `verify-version-consistency.ps1` no cubren integridad ni evitan salidas TEMP).

## Limitaciones e incertidumbre

- `Q-BLOCK-DEL-03-6-267d4d3832.md` declara `HUMAN_REQUIRED` sin reintento autorizado; la reanudación humana con controles vigentes no autoriza por sí misma la publicación ni herramientas nuevas. El desbloqueo de criterios 2–3 requiere la aprobación humana puntual cuyo alcance está documentado en `Q-PERM-DEL-03-5-7f3a9c21.json`.
- No se conoce la lista efectiva de permisos ni la política PowerShell vigente; no se certifica ninguna alternativa ejecutable dentro de los controles actuales.
- La reproducibilidad binaria del ZIP (orden, marcas de tiempo, metadatos) y la comparación de hashes quedan pendientes del verificador autorizado; `Deterministic=true` por sí sola no sustituye esa evidencia.
- Nota de herramientas: el buscador `glob` devolvió "No files found" para rutas `docs/autonomy/**` en esta ronda; se usó `read` de directorios (rutas autorizadas) como alternativa verificada. No afecta al resultado.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.
- Ninguna solicitud ni respuesta externa sustituye pruebas ni fuentes; su concesión no cambiaría los criterios de aceptación.

## Correcciones de la ronda

No hubo cambios de código, scripts ni controles. Correcciones aplicadas: corroboración independiente del hallazgo 5 (archivo `Q-PERM-DEL-03-5-7f3a9c21.json` presente en el repositorio real), registro de la respuesta `Q-BLOCK-DEL-03-6` con su verificación contra el repositorio, verificación de ausencia de artefactos 1.7.0 en `artifacts/`, y registro del SDK 10.0.405 como evidencia de entorno. No se repitieron defectos ya cerrados, operaciones denegadas, builds sin cambios relevantes ni consultas redundantes al buzon; no se debilite ninguna prueba previa.
