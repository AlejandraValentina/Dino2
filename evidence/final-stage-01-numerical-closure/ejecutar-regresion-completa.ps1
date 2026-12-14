$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\\dotnet.exe'
function Run-Command([string[]]$Command) {
    & $dotnet @Command
    if ($LASTEXITCODE -ne 0) { throw "Falló: dotnet $($Command -join ' ') ($LASTEXITCODE)." }
}
Push-Location $repo
try {
    Run-Command @('build', 'Dino2.slnx', '--no-restore')

    $twoStroke = 'tests/Dino2.TwoStroke.Tests'
    foreach ($mode in @(
        '--blair-scavenging-bank', '--2t-predictive-contracts', '--blair-thermodynamic-bank',
        '--blair-thermodynamic-mechanisms', '--blair-thermodynamic-reversals',
        '--blair-independent-single', '--blair-independent-multi-order', '--blair-heterogeneous-packet-bank',
        '--blair-multicylinder-bank', '--blair-multicylinder-special', '--blair-multicylinder-restart',
        '--blair-multicylinder-shared'
    )) {
        Write-Host "RUN 2T $mode"
        Run-Command @('run', '--project', $twoStroke, '--no-build', '--', $mode)
    }

    foreach ($project in @(
        'tests/Dino2.TwoStroke.Tests', 'tests/Dino2.Tests', 'tests/Dino2.Reactive.Tests',
        'tests/Dino2.Multicylinder.Tests', 'tests/Dino2.FourStroke.Tests',
        'tests/Dino2.Studies.Tests', 'tests/Dino2.Desktop.Tests'
    )) {
        Write-Host "RUN $project"
        Run-Command @('run', '--project', $project, '--no-build')
    }
    Write-Host 'FULL_REGRESSION=PASS'
}
finally {
    Pop-Location
}
