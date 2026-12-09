# Verificación del banco Blair 1990 con trayectorias representativas

**Dictamen:** el banco mantiene balances conservativos, positividad y cierre de volumen/presión a lo largo de replays con volumen y caudales transitorios. Su estado interno converge al refinar el paso. Aun así, no está preparado para acoplarse al solver: la reproducción termodinámica no coincide suficientemente con las presiones/temperaturas históricas, y varias condiciones de donante y del progreso SR siguen siendo hipótesis.

Los registros son resultados históricos del simulador Dino2, no mediciones del X30. Esta evaluación no ejecutó motores ni ajustó parámetros al banco de potencia. No modificó el solver histórico.

## Reconstrucción de datos

`reconstruct_traces.py` reutiliza las trazas archivadas de Senior a 8.500, 11.500 y 13.500 rpm en `evidence/experimental-validation-13/x30-root-cause/`. Cada una cubre 360° a RPM constante; el tiempo se reconstruye como `Δθ/(6·RPM)`. Los ficheros íntegros con tiempo añadido, entradas reducidas de replay, hashes, rangos y balance integrado de transfer/escape están en `x30-senior-*-reconstructed.csv`, `x30-senior-*-replay-input.csv` y `trace-summary.csv`.

Las trazas contienen directamente ángulo, volumen, presión/temperatura histórica de cilindro y cárter, caudales firmados de reed/transfer/escape, masa total y trazador fresco global, presión de cara, temperatura de celda de escape y algunas variables zonales agregadas. La diferencia global de masa del cilindro concuerda con la integral de `transfer−escape` en el intervalo seleccionado en alrededor de 0,05% o menos. No se exportaron composición de crankcase/escape, composición de cara, entalpías de corriente, tracer de cada zona ni inventarios residuales por zona. El [inventario de campos](trajectory-field-audit.csv) detalla cada carencia.

La trayectoria específica se recorta desde la primera muestra con transfer positivo (124,35°, 129,90° y 135,13°) hasta la última muestra disponible antes de 268°. El gas expulsado por el transfer antes del primer flujo hacia el cilindro queda representado en el estado agregado inicial reconstruido, no se reproduce como flujo firmado. El intervalo incluye inversión posterior de transfer, retorno de escape y las lumbreras abiertas. El punto 180,2156° se inserta exactamente en la malla temporal interpolada.

## Modo y supuestos de reproducción

Se implementó únicamente **caudal prescrito**. El volumen y los caudales históricos alimentan el banco; la presión y temperatura del banco emergen de masa, especies, energía y volumen y no se fuerzan a sus referencias históricas. El modo con caudales recalculados desde las fronteras no se implementó, porque requiere resolver iterativamente la presión compartida entre el banco y las caras/ductos 1D; hacerlo exigiría modificar o duplicar parte del solver y no sería una prueba aislada equivalente.

El estado inicial toma la masa total, volumen, temperatura y marcador del primer registro de entrada. Toda la masa comienza en la zona de mezcla y la zona de desplazamiento está vacía. La presión inicial también emerge. Como no hay especies residuales archivadas, se reconstruye una composición de productos ricos de isooctano a AFR 12,77842460945 y fracción quemada .96, sin ajuste a X30. La composición de cada corriente se aproxima con una mezcla entre esa base residual y `FreshMixture(AFR)`. El caudal entrante usa la temperatura del cárter; el retorno de escape, la temperatura de la primera celda.

La fracción de trazador fresco en el transfer se infiere del balance histórico `(Δtrazador_cilindro + ∫ trazador_fresco_escape)/∫ caudal_transfer`. La fracción del retorno de escape se infiere con `∫ trazador_fresco_escape/∫ caudal_escape`. Se integran ventanas centradas de cinco muestras para reducir la sensibilidad a los cruces de signo. En puntos donde la estimación queda fuera de [0,1] o no está definida, se interpola temporalmente entre estimaciones físicas vecinas; no se recortan valores. En la ventana seleccionada se interpolaron 17/75, 6/76 y 7/85 estimaciones de entrada y 7/34, 3/32 y 2/30 de retorno para 8.500, 11.500 y 13.500 rpm respectivamente. Los intervalos afectados se identifican en `tracer-boundary-reconstruction-*.csv`.

