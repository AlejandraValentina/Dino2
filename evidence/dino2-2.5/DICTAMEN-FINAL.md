# Dictamen Dino2 2.5 (provisional)

- **Calidad de software:** regresión Release integral Stage16 pasó (exit 0); falta verificación Stage16 del portable final.
- **Verificación matemática:** 28/28 grupos 4T Core y 53/53 Desktop focalizados pasan, logs reproducibles enlazados en esta carpeta.
- **Fidelidad física:** preliminar. Cinemática analítica, área geométrica y resorte concentrado son modelos acotados; no se validaron contra datos de leva/valvetrain.
- **Utilidad en diseño preliminar:** hay diseñador conectado a solver, análisis preliminar de válvula, tapa conceptual editable y DXF 2D con límites explícitos.
- **Optimización:** Pareto de solver 4T verificado en Core y alzada intake expuesta en UI. Cobertura de parámetros/objetivos incompleta.
- **Validación experimental:** ninguna nueva para perfiles/tapas 2.5. No llamar experimental a los fixtures sintéticos.
- **Aptitud comercial:** no demostrada. Falta regresión Release integral, pruebas Stage16 portable y verificación de formato/importación CAD externo; hay límites funcionales documentados.

La prueba integral cubrió Core, 2T, 4T/reactivo, estudios, multicilindro, turbo, Desktop, CLI y campañas Stage16; ver `REGRESION.log`. El dictamen comercial sigue pendiente del portable self-contained y su arranque/importación/exportación.
