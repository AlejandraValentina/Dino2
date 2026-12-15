param([string]$Output = 'artifacts/1.3-final-reproduction')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $sdk = if (Test-Path '.tools/dotnet/dotnet.exe') { Join-Path $root '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    $destination = (New-Item -ItemType Directory -Path $Output -Force).FullName
    & $sdk run --project tests/Dino2.Tests -c Release -- --stage13-final (Join-Path $destination 'raw')
    if ($LASTEXITCODE) { throw 'Falló la campaña de compatibilidad.' }
    & $sdk run --project tests/Dino2.Tests -c Release --no-build -- --stage13-geometry (Join-Path $destination 'raw')
    if ($LASTEXITCODE) { throw 'Falló la campaña geométrica.' }
    & $sdk run --project tests/Dino2.TwoStroke.Tests -c Release -- --2t-port-maps
    if ($LASTEXITCODE) { throw 'Fallaron los contratos Cd.' }
    & $sdk run --project tests/Dino2.Desktop.Tests -c Release -- --design-tools-1.1 (Join-Path $destination 'capturas')
    if ($LASTEXITCODE) { throw 'Falló el ensayo de editores Desktop.' }
}
finally { Pop-Location }
