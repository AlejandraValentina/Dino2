# Verificación del portable Dino2 1.2

- Archivo: `artifacts/dino2-1.2/distribucion/Dino2-1.2-win-x64.zip`
  (`artifacts/` fuera de Git; sidecar junto al ZIP).
- Tamaño: 68 468 702 bytes; 428 archivos (427 del manifiesto + `SHA256SUMS.txt`).
- SHA-256: `1343A6507D9A6983E9A3E0D648217D21B176A388B00AB7DD7615D0EB1F0A30F3`
  (coincide con el sidecar `.sha256`).
- Integridad comprobada sin reempaquetar: `testzip` sin errores y
  427/427 hashes internos del manifiesto correctos.
- `RELEASE.json` interno: commit `0ca4f7c3f138047746ea1142bddf3ef9fd8e623e`,
  versión 1.2.0, Release, RID win-x64, runtime 10.0.15, autocontenido,
  `cleanTree: true` en el momento de la publicación.
- La aceptación de la interfaz (cuatro pestañas y aplicación al proyecto)
  se verificó con la prueba Desktop de la entrega (`DesignToolsSmoke`),
  no reejecutando el humo sobre la extracción.
