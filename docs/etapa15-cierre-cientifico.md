# Etapa 15 · Avance de cierre científico

Estado al 27 de noviembre de 2026 en la rama `stage15b/science`. La verificación de componentes y el cierre de la Etapa 15 tienen criterios distintos. Este informe conserva la matriz histórica de contraauditoría y registra la nueva evidencia sobre ella.

La campaña posterior amplía la evidencia con disparo multicilíndrico, tres mallas de lámina de polímero, el factorial de barrido y pared y los dominios matemáticos de descarga. [Verificación de redes y dominios de componentes](etapa15-redes-y-dominios.md)

## Periodicidad de la lámina

Se usa Anderson tipo II sobre el operador de doce ciclos convencionales, con cuatro direcciones de memoria, mínimos cuadrados reortogonalizados y cotas de rango, coeficientes y tamaño de la corrección. Las iteraciones de Aitken o extrapolación escalar sólo modelan una tasa de decaimiento. Los inventarios de transfer, cárter y escape dominaron en instantes distintos. Newton–Krylov exigiría evaluaciones para los productos Jacobiano–vector y control específico del ruido producido por cambios de contacto, limitador y rama de interfaz. Anderson permite iniciar la investigación sin derivar esos eventos. La memoria y el trabajo algebraico crecen linealmente con la dimensión del estado a profundidad fija. [Walker y Ni](https://doi.org/10.1137/10078356X) · [Toth y Kelley](https://doi.org/10.1137/130919398)

Cada propuesta modifica la condición inicial de un tramo. La prueba integra la misma física, con validación de termodinámica, inventarios, composición, marcador, tope y velocidad de contacto. Los intentos inválidos o con residuo final superior a 0,9 veces el residuo retenido se descartan. Cuando el tramo final satisface la tolerancia durante ocho vueltas seguidas, se publica el resultado de la última vuelta física. Los balances se calculan dentro de cada vuelta desde su propio estado inicial. El historial registra reinicios, descartes y evaluaciones, incluidos los tramos que se descartaron, por lo que la suma de evaluaciones mide costo y no representa la edad de una trayectoria. Las diferencias con retardo de dos ciclos se calculan dentro de cada tramo continuo. Un caso con dos observaciones consecutivas compatibles con respuesta de dos ciclos desactiva las propuestas.

El criterio publicado sigue siendo el máximo de diferencias escaladas de Etapa 6. Los pisos por componente evitan dividir por abundancias traza, por el marcador cuando está ausente o por energía química con signo y cancelación. En la cámara se usa una masa de referencia de cilindrada y depósito. En las celdas se usan pisos históricos de 1 kg/m³, 350 kg/(m²·s) y 10⁶ J/m³. Anderson usa unidades propias de la admisión, fijadas al iniciar el estudio, y excluye contadores acumulativos. La escala del ajuste cambia las propuestas y la tolerancia de aceptación se conserva. La temperatura de pared tiene su propio piso de 300 K.

El snapshot histórico de 5820 ciclos tenía un exceso de marcador de 3,49 × 10⁻¹³ kg/m³ en una celda saturada. La primera campaña experimental descartó todas las propuestas por la prueba estricta. El algoritmo admite una corrección máxima de 10⁻¹⁰ de la masa local exclusivamente al formar la semilla, mientras mantiene una exigencia estricta sobre especies e inventarios negativos. La corrección es cuatro órdenes de magnitud menor que la tolerancia periódica de la campaña de acero.

| Caso sintético a 5000 RPM | Evaluaciones | Residuo al final retenido | Resultado |
| --- | ---: | ---: | --- |
| Historia convencional de referencia | 5820 | 4,006684 × 10⁻⁶ | No periódico |
| Convencional desde 5820 | 300 | 3,058997 × 10⁻⁶ | No periódico |
| Anderson desde 5820, primera fase | 240 | 1,641137 × 10⁻⁶ | 2 propuestas aceptadas, 2 descartadas |
| Anderson desde el último estado retenido | 60 | 9,581985 × 10⁻⁷ | 1 propuesta aceptada y 8 ciclos convencionales consecutivos aceptados |
| Anderson desde 5820, paso temporal 2× | 144 | 2,197407 × 10⁻⁶ | No periódico en ese presupuesto |
| Anderson desde arranque frío | 144 | 8,994881 × 10⁻³ | No periódico en ese presupuesto |
| Anderson desde la semilla periódica, malla y paso 2× | 96 | 5,172419 × 10⁻⁴ | No periódico en ese presupuesto |

El tramo que alcanzó periodicidad produjo −1012,50 W de potencia al eje, 1,499 × 10⁶ Pa de presión máxima y 9,01 µm de alzada máxima según el muestreo angular. El residual en energía de la última vuelta fue −4,69 × 10⁻¹² J. La potencia negativa describe la configuración sintética con la lámina muy restrictiva. Desde el estado retenido, la marcha convencional sostuvo 24 vueltas consecutivas a 9,515 × 10⁻⁷ de residuo final. Con paso temporal 2×, la marcha convencional repitió el criterio con residuo final de 9,327 × 10⁻⁷. Frente a la marcha base, el punto refinado cambió 0,00048 W de potencia, 1,44 Pa de presión máxima, 4,74 × 10⁻¹² m de alzada y 8,2 × 10⁻¹² kg de masa atrapada. Los resultados por especie, memoria y tiempo están en los registros. La aceleración está disponible como campaña de investigación de un cilindro. En redes el estado de disparo debe incluir fase química, combustible de combustión y colectores, además de inventarios y láminas.

Una perturbación de +10⁻⁴ J en el cárter, con volumen y composición fijos, necesitó 60 ciclos para caer por debajo de 10⁻⁶ en la última vuelta. Su continuación convencional satisfizo las 24 vueltas de verificación, con residuo final de 8,63 × 10⁻⁷. El comportamiento mide estabilidad cercana al estado hallado. El arranque frío queda separado en la tabla.

Las dos repeticiones desde la semilla periódica produjeron los mismos bits en las 808 variables de estado. El cambio de malla repartió cada promedio conservativo en dos celdas hijas y mantuvo el balance global. En esa malla el residuo volvió a estar dominado por el escape, con una propuesta rechazada y otra inadmisible. Esto impide comparar presión, potencia y alzada entre dos soluciones periódicas a distinta resolución espacial.

Las 300 evaluaciones convencionales desde el snapshot tardío tomaron 225,7 s y asignaron 3,98 MB gestionados. Las dos fases aceleradas tomaron 224,1 s en total y asignaron 4,62 MB. El pico de memoria de proceso fue 44,8 MB en marcha convencional y 43,3 MB como máximo en las fases aceleradas. La diferencia demostrada a igual costo de evaluaciones es el cruce de la tolerancia. Los tiempos se midieron con carga concurrente.

## Flujos y descarga · 15B

Las ramas transfer acumulan los flujos orientados por cara antes de sumar. La composición fresca de entrada conserva el donante de cada rama. Las salidas se descuentan del donante que define el flujo de retorno. La entrega y el retorno se publican como cantidades brutas separadas. La cara mapeada del cárter usa explícitamente la orientación del borde izquierdo. La fuerza de pared se conserva en el límite de flujo nulo.

El barrido de Cd inserta cruces de nudos de presión y refina extremos locales. Los bancos cubren cinco raíces, contacto tangente y dos raíces próximas dentro de un intervalo inicial, recuperación de fuerza a presión igual, una banda de Cd nulo localizada en apertura y otra localizada en relación de presión. Los cambios de sentido se tratan como dominio no resuelto. La certificación del flujo conserva la comprobación del residuo y exige cobertura de las muestras para declarar limitación. Una búsqueda finita con extremos observados carece de garantía matemática de aislamiento para mapas arbitrarios. Quedan abiertos los casos con ramas no muestreadas y la validación del presupuesto de déficit aceptado sobre un ciclo con mapas medidos.

En la integración conjunta se corrigió el índice de la velocidad de predicción utilizado en el trabajo de lámina de cada cilindro. El diagnóstico de retardo de dos ciclos de la red incluye estados distribuidos, colectores y fase de combustión. La campaña de red con lámina de acero y colectores compartidos quedó en 7,660 × 10⁻³ a 4000 RPM y 7,172 × 10⁻³ a 5000 RPM, tras 160 vueltas por punto con tolerancia 2 × 10⁻⁴. El caso multicilíndrico sigue abierto.

## Barrido y paredes · 15C y 15D

El cierre experimental jet–masa añade especies e inventario energético de jet a los totales extensivos del cilindro. El jet admite cada entrada de transfer, intercambia con el volumen principal con tasa mⱼ/τ y comparte presión con él. Retornos y escape toman el donante principal, incluyendo sus especies, entalpía y marcador. Esta elección se declara en el dominio del modelo. El nacimiento del jet usa el flujo entrante de entalpía y su contribución p·dV/dt. Antes de SOC se incorpora el inventario de jet al cierre de combustión homogéneo mediante los totales existentes. El modo requiere transfers resueltos, puertos de presión y una parametrización de extracción homogénea de cada zona. El tiempo de mezcla es un parámetro sintético en estas campañas. La calibración del acceso directo del jet al escape requiere señal de trazador y geometría independientes.

La pared por celda usa capacidad y conductancia al ambiente por metro. Cada flujo gas–pared se aplica con signos opuestos. Los balances incluyen el almacenamiento sólido y el intercambio térmico externo se informa en `DuctWallHeatJ`; para una pared a temperatura prescrita se conserva la interpretación anterior. En modo dinámico la temperatura prescrita es el ambiente y el valor inicial. La pared está integrada en conductos locales y compartidos de 2T, incluidos los transfers. Desktop y CLI comparten configuración y persistencia, y las trazas de caso zonal exportan masa y temperatura de jet. Para la traza zonal `t_cylinder_k` representa la temperatura de la zona principal mientras están activas las zonas.

| Motor 2T con pared por celda, 4000 RPM | Masa máxima del jet (mg) | Potencia con zonas (W) | Control homogéneo (W) | Residuo de energía (J) |
| --- | ---: | ---: | ---: | ---: |
| Malla base, mezcla 0,35 ms | 26,43 | 3386,80 | 3143,35 | −7,99 × 10⁻¹³ |
| Malla y paso 2×, mezcla 0,35 ms | 27,12 | 3404,86 | 3147,70 | 5,19 × 10⁻¹³ |
| Paso 2×, mezcla 0,035 ms | 3,06 | 3172,50 | 3143,54 | −1,37 × 10⁻¹² |

El efecto de potencia del cierre jet–masa mantuvo el signo en las dos mallas y se redujo de 243,46 a 28,96 W al acortar diez veces el tiempo de mezcla. La red de dos cilindros con admisión y escape compartidos convergió en 27 vueltas bajo su tolerancia declarada de 2 × 10⁻⁴ y cerró la energía a 2,09 × 10⁻¹³ J en la malla base.

La radiación causal usa una carga de un polo `Z(s)=Ls/(1+sL/R)` en el extremo geométrico, con los dos primeros órdenes de la impedancia de baja frecuencia. El balance de energía incidente, reflejada, almacenada y radiada cierra por paso. El banco de onda plana y flujo medio cero cubre tres números ka hasta 0,25 y ambos tipos de extremo. El error máximo frente a la referencia de baja frecuencia fue 0,124 % en módulo y 0,513° en fase. Queda pendiente el acoplamiento con el escape caliente pulsante con flujo medio e inversión. La apertura móvil aporta trabajo paramétrico a cualquier inercia compacta variable. Su incorporación exige mediciones de presión, fase y amplitud en planos definidos, y una contabilidad que no replique la longitud, la recuperación o el Cd de la misma abertura.

## Consolidación · 15E

La geometría define áreas y fase. El conducto almacena y transporta momento, energía y especies. Cd reemplaza la capacidad de descarga en la interfaz, que conserva el mismo flujo a ambos lados. La pared intercambia calor en el conducto sin introducir fricción mecánica al eje, y la lámina tiene cuentas independientes de energía almacenada, amortiguamiento e impacto. El modelo de barrido usa inventarios antes de la combustión. El banco acústico usa el plano de terminación geométrico. Estas responsabilidades siguen la especificación, formulaciones y contraauditoría repartidas en `E:\dino2-research\stage15-integral`.

La aceptación integral requiere confirmar el arranque independiente y el refinamiento espacial de la lámina, periodicidad dinámica en redes, verificación predictiva de trazador y acceso de escape, datos suficientes para las correcciones acústicas pulsantes, y una matriz factorial reservada con incertidumbre. Los datos archivados permiten probar balances y referencias sintéticas. Los parámetros de acceso y respuesta acústica caliente no quedan identificados por esas referencias. El estado de entrega es **Etapa 15 parcialmente verificada, con dominio experimental restringido**.

[Registros y reproducción](../evidence/stage15-periodic/README.md) · [Matriz anterior de contraauditoría](../evidence/stage15b/contraaudit-status.md)
