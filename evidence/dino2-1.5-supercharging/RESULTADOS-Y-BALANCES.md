# Resultados y balances — Dino2 1.5

Todos los valores siguientes son salidas de los modelos numéricos en casos sintéticos o
plantillas de ingeniería. No se compararon con una prueba de motor sobrealimentado medida.

## 4T multicilíndrico, 4000 RPM

| Arquitectura | Presión media plenum | Temperatura media | Potencia absorbida | Potencia al freno | Estado del dominio |
|---|---:|---:|---:|---:|---|
| L4 atmosférico | ambiente | — | 0 kW | 30.698 kW | Convergido |
| L4 Roots común | 251.3 kPa | 467.9 K | 13.807 kW | 73.108 kW | Inside |
| L4 Roots + intercooler | 207.2 kPa | 343.4 K | 9.296 kW | 79.313 kW | Inside |
| L4 tornillo + intercooler + bypass | 226.2 kPa | 341.1 K | 8.942 kW | 90.201 kW | Inside |
| L4 centrífugo + intercooler | 186.7 kPa | 341.9 K | 7.588 kW | 70.583 kW | Inside |
| V8 Roots común | 267.5 kPa | 478.2 K | 30.559 kW | 145.328 kW | Inside |
| V8 Roots por bancada | 251.3 kPa | 467.9 K | 27.613 kW | 146.216 kW | Inside |
| W12 Roots por fila | 157.5 kPa | 386.9 K | 11.298 kW | 163.294 kW | Inside |
| W16 Roots por bancada | 110.9 kPa | 345.6 K | 1.981 kW | 155.237 kW | Inside |

La identidad comprobada en el agregado multicilíndrico es
`P_freno = (W_neto − W_fricción − W_compresor)·RPM/120`. Los tests comparan el trabajo
almacenado en los enlaces con el agregado y rechazan balances de conservación fuera de las
tolerancias numéricas.

En los casos L4/V8/W12/W16 válidos, residuos absolutos de masa por ciclo quedaron entre
aprox. `1e-17` y `3e-17 kg`; los residuos de energía total/interfaz quedaron entre aprox.
`1e-11` y `2e-11 J`. Las métricas de periodicidad se verificaron aparte de esos balances.
El trabajo de eje se resta una sola vez; pérdidas mecánicas no se inyectan al gas.

El punto centrífugo de prueba fuera de dominio se guardó para diagnóstico, pero no conserva
un estado `Converged`: se clasifica `OutsideDomain`. El valor de freno asociado es solo un
diagnóstico del mejor estado periódico interno, no un resultado físico aceptado.

## 2T monocilíndrico, 6000 RPM

| Caso | p salida | T salida | Flujo medio | Potencia compresor | Potencia eje motor | Masa atrapada fresca | η atrapamiento | Estado |
|---|---:|---:|---:|---:|---:|---:|---:|---|
| Atmosférico | — | — | — | 0 | 1.629 kW | 33.17 mg/ciclo | 0.545 | Periódico |
| Roots + intercooler | 152.3 kPa | 319.8 K | 12.84 g/s | 0.661 kW | 4.833 kW | 73.62 mg/ciclo | 0.458 | Inside, medio convergido |
| Centrífugo sintético | 161.2 kPa | 389.8 K | 12.68 g/s | 0.966 kW | 4.101 kW | 71.35 mg/ciclo | — | Inside, medio convergido |

Roots+intercooler produjo residuos de masa `−6.4e−20 kg` y energía `−8.4e−13 J`; el
centrífugo conserva ese mismo balance interno porque el ciclo 2T no se corrige para
“mejorar” el barrido. En Roots, masa fresca atrapada y eficiencia de atrapamiento no se
mueven juntas: la primera crece y la segunda baja. El simulador reutiliza su mecanismo de
transferencia/extracción existente y solo cambia la condición media de admisión y resta el
trabajo del compresor.

## Red 2T multicilíndrica

El caso de admisión común Roots convergió con `p=160.9 kPa`, `ṁ=39.92 g/s`, potencia del
compresor `2.349 kW`, potencia de eje `6.659 kW` frente a `3.795 kW` atmosféricos, y residuos
de interfaz `1.84e−18 kg` y `4.21e−13 J`. El cierre corresponde al acoplamiento en media del
ciclo, no a ondas instantáneas en la boca del compresor.
