# UX-04 — Informe de implementación (stream ux)

**Fecha:** 2026-12-24 · **Tarea:** Verificación de flujo completo tras cambios UX (re-ejecutar `UxWorkflowReplay` y flujos nuevos, registrando evidencia). **Estado:** verificación ejecutada; resultado **PARCIAL** — todos los flujos disponibles pasaron; T11 (`--ux-long-reopen`) queda pendiente por falta de fixture legado (escalado al buzón) y la suite por defecto queda para el verificador oficial.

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