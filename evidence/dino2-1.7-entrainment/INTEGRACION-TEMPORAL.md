# Integración temporal

`TwoZoneThermodynamics.AdvanceRk4` implementa un paso explícito RK4 y actualiza el volumen impuesto en cada etapa. El llamador conserva el estado original si una etapa viola positividad o los límites extensivos, y debe reducir el paso; aún no existe un controlador adaptativo ni un objeto de paso aceptado/rechazado/checkpoint del entrainment.

Las pruebas comparan pasos de 2e-5, 1e-5 y 5e-6 s para un estado reactivo fijo y verifican que el resultado fino se acerca al más fino. La compresión adiabática usa 100 pasos y concuerda con la integral independiente de presión por cambio de volumen; también se verifica energía durante expansión con reacción. Estos son resultados del banco, no convergencia temporal de motor.

No hay rollback transaccional integrado en `ReactiveSimulator` ni en el ciclo 2T. Su RK por ángulo y sus sistemas acoplados tienen estado y eventos propios. Checkpoint, periodicidad, subpasos y reproducibilidad del nuevo estado deben implementarse en cada adaptador antes de aceptación.
# Integración temporal de entrainment

En 4T el integrador conserva el estado global y usa un `TwoZoneState` inmutable como candidato transaccional entre SOC y EVO. El RK4 zonal consulta forcing dependiente de tiempo y estado en cada una de sus cuatro etapas; el host compara paso completo con dos medios pasos. La aceptación requiere tolerancia sobre presión, especies U/B, energías zonales, Me y Mb. Estados no positivos o inválidos rechazan y reducen el paso. Solo después de aceptar se sincronizan especies/energía globales y se suman trabajo/calor; pasos rechazados no dejan libros laterales.

Los eventos SOC y EVO dividen exactamente la integración. En SOC se transfiere kernel conservativamente. En EVO la composición global vuelve a ser la suma de especies y energía NASA de ambas zonas; la resolución de una temperatura global representa mezcla instantánea y no recibe calor compensatorio. Los resultados de refinamiento temporal y geométrico se encuentran en `REFINAMIENTO-4T.json`.

En 2T el mismo paso zonal se integra dentro de `TwoStrokeIntegration`; el host mantiene sus inventarios de species NASA y Uc. La comparación adaptativa usa un control relativo explícito en `TwoStrokeTwoZoneEntrainment`. La integración se habilita solo en la fase cerrada SOC–EVO y rechaza el paso si los flujos medidos de transfer/escape no son nulos. Al EVO se deja de evolucionar el subestado zonal antes del próximo paso con intercambio.
