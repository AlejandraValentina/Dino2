# Incertidumbre y propagación

## Inventario

| Fuente | Estado cuantitativo | Efecto que puede sostenerse |
|---|---|---|
| Ruido/instrumentación de TCC | Sin certificado/incertidumbre/covarianza enlazada a la traza concreta. | RMSE no debe contrastarse con tolerancia estadística inventada. |
| Muestreo/digitalización TCC | 0,5 CAD y 1440 muestras; dispersión de ciclo/selección de traza no disponible. | La incertidumbre de fase no se separa de la del instrumento con este registro. |
| Digitización X30 Fig. 10 | Curva a 500 rpm; precisión de lectura/covarianza por punto no publicada en artefacto. | Los decimales CSV no significan esa exactitud. |
| Greeves tablas | Potencia redondeada; fuente caracteriza transductores de presión cerca de ±3% FS, no potencia. | No transferir tolerancia de presión a potencia, par o curva de presión. |
| Parámetros/condiciones | Algunos Cd/alzadas/particiones son estimados; no hay distribuciones conjuntas trazables de sesión. | Sensibilidad por escenario no es intervalo probabilístico. |
| Discretización | TCC: máximo delta puntual 0,0006123 bar en prueba archivada. Otros estados requieren convergencia propia. | Error numérico caracterizado solo para ese caso/observable y refinamientos. |
| Modelo estructural | 0D/1D, cierres de combustión, barrido, transferencia, fricción y turbina simplificada. | Discrepancia de modelo no se debe sumar como ruido instrumental sin método. |

## Lo cuantificado y lo pendiente

Cuantificado de forma determinista: RMSE/MAE/sesgo, diferencias de refinamiento y barridos de escenarios documentados en `DIAGNOSTICO-BASE.md` y evidencias 13. No cuantificado: incertidumbre expandida de sensor, fase, digitalización, repetibilidad, condiciones de borde, geometría efectiva y covarianza por origen común. No se forman intervalos de confianza con una curva y ruido desconocido.

## DiscretizationSensitive

Cuando una decisión de diseño cambia con refinamiento/condición numérica, registrar `DiscretizationSensitive` como resultado científico y repetir con estados iniciales, dominio y tolerancias congelados. No cambiar tolerancia, suavizar curvas ni aumentar límites para forzar aceptación. Para T09 2T, la no periodicidad intermedia sigue abierta; no puede afirmarse convergencia espacial o validación de ese resultado.
