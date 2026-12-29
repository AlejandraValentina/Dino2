# Portable Dino2 2.5

Estado: PENDIENTE. No se ha publicado ni probado `Dino2-2.5.0-win-x64.zip` mientras el cambio esté sin commit y la regresión integral Release no termine. El script existente `scripts/publish-portable.ps1` requiere un árbol limpio, fija el commit en `RELEASE.json`, publica Desktop y CLI self-contained `win-x64`, escribe `SHA256SUMS.txt` y un `.sha256` externo.

Procedimiento previsto después del último commit: `scripts/verify-version-consistency.ps1`; luego `scripts/publish-portable.ps1`; verificar `SHA256SUMS.txt`, hash ZIP, `RELEASE.json` (commit, runtime y versión 2.5.0), `Dino2.Desktop.exe`, ejecutar Stage16 portable y probar arranque/diseño 4T/importación-exportación. No declarar portable aprobado antes de esa evidencia.
