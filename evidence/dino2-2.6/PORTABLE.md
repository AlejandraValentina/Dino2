# Portable 2.6

PASS `scripts/verify-stage16-portable.ps1`: `STAGE16_PORTABLE=PASS`. El verificador validó hash de entrada, extracción/manifiesto, runtime self-contained, calibraciones físicas CLI 2T/4T y multicilindro, refinamientos, ajuste/instalación de Cd, acústica Eindhoven, continuación, aceptación Desktop 4T/2T/multicilindro/calibración, smoke Otto y calibración Desktop.

Artefacto verificado: `artifacts/dino2-2.6/portable-final-r2/Dino2-2.6.0-win-x64.zip`, 105,299,435 bytes, SHA-256 `6F4F9ADA0F64219061572750ED875E06D4C9452DF4421361C1B73845AC8C13A4`. `RELEASE.json`: versión 2.6.0.0, win-x64, Release, runtime 10.0.16, self-contained, árbol limpio, commit de fuente `7332cb262cfd2dcd94d9730750c68e6f8e04dc78`.

El primer empaquetado de 61ff8a2 falló solamente en la auditoría de automatización WPF. Se corrigió el harness (IDs duplicados entre raíces de documentos y literales UTF-8 para Windows PowerShell 5), se publicó este segundo ZIP y pasó el verificador integral desde la extracción. El producto pasó Otto/4T y reportó el runtime incluido. Las calibraciones del portable son fixtures sintéticos de verificación numérica; no son validación experimental.

Transcripción íntegra: `artifacts/dino2-2.6/portable-stage16-r2.log` (artefacto local ignorado). Resultados individuales y estado: `artifacts/dino2-2.6/portable-verify-r2/checks/`.
