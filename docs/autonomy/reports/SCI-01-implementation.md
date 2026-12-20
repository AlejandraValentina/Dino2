# SCI-01 · Informe de implementación

Rol: ingeniero. Fecha: 2026-12-20 (fase de implementación y corrección de imprecisiones derivadas de la revisión). Tarea `SCI-01` (stream `science`, sin dependencias).

## 1. Resultado

- Documento de inventario científico: `docs/autonomy/reports/SCI-01-research.md` (commit `0bfa741`; conservado y corregido solo en observaciones de estado y unidades, ver §4).
- Esta fase: se verificaron las afirmaciones del inventario contra las fuentes citadas en el árbol de trabajo, se aplicaron las correcciones que la revisión (`SCI-01-review-1.json` y `SCI-01-review-1-resume-1.json`, veredicto `pass`) derivó como imprecisiones menores (tarea SCI-06), y se ejecutó la compilación del repositorio como comprobación de no regresión.
- No se modificó producto, solver, pruebas, ejemplos ni ecuaciones.

## 2. Criterios de aceptación — verificación

1. **Tabla por capacidad:** §2 del inventario usa las categorías predeterminada / alternativa / experimental / bloqueada / no implementada, con evidencia por capacidad. Cumple.
2. **Clasificación por fenómeno:** §3 clasifica 25 fenómenos en implementación / verificación numérica / validación experimental con referencia de evidencia; ningún fenómeno alcanza validación experimental. Cumple.
3. **Sin casos declarados validados:** §11 declara todos los motores `NOT VALIDATED`/`RESTRICTED`. Recontrastado en esta sesión contra `README.md` línea 3 («13 FAILED / 177 NOT VALIDATED / 0 VALIDATED») y `evidence/experimental-validation-13/capacidad.csv` (19 filas de datos, líneas 2–20; veredictos solo `NOT VALIDATED`/`RESTRICTED`). Cumple.

## 3. Comprobaciones ejecutadas en esta sesión

- Buzón de consultas: glob `docs/autonomy/consultations/**/*` vacío → sin solicitudes ni respuestas externas al inicio de la fase. El comando agrupado rechazado previamente (`Get-ChildItem -Recurse` sobre requests/answers) no se repitió; se usó glob. Ninguna duda técnica requirió consulta externa (todo resuelto con evidencia local).
- Git (solo lectura, comandos simples): `git status --short` (árbol limpio), `git branch --show-current` (`autonomous/work/sci-01`), `git log --oneline -12` (HEAD `8149381` «autonomy SCI-01: review 1»), `git diff --stat 945c7ff HEAD` (desde el HEAD citado en el inventario solo se tocaron `docs/autonomy/reports/*` y `tools/autonomy/*`; sin cambios de producto ni evidencia).
- Compilación: `dotnet build Dino2.slnx --nologo -v q` → **0 advertencias / 0 errores** (1 min 40 s). Comprobación de no regresión de esta sesión; no modifica artefactos publicados.
- Verificación de fuentes citadas por el inventario (read/grep):
  - `evidence/experimental-validation-13/capacidad.csv`: 19 filas de datos, veredictos solo `NOT VALIDATED`/`RESTRICTED`.
  - `evidence/experimental-validation-13/incertidumbre.csv` línea 3: «fase hasta 0.2°» (ángulo de cigüeñal) — base de la corrección de unidades en §7 del inventario.
  - `docs/investigacion/10-numerica.md` línea 7: «fase angular <3°» — base de la corrección de unidades en §5 del inventario.
  - `README.md` línea 3: «13 FAILED / 177 NOT VALIDATED / 0 VALIDATED».
  - `Directory.Build.props` línea 3: `VersionPrefix 1.7.0`.

## 4. Correcciones documentadas

Solo se corrigieron observaciones de estado del entorno y unidades; los hallazgos científicos (§1–§4, §6–§9, §11) se conservan íntegros. Cada corrección quedó anotada inline en §0 del propio informe de investigación («Corrección 2026-12-20»):

