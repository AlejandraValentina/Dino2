# Dino2 · Etapa 11 · Reproducción

Base auditada **742ae2e**. El portable y la regresión integral se generaron con **1107904** en un checkout aislado, con SDK .NET 10.0.404 y Windows x64. La primera regresión integral aprobó con **43ff6d3**. Una prueba adicional de ciclo halló una referencia rota en el editor 2T, corregida en el código usado para el portable final. Las extensiones posteriores del arnés científico se mantienen en el mismo historial local.

Los CSV de motor guardan configuración en SI por corrida. Las columnas de estado, periodicidad, balances y malla definen el resultado aceptado. Los tiempos de cómputo dependen del equipo y el orden de las corridas paralelas puede cambiar. La tabla de comparaciones pareadas usa los mismos niveles en A y B y documenta los cambios en W. Un factor temporal de 2 o 4 reduce el CFL y el tope angular por ese factor, a malla ×2.

## Campañas y referencias

Desde la raíz, con PowerShell y .NET 10.0.404 en PATH. Usar un directorio vacío para una nueva corrida.

~~~powershell
$out = 'artifacts/stage11-reproduction'
New-Item -ItemType Directory -Force $out | Out-Null
dotnet build tools/ScientificAudit/Audit.csproj -c Release
foreach ($case in 'mouths','convergence-4t','transfers','entrance-time','entrance','entropy','finite-wave','2t-phase') {
    dotnet run --project tools/ScientificAudit/Audit.csproj -c Release --no-build -- $case $out
    if ($LASTEXITCODE -ne 0) { throw "Audit run failed: $case" }
}
dotnet run --project tests/Dino2.TwoStroke.Tests -c Release -- --stage15-final-factorial --output "$out/scavenging.csv"
~~~

Para Darmstadt se usó la figura 1 del banco de la universidad. El script comprueba su SHA-256 antes de calibrar los ejes. La ventana conserva ángulos con válvulas cerradas. El anclaje inicial es la única lectura usada como entrada. El perfil Hohenberg se evaluó con multiplicador unitario fijado de antemano. El caso adiabático y los cambios de entrada son controles y escenarios. Los datos del banco de EGR listados en el inventario institucional no se usaron como entrada.

~~~powershell
curl.exe -fL 'https://www.rsm.tu-darmstadt.de/media/rsm/news_rsm/darmstadt_engine_workshop/Figure_1.png' -o "$out/darmstadt.png"
python tools/ScientificAudit/darmstadt_digitize.py "$out/darmstadt.png" "$out/darmstadt-digitized.csv"
dotnet run --project tools/ScientificAudit/Audit.csproj -c Release --no-build -- darmstadt $out
python tools/ScientificAudit/rich_reference.py evidence/auditoria-cientifica-11/thermo/restricted-uv.csv "$out/rich-reference.csv" --dilution "$out/dilution-reference.csv"
~~~

Para el TS125, descargar la tesis de Jones de la referencia E6. Inspeccionar las figuras 13 y 14 en las páginas impresas 67 y 69, renderizadas a escala de 1,25 píxeles por punto. Los ocho puntos se leyeron en la traza experimental discontinua. Ejecutar tools/ScientificAudit/suzuki_reference.py con el PDF y el directorio de salida. El script verifica la huella del PDF y calcula coordenadas, incertidumbre de lectura y tiempos con las selecciones de píxeles registradas.

El comparador UV usa Cantera 3.2.0 y NumPy. La digitización usa Pillow. El informe usa Matplotlib e incrusta las tres figuras en el HTML. Para generar el informe desde otra ejecución, copiar las matrices y bibliografía a su directorio y revisar la interpretación si cambian las condiciones.

~~~powershell
python tools/ScientificAudit/report_stage11.py evidence/auditoria-cientifica-11/r4 --source 1107904
~~~

## Regresión y archivos Desktop

Ejecutar scripts/verify.ps1 en un checkout separado de la revisión de código. Después, la opción --cycle-smoke del proyecto tests/Dino2.Desktop.Tests comprueba archivos, mapas, recuperación en Desktop, selección de ramales y rechazo de huella cambiada. Las instancias de prueba que manejan ventanas se ejecutan en serie. Las observaciones de Desktop conservan su procedencia en los archivos .pressure.json.

El modo pressure-archives del arnés lee los archivos 2t.pressure.json y 4t.pressure.json en el directorio pasado como argumento. Se guardaron los archivos históricos probados en pressure-fields/historical.

El modo mouth-projects del arnés genera proyectos firmados de redes compartidas 2T y 4T, con depósito simple y con contracción. Las cuatro configuraciones se comprueban tras la extracción con Cli/Dino2.Cli.exe, usando --multi-2t o --multi según corresponda.

## Portable

~~~powershell
pwsh -NoProfile -File scripts/publish.ps1 -Destination artifacts/scientific-corrections-11-r4-final -Archive artifacts/Dino2-scientific-corrections-11-r4-final-win-x64.zip
Get-FileHash artifacts/Dino2-scientific-corrections-11-r4-final-win-x64.zip -Algorithm SHA256
~~~

El archivo portable.sha256 registra el paquete entregado. Tras extraerlo, SHA256SUMS.txt cubre todos los archivos de aplicación y ejemplos. Los binarios de entrada son Dino2.Desktop.exe y Cli/Dino2.Cli.exe. El manifest.json de esta carpeta registra las huellas de la evidencia. Los CSV de simulación contienen las configuraciones y los archivos de observación contienen el modelo y la revisión.

Para que las huellas también se verifiquen en otro checkout de Git, el arnés de informe aplica finales de línea LF al texto de la campaña y quita espacios finales de los logs. Los payloads JSON de los campos se comprueban antes de sellar la campaña.
