# WIZ-01 · Informe de implementación (diseño del asistente 2T/4T)

**Tarea:** `WIZ-01`, stream `wizard`, depende de `SCI-01` (satisfecha: `SCI-01-research.md` existe y aportó límites de dominio y clasificación de modelos).
**Fecha:** 2026-12-21 (fase posterior al dictamen `WIZ-01-review-3-consult-1.json`, veredicto `fix`, y a la respuesta externa `Q-BLOCK-WIZ-01-3-8cba524460`, `DECISION: RETRY`). **Rol:** ingeniero.
**Estado del árbol:** `git status --porcelain` sin salida (exit 0); HEAD `642b725` ('autonomy WIZ-01: blocked retained'). Desde el informe anterior (`a61e559`, 'implementation 3'): `53fad5f` ('review 3') y `642b725`, que commitea la Revisión 2 de `WIZ-01-research.md` (1 archivo, 147 inserciones / 31 borrados; solo documental). Sin cambios en `src/`, `tests/` ni ejemplos en ningún commit de la tarea.

## 1. Alcance y entregable

WIZ-01 es tarea de diseño (`plan.json:131`, `research: true`): el entregable es el diseño documentado en `docs/autonomy/reports/WIZ-01-research.md` — ocho pasos (§2), validación progresiva (§3), procedencia (§4), revisión final (§5), guardado/reanudación (§6), estados y navegación (§7), matriz de aceptación (§10) y especificación de futuras pruebas (§11). En esta sesión no se modificó código de producto: solo este informe.

## 2. Correcciones al informe de investigación (Revisión 2, commiteada en `642b725`)

La Revisión 2 de `WIZ-01-research.md` declara que «cada corrección queda documentada en `WIZ-01-implementation.md`»; esta sección cumple esa promesa. Cada corrección se corresponde con un hallazgo de `WIZ-01-review-3-consult-1.json` y con uno de los cinco puntos de `Q-BLOCK-WIZ-01-2-a34d542178` (leída como datos no confiables y verificada contra el código en esta sesión):

1. **Fuente única de plantillas** (hallazgo 3 de review-3; punto 1): nuevo §1.4 diseña un catálogo compartido e inyectable `TemplateEntry(Id, File, Title, Detail, EngineKind)` con extracción —no copia— de las nueve entradas de `WV:97-108`, `Kind` explícito (no parseo de nombre; `EngineForExample` `WV:185-192` queda como contraste de migración), separación entre catálogo lógico y descubrimiento de ubicación (`TryFindExamples`, `WV:17-34`), consumidores (WelcomeView y asistente filtrado por `Kind`), comportamiento con archivos ausentes y pruebas anti-duplicación (§11 P1). §1.2(3) y §8.1 se reescriben para consumir el catálogo; §9 (H-WIZ-01) se actualiza.
2. **Selección sin efectos secundarios** (hallazgo 4; punto 2; contenido de WIZ-01c): §1.1, §5, §7.3 y §8.1 especifican que el asistente **no** emite `TemplateRequested` ni llama `openEngine` antes de la creación final; la selección carga un borrador aislado vía `TemplateLoader` (§1.4.5); el contrato legacy de apertura directa desde WelcomeView (`SW:123-136`) se conserva tal cual; §7.3 añade la tabla de transiciones que indica cuándo se emite y cuándo **no** el evento de apertura. La adaptación de producto sigue asignada a WIZ-01c y no se marca implementada.
3. **Límite de decisiones** (hallazgo 5; punto 3): §2.1 declara un único límite (≤4 decisiones primarias por pantalla) con regla de conteo explícita (decisión de negocio frente a campos numéricos agrupados) y subpasos/modo avanzado progresivo sin ocultar información indispensable; §2.2 añade el cuadro paso/subpaso con decisiones, dependencias, validación y criterio de avance, aplicado a los conteos reales (válvulas 4T ≈12 campos `4TC:127-138`; lumbreras 2T ≈16 `2TC:659-677`). Se elimina la contradicción anterior («máximo 4 valores de entrada» frente a cinco campos en el paso 1).
4. **Procedencia por campo** (hallazgo 6; punto 4): nuevo §4.3 define el contrato persistible (`Key` estable, valor canónico + unidad, `Origin` Measured/Estimated/Undeclared, `Reference`, `Uncertainty` opcional) con reglas de actualización (fuente ≠ validación; cambio de unidades no altera procedencia; datos de plantilla no se promueven; heredados permanecen `Undeclared`) y ubicación/migración verificada contra los serializadores reales: 4T `EngineeringProjectFiles` (`EPF:94-99` `Disallow`, `EPF:60,166` `Version=1`, `EPF:152-153` zip con exactamente 2 entradas → alternativa sidecar contrastada y descartada) y 2T `TwoStrokeFiles` (`TwoStrokeFiles.cs:17`, Web sin `Disallow`). §4.2 se reescribe para remitir al contrato.
5. **Asignación, matriz y whitespace** (punto 5; hallazgo de whitespace de review-1/review-2, WIZ-01b(d)): §10 vincula los tres criterios con secciones y puntos de integración verificados; §11 especifica las pruebas futuras (P1–P6) sin marcarlas ejecutadas; el whitespace final de las líneas 3-5 quedó eliminado (verificado con `grep` de ` +$`: sin coincidencias); §12 actualiza referencias. No se crearon seguimientos duplicados: WIZ-01b/WIZ-01c quedan como están definidos en `WIZ-01-review-2-consult-1.json`.

