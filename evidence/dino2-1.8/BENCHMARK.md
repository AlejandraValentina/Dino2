# Rendimiento, multicilindro y turbo

## Evidencia heredada de la base 1.7.1

El expediente final de 1.7.1 ejercitó topologías generalizadas hasta V16/W16 y redes turbo. Para el caso W12 con turbocompresor reportó alrededor de 1,115 GB de asignaciones gestionadas acumuladas y 66,8 MB de working set máximo. Asignación total acumulada no equivale a RAM residente; el dato apunta a costo de GC y no demuestra por sí mismo pérdida de masa, inestabilidad o resultado erróneo. Fuente: `../dino2-1.7.1/DICTAMEN-FINAL.md` y `../dino2-1.7.1/FASE3-WIZARD-UX.md`.

## Estado en esta auditoría

El smoke de turbocompresor centrífugo mapeado L4 se ejecutó en tres regímenes con mapas sintéticos. Todos convergieron en dominio: 4000 rpm 23,431 s (32,991,104 evaluaciones de celdas, residuo periódico 9,52513e−6); 3500 rpm 19,486 s (28,327,808; 9,05536e−6); 3750 rpm 20,848 s (29,840,256; 9,08754e−6). Los balances de masa fueron 1e−17 kg y de energía 1e−11 J; residual de eje <1 W. Estos tiempos son de `MultiSimulator` en el host presente, no comparables como benchmark con otro equipo/producto. Los mapas son sintéticos; este es test de integración/conservación, no validación de turbo real.

La regresión integral 1.8 volvió a medir turbo por grupo con redes sintéticas. A 4000 rpm el W12 de 12 cilindros convergió en 64 ciclos, error periódico `7,31189e-6`, residuos de masa `7,688e-18 kg` y energía `−1,523e-11 J`. Registró 93 695 pasos aceptados, cero rechazados, 35 978 880 evaluaciones de celda, 24 837 ms de solver, 1 115 299 424 bytes asignados acumulados y 67 256 320 bytes de working set máximo. Esto confirma el costo alto heredado con una corrida fresca 1.8; asignación acumulada no equivale a RAM residente.

Otros perfiles frescos del mismo pipeline: L4 con turbo Roots, 4000 rpm: 29 463 ms, 800 343 784 bytes asignados, 68 317 184 bytes peak working set, 179 ciclos y convergencia; L4 biturbo: 31 074 ms, 1 371 523 296 bytes asignados, 80 990 208 bytes peak working set, 191 ciclos y convergencia. Los tiempos dependen del hardware y no son comparación entre productos. Los perfiles no demuestran que reducir asignaciones mantenga equivalencia; se requiere un cambio de código y A/B numérico antes de optimizar.

La propagación marginal `ports-v4` de la campaña Cd sintética tardó 1366,616 s dentro de una prueba total de 1577,485 s; los callbacks de búsqueda cubren solo parte del trabajo. Se añadieron hitos al test para localizar la latencia. No mezclar ese tiempo sintético con un benchmark de motor/producto.

## Conclusión de rendimiento

Hay evidencia fresca de costo de memoria y tiempo en W12, L4 Roots y L4 biturbo; no se implementó una optimización de solver. No se reduce resolución por rendimiento. Cualquier reducción futura debe preservar balances, periodicidad, dominio y resultados en comparación A/B de la misma máquina/configuración.
