$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
Push-Location $repo
try {
    & $dotnet build Dino2.slnx --no-restore
    if ($LASTEXITCODE -ne 0) { throw "La compilación terminó con código $LASTEXITCODE." }

    $twoStroke = 'tests/Dino2.TwoStroke.Tests'
    foreach ($mode in @(
        '--blair-scavenging-bank', '--2t-predictive-contracts', '--blair-thermodynamic-bank',
        '--blair-thermodynamic-mechanisms', '--blair-thermodynamic-reversals',
        '--blair-independent-single', '--blair-independent-multi-order', '--blair-heterogeneous-packet-bank',
        '--blair-multicylinder-bank', '--blair-multicylinder-special', '--blair-multicylinder-restart',
        '--blair-multicylinder-shared'
    )) {
        Write-Host "RUN $mode"
        & $dotnet run --project $twoStroke --no-build -- $mode
        if ($LASTEXITCODE -ne 0) { throw "Falló $mode ($LASTEXITCODE)." }
    }

    foreach ($project in @('tests/Dino2.Tests', 'tests/Dino2.Reactive.Tests', 'tests/Dino2.FourStroke.Tests')) {
        Write-Host "RUN $project"
        & $dotnet run --project $project --no-build
        if ($LASTEXITCODE -ne 0) { throw "Falló $project ($LASTEXITCODE)." }
    }
}
finally { Pop-Location }
