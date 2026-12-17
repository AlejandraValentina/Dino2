# Limitaciones científicas actuales de Dino2 1.6

El trabajo de esta rama está en etapa de componentes. La verificación disponible confirma ecuaciones analíticas y contratos de mapa, no predicción de un motor turboalimentado.

- Turbina genérica de gas perfecto con eficiencia declarada; sin geometría ni capacidad aerodinámica.
- Mapa de turbina CSV/JSON e interpolación estacionaria implementados; sin conjunto comercial o experimental redistribuible incorporado.
- Sin resolución de flujo pulsante, scrolls dobles, VGT, radial/axial/flujo mixto por geometría, ni transferencia térmica de carcasa/cojinetes.
- Sin wastegate física acoplada, turbo paralelo/secuencial, intercooler dentro del conjunto turboalimentado ni control de sobrepresión.
- El eje tiene balance energético, paso temporal por energía y raíz estacionaria para funciones suministradas; exceder el régimen máximo genera un diagnóstico explícito. Todavía no forma parte del estado del ciclo multicilíndrico.
- `TurboShaft` aún no se habilitó en la ruta de simulación de la red. El compresor 1.5 permanece reutilizable, pero el turbo no es operable end-to-end.
- Sin campaña integrada 4T/2T/multicilíndrica, persistencia específica de turbinas, UI de turbo, pruebas del portable 1.6, benchmark ni validación experimental absoluta.

Estos límites son bloqueadores respecto de los criterios obligatorios de distribución 1.6; no deben convertirse en una declaración de aceptación funcional.
