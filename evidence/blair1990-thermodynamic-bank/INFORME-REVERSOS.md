# Banco termodinámico independiente para barrido Blair 1990

**Estado:** banco independiente implementado y pruebas sintéticas focalizadas aprobadas. No integrado al solver ni validado contra un motor.

## Alcance y arquitectura

El banco en `BlairThermodynamicBank.cs` representa dos inventarios extensivos —zona de desplazamiento y zona de mezcla— con masa de cada especie, energía interna y trazador fresco. El volumen total es una entrada del paso; `ScavengingZones` obtiene presión común, temperaturas, densidades y volúmenes de zona. Las corrientes trasladan las especies y entalpía del donante. El cierre energético incluye trabajo de frontera `p·dV`. Un paso puede subdividirse por fracción máxima de volumen/masa y detecta agotamiento completo de una zona; no proyecta inventarios negativos.

`Blair1990ThermodynamicModel` adapta las leyes incrementales B90 de bypass (`S`), desplazamiento (`Y`) y mezcla a un banco con masa y temperatura. `Vref` es fijo y distinto del volumen instantáneo: para una masa de entrada el incremento se calcula como volumen equivalente `dm·Rdonante·Tdonante/Pcilindro`. Esta conversión, las zonas termodinámicas, el cierre de energía y la interpretación del bypass son adaptaciones para Dino, no afirmaciones de que el programa impreso resolviera estados zonales termodinámicos.

La fase de flujos auxiliares admite corrientes de frontera firmadas. El volumen equivalente con signo se calcula con el estado real del donante a la presión instantánea. Sólo los flujos marcados como cruzando transfers modifican SR; el retorno de escape mantiene su composición, temperatura, entalpía y fracción de trazador, pero no aumenta SR por defecto. El progreso no se reinicia. Un retorno que llevaría SR por debajo de cero se rechaza explícitamente.

## Verificaciones ejecutadas

Las pruebas focalizadas del proyecto `Dino2.TwoStroke.Tests` cubren:

- `--blair-thermodynamic-bank`: conservación de masa, especie, trazador y energía para pasos con entrada/salida, cambios de volumen, mezcla entre zonas y agotamiento; positividad; refinamiento de paso en compresión cerrada.
- `--blair-thermodynamic-mechanisms`: recuperación del banco volumétrico B90 hasta SR=1.4 con 1400 incrementos para SCRE y Yamaha 6; donante de entrada con propiedades `R,T` diferentes.
- `--blair-thermodynamic-reversals`: salida de transfer reduce SR, entrada inversa lo incrementa, retorno de escape no lo modifica, entradas parciales conservan su trazador y entalpía, y un cambio de volumen mantiene el cierre de presión común.
- `--blair-scavenging-bank`: regresión del banco volumétrico previo tras extraer `PlanIncrement`.

La recuperación del límite fijo (misma composición, temperatura y presión para fresco y residual) concuerda con el banco volumétrico dentro de error de redondeo: errores máximos de SE/TE/pureza instantánea son del orden `10⁻¹⁵` para ambas configuraciones. Los registros completos por incremento están en [fixed-volume-recovery.csv](fixed-volume-recovery.csv). El caso de retorno/reversión termina con `SR=0.020020190`, presión `101374.507716 Pa`, residuo relativo de masa `2.28·10⁻¹⁶`, energía `5.51·10⁻¹⁷` y trazador `5.63·10⁻¹⁷`; es una prueba de consistencia interna, no una medición experimental.

Las pruebas de fase 1 informan residuos relativos máximos de masa `1.34·10⁻¹⁶`, especie `1.69·10⁻¹⁵` y trazador `5.48·10⁻¹⁷`. El residuo energético relativo más alto observado en los casos de agotamiento fue `2.02·10⁻⁸`. En compresión adiabática cerrada, reducir el máximo incremento de volumen de 1% a 0.1% redujo el error de entropía de `1.354734` a `0.1355761 J/(kg·K)`, consistente con primer orden del integrador explícito.

## SR=0 y límites del resultado

El banco termodinámico se inicializa con todo el cilindro en gas residual y zona de desplazamiento vacía. La prueba de mecanismos recupera correctamente el límite de incremento B90 desde ese estado; no requiere inventario fresco inicial ni una extrapolación empírica de pureza al origen. Las pruebas de transferencias garantizan balances y disponibilidad para los pasos sintéticos ensayados. Esto resuelve la inconsistencia de estado inicial de los ajustes B96 para el dominio probado, pero no demuestra que los parámetros B90 predigan un motor concreto.

La continuidad se verifica en las secuencias de pasos del banco y la sensibilidad de paso para conservación/compresión; el límite fijo se compara directamente con el algoritmo B90. No se ha establecido convergencia global en una trayectoria de presión, volumen, temperaturas y composición representativa de ductos reales. Los flujos son prescritos: todavía no se resuelven simultáneamente con la dinámica de puertos ni se recupera automáticamente mezcla desde un volumen de escape termodinámico.

## Posible acoplamiento posterior

Se podrían reutilizar las propiedades de especies y mezclas (`SpeciesThermodynamics`), el cierre común de presión (`ScavengingZones`), las geometrías/volúmenes instantáneos calculados por el solver y sus flujos de cara si se exponen como corrientes con signo y composición de donante. Los balances de energía existentes son referencia para verificar la convención de entalpía y trabajo, pero el solver actual no proporciona como estado autoritativo dos inventarios independientes de especie, energía y trazador para estas zonas.

Antes de integrar haría falta definir y verificar: (1) asignación de cada flujo de cara entrante/saliente a desplazamiento, mezcla, bypass o ducto; (2) transferencia entre zonas y agotamiento con el orden temporal del solver; (3) flujo inverso con estados instantáneos reales del donante; (4) volumen, temperatura, composición y entalpía de cada zona y del escape retornado; (5) compatibilidad del volumen equivalente que define SR con los flujos dinámicos; y (6) un balance sincronizado de masa, especies, trazador y energía a través del ciclo. El banco aquí no los presupone ni altera el solver.

## Dictamen

La formulación es una base suficientemente conservativa para continuar el estudio de integración, porque mantiene positivos los inventarios, conserva balances, recupera el modelo incremental en el límite fijo y trata reversión/retorno con el estado del donante. No es aún una alternativa integrada físicamente validada: faltan flujo acoplado a ductos, prueba de convergencia en trayectoria variable representativa y contraste experimental. No se ejecutaron simulaciones X30, V4 o Cartwright; no se modificó el solver histórico ni el modelo 4T.
