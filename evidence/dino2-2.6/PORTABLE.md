# Portable 2.6

Stage16 Release completo pasó antes de empaquetar: `scripts/verify-stage16.ps1`, `STAGE16_REGRESSION=PASS`, exit code 0. Incluye repetición del controlador integral y fixtures físicos sintéticos 2T/4T/multicilindro; no representa validación experimental. Ver REGRESION.log.

Pendiente de generar desde árbol limpio del commit de entrega: `Dino2-2.6.0-win-x64.zip`, win-x64 self-contained .NET 10.0.16. Después verificar SHA-256, manifiesto, RELEASE.json, extracción y flujos `scripts/verify-stage16-portable.ps1`. No declarar portable PASS hasta su resultado real.
