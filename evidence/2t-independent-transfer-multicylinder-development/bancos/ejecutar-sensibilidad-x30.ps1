$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
$project = Join-Path $repo 'tests\Dino2.TwoStroke.Tests\Dino2.TwoStroke.Tests.csproj'
$result = Join-Path $PSScriptRoot 'x30-sensibilidad-sintetica.csv'
Push-Location $repo
try {
    & $dotnet run --project $project -- --blair-x30-synthetic-sensitivity | Tee-Object -LiteralPath $result
    if ($LASTEXITCODE -ne 0) { throw "El barrido sintético X30 terminó con código $LASTEXITCODE." }
}
finally { Pop-Location }
