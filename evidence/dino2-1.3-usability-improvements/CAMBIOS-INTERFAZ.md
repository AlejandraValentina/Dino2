# Cambios de interfaz — detalle por archivo (solo `src/Dino2.Desktop` + script de publicación + arnés de pruebas)

Commits: `d991038` (grueso), `1b49ca8` (precisión/inelegibilidad), `69bc9ec` (publicación 1.3.1), `c43caf8` (% en comparaciones), `348bd5b` (texto de combos 4T + estilo del rail). `git diff 7f2f05a..HEAD -- src/Dino2.Core` vacío.

## Nuevos archivos

- `src/Dino2.Desktop/UxPreferences.cs` — preferencias persistentes (modo, saltar bienvenida, último motor, recientes) vía `RecoveryStore`; `EnumHumanLabelConverter`; `EngineeringFormat` (solo presentación no editable, 10 cifras).
- `src/Dino2.Desktop/WelcomeView.cs` — pantalla inicial (tarjetas, recientes, 9 plantillas desde `examples/`, investigación) + `HelpWindow` (clasificación de modelos y acceso al manual).
- `src/Dino2.Desktop/VerificationView.cs` — panel «Verificar» con filas Correcta/Advertencia/Bloqueante/Requiere simulación y botón Ir al campo.
- `scripts/publish-dino2-1.3.1.ps1` — publicación 1.3.1 (versión, ejemplos nuevos de plantillas, `manual-desktop.md`, `RELEASE.json`, SHA-256).
- `tests/Dino2.Desktop.Tests/Ux131Captures.cs` + rama `--ux131-captures` en `Program.cs` — arnés de evidencia (no se distribuye en el portable).

## Shell y navegación

- `ShellWindow.xaml`: menú global (Archivo/Editar/Ver/Herramientas/Ayuda), botón Inicio en el rail, barra de resumen del motor con botón Verificar, botón de vista Verificar. Pie actualizado a 1.3.1.
- `ShellWindow.xaml.cs`: arranque con bienvenida salvo preferencia de apertura directa; resumen temporizado desde `EngineSummaryText()` del documento activo (con fallback a los resúmenes GeometrySummary/Summary existentes); handlers de menú que invocan los botones reales de cada documento; aplicación del modo a documentos creados y existentes; último motor registrado.
- `EngineDocument.cs`: virtuales `EngineSummaryText`, `DescribeVerification`, `ApplyDisplayMode`, `OpenProjectFileAsync`.
- `Styles.xaml`: estilo compartido `Dino2.NavButton` (fondo transparente de rail) para Inicio/Configuración/Herramientas; `SidebarIcons.cs`: icono `Validation` propio (escudo).

## Documentos

- **2T** (`TwoStrokeWindow.xaml/.cs`, `TwoStrokeEditor.cs`): resumen fijo arriba; `InputProblem` como aviso con foco (matching por núcleo del rótulo); aviso de dominio en Curvas; colores por magnitud en curvas; modo básico (grupo Resolución y subcampos avanzados plegados, texto de modo, tooltips de ayuda y de deshabilitación FMEP/Cd); verificación y resumen propios; apertura de plantillas como copia independiente.
- **4T** (`FourStrokeWindow.xaml/.cs`): `InputProblem` con estilo y prefijo; matching mejorado; texto de combos sin «ComboBoxItem:»; estado con nombre humano de modelo; motivo de inelegibilidad del contraste de malla con las propiedades que difieren; columnas de Resultados con Detalle en tercera posición; fallos agregados en el resumen de Curvas; modo básico por pestañas (Ley escalada/Evidencia/Avanzada/Mapas Cd); colores por magnitud; verificación y resumen propios.
- **Multi 4T:** `InputProblem` nuevo con foco a fases/propiedades; fases de ejemplo anunciadas; combos MUSCL/Wiebe prescrita con etiquetas humanas; modo básico (Comb. v2); resumen y verificación propios.
- **Multi 2T:** `InputProblem` nuevo; modo básico (grupo Resolución fuera del combo); progreso sin volcado interno; tooltip FMEP; resumen y verificación propios.
- **Otto:** botón duplicado corregido (Guardar / Guardar como…); apertura de plantillas como copia.

## Herramientas y resto

- `DesignToolsWindow.cs`: paneles de 340 px; combos para Tipo de lumbrera y Modo/«También en auxiliares» de powervalve (compatibles con `Parse`/`SetFieldValue` existentes); Áreas-tiempo con ejes, extremos y leyenda dibujados.
- `TransferFaceEditorWindow.cs`: columnas en mm/[mm²] con wrappers `*Millimetres`/`*Mm2` (conversión solo de presentación; `ToPath()` sigue en SI).
- `EngineWorkspace.cs`: «Guardar configuración actual como variante» y «Usar ajuste numérico alternativo».
- `TwoStrokeStudyPanel.cs`: rótulos Inicio/Fin/Paso sobre cada caja del eje.
- `DesktopLayout.cs`: unidad «%» en cabeceras de comparación.

## Decisiones deliberadas

- **Precisión de campos intocable:** se intentó formatear los TextBox a 10 cifras y la suite lo cazó (rompía la igualdad exacta que exige `DuctResolution.CanEvaluate`); revertido a `"R"` round-trip. La presentación limpia queda para tablas/resúmenes (G6 ya existente).
- **Sin tocar Core:** toda la verificación previa reutiliza `Validate()`, resúmenes y contadores existentes; el panel Verificar no afirma dominio cuando este depende del estado simulado.
- **Básico por defecto con escape en 2 acciones:** cualquier campo avanzado se alcanza activando Modo Avanzado en el menú Editar o siendo enfocado desde un error/verificación (que lo reactivan solos).
