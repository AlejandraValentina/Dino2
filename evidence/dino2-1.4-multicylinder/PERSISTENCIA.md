# Persistencia multicilíndrica generalizada

La herramienta 4T multicilíndrica guarda proyectos `.d4m` mediante `GeneralizedFourStrokeFiles`. El esquema versión 2 persiste la arquitectura mecánica completa, geometrías por cilindro, filas, bancadas, estaciones, fases, grupos de muñequillas/ojos, colectores, asignaciones de puertos, configuraciones numéricas y el último resultado. El resultado guarda métricas, ciclo de colectores y trazas individuales. Los documentos se escriben a un temporal, se sincronizan a disco y se reemplazan atómicamente; una huella SHA-256 detecta cambios. El cargador mantiene lectura de archivos versión 1 anteriores sin resultados guardados.

## Prueba con proyectos reales de la aplicación

El smoke WPF `--generalized-multicylinder` produjo y reabrió estos proyectos bajo `desktop-captures/`:

- `desktop-v12.d4m`: V12 60°, geometría B1 editada a 82 mm, reasignación del escape C01 y resultado de motor convergido con trazas para los doce cilindros.
- `desktop-w12.d4m`: W12 genérico de cuatro filas, cuatro orientaciones persistidas y resultado convergido con trazas completas.
- `desktop-w12-split-config.d4m`: W12 split-pin, seis tiros con doce asociaciones; split editado a 10° y distancia axial entre ojos de 24 mm.

La prueba abrió ambos proyectos dentro del editor y comprobó que reaparecieran arquitectura y filas individuales. También verificó tras recargar el archivo las conexiones seleccionadas, geometrías de cada bancada, resultados convergidos y muestras/trazas. Las salidas crudas y capturas están vinculadas en `DESKTOP.md`.

El proyecto de red gaseosa L4 persiste IDs de componentes y conexiones en `runs/network-graph.log` y se verifica independientemente en la prueba `--generalized-gas graph`.

No se incluyen proyectos binarios de una aplicación publicada ni portable; la generación portable sigue bloqueada hasta cerrar regresión, benchmarks y limitaciones UX/documentadas.