Para la asignación, `Y` reparte carga almacenada entre desplazamiento y mezcla; `S` solicita el bypass directo. El bypass realizado se limita al caudal de escape saliente disponible en ese instante; el resto de carga se conserva y se envía a las zonas usando `Y`. El escape neto saliente restante drena mezcla. Un escape inverso retorna a mezcla con composición/trazador reconstruidos y temperatura de celda. Un transfer inverso drena desplazamiento si contiene masa; de lo contrario, mezcla. Solo estos flujos transfer firmados actualizan SR. El bypass y el retorno de escape se registran por separado.

Esta asignación es una reproducción sintética condicionada por la cinemática y flujos históricos; no reconstruye de manera única el campo de composición o los mecanismos originales del motor. Los parámetros SCRE y Yamaha 6 son los publicados por Blair; no se optimizaron.

## Resultados a refinamiento 4

`SE_mass` es trazador fresco retenido / masa total retenida; `TE_mass` es trazador fresco retenido / trazador fresco acumulado a través de transfer positivo. Son indicadores del replay sin combustión, no potencia ni validación experimental.

| RPM | Perfil | P cierre banco / histórica (kPa) | T equivalente banco / histórica (K) | Fresco / residual retenidos (mg) | SE_mass | TE_mass | Bypass (mg) | Transfer inverso (mg) | Retorno escape (mg) |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 8.500 | SCRE | 132,73 / 123,77 | 465,2 / 435,2 | 77,42 / 7,79 | .9086 | .5061 | 0,00 | 28,10 | 26,00 |
| 8.500 | Yamaha 6 | 140,56 / 123,77 | 491,2 / 435,2 | 74,94 / 10,27 | .8795 | .4898 | 9,61 | 28,10 | 26,00 |
| 11.500 | SCRE | 193,40 / 178,73 | 502,9 / 469,4 | 103,51 / 11,34 | .9013 | .6267 | 0,00 | 22,84 | 29,81 |
| 11.500 | Yamaha 6 | 202,29 / 178,73 | 524,8 / 469,4 | 100,92 / 13,94 | .8787 | .6110 | 10,68 | 22,84 | 29,81 |
| 13.500 | SCRE | 278,33 / 261,39 | 575,9 / 552,3 | 126,55 / 19,35 | .8674 | .7819 | 0,00 | 3,63 | 44,00 |
| 13.500 | Yamaha 6 | 285,67 / 261,39 | 590,4 / 552,3 | 124,72 / 21,18 | .8548 | .7706 | 11,57 | 3,63 | 44,00 |

En 180,2156°, los errores relativos de presión son de 2,0–9,0%; los de temperatura equivalente son de 6,6–31,7%. Al último punto, la presión difiere 6,5–13,6% y la temperatura equivalente 4,3–12,9%. El mayor error a lo largo de todas las trayectorias/refinamientos es 16,8% en presión y 37,3% en temperatura. La diferencia no se puede atribuir unívocamente al modelo Blair porque la composición de las corrientes, el estado zonal inicial y la entalpía de escape no están disponibles. Sí demuestra que balances correctos por sí solos no garantizan una reproducción térmica adecuada.

El progreso SR al cierre está entre 0,99–1,10 en SCRE/Yamaha 6 a 8.500 rpm, 1,12–1,23 a 11.500 rpm y 1,21–1,33 a 13.500 rpm. Yamaha 6 produce 9,6–11,6 mg de bypass realizado; SCRE tiene `S=0` y no produce bypass. La limitación de disponibilidad altera el bypass solicitado cuando el escape invierte o su salida es menor, y es una hipótesis de routing explícita, no un clamp numérico.

## Conservación, positividad y convergencia

Las 18 combinaciones (3 regímenes × 2 perfiles × 3 mallas) terminan con estado `BALANCED`. El mayor residuo relativo integral observado es `7,67·10⁻¹⁶` en masa, `1,23·10⁻¹⁵` en energía y `1,21·10⁻¹⁵` en trazador; el mayor residuo de especie no nula también está en el orden `10⁻¹⁵`. Las contribuciones de trabajo `p·dV` de ambas zonas suman el trabajo de frontera del pistón dentro del redondeo. Las zonas mantienen especies y trazador positivos; los volúmenes zonales cierran exactamente al volumen impuesto y la presión es positiva.

Con refinamientos 1, 2 y 4, la presión final varía menos de 0,50% entre los niveles 1 y 4. SR varía menos de 0,6%; los inventarios y eficiencias varían suavemente. Esto es convergencia numérica del replay con interpolación lineal de los datos disponibles, no convergencia contra un flujo físico verdadero por debajo de la resolución histórica (≈1°). No aparecen saltos en el punto 180,2156° ni estados negativos.

