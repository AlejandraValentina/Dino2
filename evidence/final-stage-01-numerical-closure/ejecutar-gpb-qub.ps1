$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\\dotnet.exe'
$harness = Join-Path $repo 'evidence\\blair-gas-dynamics-validation\\DinoBench\\DinoBench.csproj'
$exe = Join-Path $repo 'evidence\\blair-gas-dynamics-validation\\DinoBench\\bin\\Release\\net10.0\\Dino2.TwoStroke.Tests.exe'
Push-Location $repo
try {
    & $dotnet build $harness -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de GPB/QUB ($LASTEXITCODE)." }
    & $exe boundary *> (Join-Path $PSScriptRoot 'gpb-boundary-dinobench.log')
    if ($LASTEXITCODE -ne 0) { throw "Falló GPB boundary ($LASTEXITCODE)." }
    foreach ($direction in @('out', 'in')) {
        foreach ($rough in @($false, $true)) {
            $suffix = if ($rough) { 'rough20um' } else { 'base' }
            $output = Join-Path $PSScriptRoot "qubsp-$direction-$suffix.csv"
            if ($rough) {
                & $exe qubsp --case $direction --tau-ms 7 --cd 0.75 --rough-um 20 --out $output
            } else {
                & $exe qubsp --case $direction --tau-ms 8 --cd 0.85 --out $output
            }
            if ($LASTEXITCODE -ne 0) { throw "Falló QUB-SP $direction/$suffix ($LASTEXITCODE)." }
        }
    }
}
finally { Pop-Location }