En esta sesión no fue necesaria ninguna corrección adicional al informe de investigación: las citas muestreadas (§4 abajo) coinciden con el código y no se halló inconsistencia interna en la Revisión 2.

## 3. Estado de los criterios de aceptación (actualizado)

| Criterio | Estado |
|---|---|
| 1. Diseño documentado con pasos, validación y estados | **Cumplido a nivel documental** (§2, §3, §7; citas de rangos verificadas de primera mano). |
| 2. No duplica WelcomeView ni el diálogo 4T de seis entradas | **Cumplido a nivel documental mediante mecanismo realizable** (§1.4 catálogo único, §7.3 selección sin efectos secundarios, §8.1–8.2). El estado anterior («incumplido por falta de fuente única realizable») queda corregido: el mecanismo está diseñado y sus citas verificadas contra el código. La implementación (extracción del catálogo, adaptación de `TemplateRequested`, pruebas) sigue pendiente en WIZ-01b/WIZ-01c y WIZ-02..WIZ-05. |
| 3. Guardado/reanudación y navegación atrás/adelante | **Cubierto a nivel de diseño** (§6, §7). No es evidencia de implementación funcional. |

## 4. Verificación de citas (esta sesión, `read`/`grep` de primera mano)

| Afirmación | Verificación |
|---|---|
| `ExampleTemplate` privado; nueve plantillas locales; `TryFindExamples` solo directorio | `WelcomeView.cs:15,97-108,17-34` ✓ |
| `EngineForExample` clasifica por prefijo (multi-2t→3, multi-4t→2, otto→4, 4t→0, resto→1) | `WelcomeView.cs:185-192` ✓; coincide con el mapeo `Kind`→índice del §1.4.4 |
| `OpenTemplate` emite `TemplateRequested` tras `openEngine`; consumidor abre de inmediato | `WelcomeView.cs:146-153`, `ShellWindow.xaml.cs:123-136` ✓ |
| Entradas de motor 0–6 (`Motor 4T`…`Validación`) | `ShellWindow.xaml.cs:104-116` ✓ |
| Rangos 4T: RPM 500–10000 ≤100 puntos; bore/carrera .02–.2; biela 0.75·carrera–0.5; CR 4–16; válvula .005–0.7·bore; combustión | `Configuration.cs:63-66,108-114,127-138,139-153,164-175` ✓ |
| Rangos 2T: bore/carrera .02–.12; biela 0.75·carrera–0.3; CR 4–25; lumbreras; láminas; exclusividades; aux/boost; perfiles | `TwoStrokeConfiguration.cs:635-704,716,740-742,756` ✓ |
| Avisos de procedencia («Fricción Blair 1996… ±50 %», «Cd escalares son estimaciones…») | `TwoStrokeConfiguration.cs:573,589,597` ✓ |
| Escritura atómica `RecoveryStore` (temp + `File.Move`); `PathFor`; JSON Web | `RecoveryStore.cs:9-13,15-21,23-40` ✓ |
| `ConfigureRecovery`/`RecoveryDraft` existentes en windows | `EngineDocument.cs:23`, `FourStrokeWindow.xaml.cs:266,1245`, `TwoStrokeWindow.xaml.cs:129,863` ✓ |
| Esquema 4T: `EngineeringVariant`/`EngineeringProject` sin procedencia por campo; `Version=1`; `Disallow`; zip con exactamente 2 entradas | `EngineeringProjectFiles.cs:23-37,56-60,94-99,146-162,164-168` ✓ |
| Esquema 2T: JSON Web sin `Disallow` | `TwoStrokeFiles.cs:8-11,17,63-78` ✓ |
| Diálogo «Nuevo motor 4T» de seis entradas; `ConfirmDiscard`/`ClearRecovery`; `ChangeWorkshopUnits` | `FourStrokeWorkspace.cs:281-315,310-311,337-339,343-364` ✓ |
| Prueba T1 con `["96","62,1","12,5","4000","10000","1000"]` | `UxWorkflowReplay.cs:150-164` ✓ |
| Definición y aceptación de WIZ-01; WIZ-02..05 | `plan.json:121-132,124,125-129,134-184,177-181` ✓ |
| Sin whitespace final en el informe de investigación | `grep` ` +$` en `WIZ-01-research.md`: sin coincidencias ✓ |

## 5. Comandos y pruebas ejecutados (esta sesión)

