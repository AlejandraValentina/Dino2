$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'tests/Dino2.Reactive.Tests/Dino2.Reactive.Tests.csproj'
$evidence = Join-Path $root 'evidence/dino2-1.7-entrainment'
$dotnet = if (Test-Path -LiteralPath (Join-Path $root '.tools/dotnet/dotnet.exe')) {
    Join-Path $root '.tools/dotnet/dotnet.exe'
} else { 'dotnet' }
New-Item -ItemType Directory -Force $evidence | Out-Null
Push-Location $root
try {
    & $dotnet run --project $project -c Release -- --two-zone-thermo-only 2>&1 |
        Tee-Object -FilePath (Join-Path $evidence 'two-zone-focused.log')
    if ($LASTEXITCODE -ne 0) { throw "Two-zone focused verification failed ($LASTEXITCODE)." }
}
finally { Pop-Location }
