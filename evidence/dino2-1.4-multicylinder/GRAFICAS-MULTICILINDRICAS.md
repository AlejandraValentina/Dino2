# Gráficas multicilíndricas

Las curvas usan el mismo control `ScientificPlot` que los documentos históricos. Los ejes tienen nombre y unidad. La rueda y el teclado permiten ampliar la gráfica. El menú contextual guarda PNG o CSV de la curva. **Exportar CSV** genera un ZIP con `performance.csv`, `cylinders.csv` y `network.csv` para todos los regímenes, cilindros y nodos, con valores numéricos en unidades SI salvo las unidades declaradas en las columnas.

| Vista | Señales |
|---|---|
| Rendimiento | Potencia y par al eje, BMEP y consumo específico del motor calculado con masa de combustible y potencia positiva. |
| Cámara | Presión angular, temperatura, presión–volumen, masa de cámara, caudal de admisión y escape y presión en puertos. |
| Red | Presión y temperatura por nodo. Caudal firmado en la celda central de cada conducto explícito. Presión de unión para el modelo histórico de grupos. |
| Mecánica | Fase de encendido, fuerza axial, resultante y momento de inercia, par indicado instantáneo y par de inercia. Armónicos 1, 2 y 4 del motor completo. |

Para curvas individuales, Motor completo presenta inicialmente el primer cilindro. La selección de fila o bancada permite comparar sus miembros. Fuerzas y momentos muestran el modelo cinemático de inercia y desequilibrio, sin asignar cargas de gas a la resultante mecánica. El par indicado se obtiene de las trazas termodinámicas. El modelo no expone una señal generalizada de fracción quemada. La masa de cámara se grafica en función del ángulo y la carga fresca al cierre de admisión se conserva en cada contribución. No se dibujan muestras faltantes como cero.
