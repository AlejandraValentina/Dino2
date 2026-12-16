# Benchmark multicilíndrico 1.4

Fecha de ejecución: 2026-12-16. Windows 10 Pro, Intel Core i5-10400 @ 2.90 GHz, .NET SDK 10.0.100, Release. Cada repetición se ejecutó en un proceso separado; tres repeticiones por tamaño. Configuración sintética 4T a 4000 RPM, ductos de 8 celdas y colectores agrupados por bancada. No se aplicaron optimizaciones en esta medición.

El CSV contiene los 21 registros crudos y `run-multicylinder-benchmark.ps1` reproduce la ejecución. `elapsed_s` mide el tiempo del solver informado por el resultado. `peak_working_set_mb` es el máximo del proceso aislado y `allocated_mb` las asignaciones administradas durante el caso. `sample_states` suma las muestras de las trazas cilíndricas y el ciclo de salida; no representa la longitud del vector ODE. `one_d_cells` cuenta celdas de runners y troncales.

| Cilindros | Arquitectura | Tiempo medio (s) | Pico RAM medio (MB) | Ciclos | Muestras de salida | Celdas 1D | Pasos aceptados | Rechazados | Evaluaciones de celda | Periodicidad |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | L1 | 0.53 | 29.26 | 5 | 1,443 | 16 | 7,210 | 0 | 230,720 | 1.932e-6 |
| 2 | L2 | 3.99 | 35.01 | 27 | 2,175 | 48 | 38,987 | 0 | 3,742,752 | 2.467e-4 |
| 4 | L4 | 4.40 | 36.02 | 18 | 3,645 | 80 | 26,063 | 0 | 4,170,080 | 1.812e-4 |
| 6 | V6 | 8.05 | 37.41 | 21 | 5,131 | 128 | 30,491 | 0 | 7,805,696 | 2.239e-4 |
| 8 | V8 | 8.76 | 37.14 | 18 | 6,633 | 160 | 26,207 | 0 | 8,386,240 | 1.812e-4 |
| 12 | W12 4 filas | 9.72 | 39.70 | 14 | 9,685 | 224 | 20,495 | 0 | 9,181,760 | 1.397e-4 |
| 16 | W16 4 filas | 10.91 | 41.74 | 12 | 12,801 | 288 | 17,663 | 0 | 10,173,888 | 1.173e-4 |

Los 21 casos convergieron; hubo cero pasos rechazados. En los balances crudos, los máximos absolutos por tamaño fueron: masa entre 4.3e-20 y 9.9e-18 kg, especies entre 1.1e-18 y 1.2e-17 kg y energía entre 9.1e-13 y 1.8e-11 J. Las corridas demuestran practicabilidad en esta configuración y máquina, no una comparación entre arquitecturas mecánicamente equivalentes ni desempeño de todos los regímenes. No se hizo profiling de funciones ni se optimizó.

Los JSON de cada repetición están en `runs/benchmark-*-trial-*.json`. La ventana Desktop tiene además corridas de aceptación V12 y W12 guardadas por separado; este benchmark CLI cubre exactamente los tamaños solicitados 1, 2, 4, 6, 8, 12 y 16.
