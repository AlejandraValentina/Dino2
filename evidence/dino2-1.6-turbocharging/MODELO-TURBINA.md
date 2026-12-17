# Modelo de turbina — hito de componentes

Se añadió `GenericTurbineModel` como primera aproximación estacionaria total-total. Entradas SI: presión y temperatura totales aguas arriba, presión total aguas abajo, flujo másico, `γ`, `R`, eficiencia aerodinámica y eficiencia mecánica. Usa `cp = γR/(γ−1)` y la expansión isentrópica de gas perfecto para calcular temperatura de salida, trabajo extraído del gas, potencia de gas, potencia de eje y pérdida mecánica.

También se añadió `TurbineMap` para datos con convención explícita de salida estática o total, referencias para velocidad y caudal corregidos, interpolación lineal en expansión y régimen, y rechazo explícito de estados sin cobertura. La evaluación de mapa proporciona flujo corregido y rendimiento; el acoplamiento de ese mapa a los puertos del simulador de motor sigue pendiente.

Los estados sin expansión y con gradiente de presión inverso se informan explícitamente. También se señalan expansión o temperatura fuera de los límites declarados. No se extrapola una curva porque todavía no hay mapa. El componente se identifica en los resultados como aproximación genérica.

Las comprobaciones analíticas contrastan `T04s`, la identidad `Pgas = ṁ wgas`, la separación `Pgas = Peje + Pmec`, y la conservación energética del eje. Esto verifica el algebra del componente, no el acoplamiento a un motor.
