# WIZ-01 · Informe de implementación (diseño del asistente 2T/4T)

**Tarea:** `WIZ-01`, stream `wizard`, depende de `SCI-01` (satisfecha: `SCI-01-research.md` existe y aportó límites de dominio y clasificación de modelos).
**Fecha:** 2026-12-20 (revisión posterior al dictamen `WIZ-01-review-1.json`, veredicto `fix`). **Rol:** ingeniero.
**Estado del árbol:** `git status --short` sin salida; el diff desde `584358ebaebfb93fb96751aa9e0fce85bd84d5f3` es exclusivamente documental (añade `WIZ-01-implementation.md`, `WIZ-01-research.md` y `WIZ-01-review-1.json`); sin cambios en `src/`, `tests/` ni ejemplos.

## 1. Alcance y entregable

WIZ-01 es una tarea de diseño (`research: true`): su entregable es el diseño documentado en `docs/autonomy/reports/WIZ-01-research.md`, que cubre:

- **Pasos (§2):** 8 pasos (tipo+plantilla, unidades/geometría, distribución/lumbreras, admisión, escape, combustible/combustión, condiciones, revisión final).
- **Validación progresiva (§3):** rangos existentes de Core (`Configuration.cs:63-66,108-175`; `TwoStrokeConfiguration.cs:635-697`), validador puro por paso, puerta suave al avanzar y puerta dura al crear.
- **Estados y navegación (§7):** máquina de estados determinista `Draft → pasos 0..7 → Review → Created`; atrás conservador, adelante con errores marcados, creación bloqueada hasta corregir.
- **Medido vs estimado (§4):** taxonomía Medido/Derivado/Plantilla (prior estimado)/Hipótesis reutilizando `ConfigurationNotices()`, `CdLibrary dataKind`, `ScavengingEvidence.Measured`; nunca «validado».
- **Guardado/reanudación (§6):** patrón atómico `RecoveryStore.cs:23-39` (archivo temporal + `File.Move`), borrador serializable, autoguardado, restauración y revalidación al reanudar.

En esta sesión no se modificó código de producto ni el informe de investigación: el dictamen `WIZ-01-review-1.json` asigna las correcciones de diseño al seguimiento **WIZ-01b** (ya existente, `dependsOn: WIZ-01`), que no se duplica aquí.

## 2. Estado real del diseño tras el dictamen (corrección de observaciones)

El dictamen `WIZ-01-review-1.json` (veredicto `fix`) corrige la versión anterior de este informe, que afirmaba los tres criterios cumplidos. Estado verificado:

| Criterio | Estado |
|---|---|
| 1. Cobertura documental (pasos, validación, estados) | **Cumplido a nivel documental** (§2, §3, §7; citas de rangos comprobadas). No subsana las inconsistencias de diseño siguientes. |
| 2. No duplica WelcomeView | **Incumplido por falta de fuente única realizable.** `WelcomeView.cs:15` declara `ExampleTemplate` privado; `WelcomeView.cs:97-108` construye localmente las nueve plantillas; `TryFindExamples` (`WelcomeView.cs:17-34`) solo devuelve un directorio. §1.2/§8.1 afirman mostrar «los mismos ExampleTemplate» sin copiar la lista, sin especificar extracción de catálogo compartido ni clasificación 2T/4T. Implementarlo literalmente obligaría a duplicar metadatos o a un refactor no diseñado. |
| 3. Guardado/reanudación y navegación | **Cubierto a nivel de diseño** (§6, §7). Son especificaciones para WIZ-02/WIZ-05, no evidencia de implementación funcional. |

Deficiencias adicionales del diseño (pendientes en WIZ-01b, no corregidas aquí):

