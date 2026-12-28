# Portable Dino2 2.2

Publicado desde un árbol Git limpio, configuración Release, RID `win-x64`, self-contained, runtime `10.0.16`.

- Archivo: `artifacts/dino2-2.2.0-final/distribucion/Dino2-2.2.0-win-x64.zip`
- SHA-256: `D0789DA3904167BA8A1F5FA6A689703ACD7F07E20270A126DEC8DF1B1F367CCC`
- Manifiesto: 713 archivos verificados, cada hash coincidente.
- `RELEASE.json`: versión `2.2.0.0`, commit `aca0c3c1c4b34d3ac4a9dbb68b61edc4c0dc4622`.
- Desktop extraído: inició y permaneció activo durante la comprobación de 5 s.
- CLI extraída: código 0, 3 candidatos, frente `[0,1]`.
- Resultado: `PORTABLE_VERIFY=PASS`.

Comandos reproducibles (requieren árbol limpio para publicar):

```powershell
./scripts/publish-portable.ps1
./evidence/dino2-2.2/verify-portable.ps1
```

El verificador comprueba el sidecar del ZIP, `RELEASE.json`, el manifiesto completo, versiones y archivos requeridos; después ejecuta Desktop y CLI desde una extracción independiente bajo `artifacts/`.
