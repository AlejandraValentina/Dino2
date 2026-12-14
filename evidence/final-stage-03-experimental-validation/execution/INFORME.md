# Dino2 · etapa 3 de 5 · validación experimental acotada

Se completó la campaña experimental habilitada con el solver Release de `60e8c4e`. La campaña A quedó congelada antes del diagnóstico B. Se verificaron los 33 archivos de la etapa 2 y se conservaron sus configuraciones originales. La campaña B cuantifica sensibilidad y **no produjo correcciones**. Los resultados finales conservan las predicciones A como base del dictamen. [Dictamen](DICTAMEN.md) · [Resultados finales](RESULTADOS-FINALES.csv) · [Errores por motor](ERRORES-POR-MOTOR.csv)

| Caso | Resultado observado | Decisión por alcance |
| --- | --- | --- |
| Cartwright 125 C/D, 11.740 RPM | 30,920 kW en C y 28,421 kW en D con plateau, frente a 26,0 ±0,7 kW. RMSE de expansión 7,89 y 9,01 bar. D estricto fuera de dominio. | FAILED en potencia puntual C y en presión de expansión y escape C/D bajo las bandas ensayadas. D con plateau excede el límite de certificación del escape. |
| X30 Senior y Junior | Magnitudes máximas muestreadas +3,95 % y +9,32 %. El régimen del máximo queda por encima del medido en ambos. | FAILED en régimen del pico en ambos proxies. NOT VALIDATED en magnitud predictiva, con geometría y propagación incompletas. |
| TCC-III, 800 RPM | Pico calculado 19,361 frente a 18,267 bar, a 359,0° frente a 358,5°. Trabajo indicado −27,386 frente a −29,936 J. | NOT VALIDATED. Contraste 4T de arrastre, con diferencias por fase y sesión sin emparejar. |
| LJ465Q, 5.200 RPM | 40,432 kW históricos frente a nominal de 38,5 kW, +5,02 %. | NOT VALIDATED. Contraste parcial nominal. |
| Greeves 380 Mk I/II/III | 41 puntos experimentales preservados, sin configuración representativa ejecutable. | NOT VALIDATED por geometría y admisión por pistón insuficientemente representadas. |

## Cartwright C/D

| Observable calculado | C escalar | D plateau |
| --- | ---: | ---: |
| Potencia indicada, kW | 32,441 | 29,942 |
| Potencia al eje, kW | 30,920 | 28,421 |
| Trabajo indicado, J/ciclo | 165,796 | 153,025 |
| Fricción, kW | 1,521 | 1,521 |
| Presión máxima, bar | 106,010 | 99,810 |
| Fase del máximo según muestras de traza, ° DPMS | 14,531 | 13,529 |
| CA50 prescrita, ° DPMS | 10,415 | 10,415 |
| Pérdida térmica del cilindro, J/ciclo | 44,227 | 41,690 |
| Temperatura del donante en lumbrera de escape, K | 847,86 | 874,68 |
| Masa fresca atrapada de inventario, mg | 147,115 | 137,266 |
| Eficiencia de barrido | 0,955 | 0,942 |
| CE Blair | 0,873 | 0,814 |
| DR por transferencia bruta / DR en admisión sobre masa barrida | 1,349 / 1,334 | 1,242 / 1,199 |

La potencia indicada incluye los trabajos de cilindro y cárter. El trabajo, la fase de pmax, CA50, la masa atrapada, las pérdidas térmicas y la fricción carecen de un observable independiente equivalente en la referencia congelada. Para el banco hay DR ≈1,13, CE ≈0,77 y TE ≈0,68. La temperatura del modelo se refiere al donante en lumbrera; la Fig. 5.30 corresponde a otro plano. [Ficha de fuente](../../blair-engine-gas-dynamics-validation/cartwright-125-ficha.md)