Resultados completos por fila están en `replay-summary.csv` y `replay-{rpm}-{perfil}-ref{1,2,4}.csv`. Las figuras comparativas son [presión y temperatura](pressure-temperature-comparison.png) y [inventarios y mecanismos](inventory-mechanism-curves.png). El test focal `--blair-trajectory-replay` escribe estos mismos ficheros y comprueba los 18 balances.

## Qué prueba y qué no prueba

El banco sí opera desde SR=0 con cilindro residual, volumen cambiante y simultaneidad de flujos. Después del primer suministro, la reversión reduce el SR firmado usando el volumen equivalente del donante real del banco; el estado termodinámico conserva la masa que sale. El retorno de escape conserva su entalpía/composición proxy y no se contabiliza como nuevo transfer fresco. La zona de desplazamiento se crea y se agota sin proyectar inventarios.

No se probó el flujo inicial hacia atrás anterior al primer suministro. En ese tramo el SR neto podría ser negativo mientras el algoritmo Blair necesita `SR≥0`; la trayectoria arranca tras ese evento con su masa/energía globales ya incorporadas. El contrato futuro debe separar el progreso acumulado de barrido (eje de las leyes Y/S) del volumen reversible neto de transfer y del trazador fresco que realmente retorna. Restar toda reversión al SR empírico no está validado por las curvas B90.

Tampoco se simuló reacción ni transferencia a paredes, no se cerró un ciclo con persistencia de producto quemado y no se recalcularon caudales con ductos 1D. La trayectoria no valida parámetros SCRE/Yamaha 6 para el X30. Las diferencias térmicas/pressure restantes y las hipótesis de composición impiden recomendar integración actual.

## Contrato recomendado para una etapa futura

**Estado conservativo autoritativo:** masa por especie, energía interna y tracer por zona, volumen instantáneo total; progreso de suministro acumulado, reversión neta y volúmenes equivalentes por donante guardados por separado. Mantener inventarios a través de combustión/ciclos; nunca recomponerlos desde fracciones globales.

**Interfaz con ductos:** flujo firmado por cara y subetapa del integrador con masa, especies o fracción de trazador, temperatura/entalpía total, presión y origen del donante. Un mismo paquete de flujo debe retirar la misma cantidad de ducto e incorporar al cilindro. Registrar por separado transfer, escape, reed y bypass si este último se modela.

**Acoplamiento temporal:** ejecutar ambos dominios en la misma subetapa; iterar caras con presión común del banco y condiciones de ducto hasta cerrar flujo/estado, o usar un predictor-corrector con error y subdivisión. Los retornos utilizan estado instantáneo del volumen que los dona. Rechazar un paso si el donante se agota, la composición/energía queda fuera de dominio o SR de la ley incremental queda indefinido; subdividir antes de rechazar, nunca proyectar/clamp.

**Trabajo, entalpía y combustión:** el flujo lleva entalpía una sola vez; el banco contabiliza `−p·dV` una sola vez. Definir explícitamente trabajo/intercambio interno entre zonas y conservar que su suma sea el trabajo de pistón. Aplicar reacción y liberación de formación a las zonas con inventarios elementales presentes; particionar heat transfer según superficie/temperatura zonal. Resolver cómo estas fuentes interactúan con el estado jet/bulk histórico sin mantener dos estados duplicados.

Se pueden reutilizar `SpeciesThermodynamics`, `ScavengingZones`, el cálculo de volumen de `SliderCrank`, estados de cara de `PortBoundary` y flujos de `TwoStrokeDuct` después de exponerlos como paquetes firmados con energía/trazador. Hoy no están disponibles de forma autoritativa para el nuevo modelo las composiciones del donor face, estados zonales persistentes ni el acoplamiento iterativo presión-caudal. El banco tiene cierre común de presión y estados extensivos, pero requiere resolver las diferencias de definición respecto de las zonas actuales del solver antes de compartir propiedad del estado.

## Veredicto de integración

**No integrar todavía.** Está verificada la consistencia contable y numérica en replays prescritos; no la realizabilidad completa de flujo/entalpía del motor. El siguiente paso requiere una traza de frontera instrumentada con composición y entalpía por signo y una inicialización zonal coherente, más un caso variable-presión de referencia independiente. Una vez esas entradas existan, repetir primero 8.500 rpm, y sólo tras concordancia térmica justificable usar 11.500/13.500 rpm como pruebas adicionales. No se ejecutaron nuevas campañas, V4 ni Cartwright.
