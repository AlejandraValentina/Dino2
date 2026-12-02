# Etapa 16 R3 · evidencia parcial

Base de código: `529ec898a86e5d3b25c26e453988b841709005be`; rama `stage16/calibration`.

## Verificación reproducible

- `build.log`: solución completa Release, .NET SDK 10.0.100, exit 0.
- `core-tests.log`: 34/34 grupos, exit 0. La integración de Cd r2 0D/ports-v4 se conserva. El intento de añadir la covarianza nodal al likelihood se retiró porque rompía esa recuperación; por ello ese requisito sigue abierto.
- `desktop-tests.log`: suite Desktop pasó (24/24 4T, estudios, multi y campañas/cancelación/checkpoint). Las nuevas acciones de instalación/refinamiento no se invocan en estos smoke tests.
- `refine-campaign.json`, `refine-truth.json`, `refinement.json`, `refine-generate.log` y `refine-cli.log`: campaña sintética física 4T generada desde solver y refinamiento ejecutado por CLI. Temporal/periódico/conjunto pasaron; espacial fue `NotApplicable` porque la configuración no tiene malla espacial ajustable. Error temporal máximo: 0.0111752 W, frente a incertidumbre experimental sintética declarada de 50 W.
- `full-regression.log` y `full-regression-exit-code.txt`: `scripts/verify-stage16.ps1` desde `80f6aad` terminó `STAGE16_REGRESSION=PASS`, exit 0. La campaña de fricción 4T ejecutó 69 evaluaciones del objetivo (`solverRuns=43`) con objetivo `1.47069e-13`. Los cuatro resultados y checkpoints sintéticos están copiados en `campaigns/`.
- `portable-extraction/`: salida CLI de refinamiento y capturas Desktop de la extracción limpia. El ZIP parcial es `artifacts/Dino2-stage16-r3-partial-win-x64.zip`; su hash está en `portable.sha256.txt`. El manifiesto del ZIP validó íntegros sus archivos. CLI generó/refinó una campaña física 4T y `audit-desktop.ps1` capturó curvas 4T, 2T y Otto.

El origen de cada campaña es sintético y no constituye identificación experimental. El ZIP se etiqueta `r3-partial`, no como cierre final: la continuación real, la covarianza nodal Cd, los operadores integrados L/T/A/J/C/F y el recorrido interactivo de instalación/refinamiento nuevo en Desktop siguen siendo pendientes técnicos.

Los SHA-256 de esta evidencia están en `SHA256SUMS.txt`.
