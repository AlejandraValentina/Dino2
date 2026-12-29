# Portable Dino2 2.4.0

Destino esperado: `artifacts/dino2-2.4-final/distribucion/Dino2-2.4.0-win-x64.zip`.

El paquete se generará con `scripts/publish-portable.ps1` después de que el árbol quede limpio. Ese script incluye Desktop y CLI `win-x64` self-contained, runtime .NET 10.0.16, `RELEASE.json`, `SHA256SUMS.txt` y SHA‑256 sidecar. Después se ejecutará `scripts/verify-stage16-portable.ps1` sobre el ZIP y su SHA‑256, con verificación de manifiesto, calibraciones, continuación, acústica y Desktop.

Estado: pendiente de publicación y Stage16. No se declara portable PASS hasta que ambas acciones concluyan con exit code 0.
