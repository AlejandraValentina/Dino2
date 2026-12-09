# Blair 1990 — incorporación de mecanismos al banco termodinámico

**Fase:** 2, completada en banco independiente.
**Base:** commit `f8c852e`; dependencia: fase termodinámica 1.

## Adaptación de los mecanismos

Se extrajo `PlanIncrement` para compartir exactamente las regularizaciones y leyes Y/S del Programa 3.2 entre el banco volumétrico previo y el modelo termodinámico.

Cada incremento `dSR` se define respecto de un volumen de referencia fijo `Vref`. Para una entrada fresca medida por masa, §5.1.5 se adapta como `dVeq = dm_f·Rf·Tf/Pc` y `dSR=dVeq/Vref`, usando la presión del cilindro en el instante del aporte y el `R,T` del donante fresco. `AdvanceForFreshMass` implementa esa conversión. `Vref` no cambia con el volumen físico instantáneo impuesto a las zonas.

El plan empírico Blair separa bypass `dSC=S·dSR`, volumen restante, desplazamiento `Y·dVrem` y entrada de mezcla `(1−Y)·dVrem`. El bypass es una corriente fresca externa que sale directamente al escape. El volumen de desplazamiento alimenta la zona de desplazamiento con gas fresco; la zona de mezcla recibe la fracción restante y entrega al escape `dVrem`, convertida a masa con su densidad actual. Las entradas usan densidad `Pc/(Rf·Tf)`. El banco transporta especies, trazador y entalpía en esas corrientes; el cierre común de presión determina los volúmenes parciales y el trabajo p·dV.

Esta asignación es una interpretación conservativa para Dino, no una afirmación de que Blair describiera dos volúmenes termodinámicos independientes. Las leyes de Y y S sí proceden del listado; la conversión masa/volumen por donante, el cierre energético, las zonas y el transporte de trazador son adaptaciones. La hipótesis de recuperación fija de prueba usa misma composición, `p` y `T` para el gas residual y fresco, de modo que masa y volumen equivalente coinciden.

## Recuperación de SCRE y Yamaha 6

Se inicializó una unidad de volumen con gas residual, temperatura 500 K y presión 100 kPa; la zona de desplazamiento comienza vacía. Se avanzaron 1400 incrementos `dSR=.001` hasta SR=1.4 y se compararon las tres magnitudes por paso con `Blair1990Scavenging.Integrate`:

- SCRE: error máximo absoluto SE `7.78e−16`, TE `1.00e−15`, pureza instantánea `1.23e−15`; error máximo de presión `1.02e−10 Pa`. Valores finales SE `.871578294`, TE `.622555924`.
- Yamaha 6: error máximo absoluto SE `8.89e−16`, TE `1.00e−15`, pureza instantánea `1.78e−15`; error máximo de presión `4.37e−11 Pa`. Valores finales SE `.830065755`, TE `.592904111`.

Las 2800 filas por incremento están en [fixed-volume-recovery.csv](fixed-volume-recovery.csv). El fichero contiene pares “referencia / banco termodinámico”; no son datos experimentales ni validación de motor. La prueba focal `--blair-thermodynamic-mechanisms` reproduce el CSV y comprueba masa, especies, trazador, energía, temperaturas y presión en cada paso. La prueba `AdvanceForFreshMass` usa un donante a 650 K frente a la referencia inicial de 500 K y verifica que el SR sale del volumen equivalente al `R,T,P` actuales, no del volumen físico instantáneo.

La prueba del banco volumétrico original también pasa después de extraer `PlanIncrement`, confirmando que el cambio de organización no alteró el listado reproducido ni sus regularizaciones.

## Dictamen de fase

Los mecanismos superan recuperación del límite fijo y conservación termodinámica en las condiciones probadas. Este resultado habilita la evaluación de flujos reversos del banco, pero no habilita integración con el solver ni corridas de motores. Las tres familias de mecanismo están acopladas dentro del banco independiente; el progreso neto de retorno por transfers y la composición real de retornos externos se cierran en la fase 3.
