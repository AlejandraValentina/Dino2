# Desktop multicilíndrico 1.4

Entrá a **Multicilíndrico 4T generalizado** desde Inicio o Archivo. Elegí una arquitectura, aplicá cambios al motor, bancada, fila o cilindro y configurá el régimen. Un proyecto `.d4m` guardado se puede abrir desde el editor o desde Proyectos recientes. El módulo histórico de 2 a 4 cilindros conserva su entrada.

- **Arquitectura** muestra filas, cilindros, fases y orden de encendido. **Avanzado** conserva la asignación por cilindro del modelo agrupado y la edición de los tiros W12 split-pin.
- **Editar red gaseosa** parte de los grupos actuales o abre una red física guardada. **Componentes** permite editar IDs, tipos, lado, volumen, longitud, diámetros, malla y estado de frontera. **Conexiones** identifica los dos puertos de cada enlace. **Ramales de cilindro** conecta los primarios a volúmenes mixtos. Cada tabla tiene una fila de alta y un botón para quitar la fila seleccionada.
- **Esquema** dibuja las conexiones en sentido nominal por lado. Seleccionar un componente permite localizar su fila. **Verificar y aplicar** valida el borrador y publica la configuración completa. Los errores quedan visibles en el editor.
- **Gráficas** selecciona magnitud, RPM y elemento. La pestaña conserva el gráfico elegido en el proyecto y exporta datos por curva o el conjunto completo en un ZIP de CSV.
- **Multicilíndrico 2T generalizado** se abre desde Archivo y verifica plantillas de cárter común y V4 simultáneo. Ofrece caudales de transfer y el resultado de periodicidad. La configuración libre de auxiliares, boost y checkpoints queda en API y en el arnés.

La aceptación WPF creó V12, modificó una bancada y un cilindro, ajustó el escape, ejecutó 4000 y 4250 RPM, abrió la gráfica y reabrió el proyecto. También convirtió grupos por fila a la red física W12, verificó presión, caudal, fuerza y momento y recuperó sus resultados. Editó, simuló y reabrió el W12 split-pin, y verificó dieciséis contribuciones individuales para V16 y W16. Las capturas y los proyectos están en `desktop-final/`.
