# Instalación portable

1. Descargue `Dino2-3.0.0-win-x64.zip` desde el canal de distribución acordado.
2. Compare su SHA-256 con `Dino2-3.0.0-win-x64.zip.sha256` o con `SHA256SUMS.txt` después de extraer.
3. Extraiga el ZIP completo en una carpeta que el usuario pueda escribir. No ejecute solo un EXE desde el ZIP.
4. Abra `Dino2.Desktop.exe`. El runtime .NET 10 x64 está incluido; no se necesita instalar servicios o activar red.
5. `Cli/Dino2.Cli.exe` y `examples/` están junto al Desktop para flujos de línea de comandos reproducibles.

Cada entrega incluye `RELEASE.json`, `SHA256SUMS.txt`, licencias y este manual. El campo `commit` identifica el código de producto publicado. El portable no está firmado digitalmente salvo que `RELEASE.json` y un certificado comprobable indiquen lo contrario. El instalador MSI aún no se ofrece; véase `evidence/dino2-3.0/INSTALADOR.md`.

Los proyectos son archivos del usuario. Copie la carpeta de proyectos antes de reemplazar manualmente una distribución; el ZIP no los modifica.
