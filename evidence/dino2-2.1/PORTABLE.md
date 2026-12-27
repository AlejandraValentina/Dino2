# Portable Dino2 2.1.0 — estado

Pendiente hasta la verificación final de un árbol limpio con los cambios 2.1 ya confirmados. El procedimiento de release existente es `scripts/publish-portable.ps1`; crea `Dino2-2.1.0-win-x64.zip` autocontenido con runtime .NET 10, ejemplos, documentación, `RELEASE.json` y `SHA256SUMS.txt`. El runtime local disponible es 10.0.16, que coincide con el script.

No se declara SHA-256, manifiesto, arranque extraído, simulación ni guardado/reapertura aprobados antes de ejecutar esas comprobaciones. El artifact se generará después del commit final para que `SourceRevisionId` y el hash correspondan a un HEAD limpio.