1. **§7, unidad de fase intertanda TCC-III:** «fase hasta 0,2 °C» → «fase hasta 0,2°». Justificación: `evidence/experimental-validation-13/incertidumbre.csv` línea 3 dice «fase hasta 0.2°» (grados de ángulo de cigüeñal, no °C). Imprecisión señalada por ambas revisiones (SCI-06).
2. **§5, unidad de fase angular:** «fase angular <3 °C» → «fase angular <3°». Justificación: `docs/investigacion/10-numerica.md` línea 7 dice «fase angular <3°». Imprecisión señalada por la revisión de reanudación (SCI-06).
3. **§0 y §10, HEAD y cadena de commits:** HEAD `945c7ff` → `8149381`; cadena completada con `760b952`, `64aab3f`, `43fa0ed`, `143a4bb`, `c8c0411`, `e212e15`, `8149381`. Justificación: `git log --oneline -12` y `git diff --stat 945c7ff HEAD` en esta sesión; esos commits solo tocan informes y control/orquestador, luego ningún hallazgo científico cambia.
4. **Este informe (§2.3 de la versión anterior):** «16 filas con veredicto» → **19 filas de datos** en `capacidad.csv` (líneas 2–20, todas con veredicto). Justificación: lectura directa del CSV en esta sesión. Imprecisión señalada por ambas revisiones (SCI-06).

Las tres imprecisiones de SCI-06 quedan así resueltas en los dos informes; no se modificó ningún otro informe ni dictamen de auditoría.

## 5. Pruebas ejecutadas

- `dotnet build Dino2.slnx --nologo -v q`: 0 advertencias / 0 errores (1 min 40 s). Ejecutada en esta sesión; confirma que el árbol vigente compila sin cambios de producto.
- Ninguna suite de pruebas reejecutada: la tarea es documental y no modifica `src/`, `tests/`, ejemplos ni ecuaciones. La verificación numérica citada en el inventario proviene de evidencia ya documentada en el repositorio (`evidence/dino2-1.7-entrainment/REGRESION.md`, `verify-C1-C2-full.log`, `evidence/stage16-final-r3/`), no reejecutada en esta sesión. Las revisiones registran que las suites las ejecutará el verificador tras la revisión (pendiente ajeno al alcance de esta fase, sin bloqueo).
- Nota de permisos: el comando agrupado `Get-ChildItem -Recurse` sobre `docs/autonomy/consultations/answers` y `requests` fue rechazado previamente (ACP); en esta fase no se repitió y se usó glob. Ninguna operación quedó incompleta.

## 6. Archivos modificados

- `docs/autonomy/reports/SCI-01-research.md` (correcciones §0, §5, §7, §10; hallazgos preservados).
- `docs/autonomy/reports/SCI-01-implementation.md` (este informe, actualizado).
- Ningún otro archivo modificado en esta fase.

## 7. Limitaciones e incertidumbre

- No se reejecutaron suites en esta sesión (tarea documental); la compilación 0/0 es comprobación de integridad del árbol, no verificación numérica nueva.
- La verificación numérica del inventario es reproducción de evidencia documentada en el repositorio, no reejecución independiente en esta sesión.
- La validación experimental sigue abierta (`0 VALIDATED`); ningún caso se declara validado.
- El límite de 750 K y el punto 2T representativo no aceptado (MATRIZ E08) permanecen como bloqueos documentados; esta tarea no los resuelve.
- `README.md` sigue encabezado como 1.3 (pendiente DEL-02); el inventario lo señala y no lo corrige aquí.
- Las filas de la tabla §2 con etiquetas auxiliares («Implementada», «No demostrada») no contradicen el esquema de cinco categorías, según la revisión; se conservan.

## 8. Entrega a tareas siguientes

- SCI-01 es la base de SCI-05 (plan científico reproducible) y de SCI-02/03/04 (X30, TCC-III, Blair/entrainment), según §9 del inventario.
- SCI-06 (corrección de imprecisiones menores) queda satisfecha por §4 de este informe; puede cerrarse en la siguiente revisión.