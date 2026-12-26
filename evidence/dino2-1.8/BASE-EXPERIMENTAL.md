# Base experimental, trazabilidad y partición de uso

| ID | Ciclo/observable | Fuente local | Procedencia/uncertainty | Uso permitido en este informe | Estado |
|---|---|---|---|---|---|
| TCC-III presión | 4T, 1440 muestras absolutas cada 0,5 CAD | `../experimental-validation-13/tcc-iii/chamberPressure.txt` | Repositorio OpenFOAM referenciado por `tcc-iii/fuente.md`; la sesión no se identifica inequívocamente con una fila de la tabla A2; incertidumbre/covarianza de la traza digital no provista. | Contraste retrospectivo y análisis de fase. No se usa para calibrar. | Diagnóstico reproducido, evidencia experimental no independiente y procedencia incompleta. |
| TCC-III ensayos agregados | 4T, condiciones y tabla A2 | tesis y notas en `../experimental-validation-13/tcc-iii/fuente.md` | Geometría 92 × 86 mm, biela 231 mm, CR 10; medidas de tabla no están emparejadas a la traza anterior. | Control de plausibilidad de sesión. | No mezclar sus 3,50 g/s con la curva como si fueran simultáneos. |
| X30 Senior | 2T, potencia en función de rpm, 19 puntos | `../experimental-validation-13/x30-comparacion.csv` | Digitalización de Fig. 10 del artículo X30; incertidumbre punto a punto no disponible. | Reproducir la comparación y diagnosticar forma. Ya fue usada en el desarrollo precedente. | No es conjunto de prueba independiente. |
| X30 Junior | 2T, potencia en función de rpm, 19 puntos de figura | mismo CSV | Restrictor y parámetro de residual del caso cambian de clase; cuatro puntos de régimen están fuera del dominio modelado. | Solo comparar 15 puntos válidos; reportar aparte los cuatro excluidos. | No extrapolar el modelo. |
| Greeves Mk I/II/III | 2T, 41 puntos de prestaciones | `../experimental-validation-13/greeves/prestaciones.csv` y `greeves/fuente.md` | Tesis de Cahoon, 13+14+14 puntos y tres variantes; origen no aporta covarianza de incertidumbre de potencia. | Contrastar sensibilidad entre variantes, no como X30. | La presión temporal existe en la tesis, pero no está digitalizada en el conjunto. Topología no equivalente. |
| Bosch Engine Datasets | Datos 4T tabulados/series a 10 Hz | Enlace de `REFERENCIAS.md` | Repositorio público CC-BY-SA-4.0; columnas estandarizadas y sin curva de presión angular descrita. | Referencia para salidas de operación/emisiones, no para solver de ciclo. | No apto para validación angular. |

## Partición de datos

No se declara ninguna partición “train/test” ficticia sobre las curvas ya usadas. TCC y X30 se mantienen como diagnósticos heredados. Greeves Mk I puede considerarse candidato futuro de ajuste solo después de reconstruir su topología/condiciones; Mk II y Mk III deben quedar congelados como variaciones de contraste, pero no son holdout limpio porque cambian simultáneamente cámara, lumbreras, entrada y escape. Sin adquisición adicional o sesiones identificadas, no existe un holdout experimental independiente utilizable para este checkout.

## Contrato para incorporar un banco futuro

Cada fila debe conservar fuente/autor/versión, motor y número de serie, combustible, temperatura y presión ambientales, régimen y carga, geometría/eventos/alzada, configuración efectiva del hardware, resolución, fase del encoder, calibración de sensores, método de corrección, incertidumbre por canal y covarianza. Se guardarán los datos originales sin modificar, hash SHA-256, licencia/permiso y script de digitalización. No se rellenan campos ausentes con valores nominales sin marcar como estimación.
