# DEL-02 — Informe de implementación (ronda de recuperación)

Tarea: actualizar README.md (encabezado 1.3 → 1.7.0) y la documentación de uso y límites, alineada con el inventario científico.
Fecha de esta ronda: 2026-12-22 (UTC). Rama de trabajo del orquestador; sin push, sin cambios de controles.

## 1. Estado previo y checkpoint

- Registro de fase `.git/dino2-autonomy/DEL-02-implement-phase-memory.json`: lecturas/ediciones previas (03:36–03:41 UTC). La edición de 03:39:23 UTC corresponde al commit `0865138` «autonomy DEL-02: blocked retained» (03:41:38 UTC), ancestro de HEAD `f8c0cfd`.
- `git status --porcelain` y `git diff HEAD --stat`: árbol limpio; no hay trabajo parcial sin confirmar. Se reusó el checkpoint, no se reinició.
- No existe dictamen de auditoría de DEL-02 (`docs/autonomy/reports/DEL-02-review-*` ausente) ni `DEL-02-research.md`. Hallazgo concreto previo más cercano: `INVENTARIO.md` §5.6 («README.md encabezado: «Dino2 1.3 consolidado en main» frente a versión de producto 1.7.0 — documentación desactualizada») y §6 (brecha «README actualizado a 1.7.0»). Ambos quedan cubiertos por los cambios de `0865138`, verificados en esta ronda (sección 3).
- Consulta externa `Q-BLOCK-DEL-02-1-57fe0ed189` (DECISION: RETRY): se aplicó la alternativa permitida — inspección local con read/glob/grep, sin repetir la operación denegada (`git show ... > TEMP`), sin crear temporales externos ni modificar controles. La copia histórica de `docs/referencia-cientifica.md` no resultó indispensable: el diff de `0865138` (visible con `git show 0865138`, lectura autorizada) muestra el estado anterior y el nuevo.

## 2. Cambios aplicados (commit 0865138, verificados en árbol actual)

| Archivo | Cambio |
|---|---|
| `README.md` | Encabezado 1.3 → **Dino2 1.7.0** con referencia a `Directory.Build.props`; párrafo de capacidades añade entrainment 1.7 (opt-in, Wiebe predeterminada, banco cuasidemensional bloqueado), sobrealimentación 1.5 y turbo 1.6 (dominio con entrainment no verificado); enlaces a dictamen/matriz/regresión 1.7 e inventario científico; sección de scripts añade `verify-two-zone.ps1`; pie añade matriz de limitaciones 1.7. |
| `docs/indice.md` | Fila «Vigente» para combustion entrainment dos zonas (1.7) con enlaces a dictamen, matriz y regresión. |
| `docs/manual-desktop.md` | Párrafo de uso de `BurnLaw.EntrainmentTwoZone` (sin selector Desktop; restricciones iso-octano/especies congeladas/atmosférico); sección nueva «Sobrealimentación y turbocompresores (1.5/1.6)» con botón «Sobrealimentación…», ejemplos `.d4m` y aviso de potencia neta no realista en admisión prescrita. |
| `docs/referencia-cientifica.md` | Dos filas nuevas en la tabla de modelos (entrainment 1.7 con identificadores propios; sobrealimentación 1.5/1.6 con MATRIZ E11); párrafo de límites con rechazo fuera de rango de la correlación 1977, límite 750 K en el punto 2T representativo y banco bloqueado. |

## 3. Verificación de criterios de aceptación

### Criterio 1 — README refleja versión 1.7.0
- `Directory.Build.props` línea 3: `VersionPrefix 1.7.0` (lectura directa).
- `README.md` línea 3: «**Dino2 1.7.0** (versión de producto en `Directory.Build.props`, `VersionPrefix 1.7.0`…)». Coincide.
- Grep `1\.3` en README: 4 coincidencias, todas menciones históricas legítimas (consolidación anterior, enlaces a evidencia 1.3), ninguna afirmación de versión vigente. Grep `Dino2 1\.3|1\.3 consolidado` en `docs/*.md`: solo `INVENTARIO.md` línea 77 (registro histórico de la brecha, corregida).

### Criterio 2 — Documentación de uso y límites actualizada
- Uso: `docs/manual-desktop.md` (entrainment y sobrealimentación, secciones verificadas en el diff de `0865138`).
- Límites: `docs/referencia-cientifica.md` (párrafo de límites y filas de tabla) y `docs/indice.md` (fila vigente 1.7).
- Alineación con inventario científico (`docs/autonomy/reports/SCI-01-research.md`):
  - «13 FAILED / 177 NOT VALIDATED / 0 VALIDATED» coincide (líneas 20, 64, 104, 186 del inventario).
  - Identificador `four-stroke-isooctane-entrainment-two-zone-v1` y `BurnLaw.EntrainmentTwoZone` existen en `src/Dino2.Core/Thermochemistry/ModelOptions.cs` (línea 5) y el inventario línea 66 los declara opt-in sin selector Desktop.
  - Botón «Sobrealimentación…» existe en `src/Dino2.Desktop/GeneralizedMulticylinderWindow.xaml` línea 68 (`EditSuperchargingButton`).
  - `EntrainmentBurn2T.cs` existe en `src/Dino2.Core/TwoStroke/` (referenciado en la tabla de referencia científica).
  - MATRIZ E11 «Sobrealimentación, DOMINIO NO VERIFICADO» existe en `evidence/dino2-1.7-entrainment/MATRIZ-LIMITACIONES.csv` línea 12.
  - Rechazo por límite 750 K del punto 2T representativo documentado en `evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md` línea 13.
  - `scripts/verify-two-zone.ps1` línea 11 usa `--two-zone-thermo-only`, como afirma el README.

