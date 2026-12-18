$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repository = Split-Path -Parent $PSScriptRoot
Push-Location $repository
try {
    & dotnet run --project tests/Dino2.Tests/Dino2.Tests.csproj -c Release -- --dino2-1.7-components
    if ($LASTEXITCODE -ne 0) { throw 'Entrainment component checks failed.' }
} finally { Pop-Location }
