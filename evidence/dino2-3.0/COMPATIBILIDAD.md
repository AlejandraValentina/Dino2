# Compatibilidad

## Verificado

- Build y ejecución observados en Windows x64 del host de auditoría (Windows 10, build 19045).
- Target `net10.0` / `net10.0-windows`; portable Windows x64 self-contained con runtime 10.0.16.
- CLI y Desktop empaquetados juntos; ejecución local sin dependencias remotas de producto.
- Versionado con `RELEASE.json`, manifest SHA-256 y source commit.

## No afirmado

No se verificó Windows ARM64, Windows Server, Windows 11 en otro build, otros idiomas/teclados, escalado del 125 al 200%, ni importación por todo CAD. Un runtime autopublicado no implica que todos los modelos físicos soporten todos los motores o arquitecturas.

Compatibilidad del proyecto/JSON se limita al versionado/serialización cubierto por la regresión. No se promete compatibilidad futura para todos los documentos históricos sin migración explícita.
