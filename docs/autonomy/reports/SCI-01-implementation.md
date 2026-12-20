# SCI-01 · Informe de implementación

Rol: ingeniero. Fecha: 2026-12-19 (fase de reanudación y corrección de observaciones). Tarea `SCI-01` (stream `science`, sin dependencias).

## 1. Resultado

- Documento de inventario científico: `docs/autonomy/reports/SCI-01-research.md` (commit `0bfa741` «autonomy SCI-01: research»; conservado).
- Esta fase reanudó el trabajo retenido por el corte previo (ACP stopReason cancelled en la lectura de `SCI-01-research.md`): la lectura se completó con la herramienta de lectura del agente, se conservaron todos los hallazgos científicos y se corrigieron las observaciones desactualizadas del estado del entorno (ver §4).
- No se modificó producto, solver, pruebas, ejemplos ni ecuaciones.

## 2. Criterios de aceptación — verificación

1. **Tabla por capacidad:** §2 del inventario usa las categorías predeterminada / alternativa / experimental / bloqueada / no implementada, con evidencia por capacidad. Cumple.
2. **Clasificación por fenómeno:** §3 clasifica cada fenómeno en implementación / verificación numérica / validación experimental con referencia de evidencia; ningún fenómeno alcanza validación experimental. Cumple.
3. **Sin casos declarados validados:** §11 declara todos los motores `NOT VALIDATED`/`RESTRICTED`. Recontrastado en esta sesión contra `README.md` línea 3 («13 FAILED / 177 NOT VALIDATED / 0 VALIDATED») y `evidence/experimental-validation-13/capacidad.csv` (veredictos solo `NOT VALIDATED`/`RESTRICTED`, 16 filas con veredicto). Cumple.

## 3. Comprobaciones ejecutadas en esta sesión

- Git (solo lectura, comandos simples): `git status --short` (árbol limpio), `git branch --show-current` (`autonomous/work/sci-01`), `git log --oneline -8` (HEAD `945c7ff`, merge del orquestador), `git show --stat 945c7ff` (solo `tools/autonomy/controller.cjs` y `controller.test.cjs`).
- Buzón de consultas: glob `docs/autonomy/consultations/**/*` vacío → sin solicitudes ni respuestas externas al inicio de la fase. Ninguna duda técnica requirió consulta externa (todo resuelto con evidencia local), por lo que no se escribió request.
- Toolchain: `dotnet --version` → `10.0.405` (.NET 10 disponible; no se invoca build/pruebas por ser tarea documental).
- Verificación de referencias del inventario (glob/read/grep):
  - `evidence/experimental-validation-13/capacidad.csv`: veredictos solo `NOT VALIDATED`/`RESTRICTED` (X30, TCC-III, Greeves, Eindhoven, RSA125, LJ465Q, Aprilia, Darmstadt, UMP/USQ, etc.).
  - `README.md` línea 3: «13 FAILED / 177 NOT VALIDATED / 0 VALIDATED».
  - `Directory.Build.props`: `VersionPrefix 1.7.0`.
  - Existencia de los informes y evidencia citados: `docs/autonomy/reports/SCI-01-research.md`, `docs/autonomy/reports/INVENTARIO.md`, `docs/autonomy/plan.json`, `docs/autonomy/MISSION.md`.

## 4. Correcciones documentadas al informe de investigación

Solo se corrigieron observaciones de estado del entorno; los hallazgos científicos (§1–§9, §11) se conservan íntegros:

1. **§0, HEAD y árbol:** la redacción inicial citaba HEAD `bca5a2b`; se actualizó a HEAD `945c7ff` (merge `autonomous/dino2-commercial` → `autonomous/work/sci-01`, cambios solo del orquestador) con árbol limpio. Justificación: `git log --oneline -8` y `git show --stat 945c7ff` en esta sesión; el merge no toca `src`, `tests`, ejemplos ni evidencia, luego ningún hallazgo científico cambia.
2. **§0, cadena de commits:** se completó la lista con `0bfa741` (investigación SCI-01), `a43fe7c` (informe de implementación), `ccc37c6` y `945c7ff`, indicando que ninguno modifica producto ni ecuaciones.
3. **§10, referencias Git:** se actualizó HEAD/merge y se registró la comprobación `git show --stat 945c7ff`.

Cada corrección quedó anotada inline en §0 del propio informe de investigación («Corrección 2026-12-19»).

## 5. Pruebas ejecutadas

- Ninguna prueba de software: la tarea es documental y no modifica `src/`, `tests/`, ejemplos ni ecuaciones. La verificación numérica citada en el inventario proviene de evidencia ya documentada en el repositorio (`evidence/dino2-1.7-entrainment/REGRESION.md`, `verify-C1-C2-full.log`, `evidence/stage16-final-r3/`), no reejecutada en esta sesión.
- Nota de permisos: en la fase previa el comando agrupado `git status --short; git log --oneline -1; dotnet --version` fue rechazado (ACP stopReason cancelled) y la lectura de `SCI-01-research.md` quedó retenida por un rechazo de permiso. En esta reanudación se usaron solo comandos Git de lectura simples, `dotnet --version` como comando único y las herramientas de lectura/edición del agente; ninguna operación quedó incompleta.

## 6. Archivos modificados

- `docs/autonomy/reports/SCI-01-research.md` (corrección de observaciones de estado del entorno en §0 y §10; hallazgos preservados).
- `docs/autonomy/reports/SCI-01-implementation.md` (este informe, actualizado).
- Ningún otro archivo modificado en esta fase.

## 7. Limitaciones e incertidumbre

- No se reejecutaron build ni suites en esta sesión (tarea documental); `dotnet --version` solo confirma la toolchain 10.0.405. El inventario no afirma resultados numéricos nuevos.
- La verificación numérica del inventario es reproducción de evidencia documentada en el repositorio, no reejecución independiente en esta sesión.
- La validación experimental sigue abierta (`0 VALIDATED`); ningún caso se declara validado.
- El límite de 750 K y el punto 2T representativo no aceptado (MATRIZ E08) permanecen como bloqueos documentados; esta tarea no los resuelve.
- `README.md` sigue encabezado como 1.3 (pendiente DEL-02); el inventario lo señala y no lo corrige aquí.

## 8. Entrega a tareas siguientes

- SCI-01 es la base de SCI-05 (plan científico reproducible) y de SCI-02/03/04 (X30, TCC-III, Blair/entrainment), según §9 del inventario.