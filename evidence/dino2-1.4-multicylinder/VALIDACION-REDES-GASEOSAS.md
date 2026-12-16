# Validación inicial de redes gaseosas

## Continuación: grafo persistible del solver 4T

Ejecución: `dotnet run --project tests/Dino2.Multicylinder.Tests -c Release -- --generalized-gas graph` (SDK 10.0.100). Log crudo: [`runs/network-graph.log`](runs/network-graph.log).

Caso L4 4000 RPM: un colector de admisión común; escape asignado a dos colectores asimétricos (cilindros 1/3 y 2/4); mismos componentes y conexiones compilados en orden normal e inverso; serialización/reapertura JSON del grafo; rechazo de conexión duplicada y de placeholder sin ecuaciones.

Resultado: el tercer cilindro de admisión permanece conectado al plenum y el cuarto conserva su ramal individual; escapes asimétricos en cilindros 1/3 y 2/4. Ambos órdenes convergen en 21 ciclos, periodicidad `2.26348e-4`, trabajo neto `1279.45703 J`, 30 407 pasos aceptados, 0 rechazados y 5 351 632 evaluaciones de celda. Residuo total de masa `9.214e-18 kg`, energía `2.274e-12 J`, residual máximo interfaz especies `8.430e-18 kg` y energía `2.956e-12 J`. La rama registró flujo inverso. Con esta topología el reordenamiento conserva exactamente métricas y conteos informados.

Alcance demostrado: grafo estable de puertos de cilindro hacia colectores mixtos, con exterior integrado en la frontera del colector. No acepta componentes seriales/arbitrarios ni afirma física de compresor/intercooler/turbina.

## Casos 4T ejecutados

El arnés `tests/Dino2.Multicylinder.Tests --generalized-gas <caso>` corrió con .NET 10 Release, un punto sintético de 4000 RPM y 8 celdas por conducto (no representa una malla final ni datos de fabricante).

| Caso | Estado | Ciclos | Error periódico | Trabajo neto | Residuos reportados |
|---|---:|---:|---:|---:|---|
| V12 por bancada | Converged | 14 | 1.3904e-4 | 3366.30875 J | masa −1.48e-17 kg; energía −2.683e-11 J; interfaz especies 1.22e-17 kg; interfaz energía 9.55e-12 J |
| W12 cuatro filas, por macro-bancada | Converged | 14 | 1.39682e-4 | 3343.38967 J | masa −3.852e-18 kg; energía −3.638e-12 J; interfaz especies 2.06e-18 kg; interfaz energía 1.54e-11 J |
| V16 por bancada | Converged | 12 | 1.14787e-4 | 4162.09238 J | masa −4.567e-18 kg; energía 1.273e-11 J; interfaz especies 8.077e-18 kg; interfaz energía 1.285e-11 J |
| W16 cuatro filas, por macro-bancada | Converged | 12 | 1.17278e-4 | 4151.82126 J | masa 9.839e-18 kg; energía 1.364e-12 J; interfaz especies 1.166e-17 kg; interfaz energía 4.945e-12 J |

La red tiene dos grupos de admisión y dos de escape en cada V/W. La ejecución demuestra integración y periodicidad de estos proyectos de prueba. No demuestra una red gráfica arbitraria, validación experimental, fidelidad de pérdidas 3D ni compatibilidad con toda opción de cilindro. El trabajo/potencia no es una predicción experimental.

## V4 2T simultáneo

El V4 2T de pines compartidos con dos eventos simultáneos convergió con estado `Periodic`, residual 1.11608e-4; potencia al eje 10436.0113 W y torque 19.9313 Nm. Masa −1.189e-19 kg, energía 3.553e-13 J y trazador −6.031e-19 kg. Escapes individuales, sin interfaces compartidas. Es un resultado numérico sintético, no una afirmación sobre el motor V4 externo.

## Cárter compartido L2 2T — rechazo

El oráculo independiente de volumen se corrigió tras encontrar que invertía PMS/PMI. El primer ensayo del modo compartido terminó `NonConverged` (residual 4.09043e-4; energía de escape del cilindro 1 dominante). La auditoría encontró una ley geométrica de volumen común conectada a cada cilindro, pero estados de gas/energía de cárter separados en el vector; no existe un inventario termodinámico común. Se añadió una validación explícita que rechaza esa configuración antes de simular, con la causa visible. El caso automatizado confirma la geometría y confirma el rechazo. Cárter compartido queda **no implementado**, no aceptado, hasta tener masa, especies, energía y presión como un único volumen común.

## Pendiente

Faltan L4 colector común, L6, V8 colector por bancada, B4, geometría distinta por cilindro, invariancia al reordenar fronteras, presión de reflujo, colectores agrupados 4-1/4-2-1/6-1 y persistencia específica V12/W12. Ejecutar los modos del arnés explícitamente; `scripts/verify.ps1` no activa por sí mismo `--generalized-gas` ni `--generalized-2t`.
