# X30 Senior: auditoría de la brecha de potencia

Fecha: 2026-12-08. Estado: **investigación parcial; X30 `NOT VALIDATED`**.

## Alcance y regla contra fuga de datos

La curva de banco es la Senior digitalizada de la figura 10 del artículo de Ortenzi y Bossaglia (19 puntos, 6.500–15.500 rpm, paso 500 rpm), ya conservada en [`../x30-comparacion.csv`](../x30-comparacion.csv). Esa misma curva motivó la selección de estas hipótesis y, por tanto, la comparación que sigue es diagnóstica: no constituye validación independiente ni permite estimar capacidad predictiva fuera de muestra. No se optimizaron parámetros con esta barrida. Se conservan intactos los resultados/configuraciones previos.

El artículo informa un modelo 1D de alto rendimiento con flujo compresible en ductos y barrido explícito calibrado con datos empíricos; su buen ajuste publicado no vuelve independiente la curva compartida. También describe la variante Junior como una restricción de escape de 22,7 mm frente al escape Senior de 39 mm. [Artículo y métodos](https://doi.org/10.3390/en16134947).

## Contraste de hipótesis

| Caso | RMSE potencia (kW) | Sesgo sim−banco (kW) | Pico simulado | Todos los puntos periódicos |
|---|---:|---:|---:|---|
| Referencia Dino2 ya archivada | 7,062 | −6,505 | 11.000 rpm; 12,748 kW | — |
| Transferencias 1D independientes | 4,580 | −3,782 | 12.500 rpm; 20,724 kW | Sí, 19/19 |
| Transferencias 1D + modelo de mezcla jet, acceso al escape 0 | 3,906 | −1,304 | 13.500 rpm; 27,228 kW | Sí, 19/19 |
| Banco | — | — | 11.500 rpm; 21,345 kW | — |

Los indicadores se calculan con `analizar.py`; entradas crudas por caso y métricas calculadas están junto a este informe. La potencia del solver está en W y se convierte a kW. El sesgo es la media de (simulación − banco). Las métricas solo incluyen los 19 regímenes Senior comunes. El CSV de banco redondea potencias a 0,001 kW; no proporciona incertidumbre de lectura por punto.

El intercambio de gases es un mecanismo de alta sensibilidad: introducir tres ramas 1D de transferencia cambia la masa fresca atrapada y eleva potencia; añadir el tratamiento de mezcla por zonas vuelve a cambiar ambas. Sin embargo, la curva jet sobrepredice 8.500–11.500 rpm y 13.000–14.500 rpm, con errores de signo y forma. El caso de transferencia 1D también conserva un pico desplazado. La mejora de RMSE agregada no describe adecuadamente esos errores locales.

| rpm | Banco kW | Transferencia 1D kW / masa fresca atrapada mg | Transferencia 1D + jet kW / masa fresca atrapada mg |
|---:|---:|---:|---:|
| 8.500 | 12,957 | 7,349 / 68,00 | 9,212 / 79,31 |
| 9.000 | 15,209 | 8,979 / 75,68 | 8,797 / 74,03 |
| 11.500 | 21,345 | 15,404 / 96,30 | 17,829 / 106,89 |
| 12.500 | 20,757 | 20,724 / 115,35 | 20,468 / 113,54 |
| 13.000 | 19,517 | 13,510 / 81,04 | 24,444 / 127,54 |
| 13.500 | 18,211 | 10,349 / 67,29 | 27,228 / 133,64 |
| 15.500 | 16,319 | 15,637 / 82,41 | 18,803 / 92,92 |

Las discontinuidades de masa/potencia entre regímenes son compatibles con una sensibilidad resonante del barrido, pero no identifican por sí mismas un error de geometría, condición de borde, mapa de descarga ni cierre de barrido. Los casos seleccionados difieren en más de un mecanismo con posibles interacciones. En particular, el escape real es un conjunto curvo y silenciador; la homologación describe cotas de la instalación, no una conversión inequívoca a ductos rectos equivalentes. El expediente PDF usado localmente es el formulario IAME 254/V (2020; SHA-256 en `fuentes.sha256`); dimensiones del dibujo no se deben asignar a segmentos simples sin reconstrucción de volumen y longitud acústica.

## Configuración, datos y reproducibilidad

- Los archivos `*-input.json` conservan las entradas efectivas de los dos barridos. Las tres ramas 1D usan longitudes 45/45/40 mm y fracciones de área 0,343/0,343/0,314; esas particiones son estimaciones, no mediciones trazables del motor concreto. Se conserva el sistema de cámara de expansión simplificado usado en la campaña.
- El modelo jet usa tiempo de mezcla de 0,4 ms y acceso de masa al escape 0,0. Es una hipótesis fenomenológica; estos valores no se han medido en X30.
- `*-raw.csv` preserva las tablas de resultados originales. `comparison.csv` reduce esas salidas a banco, potencia, masa atrapada, eficiencia de atrapamiento, periodicidad y ciclos. `metrics.json` contiene las métricas resumidas.
- Las trazas `*-trace-{rpm}.csv` son **presiones/estados simulados** en función del ángulo desde PMS; no hay aquí una curva experimental angular de presión X30 para compararlas.
- Reproducir desde la raíz del repositorio: `python evidence/experimental-validation-13/x30-root-cause/analizar.py`. Verifica que los estados sean periódicos en los 19 puntos, sin relajar el criterio guardado en la entrada. Hashes de las entradas, datos y documentos fuente en `fuentes.sha256`.

## Incertidumbre y veredicto causal

La incertidumbre instrumental y de digitalización por punto no está publicada en forma utilizable; se desconoce su covarianza. Tampoco hay mediciones X30 sincronizadas de presión angular, presión de escape pulsante, masa atrapada, fracción cortocircuitada, mapa Cd dinámico, geometría interna medida del escape completo ni pérdidas mecánicas medidas. La dispersión entre barridos aquí es **sensibilidad del modelo**, no incertidumbre experimental ni intervalo probabilístico.

**Hallazgo:** la brecha responde fuertemente al modelo de transferencias y mezcla, y está acoplada a la forma resonante del barrido de escape. **No identificado:** cuál de geometría efectiva, flujo pulsante, distribución, atrapamiento, condiciones de admisión o combustión causa cuantitativamente la brecha. **Corrección física:** ninguna está justificada por este contraste. **Veredicto:** `NOT VALIDATED`; no usar el RMSE más bajo como evidencia de validación. La siguiente prueba discriminante requiere una sesión independiente con geometría del escape medida, presión angular de cilindro y escape, y un indicador de atrapamiento/composición; congelar antes de abrirla las configuraciones y predicciones candidatas.
