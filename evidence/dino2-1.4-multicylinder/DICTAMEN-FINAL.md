# Dictamen de Dino2 1.4

Rama `feature/dino2-1.4-multicylinder`, baseline revisado `53c433d`. Los bloques implementados están registrados en commits locales; el árbol todavía requiere el commit del bloque benchmark/regresión documentado en esta ronda.

La red 4T ejecuta y persiste conexiones de cilindros a colectores mixtos. El caso L4 asimétrico conserva balances y es invariante al orden de entrada. El alcance actual no es un grafo libre: componentes en serie, uniones y ductos arbitrarios todavía no son representables. Los compresores, intercoolers y turbinas permanecen como puntos de extensión.

El cárter compartido 2T usa un único inventario termodinámico y geometría agregada por pistones. Pasaron el volumen sellado y un motor L2 periódico en fase con balances y comparación de control. La configuración desfasada a 180° no convergió en el límite probado; tampoco se cerró la matriz de flujos opuestos simultáneos. Se conservan guardas en configuraciones no aceptadas.

El W12 split-pin genérico declara seis tiros, muñequillas principales/submuñequillas, offset de 12°, posiciones axiales y fases; comprobaciones geométricas independientes cubren 720°. Es una plantilla coherente genérica, no un cigüeñal comercial reconstruido. La ventana Desktop creó, editó, verificó, simuló, guardó y reabrió V12 y W12 de cuatro filas a 4000 RPM, preservando resultados y trazas. Hay capturas para 1366×768 y 1920×1080.

El benchmark sintético 4T de 1/2/4/6/8/12/16 cilindros convergió en tres repeticiones por tamaño, sin pasos rechazados. Registra tiempos, memoria, muestras de salida, celdas, pasos y balances; véase `BENCHMARK-RESULTADOS.md` y el CSV. No se optimizó el solver ni se hizo profiling de funciones.

La comparación `Dino2.Tests` baseline/actual dio 61/61 en 372.39 s y 372.52 s, respectivamente. La demora corresponde al costo histórico reproducible de una calibración física. `scripts/verify.ps1` integral pasó con exit 0 en 956.66 s, con cada etapa cronometrada; el log y tabla están en `REGRESION.md` y `runs/verify-final.log`.

**Dictamen: no generar portable ni declarar Dino2 1.4 cerrado.** Siguen pendientes el grafo gaseoso arbitrario solicitado, flujos simultáneos/desfasados del cárter y su aceptación más amplia, además de curvas de presión/caudal/fuerzas en la nueva ventana y simulación Desktop de la matriz V16/W16. Los benchmarks prueban una configuración sintética concreta; no demuestran desempeño general ni validación experimental. No se declara validación experimental. La matriz completa de capacidades y límites está en `MATRIZ-LIMITACIONES.csv`.

Se conserva la rama de trabajo; no se modificó `main`, no se hizo push y no se generó portable.
