# Verificación numérica de motores turboalimentados

El L4 convencional usa un compresor centrífugo, ambos mapas sintéticos, eje común dinámico, intercooler y wastegate proporcional. El área efectiva del paso del intercooler es `0,002 m²` y la inercia del eje `3×10⁻⁵ kg·m²`. El caudal, las presiones y el régimen surgen del acoplamiento en la red 4T. El ensayo conserva el criterio de periodicidad de `10⁻⁵` y exige un residuo de eje menor de `1 W`.

| Motor [rpm] | Eje [rpm] | Ciclos | Error periódico | Residuo eje [W] | Potencia al freno [kW] | Residuo global [J] |
|---:|---:|---:|---:|---:|---:|---:|
| 3500 | 145651 | 152 | 9,06×10⁻⁶ | 0,844 | 78,64 | −1,04×10⁻¹¹ |
| 3750 | 146794 | 161 | 9,09×10⁻⁶ | 0,894 | 79,60 | −3,24×10⁻¹² |
| 4000 | 148092 | 178 | 9,53×10⁻⁶ | 0,987 | 79,99 | −3,55×10⁻¹² |

A 4000 rpm, al final del ciclo, el compresor entrega `0,09595 kg/s` corregidos con relación de presiones `1,9625` y eficiencia isentrópica `0,7443`. La turbina opera a relación de expansión `1,9811`, `0,04280 kg/s` corregidos y eficiencia `0,74`. La wastegate deriva `0,04544 kg/s` en promedio y el intercooler extrae `219,17 J/ciclo`. El residuo de masa es inferior a `1,1×10⁻¹⁷ kg` en los tres puntos. El trabajo del compresor turbo se registra en el eje turbo y el descuento por compresor en el cigüeñal es cero.

Los diagnósticos del mapa en el registro y en Desktop corresponden al estado final del ciclo. Los caudales medios y trabajos provienen de la integración de ciclo. La prueba exige cobertura durante el ciclo evaluado y verifica las coordenadas finales en ambos mapas. La toma de datos utiliza las presiones en los extremos del enlace, incluido el volumen de descarga anterior al intercooler. La temperatura del nodo frontera de escape corresponde a la condición de contorno.

Reproducción: `dotnet run --project tests/Dino2.Multicylinder.Tests -c Release -- --mapped-turbo`. Los datos y el coste computacional por régimen se conservan en [l4-mapped-turbo.log](l4-mapped-turbo.log). La verificación utiliza mapas sintéticos con procedencia registrada en el fixture.
