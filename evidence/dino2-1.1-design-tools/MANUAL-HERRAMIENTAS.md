# Manual de herramientas de diseño (Dino2 1.1)

Entrada: botón **«Herramientas de diseño»** en el panel lateral (sobre
Configuración). No hace falta ejecutar el solver antes. Ángulo de referencia:
grados tras el PMS de encendido. Unidades de los campos editables en mm,
mm², ° y rpm según la etiqueta de cada campo.

## 1. Lumbreras

- Desarrollo plano de la camisa: eje horizontal = circunferencia (0–360°),
  vertical = distancia desde el PMS (PMS arriba, PMI abajo). La línea roja
  es el borde superior del pistón para el ángulo del deslizador inferior.
- Cada lumbrera: identificador, tipo (escape principal/auxiliar, transfer
  principal/secundario, boost, admisión por pistón), techo desde el PMS,
  altura, anchura **desarrollada**, centro circunferencial, radio de esquina,
  área de garganta, Cd y orientación del conducto (azimut/elevación/yaw,
  datos geométricos).
- Edición sincronizada: lista ↔ campos ↔ lienzo. Al añadir/actualizar se
  validan dimensiones y radios.
- Resultados en vivo por lumbrera: apertura/cierre/duración, área máxima
  (limitada por garganta), anchura desarrollada y su cuerda, relación
  anchura/Ø; blowdown EVO→TPO y CR atrapada; avisos de solape entre ventanas.
- Exportar: **SVG** del desarrollo, **PNG** del lienzo y **CSV** de
  coordenadas de esquinas (ángulo°, distancia desde PMS en mm).
- Aplicar al proyecto: *escape principal* y *transfer principal* escriben
  `Exhaust`/`Transfer` del documento 2T abierto (conservando el resto).
  Lo no representable se avisa en pantalla y no se convierte en silencio:
  el radio de esquina no existe en `PistonPort`; los escapes auxiliares,
  boost y la admisión por pistón no tienen contrato en el solver 1.1
  (la admisión por pistón es geometría de diseño; su simulación es de 1.2).

## 2. Áreas-tiempo

- Seleccione una lumbrera en la pestaña anterior; el gráfico muestra su
  área (azul) y el área acumulada (verde) frente al ángulo.
- Dos regímenes editables: el área-ángulo no depende del régimen; el
  área-tiempo escala como 1/N (se muestra el cociente).
- Área efectiva solo con la casilla «Cd escalar conocido» marcada; con Cd
  dependiente de presiones desconocidas se informa «no determinada».
- Magnitudes: área-ángulo [cm²·°], área-tiempo [cm²·s], específica
  [s/m] = área-tiempo/V_barrida. La pestaña de Lumbreras da blowdown y CR
  atrapada; el área-tiempo de blowdown queda calculada en el Core
  (`AreaTimeCalculator.Blowdown`) y contrastada en pruebas.

## 3. Cámaras de expansión

- Entradas: EVO, régimen objetivo, temperatura de gases, Ø y longitud del
  colector, Ø de cámara y de stinger, semiángulos de difusor y contracono.
- El dibujo longitudinal se actualiza al teclear; el texto da longitudes,
  total, longitud al vértice puerto→cono trasero, volumen interno y régimen
  de resonancia estimado por el método de tiempos de onda. Los avisos (p.
  ej. cámara central <20 mm, semiángulos grandes) se muestran con ⚠.
- **Guardar A / comparar B** congela el diseño actual y muestra las
  diferencias con el siguiente (formato de comparación A/B del producto).
- Aplicar al proyecto abierto escribe la `ExpansionChamber` (difusor y
  contracono como segmentos únicos). Exportar dimensiones CSV, desarrollo
  del difusor en SVG o DXF (patrón plano del tronco de cono).

## Flujo completo

Diseñar cilindro → calcular áreas-tiempo → generar escape → aplicar al
proyecto → simular → comparar variantes (A/B del producto). Las herramientas
funcionan sin documento abierto; aplicar exige un documento 2T abierto.
