# Modelo de turbina — hito de componentes

Se añadió `GenericTurbineModel` como primera aproximación estacionaria total-total. Entradas SI: presión y temperatura totales aguas arriba, presión total aguas abajo, flujo másico, `γ`, `R`, eficiencia aerodinámica y eficiencia mecánica. Usa `cp = γR/(γ−1)` y la expansión isentrópica de gas perfecto para calcular temperatura de salida, trabajo extraído del gas, potencia de gas, potencia de eje y pérdida mecánica.

`TurbineMap` admite una convención explícita de salida estática o total, referencias para velocidad y caudal corregidos e interpolación lineal en expansión y régimen. La red de motor utiliza el caudal y el rendimiento evaluados por el mapa cuando la etapa tiene cobertura. El L4 convencional se verificó con un mapa total-total y colectores mezclados a tres regímenes. Sus condiciones y resultados se detallan en [VALIDACION-MOTORES.md](VALIDACION-MOTORES.md).

Los estados sin expansión y con gradiente inverso se informan explícitamente. También se señalan expansión o temperatura fuera de los límites declarados. La variante genérica utiliza su ley de orificio y eficiencias declaradas. La variante con mapa devuelve un estado fuera de cobertura al superar los límites tabulados.

Las comprobaciones analíticas contrastan `T04s`, la identidad `Pgas = ṁ wgas`, la separación `Pgas = Peje + Pmec`, y la conservación energética del eje. Esto verifica el algebra del componente, no el acoplamiento a un motor.
