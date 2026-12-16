# Validación mecánica de split-pin — estado de continuación

## Convenciones y referencia

Para cada cilindro, el modelo usa el ángulo de eje `δ`, fase mecánica de muñequilla `φ` y ángulo global de cigüeñal `θ`. Su ángulo relativo es `ψ = θ + φ − δ`; el TDC propio ocurre cuando `ψ = 0`, por lo que `TDC = δ − φ (mod 360°)`. El TDC de encendido es un evento de ciclo (360°/720°) cuyo residuo debe coincidir con ese TDC mecánico. No son magnitudes intercambiables: en 4T dos combustiones de un mismo cilindro están separadas 720° aunque su geometría repita cada 360°.

VW SSP 248 describe el W12 de cuatro filas con ángulo de bancada principal Γ=72°, ángulo interno γ=15°, muñequillas de biela desplazada ±12,5 mm y orden de encendido `1-12-5-8-3-10-6-7-2-11-4-9`. Su derivación del split es `Γ − 720°/12 = 72° − 60° = +12°`. Para W8, `72° − 90° = −18°`. El signo/magnitud se refiere al desplazamiento angular de muñequillas emparejadas en el esquema de cigüeñal; el intervalo de encendido de 60° es un resultado separado. [Volkswagen SSP 248](https://www.vaglinks.com/Docs/SSP/VWUSA.COM_SSP_248_The_W_Engine_Concept.pdf).

La descripción de servicio [Audi SSP 267](https://www.vdveer-engineering.nl/documents/ssp-267-the-6-0l-w12-engine-in-the-audi-a8-part-1/) precisa que en ese W12 los seis pines quedan desplazados 12° con respecto a sus cilindros opuestos para obtener 60° entre encendidos. Esto da un vínculo físico verificable entre **pares opuestos**, offset y secuencia; no implica que cada pin del grupo de estación reciba una misma suma de +12°.

## Auditoría del código

`GeneralizedArchitecture.At()` sí calcula movimiento, aceleración, fuerzas alternativas, fuerza rotativa declarada, momentos y par conjugado a partir de `δ` y `φ`. `CyclePhaseDeg` se valida por separado contra el TDC mecánico. Esas ecuaciones permiten evaluar una geometría explícita por cilindro, pero no determinan qué cilindros comparten cada muñequilla ni el desplazamiento axial real de cada ojo de biela.

La plantilla W12 genérica no es una reconstrucción del cigüeñal VW: forma grupos por estación, deriva `φ` de la retícula uniforme de encendido y guarda `SplitPinOffsetDeg=12` como metadato. La fase declarada no participa en esa derivación. En particular, el test previo comprobaba intervalos de combustión y tamaño de grupos; no comprobaba que el desplazamiento angular real entre muñequillas fuese +12°. Se corrigió el comentario fuente para dejar de presentar esta aproximación como construcción física.

## Dictamen

Split-pin físico: **no aceptado / incompleto**. No se debe usar la plantilla genérica `PinMode.SplitPin` como plano de cigüeñal ni deducir su fase mecánica a partir del orden de encendido. Tampoco se rechazan ni sobrescriben las arquitecturas existentes en esta ronda.

Para cerrar este contrato faltan: mapa verificable cilindro→ojo de biela→muñequilla, signo y convención de vista del offset, axial station por ojo, transformación de cada fase del pin a TDC propio, verificación algebraica del orden de encendido SSP y comparación independiente de `ψ`, carrera, fuerza, momento y par durante 720°. V12 convencional, W12 de cuatro filas, W12 de tres bancadas, W16, V de muñequilla compartida, V180 y bóxer deben tener topologías distintas; no se debe deducir una de otra por el nombre del layout.

## Fuentes adicionales y límites

La geometría y ecuaciones cinemáticas del repositorio permiten una comprobación analítica independiente con slider-crank de biela finita, pero no existe aún en evidencia un cotejo numérico independiente para cada topología. SSP 248 respalda el caso VW descrito; no respalda plantillas genéricas W16 ni geometrías de fabricantes no especificados. No se atribuyen tolerancias de producción ni datos experimentales.
