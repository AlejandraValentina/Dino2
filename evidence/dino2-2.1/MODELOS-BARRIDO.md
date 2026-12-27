# Modelos de barrido en Dino2 2.1

## Inventario comprobado en el código

- Configuración nula conserva el modelo histórico de extracción.
- `Blair1990ScavengingProfile` selecciona perfiles SCRE, Yamaha 6 y Yamaha 14; los dos últimos/perfiles derivados publican incertidumbre y dominio. Los perfiles de familia son priors, no medición del motor actual.
- `CustomBlairProfile`/`TwoStrokeBlairProfile` permiten perfiles tabulados y reconstrucciones geométricas con procedencia.
- `Scavenging` activa el cierre conservativo de dos zonas jet/masa con transferencia de especies y energía y tiempo de mezcla finito.
- `BlairExtraction` puede emplear reparto por volumen o acceso de jet mediante alcance temporal con geometría especificada; varios caminos 1D aportan flujo de cara y jet por rama.

## Cambio de 2.1

No se duplicó otro motor de combustión ni una tabla de SEv. Se añadió `TwoStrokeParetoDesign` para ordenar de forma conjunta potencia/torque, eficiencia de atrapamiento/barrido y pérdida fresca con las mismas curvas físicas de `TwoStrokeStudy`. Se resuelve cada geometría una sola vez. El frente solo contiene casos completos y puntuaciones finitas; una pérdida de fresca se minimiza, los demás objetivos se maximizan. La línea base es candidato 0 y no se modifica.

## Conservación y limitación

El código conserva inventarios zonales como subconjuntos del estado extensivo de cilindro y distribuye el cierre de energía por entalpía, calor y trabajo de volumen. Los cierres existentes se ejercitan por contratos físicos, no se cambiaron tolerancias. El nuevo optimizador no cambia el balance ni hace ajuste físico. Se limita al máximo actual de 96 variantes y dos ejes de grilla (`TwoStrokeStudy`); no hace búsqueda adaptativa, checkpoint ni perturbación robusta automática. Una puntuación mejor indica únicamente una mejora predicha por ese modelo.
