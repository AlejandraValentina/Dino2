# Sensibilidad controlada

Se ejecutaron diez casos por arquitectura, L4 y V8, a partir de motores de la misma geometría y configuración de combustión. El caso turbo de referencia usa Roots, turbina genérica y un intercooler por grupo. La referencia V8 usa dos turbocompresores equivalentes para aislar cada factor. La separación asimétrica por bancada se verifica en la campaña de redes. El compresor mecánico usa una transmisión `13:1` y el mismo tipo de compresor, con el trabajo registrado en el cigüeñal. La referencia atmosférica mantiene sus conductos principales y no comparte el trazado de interceptación de los componentes turbo.

| Cambio individual | Δ potencia L4 [kW] | Δ potencia V8 [kW] | Resultado observado |
|---|---:|---:|---|
| Área de turbina +10 % | +2,10 | +4,19 | La admisión sube y la contrapresión media baja |
| Cilindrada del Roots +10 % | +0,005 | +0,010 | El régimen de eje cae cerca de 4680 rpm |
| Umbral wastegate 150 → 140 kPa | −2,71 | −5,43 | La contrapresión baja cerca de 8,95 kPa |
| Efectividad del intercooler 0,75 → 0,50 | −2,97 | −5,93 | La carga entra cerca de 20 K más caliente |
| Inercia del eje +50 % | +0,001 | +0,002 | El recorrido sube de 56 a 59 ciclos |
| Pérdida de cojinete ×2 | −0,034 | −0,067 | El régimen de eje baja cerca de 22 rpm |
| Régimen 4000 → 4250 rpm | −0,43 | −0,86 | El par y la potencia bajan en estos puntos y el eje acelera |

El L4 entrega `30,70 kW` atmosférico, `63,81 kW` con sobrealimentación mecánica y `66,10 kW` con turbo. El BSFC correspondiente es `295,83`, `263,78` y `251,86 g/kWh`. En el V8 la comparación es `61,39`, `127,62` y `132,19 kW`. El CSV incluye par, presiones, temperaturas disponibles, BSFC, estado estacionario, error periódico, conservación y coste de integración. El camino histórico de colectores atmosféricos guarda presiones de unión, sin temperaturas de nodo en ese resultado.

Se mantuvieron `200` ciclos máximos y `10⁻⁵` de tolerancia periódica. Los veinte casos cerraron con el dominio de componentes aceptado. El coste queda acotado a veinte puntos, con una perturbación por ejecución y sin cruzar combinaciones. Los resultados reflejan los componentes y condiciones sintéticas elegidos.

[Resultados y datos crudos](RESULTADOS-COMPARATIVOS.csv)

El CSV incluye al final la comparación separada del monocilíndrico 2T. En 2T, las presiones representan las condiciones medias del límite de admisión y escape. La temperatura de colector se informa en los modos turbo. [TURBOALIMENTACION-2T.md](TURBOALIMENTACION-2T.md)