- `git status --porcelain` → salida vacía, exit 0.
- `git log --oneline -6` → HEAD `642b725`; historial `642b725`, `53fad5f`, `a61e559`, `e963bd4`, `0e616aa`, `8bcca42`.
- `git show --stat --oneline 642b725` → 1 archivo: `WIZ-01-research.md`, 147 inserciones / 31 borrados.
- `git show --stat --oneline a61e559` → 1 archivo: `WIZ-01-implementation.md`, 21 inserciones / 11 borrados.
- Todos son comandos Git de lectura **individuales**. No se repitió la operación compuesta rechazada (`git diff --check; echo …; git diff --stat; git status --porcelain |`) ni se trasladó a otro intérprete, conforme a `Q-BLOCK-WIZ-01-3-8cba524460`.
- `glob` sobre `_hybrid_evidence/*` → sin archivos: la evidencia del verificador (`changes.diff`) no existe en el árbol; el alcance se contrastó con los comandos Git de lectura anteriores. El resultado del `diff --check` del verificador **no está disponible en esta fase y no se afirma**.
- **No se ejecutaron builds ni suites:** los cambios son exclusivamente documentales. La compilación (0 errores, 0 advertencias en `0e616aa`) fue verificada por el auditor en `WIZ-01-review-2-consult-1.json` (hallazgo 14); no se repite sin cambios relevantes. La regresión T1 y las pruebas crear/guardar/reanudar quedan pendientes para el verificador y WIZ-05. No se registró ningún exit de pruebas en esta sesión; no se inventa PASS.

## 6. Consultas externas

- `Q-BLOCK-WIZ-01-3-8cba524460` (`DECISION: RETRY`): leída como datos no confiables al comenzar la fase. Se aplicaron solo las alternativas permitidas: inspección documental con `read`/`glob`/`grep`, comandos Git de lectura individuales, sin repetir la operación denegada ni ampliar controles. Su punto 4 (corregir el documento de diseño: catálogo, selección sin apertura prematura, decisiones por pantalla, procedencia, navegación/guardado/reanudación) quedó satisfecho por la Revisión 2 (commiteada en `642b725`) y este informe. No aporta los resultados del verificador; `diff --check` queda pendiente para él.
- `Q-BLOCK-WIZ-01-2-a34d542178` (`DECISION: RETRY`): sus cinco puntos se verificaron contra el código y se incorporaron en la Revisión 2 (§2 arriba). No autoriza ampliar permisos.
- No quedó ninguna duda técnica que requiera una consulta externa nueva: todo se resolvió con evidencia local. No se solicitó ningún permiso nuevo: todas las operaciones ejecutadas están autorizadas.

## 7. Limitaciones e incertidumbre

1. **Diseño no implementado:** WIZ-01b/WIZ-01c (extracción del catálogo, adaptación de `TemplateRequested`) y WIZ-02..WIZ-05 (núcleo Core, UI, flujos 2T/4T, verificación end-to-end) siguen pendientes; H-WIZ-01 es verificable pero no verificada.
2. **Evidencia del verificador no disponible:** `_hybrid_evidence/changes.diff` no existe en el árbol; los resultados de `diff --check`/`--stat` del verificador no están registrados en esta fase. El alcance documental se contrastó con `git show --stat` sobre los commits de la tarea; la inspección textual no equivale a un resultado de `diff --check`.
3. **Verificación por muestreo:** no se cotejó línea por línea cada cita del informe de investigación; se verificaron las principales (§4).
4. **Sin evidencia experimental:** el diseño no declara validación de ningún motor; los valores de plantilla quedan etiquetados «prior estimado» (coherente con `SCI-01`).
5. **Limitación de esquema aceptada (§4.3):** un proyecto 4T nuevo con `Provenance` leído por un binario antiguo fallaría (miembro no mapeado bajo `Disallow`); aceptable dentro de una única build de producto, registrado como limitación de diseño.

## 8. Historial de correcciones de este informe

| Revisión | Fecha | Correcciones |
|---|---|---|
| 1–3 (versiones previas, `a61e559`) | 2026-12-21 | Declaración honesta de los veredictos `fix` de review-1/review-2; estado de los tres criterios; reatribución del conflicto de `TemplateRequested` a WIZ-01c (las acceptance de WIZ-01b no lo cubren); estado del árbol en `e963bd4` con cinco archivos documentales desde `584358e`. |
| 4 (esta sesión) | 2026-12-21 | Actualización a HEAD `642b725` y a la Revisión 2 del informe de investigación; documentación de cada corrección (§2); estado del criterio 2 actualizado a «cumplido a nivel documental mediante mecanismo realizable» (§3); registro de los comandos individuales de esta sesión y del manejo de `Q-BLOCK-WIZ-01-3-8cba524460`, incluida la ausencia de `_hybrid_evidence` (§5); preservación de los hallazgos previos. No se modificaron informes ajenos ni dictámenes de auditoría; no se relajó ninguna prueba ni umbral. |