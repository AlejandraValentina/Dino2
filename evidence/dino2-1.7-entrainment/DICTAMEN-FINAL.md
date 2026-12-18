# Dictamen de Dino2 1.7 — integración entrainment

## Resultado de implementación

Se corrigieron las inconsistencias de inventario Me/Mb, volumen de la zona incorporada, contacto de camisa y kernel semilla en el commit B1/B2 `1953e1b`.

Se integró una combustión de dos zonas acoplada al paso aceptado del integrador real en monocilíndrico reactivo 4T y en el anfitrión real 2T, en commits independientes `2c92779` y `f1aeede`. Ambos caminos son opt-in con identificadores propios; Wiebe/MK existentes permanecen disponibles, los valores predeterminados no cambian y no se ofrece selector Desktop.

Las dos configuraciones de aceptación convergieron periódicamente y conservaron masa, especies NASA, elementos y energía dentro de los residuos indicados en `VALIDACION-MOTORES-4T.md` y `VALIDACION-MOTORES-2T.md`. Hay refinamiento temporal/geométrico 4T, rechazos adaptativos, trazas de zonas reales, comparación con Wiebe/MK y combustión observada después del primer contacto de pared. En el CSV comparativo, CA se informa como ángulo absoluto de cigüeñal en 4T y como ATDC en 2T.

## Límites de alcance

Ambos puntos de motor aceptados numéricamente resultan incompletos al EVO. CA50/CA90 son no disponibles cuando la masa de combustible objetivo no se consume. El caso 4T usa EVO 450° para mantenerse dentro del dominio laminar hasta el cierre; el caso 2T conserva combustible pendiente al abrir escape. No se fuerza combustión completa.

La suma de calor Hohenberg se divide por fracción volumétrica de zonas; la entropía y los saltos T/p de la mezcla instantánea al reunir zonas aún no se cuantifican. Correlaciones turbulentas y de transferencia térmica tienen parámetros estimados y no validación experimental. Las rutas no verificadas se rechazan: 4T con conductos/sobrealimentación/oxidación parcial/equilibrio; 2T con Blair/jet-bulk, transfers independientes, boost ports, escape avanzado, termodinámica de equilibrio, paredes medidas o sobrealimentación.

La regresión integral posterior al último cambio funcional terminó con código 0; incluye las suites 4T/2T, multicilindro, Desktop y CLI. El detalle y los conteos quedan en `REGRESION.md`. No se modificó main, Design Tools, OpenFOAM ni proyectos V4 externos. No se hizo push, distribución portable, selector Desktop ni integración multicilindro de entrainment.
