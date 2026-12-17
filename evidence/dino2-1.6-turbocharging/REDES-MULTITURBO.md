# Redes multiturbo

`TurbocompressorNetworkBuilder.ApplyParallelTurbos` crea N pares turbina/eje/compresor independientes sobre un único colector de escape y plenum de admisión. Un intercooler común puede conectarse entre los volúmenes de descarga y el plenum. Cada par acepta una wastegate de escape en paralelo. El grafo ejecutable contiene un enlace físico por componente; la presión y división de flujo emergen de los volúmenes y las leyes de componente.

La configuración valida IDs de eje únicos y exactamente una turbina y un compresor turbo por ID. El integrador incorpora una energía rotacional por eje. No se comparten estados de velocidad entre turbocompresores.

La prueba reproducible `tests/Dino2.Multicylinder.Tests --turbo-network` usa dos pares genéricos A/B en un L4 4T a 4000 rpm. Cada compresor Roots tiene `0.00004 m³/rev`; cada turbina tiene área efectiva `0.0001 m²`; cada wastegate tiene área `0.0004 m²`; el intercooler es común. Los dos ejes convergen a `53127.3 rpm`, con residuo medio de potencia `0.425 W` por eje. El punto está `Inside`, periódico (`9.20e-6`) y conserva el balance global (`5.34e-12 J`). Estos parámetros son sintéticos y no describen equipo comercial.

No se ha validado turbo por bancada, doble entrada twin-scroll, secuencial, diferente tamaño de turbinas, mapas concurrentes, W12/W16 turbo ni respuesta transitoria de la wastegate.
