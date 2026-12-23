# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-23 (ronda 3). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- Dictamen más reciente leído: `docs/autonomy/reports/DEL-03-review-1-consult-4.json` (verdict `blocked`), además del anterior `DEL-03-review-1-consult-1.json`. Informe de la ronda 2 conservado; `git status --short` vacío (árbol limpio) y HEAD `c5d06ca` ("autonomy DEL-03: review 1"). Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: sin pruebas registradas y sin diff parcial.
- Respuestas externas leídas como datos no confiables y verificadas contra el repositorio:
  - `Q-BLOCK-DEL-03-5-2857e215b4.md`: `DECISION: HUMAN_REQUIRED`, sin reintento autorizado; conserva estado y evidencia. Coherente con lo verificado.
  - `Q-PERM-DEL-03-5-7f3a9c21.md`: la consulta no puede otorgar la autorización; define el alcance máximo de la aprobación humana puntual necesaria (ejecución única del publicador revisado sólo para 1.7.0, política vigente sin `Bypass`, salidas confinadas a `artifacts/dino2-1.7-final/distribucion`, verificación por medios ya autorizados). Coherente con el bloqueo acreditado (denegación ACP previa del publicador con `ExecutionPolicy Bypass`).
  - `Q-PERM-DEL-03-publish.md`: datos contradictorios — cabecera `HUMAN_REQUIRED`; cuerpo menciona una ejecución única bajo la política vigente sin `Bypass`, pero añade que la respuesta no modifica la lista de herramientas permitidas y que si la ACP sigue denegando no se repita por otra vía. Según la instrucción de la ronda, no se ejecutaron comandos externos a partir de ella; la contradicción queda registrada como incertidumbre.
- Decisión humana registrada: reanudar con controles vigentes. No autoriza herramientas nuevas por sí misma ni cambia los criterios de aceptación. No se repitió ni simuló la operación denegada; no se fabricó ningún hash.
- Verificación propia de la trazabilidad (hallazgo 5 de consult-4): la solicitud `docs/autonomy/consultations/requests/Q-PERM-DEL-03-5-7f3a9c21.json` existe en el repositorio (árbol limpio, archivo rastreado). Hallazgo resuelto con evidencia; una solicitud no equivale a una concesión.

## Hallazgos del auditor (consult-4) → archivo → corrección → caso de regresión

