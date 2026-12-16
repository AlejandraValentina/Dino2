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

## Cárter compartido L2 2T — estado común y aceptación parcial

La continuación incorporó la caja termodinámica común al vector de integración 2T. La prueba `--generalized-2t sharedcase` incluye (a) una referencia geométrica independiente del volumen agregado y su derivada, (b) dos pistones a 180° y en fase para detectar reducción/restauración del bombeo, (c) una cámara sellada integrada con RK4 para cotejar `ΔU + ∮p dV`, (d) motor L2 periódico con reed y transferes activos, (e) identidad de presión de cárter entre trazas y (f) comparación con los mismos cilindros en cárteres independientes.

Salida cruda: [`runs/sharedcase-sealed.log`](runs/sharedcase-sealed.log). Resumen: volumen geométrico pico-a-pico `1.5705e-5 m³` a 180° vs `2.4963e-4 m³` en fase; trabajo sellado de compresión/expansión `43.5782974/43.5782973 J`, residuo `−1.4113e-7 J`. Motor compartido `Periodic`, 48 ciclos, residuo `1.27977e-4`, balance global masa `9.972e-19 kg`, energía `5.684e-14 J`, marcador `−1.924e-18 kg`, potencia de eje `5177.54 W`. Control independiente `Periodic` en 53 ciclos, potencia `5217.66 W`. Valores sintéticos, sin atribución experimental.

La prueba demuestra un estado compartido real para este L2 en fase. En el mismo L2 a 180°, el control independiente fue `Periodic` (residual `1.11651e-4`), mientras que el caso compartido no convergió a 160 ciclos (`7.88817e-3`); con 400 ciclos bajó a `4.62778e-3` y siguió sin periodicidad. La frontera de presión alcanzó `6.32922e-3` a 160 ciclos. Anderson intentó 5 reinicios sin aceptar una propuesta. La amplitud geométrica a 180° es solo 6.3% de la fase 0° con biela finita, consistente con bombeo común muy reducido, aunque el residual dominante se ubica en energía de celda de escape y no prueba por sí solo una imposibilidad termodinámica. No publicar resultados de potencia para este punto. Todavía no cierra flujos opuestos simultáneos, escape auxiliar ni checkpoints; el modo compartido no se declara aceptación general para toda combinación de hardware.

Histórico de la implementación anterior a esta continuación: el oráculo independiente de volumen se corrigió tras encontrar que invertía PMS/PMI. El primer ensayo del modo compartido terminó `NonConverged` (residual 4.09043e-4; energía de escape del cilindro 1 dominante). La auditoría encontró una ley geométrica común conectada a cada cilindro, pero inventarios separados, por lo que entonces se rechazaba antes de simular. Ese rechazo fue reemplazado por el inventario común descrito arriba; no representa el estado actual.

## Pendiente

Los proyectos V12/W12 de la aceptación Desktop y resultados guardados están en `desktop-captures/`; el proyecto L4 de red explícita está cubierto arriba. Siguen faltando aceptación 4T focalizada de geometría distinta por cilindro más grupos asimétricos en la interfaz, presión de reflujo en varias fronteras y topologías agrupadas 4-1/4-2-1/6-1. `scripts/verify.ps1` no activa por sí mismo `--generalized-gas` ni `--generalized-2t`.
