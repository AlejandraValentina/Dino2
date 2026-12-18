# Adaptador 2T de fase cerrada

`TwoStrokeConfiguration.TwoZoneEntrainment` selecciona el acoplamiento nuevo y agrega el identificador `-entrainment-two-zone-v1`. El selector histórico `EntrainmentCombustion` continúa siendo banco y sigue rechazado por `ValidateOperatingPoint`; no se desbloqueó el banco 1.3. Wiebe/MK permanecen sin cambios y predeterminados.

Al evento SOC, `TwoStrokeIntegration` fusiona primero las zonas del barrido existentes como lo hace el anfitrión, traslada el estado atrapado y toma sus siete especies NASA y Uc NASA. El kernel se transfiere desde ese inventario. El nuevo estado zonal participa en cada paso aceptado del integrador real; el adaptador integra presión, temperaturas, especies, Me/Mb, p dV y Hohenberg. El estado global del host se sincroniza con la suma de ambas zonas en el candidato aceptado.

La ventana cerrada concluye antes de `open+360`, la próxima apertura del escape. Se exige que los flujos medidos de transfer y escape sean nulos por paso. No se permite seguir combustión cerrada una vez abierto escape; la composición y energía agregadas quedan en el host y el combustible no quemado se conserva. El cálculo de llenado, lumbreras, cárter, conductos y barrido continúa en el mismo anfitrión a ambos lados de esta fase. Para esta versión el modo rechaza Blair/jet-bulk, transfers 1D independientes, escape avanzado, boost ports, equilibrio UV, Annand/paredes medidas y sobrealimentación porque no se han verificado interfaces zonales simultáneas.

Las trazas zonales se exportan como archivo lateral `.entrainment.csv` junto con la traza normal. El caso de aceptación numérica, la periodicidad y límites están documentados en `VALIDACION-MOTORES-2T.md`. No hay validación experimental de motor.
