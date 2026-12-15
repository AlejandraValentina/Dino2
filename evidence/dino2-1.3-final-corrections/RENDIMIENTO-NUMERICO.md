# Rendimiento numérico

La malla previa en escape 12/24/48/96 dio 4.126/4.408/4.512/4.513 W y 1,46/1,69/4,03/12,26 s en su caso. En admisión 8/12/24/48 dio 4.407/4.408/4.410/4.411 W. Los tamaños de admisión, escape y runners se pueden elegir por separado. Los perfiles de resolución se justifican por comparación de potencia, balance, periodicidad y observables de presión de cada motor. [Campaña de malla](../dino2-1.3-priority-limitations/mesh.csv).

En escape avanzado el cierre del bypass itera las caras de cilindro. La divergencia, la cara del colector y la transferencia a pared de cada malla se calculan solo con los flujos aceptados. Se evita asignar un vector por rama en cada evaluación. La ruta Blair también se evalúa una vez por estado. Los tiempos de la campaña incluyen la simulación periódica y las condiciones de carga del equipo. La medición actual no permite atribuir un porcentaje de aceleración a cada cambio aislado.

Ya existen secciones EVO y reanudación con control de huella y rpm. El estado a un régimen próximo puede servir como semilla de investigación si se reevalúa la convergencia con la misma configuración. En esta ronda se conserva el contrato de reinicio por régimen y se evita promover una semilla al estado periódico de otro régimen.

A 15.000 rpm el caso original es `OutsideDomain` antes de integrar. La duración angular de 99° llevaba el final a 454,40° y la primera apertura a 450,68°. A 12.000 y 13.500 rpm hay resultados periódicos. Este diagnóstico pertenece a la geometría, el avance y la duración declarados de ese caso. [Campaña de alta velocidad](../dino2-1.3-priority-limitations/highspeed-periodicity.csv).
