# Portable Dino2 3.0

## Artefacto de release

- Archivo: `artifacts/dino2-3.0/portable-final/distribucion/Dino2-3.0.0-win-x64.zip`
- SHA-256: `6863529512F8F073E9B3D5AF205791D5D7173ECB0954C34A49C49620F6B701E9`
- Fuente del ejecutable y documentación de usuario: commit limpio `2bfe8c64a24c2fc515a38f8ab1f334d739d2abd5`, rama `feature/dino2-3.0-product-release`
- Release: `3.0.0.0`, RID `win-x64`, self-contained, runtime .NET `10.0.16`
- Integridad extraída: SHA del ZIP coincide; 740 entradas del manifiesto verificadas; sin archivos inesperados.

## Prueba del portable

`scripts/verify-stage16-portable.ps1` terminó con `STAGE16_PORTABLE=PASS`. La evidencia conservada en `portable-checks/` cubre:

- Calibración sintética 2T/4T mono y multicilindro, refinamientos y preservación/reanudación de checkpoints.
- Ajuste de mapa direccional `Cd`, instalación en proyecto 2T y caso acústico Eindhoven.
- Continuación abrupta de campaña y rechazo de checkpoint truncado/incompatible.
- Auditoría Desktop publicada con 4T, 2T, Otto, multicilindro y calibración; smoke publicado 4T de 11 RPM y referencia Otto ideal.
- Smoke de calibración Desktop: parámetros calibrados exportados/persistidos y refinamiento ejecutado.

El resultado `WithinNumericalBudget` de los fixtures es verificación sintética del flujo de calibración, no concordancia experimental. Los logs de cada operación, capturas y archivos de resultados están en `portable-checks/`. El sidecar de checksum está incluido allí.
