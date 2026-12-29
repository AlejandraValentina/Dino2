# Portable 2.6

Release integral del código: PASS antes de este paquete, con `scripts/verify.ps1`, exit 0 (ver REGRESION.log). Evidencia se incluye en el commit de entrega.

Pendiente de generar en árbol limpio desde el commit final: `Dino2-2.6.0-win-x64.zip`, win-x64 self-contained .NET 10.0.16. Después ejecutar control SHA-256, manifiesto, RELEASE.json y `scripts/verify-stage16-portable.ps1` contra el ZIP extraído. No declarar portable/Stage16 PASS antes del resultado real.
