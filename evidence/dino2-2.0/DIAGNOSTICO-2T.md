# Diagnóstico técnico del núcleo 2T

Base de desarrollo: `cb43be8750bd28a7d2b0058d683202f74e5a0251`; rama `feature/dino2-2.0-two-stroke-physics`.

## Inventario del modelo que ya existía

Dino2 1.9 ya acopla cilindro y cárter 0D con transporte 1D de admisión/escape y ramas de transfer; áreas portuarias y mapas de descarga; láminas cuasiestáticas y dinámicas; dinámica por especies, marcadores frescos y balances de energía; opciones de barrido por mezcla/zona y perfiles Blair; combustión Wiebe, turbulencia reducida, oxidación parcial y entrainment de investigación; y medidas de trabajo indicado, bombeo, fricción, masa atrapada, residual, periodicidad y cierre de balance. No se duplicaron estas piezas.

Las campañas y bancos existentes relevantes están en `evidence/2t-physical-domain-discharge-development`, `evidence/2t-predictive-solver-development`, `evidence/2t-cfd-verification-characterization`, `evidence/x30-friction-scavenging` y `evidence/2t-advanced-predictive-research`. Sus resultados se conservan como evidencia previa y no se convierten en validación nueva de 2.0.

## Hallazgo corregido

La duración de combustión configurable se traducía a un evento estático `SOC + duración nominal`. Los modelos que recalculan duración al SOC cambiaban `duration`, pero el paso no quedaba obligado a terminar en el extremo real. Esto permitía que un paso atravesara el final de combustión cuando la duración calculada difería del nominal. Ahora el paso queda limitado por el extremo calculado. La prueba focalizada refina el paso temporal y verifica potencia, fase de combustión, masa y energía.

## Cambio físico investigado

El Wiebe histórico de 1.9 mantiene duración y exponente prescritos. Se agregó una alternativa empírica de combustión 2T que responde al estado calculado de densidad y residuo. Es una extensión circunscrita al dominio publicado, no un modelo universal ni una afirmación de validación experimental.

## Matriz de cobertura de esta rama

| Área | Verificado en este bloque | Pendiente |
|---|---|---|
| Duración/forma Wiebe | Fórmula Eq. 14, tendencias, singularidad y selección | Dominio completo de los ensayos de origen |
| Ciclo 2T | Caso sintético periódico con balances cerrados | Barrido multirrégimen y holdout experimental |
| Paso temporal | 0,5° vs 0,25° en un punto | Refinamiento espacial y otros estados |
| Masa/energía | Cierre de ciclo en el caso ejecutado | Campaña por subsistema y motores X30 |
| 4T | Build del core compartido se verifica al compilar | Suite/regresión 4T y Desktop completa |
| Portable | No ejecutado todavía | Publicación local x64, hash e inicio |
