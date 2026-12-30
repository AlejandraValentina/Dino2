# Instalador Windows

No se detectó `ISCC.exe`, `candle.exe`, `light.exe` ni `wix.exe` en las herramientas disponibles; tampoco hay una VM limpia de instalación/desinstalación autorizada en esta sesión. `msiexec.exe` solo ejecuta paquetes, no construye un instalador. No se afirma que exista MSI/EXE instalador ni firma digital.

Se entrega el portable self-contained después de Stage16 PASS desde un commit limpio. Crear un instalador sin poder probar selección de carpeta, accesos directos, upgrade conservando proyectos, desinstalación ni permisos produciría un artefacto no verificado; por eso se deja pendiente en lugar de llamarlo instalado.
