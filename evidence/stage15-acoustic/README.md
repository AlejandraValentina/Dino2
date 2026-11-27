# Red 2T con carga de radiación

Punto de partida `78ec0ce`. La revisión anterior de producción es `a0522a2`. El expediente histórico y sus resultados están en `../stage15-final`.

## Identificación

En el modelo independiente, `Z0 = ρc/A` relaciona presión y caudal volumétrico. La revisión anterior calculaba la característica como `(p' + Z0 u)/2`, aunque la entrada de la carga es `(p' + Z0 A u)/2`. El error dimensional amplificaba el término de velocidad por 88,42 en la boca de 120 mm. La reconstrucción tenía el error recíproco. El banco anterior de cara usaba velocidad cero y no podía detectar el primer error.

La carga entrega `p_b'` y `q_b = A u_b`. Su estado `x` obedece `L dx/dt = p_b'`. Su potencia es `p_b' q_b = d(L x²/2)/dt + p_b'²/R`. Se impone la cara que resulta de la carga. Una segunda solución de Riemann cambiaría la velocidad o presión que ya figuran en ese balance. El donante saliente es el gas interior y el entrante es la base exterior. La energía advectada lleva la entalpía del donante referida a la presión base, con corrección isentrópica de primer orden y un único término de trabajo acústico. La reacción sobre el soporte del escape compartido incluye la pérdida de momento en el colector ideal y la fuerza distribuida del conducto.

`historic-topology.log` reproduce exactamente el residuo archivado de `0,218741053`, el residuo a dos vueltas de `0,308503141` y los 361.271 pasos aceptados. Usa la cara de `a0522a2` instrumentada, con transfers independientes, barrido por zonas y lámina dinámica. En la vuelta 240 el estado dominante era `x`: con `q0=0,04367206` y `q1=0,03581580 m³/s`, la norma da `|q1−q0|/(1e-4+|q1|)=0,218741`. El colector cambió solo 0,8 Pa y 0,0125 K en la misma vuelta. Su estado termodinámico sí evoluciona, con una variación del inventario energético común de `−0,94146 J`, pero el máximo se atribuye a la memoria. La fase térmica final de la boca era 499,5961 K. La velocidad en su celda era 0,0395 m/s, de modo que `A|u|` daba aproximadamente `4,47e-4 m³/s`, dos órdenes por debajo de `x`. El defecto dimensional explica esa desproporción.

El contraste auxiliar `area-flanged.log` aplica solo la corrección dimensional sobre la geometría larga con transfers agregados. Conserva la norma original y aún muestra variación de `x` entre vueltas, ahora con `q0=5,210592e-4` y `q1=7,888223e-4 m³/s`. La contraparte convencional `conventional.log` da `1,81e-4` y flujo neto del mismo orden. Por tanto el error de unidades coexiste con ondas que decaen lentamente en el conducto largo.

Para boca embridada de radio 0,06 m y aire a 500 K, `L/Z0 = 0,8216·a/c ≈ 111 μs` y `R/Z0 = 0,8216²/0,5 ≈ 1,35`. Al conectar la carga a la línea, la constante de relajación es `(L/Z0)(1 + Z0/R) ≈ 194 μs`. Una vuelta de 15 ms contiene unas 77 constantes de relajación. La persistencia durante 240 vueltas requiere excitación por el conducto o errores en la variable de entrada. El polo aislado no explica por sí solo ese transitorio.

En el banco caliente de producción a 550 K, el pulso sale, se refleja en la cara radiativa y vuelve a una sonda interior. Su centroide de energía retornó a `0,711488 ms`, frente a `0,712087 ms` calculados con propagación lineal y un paso exacto de la carga independiente. El error de tiempo es de 0,084 % y la energía reflejada medida es el 99,626 % de la referencia. El balance manufacturado de la cara comprueba además donante, momento y energía.

En el banco compacto con arrastre seco, la composición inicial de todos los volúmenes es aire. El marcador sigue representando la procedencia de la admisión y se conserva como estado periódico independiente. Los resultados a 500 vueltas `controlled-control.log` y `controlled-radiating.log` difieren en la norma menos de `5e-10`. El campo dominante de la expansión es el marcador. En el banco de 1,5 L el frente frío se manifiesta antes. El arranque radiativo `bench-cold-start.log` alcanza la guardia térmica en la vuelta 480. En ese punto `|Δp/p|=4,66e-5` y `|u/c|=8,38e-4`. El control sin radiación presenta la misma deriva térmica.

