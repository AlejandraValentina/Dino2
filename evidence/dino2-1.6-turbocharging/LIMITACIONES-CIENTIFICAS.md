# Limitaciones científicas actuales de Dino2 1.6

El trabajo de esta rama está en etapa de componentes. La verificación disponible confirma ecuaciones analíticas y contratos de mapa, no predicción de un motor turboalimentado.

- Turbina genérica de gas perfecto con eficiencia declarada; sin geometría ni capacidad aerodinámica.
- Mapa de turbina CSV/JSON e interpolación estacionaria implementados; sin conjunto comercial o experimental redistribuible incorporado.
- Sin resolución de flujo pulsante, scrolls dobles, VGT, radial/axial/flujo mixto por geometría, ni transferencia térmica de carcasa/cojinetes.
- La ruta 4T acoplada admite actualmente una turbina y un compresor por eje, una bancada/grupo de admisión y una bancada/grupo de escape en el constructor asistido. Hay un L4 sintético in-domain periódico con Roots, turbina genérica, eje, intercooler y wastegate. No hay arquitecturas twin-scroll, por bancada, multiturbina, biturbo paralelo/secuencial ni W12/W16 turbo verificadas.
- La wastegate física se admite como rama paralela compresible colector→frontera de escape, con fracción de apertura fija, programada por régimen o proporcional a presión. No incluye PID ni garantía de presión objetivo; la presión emerge de las áreas y la dinámica de la red.
- El caso L4 incluye un intercooler y una wastegate. No hay estudios de intercooler compartido/por bancada ni campaña térmica de turbo completa.
- La integración dinámica del eje en el estado periódico 4T existe. El caso L4 sintético queda dentro de los dominios declarados y su residuo medio de eje es <1 W; no certifica estabilidad dinámica ni validación de predicción absoluta. Los mapas/coeficientes son sintéticos y no representan un turbo comercial.
- La configuración y el último resultado 4T turbo se guardan/reabren por la API de proyectos generalizados. Falta el editor Desktop específico para turbinas/ejes, gráficas de mapas/eje y el flujo funcional desde la interfaz.
- No se ha integrado turbocompresor con la simulación 2T, pruebas desde portable 1.6, benchmark turbo ni validación experimental absoluta.

Estos límites son bloqueadores respecto de los criterios obligatorios de distribución 1.6; no deben convertirse en una declaración de aceptación funcional ni justificar la generación de un portable final.
