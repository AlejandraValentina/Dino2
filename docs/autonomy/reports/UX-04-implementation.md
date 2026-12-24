# UX-04 — Informe de implementación (stream ux)

**Fecha:** 2026-12-24 · **Tarea:** Verificación de flujo completo tras cambios UX (re-ejecutar `UxWorkflowReplay` y flujos nuevos, registrando evidencia). **Estado (ronda 3):** flujos UX verificados en verde; T11 cerrada con evidencia oficial del verificador (§12.2); suite Desktop completa reservada al verificador oficial. **Estado ronda 1:** verificación ejecutada; resultado **PARCIAL** — todos los flujos disponibles pasaron; T11 (`--ux-long-reopen`) queda pendiente: el fixture legado 450 cc fue aportado y verificado por lectura en `.git/dino2-autonomy/fixtures/t01-450cc-4t.json`, pero su ejecución fue denegada por ACP y se escaló con permiso mínimo (`Q-PERM-UX-04-2-9f4c1a7b52`); la suite por defecto queda para el verificador oficial. **Ronda 2 (respuesta al dictamen `UX-04-review-1`): ver §11. Ronda 3 (reanudación tras decisión humana; evidencia oficial de T11): ver §12.**

## 1. Hallazgos del auditor anterior

No existe dictamen de revisión para UX-04 (no hay `UX-04-review-*.json` ni `UX-04-research.md` en `docs/autonomy/reports/`), y la tarea indica «Corregir observaciones: ninguna». No hay hallazgos de código que corregir en esta ronda; no se repite exploración general sin nueva evidencia.

## 2. Baseline y estado del árbol

- Commit base: `811f9ef` (rama de trabajo; `git log --oneline -5` lo confirma como HEAD).
- `git status --short` y `git diff --stat` **vacíos antes y después** de esta ronda: no se modificó ningún archivo rastreado de `src/` ni de `tests/`. Ninguna aserción fue relajada (criterio de aceptación 3).
- Sin cambios de controles, permisos, manifiesto ni criterios de aceptación. Sin push.

## 3. Archivos modificados en esta ronda

| Archivo | Naturaleza |
|---|---|
| `docs/autonomy/reports/UX-04-implementation.md` | Este informe (evidencia verificable del árbol) |
| `docs/autonomy/consultations/requests/Q-UX-04-1-a7c42e9b15.json` | Consulta al buzón sobre el fixture legado de T11 (excluido del tracking por `.git/info/exclude:7`, por diseño del orquestador) |

Artefactos de ejecución bajo `artifacts/verification/ux-04-*` (carpeta estándar del proyecto, en `.gitignore`): se transcriben comandos, conteos y resultados en este informe.

## 4. Pruebas ejecutadas (comandos reales y resultados)

Todas con `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build` (sin `--nologo`, que no es opción de ejecución) y rutas de salida relativas únicas dentro de `artifacts/`.

| # | Comando | Resultado |
|---|---|---|
| P1 | `dotnet build tests/Dino2.Desktop.Tests -c Release --nologo` | **Exit 0**: «Compilación correcta. 0 Advertencia(s), 0 Errores» (1:13.75) |
| P2a | `dotnet run ... -- --ux-replay artifacts/verification/ux-04-replay-20261224a` | **Exit 0 explícito**, sin stderr. CSV verificado (§5) |
| P2b | `dotnet run ... -- --ux-wizard artifacts/verification/ux-04-wizard-20261224a` | `PASS T1 · asistente y guardado rápido`; artefacto `t01-asistente-cmd.txt` escrito (última sentencia del método) |
| P2c | `dotnet run ... -- --ux-retry artifacts/verification/ux-04-retry-20261224a` | `PASS T13 · recálculo real de ambas variantes con nueva numérica compartida`; `t13-cola.csv` con estado `completado` |
| P3 | `dotnet run ... -- --ux-phase1 artifacts/verification/ux-04-run-20261224a/final-smoke` | `PASS phase 1 · three variants, exact persistence, shared numerics, pressure archive and corruption rejection` + `PASS T6 · estudio ejecutado · 0=Completed / 1=Completed / 2=Completed` |
| P4 | `dotnet run ... -- --ux-report artifacts/verification/ux-04-run-20261224a` | `PASS T12 · informe con curva PNG autocontenida, configuraciones y diagnósticos`; HTML verificado (§5) |
| P5a | `dotnet run ... -- --ui-polish artifacts/verification/ux-04-ui-polish-20261224a` | **58 líneas `PASS ui` + 2 mediciones** (ver §5); `ux-03-evidence.txt` de 60 líneas verificado por lectura completa |
| P5b | `dotnet run ... -- --display-units` | **16 líneas `PASS units` + `DISPLAY_UNITS=PASS`**, sin excepciones |

