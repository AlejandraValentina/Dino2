# Limitaciones científicas y de producto

- La correlación Galindo 2011 es empírica. Sus datos abarcan dos motores pequeños SI 2T y sus ecuaciones requieren densidad, pistón medio, avance y residuo en las unidades publicadas. Usarla fuera de esa familia no está validado.
- La ecuación global diverge para `x_r >= 1/2,06`. Dino2 reporta ese punto fuera de dominio y no reduce artificialmente el residuo.
- La fracción residual de Dino2 sigue su contabilidad de masa y marcador del ciclo. Su interpretación experimental depende de medir o validar composición residual; la conservación matemática no demuestra que esa estimación sea correcta.
- El exponente obtenido puede ser menor que 1. El integrador y la curva derivada se probaron en el caso documentado, pero falta barrer combinaciones extremas de `m`, presión, chispa y residuo.
- La combustión conserva la química simplificada existente. No incorpora propagación espacial de llama, inestabilidad cíclica ni emisiones detalladas.
- El caso de ciclo descrito es sintético. No se pueden inferir ganancias de potencia real ni precisión X30.
- El diagnóstico aquí se concentra en combustión 2T y tratamiento de sus eventos. No reemplaza las verificaciones completas de barrido CFD, túnel de flujo, transferencia térmica o mapas de descarga.
- No está ejecutada aún la suite completa Desktop/CLI, la verificación 4T completa ni la publicación/arranque del portable 2.0.0.
