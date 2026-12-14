# Verificación del portable Dino2 1.1

- Archivo: `artifacts/dino2-1.1/distribucion/Dino2-1.1-win-x64.zip`
  (`artifacts/` fuera de Git; sidecar junto al ZIP).
- Tamaño: 68 461 864 bytes; 428 archivos (427 del manifiesto + `SHA256SUMS.txt`).
- SHA-256: `B6E262FD8AEC808457660070BB71BFDCD9F88F6A3362F46134466F57C870F011`
  (coincide con el sidecar `.sha256`).
- Integridad comprobada sin reempaquetar: `testzip` sin errores y
  427/427 hashes internos del manifiesto correctos.
- `RELEASE.json` interno: commit `214b491c9062b9d609c5f8f817fd767a6bc7c1b6`,
  versión 1.1.0, Release, RID win-x64, runtime 10.0.15, autocontenido,
  `cleanTree: true` en el momento de la publicación.
- Incluye `docs/MANUAL-HERRAMIENTAS.md` y los ocho ejemplos de la 1.0.
- La aceptación funcional de la interfaz (ventana real, tres pestañas y
  aplicación al proyecto) se verificó con la prueba Desktop de la entrega
  (`DesignToolsSmoke`), no reejecutando el humo sobre la extracción.
