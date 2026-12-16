# Pruebas de usabilidad Desktop 1.4

## Sesión automatizada sobre WPF real

Comando: `dotnet run --project tests/Dino2.Desktop.Tests -c Release -- --generalized-multicylinder <directorio>`. La sesión abrió la ventana, usó controles reales, ejecutó el simulador, guardó/reabrió proyectos y capturó el árbol visual.

| Resolución de ventana | Escenario | Resultado observable |
|---|---|---|
| 1366×768 | V12, seleccionar B1, editar diámetro, comprobar/editar grupos, simular y revisar tabla mecánica | Diagrama de dos bancadas con seis cilindros por fila; tabla desplazable con fases, estaciones y asignaciones; ejecución convergida. Captura `desktop-captures/generalized-v12-1366x768.png`. |
| 1920×1080 | W12, cuatro filas; simular y ver resultados | Se ven las cuatro inclinaciones, tres estaciones por fila, intervalos de 60° y tabla de doce contribuciones. Capturas `generalized-w12-1920x1080.png` y `generalized-w12-results-1920x1080.png`. |
| 1920×1080 | W12 split-pin, Avanzado | La vista lista seis tiros, dos cilindros asociados por tiro y offsets editables. Cambiar 12°/25 mm a 10°/24 mm mantiene la geometría validable y se recupera del proyecto. Captura `generalized-w12-split-advanced-1920x1080.png`. |

El smoke pasó: plantilla, aplicación de geometría por bancada, cambio de asignación de gas por cilindro, validación, simulación convergida, persistencia de configuración y trazas, reapertura y edición split-pin. Resultados crudos en `runs/desktop-generalized-acceptance.log`.

La prueba adicional del shell confirmó el acceso desde el menú Herramientas y preservó la navegación histórica; su log es `runs/desktop-shell-smoke.log`, con capturas en `desktop-shell-smoke/`.

## Observaciones y aceptación limitada

Los diseños W grandes caben en el diagrama; las tablas usan desplazamiento horizontal y permiten inspeccionar cada cilindro sin abrir doce formularios. El modo Avanzado sigue ligado a la preferencia Básico/Avanzado existente. El panel básico resume dimensiones y topología.

La edición gaseosa se limita a los grupos ejecutables actuales; no prueba un grafo arbitrario de ductos y uniones. No se presentan todavía curvas de presión angular, flujo, fuerzas ni momentos en esta ventana. La captura evalúa el renderizado WPF a los tamaños solicitados, no la interacción manual con distintos DPI/teclado ni el tiempo de usuarios. Por ello no se declara aceptación UX completa de 1.4.
