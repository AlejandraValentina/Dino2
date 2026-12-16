# Dictamen de Dino2 1.4 — continuación en curso

El baseline local revisado quedó registrado en `53c433d` (`Checkpoint Dino2 1.4 multicylinder foundation`) en `feature/dino2-1.4-multicylinder`. La verificación completa y la aceptación smoke de la primera ronda están registradas en los informes y logs bajo este directorio. El checkpoint no equivale a aceptación de distribución.

La revisión de contratos confirmó dos límites físicos importantes. El cárter compartido 2T sigue rechazado porque los inventarios termodinámicos siguen siendo por cilindro. La geometría split-pin de las plantillas W registra el offset como metadato pero no lo aplica a la fase mecánica; el test de intervalos no demuestra un cigüeñal split-pin real. Se añadió `VALIDACION-SPLIT-PIN.md` con el contrato, la derivación SSP 248 y el alcance que permanece abierto, y se corrigió el comentario de la plantilla para reflejarlo.

La red gaseosa actual usa asignaciones por grupos, no un grafo arbitrario persistible. Desktop multicilíndrico, proyectos V12/W12 guardables, benchmarks completos, regresión final y portable siguen pendientes según sus evidencias específicas.

**Dictamen: no distribuir Dino2 1.4 todavía.** La rama permanece en desarrollo; no se modifica `main` ni se crea portable/tag de 1.4 hasta que la aceptación funcional definida por el usuario esté demostrada.