### Criterio 3 — Enlaces a evidencia verificados (todos locales; no hay enlaces remotos en los archivos actualizados)
- README → evidence 1.7: `DICTAMEN-FINAL.md`, `MATRIZ-LIMITACIONES.csv`, `REGRESION.md`, `two-zone-focused.log` existen (glob).
- README → evidence 1.3: `INFORME-GENERAL.md`, `INVENTARIO-FUNCIONAL.md`, `MATRIZ-LIMITACIONES-DEFINITIVA.csv`, `DICTAMEN-FINAL.md` existen (glob).
- README → docs: `manual-desktop.md`, `biblioteca-validacion.md`, `referencia-cientifica.md`, `desarrollo.md`, `indice.md`, `modelo-multicilindrico-4t.md`, `modelo-multicilindrico-2t.md`, `etapa9.md`–`etapa14c.md`, `etapa16-calibracion.md`, `consolidacion-etapa16-main.md`, `validacion-experimental.md`, `datos-experimentales-2t.md` existen (glob `docs/*.md`).
- README → scripts: `verify.ps1`, `verify-two-zone.ps1`, `verify-stage16.ps1`, `publish.ps1` existen (glob).
- manual-desktop → `evidence/dino2-1.5-supercharging/DICTAMEN-FINAL.md`, `evidence/dino2-1.6-turbocharging/DICTAMEN-FINAL.md`, `evidence/dino2-1.7-entrainment/DICTAMEN-FINAL.md` existen; ejemplos `examples/turbo-l4-mapped.d4m` y `examples/supercharging-v8-roots.d4m` existen (glob `**/*.d4m`).
- referencia-cientifica → `BALANCES.md`, `MATRIZ-LIMITACIONES.csv`, `DICTAMEN-FINAL.md` (1.7), directorios 1.5/1.6, `autonomy/reports/SCI-01-research.md` existen.
- indice → los tres enlaces 1.7 existen.
- Resultado: 0 enlaces locales rotos detectados.

## 4. Comandos ejecutados en esta ronda y resultados

| Comando | Resultado |
|---|---|
| `git status --porcelain` | exit 0, sin salida (árbol limpio) |
| `git log --oneline -10` | exit 0; HEAD `f8c0cfd`; `0865138` «autonomy DEL-02: blocked retained» como ancestro |
| `git show --stat 0865138` | exit 0; 4 archivos, +18/−5 (README, indice, manual-desktop, referencia-cientifica) |
| `git show 0865138` | exit 0; diff completo legible (sustituye la operación denegada de extracción histórica a TEMP, según la respuesta RETRY) |
| `git diff HEAD --stat` | exit 0, sin salida (sin cambios sin confirmar) |
| read/glob/grep (≈30 llamadas: 10 lecturas, 11 globs, 11 greps) | exit de herramienta 0; evidencias de las secciones 1–3 |

No se ejecutaron builds ni suites: no hay cambios de código en esta ronda (solo documentación ya confirmada), y la política operativa prohíbe repetir baterías completas sin cambios relevantes. Las suites de aceptación corresponden al verificador posterior.

## 5. Casos negativos y regresiones comprobados

- Menciones obsoletas restantes: grep de `1.3` y «consolidado» en README y `docs/*.md` → solo menciones históricas legítimas (evidencia 1.3 y registro INVENTARIO.md); ningún encabezado o instrucción vigente declara 1.3 como versión actual.
- Afirmaciones del manual contrastadas con código (no solo con documentación): `BurnLaw.EntrainmentTwoZone` (enum real), botón «Sobrealimentación…» (XAML real), `EntrainmentBurn2T.cs` (archivo real). No se repiten defectos ya cerrados; no hay dictamen de auditoría de DEL-02 con hallazgos abiertos.
- `scripts/verify-version-consistency.ps1` revisado por lectura: requiere ejecutable Release compilado (`src/Dino2.Desktop/bin/Release/...`) y comprueba ensamblado/shell/portable, no el README; no se ejecutó porque exigiría un build sin cambios de código relevantes (lo registra el verificador si lo necesita).

## 6. Limitaciones e incertidumbre

- La verificación de enlaces es de existencia local por glob/read; no se comprobó disponibilidad externa (no hay enlaces remotos en los archivos del alcance, y no se ejecutó ningún verificador de red).
- `verify-version-consistency.ps1` no se ejecutó (requiere build Release); su PASS queda pendiente del verificador si la suite lo incluye.
- La alineación con el inventario científico se hizo por contraste de afirmaciones clave (versión, validación etapa 3, identificadores, E11, 750 K, selector de script), no de todo el inventario.
- No existe `DEL-02-research.md` ni dictamen de auditoría de esta tarea; no hubo hallazgos de ronda que corregir más allá de la verificación del checkpoint.

## 7. Estado de la tarea

Los tres criterios de aceptación quedan cubiertos con evidencia verificada por lectura en el árbol actual (cambios de `0865138`, árbol limpio). Pendiente del verificador: suites de aceptación obligatorias y `verify-version-consistency.ps1` si la suite lo requiere. Sin bloqueos: la consulta externa se aplicó con la alternativa permitida y no se repitió la operación denegada.