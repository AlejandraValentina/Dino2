# Portable Dino2 2.4.0

## Artefacto

- Archivo: `artifacts/dino2-2.4-final/distribucion/Dino2-2.4.0-win-x64.zip`
- Tamaño: 108,471,038 bytes
- SHA-256: `A9B4E8CDF419D1F83C316F1C9F50A4E6B6801C4DEE2FDBBD1DA11F4AE191B1C6`
- Commit fuente incluido: `d7f25f3e1c2d5a3b37414196eee82bdad0ce104a`
- Runtime: Windows x64, self-contained, .NET 10.0.16
- Manifiesto: 715 entradas verificadas; no se encontraron archivos extra en la extracción.

## Stage16

`scripts/verify-stage16-portable.ps1` se ejecutó contra el ZIP publicado y el SHA esperado. Resultado: **exit code 0**, `STAGE16_PORTABLE=PASS`. Se verificaron los checksums del manifiesto, ajuste/refinamiento sintético 4T, multi 4T, 2T y multi 2T, instalación de mapa Cd con cobertura completa y covarianza nodal, calibración acústica auxiliar de Eindhoven, continuación de checkpoint tras cancelación abrupta y auditorías Desktop de cálculo, calibración e instalación.

El caso `physical-4t-friction` terminó con 69 evaluaciones, 43 ejecuciones del solver y objetivo `1.470685742852523e-13`. Recuperó el parámetro sintético de 62000 Pa dentro del error registrado por la campaña. Las campañas de adaptadores usan observaciones sintéticas y se reportan como verificación del solver, no como validación experimental. Eindhoven es un ajuste acústico auxiliar, no una calibración del motor.

Los logs de Stage16 están en `PORTABLE-STAGE16/`; `REGRESION.log` conserva la salida integral de Release. Los artefactos extraídos de ejecución permanecen en `artifacts/dino2-2.4-final/stage16/` y no forman parte de la distribución.
