# Limitaciones científicas actuales de Dino2 1.6

El trabajo de esta rama está en etapa de componentes. La verificación disponible confirma ecuaciones analíticas y contratos de mapa, no predicción de un motor turboalimentado.

- Turbina genérica de gas perfecto con eficiencia declarada; sin geometría ni capacidad aerodinámica.
- Mapa de turbina CSV/JSON e interpolación estacionaria implementados; sin conjunto comercial o experimental redistribuible incorporado.
- Sin resolución de flujo pulsante, scrolls dobles, VGT, radial/axial/flujo mixto por geometría, ni transferencia térmica de carcasa/cojinetes.
- La ruta 4T acoplada admite una turbina y un compresor por eje. Se verificaron un turbo simple y dos turbos paralelos en L4 con plenum, colector, intercooler común y wastegates. No se verificaron turbo por bancada, twin-scroll, secuencial ni V8/W12/W16 turbo.
- La wastegate física se admite como rama paralela compresible colector→frontera de escape, con fracción de apertura fija, programada por régimen o proporcional a presión. No incluye PID ni garantía de presión objetivo; la presión emerge de las áreas y la dinámica de la red.
- El intercooler compartido está presente en el caso biturbo; no hay estudios separados por bancada ni campaña térmica de turbo completa.
- La integración dinámica del eje en el estado periódico 4T existe. El caso L4 sintético queda dentro de los dominios declarados y su residuo medio de eje es <1 W; no certifica estabilidad dinámica ni validación de predicción absoluta. Los mapas/coeficientes son sintéticos y no representan un turbo comercial.
- La configuración y el último resultado 4T turbo se guardan/reabren por la API de proyectos generalizados. Falta el editor Desktop específico para turbinas/ejes, gráficas de mapas/eje y el flujo funcional desde la interfaz.
- No se ha integrado turbocompresor con la simulación 2T, pruebas desde portable 1.6, benchmark turbo ni validación experimental absoluta.

Estos límites son bloqueadores respecto de los criterios obligatorios de distribución 1.6; no deben convertirse en una declaración de aceptación funcional ni justificar la generación de un portable final.
