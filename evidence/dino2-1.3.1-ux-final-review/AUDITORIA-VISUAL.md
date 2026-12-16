# Auditoría visual final — Dino2 1.3.1

## Método

Inspección de la app real (portable 1.3.1 extraído en directorio independiente) con capturas `PrintWindow` de la sesión gráfica **recuperada** (la degradación de la ronda anterior remitió; se verificó primero con una captura de la bienvenida: 4.527 colores, rail y tarjetas correctos). Complementos: capturas offscreen del arnés en proceso (mismas pantallas, `capturas/A1…G3` heredadas de la revisión anterior) y volcados UIA. Resolución/escalado de esta sesión: pantalla 1920×1080 al 100 %; la auditoría 1.3.0 se hizo al 125 %. El 150 % no pudo forzarse en esta sesión y se declara no verificado.

## Pantalla por pantalla (capturas en `capturas/`)

- **Bienvenida (A1):** rail oscuro uniforme (Inicio con icono de casa visible), tarjetas de motor con subtítulo, plantillas con destino en dos columnas legibles, investigación separada al final con scroll. Sin textos cortados a 1440 px. Los botones de espacio de trabajo superiores quedan deshabilitados en esta vista (corregido en esta ronda).
- **Shell con menú (01–05):** menú global Archivo/Editar/Ver/Herramientas/Ayuda en una línea; barra de resumen con cilindrada, admisión, barrido y modo; botón Verificar a la derecha. El pie dice «Dino2 1.3.1».
- **Motor 2T Básico (03-final-2t, 04-1366):** resumen fijo arriba, selector de grupo, campos con unidad y decimales de coma correctos (54,5), curvas indicadas (verde discontinua) y cigüeñal (naranja continua) distinguibles por color y guion. A 1366×768 todo sigue alcanzable con scroll vertical del panel; la toolbar envuelve sin recortar botones.
- **Selector de barrido (B1):** combos «Modelo de barrido» y «Extracción Blair» con la ayuda textual debajo (clasificación, procedencia y restricción ports-v4). Sin desplazamiento horizontal.
- **Verificar (A3):** filas con marca ✓/?, título con estado, detalle y botón Ir al campo; la fila de dominio dice explícitamente «Requiere simulación».
- **Motor 4T (01/02-final, C1):** resumen sin «ComboBoxItem:», tabs laterales solo con los básicos en Básico, resultados principales con Detalle en tercera columna. A 1920 solicitados la sesión cortó la ventana a 1920×920 con banda negra derecha y la toolbar quedó en el borde: atribuible a la virtualización DPI de la sesión RDP (el contenido lógico era 1456 px), **no** reproducible como defecto de layout a 1440–1536 px donde la toolbar cabe en dos filas completas. Se declara como artefacto de entorno, no como defecto de la app.
- **Herramientas de diseño:** panel derecho de 340 px ya sin recorte a 1240 px (campos, lista de lumbreras y combo «Tipo de lumbrera» visibles); la línea de pistón ahora es discontinua y etiquetada; nota de «geometría de demostración» sobre el editor. Persisten el solape de rectángulos del diagrama de lumbreras (representación existente) y el gráfico de Áreas-tiempo solo verificable por suite en esta ronda (captura de la revisión anterior en negro por sesión).
- **Resultados/A-B (A5, B3, C1, E1):** vista principal de 8 columnas legible sin scroll horizontal; en A/B las cabeceras muestran [%]; valores nulos como «—».
- **Errores (F1, G1):** barra «No se puede simular: … (pulsá para ir al campo)» visible bajo el banner amarillo, Simular deshabilitado en pálido, y en Curvas el resumen de fallos en 4T / aviso de dominio en 2T.

## Contraste y jerarquía

La paleta (acento teal `#176B8C`, rail `#1C2A35`, fondo de trabajo `#E9EDF1`) se mantiene consistente entre ventanas. Los rótulos secundarios (`#56687A`, 12 px) están en el límite de legibilidad a 1366 px pero se leen en las capturas. Jerarquía clara: primario (Simular) > secundarios (Nuevo/Abrir/Guardar) > textuales (Quitar A/Restaurar). No se detectaron controles fuera de pantalla a 1366×768 ni a 1440×900; los paneles con scroll propio (grupos, ciclo) son el único desplazamiento necesario.

## Pendiente de verificación visual en hardware

Escalado 150 % y el detalle fino del gráfico de Áreas-tiempo con ejes (verificado por suite y por código; su captura de la revisión anterior quedó negra por la sesión). Ningún defecto visible bloqueante queda abierto en las pantallas capturadas de esta sesión.
