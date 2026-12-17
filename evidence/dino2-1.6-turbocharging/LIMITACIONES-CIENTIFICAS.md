# Limitaciones científicas actuales de Dino2 1.6

El trabajo de esta rama está en etapa de componentes. La verificación disponible confirma ecuaciones analíticas y contratos de mapa, no predicción de un motor turboalimentado.

- Turbina genérica de gas perfecto con eficiencia declarada; sin geometría ni capacidad aerodinámica.
- Mapa de turbina CSV/JSON e interpolación estacionaria implementados; sin conjunto comercial o experimental redistribuible incorporado.
- Sin resolución de flujo pulsante, scrolls dobles, VGT, radial/axial/flujo mixto por geometría, ni transferencia térmica de carcasa/cojinetes.
- La ruta 4T acoplada admite actualmente una turbina y un compresor por eje, una bancada/grupo de admisión y una bancada/grupo de escape en el constructor asistido. No hay arquitecturas twin-scroll, por bancada, multiturbina, biturbo paralelo/secuencial ni W12/W16 turbo verificadas.
- La wastegate física se admite como rama paralela compresible colector→frontera de escape, con fracción de apertura fija, programada por régimen o proporcional a presión. No incluye PID ni garantía de presión objetivo; la presión emerge de las áreas y la dinámica de la red.
- Intercooler y bypass se aceptan en el constructor de turbo, pero todavía no se han validado en una campaña turboalimentada.
- La integración dinámica del eje en el estado periódico 4T existe. La única ejecución acoplada actual converge periódicamente, pero su punto sintético queda fuera de los dominios Roots y turbina y no demuestra equilibrio operativo aceptado. El solucionador estacionario unidimensional de funciones proporcionadas no certifica estabilidad dinámica.
- No se ha integrado turbocompresor con la simulación 2T, persistencia de configuraciones de turbo, editor Desktop, gráficas de mapas/eje, pruebas desde portable 1.6, benchmark turbo ni validación experimental absoluta.

Estos límites son bloqueadores respecto de los criterios obligatorios de distribución 1.6; no deben convertirse en una declaración de aceptación funcional ni justificar la generación de un portable final.
