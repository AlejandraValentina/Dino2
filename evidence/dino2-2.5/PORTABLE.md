# Portable Dino2 2.5

Estado: publicación y Stage16 portable en curso. La regresión integral Release Stage16 pasó con exit code 0 (`REGRESION.log`, cierre `STAGE16_REGRESSION=PASS`). El script existente `scripts/publish-portable.ps1` requiere un árbol limpio, fija el commit en `RELEASE.json`, publica Desktop y CLI self-contained `win-x64`, escribe `SHA256SUMS.txt` y un `.sha256` externo.

Procedimiento final: commit de evidencia integral; ejecutar `scripts/publish-portable.ps1`; verificar `SHA256SUMS.txt`, hash ZIP, `RELEASE.json` (commit, runtime y versión 2.5.0), `Dino2.Desktop.exe`, ejecutar Stage16 portable y probar arranque/diseño 4T/importación-exportación. No declarar portable aprobado antes de esa evidencia.
