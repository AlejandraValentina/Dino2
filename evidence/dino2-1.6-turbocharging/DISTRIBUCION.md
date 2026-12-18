# Distribución portable Dino2 1.6

El publicador central `scripts/publish-portable.ps1` toma la versión `1.6.0.0` de `Directory.Build.props` y exige un árbol limpio. Crea `artifacts/dino2-1.6-final/distribucion/Dino2-1.6-win-x64.zip` con runtime Windows x64 `10.0.15`, el ejemplo `examples/turbo-l4-mapped.d4m`, `RELEASE.json`, `SHA256SUMS.txt` y el SHA-256 externo.

`scripts/verify-turbo-portable.ps1` comprueba el SHA-256 del contenedor, cada miembro del manifiesto, el commit de compilación y los metadatos de versión. Extrae fuera del repositorio, ejecuta el binario extraído, verifica el runtime cargado y simula el L4 con ambos mapas. El recorrido consulta mapas y balance, guarda un proyecto nuevo y comprueba la reapertura.

## Publicación verificada

El ZIP final se publicó a partir del commit `bb0edcb9eade286f8a028e391b937672cb31d1f1` con el árbol limpio. Pesa `70 389 562 bytes` y su SHA-256 es `DD02CC19D0EF036B0AE7CDA749CE61FBBC1ABCF6B40482F330AA6170ABBA8CE8`. Se comprobó el manifiesto de `515` archivos, `RELEASE.json` y la versión `1.6.0.0` del ejecutable. El programa ejecutado fuera del repositorio mostró `Dino2 1.6` y cargó `coreclr.dll` desde la extracción.

El L4 de ejemplo convergió a `4000 RPM` en `178` ciclos. Mostró ambos mapas y `79,99 kW` al freno, con error periódico `9,525×10⁻⁶` y residuo medio de eje `0,987 W`. Se guardó y reabrió el proyecto en el ejecutable extraído. Tras completar el recorrido se colocó el ZIP en el directorio de distribución y se verificó de nuevo su SHA-256. [Registro del portable](verify-portable.log)

Para verificar este mismo ZIP desde un commit posterior de documentación, se pasa `-ExpectedCommit bb0edcb9eade286f8a028e391b937672cb31d1f1` a `scripts/verify-turbo-portable.ps1`.
