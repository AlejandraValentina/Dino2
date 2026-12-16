# Desktop multicilíndrico 4T generalizado

La continuación añadió editor de red física, gráficas, barridos y acceso por Inicio y Archivo. Este documento registra el editor de la ronda anterior. El flujo y la aceptación actuales están en [DESKTOP-FINAL.md](DESKTOP-FINAL.md).

Se añadió una ventana de edición accesible desde **Herramientas → Motor multicilíndrico generalizado 4T (1.4)**. La ventana conserva el modo Básico/Avanzado de preferencias de Dino2: lo habitual queda en Arquitectura y Avanzado expone asignaciones gaseosas por cilindro y datos de tiros split-pin.

## Funcionalidad disponible

- Plantillas de V4, V6, V8, V10, V12, V16, W12 de cuatro filas, W12 split-pin de referencia, W16 y bóxer 12.
- Edición de diámetro, carrera, biela y masa alternativa para todos los cilindros, una bancada, una fila o un cilindro individual.
- Diagrama por filas con bancadas, ejes angulares, estaciones axiales y selección numerada de cilindros.
- Intervalos y orden de encendido, fases mecánicas, estaciones, geometría y grupos visibles por cilindro.
- Plantillas de admisión/escape con ramales independientes, colector común, agrupación por bancada o fila; Avanzado permite reasignar el cilindro a cualquiera de los grupos disponibles.
- W12 split-pin: edición global del ángulo entre ojos y de la separación axial, actualizando fases, TDC y asociación mecánica de todos los tiros.
- Validación explícita, simulación conjunta, resumen total (potencia, par, BMEP, consumo y periodicidad) y tabla de resultados individuales.
- Guardado y reapertura desde la propia ventana.

## Verificación ejecutable

`tests/Dino2.Desktop.Tests --generalized-multicylinder` condujo la interfaz WPF real. Creó, editó, verificó, simuló, guardó y reabrió un V12 de 4000 RPM y un W12 de cuatro filas de 4000 RPM. Ambos mostraron doce resultados individuales y estado `Converged`. El V12: 14 ciclos, error periódico `9.4740e-5`, 82.893 kW, 197.892 N·m, 9,181,760 evaluaciones de celda, 20,495 pasos aceptados/0 rechazados y 10.158 s. W12: 14 ciclos, error `1.13917e-4`, 82.343 kW, 196.579 N·m, las mismas evaluaciones/pasos y 9.538 s. El V12 cambió el diámetro de B1 a 82 mm y se cambió el escape de C01; el proyecto reabierto conservó ambos cambios y los trazos completos. W12 se reabrió con sus cuatro filas y resultados. El escenario adicional creó W12 split-pin, cambió el split a 10° y la separación axial a 24 mm, guardó y comprobó los seis tiros recuperados.

Salidas crudas: `runs/desktop-generalized-acceptance.log`. Proyectos guardados: `desktop-captures/desktop-v12.d4m`, `desktop-w12.d4m` y `desktop-w12-split-config.d4m`. Capturas reales de la ventana a 1366×768 y 1920×1080, incluida la tabla de resultados y el editor avanzado: `desktop-captures/generalized-*.png`.

## Límites

La interfaz de la primera ronda ofrecía grupos, tablas y totales. Los casos V12 y W12 de ese registro son referencias sintéticas de verificación de software.
