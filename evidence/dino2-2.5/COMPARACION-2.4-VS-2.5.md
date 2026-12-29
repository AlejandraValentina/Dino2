# Comparación 2.4 / 2.5 y ablación

La comparación controlada que sí está disponible conserva el mismo solver, geometría sintética, RPM y estados iniciales; cambia solamente la señal de alzada legacy por una secuencia sintética de 9 puntos. A 3000 RPM, el test imprime torque indicado de referencia `38.888963 N·m` y perfil `38.736552 N·m` (Δ `−0.152411 N·m`, `−0.392%`). El punto no es una ganancia: comprueba que el acoplamiento tiene efecto y también puede empeorar el resultado.

Esta ablación representa el comportamiento legacy que la rama 2.4 conserva al omitir `LiftProfile`, y el comportamiento de perfil medido/traído de 2.4 al activar una tabla. No es una comparación amplia de versiones ni resultados medidos de un motor. La nueva familia de perfiles 2.5 cambia la construcción de la entrada; no debe traducirse el delta sintético en recomendación.

Pendiente para comparación cuantitativa de versión: ejecutar ambas ramas con el mismo JSON de proyecto, mismas opciones 0D/1D, Cd, combustión, RPM, paso y tolerancias, y guardar por RPM potencia/par/VE/BSFC/peakP/pumping/masa residual/caudales/convergencia/tiempo, sumando las curvas del solver y método de alineación. La rama 2.4 se mantiene intacta; no se hará cherry-pick ni checkout que cambie la rama activa.
