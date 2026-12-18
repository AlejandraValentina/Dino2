# Validación 2T

Se obtuvo una simulación periódica de monocilíndrico 2T con `TwoStrokeSimulator` a 3000 RPM. Configuración, diagnósticos y trazas reproducibles: `CONFIG-2T-3000RPM.json`, `DIAGNOSTICOS-2T.json`, `TRACE-ANFITRION-2T-3000RPM.csv` y `VALIDACION-2T-3000RPM.csv`.

El estado anfitrión transporta siete inventarios NASA y energía interna NASA; no se reconstruyen especies desde masa total. La fase dos zonas comienza después de cerrar el evento SOC y termina en la apertura de escape siguiente. El adaptador exige flujo de transfer/escape nulo durante cada paso; al EVO conserva la composición, combustible pendiente y energía al reunir las zonas. Las rutas con interfaces adicionales simultáneas durante la llama se rechazan explícitamente para esta primera versión.

| Métrica | Resultado |
|---|---:|
| Régimen / ciclos para periodicidad | 3000 RPM / 38 |
| Error periódico | 7,58×10⁻⁶ |
| Pasos aceptados/rechazados | 54493 / 2190 |
| Residuo de masa | −3,44×10⁻¹⁹ kg |
| Máximo residual por especie | 2,99×10⁻¹⁹ kg |
| Máximo residual elemental | 2,99×10⁻¹⁹ kg |
| Residuo energético | 6,79×10⁻⁸ J/ciclo |
| Trabajo indicado cilindro | 7,833 J/ciclo |
| Calor a pared | 6,693 J/ciclo |
| Combustible consumido antes de EVO | 1,338×10⁻⁶ kg/ciclo |
| Fresh trapped / delivered | 6,9179×10⁻⁵ / 1,5416×10⁻⁴ kg |
| Eficiencia de atrapamiento / barrido / carga | 0,3727 / 0,7992 / 0,4872 |
| CA10 / CA50 / CA90 | 75,10° ATDC / no disponible / no disponible |

El frente siguió aumentando Mb después del primer contacto de pared. La combustión no alcanzó CA50 antes de abrir escape: el resultado conserva explícitamente la carga que quedó sin quemar. La corrida tardó 19,47 s, siete especies y la química permanecieron cerradas. No se cambiaron coeficientes de barrido ni eficiencias para obtener el cierre.

