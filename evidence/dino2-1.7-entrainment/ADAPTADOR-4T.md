# Adaptador 4T reactivo

La ley nueva `BurnLaw.EntrainmentTwoZone` se activa solo por configuración de investigación. Tiene el identificador `four-stroke-isooctane-entrainment-two-zone-v1`; la ley Wiebe predeterminada y sus identificadores existentes no cambian. Se rechazan conductos 1D, sobrealimentación, productos de equilibrio y oxidación parcial.

Al evento SOC se toma la composición y energía NASA del estado global, se obtiene T con inversión de energía y se siembra el kernel conservando especies y energía. Se avanza el estado zonal entre SOC y EVO. En cada etapa RK4 se actualizan V y dV/dt del slider-crank, estado zonal, correlación laminar, geometría, incorporación, consumo y pared. Las tasas de válvula deben ser nulas dentro de esta fase; de lo contrario el paso sale del dominio.

El calor de Hohenberg se calcula una vez sobre temperatura media volumétrica y se reparte entre zonas por su fracción de volumen. Es una aproximación declarada; la suma de ambas fuentes reproduce el calor total usado. El trabajo de pistón integra p común por dV/dt. Los candidatos zonales son inmutables hasta aceptar el paso, así que los rechazos descartan conjuntamente estado, trabajo y calor.

La comparación paso completo/dos medios pasos incluye presión, especies de ambas zonas, energías y Me/Mb. En EVO, las especies y energías ya están agregadas conservativamente en el estado global; no se añade energía para igualar temperaturas. La reunión se considera mezcla instantánea. La variación de entropía de mezcla aún no se informa y la traza de zonas debe usarse para presión/temperaturas durante el intervalo cerrado.

La evidencia reproducible aceptada está en `CONFIG-4T-1500RPM.json`, `VALIDACION-4T-1500RPM.csv` y `REFINAMIENTO-4T.json`. Es un caso sintético de 80×80 mm, CR 6, 1500 RPM, AFR estequiométrica, chispa 20° antes PMS más retraso 0,3 ms, EVO 450°, C_turb=0,3, lambda/B=0,05 y kernel/B=0,03. El motor llegó a periodicidad tras 7 ciclos. Los 9,956 mg de combustible consumidos quedan por debajo de CA50; por ello CA10/50/90 se informa NaN cuando no se alcanza el objetivo correspondiente, y el caso se marca limitado por combustión incompleta al EVO.

| Métrica | Base | Paso 0,5° | Geometría 64 intervalos |
|---|---:|---:|---:|
| Trabajo neto indicado [J/ciclo] | 79,4747666 | 79,4747416 | 79,4768743 |
| Presión pico [Pa] | 1 049 667,8 | 1 049 805,8 | 1 049 667,9 |
| Ciclos | 7 | 7 | 7 |
| Pasos aceptados/rechazados | 7337/3304 | 12034/3157 | 7616/3999 |
| Residuo energía final [J] | 6,35×10⁻⁸ | — | — |

El trabajo difiere 0,000032 % al refinar paso y 0,00265 % al refinar cuadratura geométrica. La ejecución base tardó 5517 ms para siete ciclos y contabilizó 56628 evaluaciones del RHS del host. Ese contador no incluye llamadas internas de geometría; no se midió su coste aislado. No se hicieron campañas multicilindro. El estado alcanzó contacto con culata desde la primera muestra, luego con pistón/camisa, y Mb siguió creciendo después del contacto inicial.

