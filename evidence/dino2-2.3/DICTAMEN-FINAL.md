# Dictamen científico y funcional Dino2 2.3 — cierre de regresión

## Funcional

La regresión Release `scripts/verify.ps1` terminó sus 29 etapas sin error. `Dino2.Tests` pasó `126/126` grupos; las suites de solver 4T/reactivo/2T/multicilindro, Desktop y reproducciones CLI también concluyeron. La suite 4T de geometría pasó `51/51` en cinco smoke focalizados y pasó dentro de Desktop integral.

El fallo 4T reportado no se reprodujo en esas ejecuciones. No hay cambios de producto 4T relativos a la geometría desde el commit 2.2. El controlador puede negar `Activate()` aunque el campo ya tenga foco y el vínculo WPF haya resaltado la cota; la prueba ahora espera el foco efectivo. El auditor portable abría la shell oculta en Inicio y buscaba el botón del editor 4T sin navegar; el harness ahora muestra la UI, selecciona Motor 4T y espera el control. Una primera verificación Stage16 del portable r5 se interrumpió con `Access to the path is denied` durante la calibración CLI; la misma campaña se reprodujo de forma aislada (69 evaluaciones, 43 corridas del solver) y una repetición Stage16 completa en destino limpio pasó, incluida calibración/export/refinamiento Desktop. No se identificó defecto funcional del solver ni de 4T. El timeout de espera del resultado UI se fijó en 600 s para hosts lentos; no afecta criterios ni tolerancias científicas. El ZIP r5 no es el artefacto final: falta repetir Stage16 desde el commit final que incluya este registro.

## Científico y numérico

La transición por agotamiento de bulk conserva inventarios extensivos de masa/especies, energía y tracer. Los dos cierres de desplazamiento acoplados pasan balances y refinamiento al paso en el caso de 4000 rpm. Esto es verificación numérica, no validación experimental.

Los cierres X30 completan periodicidad, pero elevan potencia frente al solver 2.2 entre `44.1%` y `172.3%` en seis regímenes y aumentan masa fresca atrapada en todos. Son límites analíticos isotermos/isobáricos, no predicciones calibradas; se excluyen de recomendaciones reales.

Cartwright E/F/R0 queda excluido: no hay periodicidad. El refinamiento E MUSCL 32/64/128 conserva esa falta y eleva el cambio por ciclo desde `6.57e−2` hasta `2.11e−1`. Además falta caracterización de alzada/presión de la lámina dinámica.

Benson–Brandham MUSCL a 5000 rpm cierra a paso nominal, pero deja de hacerlo al reducir el paso a 2x/4x; 2x persiste en `4.796e−4` a 1000 ciclos. FirstOrder sí cierra a 2x, señal de dependencia de esquema y de precisión sin resolver. A paso nominal, 32/64/128 celdas cierran, pero potencia y masa atrapada varían alrededor de 1% entre las dos mallas más finas; se necesita mayor resolución antes de afirmar convergencia espacial. Las corridas MUSCL no periódicas se excluyen del Pareto.

## Estado de cierre

- Regresión Release integral: **PASS**, 29 etapas.
- Stage16 del portable r5 (commit `915a9b0`), repetición limpia: **PASS**; 4 calibraciones y refinamientos, continuación CLI, auditoría Desktop y calibración/export/refinamiento Desktop.
- Stage16 del portable regenerado desde el commit final: **pendiente**.
- Validación experimental de los cierres X30 y Cartwright: **no disponible**.
- Convergencia temporal MUSCL Benson–Brandham a 5000 rpm y Cartwright E: **no demostrada**.

No se relajan tolerancias ni se fuerza periodicidad. Los dominios sin caracterización o sin periodicidad permanecen identificados y fuera de recomendaciones.
