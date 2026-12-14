# Capacidad predictiva de Dino2 (2T) tras la consolidación

| Uso | Qué puede hacerse razonablemente | Qué exige antes | Qué no puede prometerse |
|---|---|---|---|
| Diseño de motor nuevo | Comparar conceptos con prior categórico + banda (SEv ±0,05–0,07); tendencias de escape/régimen | Perfil propio (rig o CFD validado) para cualquier cifra absoluta | Potencia absoluta; «perfil automático» desde geometría |
| Simulación de motor conocido y caracterizado | Predicción de potencia y `p(θ)` con perfil, Cd y Wiebe medidos; objetivo de etapa 3: ±10 % potencia, pico ±250 rpm en cruce entre motores | Los tres subsistemás medidos + malla ≥24 verificada a 48 | Precisión mejor que la incertidumbre de entrada propagada |
| Modificar geometría existente | Diferencial fiable si cambia un subsistema y el perfil es transferible (p. ej. escape) | Que el cambio no invalide el perfil medido (transfers/escape sí lo invalidan) | Atribuir el diferencial a un subsistema no medido |
| Optimización de escape | Tendencias y fase de onda con la geometría de conductos; restricción Senior/Junior como diferencial | Cd/Cda sin plateau o con fracción en plateau declarada | Óptimos absolutos con Cda extrapolado (76–79 % en plateau en Cartwright D) |
| Optimización de transfers | Solo exploración con `JetReach` experimental y geometría de chorro por runner | Rig/CFD por runner; hoy inexistente para Cartwright/X30 | Seleccionar orientación/penetración por potencia |
| Comparación entre configuraciones | Uso principal y más sólido, a igualdad de predeterminados y malla | Mismos predeterminados en ambas ramas; reportar Δ y banda | Comparar ramas con distinto perfil/malla como si fueran el mismo modelo |
| Predicción absoluta de potencia | Solo en el caso «conocido y caracterizado» anterior | Todo lo anterior + fricción declarada | Con prior Scre y Cd Estimated: orden de magnitud y tendencias, no certificación |

Reglas de honestidad operativa:

1. Ningún resultado se publica sin declarar perfil (clase de evidencia),
   contrato Cd y fracción fuera de dominio, Wiebe (o legacy), correlación
   térmica, fricción y malla.
2. La potencia al eje se reporta siempre separada de la indicada; la fricción
   nunca se usa para absorber errores de barrido o combustión.
3. Si falta el perfil del cilindro, el resultado es «comparativo con prior Scre»
   y lleva la banda entre familias (SEv 0,68–0,81 a SR=1 en las referencias
   Blair) o, como mínimo, la sensibilidad protegida/volumen.
4. La CFD existente caracteriza geometrías sintéticas concretas; no habilita
   predicción de un motor distinto ni sustituye al rig.
5. Estimación de geometría→perfil: no existe correlación identificable con los
   datos públicos (geometría fina no publicada en ninguna de las 10 familias);
   cualquier «perfil generado» sin rig/CFD propio se etiqueta `Estimated`
   con banda ±0,05–0,07 en SEv.
