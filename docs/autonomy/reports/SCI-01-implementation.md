# SCI-01 · Informe de implementación

Rol: ingeniero. Fecha: 2026-12-19. Tarea `SCI-01` (stream `science`, sin dependencias).

## 1. Resultado

- Documento de inventario científico: `docs/autonomy/reports/SCI-01-research.md` (existente, commit `0bfa741` «autonomy SCI-01: research»).
- Esta fase verificó que el documento cumple los tres criterios de aceptación y que sus referencias resuelven en el árbol de trabajo. No modificó producto, solver, pruebas, ejemplos ni el propio inventario.

## 2. Criterios de aceptación — verificación

1. **Tabla por capacidad:** §2 del inventario usa las categorías predeterminada / alternativa / experimental / bloqueada / no implementada, con evidencia por capacidad. Cumple.
2. **Clasificación por fenómeno:** §3 clasifica cada fenómeno en implementación / verificación numérica / validación experimental con referencia de evidencia; ningún fenómeno alcanza validación experimental. Cumple.
3. **Sin casos declarados validados:** §11 declara todos los motores `NOT VALIDATED`/`RESTRICTED`. Contrastado contra `README.md` (etapa 3: `13 FAILED / 177 NOT VALIDATED / 0 VALIDATED`) y `evidence/experimental-validation-13/capacidad.csv` (veredictos solo `NOT VALIDATED`/`RESTRICTED`). Cumple.

## 3. Comprobaciones ejecutadas en esta sesión (solo lectura)

- Git: `git status --short` (árbol limpio), `git branch --show-current` (`autonomous/work/sci-01`), `git rev-parse --short HEAD` (`0bfa741`), `git log --oneline -5`.
- Buzón de consultas: glob `docs/autonomy/consultations/**/*` vacío → sin solicitudes ni respuestas externas al inicio de la fase. Ninguna duda técnica requirió consulta externa (todo resuelto con evidencia local del repositorio), por lo que no se escribió request.
- Verificación de referencias del inventario (glob/read/grep):
  - `evidence/experimental-validation-13/capacidad.csv`: veredictos solo `NOT VALIDATED`/`RESTRICTED` (X30, TCC-III, Greeves, Eindhoven, RSA125, LJ465Q, etc.).
  - `README.md` línea 3: «13 FAILED / 177 NOT VALIDATED / 0 VALIDATED».
  - `Directory.Build.props`: `VersionPrefix 1.7.0`.
  - `src/Dino2.Core/Combustion/`: 4 archivos (`TwoZoneThermodynamics.cs`, `ConfinedFlameGeometry.cs`, `EntrainmentTwoZoneCoupler.cs`, `EntrainmentMassState.cs`).
  - `evidence/dino2-1.7-entrainment/VELOCIDAD-LAMINAR.md` y `verify-C1-C2-full.log`: rechazo explícito fuera de dominio a `Tu=750 K`; MATRIZ E08 confirmada en `MATRIZ-LIMITACIONES.csv` fila E08 («REFERENCIA INCOMPLETA; REPRESENTATIVO NO ACEPTADO POR DOMINIO»).
  - Existencia de los directorios de evidencia citados: `experimental-validation-13`, `dino2-1.7-entrainment`, `stage16-final-r3`, `real-engines`, `dino2-1.3-final-consolidation`.

## 4. Pruebas ejecutadas

- Ninguna prueba de software: la tarea es documental y no modifica `src/`, `tests/`, ejemplos ni ecuaciones. La verificación numérica citada en el inventario proviene de evidencia ya documentada en el repositorio (`evidence/dino2-1.7-entrainment/REGRESION.md`, `verify-C1-C2-full.log`, `evidence/stage16-final-r3/`), no reejecutada en esta sesión.
- Nota de permisos: el comando agrupado previo `git status --short; git log --oneline -1; dotnet --version` fue rechazado (ACP stopReason cancelled). En el reintento se usaron solo consultas Git de lectura agrupadas y herramientas de lectura/edición (read/glob/grep); `dotnet` no se invocó en esta sesión.

## 5. Archivos modificados

- `docs/autonomy/reports/SCI-01-implementation.md` (este informe). Ningún otro archivo modificado en esta fase.

## 6. Limitaciones e incertidumbre

- No se reejecutaron build ni suites en esta sesión (tarea documental; `dotnet` no invocado tras la denegación previa de permisos). El inventario no afirma resultados numéricos nuevos.
- La verificación numérica del inventario es reproducción de evidencia documentada en el repositorio, no reejecución independiente en esta sesión.
- La validación experimental sigue abierta (`0 VALIDATED`); ningún caso se declara validado.
- El límite de 750 K y el punto 2T representativo no aceptado (MATRIZ E08) permanecen como bloqueos documentados; esta tarea no los resuelve.

## 7. Entrega a tareas siguientes

- SCI-01 es la base de SCI-05 (plan científico reproducible) y de SCI-02/03/04 (X30, TCC-III, Blair/entrainment), según §9 del inventario.