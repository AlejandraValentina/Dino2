param([ValidateRange(1, 10)][int]$Repetitions = 3)
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
Push-Location $root
try {
    $dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { Join-Path $root '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    & $dotnet build tests/Dino2.Multicylinder.Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar el benchmark.' }
    $rows = foreach ($count in 4, 8, 12, 16) {
        for ($trial = 1; $trial -le $Repetitions; $trial++) {
            $env:DINO2_BENCHMARK_TRIAL = $trial.ToString()
            foreach ($mode in '--benchmark-generalized-case', '--benchmark-physical-network') {
                $raw = & $dotnet run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- $mode $count
                if ($LASTEXITCODE -ne 0) { throw "Falló el benchmark $mode ($count cilindros)." }
                $row = $raw | ConvertFrom-Json
                Write-Host $raw
                $row
            }
        }
    }
    $rows | Export-Csv -NoTypeInformation -LiteralPath (Join-Path $PSScriptRoot 'BENCHMARK-COMPLEMENTARIO.csv')
}
finally {
    Remove-Item Env:DINO2_BENCHMARK_TRIAL -ErrorAction SilentlyContinue
    Pop-Location
}
