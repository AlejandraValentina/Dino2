# Integración temporal

`TwoZoneThermodynamics.AdvanceRk4` implementa un paso explícito RK4 y actualiza el volumen impuesto en cada etapa. El llamador conserva el estado original si una etapa viola positividad o los límites extensivos, y debe reducir el paso; aún no existe un controlador adaptativo ni un objeto de paso aceptado/rechazado/checkpoint del entrainment.

Las pruebas comparan pasos de 2e-5, 1e-5 y 5e-6 s para un estado reactivo fijo y verifican que el resultado fino se acerca al más fino. La compresión adiabática usa 100 pasos y concuerda con la integral independiente de presión por cambio de volumen; también se verifica energía durante expansión con reacción. Estos son resultados del banco, no convergencia temporal de motor.

No hay rollback transaccional integrado en `ReactiveSimulator` ni en el ciclo 2T. Su RK por ángulo y sus sistemas acoplados tienen estado y eventos propios. Checkpoint, periodicidad, subpasos y reproducibilidad del nuevo estado deben implementarse en cada adaptador antes de aceptación.
