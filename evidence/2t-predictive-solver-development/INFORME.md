# Desarrollo del solver predictivo 2T

El commit local `93047ee` consolidó la integración Blair y su evidencia desde `5536420`. Antes del commit coincidieron 15 SHA-256 de la auditoría integrada y nueve de cada uno de los dos registros posteriores. Los tres parches se comprobaron con aplicación inversa en seco. La rama de trabajo recibió commits separados de indicadores, Wiebe, calor, extracción, perfiles y TransferJet. [Integración anterior](../blair1990-engine-integration/INFORME.md) · [Auditoría](../2t-integrated-scientific-audit/INFORME.md).

## Indicadores

Denótese D la carga fresca bruta por transfer, R su retorno al cárter, E la carga fresca que sale por escape, F la que retorna desde el escape, M la atrapada y A el trazador neto integrado en la boca de admisión. La TE exportada históricamente es M/(D+F). Los nuevos campos exponen M/D, M/(D−R+F), M/(D+F) y M/A. El balance del cilindro verifica M=(D−R)−(E−F). La admisión neta exterior y la neta en la lámina se cuadraturan con las mismas subetapas que los flujos energéticos para distinguir sus planos de medida. Un denominador sin suministro positivo deja la TE sin valor.

DR histórico es D/(ρᵢVd). Se añade DR medido virtualmente A/(ρᵢVd) y A/[ρᵢ(Vd+Vc)]. El SR de entrega fresca a condiciones de admisión es D/(ρᵢVd), mientras que el SR instantáneo del transfer agregado integra ṁ⁺RₖTₖ/p_c y divide por Vd; este último incluye todo el gas entrante. SE es M/masa atrapada total; CE se da con ρᵢVd y con ρᵢ(Vd+Vc), la referencia volumétrica de Blair. ρᵢ es la densidad de la mezcla fresca virtual en la admisión. Las lecturas experimentales pueden referirse solo al aire.

En D-SCRE, TE bruta/neto/incluyendo retorno/metered = 0,699/0,573/0,558/0,723. La CE pasa de 0,875 a 0,826 al referirse al volumen total en PMI Vd+Vc. La lectura experimental de TE ≈0,68 tiene incertidumbre de lectura ≈0,03 y su denominador sigue siendo ambiguo. [Datos Cartwright](cartwright.csv).

## Configuraciones experimentales

- **Combustión.** `combustion.wiebe` admite `a` y `normalize`. `wiebeExponent`, `advanceDeg`, `delayS`, `durationDeg` o `durationS`, y `burnFraction` mantienen sus papeles explícitos. Para Cartwright, se reproduce `Cburn * (1 - exp(-5.25 * z^2.25))` en 41° desde −6,2° ATDC. El combustible quemado al final es Cburn·(1−exp(−5,25)) del disponible. CA10/50/90 refieren a lo efectivamente quemado. Omitir `wiebe` selecciona la ley histórica.
- **Calor.** `cylinderHeatTransfer.splitByZoneVolume` usa fracción de volumen como proxy de superficie mojada por zona. Evalúa el coeficiente a la media volumétrica, cada ΔT con su temperatura zonal, y aplica el flujo con signo. La carga fría puede ganar calor. El calor total resta una sola vez al cilindro y se reparte en su cierre común. Hohenberg es la referencia histórica; `annandCoefficient: 0.26` usa la variante convectiva del banco con propiedades de aire aproximadas. Las dos correlaciones provienen de modelos de cilindro y la disipación de un chorro de barrido queda fuera de su formulación. Annand aquí omite radiación y su coeficiente procede del banco independiente.
- **Extracción.** Omitir `blairExtraction` protege el desplazamiento. `byVolume: true` reparte el volumen de salida por fracción zonal y convierte por densidades, lo que da reparto másico por inventarios. `jetReach` modula el acceso según `pathLengthM`, `angleToExhaustDeg` y `penetrationCoefficient`. Usa el menor alcance cercano/lejano y su proyección hacia el escape durante transfer directo. La regla se limita al alcance de la trayectoria suministrada. La reorientación por pared y la memoria del frente fuera de la fase de entrada quedan por caracterizar. En todos los casos la inversión del escape toma el donante del ducto, el transfer inverso drena mezcla, y la salida carga la entalpía y las especies de los inventarios extraídos. Cartwright y X30 carecen de geometría de chorro suficiente para aplicar la regla C.
- **Perfiles.** Los presets publicados son SCRE y Yamaha 6. Yamaha 14 usa la reconstrucción de Muse con SRM=0,927 y SCPD=0,116, etiquetada Derived, con dominio [0, 1,8] y banda SEv de 0,02. La reconstrucción genérica ajusta un banco conservativo a puntos admisibles de un intervalo B96 declarado. Para Yamaha 14, el ajuste B96 da pureza negativa en SR=0,08, mientras que el banco verifica la reconstrucción desde SR=0. Una tabla SEv valida origen, dominio y pendientes entre cero y uno; usa la pureza de escape 1−dSEv/dSR para solicitar bypass directo y dirige el remanente a desplazamiento. Esa realización reproduce el banco de igual volumen y depende de la disponibilidad real de escape e inventario en el motor.
- **TransferJet.** Los datos geométricos se declaran por runner y las magnitudes instantáneas se observan en su cara aceptada. [Contrato de intercambio](CONTRATO-CFD.md).