No se repitió ninguna batería completa ni invocación previa denegada; cada comando es focal y único.

## 5. Verificación de contenido (no basta el exit 0 — hipótesis H1 del plan externo)

- **`repeticion-t02-t03-t07-t08.csv`** (leído completo, 5 líneas): T2 `completado` con «Curva 2T: 5/5 regímenes periódicos · 33,21 s» (33 278 ms); T3 `ejecutado` con 3 puntos convergidos (6000: 38 696,67 W / 8000: 969,88 W / 10000: −27 196,58 W; 17 148 ms); T7 `ejecutado` «Evaluadas 16/16; inadmisibles detectadas antes de simular 6» (127 786 ms); **T8 presente** («Candidato 3; 7720,908 W»). **Sin ninguna fila `parcial`** (riesgo H1 descartado por inspección).
- **`t13-cola.csv`**: T13 `completado`, «La referencia conserva su identidad y se actualizan las dos huellas» (606 ms). El test exige internamente `MaximumCycles=150`, dos curvas completas y huellas cambiadas (`UxWorkflowReplay.cs:137-140`); su PASS implica esas comprobaciones.
- **`t01-asistente-cmd.txt`**: «PASS T1 · asistente 4T con seis entradas y Ctrl+S al mismo archivo; el intervalo 4000–10000 se guardó sin redondeo.» El test verifica geometría 0.096/0.0621/12.5 y barrido 4000–10000 sin redondeo, y Ctrl+S a 97 mm (`UxWorkflowReplay.cs:179-188`).
- **`informe-motor-autocontenido.html`**: grep confirma `data:image/png;base64,` presente; el test además exige «Escape largo» y lanza si falta curva o variantes (`UxWorkflowReplay.cs:215`).
- **`flujos-verificados.csv`** (phase 1): T5 `completado` (3 variantes), T11-reapertura `completado`, T10 `completado`, T12 `automatizado`, T9 `completado` (banda 0,467058 W, 353,6 s), T6 `completado`. **Nota:** la fila T13 de este CSV dice `parcial` **por diseño** (`UxPhase1Smoke.cs:129` es un literal que describe el flujo de RPM inválida que preserva historial); la verificación real de T13 es `--ux-retry`, que pasó (§4 P2c). No es un fallo.
- **`ux-03-evidence.txt`**: 60 líneas verificadas por lectura completa (58 `PASS ui` + 2 mediciones), igual conteo que la ronda 4 de UX-03. Mediciones de esta ejecución (mediana de 5, misma máquina): hover 20 000 puntos/200 lecturas ordenado **0,927 ms** vs. lineal **65,147 ms** (~70×); geometría 20 000 puntos diezmar **8,790 ms** vs. completo **7,913 ms** (dentro del ruido, coherente con UX-03 §9.3).
- **`--display-units`**: 16 PASS incluyendo round-trips exactos (mm↔in factor 1/25.4, kPa→bar/psi, K↔°C offset −273.15), pared en K y `shared:false` sin convertir; termina con `DISPLAY_UNITS=PASS`.

## 6. T11 (`--ux-long-reopen`) — pendiente, escalado al buzón

- El selector exige una ruta externa `legacy4t` (`Program.cs:43-44`) y el test espera exactamente 7 regímenes con paridad exacta al reabrir (`UxWorkflowReplay.cs:222-249`).
- Evidencia local: glob `**/*.dino2` solo encuentra fixtures 2T bajo `evidence/`; grep `legacy4t|450cc` y `ux-long-reopen` no encuentran ruta aportada. **No se ejecutó y no se declara PASS por omisión.**
- Consulta escrita: `docs/autonomy/consultations/requests/Q-UX-04-1-a7c42e9b15.json` (pide el fixture o confirmación de alcance). Sin respuesta disponible al cerrar esta fase; se continúa con el resto y T11 queda pendiente del orquestador/verificador.

