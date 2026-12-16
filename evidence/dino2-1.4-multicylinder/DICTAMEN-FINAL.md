# Dictamen de Dino2 1.4 — continuación en curso

El baseline local revisado quedó registrado en `53c433d` (`Checkpoint Dino2 1.4 multicylinder foundation`) en `feature/dino2-1.4-multicylinder`. La verificación completa y la aceptación smoke de la primera ronda están registradas en los informes y logs bajo este directorio. El checkpoint no equivale a aceptación de distribución.

La red 4T ahora tiene un grafo persistible de puertos a colectores mixtos y un guardado de proyecto con integridad; la prueba L4 asimétrica orden-invariante convergió. El cárter compartido 2T se implementó como inventario termodinámico único dentro del ciclo conjunto, con trabajo de todos los pistones. Pasó un caso sellado independiente y un motor L2 periódico con comparación contra cárteres separados. La evidencia y límites de ambas implementaciones están en `VALIDACION-REDES-GASEOSAS.md` y `CARTERES-Y-COLECTORES.md`.

La plantilla W12 split-pin ahora conserva seis tiros y doce ojos de biela explícitos, deriva las fases mecánicas para el orden SSP 248 y pasa oráculos geométricos/vectoriales independientes durante 720°. Es un modelo genérico con asignación ojo→fila inferida, no una reconstrucción de cigüeñal comercial. Otras topologías split-pin permanecen rechazadas. Ver `VALIDACION-SPLIT-PIN.md`.

La red gaseosa actual usa asignaciones por grupos, no un grafo arbitrario persistible. Desktop multicilíndrico, proyectos V12/W12 guardables, benchmarks completos, regresión final y portable siguen pendientes según sus evidencias específicas.

**Dictamen: no distribuir Dino2 1.4 todavía.** La rama permanece en desarrollo; no se modifica `main` ni se crea portable/tag de 1.4 hasta que la aceptación funcional definida por el usuario esté demostrada.
