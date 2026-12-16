# Dictamen de Dino2 1.4

La red física 4T ejecuta estados de ductos sucesivos, uniones, plenums, colectores y fronteras en el integrador de los cilindros. Se verificaron conservación, flujo inverso e invariancia al permutar la topología en un escape L4 4‑2‑1. Los dispositivos de sobrealimentación permanecen como extensiones con contratos de estados y flujos documentados. Véase [VALIDACION-TOPOLOGIAS.md](VALIDACION-TOPOLOGIAS.md).

El cárter común 2T mostró flujos opuestos simultáneos, reinicio reproducible y funcionamiento periódico con geometrías desiguales, escape auxiliar y boost. El barrido conserva la clasificación no convergida a 60° y 180°. El caso a 150° alcanzó periodicidad con potencia al eje negativa. Véase [CARTER-COMPARTIDO-FINAL.md](CARTER-COMPARTIDO-FINAL.md).

Desktop creó, simuló, guardó y reabrió V12, W12, W12 split-pin, V16 y W16. La red física tiene editor guiado y formato de persistencia versión 3. La versión 2 conserva el contrato de proyectos agrupados. Las vistas incluyen barridos, curvas termodinámicas y de red e inercia mecánica. Véase [DESKTOP-FINAL.md](DESKTOP-FINAL.md).

La comparación de rendimiento conserva ciclos, pasos y trabajo de la representación agrupada al expandir una topología equivalente. La matriz documenta los límites de los ensayos y de la geometría genérica W12. La capacidad de predicción absoluta sigue sin validación experimental.

La regresión integral aprobó todas las etapas Release en 1265,24 s, incluidas la red física, el cárter compartido y Desktop generalizado. Las duraciones se registran en [REGRESION.md](REGRESION.md).

**Dino2 1.4 queda aprobado para distribución en el alcance documentado.** El ZIP autocontenido se compiló desde `f44eda2418aa6de43005e572203a1555fbb7c14d` con árbol limpio. Pasaron el SHA-256 externo, el manifiesto de 516 archivos, `RELEASE.json` y la ejecución con el runtime incluido fuera del repositorio. La sesión creó V12 y W12, simuló el W12 a 4000 RPM, abrió la gráfica de potencia y guardó y recuperó los resultados. Véase [portable-verification.log](runs/portable-verification.log).
