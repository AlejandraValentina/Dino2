# Limitaciones y trabajo pendiente

Este corte no completa Dino2 2.3. La referencia de mezcla perfecta es un control coincidente con el caso base y no reduce el error de potencia. Los perfiles perfectos y Benson–Brandham se verifican como curvas, pero su acoplamiento de ciclo falla por agotamiento de la zona residual; por tanto todavía no hay una mejora nueva de barrido integrada y verificada frente a 2.2.

Quedan sin ejecutar: diagnóstico completo de X30 y Cartwright en esta base; campaña de motores 2T con mismas condiciones; curvas y CSV A/B; sensibilidad global; cambios en Desktop/Wizard/CSV/persistencia; comparación Pareto y revalidación 1x/2x/4x; regresión Release integral; build, portable y SHA-256. La validación experimental y aptitud comercial predictiva siguen sin demostrar.

Próximo bloqueo técnico concreto: formular y probar la transición de la zona bulk agotada al estado de mezcla, sin masa/energía fantasma ni singularidad del paso. Después repetir el balance completo y validar frente al banco analítico antes de usar los modelos en comparativas de potencia.