## Diseño de la comparación

La variante `--bench-exhaust` usa plenum de 1,5 L y una expansión de 0,6 m con garganta de 60 mm y vientre de 80 mm. La cilindrada es 6,28 cm³ por cilindro. El volumen limita la perturbación compresiva de dos desplazamientos completos a una escala de orden `γ·12,56/1500 ≈ 0,012` antes de considerar descarga a través de la boca. La velocidad media a partir de `6,8 mg` evacuados por vuelta es aproximadamente `0,18 m/s`. A 4.000 RPM y 500 K, `ka` en la boca es aproximadamente 0,029 para el fundamental del giro y 0,057 para el primer armónico de la red simétrica. La guardia de amplitud y composición se aplica en cada evaluación.

La variante `--insulated-cylinder` elimina el intercambio térmico en la cámara para probar si la deriva observada se debe al rechazo de calor del cilindro. El conducto de escape mantiene el baño térmico prescrito de 500 K. Se mantiene la misma geometría, velocidad, presión, composición, Cd y discretización en ambos brazos del contraste. `--compare-radiation` exige el control convencional periódico antes de transferir el estado completo a la variante radiativa. El único estado añadido se inicializa como `x=2p+/Z0` en la fase de transferencia, que corresponde a presión perturbada de boca nula en ese instante. La marcha posterior verifica la carga con su dinámica original.

Reproducción con .NET SDK 10.0.404, Windows x64. La tolerancia es `2e-5` y la verificación requiere cinco vueltas.

```powershell
dotnet run --project tests/Dino2.TwoStroke.Tests -c Release -- --stage15-network-shooting --bench-exhaust --acoustic-control --compare-radiation --flanged --compact-exhaust --dry-motoring --temperature-controlled --insulated-cylinder --exhaust-bath-k 514 --coupled --radiation-base-temperature 500 --cycles 2000 --step-budget 12000000 --tolerance 0.00002 --conventional
```

Para los refinamientos independientes, añadir `--mesh-scale 2 --time-scale 1` y `--time-scale 0.5` respectivamente.

La variante `--thermal-conditioner`, sin `--exhaust-bath-k`, añade superficie de intercambio a la expansión. Para aire a 500 K, el modelo laminar da una conductancia lineal aproximada de `π Nu μ cp/Pr ≈ 0,44 W/(m K)`. Para `ṁ ≈ 0,00046 kg/s` y `cp ≈ 1.030 J/(kg K)`, la longitud térmica es de aproximadamente 1,1 m. El tramo total de 2,09 m reduce una desviación de temperatura convectada en un factor de orden `exp(−2,09/1,1) ≈ 0,15`. La prueba numérica incluye el transitorio térmico y el retardo de renovación del marcador, que esa aproximación estacionaria omite.

La variante compacta mantiene 0,60 m y usa un baño térmico de 514 K en la pared del escape, con el depósito a 500 K. Se eligió el baño mediante `Tpared−500=(500−490)/(exp(0,60/1,1)−1)`, usando la temperatura de entrada aproximada de 490 K medida en el banco convencional con cilindro aislado. El balance de pared contabiliza el intercambio con ese baño. A la sección de retorno, el escape común está alrededor de 490 K y la boca cerca de 500 K. La condición lineal se aplica en el plano exterior y los tramos interiores mantienen su termodinámica variable.

Con baño de 514 K, el control converge en 1.165 vueltas y la continuación radiativa en 102. El residuo final es `1,2001631e-5`. El residuo de masa es `−4,34e-19 kg`, el máximo residual de especie en interfaces `7,68e-19 kg`, el residual de momento axial del escape compartido es cero a la precisión registrada y el de energía del conjunto es `1,33e-13 J`. Por vuelta se contabilizan `2,45729e-6 J` radiados y `−1,01413e-10 J` de corrección de cuadratura. El reinicio guardado y reabierto reproduce el retorno y los balances de la continuación en memoria. [Registro nominal](bath-paired.log).