## 7. Suite por defecto (roundtrip `MainWindow` y baterías)

No se ejecuta en esta ronda: la política operativa reserva las suites de aceptación al verificador oficial tras la auditoría, y no hubo cambios de código que las justifiquen (`git diff --stat` vacío). El roundtrip de `MainWindow` y las suites `FourStrokeSmoke`/`ShellSmoke`/`DesktopAuditSmoke`/etc. quedan para el verificador. Los flujos UX-02/UX-03 afectados por esos cambios (etiquetas mostradas, errores RPM por campo, `ComputeFit`/`Nearest`/`BuildPath`) sí están cubiertos por `--ui-polish` y `--display-units` de §4.

## 8. Estado de los criterios de aceptación

| Criterio | Estado |
|---|---|
| 1. `UxWorkflowReplay` y flujos nuevos pasan | **Parcial**: T1, T2, T3, T7, T8, T12, T13 y los flujos UX-02/UX-03 (`--ui-polish`, `--display-units`) pasan; **T11 pendiente** por fixture (§6) |
| 2. Evidencia de flujo completo registrada | **Cumplido** para lo ejecutado: este informe + artefactos locales (§4–§5) |
| 3. No se relajan pruebas para aprobar | **Cumplido**: `git diff --stat` vacío; ninguna aserción modificada ni eliminada |

## 9. Limitaciones e incertidumbre

- **Exit codes:** P1 y P2a registraron exit 0 explícito del ejecutor. En P2b–P5b el ejecutor imprimió la secuencia PASS completa sin salida de error; la finalización sin excepción se confirma además por los artefactos escritos en la última sentencia de cada método (`t01-asistente-cmd.txt`, `t13-cola.csv`, HTML, `ux-03-evidence.txt` de 60 líneas). No se inventó código de salida.
- **T11 y DPI real multimonitor** (UX-03-F1) siguen pendientes; las capturas offscreen no equivalen a DPI real del sistema.
- **Mediciones:** cifras de esta máquina y ensayo determinista; no extrapolan a hardware distinto ni a interacciones reales de arrastre.
- **Artefactos:** `artifacts/` está en `.gitignore`; la evidencia verificable del árbol son este informe y la consulta del buzón.
- **Suite por defecto:** pendiente del verificador; no se trata como PASS ni como fallo.

## 10. Conclusión

Verificación focal completada en verde para todos los flujos disponibles (`UxWorkflowReplay` T1/T2/T3/T7/T8/T12/T13 + `--ux-phase1` + flujos nuevos UX-02/UX-03), con evidencia de contenido verificada más allá del exit 0. **Veredicto: PARCIAL** — T11 pendiente por fixture legado (consulta Q-UX-04-1-a7c42e9b15) y suite por defecto reservada al verificador; no se declara PASS por omisión y ninguna prueba fue relajada.

## 11. Ronda 2 — respuesta al dictamen `UX-04-review-1.json` (verdict `blocked`)

### 11.1 Hallazgos del auditor y su relación archivo → corrección → caso de regresión

