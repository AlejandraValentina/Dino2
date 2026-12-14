$ErrorActionPreference = 'Stop'
[System.Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\\..')).Path
$dotnet = Join-Path $env:USERPROFILE '.dotnet\\dotnet.exe'
$project = Join-Path $repo 'tests\\Dino2.TwoStroke.Tests\\Dino2.TwoStroke.Tests.csproj'
$runs = Join-Path $PSScriptRoot 'runs'
Push-Location $repo
try {
    $results = [System.Collections.Generic.List[object]]::new()
    foreach ($case in @(
        @{ Kind = 'all-cfl'; Cells = 96; Courant = 0.44 },
        @{ Kind = 'transfer-only'; Cells = 48; Courant = 0.44 },
        @{ Kind = 'main-only'; Cells = 48; Courant = 0.44 }
    )) {
        Write-Host "RUN $($case.Kind) cells=$($case.Cells)"
        $output = & $dotnet run --project $project --no-build -- --final-stage-01-case `
            $case.Kind $case.Cells $case.Courant $runs
        if ($LASTEXITCODE -ne 0) { throw "Falló $($case.Kind)/$($case.Cells) ($LASTEXITCODE)." }
        $line = $output | Where-Object { $_ -like '{*' } | Select-Object -Last 1
        if (-not $line) { throw "Resultado JSON ausente: $($case.Kind)/$($case.Cells)." }
        $result = $line | ConvertFrom-Json
        $results.Add($result)
        $results | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'resultados-adicionales.json') -Encoding utf8
        $results | Select-Object variant, rpm, Cycles, acceptedStepsLastCycle, TotalAcceptedSteps,
            TotalRejectedSteps, PeriodicError, ShaftPowerW, FreshTrappedKg, PeakPressurePa,
            TrappingEfficiency, ScavengingEfficiency, durationS, cpuSeconds, peakWorkingSetBytes,
            @{ n = 'solver_evaluations_last_cycle'; e = { $_.NumericalAudit.SolverEvaluations } },
            @{ n = 'mean_step_us'; e = { 1e6 * $_.NumericalAudit.MeanStepS } },
            @{ n = 'maximum_acoustic_cfl'; e = { $_.NumericalAudit.MaximumAcousticCourant } },
            @{ n = 'maximum_advective_cfl'; e = { $_.NumericalAudit.MaximumAdvectiveCourant } },
            @{ n = 'zone_negative_read_count'; e = { $_.NumericalAudit.ZoneNegativeReadCount } },
            @{ n = 'zone_negative_read_sum_kg'; e = { $_.NumericalAudit.ZoneNegativeMassReadSumKg } },
            @{ n = 'zone_negative_max_kg'; e = { $_.NumericalAudit.ZoneMaximumNegativeReadKg } },
            @{ n = 'accepted_zone_projection_count'; e = { $_.NumericalAudit.AcceptedZoneProjectionCount } },
            @{ n = 'accepted_zone_projected_mass_kg'; e = { $_.NumericalAudit.AcceptedZoneProjectedMassKg } } |
            Export-Csv -LiteralPath (Join-Path $PSScriptRoot 'RENDIMIENTO-ADICIONAL.csv') -NoTypeInformation -Encoding utf8
    }
}
finally { Pop-Location }
