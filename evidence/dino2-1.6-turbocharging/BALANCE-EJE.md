# Balance energético del eje turbo

El modelo implementa el balance extensivo en energía:

```text
Erot = 1/2 J ω²
dErot/dt = Pt,eje − Pc,eje − Pcojinetes
Pcojinetes = τcojinetes ω
```

`TurboShaftModel.Balance` registra por separado potencia entregada desde turbina, potencia tomada por compresor y pérdidas declaradas de cojinetes. `Advance` actualiza la energía, impone `Erot ≥ 0` y recupera la velocidad mediante `ω = sqrt(2Erot/J)`. No divide por rpm, por lo que puede arrancar desde reposo y no crea aceleraciones singulares. Al exceder el régimen máximo, genera un diagnóstico explícito.

`FindEquilibrium` busca raíces del residuo de potencia en un intervalo permitido y retorna `Found=false` cuando no hay cruce. Es una solución unidimensional estacionaria de funciones de potencia ya evaluadas; no certifica estabilidad dinámica.

En la ruta multicilíndrica 4T, cada eje se incorpora ahora como energía almacenada dentro del estado periódico del integrador. La velocidad se deriva de la energía en cada evaluación. Los libros de componente separan potencia extraída del gas, potencia de eje, pérdida mecánica y trabajo del compresor; el balance global incluye el trabajo de cojinetes inferido del balance del eje. Los límites de velocidad restringen el paso y devuelven `OutsideDomain` cuando se alcanzan. El compresor existente de 1.5 recibe el régimen del eje común.

La prueba `--turbo-network` converge el estado conjunto L4 y verifica conservación energética global (residuo `3.84e-11 J` en la ejecución registrada). El caso sintético queda `OutsideDomain` tanto por la relación del modelo Roots como por expansión de turbina; por ello prueba acoplamiento, periodicidad, balances y rechazo explícito, pero no es evidencia de un punto operativo aceptado ni de equilibrio turbo válido.

Las pruebas analíticas usan una potencia de turbina sintética constante y demanda lineal sintética. La prueba acoplada utiliza geometría genérica sintética, no datos de turbocompresor.
