# Informe de cierre Stage 15 — revisión r2

## Revisión y commits

- Rama: `stage15b/science`.
- Implementación de compatibilidad científica, historial y contraejemplo: `023cedc`.
- Flujo Desktop para conservar una referencia A histórica como solo inspección, recalcularla explícitamente y preservarla en el proyecto: `7a3baa3`.
- Publicación y regresión integral se construyeron desde un `git worktree` limpio en `7a3baa3`. No se hizo push ni merge.

## Interrupción de Desktop

La ejecución integral terminó con `VERIFY_EXIT=0` en el worktree limpio. No hubo timeout configurado en `scripts/verify.ps1`, ni bloqueo de automatización, ni defecto funcional reproducido. El largo intervalo correspondió a cálculos físicos de las pruebas WPF: la simulación 4T Desktop tomó cerca de 106 s, además de las campañas de estudios/redes. Los procesos siguieron activos y avanzaron; el log termina con las reproducciones CLI. La suite no omitió Desktop.

## Compatibilidad y uso de resultados guardados

El resultado antiguo del proyecto `ports-v4` abre con su configuración, valor 5064,68711367464 W y sello `df850ec` intactos. Puede exportarse individualmente para inspección con su procedencia, pero no se ofrece como resultado científico actual ni puede formar una comparación A/B. El smoke de Desktop hizo el recorrido desde el portable extraído: retuvo la referencia histórica solo para inspección, comprobó que no se generase CSV A/B, recalculó A con el operador vigente, recalculó B, guardó y reabrió el proyecto. La lista histórica persistida mantiene el valor y provenance originales; A/B vigente para el punto equivalente dio 0 W.

4T reconstruye A y B desde las configuraciones guardadas, evita exportar resultados invalidados tras editar, y cubre comparaciones/resolución en Desktop. Multi2T centraliza `IsScientificallyCurrent` y `CanCompare` para proyectos, estudios, UI y exportaciones. Los tests integrales ejercitan estudios persistidos y redes multi 2T; CLI exporta diagnósticos y reinicio. Los smokes de extracción cubrieron 4T, 1D, 2T, estudios, redes multi 4T/multi 2T, A/B, guardado/reapertura, ciclos/trazas y runtime.

## Cláusula 1.4 — alcance exacto de la evidencia

`anderson-positive-current.json` compara Anderson y marcha convencional con el mismo presupuesto de 160 evaluaciones. Anderson aceptó 3 reinicios y redujo el residuo de 1,4153037e-3 a 5,0222038e-4; el validador de inventario/estado de producción aceptó la propuesta. Desde ese endpoint, 24 vueltas convencionales redujeron el residuo a 4,7349197e-4. Esto satisface el criterio acordado de una aplicación positiva, aceleración frente a marcha convencional a presupuesto igual, admisibilidad física y verificación posterior mediante vueltas convencionales. El archivo declara `periodic=false`: no demuestra periodicidad completa ni convergencia universal. La marcha convencional permanece como predeterminada; el caso de acero sigue fuera del dominio aceptado.

## Presupuesto y reinicio

La reproducción CLI con presupuesto 280000 informa por separado:

- Última vuelta/sección completa: 216 ciclos, 246499 aceptados + 30816 rechazados = 277315 intentos.
- Checkpoint acumulado al agotar presupuesto: 246499 aceptados + 33501 rechazados = 280000 intentos.
- Los 2685 intentos restantes son trabajo de una propuesta Anderson descartada después de la última sección física completa; se conserva esa sección para reanudar.

El CSV nombra explícitamente ambas parejas. El test regresivo verifica la fila y el encabezado, y el log CLI r2 reproduce los dos valores.

## Suite y portable

- Suite integral, ejecutada sin `SkipDesktop`: [`verify-clean-tree.log`](verify-clean-tree.log), `VERIFY_EXIT=0`.
- Recorridos portables desde extracción nueva: [`portable-smokes-reviewed.log`](portable-smokes-reviewed.log).
- Contraejemplo histórico A/B extraído: [`historical-ab-smoke.log`](historical-ab-smoke.log).
- Contadores CLI: [`cli-budget-counters-280000.log`](cli-budget-counters-280000.log) y [`cli-budget-counters.log`](cli-budget-counters.log).
- ZIP autocontenido Windows x64: `artifacts/Dino2-stage15b-r2-win-x64.zip`. El ZIP anterior `Dino2-stage15b-final-win-x64.zip` sigue intacto, SHA-256 `B6EB7C1ADA1D9BF0C995E834D1C5FDE611478914E1BA0A9DA6740482261BAC74`; su PE informa ProductVersion `1.0.0+b109de89490fc415307edcb7c4fefd619feb7d11`. No se reutilizó su evidencia para certificar r2.
- Extracción probada: `artifacts/stage15b-r2-extracted/` (479 archivos del ZIP; se añadió allí aparte el fixture de prueba histórico).
- Ejecutable y `coreclr.dll`: PE AMD64 (`0x8664`); la prueba observó `coreclr.dll` cargado desde esa extracción.
- SHA-256 ZIP: `3EF3909F9E2A197BC68BA0BE6B8E475706469D629044DECAD0CD2C607A2651A5`.
- [`MANIFEST-SHA256.txt`](MANIFEST-SHA256.txt) verifica el ZIP y cada uno de sus 479 archivos extraídos; se conserva también en `artifacts/stage15b-r2/`.

El portable anterior y sus ZIP/evidencias se preservaron y no se usaron para certificar r2. También se preservó `--audit-smoke/`. No se inició Stage 16.

**Resultado:** `STAGE 15 VERIFIED WITHIN DECLARED DOMAIN / READY FOR STAGE 16`, con las limitaciones de alcance arriba declaradas; no implica convergencia de todo caso, validez experimental ni periodicidad en la evidencia positiva Anderson.
