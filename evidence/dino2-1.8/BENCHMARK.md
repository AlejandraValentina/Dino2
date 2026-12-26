# Rendimiento, multicilindro y turbo

## Evidencia heredada de la base 1.7.1

El expediente final de 1.7.1 ejercitó topologías generalizadas hasta V16/W16 y redes turbo. Para el caso W12 con turbocompresor reportó alrededor de 1,115 GB de asignaciones gestionadas acumuladas y 66,8 MB de working set máximo. Asignación total acumulada no equivale a RAM residente; el dato apunta a costo de GC y no demuestra por sí mismo pérdida de masa, inestabilidad o resultado erróneo. Fuente: `../dino2-1.7.1/DICTAMEN-FINAL.md` y `../dino2-1.7.1/FASE3-WIZARD-UX.md`.

## Estado en esta auditoría

El smoke de turbocompresor centrífugo mapeado L4 se ejecutó en tres regímenes con mapas sintéticos. Todos convergieron en dominio: 4000 rpm 23,431 s (32,991,104 evaluaciones de celdas, residuo periódico 9,52513e−6); 3500 rpm 19,486 s (28,327,808; 9,05536e−6); 3750 rpm 20,848 s (29,840,256; 9,08754e−6). Los balances de masa fueron 1e−17 kg y de energía 1e−11 J; residual de eje <1 W. Estos tiempos son de `MultiSimulator` en el host presente, no comparables como benchmark con otro equipo/producto. Los mapas son sintéticos; este es test de integración/conservación, no validación de turbo real.

No se volvió a ejecutar en 1.8 el benchmark de W12/turbo ni se hizo A/B de asignaciones. No se atribuye el número heredado como medida fresca de esta rama. Se conserva como tarea reproducible de alto valor: correr la misma geometría/caso, misma versión de runtime y misma precisión, registrar tiempo, asignación acumulada, peak working set, GC, ciclos y rechazos; luego comparar con optimización en una rama de cambios separada y verificar resultados/balances dentro de las bandas numéricas observadas.

La campaña de mapa Cd aislada de `Dino2.Tests` muestra a su vez un costo alto de solver: permanece activa consumiendo CPU durante minutos, sin telemetría subetapa en la versión inicialmente ejecutada. No mezclar el tiempo de un test sintético con un benchmark de engine/producto.

## Conclusión de rendimiento

Hay evidencia de presión de asignaciones para el path W12 turbo en la base 1.7.1, pero no evidencia fresca suficiente para cuantificar regresión o mejora en 1.8. No se cambia solver ni se reduce resolución por rendimiento. La campaña de calibración debe conservar determinismo, dominio y criterios; reducir costo exige perfilar primero por etapa y respaldar una alternativa con A/B científico.
