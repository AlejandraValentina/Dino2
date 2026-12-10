# Barrido termodinámico Blair 1990 en el solver 2T

Integración experimental a partir de `236ed84`. Se usaron la geometría A2 y los parámetros de Cartwright a 11.740 rpm de la campaña de Muse. D usa Cda en el escape y C usa Cd escalar. Ambas configuraciones emplean lámina estática. Los perfiles publicados SCRE y Yamaha 6 se aplicaron como hipótesis de barrido, sin ajustar sus parámetros a potencia, presión o atrapamiento. El caso de lámina dinámica de período 2 sigue abierto en cuanto a su representatividad física.

## Contrato utilizado en el motor

- El campo opcional `"blair1990Scavenging": "Scre"` o `"blair1990Scavenging": "Yamaha6"` activa el modelo en configuración 2T monocilíndrica con transfer agregado, ports-v4 y `freshExtractionRatio=1`. Omitir el campo selecciona el comportamiento histórico de la configuración. El cierre jet–masa existente tiene su propio estado y selector.
- La zona de desplazamiento guarda especies marcadas frescas y residuales y energía interna. Los inventarios complementarios son la zona de mezcla. Ambas zonas cierran a presión común con el volumen instantáneo. El pistón recibe esa presión y las zonas se reparten el mismo trabajo de compresión y expansión mediante el cierre diferencial existente.
- Las funciones Y y S de Prog. 3.2 se evalúan con el progreso acumulado del transfer entrante, como volumen equivalente a la presión instantánea del cilindro y a la temperatura y composición del cárter, dividido por la cilindrada. El progreso queda fijo durante la reversión. Se distinguen así la coordenada empírica de barrido y los flujos firmados de masa y de trazador. Tras SR=1, el cálculo sigue la ley publicada de los perfiles, con S=0 e Y=0.
- S solicita cortocircuito directo de la corriente entrante. Su realización está limitada por el escape saliente calculado en la misma subetapa. Para un bypass positivo se resuelve la fracción del donante de cara con composición y entalpía ponderadas por masa de cárter y mezcla. Y asigna a desplazamiento su fracción de la corriente que entra y permanece en el cilindro. Esta adaptación usa los caudales calculados del motor, que pueden diferir de la igualdad de volúmenes entrante y saliente del banco idealizado.
- El escape saliente restante y el transfer inverso toman gas de la zona de mezcla. Esta elección protege el inventario de desplazamiento durante el barrido. El retorno de escape entra a mezcla con la composición, entalpía y marcador del conducto. La pared intercambia calor con mezcla. Al encendido se fusionan los inventarios conservando especies y energía para la reacción histórica, se contabiliza el marcador del ciclo y se reinicia el progreso para el siguiente barrido. La carga retenida participa en la combustión y en el estado del siguiente ciclo.

La implementación reutiliza las leyes del banco y el cierre diferencial de las zonas del motor. Los flujos se evalúan junto a los ductos en Heun o RK4. El CSV de traza exporta SR, masa de desplazamiento y caudal directo de cortocircuito para las simulaciones Blair. Durante el barrido, `t_cylinder_k` indica la temperatura de la zona de mezcla y `p_cylinder_pa` indica la presión común.

## Cartwright a 11.740 rpm

| Variante | Perfil | Potencia eje (kW) | DR | TE exportada | TE por entrega transfer | CE | Fresca atrapada (mg) |
|---|---|---:|---:|---:|---:|---:|---:|
| D | Histórico | 13,04 | 1,154 | 0,365 | 0,365 | 0,421 | 67,0 |
| D | SCRE | 29,24 | 1,251 | 0,558 | 0,699 | 0,875 | 139,2 |
| D | Yamaha 6 | 28,49 | 1,272 | 0,546 | 0,672 | 0,855 | 136,0 |
| C | Histórico | 13,04 | 1,159 | 0,362 | 0,362 | 0,420 | 66,7 |
| C | SCRE | 31,59 | 1,354 | 0,546 | 0,689 | 0,932 | 148,3 |
| C | Yamaha 6 | 30,60 | 1,374 | 0,533 | 0,659 | 0,906 | 144,1 |
| Experimental (lectura de figuras) | | ≈26,0 | ≈1,13 | | | ≈0,77 | |

La TE experimental es ≈0,68. Se muestran los dos cocientes de Dino porque el tratamiento del retorno cambia la comparación. La TE exportada divide la masa fresca atrapada por la suma de entrega fresca positiva por transfers y retorno fresco del escape. `trapping_per_transfer_delivery` usa solo la entrega fresca positiva por transfers. En D con SCRE retornan 50,4 mg frescos por escape ante 199,0 mg entregados por transfers. Así, los dos cocientes son 0,558 y 0,699. La proximidad de este último a 0,68 requiere confirmar el denominador experimental. DR, CE y potencia quedan por encima de las lecturas experimentales. [Ficha Cartwright](../blair-engine-gas-dynamics-validation/cartwright-125-ficha.md) · [Datos de la campaña](cartwright.csv).