| TE, con denominador | C, cociente / kg | D plateau, cociente / kg |
| --- | ---: | ---: |
| Transferencia bruta | 0,6858 / 2,14509×10⁻⁴ | 0,6948 / 1,97561×10⁻⁴ |
| Transferencia neta más retorno de escape | 0,5478 / 2,68535×10⁻⁴ | 0,5706 / 2,40583×10⁻⁴ |
| Transferencia bruta más retorno de escape | 0,5431 / 2,70904×10⁻⁴ | 0,5546 / 2,47485×10⁻⁴ |
| Masa fresca neta en el plano de admisión | 0,6935 / 2,12140×10⁻⁴ | 0,7199 / 1,90661×10⁻⁴ |

La comparación TE queda condicionada por el denominador ambiguo de la cifra publicada. La proximidad de 0,6858 a 0,68 no identifica por sí sola la retención.

| Fase o ventana | N | C RMSE / sesgo | D plateau RMSE / sesgo |
| --- | ---: | ---: | ---: |
| Cilindro, compresión, bar | 4 | 2,763 / −0,918 | 3,455 / −1,548 |
| Cilindro, ventana de expansión Fig. 5.33, bar | 5 | 7,890 / −6,512 | 9,005 / −7,608 |
| Escape a 100 mm, lumbrera cerrada, p/pₐₜₘ | 8 | 0,283 / −0,064 | 0,292 / −0,104 |
| Escape a 100 mm, descarga inicial, p/pₐₜₘ | 3 | 0,365 / −0,349 | 0,472 / −0,444 |
| Escape a 100 mm, barrido, p/pₐₜₘ | 5 | 0,261 / +0,011 | 0,269 / +0,0002 |
| Escape a 100 mm, posterior al cierre del transfer, p/pₐₜₘ | 2 | 0,370 / −0,342 | 0,442 / −0,432 |

La ventana publicada de expansión llega a 88° e incluye el comienzo de la descarga a 81°. Faltan datos de presión de cilindro durante el intercambio. Se usaron coordenadas publicadas y se conservó la fase original. [Presión comparada en los nudos](curvas/cartwright-comparacion.csv) · [Curvas de modelo](curvas/cartwright-modelo.csv)

La reproducción previa con otra malla y selección registró 132/173. Aquí el plateau actuó en **131/170 (77,06 %) a 24** y **144/183 (78,69 %) a 48**. D estricto falla en ambas mallas al alcanzar una abertura con relación k de aproximadamente 2,19×10⁻¹², por debajo de 0,127. En C la descarga es escalar, de modo que no se genera una fracción de consultas de mapa. El cambio del contrato de C a D con plateau mueve −2,499 kW y −9,849 mg. La malla mueve −0,220 kW en C y +0,052 kW en D con plateau.

En D, Cd de transfer ±0,05 mueve −0,813/+0,636 kW, Yamaha6 mueve −0,514 kW y la presión de cola +3 % mueve −0,359 kW. El avance +2° aumenta pmax 8,63 bar y cambia la potencia +0,597 kW. Hohenberg +10 % cambia la pérdida térmica +4,05 J/ciclo y la potencia +0,066 kW. Una banda de fricción ±50 % supone ∓0,761 kW al eje. Esto muestra la sensibilidad al intercambio y la diferencia entre el ajuste aparente de potencia y la respuesta de presión. Los escenarios evaluados de D mantienen RMSE combinado de presión de cilindro en torno de 6,83–7,44 bar.

Aun tomando la cota alta de lectura (26,7 kW), C a 48 da 30,700 kW y supera el criterio puntual del 10 %. En la ventana de expansión, al incluir las dos mallas, la lectura y ±3° por nudo, y los escenarios de D, el RMSE residual mínimo queda en **4,94 bar para C** y **5,78 bar para D** frente a 1,5 bar de lectura. En escape los residuos mínimos por subfase quedan entre 0,163 y 0,323 p/pₐₜₘ frente a 0,08 de lectura. Estos `FAILED` corresponden a la representación congelada y las perturbaciones ensayadas, con el desacuerdo de fase conservado.