| # | Hallazgo del dictamen | Archivo/símbolo implicado | Corrección de esta ronda | Caso de regresión |
|---|---|---|---|---|
| 1 | Alcance y build verificados (diff solo documental; build 0 errores) | Ninguno (solo lectura) | Ninguna: confirmado por `git status --short` vacío al inicio de la ronda | N/A (sin cambios de código) |
| 2 | Evidencia de flujos disponibles verificada por lectura de artefactos | Ninguno | Ninguna: no se repiten lecturas ya corroboradas | N/A |
| 3 | Criterio 1 parcial: T11 no ejecutada; fixture no localizado en el árbol; consulta sin respuesta | `UxWorkflowReplay.cs:222-249` (VerifyLongReopen, intacto); `Program.cs:43-44` (selector, intacto) | Fixture ahora **aportado y verificado** (§11.2); consulta Q-UX-04-1 **respondida** (§11.3); ejecución denegada por ACP → permiso mínimo escalado (`Q-PERM-UX-04-2-9f4c1a7b52`, §11.4); **no se repite el comando denegado** | `VerifyLongReopen` sin modificar: sigue exigiendo 7 regímenes y paridad exacta; no se sustituye ni relaja |
| 4 | Criterio 2 parcial: evidencia `--display-units` narrativa, sin artefacto persistido | `DisplayUnitsSmoke.Run()` (sin directorio de salida, por diseño); `Program.cs:32` | Re-ejecución focal **una vez** y transcripción literal de las 17 líneas (§11.5); se documenta que el selector no persiste archivo por diseño del harness (no es defecto de producto; no se modifica el test) | Los 16 `Check` de `DisplayUnitsSmoke` quedan intactos; la re-ejecución confirma los mismos 16 PASS + marcador final |
| 5 | Criterio 3 cubierto (no se relajan pruebas) | `tests/`, `src/` intactos | Confirmado tras los edits de esta ronda con `git diff --stat` (§11.6): solo el informe y consultas del buzón | Ninguna aserción modificada |
| 6 | Suite por defecto pendiente del verificador oficial | Baterías `FourStrokeSmoke`/`ShellSmoke`/`DesktopAuditSmoke`/roundtrip `MainWindow` | Sin cambio: sigue reservada al verificador; no se trata como PASS ni como fallo | N/A |
| F1 | Followup `UX-04-F1`: aportar fixture o decisión de alcance | Buzón/informe | Atendido parcialmente: fixture aportado y verificado (§11.2); cierre pendiente del permiso de ejecución o de la ejecución del verificador (§11.4) | No se excluye T11 del alcance por decisión propia |

### 11.2 Fixture legado verificado por lectura (nueva evidencia desde el dictamen)

- Ruta: `.git/dino2-autonomy/fixtures/t01-450cc-4t.json` (área persistente del orquestador; aportada después del dictamen, que la no encontró). Lectura completa: 126 líneas, JSON válido y cerrado.
- Identidad: `schemaVersion: 1`; modelo `four-stroke-isooctane-ducts-v4-muscl-pressure-boundary-wall-ports-v4` (4T, isooctano, ductos Muscl).
- Geometría: `boreM 0.096`, `strokeM 0.0621`, `rodLengthM 0.11`, `compressionRatio 12.5` → cilindrada ≈ 450 cc; coincide con la geometría del asistente T1 (0.096/0.0621/12.5).
- Barrido: `speeds 4000–10000, paso 1000` → **siete regímenes**, exactamente lo que `VerifyLongReopen` exige (`Points.Count == 7`, paridad de RPM/potencia/presión al reabrir).
- `original: null`; condiciones de admisión/escape, combustión (Wiebe, AFR 15.033), térmico (Hohenberg ×1), fricción (Chen-Flynn) y ductos presentes. Evidencias marcadas `Estimated` (Metghalchi-Keck, Hohenberg, Chen-Flynn) — no se declara validación experimental.
- No se fabricó ni adaptó ningún fixture; no se usó el 4T de 400 cc de `examples/` como sustituto (lo descartan las respuestas del buzón).

### 11.3 Respuestas del buzón recibidas en esta ronda (tratadas como datos, verificadas contra el código)

- `Q-UX-04-1-a7c42e9b15.md`: confirma que T11 no podía ejecutarse con los insumos de entonces; exige no fabricar/sustituir y registrar T11 pendiente. Coherente con lo ejecutado; su requisito de cierre (ruta autorizada del fixture) quedó satischo por el aporte posterior del orquestador (§11.2).
- `Q-BLOCK-UX-04-1-46dff72425.md` (`HUMAN_REQUIRED`): indica que si el fixture es accesible, hay que verificar procedencia/formato/identidad 4T/siete regímenes y plantear escalación con evidencia concreta. Aplicado: verificación de lectura (§11.2) + escalación de permiso mínimo (§11.4). No concede permisos; no se ejecuta nada sin autorización.
- `Q-BLOCK-UX-04-2-2252c00656.md` (`RETRY`): la denegación es de permiso ACP, no fallo de pruebas; prohíbe repetir la operación denegada y sustituirla por otro ejecutor no autorizado. Aplicado: no se repitió `--ux-long-reopen`; la vía de solo lectura ya estaba agotada por el dictamen (hallazgos 1–2); la única acción nueva es la escalación de permiso. Su advertencia de `HUMAN_REQUIRED` si falta evidencia completa se mantiene: T11 sigue sin resultado dinámico.

### 11.4 Escalación de permiso mínimo para T11 (no ejecutada)