En las vueltas diagnósticas 1.160 del control y 100 de la carga, el caudal neto por vuelta fue de 7,085817 y 7,085766 mg hacia el exterior. La diferencia relativa es de aproximadamente 7 ppm. La relación `p'_b=L dx/dt` exige presión perturbada media nula en el periodo verificado. El término de radiación y la transferencia de entalpía permanecen separados en el balance. El arranque frío con la misma geometría cruza la guardia térmica en la vuelta 249 durante el llenado. El dominio de este banco periódico requiere preacondicionamiento convencional dentro del mismo modelo físico. [Arranque frío](bath-cold-start.log).

Con el acondicionador largo, los respectivos recuentos son 1.834 y 414 vueltas, con residuo final `1,7163e-5`. Su residual de energía es `2,55e-13 J` y el de momento axial `1,09e-14 N·s`. El resultado también se reproduce desde el archivo de reinicio. [Registro alternativo](conditioner-paired.log).

La traza de la boca compacta registra 335 muestras angulares. El 99,812 % de la varianza de presión incidente sin componente continua queda en los armónicos con `ka ≤ 0,25`. `ka` vale 0,028129 por orden y el último orden en banda es el octavo. La cola fuera de banda es 0,188 % de la varianza muestreada. El máximo `|p'_b|/p_b` muestreado es `9,21e-5` y el Mach de cara muestreado máximo es `1,05e-3`. Durante toda la marcha se aplicaron las guardias de cada etapa de integración. [Espectro](bath-spectrum.log) · [Traza angular](bath-cycle.csv).

Fijada la malla y reducido el paso a la mitad, el residuo final es `1,20328e-5` en las mismas 102 vueltas radiativas. La diferencia de potencia indicada al eje es 0,00172 W en valor absoluto y la energía radiada varía de `2,45729e-6` a `2,42053e-6 J` por vuelta. [Refinamiento de paso](bath-time.log).

Al doblar la malla con iguales límites nominales de paso y CFL, el control retorna tras 1.167 vueltas y la carga tras 160. El residuo es `8,65408e-6` y el reinicio devuelve `8,87000e-6`. El balance entrega `−1,97e-13 J` de energía, `−7,99e-15 N·s` de momento y un máximo residual en interfaces de `1,59e-18 kg` por especie. La potencia al eje es `−61,4110 W` en arrastre y la radiación por vuelta `2,39203e-6 J`. El cambio espacial frente al caso nominal es 0,00827 W en potencia y 2,66 % en radiación. [Refinamiento espacial](bath-space.log).

El proyecto `bath-radiating.json` contiene el control convencional A y la solución radiativa. El reinicio retiene el retorno de la vuelta 101. Se puede reproducir por CLI.

```powershell
dotnet run --project src/Dino2.Cli -c Release -- --resume-multi-2t evidence/stage15-acoustic/bath-radiating.json evidence/stage15-acoustic/bath-restart.json artifacts/bath-cli-resumed.csv
```

## Cruce estructural

La repetición con `2e-5` y cinco vueltas dio periodicidad en dos y cuatro cilindros y en la variante reservada de 150° con acceso del jet de 0,6. Las mallas ×1, ×2 y ×4 del caso simétrico dieron 6.074,24 W, 5.814,46 W y 5.811,07 W. El impulso de asiento por cilindro pasó de `3,0649e-4` a `3,1039e-4 N·s`. La corrección de proyección del primer cilindro pasó de `2,20e-8` a `2,89e-9` y `3,81e-10 J`. El tope se verifica en la variante reservada, con aproximadamente `2,03e-5` y `2,17e-5 N·s` por cilindro. [Registros de malla](polymer-tight-m1.log) · [Registro reservado](polymer-tight-reserved.log) · [Cuatro cilindros](polymer-tight-four.log).

El factorial archivado de un cilindro aporta ocho casos periódicos por resolución. Se reconstruyeron los tres efectos principales y las cuatro interacciones mediante diferencias de diferencias y promedio sobre los niveles ajenos al contraste. El CSV publica la envolvente de las tres discretizaciones y las diferencias espacial y temporal independientes. La envolvente describe dispersión observada. No estima error estadístico ni orden asintótico. [Contrastes](factorial-interactions.csv) · [Reproducción](../../tools/stage15-factorial-contrasts.py).
