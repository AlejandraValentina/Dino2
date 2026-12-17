# Limitaciones científicas y dominio de uso

## Qué representa la versión 1.5

- En 4T generalizado, el compresor, cooler y bypass son enlaces de la red física gaseosa.
  El caudal y la presión se acoplan con volúmenes, conductos y demanda de los cilindros;
  se resuelven en las etapas de la integración del ciclo. Masa, especies/trazador y energía
  viajan con el mismo flujo firmado y libros contables por enlace.
- En 2T y 4T monocilíndrico, el compresor se acopla a la demanda promediada del ciclo. El
  solucionador del motor mantiene su balance transitorio/cíclico, pero no se resuelven las
  pulsaciones instantáneas del compresor ni el rizado del eje.
- La potencia de eje es la potencia al gas dividida por el rendimiento mecánico. El cálculo
  agregado la resta una sola vez; la energía de trabajo al gas permanece en el balance.
- Enfriador por efectividad prescrita o ε-NTU estacionario: no es un modelo térmico
  transitorio del núcleo ni del refrigerante.
- Roots y tornillo usan modelos lumped genéricos con fugas equivalentes Cd·A. No hay datos
  de geometría interna de fabricante y sus parámetros requieren caracterización del usuario.

## Mapas centrífugos y valores fuera de dominio

- El importador exige procedencia, convención y condiciones de referencia. Los mapas de
  aceptación y Desktop se generan analíticamente y se etiquetan `Synthetic`; no son datos
  de fabricante ni experimentales.
- La interpolación se limita al rango de caudal/velocidad de las líneas. Surge, choke,
  sobrevelocidad y fuera de mapa se reportan; no se usa extrapolación para fabricar una
  línea estable.
- El integrador puede conservar una evaluación de borde como estado numérico para poder
  cerrar y diagnosticar una red. Si el ciclo contiene un componente fuera de dominio, el
  resultado global queda `OutsideDomain` y el texto dice que no es un punto físico
  aceptado. En 2T/4T de acoplamiento medio, un cierre que no alcanza el criterio también se
  clasifica `NonConverged`/falla; `Simulate` no entrega ese punto como éxito.
- Surge no es un modelo de oscilación o inestabilidad de stall: es una bandera de dominio.
  Choke tampoco modela el detalle local tridimensional del Mach de garganta.

## 2T y barrido

El acoplamiento solo cambia presión/temperatura media de admisión y contabiliza el trabajo
de eje. No introduce un multiplicador a la eficiencia de barrido ni cambia la formulación
de extracción de fresca. Las eficiencias resultantes pueden subir o bajar según el balance
de gases; la masa entregada no se confunde con masa atrapada. No se incluye un compresor en
el cárter ni pulsaciones sincronizadas con transfers en Dino2 1.5.

## Validación

La suite comprueba balances, identidades de potencia, periodicidad, sensibilidad entre
arquitecturas y dominio matemático. No hay campaña experimental de Roots, tornillo o
centrífugo contra datos de banco, ni mapas comerciales digitalizados en el release. Por
tanto, se informa verificación numérica y consistencia interna; no se afirma validación
predictiva frente a motores sobrealimentados reales.