| # | Hallazgo | Archivo | Corrección de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Criterio 1 PARCIAL: una única compilación de `Dino2.slnx` no demuestra reproducibilidad; faltan dos builds limpios e independientes y comparación de huellas por el verificador autorizado | `Directory.Build.props` (`Deterministic=true`, `TreatWarningsAsErrors=true`), `Dino2.slnx` (11 proyectos verificados por lectura) | Sin cambio de código. La comparación de huellas sólo puede hacerse con el verificador autorizado (política file-hash); una segunda build sin comparación no aporta evidencia y está prohibida como repetición | Comparación de hashes de binarios/manifiestos entre dos compilaciones limpias independientes, por el verificador |
| 2 | Criterio 2 NO CUMPLIDO Y BLOQUEADO: `scripts/publish-portable.ps1` existe y es coherente (verificado por lectura: árbol limpio, `dotnet publish` win-x64 autocontenido runtime 10.0.15, `RELEASE.json`, `SHA256SUMS.txt`, ZIP y `.sha256` en `artifacts/`), pero no se ejecutó | `scripts/publish-portable.ps1` | Bloqueado: no se repite la operación denegada ni se sustituye por otro intérprete. La aprobación humana puntual requerida tiene alcance documentado en Q-PERM-DEL-03-5. No hay artefactos 1.7.0 (`glob artifacts/**` sin resultados) | Generación del ZIP 1.7.0 + `.sha256` por el procedimiento autorizado, con trazabilidad hash↔paquete |
| 3 | Criterio 3 NO CUMPLIDO: sin ZIP 1.7.0 ni verificación de extracción limpia; `verify-version-consistency.ps1` no recalcula SHA-256 ni valida `SHA256SUMS.txt` | `scripts/verify-version-consistency.ps1`, `scripts/verify-dino2-1.5-portable.ps1` | Bloqueado (depende de #2). additionally verificado por lectura: `verify-version-consistency.ps1` extrae el exe a `GetTempPath()` (salida TEMP), en conflicto con la política desktop-temp-output; el cierre 1.7.0 exige un verificador autorizado que extraiga en un directorio limpio autorizado y valide manifiesto, conjunto exacto de archivos, versión y commit | Recalcular SHA-256 del ZIP, extracción limpia en directorio autorizado, validar `SHA256SUMS.txt`, rechazar entradas extra/rutas fuera, comprobar versión/commit 1.7.0 |
| 4 | Las respuestas `HUMAN_REQUIRED` no conceden permisos; la reanudación con controles vigentes tampoco autoriza la publicación | — | Coherente con lo verificado; la ronda registra la contradicción de Q-PERM-DEL-03-publish y no actúa sobre ella sin aprobación humana explícita | — |
| 5 | Trazabilidad débil: la solicitud Q-PERM-DEL-03-5 no aparece en la copia del auditor | `docs/autonomy/consultations/requests/Q-PERM-DEL-03-5-7f3a9c21.json` | Resuelto: el archivo existe en el repositorio (verificado por lectura; árbol limpio) | — |

Sin regresiones de código: el delta de la ronda no modifica código, scripts ni controles; sólo el informe.

## Pruebas y comandos ejecutados (exit real registrado)

| Comando/acción | Exit | Resultado |
|---|---|---|
| `git status --short` | 0 | Árbol limpio al inicio y al final de la ronda |
| `git log --oneline -8` | 0 | HEAD `c5d06ca` (review 1); sin commits de implementación nuevos desde `a07d59c` |
| `glob artifacts/**` | — | Sin archivos: no hay artefactos previos trazables a 1.7.0 |
| Lecturas (`read`): dictámenes consult-1/consult-4, respuestas Q-BLOCK-DEL-03-5, Q-PERM-DEL-03-5, Q-PERM-DEL-03-publish, `scripts/publish-portable.ps1`, `scripts/verify-version-consistency.ps1`, `Directory.Build.props`, `Dino2.slnx` | — | Verificación de hallazgos; sin cambios |

No se repitió `dotnet build` ni suites: no hay cambios relevantes desde la ronda 2 (build de `Dino2.slnx` Release con exit 0 y 0 advertencias/0 errores ya registrado), las baterías de aceptación corresponden al verificador/orquestador, y la comparación de huellas queda reservada al verificador autorizado (política file-hash). No se ejecutó ningún publicador ni comando externo.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL. Cobertura completa de `Dino2.slnx` (11 proyectos) con exit 0 y 0/0 registrada en la ronda 2; configuración determinista verificada por lectura. Pendiente: dos compilaciones limpias independientes y comparación de huellas por el verificador autorizado.
2. **Portable 1.7.0 generado con SHA256**: BLOQUEADO. Sin artefactos trazables; publicador denegado previamente; la aprobación humana puntual necesaria tiene alcance documentado (Q-PERM-DEL-03-5) y la respuesta Q-PERM-DEL-03-publish es contradictoria y no autorizada por sí misma. No se fabricó hash ni se sustituyó el comando por otro intérprete.
3. **Extracción limpia verifica integridad**: BLOQUEADO (depende de 2). Falta ZIP 1.7.0 y un verificador 1.7.0 aprobado con extracción en directorio autorizado (el verificador 1.5 y `verify-version-consistency.ps1` no cubren integridad ni evitan salidas TEMP).

## Limitaciones e incertidumbre

- Contradicción registrada en Q-PERM-DEL-03-publish: cabecera `HUMAN_REQUIRED` frente a un cuerpo que menciona ejecución única; la propia respuesta dice no modificar la lista de herramientas permitidas y no repetir por otra vía si la ACP deniega. No se ejecutó nada sobre esa base.
- No se conoce la lista efectiva de permisos ni la política PowerShell vigente; no se certifica ninguna alternativa ejecutable dentro de los controles actuales.
- La reproducibilidad binaria del ZIP (orden, marcas de tiempo, metadatos) y la comparación de hashes quedan pendientes del verificador autorizado; `Deterministic=true` por sí sola no sustituye esa evidencia.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.
- Ninguna solicitud ni respuesta externa sustituye pruebas ni fuentes; su concesión no cambiaría los criterios de aceptación.

## Correcciones de la ronda

No hubo cambios de código, scripts ni controles. Correcciones aplicadas: verificación de trazabilidad del hallazgo 5 (archivo presente), registro de las tres respuestas externas con su verificación, alcance exacto de la aprobación humana necesaria para desbloquear criterios 2–3, y nota del conflicto de salida TEMP del verificador de consistencia. No se repitieron defectos ya cerrados, operaciones denegadas ni builds sin cambios relevantes; no se debilite ninguna prueba previa.