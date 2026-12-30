# Auditoría integral Dino2 3.0

Fecha de ejecución: 2026-12-30. Rama `feature/dino2-3.0-product-release`. Base auditada: `98a7ff67ac39c3bffb7b86c0dc2d412e067f5d33` (cierre 2.6). El contrato aplicado es `docs/autonomy/MISSION.md`.

## Método y alcance

Se revisaron el historial desde 1.7, el inventario de 2.6, la arquitectura Core/Storage/Desktop/CLI, scripts de verificación/publicación, dependencias, ecuaciones y evidencia científica existente. La auditoría combina revisión estática, regresión ejecutable, flujos de interfaz y comprobaciones geométricas independientes. Un hallazgo se cierra al reproducir la condición, corregirla y pasar la prueba asociada.

Resultados anteriores conservados: Release 2.6 con 128/128 grupos Core, suites de motores/Desktop/CLI y Stage16 portable aprobados. Las pruebas Stage16 de calibración usan fixtures sintéticos y no son datos experimentales independientes.

## Estado de bloque inicial

La compilación de referencia completó sin advertencias ni errores. La regresión de referencia seguía ejecutando Core durante el arranque de la auditoría; su duración se medirá y se conservará sin confundir falta de salida con fallo. Ver `REGRESION.log`.

Tres defectos corregibles fueron reproducidos por inspección de implementación y convertidos en pruebas focales:

1. El exportador DXF del desarrollo de cono aproximaba con líneas, no declaraba milímetros y no preservaba arcos exactos. Se reemplaza por dos arcos y dos líneas radiales con `$INSUNITS=4`; el lector de grupos DXF independiente verifica radios, ángulos, cierre y longitudes de arco.
2. El diseñador de escape podía recortar a cero una longitud de cámara negativa y continuar con un resultado engañoso. Ahora valida dominio/valores finitos, rechaza una cámara no positiva y conserva una cámara positiva corta con advertencia.
3. Design Tools reemplazaba texto numérico inválido con valores predeterminados; el CSV redondeaba a 0,1 mm y usaba formato local. Ahora informa el campo inválido en la pestaña activa, no continúa la acción con una sustitución y exporta valores de ida y vuelta con formato invariante.

Los tres hallazgos se cerraron con las pruebas focales Core/Desktop y la regresión integral Release (`VERIFY_EXIT=0`): Core 131/131, FourStroke 29/29, Desktop 4T 53/53, suite Desktop, motores, redes, calibración sintética y CLI. La salida íntegra y el código de salida están preservados en `REGRESION.stdout.log`, `REGRESION.stderr.log` y `REGRESION.exit.txt`.

## Límites que esta auditoría no puede convertir en aprobación

- No hay dataset experimental independiente nuevo para certificar precisión predictiva general.
- No se instaló Fusion 360 ni un lector CAD comercial; el DXF se verifica con un lector separado del productor y ecuaciones geométricas analíticas. Esto acredita la estructura y dimensiones codificadas, no una importación de Fusion ni aptitud de fabricación.
- Hay capturas/aceptación en 1366×768 y 1920×1080; 2560×1440 y escalado físico 125/150/200% no se verificaron, ni se modificó la configuración global de Windows.
- No hay compilador MSI/Inno/WiX detectado ni una VM limpia de instalación/desinstalación autorizada. El portable es el artefacto verificable; instalador queda explícitamente pendiente.
- Los flujos Desktop 2T, 4T y multicilindro y calibración están en la regresión completa. La recuperación ante fallo controlado del sistema de archivos no se simuló y queda como riesgo residual.

## Dictamen de auditoría

P0: ninguno demostrado en el alcance revisado; no equivale a probar formalmente ausencia en todo el sistema. P1: los tres defectos de Design Tools corregidos y verificados. Regresión Release, Stage16 fuente y Stage16 portable: PASS. Dictamen de release funcional/numerico: PASS dentro de los casos probados. Ver `MATRIZ-DE-TRAZABILIDAD.md` y `DICTAMEN-FINAL.md` para límites científicos, de instalador y CAD.
