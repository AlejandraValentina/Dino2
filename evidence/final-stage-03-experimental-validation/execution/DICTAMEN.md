# Dictamen de etapa 3

**Capacidad comparativa condicionada. Predicción absoluta sin validación experimental en el conjunto evaluado.** La [tabla final](RESULTADOS-FINALES.csv) emite el dictamen por caso, régimen y observable. Se verificaron `FAILED` para la potencia puntual de Cartwright C, para la presión de expansión y escape en Cartwright C/D y para el régimen del máximo muestreado de X30 Senior y Junior. Esos excesos persisten en las bandas de lectura y escenarios de malla evaluados. Los demás observables quedan `NOT VALIDATED` por cobertura, dominio o propagación insuficiente. La magnitud nominal del máximo de potencia de X30 queda dentro de ±10 % en ambos casos, con fase y forma discrepantes.

| Uso | Dictamen de utilidad |
| --- | --- |
| Comparación de configuraciones | Útil como contraste condicionado a entradas y dominios comunes. Ejemplos: localizar el efecto del contrato de descarga C/D y estimar la dirección del efecto del restrictor X30 cerca de la meseta del banco. |
| Optimización paramétrica | Útil para explorar sensibilidades dentro de una configuración caracterizada. Los resultados muestran interacciones entre perfiles, descarga y fronteras, por lo que el óptimo depende de la caracterización del caso. |
| Predicción de tendencias | Parcial. Reproduce la dirección de algunos efectos en ventanas concretas. El régimen y la forma global de la curva X30 requieren evidencia adicional. |
| Estimación absoluta de potencia | NOT VALIDATED. Los errores de presión, el dominio Cda, el perfil genérico, la definición de TE y la fase de la curva limitan la interpretación de una coincidencia de potencia. |
| Diseño preliminar de motores nuevos | Útil para cribar alternativas y formular ensayos. Las cargas absolutas requieren perfil de cilindro, geometría de conductos, Cd direccional y combustión caracterizados. |

Los resultados de referencia y reservados mantienen las entradas congeladas y el alcance de contraste de cada caso. Se usaron cero rondas de correcciones. Las limitaciones no resueltas quedan registradas para Dino2 1.0. La etapa 4 queda pendiente de instrucción. [Informe](INFORME.md) · [Registro de calibración](CALIBRACIONES.md) · [Limitaciones](LIMITACIONES.md)
