# Consolidación de etapa 16 en `main`

Fecha: 3 de diciembre de 2026. Referencia integrada: `7b0ad243a08ae043d19a4c6bd32f7618520b1c87` (`stage16/desktop-integration`).

## Resultado y dictamen

`main` es la única referencia oficial de desarrollo para las etapas siguientes. La consolidación retiene la funcionalidad, el código científico, el rediseño MahApps.Metro y la evidencia de la referencia indicada. El fast-forward dejó el árbol idéntico a `7b0ad24`. Los commits posteriores solo actualizan README/instrucciones/informe y amplían el timeout del smoke de calibración en hosts lentos; `src`, `tests`, ejemplos, ecuaciones, solvers y configuración de producción siguen idénticos a `7b0ad24`.

**STAGE 16 TECHNICALLY COMPLETE WITHIN DECLARED DOMAIN / EXPERIMENTAL ACCEPTANCE OPEN**

Las puertas experimentales A0, A1, A4 y A5 permanecen abiertas; A2/A3 mantienen sus límites documentados. F-69, C-4T, los casos de incertidumbre no resuelta y el dictamen de aceptación experimental abierta se preservan. No se inicia etapa 17 ni 18.

## Auditoría e integración

- Checkout usado: `E:\dino2-integration`; antes de integrar estaba limpio en `stage15b/integration` (`6495331740f441ba02be8573d24808d66da0e4cd`).
- `main` inicial: `7e3e2bb7bf2adb78f7a553a485a59b7072535bb9`; `origin/main`: `9e0a6b1408e86fde98bffea010d46d0f0265e411`.
- `main` era ancestro directo del candidato; `git rev-list --left-right --count main...stage16/desktop-integration` informó `0 120`. La referencia de etapa 16 incluye los 120 commits posteriores a `main`; no hubo commits exclusivos de `main` que requirieran reconciliación.
- Estrategia: fast-forward, sin merge commit, cherry-pick, modificación de solver ni reescritura. `main` quedó en `7b0ad24` y su árbol coincidió con el candidato.
- En la auditoría inicial `main` ya contenía los ocho commits que estaban en `origin/main` y estaba ocho commits por delante. Durante esta tarea, el reflog local registró una actualización de `origin/main` por push a `7b0ad24` a las 08:23 -03; la consulta de solo lectura `git ls-remote` confirmó ese SHA. No ejecuté push ni fetch; la actualización ocurrió en otra sesión/proceso y su autor no se puede determinar desde este checkout. `origin/main` y la rama de integración apuntan a `7b0ad24`; tras los commits documentales y de smoke, `main` local está seis commits por delante y cero por detrás. Ninguna etiqueta anotada de esta consolidación aparece en el remoto.
- Referencias preservadas: ramas, worktrees (incluidos los de verificación históricos), stash `stash@{0}` y artefactos no fueron eliminados. Se observaron worktrees temporales `prunable` cuyos directorios ya no existen; no se podaron.
- Commits exclusivos auditados: las ramas `stage15b/desktop` y `ui/mahapps-shell` contienen un commit no ancestral, `78df3e0`, con el shell MahApps original. Su contenido fue integrado/adaptado en `4950cfb` sobre el linaje Stage 16 (`ShellWindow`, documentos alojados, navegación, tema y pruebas). La regresión final verifica navegación a los seis documentos, incluida calibración y persistencia.
- `stage15b/integration` no es ancestro de `7b0ad24`: tiene nueve commits exclusivos por hash. `git cherry` identifica como patch-equivalent los cambios científicos Cd `df4b873` (integración 15B `ports-v4`) y `51da42c` (mapas Cd 2T); la línea consolidada contiene esas modificaciones en su propio linaje y pasa pruebas de mapas activos 0D/`ports-v4`. El commit `d8ca006` de importación Desktop fue reestructurado como `DischargeMapView` integrada a la página de calibración en `4950cfb`, cubierta por Desktop tests y smoke del portable. Los commits exclusivos `ad742fb`, `5c0fbad`, `b5d4317` y `f261ff5` son documentación, evidencia de regresión/recuperación y manifiestos; no se copiaron a `main`, pero siguen preservados/revisables en `stage15b/integration` y sus worktrees. El commit final `6495331` tiene contenido equivalente por parche, sin mantener el mismo hash/ascendencia.
- Las demás ramas Stage 10–16 y referencias científicas están presentes y sus puntas son ancestros del candidato o de la línea principal; las ramas locales/remotas y sus referencias no se movieron. No se mezcló una rama de solver antigua sobre la referencia actual.
- No se detectaron cambios de trabajo pendientes en el checkout de integración. El stash existente se conserva sin aplicar.

