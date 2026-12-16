# Pruebas de usabilidad Desktop 1.4

## Continuación definitiva

El arnés WPF recorrió V12 con barrido, W12 con una red física por fila, W12 split-pin editado, V16 y W16. En W12 abrió el esquema, gráficas de presión y caudal y gráficas de fuerza y momento. Los 4T se simularon, guardaron y reabrieron desde la ventana. Las capturas están en `desktop-final/`. La navegación se probó también mediante Windows UI Automation sobre el ejecutable Release, con entrada desde Inicio y recuperación de resultados.

La revisión visual usó el V12 en 1366×768 y el W12 en una ventana de 1920×920 limitada por el área de trabajo, ambos a 96 DPI. El nombre del archivo W12 conserva la resolución solicitada de 1920×1080. La suite histórica también renderizó el shell a 144 DPI. La sesión del editor generalizado se realizó al 100 %. Los controles de zoom y exportación pertenecen al mismo componente de gráfica que los módulos históricos.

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

Las observaciones de esta sección corresponden al editor de grupos de la ronda inicial. La continuación amplió la sesión automatizada a la red física y a sus gráficas.
