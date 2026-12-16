# Validación mecánica de split-pin — estado de continuación

## Convenciones y referencia

Para cada cilindro, el modelo usa el ángulo de eje `δ`, fase mecánica de muñequilla `φ` y ángulo global de cigüeñal `θ`. Su ángulo relativo es `ψ = θ + φ − δ`; el TDC propio ocurre cuando `ψ = 0`, por lo que `TDC = δ − φ (mod 360°)`. El TDC de encendido es un evento de ciclo (360°/720°) cuyo residuo debe coincidir con ese TDC mecánico. No son magnitudes intercambiables: en 4T dos combustiones de un mismo cilindro están separadas 720° aunque su geometría repita cada 360°.

VW SSP 248 describe el W12 de cuatro filas con ángulo de bancada principal Γ=72°, ángulo interno γ=15°, muñequillas de biela desplazada ±12,5 mm y orden de encendido `1-12-5-8-3-10-6-7-2-11-4-9`. Su derivación del split es `Γ − 720°/12 = 72° − 60° = +12°`. Para W8, `72° − 90° = −18°`. El signo/magnitud se refiere al desplazamiento angular de muñequillas emparejadas en el esquema de cigüeñal; el intervalo de encendido de 60° es un resultado separado. [Volkswagen SSP 248](https://www.vaglinks.com/Docs/SSP/VWUSA.COM_SSP_248_The_W_Engine_Concept.pdf).

La descripción de servicio [Audi SSP 267](https://www.vdveer-engineering.nl/documents/ssp-267-the-6-0l-w12-engine-in-the-audi-a8-part-1/) precisa que en ese W12 los seis pines quedan desplazados 12° con respecto a sus cilindros opuestos para obtener 60° entre encendidos. Esto da un vínculo físico verificable entre **pares opuestos**, offset y secuencia; no implica que cada pin del grupo de estación reciba una misma suma de +12°.

## Modelo explícito implementado en la continuación

`GeneralizedArchitecture.At()` calcula movimiento, aceleración, fuerzas alternativas, fuerza rotativa declarada, momentos y par conjugado a partir de `δ` y `φ`. `CyclePhaseDeg` se valida por separado contra el TDC mecánico. La arquitectura ahora conserva además `CrankPinAssembly` con fase/centro axial del tiro y dos `CrankPinJournal` con cilindro asociado y offsets angular/axial. La validación exige que cada cilindro aparezca una sola vez y que sus fases y estaciones coincidan con el ojo declarado.

`W12(PinMode.SplitPin)` construye seis tiros genéricos, dos ojos por tiro, offsets de fase `−6°/+6°` alrededor de un plano maestro y offsets axiales `−12.5/+12.5 mm`. El mapa de pares usa las parejas sucesivas de la secuencia SSP 248: `(1,12), (5,8), (3,10), (6,7), (2,11), (4,9)`. Las filas se asignan a los pares de ejes con 72° de separación; por eso una diferencia de eje de 72° menos el split de 12° produce los eventos separados 60°. La fase de cada cilindro resulta de `φ=δ−(evento mod 360°)`, no de copiar la retícula de encendido a cada pin. Otras variantes SplitPin sin datos de asignación explícitos se rechazan.

Este es un **modelo genérico coherente con los datos geométricos y de secuencia citados**, no una reconstrucción del cigüeñal comercial Audi/VW: el mapa físico ojo→fila aquí se infiere para cerrar la geometría y no se afirma que SSP publique ese plano completo. El orden de encendido sí coincide exactamente con SSP; los parámetros geométricos por defecto del cilindro son valores de ejemplo editables.

La prueba `--generalized-mechanics` registra en `runs/split-pin-mechanics.log`: doce intervalos de 60°, fase angular entre journals de 12°, distancia axial entre centros de journal de 25 mm, simetría `±12.5 mm`, y verificación vectorial del recorrido cada 30° durante 720°. Una segunda comprobación numérica independiente diferencia el recorrido para validar aceleración, fuerza alternativa y par; calcula `r×F` por cilindro y las resultantes de fuerza, momentos y par cada 10° durante 720°. En el barrido a 3000 rpm de la geometría sintética: fuerza total máxima 2.0502 N, momento de balanceo máximo 192.4304 N·m e inercia de par entre −0.44959 y +0.44959 N·m. Son resultados del modelo rígido sintético, no datos de ensayo ni criterios de balance de un producto.

## Dictamen y alcance

Contrato computacional split-pin genérico W12: **implementado y verificado geométricamente**. La plantilla no debe usarse como plano de fabricación ni como reconstrucción exacta del cigüeñal comercial. Las plantillas W12 ordinaria (independiente), W12 tres bancadas, W16, V12 y otras topologías conservan contratos separados; no se deducen de este mapa.

Permanece pendiente cotejar el mapa ojo→fila con un plano de cigüeñal de fabricante y medir fuerzas/momentos con masas contrapesadas reales. No se atribuyen tolerancias de producción ni validación experimental. V12 convencional, W12 de cuatro filas, W12 de tres bancadas, W16, V de muñequilla compartida, V180 y bóxer mantienen topologías distintas.

## Fuentes adicionales y límites

El oráculo vectorial empleado cierra el triángulo biela-manivela y no invoca `SliderCrank`; la diferenciación finita comprueba derivadas a paso finito. SSP 248/267 sustentan únicamente el W12 de cuatro filas de referencia citado; no respaldan SplitPin genérico W16 ni geometrías de otros fabricantes.