## Cartwright C y D, 11.740 rpm

Cada fila modifica un factor respecto de SCRE. Annand conserva el reparto zonal y se compara directamente con Hohenberg zonal.

| Variante | C kW | D kW | C masa fresca (mg) | D masa fresca (mg) |
|---|---:|---:|---:|---:|
| Histórico | 13,04 | 13,04 | 66,7 | 67,0 |
| SCRE | 31,59 | 29,24 | 148,3 | 139,2 |
| Wiebe de Blair | 30,98 | 28,49 | 147,4 | 137,5 |
| Hohenberg zonal | 31,54 | 29,17 | 148,1 | 138,9 |
| Annand zonal | 16,68 | 28,53 | 86,3 | 143,5 |
| Extracción por volumen | 13,15 | 13,16 | 67,2 | 67,5 |
| Yamaha 14 derivado | Fuera de dominio | 29,18 | — | 138,9 |

Las corridas usaron las entradas auditadas, geometría A2 y láminas estáticas. C difiere de D por el mapa Cda del escape. El Wiebe original desplaza CA50 de 8,55° a 10,42° ATDC. En D el pico baja de 110,8 a 99,9 bar y el RMSE de los cinco puntos de expansión pasa de 9,01 a 8,99 bar. La temperatura del donante de escape ponderada por la masa saliente pasa de 864 a 874 K. Esa magnitud caracteriza la entrada del escape y su comparación con un termopar requiere conocer plano y respuesta. D con extracción por volumen vuelve a TE≈0,367. C con Yamaha 14 cruza SR=1,8 durante el transitorio y el solver declara el punto fuera de dominio. El mapa Cda mantiene la extrapolación señalizada de la campaña de Muse. [Resultados y balances](cartwright.csv).

Al repetir Annand con paso máximo de 0,25°, C entrega 16,69 kW y D 28,53 kW. La divergencia C/D persiste con este refinamiento temporal. En D, Annand transfiere 74,35 J a la pared por ciclo frente a 43,39 J de Hohenberg zonal. Las dos correlaciones requieren contraste térmico independiente para seleccionar una por motor. [Sensibilidad temporal Annand](annand-paso-025.csv) · [Presión angular](cartwright-angular.csv).

## X30 Senior y Junior

La malla de 6.500 a 16.000 rpm en intervalos de 500 rpm produjo 75 puntos periódicos de 80. Los cinco casos restantes corresponden al Junior histórico entre 14.000 y 16.000 rpm, donde la fracción residual al encendido excede el 0,30 de oxidación parcial. Los dos SCRE fueron periódicos en toda la malla. Cada celda indica el máximo de potencia en la malla y su régimen.

| Motor | Histórico | SCRE | Experimental digitalizado |
|---|---:|---:|---:|
| Senior | 13,15 kW a 11.500 rpm | 18,40 kW a 12.500 rpm | 21,35 kW a 11.500–12.000 rpm |
| Junior | 7,56 kW a 11.500 rpm | 13,46 kW a 13.500 rpm | 15,50 kW a 11.000 rpm |

SCRE incrementa la potencia y desplaza el máximo más allá de los regímenes experimentales. Los parámetros se conservaron fijos para toda la campaña. Los efectos de Wiebe, térmica y extracción se aislaron en Cartwright, con presión angular experimental disponible. [Barridos X30](x30.csv) · [Potencia experimental](../real-engines/x30-measured.csv).

## Metghalchi–Keck

El escalado 4T existente multiplica la duración por la relación de diámetro y de velocidad de llama efectiva, con un término de turbulencia proporcional a la velocidad media de pistón. El banco de Cartwright da en D-SCRE al inicio de combustión ≈895 K, 45,5 bar y residuo 0,057. La temperatura excede los 350–700 K usados como dominio práctico del fit. El Cartwright trabaja además con mezcla rica de entrada y la evidencia de dilución del fit corresponde a φ=1. La aplicación 2T requeriría separar φ atrapada de residual y formular la velocidad turbulenta propia del cilindro. Estos datos fundamentan mantener el escalado como estudio y conservar Wiebe prescrito como control 2T. [Banco de combustión y térmica](../2t-advanced-predictive-research/02-combustion.md).

## Reproducción

```powershell
.tools/dotnet/dotnet.exe build src/Dino2.Cli -c Release
python evidence/2t-predictive-solver-development/run_campaign.py cartwright --out artifacts/2t-predictive-cartwright
python evidence/2t-predictive-solver-development/run_campaign.py cartwright --variant Annand --step 0.25 --out artifacts/2t-predictive-annand-025
python evidence/2t-predictive-solver-development/run_campaign.py x30 --out artifacts/2t-predictive-x30
```

Cada corrida escribe configuración y SHA-256 de entrada, curva, traza angular y log. Los controles de Cartwright reproducen la potencia auditada a menos de 10⁻⁹ W. En los 90 puntos periódicos, el máximo residuo absoluto fue 3,9·10⁻¹² J de energía, 2,9·10⁻¹⁸ kg de masa y 2,5·10⁻¹⁸ kg de trazador. La identidad de carga fresca del cilindro cerró a 3,4·10⁻¹⁹ kg. La solución completa compila en Release. Pasaron `--2t-predictive-contracts` (incluidos dos motores sintéticos con perfil tabulado y extracción por alcance), los bancos Blair y las regresiones `--2t-physical-domain` y `--stage15-local`.
