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

La prueba `--turbo-network` converge el estado conjunto L4 dentro de los dominios declarados: 4000 rpm, Roots, turbina genérica, wastegate e intercooler. La ejecución registrada termina a 51527.7 rpm; el cambio de energía de eje es 0.02387 J/ciclo, equivalente a residuo medio de 0.796 W. El error periódico conjunto es `9.10e-6` y el residuo energético global `-5.34e-12 J`. El equilibrio es numérico dentro de las tolerancias declaradas; el caso usa áreas/eficiencias sintéticas y no valida un turbo comercial ni estabilidad dinámica.

Las pruebas analíticas usan una potencia de turbina sintética constante y demanda lineal sintética. La prueba acoplada utiliza geometría genérica sintética, no datos de turbocompresor.

La continuación añade un L4 centrífugo con mapas sintéticos y cinco arquitecturas por grupo. El máximo residuo medio del L4 centrífugo es `0,987 W` en tres puntos. También se verifican la respuesta con condiciones de motor prescritas, el refinamiento y el reinicio del estado aislado. Los resultados distinguen esa dinámica de la estabilidad del motor completo. [VALIDACION-MOTORES.md](VALIDACION-MOTORES.md) · [DINAMICA-EJE.md](DINAMICA-EJE.md)
