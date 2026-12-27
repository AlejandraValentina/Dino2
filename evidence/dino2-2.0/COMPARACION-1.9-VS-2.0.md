# Comparación Dino2 1.9 vs 2.0

## Caso sintético controlado

Ambas filas usan el mismo caso de desarrollo sintético y difieren solo en combustión: Wiebe prescrita de 1.9 frente a `Galindo2011Global`. La geometría base proviene del fichero Cartwright de la evidencia anterior, pero admisión, transferencia y volumen de cárter se alteraron; no representa Cartwright medido.

| Magnitud | 1.9 Wiebe | 2.0 correlación | Cambio |
|---|---:|---:|---:|
| Potencia al eje | 11,478986 kW | 11,690100 kW | +1,84 % |
| Par | 9,3370 Nm | 9,5087 Nm | +1,84 % |
| IMEP | 533,103 kPa | 541,760 kPa | +1,62 % |
| Presión máxima | 4,739 MPa | 7,707 MPa | +62,6 % |
| Masa fresca atrapada | 76,537 mg | 77,362 mg | +1,08 % |
| Masa residual | 5,486 mg | 5,925 mg | +7,99 % |
| Eficiencia de barrido | 0,93312 | 0,92886 | −0,00426 absoluto (−0,456 puntos porcentuales) |
| Error de periodicidad | 1,621e−4 | 1,784e−4 | ambos bajo 2e−4 |
| Error de masa | 9,54e−19 kg | −2,77e−19 kg | cierre numérico |
| Error de energía | −1,35e−12 J | −1,26e−12 J | cierre numérico |

La presión máxima sube mucho en este caso porque la correlación da una duración integrada de 9,907°, frente a la duración nominal prescrita cercana a 41°. El resultado identifica una sensibilidad y un riesgo de extrapolación. **No demuestra una mejora de exactitud ni autoriza a recomendar Galindo para este motor.** La comparación temporal de la potencia entre 0,5° y 0,25° fue 0,012 %.

La comparación reproducible completa está en `galindo-focused.stdout.log` y los códigos de salida/flujo de error en sus archivos hermanos.
