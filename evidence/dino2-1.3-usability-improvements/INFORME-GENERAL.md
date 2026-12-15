# Dino2 1.3.1 — Informe general de la revisión de interfaz

**Rama:** `feature/dino2-1.3-usability` (sin push) · **Base:** main `7f2f05a` + commit documental de la auditoría `318a0e6` · **Código:** `d991038` + `1b49ca8` + `69bc9ec` (script de publicación) + `c43caf8` + `348bd5b` · **Solver:** `git diff 7f2f05a..HEAD -- src/Dino2.Core` vacío (también Storage y Cli sin cambios). **`verify.ps1` completo: exit 0.**

## Qué se implementó (niveles 0, 1 y 2 importante del plan de la auditoría)

- **Pantalla inicial** (`WelcomeView.cs`): motores como tarjetas, plantillas de `examples/` del portable como copias editables (nunca sobrescriben el ejemplo), proyectos recientes y Herramientas de investigación separadas. Preferencia persistente para abrir directamente el último motor.
- **Menú global** Archivo/Editar/Ver/Herramientas/Ayuda con Buscar parámetro, interruptor Modo Avanzado, Verificar, manual local y clasificación de modelos.
- **Modo Básico/Avanzado real y persistente** (`UxPreferences`): oculta grupos y subcampos sin tocar ningún valor; el foco desde errores/verificación reactiva el modo si hace falta. Por defecto, Básico.
- **Resumen permanente** en la shell (cilindrada, compresiones, admisión, barrido, escape, subsistemas activos contados) y `GeometrySummary` fijo arriba en 2T.
- **U-03/U-04 (prioridad máxima):** barra `InputProblem` junto al comando en 2T/4T/Multi 4T/Multi 2T («No se puede simular: … pulsa para ir al campo»), aviso de dominio en Curvas 2T con conteo por estado, causa e Ir al campo cuando la causa nombra la mezcla, fallos agregados en el resumen 4T y panel **Verificar** previo con estados Correcta/Advertencia/Bloqueante/Requiere simulación y salto al campo.
- **Herramientas:** paneles 430→340 px, combos descriptivos para Tipo de lumbrera y Modo/auxiliares de powervalve, ejes y leyenda en Áreas-tiempo, transfers 1D en mm.
- **Resultados:** Diagnóstico junto a Estado en 2T/4T (sin perder columnas), indicada/cigüeñal con color distinto + guion, columna de comparación con unidad %.
- **Varios:** Otto sin «Guardar como…» duplicado, pie 1.3.1 dinámico de versión, icono de Validación propio, botones del rail con estilo oscuro, etiquetas humanas en combos, motivo de campos deshabilitados (FMEP/Cd/tolerancia), fases de ejemplo anunciadas en Multi 4T, progreso Multi 2T sin volcado interno, estado 4T sin ID interno crudo, rótulos Inicio/Fin/Paso en estudios, renombres en Proyecto y variantes.

## Qué no se hizo (fuera de alcance declarado)

Undo/rehacer e historial (U-24, nivel 3), optimizador nuevo, ETA temporal (sin histórico integrado), formulario completo para Opciones JSON (queda en Avanzado), y unificación total del gesto de grupos entre documentos (se conservan tabs en 4T y combo en 2T, ahora con el mismo interruptor de modo). Todo ello consta en `MATRIZ-USABILIDAD-ACTUALIZADA.csv` sin inflar estados.

## Verificación

- `verify.ps1` exit 0 (build Release + suites Core/Storage/4T/Reactive/Studies/2T/Multicylinder/Desktop + reproducciones CLI Otto/4T/2T). La suite Desktop incluye roundtrips guardar/abrir/exportar y el contraste de malla A/B: verde tras revertir el formateo G10 de campos editables a round-trip `R` (la precisión persistida manda sobre la cosmética; documentado en `REGRESION.md`).
- Re-ejecución de escenarios sobre el portable 1.3.1 extraído aparte con perfil limpio (`PRUEBAS-ESCENARIOS.md`, `harness-escenarios.log`): la provocación combinada de la auditoría reproduce 0/5 en 0,04 s **con aviso en Curvas y botón Ir al campo**; recuperación con valores de plantilla: 3/3 en 24,71 s. AFR 13 a solas no falla (25,52 s, 3/3), igual que en 1.3.
- Portable: `artifacts/dino2-1.3.1-ux/distribucion/Dino2-1.3.1-win-x64.zip` (68.559.240 bytes, 443 archivos), SHA-256 `E8F0BE785E957A76E540AB33520C6FB5A6F0AEFD4011EE4B83FA0F1A141EB25D`, `RELEASE.json` con commit `348bd5b…` y árbol limpio verificado tras extraer (`scripts/publish-dino2-1.3.1.ps1`).

## Limitación honesta de capturas

Las capturas directas `PrintWindow` de esta sesión devolvieron negro tras una degradación del renderizado de la sesión RDP (también affects a las capturas offscreen de la propia suite en las corridas posteriores a las ~14:20, reproducido con `--shell-smoke`). Se conservan las capturas offscreen ricas generadas por la suite a las 14:10 en `capturas/20-25` (anteriores al último pulido de estilo, que se documenta en texto), el volcado UIA de la bienvenida (`uia-bienvenida.txt`) y el log del arnés de escenarios. Nada de la evidencia de comportamiento depende de esas imágenes.
