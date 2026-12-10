$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
$project = Join-Path $repo 'tests\Dino2.TwoStroke.Tests\Dino2.TwoStroke.Tests.csproj'
$spatialOnly = $args -contains '--spatial-only'
$result = Join-Path $PSScriptRoot $(if ($spatialOnly) { 'convergencia-espacial-2t.csv' } else { 'convergencia-2t-independiente.csv' })
Push-Location $repo
try {
    if ($spatialOnly) {
        & $dotnet run --project $project -- --blair-2t-grid-convergence --spatial-only | Tee-Object -LiteralPath $result
    } else {
        & $dotnet run --project $project -- --blair-2t-grid-convergence | Tee-Object -LiteralPath $result
    }
    if ($LASTEXITCODE -ne 0) { throw "El estudio de convergencia terminó con código $LASTEXITCODE." }
}
finally { Pop-Location }