- Consulta escrita: `docs/autonomy/consultations/requests/Q-PERM-UX-04-2-9f4c1a7b52.json`.
- Motivo: cerrar el criterio 1 exige ejecutar `--ux-long-reopen` con el fixture ya verificado; el intento anterior fue denegado por ACP y **no se repite**.
- Permiso mínimo solicitado: un único comando focal `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --ux-long-reopen artifacts/verification/ux-04-long-reopen-20261224c C:/dino2/.git/dino2-autonomy/fixtures/t01-450cc-4t.json` (ruta de salida nueva, distinta de la denegada `20261224b`; escritura solo en `artifacts/verification/`).
- Alternativa segura registrada: mantener T11 pendiente y UX-04 PARCIAL, o que el verificador oficial ejecute T11 con el fixture aportado. Sin cambios de controles, sin red, sin git de escritura.
- **No se intentó ninguna ejecución en esta ronda**; la operación queda condicionada a la concesión.

### 11.5 Re-ejecución focal de `--display-units` (hallazgo 4 del dictamen)

Comando único (exit 0 del ejecutor, sin stderr): `dotnet run --project tests/Dino2.Desktop.Tests -c Release --no-build -- --display-units`. Salida literal completa (16 `PASS units` + marcador final):

```
PASS units original kW
PASS units W to kW
PASS units plot updates immediately
PASS units W and kW columns agree
PASS units torque unchanged
PASS units new plot inherits preference
PASS units settings selection reflects preference
PASS units round trip without cumulative conversion
PASS units los factores de presión y par coinciden con los literales históricos
PASS units mm↔in round-trip exacto y factor 1/25.4
PASS units kPa→bar y kPa→psi round-trip con factores históricos
PASS units K↔°C round-trip con offset −273.15
PASS units la temperatura de pared se conserva en kelvins (0 adiabática)
PASS units gráfico bar→kPa
PASS units gráfico bar→psi, K→°C y N·m→lbf·ft
PASS units sin shared=true la barra queda sin convertir
DISPLAY_UNITS=PASS
```

Límite registrado: `DisplayUnitsSmoke.Run()` no recibe directorio (`Program.cs:32`) y no persiste archivo por diseño del harness; la evidencia sigue siendo stdout transcrito, reforzado ahora con las líneas literales de una ejecución real. No se modificó el test para añadir persistencia (no es defecto de producto y evitaría tocar pruebas).

### 11.6 Estado del árbol tras esta ronda

- `git status --short` (verificado tras los edits): solo `M docs/autonomy/reports/UX-04-implementation.md`. La consulta nueva del buzón no aparece porque `/docs/autonomy/consultations/` está excluido del tracking por `.git/info/exclude:7` (igual que las consultas previas); su existencia en disco se confirma con la escritura y la reenumeración del directorio.
- `git diff --stat`: únicamente el informe (80 inserciones, 2 borrados); `src/` y `tests/` intactos → criterio 3 sigue cumplido; ninguna aserción relajada.

### 11.7 Estado actualizado de los criterios de aceptación

| Criterio | Estado tras ronda 2 |
|---|---|
| 1. `UxWorkflowReplay` y flujos nuevos pasan | **Parcial**: T1/T2/T3/T7/T8/T12/T13 + flujos UX-02/UX-03 pasan (evidencia de rondas 1–2, corroborada por el dictamen); **T11 pendiente de permiso de ejecución** (fixture verificado, comando denegado por ACP, escalado en Q-PERM-UX-04-2) |
| 2. Evidencia de flujo completo registrada | **Parcial**: evidencia registrada para todo lo ejecutado (§4–§5, §11.5); el flujo completo incluye T11 sin resultado dinámico y la suite por defecto reservada al verificador |
| 3. No se relajan pruebas para aprobar | **Cumplido**: diff solo documental (§11.6); `VerifyLongReopen` y `DisplayUnitsSmoke` intactos |

**Veredicto ronda 2: PARCIAL (sin cambios hacia PASS por omisión).** Bloqueo restante: permiso ACP para el comando único de T11 (Q-PERM-UX-04-2-9f4c1a7b52) y ejecución del verificador oficial (suite por defecto + T11 si no se autoriza la vía focal). Incertidumbre: sin ejecución autorizada no puede afirmarse que T11 pase ni falle; el fixture verificado por lectura solo acredita disponibilidad y compatibilidad estructural con las expectativas del test, no el resultado físico.

