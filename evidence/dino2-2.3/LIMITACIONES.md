# Limitaciones y dictamen provisional de Dino2 2.3

Este documento separa verificación de software y numérica de validación experimental. El producto no se declara validado para predicción de potencia, emisiones, durabilidad o fabricación.

## Resultados numéricos y exclusiones

- Los cierres `PerfectDisplacement` y `DisplacementThenMixing` se acoplaron al solver 2T y completan los casos de cierre a 4000 rpm con balance de masa/energía/tracer y sensibilidad al paso dentro de los límites documentados. Son cierres teóricos isotermos/isobáricos. Los resultados X30 cambian la potencia de eje entre `+44.1%` y `+172.3%` frente al solver 2.2; por su gran impacto sin contraste experimental se excluyen de recomendaciones.
- Cartwright E, F y R0 no alcanzaron periodicidad y no son resultados de motor utilizables. En E, la malla MUSCL 32/64/128 celdas produjo cambios por ciclo `6.571e−2`, `1.186e−1`, `2.106e−1`, lejos de la tolerancia `2e−4`. La caracterización de alzada/presión de la lámina es incompleta para esa configuración. C/D completan ciclos, pero tampoco se afirman validados experimentalmente.
- Benson–Brandham MUSCL a 5000 rpm no es convergente temporalmente en malla 32: paso `0.65°` cierra con `4.116e−5`; `0.325°` y `0.1625°` no cierran tras 300 ciclos, y 2x conserva `4.796e−4` incluso a 1000 ciclos. FirstOrder a `0.325°` cierra, lo que demuestra dependencia del esquema; no justifica preferirlo como modelo más exacto.
- A paso nominal y esquema MUSCL, el Pareto Benson–Brandham cierra en mallas 32/64/128, pero potencia de eje y masa atrapada aún varían `+1.08%` y `+1.01%` entre 64 y 128. Falta una malla mayor para afirmar convergencia espacial. Las salidas no periódicas de la revalidación 2x/4x y cualquier candidato no periódico se excluyen de recomendaciones.
- La comparación X30 emplea regímenes iguales y baseline ejecutado desde el commit 2.2 `cf6ddcaa1f2715373d819f20566f6247cb05c8c7`. Los cierres 2.3 son límites analíticos, no mediciones ni calibración.

## Verificación Desktop

El fallo 4T reportado anteriormente no se reprodujo en cinco smoke tests focalizados (51/51 cada uno) ni en la corrida completa Desktop anterior. El código 4T de geometría y foco no cambia respecto del commit 2.2. Se observó que `Window.Activate()` puede devolver `false` aun con foco de teclado y resaltado activos; el smoke ahora espera y comprueba esos estados efectivos.

El auditor del portable también tenía dos supuestos obsoletos: iniciaba la aplicación oculta y asumía que el motor 4T ya estaba seleccionado, aunque la shell actual abre “Inicio”. El harness ahora muestra la ventana y navega a Motor 4T antes de comprobar `CalculateButton`. Stage16 r6/r7 reprodujo una denegación breve de acceso al reemplazar el checkpoint desde Desktop. La escritura atómica ahora reintenta cinco veces con espera exponencial acotada y conserva el fallo con la ruta si el bloqueo persiste. Un bloqueo exclusivo controlado y liberado durante el backoff se resolvió correctamente; prueba dedicada `1/1 PASS`, 69 evaluaciones, 43 corridas y resultado/checkpoint guardados. La Release integral posterior completó 29 etapas. El portable r8 pasó Stage16 completo desde el commit con la corrección, incluida la calibración y continuación Desktop; la evidencia está en `artifacts/dino2-2.3-regression/stage16-r8-final/checks/status.txt`. El smoke UI admite hasta 600 s para el resultado de calibración; no se cambió ningún umbral científico.

## Criterio de cierre

`scripts/verify.ps1` completó sus 29 etapas sin error; el banco general fue `126/126` y Desktop completo pasó. El portable r5 pasó Stage16 en extracción limpia, pero ese ZIP corresponde al commit `915a9b0`; el portable final debe pasar su propia verificación funcional/integridad. Se declara PASS de la regresión Release y de Stage16 r5, no PASS global de la entrega mientras el artefacto del commit final no cierre esa última etapa. El cierre numérico de casos aislados tampoco sustituye validación experimental.

Los pendientes científicos que dependen de datos externos son obtener perfiles medidos de alzada/presión de lámina y datos de banco reproducibles para X30/Cartwright, contrastar incertidumbre y repetir calibración fuera de muestra. No se modifican tolerancias ni límites físicos para forzar periodicidad.
