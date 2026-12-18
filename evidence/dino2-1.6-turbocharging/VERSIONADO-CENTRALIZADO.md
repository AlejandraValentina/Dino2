# Versionado centralizado

`Directory.Build.props` tiene una única entrada de desarrollo `VersionPrefix=1.6.0`; `Version` la toma y `Dino2ProductVersion=Version.0` deriva `1.6.0.0`. `AssemblyVersion`, `FileVersion` e `InformationalVersion` se derivan de la versión de producto y `Product` declara Dino2. Los metadatos se heredan por los proyectos del repositorio. No se altera el versionado de dependencias NuGet.

Desktop consulta la versión del ensamblado en `ProductVersion`. El pie lateral usa `Dino2 {major}.{minor}`, la bienvenida informa la versión completa, la ventana principal y Ayuda muestran la versión actual, y Acerca de agrega el commit si `SourceRevisionId` se incluyó en la compilación. No hay texto fijo 1.4/1.5 en la shell.

`scripts/publish-portable.ps1` deriva carpeta, ZIP y `RELEASE.json` del valor central y no incrementa la versión. `scripts/verify-version-consistency.ps1`, integrado a `scripts/verify.ps1`, compara fuente, ejecutable y presentación de Desktop; con `-PortablePath` también contrasta nombre y versión de `RELEASE.json`. El publicador y verificador históricos de 1.5 permanecen inalterados para preservar su reproducibilidad.

La compilación Release terminó sin advertencias. El ejecutable y el `RELEASE.json` del portable final indican `1.6.0.0`. La aplicación extraída mostró `Dino2 1.6` y el `ProductVersion` confirmó el commit de compilación. [Registro del portable](verify-portable.log)