En D con SCRE, la entrega aumenta 15,4 mg y el transfer inverso devuelve 6,5 mg al cárter. La pérdida neta de fresco por escape, calculada como salida menos retorno, baja de 116,6 a 53,3 mg. Esa reducción de 63,3 mg explica la mayor parte de los 72,2 mg adicionales de fresco atrapado.

El mapa cambia poco el control histórico. Bajo SCRE, D−C reduce DR en 0,103, la masa atrapada en 9,1 mg y la potencia en 2,35 kW. La TE exportada sube 0,012. Con Yamaha 6 se observa la misma dirección del efecto. Con paso máximo de 0,5°, el plateau Cda alcanza aproximadamente el 76–79 % de las muestras con mapa en D. La comparación aísla el efecto del uso del mapa con su política de plateau dentro de este modelo. La cobertura medida sigue limitando la interpretación.

En los cinco puntos digitalizados de presión durante la expansión (Fig. 5.33), D pasa de un sesgo de −15,85 bar con barrido histórico a −7,61 bar en SCRE y −7,84 bar en Yamaha 6. La incertidumbre de la digitalización limita la interpretación de esta comparación de pocos puntos.

## Contraste X30 Senior

Los nueve puntos con la geometría fig. 9 del X30 fueron periódicos. Cada celda muestra potencia de eje (kW) y TE exportada.

| rpm | Histórico | SCRE | Yamaha 6 |
|---:|---:|---:|---:|
| 8.500 | 7,83 / 0,397 | 10,63 / 0,457 | 9,68 / 0,445 |
| 11.500 | 13,15 / 0,494 | 17,04 / 0,589 | 15,71 / 0,559 |
| 13.500 | 9,61 / 0,452 | 17,27 / 0,613 | 14,67 / 0,562 |

Los dos perfiles superaron el punto de 8.500 rpm que había fallado en el ensayo anterior. La diferencia de potencia entre perfiles crece con el régimen y cuantifica la sensibilidad a esta elección de barrido. [Datos de la campaña](x30.csv).

## Verificación numérica

La solución completa compila en Release. Pasaron los bancos volumétrico y termodinámico Blair, sus pruebas de mecanismos y reversión, `--2t-physical-domain` y `--stage15-local`. Los seis puntos Cartwright a paso máximo de 0,5° alcanzaron periodicidad en 33–40 ciclos. Los controles históricos reprodujeron la campaña de Muse. Entre los seis puntos Cartwright y los nueve del Senior, los residuos absolutos de balance fueron como máximo 1,7·10⁻¹⁸ kg de masa, 3,2·10⁻¹² J de energía y 1,1·10⁻¹⁸ kg de trazador fresco.

La campaña comprueba que el caudal de cortocircuito muestreado está entre cero y el menor de los caudales entrante por transfer y saliente por escape, y que la masa de desplazamiento está entre cero y la masa total del cilindro. En Cartwright, Yamaha 6 llega a unos 23 g/s de cortocircuito directo. SCRE tiene S=0. Ambos perfiles presentan inversión del transfer y retorno de escape.

Al reducir el paso máximo de 0,5° a 0,1°, las cuatro combinaciones D/C con Blair volvieron a cerrar en período 1. La potencia cambió como máximo 0,085 %, la TE exportada menos de 0,00043 y DR menos de 0,00042. Los residuos fueron como máximo 2,2·10⁻¹⁸ kg de masa, 5,3·10⁻¹² J de energía y 2,1·10⁻¹⁸ kg de trazador fresco. Esta comparación cubre sensibilidad temporal a malla fija. [Resultados a 0,1°](cartwright-paso-01.csv).

## Reproducción

Ejecutar desde la raíz del repositorio con el SDK .NET 10 local y Python. Cada directorio de salida contiene el proyecto ejecutado, los CSV de curva y traza, el log y un resumen. La campaña de Muse y sus resultados se conservan en su carpeta original.

```powershell
.tools/dotnet/dotnet.exe build src/Dino2.Cli -c Release
python evidence/blair1990-engine-integration/run_campaign.py --out artifacts/blair1990-cartwright
python evidence/blair1990-engine-integration/run_campaign.py --out artifacts/blair1990-fine --profile Scre Yamaha6 --step 0.1
python evidence/blair1990-engine-integration/run_campaign.py --out artifacts/blair1990-x30 --engine Senior-8500 Senior-11500 Senior-13500
```
