param([int]$Repetitions = 3)
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $repoRoot
try {
    $dotnetExe = if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') { Join-Path $repoRoot '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
    & $dotnetExe build tests/Dino2.Multicylinder.Tests/Dino2.Multicylinder.Tests.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark build failed.' }
    $logDirectory = Join-Path $PSScriptRoot 'runs'
    New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
    $rows = [Collections.Generic.List[object]]::new()
    foreach ($count in @(1, 2, 4, 6, 8, 12, 16)) {
        for ($trial = 1; $trial -le $Repetitions; $trial++) {
            $env:DINO2_BENCHMARK_TRIAL = [string]$trial
            $output = & $dotnetExe run --project tests/Dino2.Multicylinder.Tests -c Release --no-build -- --benchmark-generalized-case $count
            if ($LASTEXITCODE -ne 0) { throw "Benchmark failed for $count cylinders, trial $trial." }
            $row = ($output | Select-Object -Last 1) | ConvertFrom-Json
            $rawPath = Join-Path $logDirectory "benchmark-$count-cylinder-trial-$trial.json"
            $row | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $rawPath -Encoding utf8
            $rows.Add([pscustomobject]@{
                run_id = [IO.Path]::GetFileNameWithoutExtension($rawPath)
                cylinders = $row.cylinders
                architecture = $row.architecture
                configuration = 'synthetic thermochemical 4T, 4000 RPM, 8-cell runners, bank-grouped manifolds'
                solver = 'Heun'
                trial = $row.trial
                cycles = $row.cycles
                elapsed_s = [math]::Round($row.elapsedMs / 1000, 4)
                peak_working_set_mb = [math]::Round($row.peakWorkingSetBytes / 1MB, 2)
                allocated_mb = [math]::Round($row.allocatedBytes / 1MB, 2)
                sample_states = $row.sampleStates
                one_d_cells = $row.oneDCells
                accepted_steps = $row.acceptedSteps
                rejected_steps = $row.rejectedSteps
                cell_evaluations = $row.cellEvaluations
                periodicity_error = $row.periodicityError
                mass_residual_kg = $row.massResidualKg
                species_residual_kg = $row.speciesResidualKg
                energy_residual_j = $row.energyResidualJ
                status = $row.status
            })
        }
    }
    $rows | Export-Csv -LiteralPath (Join-Path $PSScriptRoot 'BENCHMARK-MULTICILINDRICOS.csv') -NoTypeInformation -Encoding utf8
    $rows | Group-Object cylinders | Sort-Object { [int]$_.Name } | ForEach-Object {
        $elapsed = $_.Group | ForEach-Object { $_.elapsed_s }
        [pscustomobject]@{ cylinders = $_.Name; samples = $_.Count; mean_s = [math]::Round(($elapsed | Measure-Object -Average).Average, 4); min_s = ($elapsed | Measure-Object -Minimum).Minimum; max_s = ($elapsed | Measure-Object -Maximum).Maximum }
    } | Format-Table -AutoSize
}
finally {
    Remove-Item Env:DINO2_BENCHMARK_TRIAL -ErrorAction SilentlyContinue
    Pop-Location
}
