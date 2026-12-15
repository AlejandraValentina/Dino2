# Dino2 1.3 — Informe general de auditoría de usabilidad y experiencia de usuario

**Fecha de ejecución:** 15/12/2026 · **Binario auditado:** portable `Dino2-1.3-win-x64.zip` (extracción independiente en `%TEMP%\opencode\dino2-usability`) · **Repo:** main `7f2f05a`, versión publicada `v1.3.0` (`a5217b7`) · **Alcance respetado:** sin tocar main, solver ni proyecto V4; sin implementar mejoras; sin push.

Este informe responde al encargo de auditoría integral de usabilidad frente a simuladores comerciales. Los documentos hermanos contienen el detalle: `AUDITORIA-USABILIDAD.md`, `PRUEBAS-PRIMER-USO.md`, `RESULTADOS-ESCENARIOS.csv`, `AUDITORIA-VISUAL.md`, `COMPARACION-COMERCIAL-UX.md`, `FUNCIONALIDADES-FALTANTES.md`, `MATRIZ-PROBLEMAS-USABILIDAD.csv`, `PROPUESTA-INTERFAZ.md`, `PLAN-MEJORAS-PRIORIZADO.md` y `DICTAMEN-FINAL.md`. Hay 48 capturas reales en `capturas/` y un proyecto real guardado desde la UI en `proyectos-escenario/escenarioA-2t-125cc.dino2.json` (1.411.671 bytes).

## 1. Entorno y método (honestidad metodológica)

- Resolución física de la sesión RDP: 1536×864, escalado Windows 125 % (`GetDpiForSystem = 120`), una sola pantalla. Las capturas se obtuvieron con `PrintWindow(PW_RENDERFULLCONTENT)` porque el volcado de pantalla completa (`BitBlt`/`ImageGrab`) falla en esta sesión. Consecuencia documentada en `AUDITORIA-VISUAL.md`: el ~5 % inferior del bitmap (barra de estado, pie de navegación) puede aparecer recortado en las imágenes aunque el elemento existe (verificado por UIA). Ningún hallazgo se apoya solo en ese artefacto.
- Automatización por UI Automation (Invoke/SelectionItem/ValuePattern) con temporización por reloj de pared y sondeo de la barra de estado cada 5–12 s. `SendKeys` está bloqueado en esta sesión: los diálogos nativos de archivo se operaron por `WM_COMMAND` y la ruta de guardado se resolvió con procedimientos equivalentes a los de un usuario (aceptar nombre sugerido), documentado en `PRUEBAS-PRIMER-USO.md`. Los «clics» de `RESULTADOS-ESCENARIOS.csv` son **acciones UIA equivalentes**, no clics humanos literales.
- Perfil de usuario: la primera captura se contaminó con una preferencia previa de la máquina de desarrollo (`HP` en `%LOCALAPPDATA%\Dino2\display-power.txt`, 03/12/2026). Se apartó el perfil, se re-ejecutó en limpio (default `kW`) y se restauró el perfil original al terminar. El perfil de auditoría quedó en `%TEMP%\opencode\dino2-profile-audit-run` (autosaves de recuperación de 1,1–5,7 MB por documento).
- No hubo usuarios humanos: es una evaluación heurística experta con ejecución real. Las afirmaciones sobre aprendizaje se limitan a lo observado por un evaluador que siguió el recorrido de primer uso sin consultar el código hasta completar los escenarios; las líneas de código citadas se verificaron después.

## 2. Qué es Dino2 1.3 visto por un usuario nuevo (inventario real)

Al abrir `Dino2.Desktop.exe` no hay pantalla de bienvenida: aparece directamente **Motor 4T** con la plantilla sintética cargada, modelo físico `v4 · conductos 1D MUSCL` y combustión `Wiebe escalada (estimada)`, dos banners de aviso permanentes y el mensaje «Sin simulación para la configuración actual». El panel lateral ofrece 7 destinos (Motor 4T, Motor 2T, Multicilíndrico 4T, Multicilíndrico 2T, Otto ideal, Calibración, Validación) más, abajo, Herramientas de diseño y Configuración. No existe menú global (Archivo/Editar/Ayuda) en ninguna ventana: cada documento repite su propia barra de botones con conjuntos distintos.

Volumen de interfaz medido en el Desktop (conteos sobre `src/Dino2.Desktop`):

