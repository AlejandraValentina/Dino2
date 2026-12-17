# Redes multiturbo

`TurbocompressorNetworkBuilder.ApplyParallelTurbos` crea N pares turbina/eje/compresor independientes sobre un único colector de escape y plenum de admisión. Un intercooler común puede conectarse entre los volúmenes de descarga y el plenum. Cada par acepta una wastegate de escape en paralelo. El grafo ejecutable contiene un enlace físico por componente; la presión y división de flujo emergen de los volúmenes y las leyes de componente.

La configuración valida IDs de eje únicos y exactamente una turbina y un compresor turbo por ID. El integrador incorpora una energía rotacional por eje. No se comparten estados de velocidad entre turbocompresores.

La prueba reproducible `tests/Dino2.Multicylinder.Tests --turbo-network` usa dos pares genéricos A/B en un L4 4T a 4000 rpm. Cada compresor Roots tiene `0.00004 m³/rev`; cada turbina tiene área efectiva `0.0001 m²`; cada wastegate tiene área `0.0004 m²`; el intercooler es común. Los dos ejes convergen a `53127.3 rpm`, con residuo medio de potencia `0.425 W` por eje. El punto está `Inside`, periódico (`9.20e-6`) y conserva el balance global (`5.34e-12 J`). Estos parámetros son sintéticos y no describen equipo comercial.

`ApplyGroupedTurbos` conecta un eje independiente con cada pareja exclusiva de plenum y colector que comparte cilindros. Las parejas se ordenan por el primer cilindro de cada grupo. Se admite intercooler independiente en cada rama y se mantiene el intercooler común en la red paralela. `ReplaceTurbo` cambia los componentes del eje seleccionado en el grafo y conserva los cilindros, las conexiones y los demás ejes.

| Arquitectura | Grupos | Ejes | Rango [rpm] | Potencia al freno [kW] | Ciclos |
|---|---|---:|---:|---:|---:|
| V6 | Bancadas | 2 | 43 701–51 247 | 96,41 | 64 |
| V8 | Bancadas | 2 | 43 844–51 495 | 129,46 | 56 |
| V12 | Bancadas | 2 | 43 981–51 675 | 195,45 | 45 |
| W12 | Filas | 4 | 43 652–51 318 | 192,82 | 64 |
| W16 | Filas | 4 | 43 829–51 503 | 258,92 | 57 |

Cada motor utiliza las mismas leyes de componentes. Las ramas con índice par usan un área de turbina igual a `0,88` veces la de su pareja y un desplazamiento Roots dividido por `0,88`. Todos los puntos tienen residuo de eje inferior a `0,31 W` y error periódico inferior a `10⁻⁵`. Los caudales por eje y los balances se conservan en [grouped-turbo.log](grouped-turbo.log). Se reproducen con `--grouped-turbo` en `Dino2.Multicylinder.Tests`.

La caracterización twin-scroll de entradas aerodinámicamente distintas, el biturbo secuencial y la validación experimental quedan como investigación futura. La conexión de grupos a colectores mezclados sigue siendo una topología de volumen mixto.
