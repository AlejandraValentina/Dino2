# Rendimiento reproducible

Mediciones de Release en el mismo host Windows x64 el 2026-12-30. Las cifras son ejecuciones de prueba/benchmark, no afirmaciones de rendimiento comercial. Se conservaron sin cambiar tolerancias, presupuesto ni pasos para acelerar la suite.

| Medición | 2.6 | Candidato 3.0 | Diferencia | Alcance |
|---|---:|---:|---:|---|
| `Dino2.Tests` integral | 2159.23 s | 2170.51 s primera corrida; 2221.99 s Stage16 | +0.52%; +2.90% | Suite Core; ambas corridas 3.0 cubrieron 131 grupos. Las dos corridas 3.0 difieren 2.37%. |
| Aceptación Desktop turbo | 136.00 s | 138.94 s | +2.16% | Interacción/solver/exportación y capturas; no es tiempo puro del solver. |
| Barrido 4T 11 RPM | 556.1 ms mediana | 555.3381 ms mediana | −0.14% | Mismo benchmark; candidato 1,307,988 evaluaciones RHS, 13.73 MB asignados. Tres mediciones internas `[579.9957,555.3381,544.0317]` ms. |
| Calibración focal marginal | 34:24 | Stage16 actual en ejecución | — | La referencia incluye 3 evaluaciones; no comparar hasta que Stage16 complete el mismo caso/presupuesto. |

La primera corrida 3.0 de Core difiere 0.52% de la referencia histórica y la segunda 2.90%; su dispersión interna de 2.37% impide atribuir el cambio a producto o ambiente. Desktop turbo cambió 2.16% y el benchmark 4T quedó a menos de 1 ms. Son duraciones registradas sin repeticiones independientes/controladas del proceso completo: no se interpreta una diferencia pequeña como mejora ni se oculta la segunda medición. La salida íntegra de Stage16 está en `STAGE16.stdout.log`; la regresión inicial en `REGRESION.stdout.log`; 2.6 en `../dino2-2.6/RENDIMIENTO.md`.

El benchmark de 4T usó host runtime .NET 10.0.15 y 12 procesadores lógicos. La distribución portable usa su runtime incluido .NET 10.0.16. No hay medición comparable completa de working set, carga de CPU, escalado de workers o curva 2T por el mismo JSON; no se extrapolan cifras.
