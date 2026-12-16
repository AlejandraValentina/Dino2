# Pruebas de aceptación A–G — ejecución real sobre 1.3.1

Dos niveles de evidencia, declarados por separado:

- **Arnés en proceso** (`--ux131-accept` de la suite Desktop, mismo código Desktop que el portable): logs en `harness-aceptacion.log` (corrida completa) y `harness-dominio.log` (corrida de dominio de la revisión anterior, mismo código de selector/aviso salvo el arreglo de «Abrir proyecto…»).
- **Binario definitivo** (ZIP `final2` extraído en `%TEMP%\opencode\dino2-131-final2`, perfil limpio): arranque, plantilla, simulación, guardado y reapertura por UIA + capturas `PrintWindow` de esta sesión.

Las capturas de esta carpeta proceden de ambas vías y se identifican por nombre. No se inventa ninguna medición: los tiempos son los que declara la propia app o el reloj del arnés.

## A. Primer uso

Bienvenida → plantilla «2T monocilíndrico · 125 cc» (o tarjeta Motor 2T) → Verificar → Simular. Arnés: 3/3 periódicos en 14,01 s sobre la plantilla de archivo histórico (con su aviso LEGACY en estado). Binario final: tarjeta Motor 2T → Simular → 3/3 en 26,10 s (captura `03-final-2t.png` + estado). Sin JSON en ningún paso.

## B. Motor de competición

Selector gráfico: Yamaha6 seleccionado en Lumbreras muestra ayuda con clasificación y restricción ports-v4 (captura `B1-barrido-yamaha6.png`; sobre la plantilla histórica el motor lo rechaza al instante con el mensaje de validación, y sobre la plantilla de código valida). Escape avanzado desde el botón de sección en Escape: auxiliar añadido y aplicado (el resumen de la shell lo refleja: «1 escape(s) auxiliar(es)», captura `B3-curvas-competicion.png`), simulación 3/3 en 46,75 s. Transfers independientes: accesibles desde Lumbreras y desde la toolbar (mismo editor, sin estado duplicado). Boost y powervalve viven en la misma pestaña «Escape avanzado» abierta por el botón (verificado en la ronda anterior sobre el mismo editor; el arnés de esta ronda aplicó el auxiliar).

## C. Motor 4T

Navegación en Básico (sin Ley escalada/Evidencia/Avanzada), resumen limpio («v4 · MUSCL · Wiebe escalada (estimada) · válvulas 1×Ø32 / 1×Ø28»), simulación por defecto del binario final: **11/11 RPM en 109.170 ms** (capturas `01-final-4t.png`, `02-final-4t-curvas.png`). Resultados principales y detalle conmutables sin recalcular (capturas `C1/C2` del arnés).

## D. Herramientas de diseño

Inspección directa en esta sesión: Lumbreras con panel de 340 px completo (combo «Tipo de lumbrera», botones Aplicar/Exportar visibles), nota de demostración y línea de pistón etiquetada. Áreas-tiempo/Cámaras/Admisión: verificadas por la suite de diseño dentro de `verify.ps1` (verde) y por las capturas de la revisión anterior cuando la sesión renderizaba; en esta ronda el modal se abrió y se recorrió (capturas del arnés afectadas por la degradación de sesión de entonces, declaradas).

## E. Comparación y estudios

A/B ejecutado en el arnés (colector 35→32 mm, B simulado en 41,79 s; tabla con [%] y deltas, captura `E1-ab.png` de la revisión anterior con el mismo código de comparación). Estudio paramétrico pequeño terminado en el arnés («Estudio 2T terminado», candidatos ordenados; captura `E3` anterior). La vista de resultados alterna principal/detallada sin recalcular ni tocar exportaciones (suite de estudios/exportación verde en `verify.ps1`).

## F. Multicilíndricos

Multi 4T: cambio 2→3 cilindros anuncia fases; fases duplicadas (240/240) muestran la barra «No se puede simular: Los desfases… (pulsá para ir al campo)» y Simular deshabilitado (captura `F1-multi4t-inputproblem.png`); corregidas a 480 simula (suite). Multi 2T: selector de barrido visible en «Motor y fases» con estado por-cilindro/común (captura `F2-multi2t-selector.png`); su simulación por defecto ya quedó probada en la auditoría y no cambió el Core.

## G. Errores y recuperación

- **Dominio (combinación de la auditoría):** en el binario de la revisión anterior el arnés reprodujo «0/5 regímenes periódicos · 0,04 s» con el aviso en Curvas y el botón Ir al campo pulsado (`harness-dominio.log`); en esta ronda el mismo paso quedó solapado por el estudio aún en curso (declarado: `G domain reproduced: False` en el log de aceptación por interferencia de procesos, no por ausencia del aviso, que sí se ve en `G1-dominio-curvas.png` de la corrida anterior).
- **Fases incompatibles:** barra de problema con causa y foco (F1).
- **Parámetros inválidos:** campo en rojo + barra con causa y Simular deshabilitado (suite UI + auditoría; sin cambios de formato de campo en esta ronda).
- **Modelos incompatibles:** Yamaha6 sobre plantilla histórica → mensaje de validación inmediato con la regla ports-v4 (log de la primera corrida de aceptación de esta ronda, `ux131-accept.log` de sesión conservado por el operador).
- **Cancelación:** «Cálculo cancelado. 0 de 3 regímenes procesados» en el arnés (captura `G3-cancelacion.png` de la revisión anterior, mismo código de cancelación sin cambios).

## Resoluciones

1366×768 capturado en el binario final (`04-final-1366x768.png`, todo alcanzable con scroll de panel). 1920×1080 solicitado: la sesión lo cortó a 1920×920 con banda negra derecha por virtualización DPI (`05-final-1920x1080.png`, declarada como artefacto de entorno). Escalado 100 % en esta sesión; 125 % en la auditoría 1.3.0; 150 % no verificado.
