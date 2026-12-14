# Dictamen de etapa 1

**Dictamen: APTO CONDICIONADO.**

La conservación, estabilidad temporal y periodicidad del banco principal son satisfactorias: 12/24/48/96 terminó sin rechazos ni proyecciones zonales aceptadas; el error de periodicidad quedó bajo `5e-5` y energía por proyección cero. La malla 48→96 cambia masa fresca 1,53 % y presión pico 1,04 %, pero potencia cambia 2,23 %, apenas por encima del criterio de 2 %. La reducción independiente del paso cambia potencia <0,03 %, y el par 12/24 a paso comparable retiene ~4,1 % de diferencia de potencia. Esto identifica la sensibilidad espacial/conducto-cilindro como limitación principal, no una inestabilidad temporal.

**Condición para continuar consolidación física:** los resultados permiten continuar solo declarando esta sensibilidad y preservando la geometría de runner como incierta. El caso de potencia no alcanza por 0,23 puntos porcentuales el objetivo espacial; la regresión de código debe permanecer sin fallos. Para ingeniería, 12 celdas sirve para exploración rápida, 48 para sensibilidad y 96 para contraste de precisión a alto costo (~31,4 min por punto en este host). No se recomienda 96 para barridos habituales ni extrapolar el resultado como valor de diseño validado.

**No equivale a validación experimental.** La geometría real de los runners X30 no está publicada en las fichas accesibles; cualquier corrida existente con fronteras agregadas es solo regresión de código.

La etapa 2 no se inicia automáticamente. No se ejecutó 192.

La compilación integral y las suites de regresión 2T, CFD/importación, termoquímica, multicilíndrico, almacenamiento, estudios, Desktop y 4T terminaron sin fallos (`FULL_REGRESSION=PASS`; detalle y comando reproducible en `REGRESION.md`). Este resultado autoriza el cierre numérico de etapa 1 como APTO CONDICIONADO; no cambia la condición de sensibilidad espacial ni valida experimentalmente la geometría.
