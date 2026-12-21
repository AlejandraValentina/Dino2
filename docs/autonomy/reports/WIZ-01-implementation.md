# WIZ-01 · Informe de implementación (diseño del asistente 2T/4T)

**Tarea:** `WIZ-01`, stream `wizard`, depende de `SCI-01` (satisfecha: `SCI-01-research.md` existe y aportó límites de dominio y clasificación de modelos).
**Fecha:** 2026-12-20. **Rol:** ingeniero. **Estado del árbol:** limpio (`git status --short` sin salida al inicio de la sesión).

## 1. Alcance y entregable

WIZ-01 es una tarea de diseño (`plan.json:121-132`, `research: true`): su entregable es el diseño documentado, no código de producto. El diseño completo está en `docs/autonomy/reports/WIZ-01-research.md` (commit `e0c7f98 autonomy WIZ-01: research`), que cubre:

- **Pasos (§2):** 8 pasos (tipo+plantilla, unidades/geometría, distribución/lumbreras, admisión, escape, combustible/combustión, condiciones, revisión final), ≤4 decisiones primarias por pantalla, derivados como lectura.
- **Validación progresiva (§3):** rangos existentes de Core (`4TC:63-169`, `2TC:635+`), sin rangos nuevos; validador puro por paso; puerta suave al avanzar y puerta dura al crear.
- **Estados y navegación (§7):** máquina de estados determinista `Draft → pasos 0..7 → Review → Created`, atrás siempre permitido, delante con puerta suave, retrocompatibilidad de plantillas con decisión explícita.
- **Medido vs estimado (§4):** taxonomía Medido/Derivado/Plantilla (prior estimado)/Hipótesis reutilizando `ConfigurationNotices()` (`2TC:573`), `CdLibrary dataKind`, `ScavengingEvidence.Measured`; nunca «validado».
- **Guardado/reanudación (§6):** patrón atómico `RecoveryStore` (`RS:15,23-34`), borrador serializable en Core, revalidación al reanudar, limpieza al crear/descartar.
- **No duplicación (§1, §8):** reutiliza `TryFindExamples` (`WV:17,95-107`), el evento `TemplateRequested` (`WV:183`) y el ruteo `openEngine` (`WV:36,149,212`); el diálogo de seis entradas `CreateWorkshopProject` (`FSW:281-315`) y la prueba T1 (`UWR:150-164`) quedan intactos.

En esta sesión no se modificó código de producto ni el informe de investigación (no hubo correcciones que documentar).

## 2. Verificación del diseño contra el código (esta sesión)

Comprobación de citas por muestreo con `read`/`grep` (todas coinciden con el estado actual del código):

| Afirmación del diseño | Verificación |
|---|---|
| Rangos 4T: bore/carrera .02–.2 m, biela 0.75·carrera–0.5 m, CR 4–16 | `Configuration.cs:110-113` ✓ |
| RPM 4T: 500–10000, fin ≥ inicio, paso positivo, ≤100 puntos | `Configuration.cs:63-66` ✓ |
| Válvula 4T: diámetro .005–0.7·bore | `Configuration.cs:129` ✓ |
| Cadena completa `Validate` 4T con `Speeds`/`Ducts` | `Configuration.cs:164-169` ✓ |
| Rangos 2T: bore/carrera .02–.12 m, biela 0.75·carrera–0.3 m, CR 4–25 | `TwoStrokeConfiguration.cs:643-648` ✓ |
| Lumbreras transfer/escape, reed, exclusividad disco/pistón | `TwoStrokeConfiguration.cs:659-691` ✓ |
| Combustión 2T (turbulenta, knock, entrainment, powervalve) | `TwoStrokeConfiguration.cs:693-697,716,740-742` ✓ |
| `MotorcycleTemplate` y `ConfigurationNotices()` | `TwoStrokeConfiguration.cs:557,573` ✓ |
| Escritura atómica `RecoveryStore` (temp + `File.Move`) | `RecoveryStore.cs:23-34` ✓ |
| Diálogo «Nuevo motor 4T» de seis entradas intacto | `FourStrokeWorkspace.cs:281-315` ✓ |
| Prueba T1 con `["96","62,1","12,5","4000","10000","1000"]` | `UxWorkflowReplay.cs:150-164` ✓ |
| Entradas de motor en la shell (índices 0–6) | `ShellWindow.xaml.cs:104-116` ✓ |
| Plantillas y `TryFindExamples` en WelcomeView | `WelcomeView.cs:17,95-107,183` ✓ |
| `INVENTARIO.md §5.3` declara el hueco del asistente | línea 55 ✓ |
| `SCI-01` sin validación experimental (`NOT VALIDATED`) | `SCI-01-research.md:20` ✓ |

Consultas externas: no hay solicitudes ni respuestas de consulta para WIZ (revisión de `docs/autonomy/consultations/`); el diseño no requería datos externos.

## 3. Mapeo a la aceptación

| Criterio | Dónde se cumple |
|---|---|
| Diseño documentado en docs/autonomy/ con pasos, validación y estados | `WIZ-01-research.md` §2, §3, §7 |
| No duplica WelcomeView ni el diálogo 4T de seis entradas | `WIZ-01-research.md` §1, §8.1–8.2 (verificado contra código en §2 de este informe) |
| Cubre guardado/reanudación y navegación atrás/adelante | `WIZ-01-research.md` §6, §7 |

## 4. Comandos y pruebas ejecutados

- `git status --short` (salida vacía), `git log --oneline -15` (confirma `e0c7f98` con la investigación). Solo Git de lectura.
- `read`/`glob`/`grep` sobre las rutas citadas arriba.
- **No se ejecutaron builds ni suites:** no hay cambios de código en esta tarea (diseño puro); la política de la tarea indica no repetir builds sin cambios relevantes y deja las suites de aceptación al verificador/orquestador. La regresión T1 (`UxWorkflowReplay.VerifyWizard`) queda referenciada en el diseño como requisito de WIZ-05, no ejecutada aquí.

## 5. Limitaciones e incertidumbre

1. **Diseño no implementado:** WIZ-02..WIZ-05 (núcleo Core, UI, flujos 2T/4T, verificación end-to-end) siguen pendientes; la hipótesis H-WIZ-01 del diseño es verificable pero no verificada.
2. **Verificación por muestreo:** se comprobaron las citas clave de rangos, plantillas, recuperación y prueba T1; no se cotejó línea por línea cada cita del informe de investigación.
3. **Sin evidencia experimental:** el diseño no declara validación de ningún motor; los valores de plantilla quedan etiquetados «prior estimado» (coherente con `SCI-01:20`).
4. **Sin consultas externas:** ninguna duda de diseño requirió escalar al buzón en esta sesión.