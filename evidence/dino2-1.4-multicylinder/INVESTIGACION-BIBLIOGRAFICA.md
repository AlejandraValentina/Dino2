# Investigación bibliográfica — multicilíndricos y redes gaseosas

Consulta inicial: 2026-12-16. Se registran principios y dominios; no se copian implementaciones ni interfaces. La disponibilidad pública de una descripción de producto no equivale a validación independiente de sus resultados.

## Cinemática y balance

El mecanismo biela-manivela se formula por geometría exacta; el desarrollo de Fourier de aceleración da componentes primarias y secundarias y permite formar polígonos vectoriales de fuerzas y pares. La aceleración exacta debe usarse para calcular cargas por cilindro, mientras que las componentes armónicas sirven como diagnósticos y límites de contraste. La orientación de cada cilindro y su plano axial son necesarios para obtener el momento 3D; solo una magnitud axial agregada no describe el rocking couple.

La masa alternativa incluye solo componentes declaradas (pistón, perno, aros y porción alternativa de biela según método declarado). Las fuerzas rotativas requieren masa desequilibrada y radio/fase declarados; no inferir contrapesos. El texto de Heywood consultado describe el balance axial del pistón y la generación de torque por mecanismo, mientras que la documentación docente NPTEL ilustra resultantes de fuerza y momento en motores multicilíndricos. [Heywood, *Internal Combustion Engine Fundamentals*, cap. 2 (vista del capítulo)](https://studylib.net/doc/28488858/internal-combustion-engine-fundamentals-john-heywood-z-li...) · [NPTEL, Unbalance in Multicylinder Engines](https://archive.nptel.ac.in/content/storage2/courses/112101096/Mod%205/Lec1/5.1_7.html).

## W, VR y pines desplazados

La documentación de servicio Volkswagen SSP 248 da para su W12 cuatro filas con ángulo de cabeza/bancada de 72°, ángulo interno de filas de 15°, desplazamientos axiales, muñequilla split-pin de +12° y orden de encendido 1-12-5-8-3-10-6-7-2-11-4-9. Esos parámetros corresponden a esa variante y no deben convertirse en constantes universales. Constituye evidencia primaria de que un W12 de cuatro filas necesita más información que el número de cilindros y un ángulo V. [Volkswagen Self-Study Programme 248, *The W Engine Concept*](https://www.vaglinks.com/Docs/SSP/VWUSA.COM_SSP_248_The_W_Engine_Concept.pdf).

La geometría exige guardar ángulo macroscópico, ángulo entre filas, posición axial de cada fila, fase de cada muñequilla y evento de ciclo. En particular, el split-pin es una geometría de cigüeñal, no una alteración arbitraria del instante de encendido. Se separará su ecuación de la tabla de firing TDC.

## Motor bóxer y motores de pistones opuestos

Dos cilindros opuestos pueden compartir orientación antiparalela sin compartir muñequilla. La identidad del boxer verdadero depende de la cinemática de muñequillas y movimiento de pistón; la etiqueta «V 180°» no es suficiente. Las arquitecturas de pistones opuestos pueden tener uno o varios cigüeñales, bielas o mecanismos de acoplamiento distintos; EngMod2T documenta su propio alcance de configuraciones, incluidos boxer con cárteres comunes/separados y pistones opuestos. Se usa como evidencia de diversidad de topologías, no como fuente de implementación. [EngMod2T, descripción funcional](https://vannik.co.za/EngMod2TDetails.htm) · [SAE 2015-01-1269, pistón OPOC](https://saemobilus.sae.org/papers/piston-design-impact-scavenging-combustion-opposed-piston-opposed-cylinder-opoc-two-stroke-engine-2015-01-1269).

## Redes 1D y colectores

Un modelo de motor acoplado transmite presión, masa y entalpía entre cilindro, válvula, conductos y volúmenes; un colector común produce interacciones temporales entre cilindros. Por ello los pulsos deben emerger al resolver una red compartida. La descripción de GT-POWER menciona explícitamente modelado de sistemas de admisión y escape y características acústicas; estudios abiertos muestran fluctuaciones no estacionarias de presión en colectores. Estas fuentes respaldan el contrato físico a nivel de componente, no los algoritmos numéricos propietarios. [Gamma Technologies, GT-POWER](https://mobile.gtisoft.com/gt-power/) · [Wang et al., acoplamiento de admisión con GT-POWER](https://onlinelibrary.wiley.com/doi/10.1155/2021/6673612).

Para una unión 0D perfectamente mezclada conectada a tubos 1D, el flujo de cara debe actualizar con signos opuestos los inventarios del tubo y del volumen. Hay que declarar qué se conserva: masa por especie, energía total incluyendo entalpía de flujo, trazadores y momento axial de cada tubo. La mezcla de volumen puede disipar momento direccional; no representa el campo 3D del colector. La aproximación compacta solo es apropiada cuando la escala de volumen es pequeña respecto de longitud de onda y las pérdidas direccionales se justifican o se parametrizan con evidencia.

## Herramientas comerciales y de investigación

- **EngMod2T**: las descripciones públicas indican motores multicilíndricos 2T y varias disposiciones (inline, V, boxer, radial y opuestos), además de modelos de admisión/escape y crankcase scavenging. Las páginas no publican contrato matemático completo, límites de conservación o validación para todas las opciones. [EngMod2T introduction](https://vannik.co.za/EngMod2T.htm) · [EngMod2T details](https://vannik.co.za/EngMod2TDetails.htm).
- **EngMod4T**: sitio y canal públicos presentan la familia de software de simulación 4T; la revisión actual no encontró documentación técnica abierta suficiente para documentar aquí ecuaciones o límites específicos. No se inferirán capacidades internas. [Vannik, EngMod software](https://vannik.co.za/).
- **Ricardo WAVE**: evidencia pública de tutoriales, informes y salidas muestra modelos de bloque motor con firing order/TDC, ductos, junctions, válvulas y volúmenes. No son documentación completa del solver ni autorización para copiar interfaz. [Ricardo WAVE (producto)](https://www.ricardo.com/en/products/software/ricardo-wave) · [ejemplo de set-up publicado](https://zaguan.unizar.es/record/101381/files/TAZ-TFG-2020-4966.pdf).
- **GT-POWER**: la página oficial describe simulación de prestaciones y acústica de admisión/escape; la estructura pública de componentes confirma la importancia de conexiones explícitas. No se pretende reproducir el producto. [GT-POWER (Gamma Technologies)](https://mobile.gtisoft.com/gt-power/).
- **CFD/OpenFOAM**: queda fuera del solver de esta etapa, de acuerdo con el alcance del usuario; la investigación externa no se integra.

## Hipótesis y dominios

1. La cinemática actual supone velocidad angular impuesta y cuerpos rígidos.
2. Fuerzas de inercia necesitan masa por cilindro y geometría; son desconocidas si no se declaran.
3. La geometría del crankpin y el firing TDC son variables distintas.
4. Redes 0D/1D promedian campos y no resuelven pérdidas tridimensionales de una Y, interacción acústica estructural o temperatura de carcasa sin modelos adicionales.
5. Los manuales de fabricante son específicos de variante; una plantilla genérica no es validación de esa variante.
6. Los estudios de balance enseñan el mecanismo, pero no certifican el balance de un motor real con contrapesos y estructura desconocidos.

## Registro de ecuaciones

Para el slider-crank centrado: `s=r(1−cos ψ)+l−√(l²−r²sin²ψ)`, `v=ωs′`, `a=ω²s″` a velocidad constante. En límite `l/r→∞`, `a≈rω²(cos ψ+(r/l)cos 2ψ)` a primer orden en `r/l`. Para cilindro i con eje unitario `eᵢ`, `Fᵢ,rec=−mᵢaᵢeᵢ`; resultante `ΣFᵢ`, momento sobre origen `Σ(qᵢ×Fᵢ)`. Torque de presión conjugado `Tᵢ=Fᵢ,gas dsᵢ/dψ`, con presión efectiva y área de pistón declaradas. Estas ecuaciones no incluyen pérdidas mecánicas o elasticidad.

## Bibliografía pública

1. Heywood, J. B., *Internal Combustion Engine Fundamentals*, 2nd ed., McGraw-Hill, 2018, cap. 2. Fuente consultada: extracto público enlazado arriba; libro protegido, no reproducido.
2. NPTEL, “Unbalance in Multicylinder Engines – In-line, V-twin and Radial Engines; Balancing Techniques”, curso de teoría de máquinas.
3. Volkswagen AG, SSP 248, *The W Engine Concept*, 2001.
4. SAE International, “Piston Design Impact on the Scavenging and Combustion in an Opposed-Piston, Opposed-Cylinder (OPOC) Two-Stroke Engine”, SAE 2015-01-1269.
5. Vannik, “EngMod2T Introduction” y “More Details”, descripción pública del software.
6. Gamma Technologies, páginas oficiales de GT-POWER.
7. Unizar, anexo de proyecto con set-up publicado de Ricardo WAVE, 2021.
8. Wang et al., “Optimization Analysis of Engine Intake System Based on Coupling Matlab-Simulink with GT-Power”, 2021.

Estado: revisión bibliográfica inicial para diseño de arquitectura. No equivale a revisión sistemática ni a validación experimental.
