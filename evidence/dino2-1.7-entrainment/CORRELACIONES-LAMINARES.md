# Correlaciones laminares

## Metghalchi–Keck 1982 (predeterminada y sin extensión)

Se conserva `ConditionedBurn.LaminarSpeed` y su casco práctico declarado: iso-octano, `T=350–700 K`, `p=1–50 atm`, `phi=0,8–1,5`, residuo 0–0,2 solo con mezcla estequiométrica. La ecuación y coeficientes siguen siendo los del ajuste 1982. No se recortan estados ni se extrapola silenciosamente.

## Metghalchi 1977, tesis MIT (opción experimental separada)

Se añadió `Metghalchi1977ThesisIsooctaneStoichiometric`, solo para iso-octano estequiométrico. La forma es `S_u=S_u0 (T/298 K)^α (p/1 atm)^β`, con `S_u` en m/s y presión absoluta. Para fracción de residuo 0, 0,10 y 0,20, la tesis reporta respectivamente `(S_u0, α, β)=(0,2700; 2,26; −0,18)`, `(0,2371; 1,99; −0,23)` y `(0,1850; 2,39; −0,37)`. Se interpola linealmente entre esos tres ajustes medidos; la interpolación es una elección explícita del software, no una cuarta tabla experimental.

El dominio implementado es `298–750 K`, `0,4–40 atm`, `phi=1` y residuo `0–0,2`. El 1977 thesis informa que 58%, 71% y 93% de los puntos de cada ajuste residual caen dentro de ±5% del fit. Observó autoignición en algunas trayectorias de iso-octano; el rectángulo es el dominio experimental agregado y no garantiza que toda combinación sea químicamente estable. Las pruebas independientes comprueban los tres valores de referencia y que se rechacen `T>750 K` y `phi≠1`.

La opción 1977 no se activa por migración y el modelo 1982 no amplía su propio dominio. Los casos 2T y 4T con cierre más rápido que pasan de 750 K se rechazan explícitamente. Fuente primaria: [tesis de Metghalchi, tablas 7 y 9](https://james-keck-memorial-collection.unibs.it/ThesisAdvisor/Thesis-Metghalchi-1977.pdf); comparación del ajuste final [Metghalchi–Keck 1982](https://james-keck-memorial-collection.unibs.it/JCKeck-papers/MetghalchiKeck-CombustionFlame-48-191-1982.pdf).

No se habilita gasolina comercial, mezcla rica, presión sobre el rango, ni una corrección residual arbitraria. La alternativa es iso-octano estequiométrico solamente.
