# Portable Dino2 1.9.0 — verificación

## Artefacto

- Archivo local: `artifacts/dino2-1.9-final/distribucion/Dino2-1.9.0-win-x64.zip`
- Tamaño: 68.457.376 bytes
- Versión embebida: `1.9.0.0`
- Commit de origen limpio: `9e817f64482cef33079b87f9a3ca61b3ab22053a`
- Runtime: .NET 10.0.16, Windows x64, self-contained
- SHA-256 externo (`.sha256`): `857D5C31D37FEEAECE1C15CAEA512221065FF6EB7EE5F9E9CA265E772F8BA29C`

## Integridad y extracción

`evidence/dino2-1.9/verify-portable.ps1` validó el sidecar del ZIP, el hash, nombres y rutas seguras, ausencia de entradas duplicadas, los hashes del manifiesto, el conjunto exacto de archivos extraídos, `RELEASE.json`, la versión del EXE y el runtime incluido. Resultado: **PASS**. La extracción limpia tiene **519 archivos**: **518** entries del manifiesto y `SHA256SUMS.txt`. `scripts/verify-version-consistency.ps1 -PortablePath ...` también devolvió código 0.

## Ejecución del artefacto extraído

Los smokes de `scripts/smoke-publish.ps1` se ejecutaron contra `artifacts/dino2-1.9-final/clean-extraction/Dino2.Desktop.exe`, no contra `bin/Release`:

- Plantilla 4T pseudoaire: PASS, 11/11 RPM, 575 ms, guardado/reapertura y exportación de curvas/trazas.
- Plantilla 4T con conductos MUSCL: PASS, 5/5 RPM, 5838 ms, guardado/reapertura y exportación. La app reportó 0/5 RPM con extrapolación de combustión y mantuvo la nota `LEGACY / NO PREDICTIVO · contorno ausente en el archivo histórico`; el smoke pasó sin retirar la advertencia.

Los stdout/stderr completos de integridad y smokes quedan en los artefactos locales `artifacts/dino2-1.9/`. El ZIP es un artefacto Windows x64; no se probó ejecución en Linux/macOS.

## Reproducción

Desde un árbol limpio con .NET SDK disponible:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/publish-portable.ps1 -DestinationDirectory artifacts/dino2-1.9-final/distribucion
powershell.exe -NoProfile -ExecutionPolicy Bypass -File evidence/dino2-1.9/verify-portable.ps1 -Archive artifacts/dino2-1.9-final/distribucion/Dino2-1.9.0-win-x64.zip -ExtractionDirectory artifacts/dino2-1.9-final/clean-extraction -ReportPath artifacts/dino2-1.9-final/verification-report.json
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/verify-version-consistency.ps1 -PortablePath artifacts/dino2-1.9-final/distribucion/Dino2-1.9.0-win-x64.zip
```
