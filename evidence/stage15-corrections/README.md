# Evidencia final de correcciones de Etapa 15

La matriz de aceptación y el informe científico de correcciones están en el directorio independiente `E:\dino2-research\stage15-certification`. Las corridas nominal y densa, el ensayo integrado jet SOC + mapas Cd y el probe independiente se conservaron junto con sus configuraciones, reinicios y trazas.

- Control/radiación nominal: `acoustic-nominal.log`.
- Espectro denso: `acoustic-spectrum-dense.log` y archivos `artifacts/acoustic-dense.radiating-*`.
- Caso integrado: `stage15-local.log`.
- Verificación completa: `scripts/verify.ps1` ejecutada en Release con SDK .NET 10.0; todas las suites finalizaron correctamente.

La corrida densa convergió a `1.1806e-5`, con 1335 muestras únicas/ciclo, hueco angular máximo `0.314834°`, orden en banda 8 y fracción de varianza resuelta `0.9981331`. Portable y commit se añadirán al cerrar la publicación limpia.