## IAME X30

Se observaron 15 regímenes comunes entre 6.500 y 16.000 RPM. Primero se calcularon once puntos de cobertura por variante y se completaron cuatro regímenes intermedios en las ventanas de máximos. Se mantuvo geometría agregada y ley histórica en ambas configuraciones. [Curvas](curvas/x30-potencia.csv) · [Diferencial](curvas/x30-diferencial.csv) · [Gráfico de contrastes](comparaciones.png)

| Variante | Pico publicado | Máximo calculado en el intervalo | RMSE / sesgo de curva |
| --- | --- | --- | --- |
| Senior | 21,345 kW a 11.500–12.000 RPM | 22,188 kW a 16.000 RPM, borde superior | 2,701 / +0,724 kW |
| Junior | 15,503 kW a 11.000 RPM | 16,947 kW a 13.500 RPM | 2,393 / +1,441 kW |

La magnitud nominal del máximo entra en ±10 % para ambas variantes. La separación del máximo calculado frente al candidato experimental más cercano que admite la lectura es ≥4.000 RPM en Senior y ≥1.000 RPM en Junior, sobre la malla publicada. Excede ±250 RPM. La curva Senior calculada sube en el extremo superior mientras el banco cae después del pico; Junior mantiene una meseta alta donde el banco decae.

El diferencial de la restricción tiene RMSE de 1,130 kW y sesgo de −0,717 kW. Supera la banda de lectura ±0,4 kW en 11 de 15 regímenes. A 11.500 RPM el banco da 5,875 kW y el cálculo 4,266 kW. A 12.500 RPM da 5,483 frente a 5,324 kW. A 16.000 RPM el cálculo excede al banco en 1,490 kW. El modelo captura la reducción de potencia por restricción en el entorno de la meseta del banco, con amplitud y dependencia del régimen incompletas.

La malla mueve como máximo 0,093 kW en los ocho puntos 24→48 de X30, frente a errores de curva de varios kW. A 48, Senior a 16.000 RPM da 22,173 kW y Junior a 13.500 RPM da 16,928 kW. La potencia en esos regímenes sigue por encima del máximo calculado en sus ventanas experimentales por 1,671 y 0,811 kW, respectivamente, después de descontar el mayor cambio de malla observado. A 11.500 RPM el prior Yamaha6 cambia −1,300 kW y −5,632 mg en Senior. Alargar 10 % la admisión mueve +0,296 kW. Cd de transfer ±0,05 mueve −0,015/+0,004 kW en este punto. Avanzar 2° mueve +0,077 kW y +4,43 bar de pmax. La fricción contribuye una banda orientativa de ∓0,773 kW. El cambio de malla observado y los efectos a 11.500 RPM carecen de extrapolación justificada a toda la curva.

## TCC-III y contrastes parciales

En TCC-III el sesgo de pico es +1,095 bar y +0,5°. RMSE y sesgo por fase, respectivamente en bar, son admisión/intercambio 0,019 y +0,012; compresión 0,366 y +0,227; expansión 0,476 y +0,300; escape/intercambio 0,024 y −0,001. La integración a malla angular común da −27,386 frente a −29,936 J de trabajo indicado y −6,066 frente a −6,645 J de bombeo. El refinamiento cambia como máximo 0,0006 bar en la traza. Bajar la pared cambia el pico −0,052 bar. Reducir por separado el Cd de admisión o de escape mueve el trabajo de bombeo −0,418 y −0,394 J. Los cambios de pico en estos escenarios no absorben el sesgo del caso base. [Curva comparada](curvas/tcc-iii-comparacion.csv) · [Escenarios](tcc-iii-contrastes-presion.csv)