## Referencias etiquetadas

Se crearon tags anotados; las etiquetas identifican los commits indicados y no mueven sus ramas:

| Tag | Commit objetivo |
|---|---|
| `dino2-stage15-certified-82a137f` | `82a137fa12ca4b24ffdeb44895fe3b60340c76b6` |
| `dino2-mahapps-original-78df3e0` | `78df3e03d8955438d541430b06c18e12a4772ada` |
| `dino2-stage16-codex-delivery-3781be6` | `3781be6ffd4db973c5e0fc59a336806c22173f30` |
| `dino2-stage16-scientific-closure-4b8e0cf` | `4b8e0cf6cdcc723fb2f542e2b63286bb929d2868` |
| `dino2-stage16-desktop-integrated-7b0ad24` | `7b0ad243a08ae043d19a4c6bd32f7618520b1c87` |
| `dino2-main-pre-stage16-consolidation-20261203` | `7e3e2bb7bf2adb78f7a553a485a59b7072535bb9` (backup de `main` anterior) |

## Verificación y portable

La compilación Release completa pasó con .NET SDK 10.0.404/runtime 10.0.15, cero advertencias y cero errores. La regresión integral `scripts/verify-stage16.ps1` finalizó `STAGE16_REGRESSION=PASS`: Core 43/43 grupos, 4T 25/25, reactiva 15/15, estudios 7/7, campañas 2T y multicilíndricas periódicas, Desktop completo (incluidos 24 checks 4T, 11 de estudios, mapa Cd, shell MahApps, F-69, persistencia/exportación) y cuatro campañas físicas sintéticas de adaptador (4T, 2T y ambas redes).

El script portátil comprobó la extracción (706 hashes de payload, 707 archivos en total), cuatro campañas físicas con refinamientos, mapa Cd, ajuste acústico, continuación abrupta y navegación/calculado de los simuladores. Para hosts lentos, el timeout de espera del resultado Desktop se amplió de 90 a 240 segundos (sin cambiar criterios científicos). Una primera automatización no cerró el selector nativo dentro del límite; la verificación final con el timeout ampliado pasó continuación (69 evaluaciones/43 corridas), exportación de diagnóstico/configuración, refinamiento e instalación Cd con cobertura completa. El smoke histórico pasó desde la extracción: reconoció el resultado 2T de otra compilación, preservó su hash/procedencia y potencia, recalculó explícitamente A, guardó/reabrió y exportó A/B con delta cero. Los CLI Otto, 4T (11 RPM) y 2T (3 RPM) pasaron desde la carpeta extraída.

El ZIP de la referencia existente se preserva en `E:\dino2-stage16-desktop\artifacts\Dino2-stage16-desktop-r3-win-x64.zip`, SHA-256 `BFAFBAA17770AD25DB99184AAACBF7A6A0B26549E0222ED9AC7B14ACC79FD972`.

Portable oficial generado desde `main`: `artifacts/Dino2-stage16-main-consolidation-win-x64.zip`. Su checksum SHA-256 se entrega en el sidecar `artifacts/Dino2-stage16-main-consolidation-win-x64.zip.sha256`. El manifiesto `SHA256SUMS.txt` en la raíz del ZIP contiene hashes SHA-256 de cada archivo. La extracción independiente completa se conservó en `E:\dino2-stage16-main-portable-verify-final`, incluidos logs, salidas CLI, capturas y el proyecto histórico comprobado. ZIP de referencia y portables históricos quedan intactos.

## Publicación remota (pendiente de autorización)

No se ejecutó push. Para publicar posteriormente desde un clon actualizado, primero inspeccionar el remoto y las etiquetas, luego publicar la rama y estas etiquetas sin force:

~~~powershell
git fetch origin
git status --short --branch
git log --oneline --decorate origin/main..main
git push origin main
git push origin dino2-stage15-certified-82a137f dino2-mahapps-original-78df3e0 dino2-stage16-codex-delivery-3781be6 dino2-stage16-scientific-closure-4b8e0cf dino2-stage16-desktop-integrated-7b0ad24 dino2-main-pre-stage16-consolidation-20261203
~~~

Publicar las seis etiquetas también publicará el respaldo del commit preconsolidación; puede omitirse de la lista de push si la política remota reserva tags de respaldo para uso local. Si `origin/main` avanza, detener el push y revisar la nueva ascendencia; no usar force-push. El commit de documentación que cierra este informe queda por encima de `7b0ad24`; las etiquetas de etapa siguen apuntando a los commits históricos exactos.
