# Etapa 15 · Evidencia de redes y dominios certificados

Repositorio `E:\dino2-science`, rama `stage15b/science`. El núcleo final de esta campaña es `69821a0`. Las pruebas de red con soporte terminal histórico se ejecutaron con el núcleo de disparo equivalente en `28ff05e`, y las de soporte fijo con `69821a0`. Los registros anteriores permanecen en `evidence/stage15-periodic` y `evidence/stage15b`.

## Reproducción de los casos

Ejecutar desde la raíz del repositorio.

```powershell
$env:PATH = 'E:\dino2\.tools\dotnet;' + $env:PATH
.\scripts\verify.ps1
$project = 'tests/Dino2.TwoStroke.Tests'
dotnet run --project $project -c Release --no-build -- --stage15-local
dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --tolerance .00002
dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --conventional --tolerance .00002
dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --initial-density .85 --tolerance .00002 --cycles 192
dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --steel --cycles 160
foreach ($scale in 1,2,4) {
    dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --distributed-work --mesh-scale $scale --tolerance .00002
}
foreach ($scale in 1,2) {
    foreach ($access in 0,1) {
        dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --coupled --offset-phase --mesh-scale $scale --jet-access $access --adiabatic
        dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --coupled --offset-phase --mesh-scale $scale --jet-access $access
    }
}
dotnet run --project $project -c Release --no-build -- --stage15-network-shooting --coupled --offset-phase --jet-access 1 --rpm 5000 --refine --initial-density 1.1
dotnet run --project src/Dino2.Cli -c Release --no-build -- --multi-2t evidence/stage15-network/coupled-project.json artifacts/network.csv artifacts/network-cycle.csv
dotnet run --project src/Dino2.Cli -c Release --no-build -- --2t evidence/stage15-network/prescribed-area-project.json artifacts/prescribed-area.csv artifacts/prescribed-area-cycle.csv
dotnet run --project $project -c Release --no-build -- --stage7-profile
```

Los registros capturan puntos, pasos, evaluaciones, alzadas, balances y memoria. Para las pruebas desde densidad modificada es necesario pasar la opción correspondiente al ejecutable de campañas. Una carga desde el proyecto JSON usa la inicialización nominal. Los tiempos son de pared y hubo campañas concurrentes. Las asignaciones y el pico de proceso se informan por separado. El caso de acero archiva el estado de salida de convergencia sin publicar métricas periódicas. El [informe](../../docs/etapa15-redes-y-dominios.md) documenta el dominio de cada garantía.

La [traza angular de red](coupled-cycle.csv) incluye `jet_fresh_exhaust_kg_s`. La integración por trapecios de esa traza es un diagnóstico muestreado. La prueba de referencia multizona ejecutó el guion independiente con destino en artefactos del worktree y comprobó sus valores contra el CSV histórico. Los archivos de investigación de origen quedaron intactos.

La compilación Release y la regresión completa de `69821a0` finalizaron con código 0. [Registro de regresión](regression-69821a0.log)
