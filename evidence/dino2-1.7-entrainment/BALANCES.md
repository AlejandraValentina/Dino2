# Balances y conservaciones

`EntrainmentMassState` conserva límites extensivos `0 <= Mb <= Me <= Mavailable`. No convierte instantáneamente lo incorporado en quemado y admite masa remanente. Su prueba de masa se compara con la solución analítica del ODE, independiente del código de producción.

No existe aún balance del cilindro para las dos zonas. El incremento de masa quemada no está conectado a especies ni energía, y la expansión de gases quemados no está conectada al volumen de zona no quemada. Transferencia térmica por Hohenberg u otra correlación permanece en los anfitriones existentes sin distribución zonal. La conservación del componente de masa no debe confundirse con aceptación de conservación de masa/especies/energía del motor.