## 12. Ronda 3 — reanudación tras decisión humana; evidencia oficial de T11

### 12.1 Decision registrada y alcance

- `Q-BLOCK-UX-04-3-a150c7be4b.md` (`HUMAN_REQUIRED`): sin reintento autorizado por el agente; conservar estado y evidencia. La decisión humana registrada autoriza la reanudación **sin conceder permisos ACP nuevos** ni cambiar criterios de prueba.
- `Q-PERM-UX-04-2-9f4c1a7b52.md` (`HUMAN_REQUIRED`): el permiso focal de T11 no se concedió por esa vía; exige vía autorizada del verificador, huella del fixture y revisión/build efectivos, y advierte que un PASS de T11 cierra solo ese caso.
- Aplicado: el verificador oficial ejecutó la receta fija T11 con el fixture de huella comprobada y salida propia. **El agente no ejecutó `--ux-long-reopen` ni ningún comando de prueba en esta ronda**; no se repitió la operación denegada ni se sustituyó por otro ejecutor.

### 12.2 Evidencia oficial de T11 (verificada por lectura, no fabricada)

- Origen: verificador oficial, receta fija T11; el agente solo leyó sus artefactos de salida.
- Log `.git/dino2-autonomy/UX-04-focused-1798120355895.log` (leído completo, 1 línea): `PASS T11 · barrido histórico de siete regímenes reabierto con potencia y presión idénticas`.
- CSV `.git/dino2-autonomy/ux04-evidence-fe722d5d6645205e/t11-reapertura-450cc.csv` (leído completo, cabecera + 1 fila): `regimenes=7, archivo_bytes=2886009, calculo_ms=39343.725, reapertura_ms=168.873, paridad=exacta`.
- Resultado declarado por el verificador: `ok: true`, `exit: 0`. Coincide con las expectativas estrictas de `VerifyLongReopen` (`UxWorkflowReplay.cs:222-249`): exactamente 7 regímenes y paridad exacta de RPM/potencia/presión al reabrir. **T11 queda cerrada con resultado dinámico real**, no por omisión.
- Artefacto resultante del verificador: `t01-450cc-con-curvas.dino2` en la misma carpeta de evidencia (binario; no se inspectó ni se modificó).
- `VerifyLongReopen` y `Program.cs` intactos: no se relajó ni sustituyó ninguna aserción (criterio 3).

### 12.3 Estado de los criterios de aceptación tras ronda 3

| Criterio | Estado |
|---|---|
| 1. `UxWorkflowReplay` y flujos nuevos pasan | **Cumplido**: T1/T2/T3/T7/T8/T12/T13 (rondas 1–2, corroboradas por el dictamen) + T11 con evidencia oficial dinámica (§12.2) + flujos UX-02/UX-03 (`--ui-polish`, `--display-units`) |
| 2. Evidencia de flujo completo registrada | **Cumplido para los flujos UX**: este informe + artefactos oficiales de T11. La suite Desktop completa la ejecuta el verificador oficial (política operativa; salida propia autorizada) |
| 3. No se relajan pruebas para aprobar | **Cumplido**: `git status --short` vacío al inicio de la ronda; sin cambios en `src/` ni `tests/` en ninguna ronda |

### 12.4 Pendientes y limitaciones de esta ronda

- **Suite Desktop completa** (roundtrip `MainWindow`, `FourStrokeSmoke`/`ShellSmoke`/`DesktopAuditSmoke`/etc.): reservada al verificador oficial tras la auditoría; no se ejecuta ni se declara PASS ni fallo desde el agente. Se exige su resultado completo sin relajar criterios.
- **DPI real multimonitor** (UX-03-F1): sigue pendiente; las aserciones offscreen no equivalen a arrastre real 100/125/150 %.
- **Huella SHA-256 del fixture**: la genera el verificador autorizado; el agente no la fabricó ni la sustituyó (política `file-hash`).
- **Mediciones**: cifras de la máquina del verificador; no extrapolan a hardware distinto.
- Sin cambios de controles, permisos o criterios; sin push; sin red; sin git de escritura.

**Veredicto ronda 3: los flujos UX de UX-04 están verificados en verde (incluida T11 con evidencia oficial dinámica). Cierre final sujeto a la suite Desktop completa del verificador oficial; no se declara aprobación total por omisión.**