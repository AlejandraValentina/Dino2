# Validación numérica de motores representativos

## 4T, sintético y atmosférico

Se conservan `CONFIG-4T-1500RPM.json` y sus resultados de referencia incompletos. La nueva corrida usa el mismo motor sintético de 80×80 mm, CR 6, AFR estequiométrica, SOC y pérdidas, pero abre escape a 500° (140° ATDC), una distribución menos adelantada que el EVO 450° de la referencia. Usa la opción `LaminarSurfacePlusPendingFirstOrder`, con Metghalchi–Keck 1982 dentro del dominio para esta corrida, kernel y parámetros proxy originales. El caso no ajusta parámetros para perseguir CA90.

Resultado: 1500 RPM; CA10/50/90 = 382,370°/418,623°/489,300° absolutos (22,370°/58,623°/129,300° ATDC); 25,355 mg de combustible consumido de 28,619 mg; trabajo 229,606 J/ciclo; presión máxima 11,368 bar; 9 ciclos a periodicidad 1,138×10⁻⁶; 11 765 pasos aceptados y 6 313 rechazados; residuo energético −7,42×10⁻⁷ J; residuos de especies/elementos debajo de 2×10⁻⁹ kg. El CSV y la configuración específica se adjuntan como `VALIDACION-4T-1500RPM-REPRESENTATIVO.csv` y `CONFIG-4T-1500RPM-REPRESENTATIVO.json`.

Es aceptación numérica sintética, con C_turb y otros cierres transferidos/asumidos. No es validación experimental ni prueba de que las correlaciones proxy predigan el motor.

## 2T, referencia conservada y punto aún no aceptado

El motor real RecoveryExample de 125 cc, CR geométrica 6, 3000 RPM y escape existente sigue siendo referencia incompleta: CA10 75,102° ATDC, CA50/90 no disponibles, trabajo 7,833 J, 1,338 mg consumidos de 5,061 mg. El cierre con término laminar explícito y alternativa 1977 alcanza 752,538 K, por encima de su límite de 750 K, y se rechaza. A 2000 RPM el punto base ensayado también alcanza el límite publicado de 750 K y se rechaza. No se cambian transfer, barrido, fases de lumbrera ni temperatura para maquillar una aceptación. El 2T representativo queda pendiente.