| Superficie | Medición |
|---|---|
| Documentos en la shell | 7 (4T, 2T, Multi 4T, Multi 2T, Otto, Calibración, Validación) |
| Parámetros 4T (editor) | 53 `EngineParameter` en 8 grupos + Evidencia + JSON avanzado |
| Controles 2T (editor) | ≈86 en 6 grupos (7/17/26/11/14/11 por grupo, medidos por UIA) |
| Pestañas de análisis | 4T: 11 · 2T: 8 · Calibración: 12 (6+6 anidadas) |
| Botones de comando 2T | 21 en tres filas (archivo/cálculo + contornos/ramas + mapas Cd) |
| Diálogos/modales propios | Herramientas de diseño, Transfers 1D por cara, Opciones científicas (JSON), Configuración, confirmaciones genéricas, `MessageBox.Show` en 22 sitios |
| Cuadros Abrir/Guardar en código | 26 `OpenFileDialog` + 35 `SaveFileDialog` |
| Ayudas `ToolTip` / nombres accesibles | 136 / 124 apariciones (cobertura parcial y desigual) |
| Ejemplos en el portable | 14 archivos en `examples/` (sin galería en la UI) |

La conclusión estructural es inmediata: **Dino2 expone de entrada la totalidad de su superficie de ingeniería** —incluidos modelos experimentales, tolerancias numéricas y bancos de calibración— sin una capa de revelación progresiva efectiva. Que existan prefijos «Básico ·» / «Avanzado ·» en el selector de grupos 2T no cambia la experiencia: ambos niveles conviven en el mismo desplegable plano.

## 3. Resultados por escenario (síntesis; detalle en el CSV)

| Esc. | Resultado real | Tiempo de solver (el que declara la app) | Bloqueo principal |
|---|---|---|---|
| A — 2T 125 cc desde cero | Completado tras 2 intentos fallidos; plantilla = 124,8 cm³ ya en el arranque | Éxito limpio: 24,95 s (3 RPM); repetición 24,19 s | Edición plausible → 0/5 puntos «Fuera de dominio» sin guía inline (ver U-03) |
| B — 2T competición (aux + boost + powervalve) | Completado vía Herramientas → Escape avanzado 1.3 | 46,48 s (3/3) | Funciones invisibles en el editor principal; solo en Herramientas o en JSON |
| C — 4T completo | Completado (grilla reducida a 4 RPM por el auditor) | 29.916 ms (4/4) | Default v4 MUSCL + 11 RPM sin estimación previa de costo |
| D — Herramientas de diseño | Lumbreras/Áreas/Cámaras/Admisión/Avanzado recorridas; aplicación de escape no ejecutada | — | Panel derecho recortado a 1240 px; gráfico de áreas-tiempo sin ejes |
| E — Optimización A/B + estudio | A/B ejecutado; estudio 1 parámetro × 3 configs terminado | Estudio ≈129 s de pared | Dos sistemas de variantes (A/B del documento vs «Proyecto y variantes») |
| F — Multicilíndricos | Multi 4T 3 cil. y Multi 2T 2 cil. simulados | 8,01 s (3/3) y ~35 s (2/2) | Fases duplicadas deshabilitan Simular con explicación solo en la barra de estado |
| G — Errores | Formato inválido, CR negativa, dominio AFR, cancelación | Cancelación OK a los ~6 s | La causa suele estar lejos del control que el usuario mira |

## 4. Veredicto en una lectura

Dino2 1.3 es **potente, honesto científicamente y operable por un experto**, pero **no es fácil de aprender para un usuario nuevo**: exige inferir el modelo mental de la aplicación (7 documentos, 3 vías de navegación, 2 sistemas de variantes, banners permanentes en jerga) antes de poder configurar un motor convencional. Los defectos no son de solver sino de **organización de la complejidad**: la información existe (resúmenes de procedencia, Esquema técnico navegable, diagramas enlazados a campos, validación inmediata, cancelación, preview de costo en estudios), pero está enterrada, duplicada o sin jerarquía. Por eso **no hace falta un rediseño completo**: basta un conjunto focalizado de cambios de Desktop (sección 6) para obtener una mejora considerable sin tocar el solver.

Respuestas cortas a las ocho preguntas del dictamen (desarrollo completo en `DICTAMEN-FINAL.md`):

