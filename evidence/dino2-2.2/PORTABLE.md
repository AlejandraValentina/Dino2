# Portable Dino2 2.2

Publicar con arbol Git limpio:

```powershell
./scripts/publish-portable.ps1
```

La verificacion final debe extraer el ZIP a un directorio independiente, comprobar todos los registros de `SHA256SUMS.txt`, `RELEASE.json`, version `2.2.0`, runtime .NET `10.0.16`, RID `win-x64`, y ejecutar la CLI desde esa extraccion con una solicitud Pareto 2T. Se registraran ruta, SHA-256, cantidades, codigo de salida y commit tras generar el artefacto.
