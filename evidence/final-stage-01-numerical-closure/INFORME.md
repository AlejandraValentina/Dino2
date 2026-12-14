# Cierre numérico del simulador Dino2

Fecha: 2026-12-14. Rama `research/2t-scavenging-physical-model`; inicio verificado en `8d65b7afe7f2a8271e3ef3b03d797ffe37aebf82`. Alcance: etapa 1, sin nuevos modelos físicos, sin cambios CFD, Desktop, 4T ni V4.

## Método

Se reutilizaron los bancos existentes de barrido histórico/Blair, transfers independientes y multicilíndricos. Se reprodujo el caso SCRE a 4.000 RPM, dos runners 60/40 %, longitudes de conducto declaradas en el fixture de recuperación de 0,15/0,19 m, temperaturas/composición de frontera compatibles y periodicidad `5e-5`. La malla conjunta usa 12/24/48/96 celdas por runner, admisión y expansión escaladas en igual proporción y tope de 256 celdas para expansión. `MaximumStepDeg=0,65°`, Courant 0,44 y esquema del fixture se conservaron. Configuraciones, celdas efectivas, pasos aceptados, CFL, trazas, estados de conducto, tiempos y memoria se archivan bajo `runs/`; los scripts reproducibles están en esta carpeta.

La rama temporal previa reduce de modo independiente la cota de paso en malla fija. Además, se ejecutan pares 12/.11 y 24/.22 cuyo paso medio efectivo queda casi igual. Las presiones de conducto y trazas angulares se interpolan en ángulo y posición común; métricas de onda, trazador/SR y flujos se tabulan en `CONVERGENCIA_ONDAS.csv`. Los estados de presión originales están en los CSV sin interpolar.

## Resultado de convergencia

`CONVERGENCIA.csv` contiene las salidas de ciclo, balances y rendimiento; `CONVERGENCIA_ONDAS.csv` compara perfiles espaciales y señales angulares. El paso temporal en malla base cambia la potencia menos de 0,03 % entre los extremos y la presión pico menos de 0,02 %. A paso efectivo medio comparable (3,284 frente a 3,334 µs), la diferencia de potencia entre mallas 12 y 24 sigue en torno a 4,1 %. La variación está dominada por la discretización de conductos/acoplamiento, no por el paso temporal estudiado.

El contraste 12/24/48 reproduce los valores consolidados: potencia al eje +8,52 %, masa atrapada +5,63 %, presión máxima +4,33 %, atrapamiento +6,05 %, máximos de caudal A/B +11,74/+11,40 %. La malla 96 reduce las diferencias 48→96 a potencia +2,23 %, masa atrapada +1,53 % y presión máxima +1,04 %. Dos indicadores alcanzan <2 %; la potencia queda 0,23 puntos porcentuales sobre el umbral. Las diferencias tampoco decrecen monótonamente desde 12, así que no se declara orden formal ni convergencia completa. No se ejecutó 192 y no se extrapola un resultado físico convergido ni se ajusta ningún parámetro a potencia experimental.

## Diagnóstico y correcciones

Se agregó auditoría numérica 2T optativa, sin cambiar las ecuaciones, la integración ni tolerancias: paso real y CFL por conducto, rechazos, negativos zonales transitorios y proyecciones aceptadas. El costo medido en malla base es cerca de 1,5 % en pared/CPU y ~0,3 MB de memoria máxima. La auditoría queda apagada por defecto. Los pasos rechazados y las proyecciones zonales aceptadas fueron cero en todas las mallas observadas. Los pequeños negativos RK se registran y acotan; no alteran inventarios de masa/especies aceptados ni energía. Ver `DIAGNOSTICO.md`.

Los casos `transfer-only` y `main-only` a 48 celdas aíslan los conductos independientes de admisión/expansión frente al cilindro y fronteras; sus resultados se adjuntan en `resultados-adicionales.json`. Los bancos existentes GPB/QUB se ejecutan sin modificar sus modelos. Se mantuvieron leyes físicas y propiedades sin ajuste; el residual de potencia tras 96 se documenta y no se oculta subiendo automáticamente la malla productiva.

## Regresión y modelos representativos

La compilación completa terminó con 0 advertencias/errores y las suites integrales 2T, CFD/importación, termoquímica, multicilíndrico, almacenamiento, estudios, Desktop y 4T terminaron `FULL_REGRESSION=PASS`; el detalle y comando reproducible están en `REGRESION.md`. La corrección de prueba incluida solo normaliza sus expectativas UTF-8 para hacer coincidir las etiquetas existentes. Se reutilizaron los casos congelados X30 Senior/Junior y Cartwright para contrastar ejecución de software. Las geometrías internas por runner no están disponibles; esas regresiones no se presentan como reconstrucción física con transfers ni como validación experimental. Las fuentes X30 consultadas y el alcance geométrico se explican en `LIMITACIONES.md`.

## Dictamen

Ver `DICTAMEN.md`: el cumplimiento de la convergencia 48/96 y el estado de la regresión determinan APTO, APTO CONDICIONADO o NO APTO. El resultado numérico no valida los datos experimentales ni completa la etapa 2.
