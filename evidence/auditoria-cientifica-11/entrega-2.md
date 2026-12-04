# Etapa 11 — segunda entrega parcial

Base de comparación a21c9bf; primera entrega b64fc3f. SDK 10.0.404.

## AC-04 — PARTIAL
El contraste A/B monocilíndrico 2T no refinaba los ramales independientes. Ahora los multiplica por 1, 2 o 4 junto con admisión y escape, conserva sus geometrías y limita la comparación a ramales con resolución espacial aproximadamente equivalente. El presupuesto de estudios considera sus celdas y su menor paso espacial. El sello de verificación añade -verify-all-ducts-v1 cuando hay ramales; las verificaciones antiguas correspondientes se muestran como históricas. No se modifica el operador de integración de un caso fijo. La prueba --transfer-pressure valida la malla y configuración resultante en las tres resoluciones. No se afirma que las diferencias geométricas pequeñas sean físicamente significativas.

## AC-08 — PARTIAL
Se observan presiones absolutas de los centros de celda de cada transfer desde el cárter hacia el cilindro, sin mutar estado. Selector de ramales, perfil espacial, mapa angular, CSV con identificador de conducto y exportación PNG. La prueba --transfer-pressure valida dos perfiles de longitud y número de celdas distintos. --cycle-smoke reproduce a 5000 RPM un 2T con los ramales de examples/2t-transfer-faces.json, verifica igualdad científica entre simulación observada y no observada, y prueba exportación de ambos ramales a 96/144 DPI. No se añade área efectiva por cara ni se altera el modelo de barrido o láminas.

## AC-02 / AC-03 — PARTIAL
Advertencias explícitas de depósitos idealizados, extremo adaptado histórico y radiación lineal de pequeña señal en Desktop y CLI. A/B 2T conserva las advertencias de ambos casos. Prueba --boundary-notices aprueba y conserva la interpretación de formatos históricos. No hay nueva condición de contorno de amplitud finita; se mantienen las guardas físicas de la carga lineal.

## AC-11 — PARTIAL
Archivo independiente .pressure.json, esquema 1, configuración SI, procedencia (si está disponible), RPM, período angular, campos de admisión/escape/transfer, convenciones espaciales y unidades, SHA-256 de los datos. Guardado atómico, lectura y validación de geometría, valores y compatibilidad; el formato no es un estado de reinicio ni un resultado experimental. --cycle-smoke verifica round trip de campos 2T y 4T y rechazo de huella alterada. Los proyectos existentes conservan su formato. Todavía no se reimportan campos al editor ni se empaquetan campañas completas.

## Evidencia de pruebas dirigidas
- dotnet run --project tests/Dino2.FourStroke.Tests -c Release -- --boundary-notices
- dotnet run --project tests/Dino2.TwoStroke.Tests -c Release -- --transfer-pressure
- dotnet run --project tests/Dino2.Desktop.Tests -c Release -- --cycle-smoke artifacts/transfer-pressure-archive-11
- Capturas, CSV y archivos .pressure.json de la última prueba se conservan en artifacts/transfer-pressure-archive-11.
- Las comprobaciones WPF de ciclo y campos pasaron con igualdad científica, round trip y rechazo de huellas incorrectas.

## Matriz acumulada
AC-02, AC-03, AC-04, AC-05, AC-08, AC-11, AC-12: PARTIAL.
AC-01, AC-06, AC-07, AC-09, AC-10: OPEN.
No se declara resuelto ningún hallazgo experimental ni ampliado el dominio del solver. 2T y 4T siguen NOT VALIDATED. No se modificó main ni se hizo push.
