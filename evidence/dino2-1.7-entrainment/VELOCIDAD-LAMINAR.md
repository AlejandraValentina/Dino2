# Velocidad laminar

La vía implementada de 4T usa `ConditionedBurn` con Metghalchi–Keck iso-octano. Su casco práctico declara T=350–700 K, p=1–50 atm, `phi=0.8–1.5`, residual=0–0.2 y solo permite residual no nulo para mezcla estequiométrica. Este casco es distinto del dominio algebraico del fit y debe acompañar cada evaluación.

La correlación Rhodes–Keck histórica de `EntrainmentBurn2T` tiene incompatibilidades de procedencia y de base de residual que requieren contrastar el artículo primario. No se amplía su dominio ni se convierte en la correlación activa. Un futuro estado fuera del casco debe reportarse como rechazado, sin clipping de p/T/phi.

Se conserva Metghalchi–Keck 1982 como predeterminada. Se agregó, como opción separada, el ajuste de tesis Metghalchi 1977 solo para iso-octano estequiométrico, T=298–750 K, p=0,4–40 atm absolutos y residual=0–0,20; los coeficientes, unidades, interpolación y fuente están en `CORRELACIONES-LAMINARES.md`. No se extiende el dominio de 1982. Los puntos que superan 750 K se rechazan explícitamente, incluidos los candidatos 2T ensayados.
