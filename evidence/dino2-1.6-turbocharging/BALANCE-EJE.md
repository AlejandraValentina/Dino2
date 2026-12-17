# Balance energético del eje turbo

El modelo implementa el balance extensivo en energía:

```text
Erot = 1/2 J ω²
dErot/dt = Pt,eje − Pc,eje − Pcojinetes
Pcojinetes = τcojinetes ω
```

`TurboShaftModel.Balance` registra por separado potencia entregada desde turbina, potencia tomada por compresor y pérdidas declaradas de cojinetes. `Advance` actualiza la energía, impone `Erot ≥ 0` y recupera la velocidad mediante `ω = sqrt(2Erot/J)`. No divide por rpm, por lo que puede arrancar desde reposo y no crea aceleraciones singulares. Al alcanzar el límite declarado, la velocidad se limita; una futura integración deberá reportar explícitamente la energía/potencia que ese límite no permite almacenar.

`FindEquilibrium` busca raíces del residuo de potencia en un intervalo permitido y retorna `Found=false` cuando no hay cruce. Es una solución unidimensional estacionaria de funciones de potencia ya evaluadas; todavía no itera la red gaseosa del motor conjuntamente, no certifica estabilidad dinámica y no reemplaza el estado de eje dentro del integrador del motor. Si el paso excede el régimen máximo, `Advance` lanza un diagnóstico con velocidad y límite en vez de recortar energía silenciosamente.

Las pruebas usan una potencia de turbina sintética constante y demanda lineal sintética para verificar raíz, residuo, conservación de energía y aceleración desde cero. No son datos de turbocompresor.
