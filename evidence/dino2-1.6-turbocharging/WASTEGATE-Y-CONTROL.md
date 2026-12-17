# Wastegate y control de apertura

La red 4T admite un componente `Wastegate` en paralelo a la turbina: ambos conectan el colector de escape mixto con la frontera de salida. El caudal de cada rama se calcula por separado con la ley compresible de orificio de `BypassValveModel`; la rama derivada lleva la entalpía del gas donante y conserva el signo del flujo. No se fija la presión del colector.

La apertura puede ser fija, tabulada por régimen o proporcional a la presión instantánea alta del colector mediante `base + ganancia · (presión − objetivo)`, acotada a `[0,1]`. El parámetro de presión es una ley de apertura; no es una imposición de presión ni un controlador PID. La presión real y la división del caudal emergen de turbina, wastegate, volumen del colector y frontera.

El contrato de `TurbocompressorNetworkBuilder.ApplySingleTurbo` permite añadir una wastegate al grafo de turbo simple. Las pruebas verifican caudal positivo cuando abre, caudal nulo por debajo del umbral proporcional y la presencia de la rama paralela en la red validada. El caso L4 sintético con wastegate e intercooler converge dentro de los dominios declarados y conserva masa/energía. No se verificaron control transitorio, estabilidad de regulación ni seguimiento de presión objetivo.
