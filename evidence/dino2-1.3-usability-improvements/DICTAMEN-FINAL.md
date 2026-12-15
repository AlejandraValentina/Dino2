# Dictamen final — Revisión de interfaz Dino2 1.3.1

**Criterio de aceptación del encargo:** que un usuario nuevo pueda crear, configurar, verificar, simular y comparar un motor sin sentirse perdido. **Veredicto: cumplido en lo verificable en esta sesión, con las salvedades declaradas.**

## Qué cambió para el usuario nuevo

Abre en una pantalla de inicio que pregunta qué motor quiere y qué plantilla le conviene; entra en Modo Básico con el resumen del motor siempre visible; verifica antes de simular con saltos directos a cada campo; y cuando algo impide simular o un punto queda fuera de dominio, el aviso está junto al botón o en la propia Curva, dice la causa y lleva al campo. La provocación completa del escenario A de la auditoría se reprodujo en 1.3.1 (0/5 en 0,04 s) y esta vez la aplicación lo explicó en Curvas y ofreció el salto a AFR; la recuperación devolvió 3/3 en 24,71 s. `verify.ps1` completo en verde y `Dino2.Core` byte-idéntico (diff vacío): ningún resultado científico cambió por la nueva interfaz.

## Respuestas por hallazgo (detalle en la matriz actualizada)

- **Resueltos:** U-01, U-02, U-03 (U0), U-04, U-06, U-09, U-11, U-12, U-14, U-15, U-18, U-19, U-20, U-21, U-23.
- **Parciales honestos:** U-05 (jerarquía mejorada sin unificar el gesto de grupos), U-07 (banner 2T acortado; el resto se conserva por honestidad), U-08 (precisión de campos intocada por diseño tras detectar la regresión del formateo; tablas ya legibles), U-10 (resumen de activos sí; Escape avanzado sigue en Herramientas reutilizadas y el barrido en JSON avanzado), U-13 (Diagnóstico promovido sin crear la vista de dos niveles completa), U-16 (renombres sin unificar sistemas), U-17 (progreso limpio sin ETA), U-22 (rótulos sí, ETA no), U-25 (JSON relegado a Avanzado sin formulario nuevo).
- **No abordado (nivel 3):** U-24 (undo/ETA) — fuera del alcance obligatorio de esta revisión.

## Salvedades que impiden darlo por cerrado al 100 % visual

La sesión RDP degradó su renderizado a mitad de la jornada (capturas directas y offscreen en negro desde ~14:20, reproducido también con la suite sin cambios). Las capturas conservadas son de la suite a las 14:10 —posteriores a casi todos los cambios, anteriores al último pulido de estilo— y se complementan con volcados UIA y el log del arnés de escenarios, que sí ejercitó la UI real del portable 1.3.1 (bienvenida, dominio, recuperación, verificar y multicilíndricos). Queda recomendada una pasada visual corta en sesión sana (100 %/125 %/150 %) sobre: estilo oscuro del rail, texto de combos 4T, paneles de Herramientas a 340 px y el gráfico de Áreas-tiempo con ejes. Ninguna de esas comprobaciones afecta al solver.

## Entrega

- Rama `feature/dino2-1.3-usability` con commits locales (auditoría `318a0e6`, interfaz `d991038`/`1b49ca8`/`c43caf8`/`348bd5b`, publicación `69bc9ec`). **Sin push.** `main` intacto en `7f2f05a` (+ commit documental de la auditoría).
- Portable independiente **Dino2 1.3.1** en `artifacts/dino2-1.3.1-ux/distribucion/` (ZIP + `.sha256` + `RELEASE.json` verificados tras extraer; la distribución 1.3.0 no se tocó).
- Evidencia en `evidence/dino2-1.3-usability-improvements/` (este dictamen, informe, matriz, comparación, pruebas, auditoría visual, cambios, manual, regresión, log del arnés, volcado UIA y capturas de la suite).

**Conclusión:** Dino2 1.3.1 conserva intactas la potencia y la honestidad científica de 1.3 y elimina los tres peajes que la auditoría midió: no saber por dónde empezar, no ver el estado del motor, y no entender un fallo sin excavar. El trabajo restante es de pulido visual en hardware sano y de las mejoras de nivel 3 ya tasadas, no de replanteamiento.
