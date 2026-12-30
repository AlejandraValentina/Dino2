# Primer motor 2T

1. En Desktop, abra Wizard y elija monocilíndrico 2T. Use una plantilla de ejemplo o escriba medidas con unidades declaradas.
2. Revise carrera, diámetro, biela y compresión; complete la distribución y admisión. Identifique qué datos son medidos y cuáles estimados.
3. Abra el motor 2T y revise lumbreras y fronteras. Para empezar use un ejemplo incluido, por ejemplo `examples/2t-125cc.json`.
4. Ejecute un régimen primero y espere estado periódico/convergido. Luego añada barrido, sin ocultar puntos inválidos.
5. Revise curva de presión, caudales, masa fresca/residual, trabajo y balances. Elija un modelo de barrido dentro del dominio declarado.
6. Guarde una copia/versionado antes de optimizar. Revalide candidatos y aplique Variante B solo después de revisar deltas y restricciones.
7. Exporte CSV/curvas y vuelva a abrir el proyecto guardado para comprobar la persistencia.

Los resultados son simulaciones. No usar la potencia resultante como potencia real certificada sin banco independiente.