1. **Conflicto de flujo en `TemplateRequested`:** §1.1 indica emitirlo al elegir plantilla, pero `ShellWindow.xaml.cs:123-136` responde abriendo inmediatamente el archivo (`OpenProjectFileAsync`) y añadiéndolo a recientes. Eso no equivale a precargar el borrador y crear el proyecto al final; falta especificar una adaptación que evite la apertura prematura sin crear un canal paralelo.
2. **«Pocas decisiones por pantalla» contradictorio:** §2.1 promete ≤4 entradas, pero el paso 1 enumera unidades, diámetro, carrera, biela y compresión; el paso 2 4T comprende seis campos básicos por válvula ×2 (`Configuration.cs:15-16,127-138`) y el paso 2 2T diez campos de transfer/escape más seis de láminas (`TwoStrokeConfiguration.cs:659-677`). No se definen defaults, campos primarios, modo avanzado ni subpasos.
3. **Persistencia de procedencia insuficientemente especificada:** §4.2 afirma que las etiquetas por campo se escriben en el proyecto y aparecen en el workspace, pero `EngineeringProject`/`EngineeringVariant` (`EngineeringProjectFiles.cs:36-89`) no contienen etiquetas por campo; `StoredFourStrokeResult` (líneas 23-32) solo comprueba la procedencia del resultado. Falta diseñar extensión de esquema o sidecar, o limitar la afirmación al borrador.

## 3. Verificación de citas (esta sesión)

Comprobación por muestreo con `read`/`grep`, todas coinciden con el código actual:

| Afirmación | Verificación |
|---|---|
| `ExampleTemplate` privado, sin campo de tipo de motor | `WelcomeView.cs:15` ✓ |
| `TryFindExamples` solo devuelve directorio | `WelcomeView.cs:17-34` ✓ |
| `TemplateRequested` abre el archivo inmediatamente y añade a recientes | `ShellWindow.xaml.cs:123-136` ✓ |
| Rangos 4T (bore/carrera .02–.2 m, biela 0.75·carrera–0.5 m, CR 4–16, RPM 500–10000) | `Configuration.cs:63-66,108-175` ✓ |
| Rangos 2T (bore/carrera .02–.12 m, biela 0.75·carrera–0.3 m, CR 4–25, lumbreras/reed) | `TwoStrokeConfiguration.cs:635-697` ✓ |
| Escritura atómica `RecoveryStore` (temp + `File.Move`) | `RecoveryStore.cs:23-39` ✓ |
| Diálogo «Nuevo motor 4T» de seis entradas intacto | `FourStrokeWorkspace.cs:281-315` ✓ |
| Prueba T1 con `["96","62,1","12,5","4000","10000","1000"]` | `UxWorkflowReplay.cs:150-164` ✓ |

Consulta externa `Q-BLOCK-WIZ-01-1-854f25f8bb`: leída como datos no confiables. Su respuesta (`DECISION: RETRY`) solo resuelve la alternativa documental tras el rechazo de Node; no aporta evidencia que corrija el diseño y no autoriza ampliar permisos. No se repitió la operación denegada.

## 4. Comandos y pruebas ejecutados

- `git status --short` (salida vacía), `git diff --stat HEAD` (sin diferencias pendientes). Solo Git de lectura.
- `read`/`glob`/`grep` sobre las rutas citadas arriba.
- **No se ejecutaron builds ni suites en esta sesión:** no hay cambios de código (diseño puro). La compilación (0 advertencias, 0 errores) fue verificada por el auditor en el dictamen; las suites de aceptación corresponden al verificador/orquestador.
- **Pendiente para el verificador y WIZ-05:** regresión T1 (`UxWorkflowReplay.VerifyWizard`) y pruebas crear/guardar/reanudar, con el criterio comprobable de conservar el diálogo 4T existente y completar ambos flujos sin afirmar resultados anticipados. No se registró ningún exit de pruebas en esta sesión; no se inventa PASS.

## 5. Limitaciones e incertidumbre

1. **Criterio 2 incumplido:** el diseño no es realizable tal como está redactado respecto a la reutilización de WelcomeView; la corrección queda en WIZ-01b (catálogo compartido, filtrado 2T/4T, presupuesto de decisiones por paso, persistencia de procedencia, whitespace de `WIZ-01-research.md:3-5`).
2. **Diseño no implementado:** WIZ-02..WIZ-05 (núcleo Core, UI, flujos 2T/4T, verificación end-to-end) siguen pendientes; la hipótesis H-WIZ-01 es verificable pero no verificada.
3. **Verificación por muestreo:** no se cotejó línea por línea cada cita del informe de investigación.
4. **Sin evidencia experimental:** el diseño no declara validación de ningún motor; los valores de plantilla quedan etiquetados «prior estimado» (coherente con `SCI-01:20`).
5. **Sin pruebas propias:** no hay evidencia de ejecución de pruebas en esta sesión; las suites obligatorias las ejecuta el verificador tras la auditoría.