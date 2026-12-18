# Validación 4T

Hay una primera simulación periódica mono 4T con dos zonas acopladas en `ReactiveSimulator`: 1500 RPM, configuración reproducible y trazas en [CONFIG-4T-1500RPM.json](CONFIG-4T-1500RPM.json) y [VALIDACION-4T-1500RPM.csv](VALIDACION-4T-1500RPM.csv). Método, límites, balances y refinamientos están en [ADAPTADOR-4T.md](ADAPTADOR-4T.md) y [REFINAMIENTO-4T.json](REFINAMIENTO-4T.json).

El caso mantiene el mismo inventario reactivo desde SOC hasta EVO y la periodicidad del anfitrión convergió en siete ciclos. El residuo energético del ciclo fue `6.35e-8 J`; el residual de especies fue menor que `2e-9 kg`. Se observaron rechazos adaptativos y la combustión siguió avanzando tras el primer contacto con culata. La combustión no alcanzó el 50 % del combustible disponible antes del EVO artificialmente temprano de 450°; CA50 y CA90 quedan no disponibles. Esto acepta el acoplamiento numérico y clasifica este punto como combustión incompleta, no como aceptación experimental.

El barrido corrido a paso de 0,5° y el de geometría a 64 intervalos cambian trabajo indicado en 0,000032 % y 0,00265 %, respectivamente. Los costes/ciclos se registran en `ADAPTADOR-4T.md`. El camino es opt-in; Wiebe sigue predeterminada y Desktop no ofrece el selector.
