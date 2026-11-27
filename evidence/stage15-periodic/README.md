# Evidencia de cierre parcial de Etapa 15

Los registros históricos de `evidence/stage15b` y las referencias de `E:\dino2-research\stage15-integral` permanecen como fuentes. Los archivos aquí registran una campaña suplementaria. Los estados marcados con `completedCycles=0` son condiciones iniciales numéricas construidas desde el último extremo físico retenido de una búsqueda con reinicios.

## Reproducción

Ejecutar desde la raíz de `E:\dino2-science` con el SDK 10 de este repositorio.

```powershell
$env:PATH = 'E:\dino2\.tools\dotnet;' + $env:PATH
.\scripts\verify.ps1
$p = 'tests/Dino2.TwoStroke.Tests'
dotnet run --project $p -c Release --no-build -- --stage15-local
dotnet run --project $p -c Release --no-build -- --stage15-periodic --cycles 300 --conventional
dotnet run --project $p -c Release --no-build -- --stage15-periodic --cycles 240 --experiment-output artifacts/anderson-first.json

$first = Get-Content -Raw artifacts/anderson-first.json | ConvertFrom-Json
[ordered]@{configuration=$first.configuration; rpm=$first.rpm; completedCycles=0; state=$first.result.state} |
    ConvertTo-Json -Depth 100 | Set-Content -Encoding utf8 artifacts/anderson-warm-input.json
dotnet run --project $p -c Release --no-build -- --stage15-periodic --snapshot artifacts/anderson-warm-input.json --cycles 192 --experiment-output artifacts/anderson-second.json

$seed = 'evidence/stage15-periodic/steel-periodic-seed.json'
dotnet run --project $p -c Release --no-build -- --stage15-periodic --snapshot $seed --conventional --cycles 48 --verification-cycles 24
dotnet run --project $p -c Release --no-build -- --stage15-periodic --snapshot $seed --conventional --cycles 60 --verification-cycles 24 --refine
dotnet run --project $p -c Release --no-build -- --stage15-periodic --snapshot $seed --conventional --cycles 60 --verification-cycles 24 --perturb-crankcase
dotnet run --project $p -c Release --no-build -- --stage15-periodic --snapshot $seed --double-mesh --refine --cycles 96
dotnet run --project $p -c Release --no-build -- --stage15-scavenging --configuration-output artifacts/scavenging.json
dotnet run --project $p -c Release --no-build -- --stage15-scavenging --refine --spatial-scale 2
dotnet run --project $p -c Release --no-build -- --stage15-scavenging --refine --mixing-time-ms .035
dotnet run --project src/Dino2.Cli -c Release --no-build -- --2t artifacts/scavenging.json artifacts/scavenging.csv artifacts/scavenging-trace.csv
dotnet run --project $p -c Release --no-build -- --stage15b-physical --cycles-80
dotnet run --project src/Dino2.Cli -c Release --no-build -- --multi-2t evidence/stage15-periodic/dynamic-network-project.json artifacts/dynamic-network.csv
```

Los resultados se reproducen dentro de la tolerancia del integrador. Cambios del último bit entre revisiones, o al construir la semilla JSON con otras bibliotecas, pueden afectar coeficientes de Anderson en estados cercanos. Los tiempos de los registros son de pared y varias campañas se ejecutaron simultáneamente. La memoria de pico incluye el proceso y el runtime. Los bytes asignados son asignaciones gestionadas. La comparación principal usa evaluaciones físicas y residuo a igual presupuesto.

El núcleo verificado corresponde a `9d292ea`. El ejecutable de campañas se recompiló en `6855e9c` con la ruta de salida histórica desviada a `artifacts/verification/stage15b` y un proyecto A/B para la prueba de CLI. El registro de la campaña de los 80 ciclos conserva la ruta impresa por la primera ejecución. La salida nueva se guarda como `steel-cold-80-current.csv`. El árbol de evidencia histórica coincide con `dbe8d9b`.

La red dinámica devuelve estado `NonConverged` en los dos puntos y CLI exporta los residuos con código 1. El [contraste A/B de CLI](scavenging-ab.comparison.csv) y la [traza angular](scavenging-ab-angle.csv) corresponden al [proyecto sintético](scavenging-ab-project.json). El [hash de repetición](steel-replay-comparison.txt) cubre las 808 variables terminales del caso de acero.

[Informe y restricciones](../../docs/etapa15-cierre-cientifico.md)
