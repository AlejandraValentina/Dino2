# DEL-03 — Build reproducible y portable 1.7.0 con integridad — Informe de implementación

Fecha: 2026-12-23. Rama de trabajo administrada por el orquestador; sin push.

## Estado de la ronda

- No existe dictamen de auditoría previo para DEL-03 (búsqueda `**/*DEL-03*` sin resultados) ni informe anterior de esta tarea; no hay hallazgos del auditor que corregir ni regresiones asociadas.
- Registro de fase `.git/dino2-autonomy/DEL-03-implement-phase-memory.json`: solo lecturas/búsquedas previas, sin pruebas registradas ni trabajo parcial en diff (`git status --porcelain` vacío al inicio de esta fase).
- Consulta externa Q-BLOCK-DEL-03-1-b401b5e677 leída como datos no confiables y verificada contra `scripts/publish-portable.ps1`: la decisión es `HUMAN_REQUIRED`; la invocación rechazada fue el publicador con `ExecutionPolicy Bypass`. La respuesta indica no repetir esa orden ni reproducirla bajo otro intérprete/mecanismo, y confirmar una ruta de publicación autorizada o solicitar permiso mínimo explícito. La propuesta es consistente con el script (que exige árbol Git limpio, `dotnet publish` autocontenido win-x64, runtime 10.0.15 y genera ZIP + SHA256). No se ejecutó el publicador.

## Archivos revisados (sin modificación de código)

- `Directory.Build.props`: `VersionPrefix=1.7.0`, `TargetFramework=net10.0`, `TreatWarningsAsErrors=true`, `Deterministic=true`. Ya cumple los requisitos de versión y determinismo para 1.7.0.
- `scripts/publish-portable.ps1`: publicador local existente para el portable (build Release autocontenido, manifiesto `RELEASE.json`, `SHA256SUMS.txt`, ZIP y `.sha256`). Su ejecución requiere autorización bajo la política PowerShell vigente; queda pendiente (ver Limitaciones).
- `scripts/verify-dino2-1.5-portable.ps1` y afines: verificadores de versiones anteriores; no hay verificador específico 1.7.0 en el repositorio.

## Pruebas y comandos ejecutados (exit real registrado)

| Comando | Exit | Resultado |
|---|---|---|
| `git status --porcelain` | 0 | Árbol limpio al inicio y tras la build (sin artefactos rastreados). |
| `git log --oneline -5` | 0 | HEAD `40be395` (OPT-05 review 1). |
| `dotnet --version` | 0 | SDK 10.0.405 (.NET 10 disponible). |
| `dotnet build src/Dino2.Desktop -c Release --nologo` | 0 | Compilación correcta: 0 Advertencia(s), 0 Errores. Proyectos: Dino2.Core, Dino2.Storage, Dino2.Desktop (net10.0-windows). Duración ~21 s. |

No se ejecutaron suites de pruebas: la tarea afecta solo a build/empaquetado; el orquestador ejecutará las suites de aceptación requeridas tras la auditoría. No se repitieron builds ni baterías sin cambios relevantes.

## Evidencia por criterio de aceptación

1. **Build Release reproducible 0 advertencias/0 errores**: PARCIAL. Build Release verificado una vez con exit 0 y 0/0. La reproducibilidad binaria (dos compilaciones limpias independientes con hashes idénticos) requiere comparar huellas mediante el verificador autorizado; no se fabricaron SHA-256 ni se usaron otros intérpretes para hashear.
2. **Portable 1.7.0 generado con SHA256**: BLOQUEADO. El publicador `scripts/publish-portable.ps1` fue rechazado Previously con `ExecutionPolicy Bypass`; según la consulta y la política operativa no debe repetirse ni reintentarse bajo otro mecanismo. No existe en el repositorio una ruta de publicación alternativa expresamente autorizada para DEL-03.
3. **Extracción limpia verifica integridad**: BLOQUEADO (depende del criterio 2). No hay ZIP 1.7.0 que extraer ni verificador 1.7.0 aprobado.

## Limitaciones e incertidumbre

- La publicación portable exige permiso mínimo explícito bajo la política PowerShell vigente (sin Bypass ni cambios globales), según la respuesta externa verificada. El permiso concedido por la decisión humana no autoriza herramientas nuevas por sí misma ni cambia criterios de prueba; para reanudar se necesita confirmación de una ruta de publicación existente autorizada o concesión del permiso mínimo al publicador local de DEL-03 (script revisado, directorios de entrada/salida `artifacts/`, procesos hijos `dotnet publish`).
- No se conoce la lista efectiva de permisos; por eso no se certifica una alternativa ejecutable dentro de los controles actuales.
- La reproducibilidad binaria del ZIP (orden, marcas de tiempo, metadatos) y la comparación de hashes de binarios/manifiestos quedan pendientes del verificador autorizado.
- Validación científica: no aplica a esta tarea; no se declara validación física sin mediciones.

## Correcciones de la ronda

Ninguna: no hubo hallazgos de auditor previos ni trabajo parcial que corregir. Esta fase solo verificó el build y documentó el estado; no se modificaron controles, pruebas ni informes ajenos.
