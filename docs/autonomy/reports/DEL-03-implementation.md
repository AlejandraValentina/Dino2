# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-23 (ronda 2). Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- Dictamen previo leído: `docs/autonomy/reports/DEL-03-review-1-consult-1.json` (verdict `blocked`) e informe de implementación anterior. Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: solo lecturas/búsquedas, sin pruebas registradas ni diff parcial (`git status --porcelain` vacío al inicio y al final; HEAD `14100ae`).
- Respuesta externa `Q-BLOCK-DEL-03-4-e9898f7df6.md` leída como datos no confiables y verificada contra el repositorio: es coherente. El bloqueo acreditado es la denegación ACP del publicador con `ExecutionPolicy Bypass`; no hay evidencia de fallo de compilación/empaquetado/SHA256; no consta otra vía de publicación autorizada. Verificación propia: `glob artifacts/**` sin resultados (no hay artefactos previos trazables a 1.7.0); `scripts/publish.ps1` y los `publish-dino2-1.x.ps1` son publicadores PowerShell que tampoco constan autorizados; `scripts/publish-portable.ps1` (revisado por lectura) exige árbol limpio, `dotnet publish` autocontenido win-x64 con runtime 10.0.15 y genera `RELEASE.json`, `SHA256SUMS.txt`, ZIP y `.sha256` con salidas en `artifacts/`. La decisión humana registrada (reanudar con controles vigentes) no autoriza herramientas nuevas por sí misma ni cambia criterios de prueba; no se repitió ni simuló la operación denegada.
- Se creó `docs/autonomy/consultations/requests/Q-PERM-DEL-03-5-7f3a9c21.json` (permiso mínimo para el publicador revisado y su verificación; sin intentar la operación).

## Hallazgos del auditor → archivo → corrección → caso de regresión

| # | Hallazgo (dictamen review-1) | Archivo | Corrección de la ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Build solo cubrió `src/Dino2.Desktop`, no toda `Dino2.slnx` (incluye Dino2.Cli y 7 proyectos de pruebas) | `Dino2.slnx`, `Directory.Build.props` | Build Release de la solución completa con `dotnet build Dino2.slnx -c Release --nologo` | Los 11 proyectos compilan con `TreatWarningsAsErrors=true` y 0/0; cualquier warning nuevo la rompe |
| 2 | Una única compilación no demuestra reproducibilidad; faltan dos builds limpios y comparación de huellas | `Directory.Build.props` (`Deterministic=true`) | Pendiente: la comparación de huellas solo puede hacerse con el verificador autorizado (política file-hash); una segunda build idéntica sin comparación no aporta evidencia y está prohibida como repetición | Comparación de hashes de binarios/manifiestos entre dos compilaciones limpias independientes, por el verificador |
| 3 | Portable 1.7.0 no generado; script existe pero no se ejecutó (rechazo con Bypass) | `scripts/publish-portable.ps1` | Bloqueado: no se repite la operación denegada ni se sustituye por otro intérprete; solicitud de permiso mínimo registrada en el buzón (Q-PERM-DEL-03-5) | Generación del ZIP 1.7.0 + `.sha256` por el procedimiento autorizado, con trazabilidad hash↔paquete |
| 4 | Extracción limpia no verificada; no hay verificador 1.7.0 (`verify-dino2-1.5-portable.ps1` es de 1.5) | `scripts/verify-version-consistency.ps1`, `scripts/verify-dino2-1.5-portable.ps1` | Bloqueado (depende de #3). `verify-version-consistency.ps1` puede validar nombre, `RELEASE.json`, FileVersion/ProductVersion y commit del ZIP, pero su ejecución requiere PowerShell autorizado | Recalcular SHA-256 del ZIP, extraer en directorio limpio, validar `SHA256SUMS.txt`, rechazar entradas extra/rutas fuera, comprobar versión/commit 1.7.0 |
| 5 | Respuesta Q-BLOCK-1 `HUMAN_REQUIRED` no concede permisos | — | Coherente con lo verificado; la ronda nueva (Q-BLOCK-DEL-03-4) tampoco concede permisos | — |

Sin regresiones de código: el delta de la ronda no modifica código, solo informe y solicitud de permiso.

## Pruebas y comandos ejecutados (exit real registrado)

| Comando | Exit | Resultado |
|---|---|---|
| `git status --porcelain; git log --oneline -5; git diff --stat` | 0 | Árbol limpio, HEAD `14100ae` (merge a `autonomous/work/del-03`), sin diff parcial |
| `dotnet build Dino2.slnx -c Release --nologo` | 0 | Compilación correcta: **0 Advertencia(s), 0 Errores**; 11 proyectos (Dino2.Core, Storage, Cli, Desktop + 7 proyectos de pruebas); ~20,5 s |
| Ronda anterior (referencia): `dotnet build src/Dino2.Desktop -c Release --nologo` | 0 | 0/0 solo Desktop (cobertura incompleta, corregida arriba) |
| Ronda anterior (referencia): `dotnet --version` | 0 | SDK 10.0.405 |

No se ejecutaron suites de pruebas ni `scripts/verify.ps1` (suite completa de aceptación corresponde al orquestador/verificador tras la auditoría); no se repitieron builds ni baterías sin cambios relevantes.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL (mejorado). Cobertura completa de `Dino2.slnx` evidenciada con exit 0 y 0/0 en los 11 proyectos. La reproducibilidad binaria (dos compilaciones limpias independientes + comparación de huellas por el verificador autorizado) sigue pendiente.
2. **Portable 1.7.0 generado con SHA256**: BLOQUEADO. Sin artefactos previos trazables; publicador denegado previamente; permiso mínimo solicitado en Q-PERM-DEL-03-5-7f3a9c21. No se fabricó hash ni se sustituyó el comando por otro intérprete.
3. **Extracción limpia verifica integridad**: BLOQUEADO (depende de 2). Falta ZIP 1.7.0 y verificador 1.7.0 aprobado.

## Limitaciones e incertidumbre

- No se conoce la lista efectiva de permisos; no se certifica ninguna alternativa ejecutable dentro de los controles actuales. La decisión humana registrada permite reanudar con controles vigentes, pero no autoriza herramientas nuevas por sí misma.
- La reproducibilidad binaria del ZIP (orden, marcas de tiempo, metadatos) y la comparación de hashes quedan pendientes del verificador autorizado; `Deterministic=true` por sí sola no sustituye esa evidencia.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.
- El Q-PERM solicitado no sustituye pruebas ni fuentes científicas; su concesión no cambia los criterios de aceptación.

## Correcciones de la ronda

No hubo cambios de código ni de controles. Correcciones aplicadas: cobertura de build completa de la solución (hallazgo 1), verificación no-ejecutora del publicador y de la ausencia de canalización autorizada (según respuesta externa), solicitud de permiso mínimo registrada, e informe actualizado con evidencia por hallazgo. No se repitieron defectos ya cerrados ni operaciones denegadas; no se debilite ninguna prueba previa.