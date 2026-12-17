# Distribución portable Dino2 1.6

El publicador central `scripts/publish-portable.ps1` toma la versión `1.6.0.0` de `Directory.Build.props` y exige un árbol limpio. Crea `artifacts/dino2-1.6-final/distribucion/Dino2-1.6-win-x64.zip` con runtime Windows x64 `10.0.15`, el ejemplo `examples/turbo-l4-mapped.d4m`, `RELEASE.json`, `SHA256SUMS.txt` y el SHA-256 externo.

`scripts/verify-turbo-portable.ps1` comprueba el SHA-256 del contenedor, cada miembro del manifiesto, el commit de compilación y los metadatos de versión. Extrae fuera del repositorio, ejecuta el binario extraído, verifica el runtime cargado y simula el L4 con ambos mapas. El recorrido consulta mapas y balance, guarda un proyecto nuevo y comprueba la reapertura.

El cierre de distribución depende de la regresión completa, la aceptación Desktop y el recorrido del ejecutable extraído. El registro del recorrido se guarda en `verify-portable.log`.
