# Arquitectura mecánica y contratos generalizados — diseño inicial

## Identidad y separación de conceptos

La unidad mecánica es un cilindro identificado de forma estable, con posición espacial, vector unitario de eje, estación axial, banco/fila, dimensiones, masas declaradas, cigüeñal/muñequilla y fases mecánica y termodinámica. El número de cilindros es un dato del conjunto, nunca una rama del algoritmo. Las plantillas solo inicializan registros editables.

Separar cuatro ángulos evita mezclar conceptos: (1) giro absoluto de cigüeñal θ; (2) orientación del eje δ; (3) fase de la muñequilla φ; (4) fase de ciclo del evento de combustión χ en periodo P=360° (2T) o P=720° (4T). Con la convención actual del código, ψᵢ = θ + φᵢ − δᵢ es el ángulo de biela-manivela respecto al PMS propio y χᵢ mod 360° debe ser congruente con δᵢ−φᵢ. La fase de combustión adicional de un 4T se almacena en χ∈[0,720°), no se infiere de la fase mecánica.

Para radio r=S/2 y longitud de biela l, el desplazamiento desde PMS es

`s(ψ)=r(1−cos ψ)+l−sqrt(l²−r² sin²ψ)`.

Con ω constante, `v=ω ds/dψ`, `a=ω² d²s/dψ²`; la fuerza de inercia sobre el pistón es `−m_rec a` sobre el eje. Para eje unitario `eᵢ` y posición del plano de manivela `qᵢ`, las resultantes son `F=ΣFᵢ` y `M_O=Σ(qᵢ×Fᵢ)`. El torque de gas conjugado ideal es `Tᵢ=F_gas,i ds/dψ`; se deben sumar por separado presión, masa alternativa y desbalance rotativo declarado. La longitud axial y orientación generan momentos; no basta sumar escalares de fuerza.

Estas fórmulas son cinemática rígida y balance de cargas externas declaradas. No incluyen elasticidad del cigüeñal, contrapesos desconocidos, cojinetes, flexión, torsión ni fatiga.

## Topologías

- Inline: eje paralelo común y estaciones ordenadas. La fase individual de muñequilla es explícita; una plantilla en línea no debe imponer un único orden de encendido.
- V: dos orientaciones de bancada separadas por ángulo configurable. Una biela compartiendo muñequilla tiene una restricción de fase mecánica concreta; una muñequilla split-pin requiere un offset individual comprobable.
- Boxer: ejes opuestos y pares de pistones opuestos con muñequillas distintas y fases geométricas que llevan simultáneamente cada pistón a PMS. Un V a 180° con muñequilla compartida no cumple esta definición.
- W: registrar cada fila como una orientación y un desplazamiento axial, además de la agrupación de bancada principal. Un cuatro filas derivado de dos VR debe mantener explícitos ángulos macro e internos. Una plantilla W12 de cuatro filas no se puede colapsar a 12 cilindros de un V convencional.
- Radial, H y pistones opuestos: quedan como investigación y no se agregan al catálogo hasta tener geometría de ejes, sincronización, uno o varios cigüeñales y relaciones cinemáticas validadas. El trabajo de masa de gas/cárter también requiere contratos propios.

## Muñequillas y eventos

`PinGroupId` identifica geometría compartida, no determina por sí solo la fase de combustión. Shared exige ángulos de muñequilla compatibles dentro del grupo. Split-pin exige que cada muñequilla tenga fase propia y que el desplazamiento declarado sea verificable a partir de las coordenadas/ángulos de pin. Independent deja esa fase sin vínculo con otros cilindros. La API no debe aceptar un `SplitPinOffsetDeg` decorativo.

El orden de encendido es una permutación física editable solo cuando los eventos sean distintos. La representación canónica son fases por cilindro: fases iguales constituyen un solo evento con varios cilindros. Los intervalos pueden ser cero. Para enumerar o resolver un paso global, agrupar todos los eventos de la misma fase y aplicarlos de manera atómica y determinista; no sumar epsilon para hacerlos únicos.

Las plantillas de intervalo uniforme generan sugerencias, no verdades constructivas. Para orden `o[k]` con N eventos, `χ[o[k]]=kP/N`; en orden irregular se proporciona χ directamente. En 4T, que dos pistones estén en PMS simultáneamente no implica que ambos enciendan: la fase de ciclo debe identificar el giro correcto.

## Contrato computacional propuesto

El núcleo debe aceptar una lista inmutable de cilindros mecánicos y resolver funciones puras por ángulo. Una capa separada traduce el conjunto a fases y configuraciones de solver. El almacenamiento persiste IDs y conexiones, no índices de arreglo. Cambiar el orden de serialización no puede cambiar las fuerzas, flujos ni la solución.

Para gas, el futuro grafo representa nodos/volúmenes/fronteras y aristas/ductos/válvulas con IDs estables y puertos tipados. El simulador conserva explícitamente unidades y signo de flujos. Un componente posterior de sobrealimentación debe poder conectar sus puertos en el grafo sin cambiar la mecánica del cilindro. Este contrato todavía no equivale a una implementación de grafo arbitrario.

## Verificación requerida

Para cada caso, cotejar con una implementación analítica independiente (fórmulas y script separado): carrera y extremos, v=0 en PMS/PMI, aceleración, fuerza primaria/secundaria, resultante vectorial, momentos, torque de gas virtual, suma total y permutación de cilindros. Casos mínimos: Inline 4/6, V4 pines compartidos/split/independientes, Boxer 4/6, W12 cuatro filas y W16. Las soluciones analíticas de armónicos de primer y segundo orden con biela infinita complementan, pero no reemplazan, el cotejo exacto de biela finita.

Estado: diseño inicial de contratos y ecuaciones; aceptación numérica aún no afirmada.
