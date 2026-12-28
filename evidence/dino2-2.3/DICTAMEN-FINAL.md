# Dictamen científico y funcional Dino2 2.3 — cierre de regresión

## Funcional

La regresión Release `scripts/verify.ps1` terminó sus 29 etapas sin error. `Dino2.Tests` pasó `126/126` grupos; las suites de solver 4T/reactivo/2T/multicilindro, Desktop y reproducciones CLI también concluyeron. La suite 4T de geometría pasó `51/51` en cinco smoke focalizados y pasó dentro de Desktop integral.

El fallo 4T reportado no se reprodujo en esas ejecuciones. No hay cambios de producto 4T relativos a la geometría desde el commit 2.2. El controlador puede negar `Activate()` aunque el campo ya tenga foco y el vínculo WPF haya resaltado la cota; la prueba ahora espera el foco efectivo. El auditor portable abría la shell oculta en Inicio y buscaba el botón del editor 4T sin navegar; el harness ahora muestra la UI, selecciona Motor 4T y espera el control.

La verificación Stage16 r6 y otra repetición r7 reprodujeron un defecto distinto: una denegación transitoria al reemplazar el checkpoint atómico durante la calibración física de Desktop, observada en evaluación 64 con un modal de error. Un bloqueo exclusivo reproducible sobre el destino disparó el mismo error. La escritura ahora reintenta el reemplazo con backoff acotado (hasta cinco intentos), conserva la atomicidad y devuelve un error con la ruta si persiste. Con un bloqueo controlado, la calibración completó 69 evaluaciones y 43 corridas del solver; el grupo de regresión dedicado pasó `1/1`. La Release integral pasó sus 29 etapas; Dino2.Tests incluye el nuevo grupo de lock y Desktop completo pasó. El harness de continuación conserva y reintenta una vez solo el mensaje exacto de acceso denegado, con cotejo completo del resultado. No se cambiaron tolerancias ni el modelo numérico. El timeout de espera UI es 600 s.

## Científico y numérico

La transición por agotamiento de bulk conserva inventarios extensivos de masa/especies, energía y tracer. Los dos cierres de desplazamiento acoplados pasan balances y refinamiento al paso en el caso de 4000 rpm. Esto es verificación numérica, no validación experimental.

Los cierres X30 completan periodicidad, pero elevan potencia frente al solver 2.2 entre `44.1%` y `172.3%` en seis regímenes y aumentan masa fresca atrapada en todos. Son límites analíticos isotermos/isobáricos, no predicciones calibradas; se excluyen de recomendaciones reales.

Cartwright E/F/R0 queda excluido: no hay periodicidad. El refinamiento E MUSCL 32/64/128 conserva esa falta y eleva el cambio por ciclo desde `6.57e−2` hasta `2.11e−1`. Además falta caracterización de alzada/presión de la lámina dinámica.

Benson–Brandham MUSCL a 5000 rpm cierra a paso nominal, pero deja de hacerlo al reducir el paso a 2x/4x; 2x persiste en `4.796e−4` a 1000 ciclos. FirstOrder sí cierra a 2x, señal de dependencia de esquema y de precisión sin resolver. A paso nominal, 32/64/128 celdas cierran, pero potencia y masa atrapada varían alrededor de 1% entre las dos mallas más finas; se necesita mayor resolución antes de afirmar convergencia espacial. Las corridas MUSCL no periódicas se excluyen del Pareto.

## Estado de cierre

- Regresión Release integral: **PASS**, 29 etapas; banco Core `127/127`, suite Desktop completa y suites numéricas/multicilíndricas.
- Stage16 del portable r5 (commit `915a9b0`), repetición limpia: **PASS**; 4 calibraciones y refinamientos, continuación CLI, auditoría Desktop y calibración/export/refinamiento Desktop.
- Corrección de persistencia del checkpoint bajo bloqueo transitorio: **verificada** con bloqueo de archivo controlado, 69 evaluaciones y 43 corridas del solver.
- Stage16 del portable r8 (commit `46d905d`, SHA-256 `05CC03E33D8220D429D991778E559B3BA086942B7D8C177B1EA579A8D503DADA`): **PASS**, incluidas calibración UI y continuación, exportación, refinamiento e instalación Cd. El marcador está en `artifacts/dino2-2.3-regression/stage16-r8-final/checks/status.txt`.
- El portable reconstruido desde este commit de dictamen se verificará de forma independiente.
- Validación experimental de los cierres X30 y Cartwright: **no disponible**.
- Convergencia temporal MUSCL Benson–Brandham a 5000 rpm y Cartwright E: **no demostrada**.

No se relajan tolerancias ni se fuerza periodicidad. Los dominios sin caracterización o sin periodicidad permanecen identificados y fuera de recomendaciones.
