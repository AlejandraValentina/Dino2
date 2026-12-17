# Distribución portable — Dino2 1.5

## Artefacto

- ZIP: `artifacts/dino2-1.5-final/distribucion/Dino2-1.5-win-x64.zip`
- SHA-256: `82E92DF9DC9DA0F9C2F35CA751C0EDD34B1F07E860A66953290E5031913A8382`
- Suma externa: `artifacts/dino2-1.5-final/distribucion/Dino2-1.5-win-x64.zip.sha256`
- Revisión limpia de compilación: `fd5538ba3e9f74d6011545bc52d16b2961416b90`
- Versión del ejecutable: `1.5.0.0`; Release, `win-x64`, autocontenido, runtime .NET `10.0.15`.
- Manifiesto interno: 520 archivos validados contra `SHA256SUMS.txt`; `RELEASE.json`
  coincide con la revisión y declara árbol limpio.

## Prueba del portable extraído

`scripts/verify-dino2-1.5-portable.ps1` verificó el ZIP y lo expandió en una carpeta
temporal fuera del repositorio. La prueba confirmó que la aplicación cargó `coreclr.dll`
desde esa extracción.

- Creó plantillas V12 y W12, simuló W12 a 4000 RPM y consultó su gráfica de potencia.
- Guardó y reabrió el proyecto, recuperando exactamente el resumen de resultados.
- Abrió el proyecto reproducible V8 Roots+intercooler, repitió la simulación y consultó
  las gráficas de potencia y resultados sobrealimentados.
- Resultado V8: 158.63 kW al eje, 18.60 kW absorbidos, 201.5 kPa y 341.2 K; mapa `Inside`.
- Guardó y reabrió el V8 sobrealimentado; recuperó los mismos resultados y la gráfica.

La distribución se construyó desde la revisión indicada arriba. Este informe de evidencia
se incorporó en un commit posterior y no cambia los archivos del portable. Para repetir la
verificación desde un checkout posterior, indicar `-ExpectedCommit
fd5538ba3e9f74d6011545bc52d16b2961416b90`.