1. **¿Fácil de aprender?** No en primer uso; sí tras superar la primera barrera conceptual, gracias a plantillas y diagramas.
2. **¿Qué confunde?** Navegación triple (árbol × grupos × pestañas), dos sistemas de variantes, jerga de banners, parámetros deshabilitados sin motivo y diagnósticos a 38 columnas de distancia.
3. **¿Qué requiere demasiados pasos?** Configurar subsistemas 2T (5–6 cambios de grupo con combo de 2 clics por grupo), encontrar aux/boost/PV/Blair y recuperar un error de dominio.
4. **¿Qué falta realmente?** Asistente/plantillas visibles, galería de ejemplos en la UI, buscador global siempre visible, resumen de configuración activo y validación explicada junto al botón Simular. El resto (optimizador automático, undo) es opcional.
5. **Frente a comerciales:** EngMod2T separa construir/simular/post-procesar y ofrece utilidades pre-simulación (STA, lumbreras, escape afinado) hoy ausentes como chequeo guiado en Dino2; GT-POWER/WAVE aportan guided builders y comparación de sesiones. Dino2 está **mejor** que esa referencia pública en A/B directo, preview de costo, cancelación clara y honestidad de dominio; **peor** en arranque guiado y descubribilidad.
6. **Qué reorganizar:** revelación progresiva real (Básico por defecto), una sola vía de variantes visible, Herramientas integradas en el editor 2T, banners colapsables y menús/Ayuda globales.
7. **Mayor impacto con menor cambio:** (a) pantalla inicial con elección de motor + plantilla; (b) mensaje de validación junto a Simular y resumen de dominio; (c) formateo numérico; (d) panel live de «qué está activo» (aux/boost/PV/Blair); (e) arreglos puntuales (Otto duplicado, pie «1.2», paneles de Herramientas).
8. **¿Rediseño?** No. Correcciones focalizadas de Desktop, en el orden del `PLAN-MEJORAS-PRIORIZADO.md`.

## 5. Hallazgos por severidad (resumen de la matriz)

Matriz completa en `MATRIZ-PROBLEMAS-USABILIDAD.csv` (25 hallazgos U-01…U-25).

- **U0 (1):** U-03 — fallos de dominio silenciosos que vacían las curvas sin señalar parámetro ni rango válido.
- **U1 (8):** arranque sin guía, ausencia de menú/ayuda global, Simular deshabilitado sin explicación, Herramientas de diseño recortadas/enums como texto, funciones de competición invisibles, resumen geométrico enterrado, diagnóstico P-V/ciclo enterrado tras scroll.
- **U2 (11):** navegación inconsistente entre documentos, doble sistema de variantes, banners permanentes, unidades/decimales inconsistentes, tablas de 38 columnas, progreso con volcado interno del solver, ejemplos no descubribles.
- **U3/U4 (5):** formateo numérico, Otto «Guardar como…» duplicado, pie «Dino2 1.2», iconos repetidos, undo/historial ausentes.

## 6. Conjunto mínimo recomendado (detalle y orden en PLAN-MEJORAS-PRIORIZADO.md)

1. Pantalla de inicio / asistente de creación con plantillas rotuladas y procedencia (solo Desktop).
2. Validación visible junto a Simular (qué campo, qué regla, qué rango) y resumen de dominio en Curvas cuando hay puntos fuera de dominio.
3. Formateo de cantidades de entrada/salida (decimales con sentido; nunca 15,033440717137054).
4. Resumen «activo» permanente en 2T (admisión, scavenging, aux/boost/PV, Cd) con acceso directo a su editor.
5. Arreglos puntuales: Otto duplicado, pie de versión, menús globales mínimos + Ayuda, buscador siempre visible, paneles de Herramientas adaptativos.

## 7. Limitaciones de esta auditoría

Sin usuarios humanos ni medición de clics literales; resolución/escalado únicos por sesión RDP (no se probaron 100 %/150 % en hardware real: ver `AUDITORIA-VISUAL.md`); la comparación comercial se basa **solo** en documentación pública oficial obtenida por lectura (no se ejecutó ningún simulador comercial ni se afirma ningún tiempo/clic ajeno); el escenario D no aplicó un escape generado al proyecto (quedó como visualización + exportaciones existentes en código); el conjunto exacto de ediciones que disparó el fallo de dominio del escenario A no se aisló por bisección (coste de simulación) y se declara como tal.
