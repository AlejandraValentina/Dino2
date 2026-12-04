# Etapa 11 — tercera entrega parcial

Base 897a4ab, SDK 10.0.404. No se ajustaron parámetros para forzar resultados.

## AC-06 — PARTIAL
Se implementó un banco de equilibrio UV reducido con semilla estequiométrica factible de CO2/CO y H2O/H2 para phi 0.8–1.3. El equilibrio existente redistribuye el oxígeno; no se modifican sus ecuaciones ni se habilita la nueva semilla en motores completos. 18 casos, 1 kg de mezcla, 300/600/800 K a 0.1/2/3 MPa (tres estados acoplados por phi). Todos conservan masa, energía y elementos, con entropía creciente. Error energético máximo 7.25e-7 J; elemental 3.71e-14 kg. Faltan cierre cinético rico/diluido, fase y BSFC independientes. Las guardas de motor rico y de dilución permanecen.

## AC-09 — PARTIAL
Entropía extensiva NASA7 de mezcla ideal S=sum(m_i R_i [s0_i/R_i-ln(x_i p/p_ref)]), p_ref=101325 Pa, coherente con la presión de referencia del equilibrio del repositorio. Se mantiene FrozenEntropy para problemas de composición congelada; no se utiliza como balance de mezcla. Referencia de formulación: https://cantera.org/stable/cxx/d7/dfa/classCantera_1_1IdealGasPhase.html . Pruebas de mezcla equimolar (11.52629264 J/K), extensividad, presión, ds/dT y enfriamiento irreversible (4.78586102 J/K). En un 4T encendido a 3000 RPM entre IVC=220° y EVO=500°, Q al gas=-172.7781576 J, Sgen=1.095765906 J/K, usando pared efectiva a temperatura constante. No se contabilizan aún todos los flujos de entropía del ciclo abierto o del 2T. No es validación experimental.

## AC-07 — PARTIAL
Descomposición explícita de la correlación FMEP vigente: constante, pico de presión, término lineal y cuadrático de velocidad. En el mismo 4T: 50000, 44050.2368, 72000 y 2880 Pa, total 168930.2368 Pa. Trabajo indicado neto 472.636213 J, fricción 67.930879 J y trabajo al eje 404.705334 J. Se prueba cierre de trabajo sin sumar dos veces el bombeo. No se cambió la correlación ni se identificaron coeficientes de motor con ensayos térmicos/motorizados. No representa una separación experimental de pérdidas por piezas.

## AC-08 / AC-10 — PARTIAL
Se registra el área efectiva de cada cara de transfer resuelta por ports-v4, con identificador del ramal; el mapa usa su capacidad equivalente, no una multiplicación adicional por Cd. Cara cerrada=0; dato de mapa no identificado=null. Se exportan curvas desde Motor en ciclo, métrica Área. Las pruebas de flujo por cara y Desktop validan las áreas y mantienen los resultados con/sin observadores.
Se corrige la lista de eventos de las caras heredadas (antes se omitían si no había ventana explícita, incluso con fase no nula). Se verifica además que la combustión no se solape con una cara de cilindro abierta de un transfer independiente, considerando vueltas sucesivas. Guardas para casos dirigidos ±180° y fase nominal aprobadas. Revisión 2T con transfers añade -transfer-events-v2; resultados y reinicios de operador anterior no se consideran vigentes. Se conserva el esquema de proyecto.
Banco comparativo 5000 RPM con geometría heredada y fases ±5°: antes 3977.32 W, después 3977.30 W, ambas soluciones periódicas en 32 ciclos. Diferencia pequeña y NO acreditada como mejora de prestaciones. Se verifica conversión temporal 2 ms -> 24/48/72° a 2000/4000/6000 RPM frente a ley de 36°, e inversión CA50 de Wiebe. Falta validar CA10/50/90 experimental y ampliar el modelo de combustión.

## AC-01 — OPEN
Candidato adicional: TCC-III de University of Michigan, https://volker-sick.engin.umich.edu/home/downloads , conjunto motorizado DOI 10.7302/Z2MS3QP y encendido DOI 10.7302/Z2H41PCD. La colección describe geometrías y datos experimentales; no se obtuvo el archivo de presión ni se realizó contraste nuevo en esta entrega. El conjunto encendido usa metano/propano y no debe ajustarse como iso-octano sin revisar combustible y termodinámica.

## Reproducción y estado
- dotnet run --project tests/Dino2.Reactive.Tests -c Release -- --thermo-diagnostics evidence/auditoria-cientifica-11/thermo
- dotnet run --project tests/Dino2.TwoStroke.Tests -c Release -- --transfer-face-areas
- dotnet run --project tests/Dino2.Desktop.Tests -c Release -- --cycle-smoke artifacts/scientific-corrections-11-r3-final-cycles
- CSV termoquímicos en thermo/. Comparación de fases en phase/.
- Regresión integral iniciada; no se acredita como aprobada hasta disponer del código de salida final y log completo.

AC-01 OPEN. AC-02 a AC-12 PARTIAL; ninguno RESOLVED según los criterios experimentales de la auditoría 10.
4T y 2T: NOT VALIDATED. Sin push, main preservado.
