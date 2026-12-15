# Auditoría visual final — 1.3.1

## Método y limitación de capturas (declarada)

Las capturas directas de esta sesión (`PrintWindow`, y también el render offscreen `RenderTargetBitmap` de la propia suite) empezaron a devolver negro uniforme tras las ~14:20 (reproducido con `--shell-smoke`: ficheros de ~5 KB, 1 color), coincidiendo con un cambio de la sesión RDP (1536×864@125 % → 1920×1080) y un ciclo minimizar/restaurar de VS Code. Las capturas ricas de la suite generadas a las 14:10 durante `verify.ps1` sí son válidas y se copian aquí (`capturas/20-25`). Son **anteriores a los dos últimos commits de pulido** (`c43caf8` unidad % y `348bd5b` texto de combos 4T + estilo oscuro del rail): en la captura `20-shell-4t` se ven todavía el texto «System.Windows.Controls.ComboBoxItem: …» en resumen/estado y el botón Inicio blanco sobre el rail oscuro; ambos defectos están corregidos en el código publicado (verificado por compilación, suite verde y lectura de código) pero **no** en esas imágenes. No se incluyen PNGs en negro como si fueran evidencia.

## Lo que muestran las capturas conservadas (1440×850@96dpi, suite)

- **Menú global** Archivo/Editar/Ver/Herramientas/Ayuda visible en todas; botón Verificar en la fila de vistas y en la barra de resumen.
- **Barra de resumen permanente** bajo el menú: 2T «124,8 cm³ · atrapada 6,69 · primaria 1,69 · láminas · SCRE… · Modo Básico» (21); Multi 4T «2 cilindros · 402,1 cm³ por cilindro…» (22). En 4T el texto arrastraba el defecto ComboBoxItem (20), corregido después.
- **Modo Básico:** en 4T la lista lateral ya no muestra Ley escalada/Evidencia/Avanzada; en 2T el combo arranca en «Básico · Motor y regímenes» con el texto de modo y el resumen fijo arriba (21).
- **Otto:** «Guardar» y «Guardar como…» correctos y distintos (24).
- **Curvas 4T:** indicada verde discontinua y cigüeñal naranja continua distinguibles también por color (20).

## Verificación por UIA (textos y rectángulos, no píxeles)

`uia-bienvenida.txt` (portable 1.3.1, título «Dino2 · Inicio»): menú presente con rectángulos saneados, botón Inicio en el rail, pie «Dino2 1.3.1 · Predicción absoluta…», tarjetas y las 9 plantillas con sus nombres accesibles. Los volcados de la auditoría 1.3.0 permitieron comparar rectángulos de controles equivalentes sin cambios de layout involuntarios.

## Pendiente de verificación visual en hardware

El pulido final (estilo oscuro `Dino2.NavButton` en Inicio/Herramientas/Configuración, título «Herramientas» sin truncar, texto de combos 4T limpio) y los paneles de Herramientas a 340 px con ejes en Áreas-tiempo no pudieron capturarse por la degradación de sesión descrita. Quedan verificados por: compilación sin warnings, suite Desktop completa en verde (incluidas sus capturas offscreen cuando la sesión aún renderizaba) y lectura de código. Se recomienda una pasada visual de 10 minutos en una sesión sana a 100 %/125 %/150 % antes de dar por cerrado U-09 al 100 %.
