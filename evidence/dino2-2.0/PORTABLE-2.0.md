# Portable verificado de Dino2 2.0

## Artefacto

- ZIP: `artifacts/dino2-2.0.0-final/distribucion/Dino2-2.0.0-win-x64.zip`
- SHA-256: `1D71676B082AD5868A5174445AC7883044546F3D667850A85E01082767E5304B`
- Tamaño: 68 462 068 bytes
- Versión: `2.0.0.0`, RID `win-x64`, self-contained
- Runtime empaquetado: .NET `10.0.16`
- Commit fuente: `9120b69b39b48578de65368c7f40495bcc2992ae`

El SHA-256 del ZIP coincide con su sidecar `.sha256`. La extracción contiene 519 archivos: los 518 registros de `SHA256SUMS.txt` coinciden y el archivo restante es el propio manifiesto. `RELEASE.json` y los metadatos del ejecutable concuerdan en versión, runtime y commit.

## Pruebas ejecutadas

- `scripts/publish-portable.ps1`: terminó con código 0 desde el árbol limpio del commit indicado.
- `scripts/verify-version-consistency.ps1 -PortablePath ...`: PASS.
- `verify-portable-2.0.ps1`: SHA de archivo, sidecar, 518 hashes internos, número de archivos, `RELEASE.json` y metadatos del ejecutable: PASS. Resultado en `PORTABLE-integrity.log`.
- Se inició el `Dino2.Desktop.exe` extraído, permaneció activo y respondió después de seis segundos. La ventana principal informó `Dino2 · 2.0.0.0 · Inicio`. Se cerró el proceso de prueba al terminar. Resultado en `PORTABLE-startup.log`.

El ZIP representa el producto del commit fuente anterior a este informe. Los commits de evidencia posteriores no cambian el código del ejecutable ni el artefacto distribuido.