LJ465Q usa el proxy histórico original de 5.200 RPM y su CSV original para confrontar la única cifra nominal emparejable. Las dos huellas y la nota de procedencia están en el manifiesto A. Greeves conserva las 41 filas transcritas y sus tiempos y geometría documentados en el manifiesto de etapa 2. [Curvas de Greeves](curvas/greeves-prestaciones.csv)

## Reproducción y trazabilidad

Los archivos [originales-a.zip](originales-a.zip) y [originales-b.zip](originales-b.zip) contienen un directorio por corrida con proyecto JSON, salida cruda de CLI, avisos, tiempos, código de retorno y huellas de entrada y de los binarios. Se preservan las series completas de presión de escape por celda de las ejecuciones correspondientes. La campaña A incluye 34 invocaciones registradas y B incluye 26. Solo el Cda estricto de D no alcanzó un punto periódico en A o B. Los controles verificaron residuos de masa <10⁻¹⁰ kg, energía <10⁻⁷ J y error periódico dentro de la tolerancia del proyecto para cada punto resuelto. Esas cotas son comprobaciones de consistencia de esta campaña.

Se ejecutaron hasta cuatro procesos independientes en un equipo Windows con 12 hilos lógicos y unos 19,75 GiB de memoria. Las verificaciones 2T a 48 celdas resueltas tardaron aproximadamente 62–100 s. Los tiempos incluyen arranque y contención. El primer intento de empaquetar TCC-III esperaba una columna de estado ausente en el CSV 4T; se corrigió el envoltorio y se repitió ese punto. Las corridas 2T completas se recuperaron mediante sus huellas. [Cronometraje por punto](RENDIMIENTO.csv)

Desde la raíz, para una reproducción independiente, usá una carpeta de corridas nueva y una carpeta de tablas nueva:

```powershell
$stage = 'evidence/final-stage-03-experimental-validation/execution'
$runs = 'artifacts/final-stage-03-reproduccion'
$report = 'artifacts/final-stage-03-tablas'
$env:PYTHONDONTWRITEBYTECODE = '1'
./.tools/dotnet/dotnet.exe build src/Dino2.Cli/Dino2.Cli.csproj -c Release
python "$stage/ejecutar.py" A --out $runs
python "$stage/consolidar.py" A --raw $runs --out $report
python "$stage/ejecutar.py" B --out $runs
python "$stage/consolidar.py" B --raw $runs --out $report
```

Los archivos de ejecución registran las huellas de la compilación utilizada. Una recompilación desde otro commit documental puede cambiar la etiqueta de procedencia y el hash del binario aun con el mismo código de solver. Para repetir exactamente la compilación original usá el CLI Release compilado en `60e8c4e`. Las huellas de la entrega original están en [HUELLAS-BASELINE.json](HUELLAS-BASELINE.json) y [HUELLAS-RESULTADOS.json](HUELLAS-RESULTADOS.json).

Se consultó `E:/V4-2T-viabilidad/biblioteca-validacion` para contrastar el catálogo de fuentes y su protocolo. Los datos de cálculo se tomaron de las versiones congeladas en el repositorio. El catálogo tenía SHA-256 `005b6f05863bbef47f1513920cffd9f6fe57f07de89af930e92c79c61f500387` y el protocolo `4c5e816b8f142887265edd31626a0b3d816bd8efeb31e2cd2413e127afe97b1f`.

La reconstrucción desde ambos ZIP produjo exactamente las huellas de las tablas y los archivos entregados. Se verificaron 60 proyectos archivados y el dictamen por observable contiene 13 resultados `FAILED` y 177 `NOT VALIDATED`. La tabla A congelada conserva los nombres nativos de ambas CLI. [Copia para importadores que ignoran mayúsculas](RESULTADOS-BASELINE-LECTURA.csv). La [auditoría independiente](../independent-audit/DICTAMEN-INDEPENDIENTE.md) comprobó los datos de A y sus discrepancias iniciales. Este informe agrega las verificaciones de malla y los escenarios posteriores.
