# Portable Dino2 1.8.0 - verificación de entrega

## Artefacto local

- Archivo: `artifacts/dino2-1.8-final/distribucion/Dino2-1.8.0-win-x64.zip`
- Tamaño: 68 457 298 bytes
- SHA-256 externo y recalculado: `38F57976E661A086072F6E8C126A53DE4ACFE9D05991E19B1F026B0F6198A1E6`
- Commit de producto en `RELEASE.json`: `37f3bd4132a2840fb594b26e2bc4cf708f991def`
- Versión: `1.8.0.0`; RID `win-x64`; Release autocontenido; runtime `10.0.16`.

El ZIP se publicó con `scripts/publish-portable.ps1` desde un árbol Git limpio. El manifiesto interno cubre 518 archivos; el ZIP contiene 519 archivos al incluir `SHA256SUMS.txt`, que no se lista a sí mismo. La extracción nueva verificó cada entrada del manifiesto, el conjunto exacto, rutas seguras, runtime, `RELEASE.json`, FileVersion del exe y SHA-256 externo: `ok=true`, `cleanExtraction=true`. El reporte detallado local es `artifacts/dino2-1.8-final/verification-report.json`.

## Smokes del ejecutable extraído

Se ejecutó `scripts/smoke-publish.ps1` contra `artifacts/dino2-1.8-final/clean-extraction/Dino2.Desktop.exe`:

1. Plantilla MUSCL 4T: 5/5 RPM, referencia Otto independiente, runtime cargado desde esa misma extracción, exportación de CSV de curva y traza, guardado/reapertura del proyecto. PASS. La app conserva la indicación `0/5 RPM` con extrapolación de combustión y el aviso de contorno histórico; no se silencian.
2. Plantilla 4T predeterminada: 11/11 RPM, modelo Pseudoaire v1, referencia Otto independiente, runtime incluido, guardado/reapertura y exportación CSV de curva/traza. PASS.

Los resultados de ambos smokes y los archivos exportados están en `artifacts/dino2-1.8-final/smoke-1d/` y `smoke-default/`. Estos artefactos permanecen locales en esta estación; no se hizo push.

## Relación con el commit de auditoría

El portable se construyó desde el commit de producto `37f3bd4`. La actualización de evidencia que registra este hash y los smokes es documental y posterior; no cambia el código ni el contenido del producto ya publicado.
